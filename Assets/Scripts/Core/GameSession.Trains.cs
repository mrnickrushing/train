using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    public struct DispatchPreview
    {
        public bool Possible;
        public string Reason;
        public int Amount;
        public double Seconds;
        public int Xp;
        public int Fuel;
        /// <summary>A gold strike doubled the load.</summary>
        public bool Boom;
        /// <summary>The day's Special is running from this outpost.</summary>
        public bool Special;
        /// <summary>Bandits are on this line.</summary>
        public bool Bandits;
        /// <summary>Full Steam multiplier this dispatch would get (1 = none).</summary>
        public float Combo;
        /// <summary>The load without Full Steam, engineer and gold-strike extras (what earns XP).</summary>
        public int BaseAmount;
        /// <summary>How the run is made.</summary>
        public RunKind Run;
        /// <summary>The consist set the wagons make for this run (null: none).</summary>
        public ConsistSet Set;
    }

    public sealed partial class GameSession
    {
        public TrainState Train(int uid) { return State.trains.FirstOrDefault(t => t.uid == uid); }

        /// <summary>The name without the wheel arrangement ("Dusty", "Prairie Lark"), for tight spots.</summary>
        public static string ShortName(TrainState t)
        {
            string n = Name(t);
            if (!string.IsNullOrEmpty(t.nickname)) return n;
            var parts = n.Split(' ');
            for (int i = 1; i < parts.Length; i++)
                if (parts[i].Length >= 5 && char.IsDigit(parts[i][0]) && parts[i].IndexOf('-') > 0) return string.Join(" ", parts, 0, i);
            return n;
        }

        public static string Name(TrainState t)
        {
            if (!string.IsNullOrEmpty(t.nickname)) return t.nickname;
            var d = GameDatabase.Locomotive(t.defId);
            return d != null ? d.Name : t.defId;
        }

        public List<WagonState> WagonsOf(TrainState t)
        {
            return State.wagons.Where(w => w.trainUid == t.uid).OrderBy(w => w.slot).ToList();
        }

        public List<WagonState> DepotWagons()
        {
            return State.wagons.Where(w => w.trainUid == 0).ToList();
        }

        public bool HasArrived(TrainState t) { return !t.IsIdle && Now >= t.arrivesAt; }
        public bool IsEnRoute(TrainState t) { return !t.IsIdle && Now < t.arrivesAt; }

        public double Remaining(TrainState t) { return t.IsIdle ? 0 : Math.Max(0, t.arrivesAt - Now); }

        public float TripProgress(TrainState t)
        {
            if (t.IsIdle) return 0;
            double total = t.arrivesAt - t.departedAt;
            if (total <= 0) return 1;
            return (float)Math.Min(1, Math.Max(0, (Now - t.departedAt) / total));
        }

        public bool IsDestinationUnlocked(DestinationDef d) { return State.level >= d.UnlockLevel; }

        /// <summary>The other ways to make a run open at this level, and only to outposts.</summary>
        public bool RunKindsOpen { get { return State.level >= Hooks.RunKindLevel; } }

        /// <summary>The best consist set these wagons make for a run of this cargo (null: none).</summary>
        public ConsistSet ConsistFor(TrainState t, CargoClass cargo)
        {
            var defs = WagonsOf(t).Select(w => GameDatabase.Wagon(w.defId)).Where(w => w != null).ToList();
            ConsistSet best = null;
            foreach (var s in Hooks.ConsistSets) if (s.Made(defs, cargo) && (best == null || s.Bonus > best.Bonus)) best = s;
            return best;
        }

        public DispatchPreview PreviewDispatch(TrainState t, DestinationDef d, RunKind run = RunKind.Standard)
        {
            var p = new DispatchPreview();
            if (d.IsTown || !RunKindsOpen) run = RunKind.Standard;
            p.Run = run;
            var loco = GameDatabase.Locomotive(t.defId);
            var res = GameDatabase.Resource(d.ResourceId);
            p.Seconds = TripSeconds(t, d) * (run == RunKind.Scenic ? Hooks.ScenicTime : run == RunKind.Express ? Hooks.ExpressTime : 1);
            int capacity = 0;
            foreach (var w in WagonsOf(t))
            {
                var wd = GameDatabase.Wagon(w.defId);
                if (wd.Cargo == res.Cargo) capacity += WagonCapacity(wd);
            }
            p.Combo = NextCombo;
            p.BaseAmount = (int)Math.Round(capacity * Balance.LocoCapacityMultiplier(t.level) * d.Yield * (1 + CivicBonus(CivicEffect.Yield)));
            p.Amount = (int)Math.Round(capacity * Balance.LocoCapacityMultiplier(t.level) * d.Yield * (1 + CivicBonus(CivicEffect.Yield) + EngineerValue(t, EngineerPerk.Cargo, res.Cargo)) * p.Combo);
            if (d.IsTown) p.Amount = Math.Min((int)Math.Round(capacity * Balance.LocoCapacityMultiplier(t.level)), Balance.PassengerDemand(Population));
            else
            {
                if (BoomAt(d.Id)) { p.Amount *= 2; p.Boom = true; }
                // The make-up of the train and the way the run is made pay in goods, like every other extra: the XP
                // is for the timetable load (an express run carries less, and earns less).
                p.Set = ConsistFor(t, res.Cargo);
                float kind = run == RunKind.Scenic ? Hooks.ScenicLoad : run == RunKind.Express ? Hooks.ExpressLoad : 1;
                p.Special = SpecialAt(d.Id);
                p.Amount = (int)Math.Round(p.Amount * (1 + (p.Set != null ? p.Set.Bonus : 0)) * kind * (p.Special ? Standing.SpecialLoad : 1));
                if (run == RunKind.Express) p.BaseAmount = (int)Math.Round(p.BaseAmount * Hooks.ExpressLoad);
            }
            p.Bandits = BanditsOn(d.Id);
            if (d.IsTown) p.BaseAmount = p.Amount;
            p.Xp = Balance.XpForCargo(res, Math.Min(p.Amount, p.BaseAmount));
            p.Fuel = FuelCost(t, d);

            if (!IsDestinationUnlocked(d)) p.Reason = "Unlocks at level " + d.UnlockLevel;
            else if (!t.IsIdle) p.Reason = "Train is busy";
            else if (WornOut(WearOf(t), t.durability, Name(t)) != null) p.Reason = WornOut(WearOf(t), t.durability, Name(t));
            else if (capacity == 0) p.Reason = "Needs a " + CargoWagonName(res.Cargo);
            else if (Fuel < p.Fuel) p.Reason = "Needs " + p.Fuel + " fuel (have " + Fuel + ")";
            else p.Possible = true;
            return p;
        }

        public static string CargoWagonName(CargoClass c)
        {
            switch (c)
            {
                case CargoClass.Flat: return "flatcar";
                case CargoClass.Bulk: return "hopper";
                case CargoClass.Box: return "boxcar";
                case CargoClass.Livestock: return "stock car";
                case CargoClass.Coach: return "coach";
                case CargoClass.Tank: return "tank car";
            }
            return "wagon";
        }

        public double TripSeconds(TrainState t, DestinationDef d)
        {
            var loco = GameDatabase.Locomotive(t.defId);
            double speed = loco.Speed * Balance.LocoSpeedMultiplier(t.level) * (1 + CivicBonus(CivicEffect.TrainSpeed) + EngineerValue(t, EngineerPerk.Speed));
            return Math.Max(10, d.BaseSeconds * Balance.ReferenceSpeed / speed);
        }

        public ActionResult Dispatch(int trainUid, string destinationId, RunKind run = RunKind.Standard)
        {
            var t = Train(trainUid);
            var d = GameDatabase.Destination(destinationId);
            if (t == null || d == null) return ActionResult.Fail("Unknown train or destination");
            var p = PreviewDispatch(t, d, run);
            if (!p.Possible) return ActionResult.Fail(p.Reason);
            if (!TrySpendFuel(p.Fuel)) return ActionResult.Fail("Not enough fuel");
            AddPassXp(Balance.PassXpDispatch);
            string crate = t.crate ? OpenCrateOn(t) : null; // never lose an unopened crate

            t.destinationId = d.Id;
            t.departedAt = Now;
            t.arrivesAt = Now + p.Seconds;
            WearTrip(ref t.wear, ref t.wearAt, t.durability);
            t.cargoId = d.ResourceId;
            t.cargoAmount = p.Amount;
            t.xpCargo = p.BaseAmount;
            t.storyRaw = StoryRawFor(p);
            if (StoryActive) EarnRenown(Stories.TripRenown(p.BaseAmount));
            _arrivalSeen.Remove(t.uid);
            State.stats.dispatches++;
            if (p.Set != null) State.stats.setRuns++;
            if (p.Run == RunKind.Express) State.stats.expressRuns++;
            if (p.Boom) State.stats.boomRuns++;
            if (p.Special) State.stats.specials++;
            RollTrip(t, p);
            ChainCombo(t);
            TrainDeparted?.Invoke(t);
            RaiseChanged();
            return ActionResult.Success(Name(t) + " departs for " + d.Name + (crate != null ? ". " + crate : ""));
        }

        /// <summary>Unload an arrived train. If the warehouse is short on space, the rest stays aboard.</summary>
        public ActionResult Unload(int trainUid)
        {
            var t = Train(trainUid);
            if (t == null) return ActionResult.Fail("Unknown train");
            if (t.IsIdle) return ActionResult.Fail("Nothing to unload");
            if (!HasArrived(t)) return ActionResult.Fail("Still on the line");

            CollectCurio(t, true); // unloaded in the moment before the tick that would have found it

            var cargoDef = GameDatabase.Resource(t.cargoId);
            if (cargoDef == null)
            {
                // Cargo this version doesn't know (an old or damaged save): bring the train home empty.
                t.destinationId = "";
                t.cargoId = "";
                t.cargoAmount = 0;
                RaiseChanged();
                return ActionResult.Success(Name(t) + " is back at the station");
            }
            if (cargoDef.IsPassenger) return UnloadPassengers(t);

            int moved = Math.Min(t.cargoAmount, WarehouseFree);
            if (moved <= 0 && t.cargoAmount > 0) return ActionResult.Fail("Warehouse is full! Upgrade it or use goods.");

            var res = GameDatabase.Resource(t.cargoId);
            State.inventory.Change(t.cargoId, moved);
            State.stats.collected.Change(t.cargoId, moved);
            CountRace(moved);
            t.cargoAmount -= moved;
            int xpMoved = t.xpCargo < 0 ? moved : Math.Min(moved, t.xpCargo);
            if (t.xpCargo >= 0) t.xpCargo -= xpMoved;
            if (xpMoved > 0) AddXp(Balance.XpForCargo(res, xpMoved));

            string msg = "+" + moved + " " + res.Name + UnloadStoryRaw(t);
            if (t.cargoAmount <= 0)
            {
                t.destinationId = "";
                t.cargoId = "";
                t.cargoAmount = 0;
            }
            else msg += " (warehouse full, " + t.cargoAmount + " left aboard)";
            RaiseChanged();
            return ActionResult.Success(msg);
        }

        public int FareFor(TrainState t)
        {
            var d = GameDatabase.Destination(t.destinationId);
            float mult = d != null ? d.Yield : 1;
            return (int)Math.Round(t.cargoAmount * Balance.FarePerPassenger * mult * (1 + CivicBonus(CivicEffect.Income) + EngineerValue(t, EngineerPerk.Fares)) * (1 + t.combo / 100f));
        }

        ActionResult UnloadPassengers(TrainState t)
        {
            int fare = FareFor(t);
            int pax = t.cargoAmount;
            string raw = UnloadStoryRaw(t);
            EarnCoins(fare);
            AddXp(Balance.XpForCargo(GameDatabase.Resource("passengers"), pax));
            State.stats.passengers += pax;
            t.destinationId = "";
            t.cargoId = "";
            t.cargoAmount = 0;
            RaiseChanged();
            return ActionResult.Success(pax + " passengers paid " + fare + " coins in fares" + raw);
        }

        public int TrainRushCost(TrainState t) { return Balance.RushCost(Remaining(t)); }

        public ActionResult RushTrain(int trainUid)
        {
            var t = Train(trainUid);
            if (t == null || !IsEnRoute(t)) return ActionResult.Fail("Train is not on a trip");
            var r = SpendNuggets(TrainRushCost(t));
            if (!r) return r;
            double shift = t.arrivesAt - Now;
            t.arrivesAt = Now;
            t.departedAt -= shift;
            RaiseChanged();
            return ActionResult.Success();
        }

        // ---------------------------------------------------------------- Rolling stock

        public bool IsLocoUnlocked(LocomotiveDef d) { return State.level >= d.UnlockLevel; }

        public ActionResult BuyLocomotive(string defId)
        {
            var d = GameDatabase.Locomotive(defId);
            if (d == null) return ActionResult.Fail("Unknown locomotive");
            if (!IsLocoUnlocked(d)) return ActionResult.Fail("Unlocks at level " + d.UnlockLevel);
            if (d.PriceCoins == 0 && d.PriceNuggets == 0) return ActionResult.Fail("That engine isn't for sale");
            if (State.trains.Count >= FleetCapacity) return ActionResult.Fail(FullText);
            if (!CanAfford(d.PriceCoins, null, d.PriceNuggets)) return ActionResult.Fail(MissingText(d.PriceCoins, null, d.PriceNuggets));
            Pay(d.PriceCoins, null, d.PriceNuggets);

            var train = new TrainState { uid = NewUid(), defId = d.Id, platform = FreePlatform() };
            State.trains.Add(train);
            RaiseLocomotiveAdded(train);
            RaiseChanged();
            return ActionResult.Success(d.Name + " joins your fleet!");
        }

        public bool IsWagonUnlocked(WagonDef d) { return State.level >= d.UnlockLevel; }

        public ActionResult BuyWagon(string defId, int attachToTrainUid = 0)
        {
            var d = GameDatabase.Wagon(defId);
            if (d == null) return ActionResult.Fail("Unknown wagon");
            if (!IsWagonUnlocked(d)) return ActionResult.Fail("Unlocks at level " + d.UnlockLevel);
            if (!CanAfford(d.PriceCoins, null)) return ActionResult.Fail(MissingText(d.PriceCoins, null));
            Pay(d.PriceCoins, null);
            var w = new WagonState { uid = NewUid(), defId = d.Id };
            State.wagons.Add(w);
            if (attachToTrainUid != 0)
            {
                var t = Train(attachToTrainUid);
                bool full = t != null && WagonsOf(t).Count >= GameDatabase.Locomotive(t.defId).Power;
                var r = full ? SwapWagon(w.uid, attachToTrainUid) : AttachWagon(w.uid, attachToTrainUid);
                if (!r) { RaiseChanged(); return ActionResult.Success(d.Name + " bought and sent to the depot (" + r.Message + ")"); }
            }
            RaiseChanged();
            return ActionResult.Success(d.Name + " bought");
        }

        /// <summary>Coins back for selling a wagon: half its price.</summary>
        public static int WagonSellPrice(WagonDef d) { return d.PriceCoins / 2; }

        /// <summary>How many of a wagon type the player owns, and how many of those sit in the depot.</summary>
        public int WagonsOwned(string defId) { return State.wagons.Count(w => w.defId == defId); }
        public int WagonsInDepot(string defId) { return State.wagons.Count(w => w.defId == defId && w.trainUid == 0); }

        /// <summary>Sells one wagon of this type from the depot (never one coupled to a train) for half its price.</summary>
        public ActionResult SellWagon(string defId)
        {
            var d = GameDatabase.Wagon(defId);
            if (d == null) return ActionResult.Fail("Unknown wagon");
            var w = State.wagons.FirstOrDefault(x => x.defId == defId && x.trainUid == 0);
            if (w == null) return ActionResult.Fail(WagonsOwned(defId) > 0 ? "Uncouple a " + d.Name + " first: only wagons in the depot can be sold" : "You don't have a " + d.Name);
            State.wagons.Remove(w);
            int coins = WagonSellPrice(d);
            EarnCoins(coins);
            RaiseChanged();
            return ActionResult.Success("Sold a " + d.Name + " for " + coins.ToString("#,0") + " coins");
        }

        public ActionResult AttachWagon(int wagonUid, int trainUid)
        {
            var w = State.wagons.FirstOrDefault(x => x.uid == wagonUid);
            var t = Train(trainUid);
            if (w == null || t == null) return ActionResult.Fail("Unknown wagon or train");
            if (!t.IsIdle) return ActionResult.Fail("Train must be at the station");
            if (w.trainUid != 0)
            {
                var other = Train(w.trainUid);
                if (other != null && !other.IsIdle) return ActionResult.Fail("That wagon is out on a trip");
            }
            var consist = WagonsOf(t);
            if (consist.Count >= GameDatabase.Locomotive(t.defId).Power) return ActionResult.Fail("Locomotive can't pull more wagons");
            w.trainUid = t.uid;
            w.slot = consist.Count == 0 ? 0 : consist.Max(x => x.slot) + 1;
            RaiseChanged();
            return ActionResult.Success();
        }

        /// <summary>Spare wagons in the depot that carry what a destination loads, the roomiest first.</summary>
        public List<WagonState> SpareWagonsFor(DestinationDef d)
        {
            var cargo = GameDatabase.Resource(d.ResourceId).Cargo;
            return DepotWagons().Where(w => GameDatabase.Wagon(w.defId).Cargo == cargo).OrderByDescending(w => WagonCapacity(GameDatabase.Wagon(w.defId))).ToList();
        }

        /// <summary>Makes a train at the station up for a destination from what stands in the depot: the roomiest wagons for its cargo, others only
        /// where there aren't enough. Wagons of other trains stay where they are. Returns how many were coupled.</summary>
        public int FitWagons(int trainUid, string destinationId)
        {
            var t = Train(trainUid);
            var d = GameDatabase.Destination(destinationId);
            if (t == null || d == null || !t.IsIdle) return 0;
            var cargo = GameDatabase.Resource(d.ResourceId).Cargo;
            var now = WagonsOf(t);
            int power = GameDatabase.Locomotive(t.defId).Power;
            bool Right(WagonState w) { return GameDatabase.Wagon(w.defId).Cargo == cargo; }
            var made = now.Where(Right).Concat(SpareWagonsFor(d)).OrderByDescending(w => WagonCapacity(GameDatabase.Wagon(w.defId))).Take(power).ToList(); // a tie keeps the one that is on
            int added = made.Count(w => w.trainUid != t.uid);
            if (added == 0) return 0;
            made.AddRange(now.Where(w => !Right(w)).Take(power - made.Count));
            foreach (var w in now) { w.trainUid = 0; w.slot = 0; }
            for (int i = 0; i < made.Count; i++) { made[i].trainUid = t.uid; made[i].slot = i; }
            RaiseChanged();
            return added;
        }

        /// <summary>The wagon a full train gives up for one of another type: the last that isn't of that type; null when all are.</summary>
        public WagonState WagonToSwap(TrainState t, string defId) { return WagonsOf(t).LastOrDefault(x => x.defId != defId); }

        /// <summary>Puts a wagon on a train in the place of one of another type, which goes to the depot.</summary>
        public ActionResult SwapWagon(int wagonUid, int trainUid)
        {
            var w = State.wagons.FirstOrDefault(x => x.uid == wagonUid);
            var t = Train(trainUid);
            if (w == null || t == null) return ActionResult.Fail("Unknown wagon or train");
            if (w.trainUid == t.uid) return ActionResult.Fail("That wagon is on this train");
            var off = WagonToSwap(t, w.defId);
            if (off == null) return ActionResult.Fail("Every wagon on this train is one already");
            if (w.trainUid != 0 && !Train(w.trainUid).IsIdle) return ActionResult.Fail("That wagon is out on a trip");
            int slot = off.slot;
            var r = DetachWagon(off.uid);
            if (r.Ok) r = AttachWagon(w.uid, trainUid);
            if (!r.Ok) return r;
            w.slot = slot;
            RaiseChanged();
            return ActionResult.Success(GameDatabase.Wagon(w.defId).Name + " in, " + GameDatabase.Wagon(off.defId).Name + " to the depot");
        }

        public ActionResult DetachWagon(int wagonUid)
        {
            var w = State.wagons.FirstOrDefault(x => x.uid == wagonUid);
            if (w == null) return ActionResult.Fail("Unknown wagon");
            var t = Train(w.trainUid);
            if (t != null && !t.IsIdle) return ActionResult.Fail("Train must be at the station");
            w.trainUid = 0;
            w.slot = 0;
            RaiseChanged();
            return ActionResult.Success();
        }

        public int LocoUpgradeCoins(TrainState t) { return Balance.LocoUpgradeCoins(GameDatabase.Locomotive(t.defId), t.level); }
        public ResourceAmount[] LocoUpgradeResources(TrainState t) { return Balance.LocoUpgradeResources(t.level); }

        public ActionResult UpgradeLocomotive(int trainUid)
        {
            var t = Train(trainUid);
            if (t == null) return ActionResult.Fail("Unknown train");
            if (t.level >= Balance.MaxLocoLevel) return ActionResult.Fail("Already at max level");
            int coins = LocoUpgradeCoins(t);
            var res = LocoUpgradeResources(t);
            if (!CanAfford(coins, res)) return ActionResult.Fail(MissingText(coins, res));
            Pay(coins, res);
            t.level++;
            AddXp(20 * t.level);
            RaiseChanged();
            return ActionResult.Success(Name(t) + " upgraded to level " + t.level);
        }
    }
}
