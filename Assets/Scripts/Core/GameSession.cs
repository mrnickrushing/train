using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    public interface IClock { double Now { get; } }

    /// <summary>Clock you drive by hand — used by tests and by the offline simulator.</summary>
    public sealed class ManualClock : IClock
    {
        public double Now { get; set; }
        public ManualClock(double start = 1_000_000) { Now = start; }
        public void Advance(double seconds) { Now += seconds; }
    }

    public readonly struct ActionResult
    {
        public readonly bool Ok;
        public readonly string Message;
        ActionResult(bool ok, string msg) { Ok = ok; Message = msg; }
        public static ActionResult Success(string msg = null) { return new ActionResult(true, msg); }
        public static ActionResult Fail(string msg) { return new ActionResult(false, msg); }
        public static implicit operator bool(ActionResult r) { return r.Ok; }
        public override string ToString() { return (Ok ? "OK" : "FAIL") + (Message != null ? ": " + Message : ""); }
    }

    /// <summary>
    /// The whole simulation. Pure C# with no engine dependencies: the Unity layer only reads state,
    /// calls actions and listens to events. All timers are absolute timestamps, so progress made
    /// while the app is closed is applied automatically on the next Tick.
    /// </summary>
    public sealed partial class GameSession
    {
        public GameState State { get; private set; }
        readonly IClock _clock;

        /// <summary>Raised after any state mutation.</summary>
        public event Action Changed;
        public event Action<int> LeveledUp;
        public event Action<string> Notify;
        public event Action<TrainState> TrainArrived;
        public event Action<TrainState> TrainDeparted;
        public event Action<BuildingState> BuildingFinished;
        public event Action<BuildingState> ProductionFinished;
        public event Action<ContractState> ContractCompleted;
        /// <summary>A goal's reward was claimed (its id: g1-g5 are the first-launch guide).</summary>
        public event Action<string> GoalClaimed;
        /// <summary>A locomotive joined the fleet (bought, assembled from blueprints, or from a purchase).</summary>
        public event Action<TrainState> LocomotiveAdded;
        void RaiseLocomotiveAdded(TrainState t) { LocomotiveAdded?.Invoke(t); }

        readonly HashSet<int> _arrivalSeen = new HashSet<int>();
        readonly HashSet<int> _constructionSeen = new HashSet<int>();
        readonly HashSet<int> _productionSeen = new HashSet<int>();
        readonly List<CurioDef> _awayCurios = new List<CurioDef>();

        public double Now { get { return _clock.Now; } }

        public GameSession(GameState state, IClock clock)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Repair();
            // Anything already finished when the save was loaded is not "news".
            foreach (var t in State.trains)
                if (!t.IsIdle && Now >= t.arrivesAt)
                {
                    _arrivalSeen.Add(t.uid);
                    var found = CollectCurio(t, false); // finds made while the app was closed
                    if (found != null) _awayCurios.Add(found);
                }
            foreach (var b in State.buildings)
            {
                if (Now >= b.readyAt) _constructionSeen.Add(b.uid);
                if (IsProductionDone(b)) _productionSeen.Add(b.uid);
            }
            FillContracts(force: State.contracts.Count == 0 && State.nextContractAt <= 0);
            BuildAwayReport();
            if (Away == null) foreach (var c in _awayCurios) _news.Add("A train found a curio: " + c.Name + "! It's on display in the museum.");
        }

        /// <summary>Said at the next tick: things settled while nobody was listening yet (the save is loaded before the screens exist).</summary>
        readonly List<string> _news = new List<string>();

        public static GameState NewGame(double now, int seed)
        {
            var s = new GameState
            {
                coins = Balance.StartCoins,
                nuggets = Balance.StartNuggets,
                createdAt = now,
                lastSavedAt = now,
                rngSeed = seed,
                unlockedPlots = Balance.StartPlots,
                platforms = Balance.StartPlatforms,
            };
            var starter = new TrainState { uid = s.nextUid++, defId = "dusty", platform = 0 };
            s.trains.Add(starter);
            s.wagons.Add(new WagonState { uid = s.nextUid++, defId = "flatcar", trainUid = starter.uid, slot = 0 });
            s.wagons.Add(new WagonState { uid = s.nextUid++, defId = "hopper", trainUid = starter.uid, slot = 1 });
            s.buildings.Add(new BuildingState { uid = s.nextUid++, defId = "cabin", plot = 0, builtAt = now, readyAt = now, lastCollectAt = now });
            s.buildings.Add(new BuildingState { uid = s.nextUid++, defId = "cabin", plot = 1, builtAt = now, readyAt = now, lastCollectAt = now });
            s.inventory.Change("timber", 10);
            s.inventory.Change("rivets", 12);
            return s;
        }

        void Repair()
        {
            if (State.inventory == null) State.inventory = new List<ResourceAmount>();
            if (State.trains == null) State.trains = new List<TrainState>();
            if (State.wagons == null) State.wagons = new List<WagonState>();
            if (State.buildings == null) State.buildings = new List<BuildingState>();
            if (State.contracts == null) State.contracts = new List<ContractState>();
            if (State.goals == null) State.goals = new List<GoalProgress>();
            if (State.stats == null) State.stats = new Stats();
            if (State.stats.collected == null) State.stats.collected = new List<ResourceAmount>();
            if (State.stats.produced == null) State.stats.produced = new List<ResourceAmount>();
            if (State.settings == null) State.settings = new Settings();
            if (State.unlockedPlots < Balance.StartPlots) State.unlockedPlots = Balance.StartPlots;
            if (State.level < 1) State.level = 1;
            if (State.warehouseLevel < 1) State.warehouseLevel = 1;
            if (State.coins < 0) State.coins = 0;
            if (State.nuggets < 0) State.nuggets = 0;
            State.inventory.RemoveAll(r => r.amount <= 0 || GameDatabase.Resource(r.id) == null);
            State.trains.RemoveAll(t => t == null || GameDatabase.Locomotive(t.defId) == null);
            State.wagons.RemoveAll(w => w == null || GameDatabase.Wagon(w.defId) == null);
            State.buildings.RemoveAll(b => b == null || GameDatabase.Building(b.defId) == null);
            // Two things with one uid (a damaged save) would confuse every lookup: keep the first.
            var seen = new HashSet<int>();
            State.trains.RemoveAll(t => !seen.Add(t.uid));
            seen.Clear();
            State.wagons.RemoveAll(w => !seen.Add(w.uid));
            seen.Clear();
            State.buildings.RemoveAll(b => !seen.Add(b.uid));
            int maxUid = 0;
            foreach (var t in State.trains) maxUid = Math.Max(maxUid, t.uid);
            foreach (var w in State.wagons) maxUid = Math.Max(maxUid, w.uid);
            foreach (var b in State.buildings) maxUid = Math.Max(maxUid, b.uid);
            if (State.nextUid <= maxUid) State.nextUid = maxUid + 1;
            foreach (var t in State.trains)
            {
                if (t.destinationId == null) t.destinationId = "";
                if (t.cargoId == null) t.cargoId = "";
                if (t.level < 1) t.level = 1;
                if (t.level > Balance.MaxLocoLevel) t.level = Balance.MaxLocoLevel;
                // A trip to a place or with a cargo this version doesn't know: bring the train home empty.
                bool badTrip = !t.IsIdle && (GameDatabase.Destination(t.destinationId) == null || GameDatabase.Resource(t.cargoId) == null);
                if (badTrip || t.cargoAmount < 0)
                {
                    t.destinationId = "";
                    t.cargoId = "";
                    t.cargoAmount = 0;
                    t.crate = false;
                }
            }
            foreach (var w in State.wagons)
                if (w.trainUid != 0 && State.trains.All(t => t.uid != w.trainUid)) { w.trainUid = 0; w.slot = 0; }
            RepairMonetization();
            RepairDepth();
            RepairHooks();
            RepairFrontier();
            RepairChristmas();
            RepairPlatforms();
            RepairHaulage();
            RepairTrucks();
            RepairStory();
            RepairClock();
        }

        /// <summary>The clock was ahead and has been put right: everything stamped in that future would stand still until it comes
        /// round again. What was "since" becomes now; trips and jobs start now and take as long as they were meant to.</summary>
        void RepairClock()
        {
            double now = Now, late = now + 5;
            double Since(double at) { return at > late ? now : at; }
            double Next(double at, double gap) { return at > now + gap ? now + gap : at; }
            void Trip(ref double from, ref double to) { if (from > late) { to -= from - now; from = now; } }

            State.fuelAt = Since(State.fuelAt);
            State.lastOfferShownAt = Since(State.lastOfferShownAt);
            foreach (var t in State.trains) { t.wearAt = Since(t.wearAt); if (!t.IsIdle) Trip(ref t.departedAt, ref t.arrivesAt); }
            foreach (var h in State.haulers) { h.wearAt = Since(h.wearAt); if (!h.IsIdle) Trip(ref h.departedAt, ref h.arrivesAt); }
            foreach (var t in State.trucks) { t.wearAt = Since(t.wearAt); Trip(ref t.departedAt, ref t.returnsAt); }
            foreach (var b in State.buildings)
            {
                b.lastCollectAt = Since(b.lastCollectAt);
                Trip(ref b.builtAt, ref b.readyAt);
                if (b.queue != null && b.queue.Count > 0 && b.queue[0].startsAt > late) { double d = b.queue[0].startsAt - now; foreach (var j in b.queue) { j.startsAt -= d; j.endsAt -= d; } }
            }
            State.story.usedAt = Since(State.story.usedAt);
            foreach (var jobs in new[] { State.story.jobs, State.story.fitting })
                if (jobs.Count > 0 && jobs.Min(j => j.startsAt) > late) { double d = jobs.Min(j => j.startsAt) - now; foreach (var j in jobs) { j.startsAt -= d; j.endsAt -= d; } }
            State.platformReadyAt = Next(State.platformReadyAt, NextPlatformSeconds);
            State.nextContractAt = Next(State.nextContractAt, Balance.ContractRefreshSeconds);
            State.nextDeliveryAt = Next(State.nextDeliveryAt, Motor.DeliveryRefreshSeconds);
            State.nextExpressAt = Next(State.nextExpressAt, Hooks.ExpressGap + Hooks.ExpressSeconds);
            State.nextEventAt = Next(State.nextEventAt, Hooks.EventGapMax);
            State.nextPeddlerAt = Next(State.nextPeddlerAt, Frontier.PeddlerGapMax + Frontier.PeddlerStay);
            State.peddlerUntil = Next(State.peddlerUntil, Frontier.PeddlerStay);
            State.christmas.nextWishAt = Next(State.christmas.nextWishAt, Christmas.WishGap);
            State.comboUntil = Next(State.comboUntil, Frontier.ComboWindow);
            foreach (var c in State.contracts) c.expiresAt = Next(c.expiresAt, c.rush ? 86400 : Hooks.ExpressSeconds);
            State.events.RemoveAll(e => e.startsAt > now + Hooks.RumorMax + 5);
        }

        double _lastTick;

        // ---------------------------------------------------------------- Tick

        /// <summary>Call regularly (e.g. 4x per second). Emits completion events and refills contracts.</summary>
        public void Tick()
        {
            double now = Now;
            bool changed = false;
            if (now < _lastTick - 60) { RepairClock(); RepairDays(); changed = true; }
            _lastTick = now;
            foreach (var t in State.trains)
            {
                if (!t.IsIdle && now >= t.arrivesAt && _arrivalSeen.Add(t.uid))
                {
                    var d = GameDatabase.Destination(t.destinationId);
                    var res = GameDatabase.Resource(t.cargoId);
                    CollectCurio(t, true);
                    if (t.riskyClean && res != null) Notify?.Invoke(Name(t) + " ran the gauntlet and got through: " + t.cargoAmount + " " + res.Name + " aboard!");
                    else if (t.robbed > 0 && res != null) Notify?.Invoke("Bandits held up " + Name(t) + " and made off with " + t.robbed + " " + res.Name + "!");
                    else Notify?.Invoke(Name(t) + " is back from " + (d != null ? d.Name : "the line") + (t.crate ? " with a mystery crate!" : "!"));
                    TrainArrived?.Invoke(t);
                    changed = true;
                }
            }
            foreach (var b in State.buildings)
            {
                if (now >= b.readyAt && _constructionSeen.Add(b.uid))
                {
                    if (b.builtAt < b.readyAt) Notify?.Invoke(GameDatabase.Building(b.defId).Name + " is complete!");
                    BuildingFinished?.Invoke(b);
                    changed = true;
                }
                if (IsProductionDone(b) && _productionSeen.Add(b.uid))
                {
                    ProductionFinished?.Invoke(b);
                    changed = true;
                }
            }
            if (FillContracts(force: false)) changed = true;
            if (TickHooks()) changed = true;
            if (TickFrontier()) changed = true;
            if (TickChristmas()) changed = true;
            if (TickPlatforms()) changed = true;
            if (TickHaulage()) changed = true;
            if (TickTrucks()) changed = true;
            if (TickStory()) changed = true;
            int season = State.passSeason;
            RollSeason();
            if (season != State.passSeason) changed = true;
            if (_news.Count > 0) { foreach (var line in _news.ToList()) Notify?.Invoke(line); _news.Clear(); }
            if (changed) RaiseChanged();
        }

        void RaiseChanged() { Changed?.Invoke(); }

        // ---------------------------------------------------------------- Economy helpers

        public int Coins { get { return State.coins; } }
        public int Nuggets { get { return State.nuggets; } }
        public int Level { get { return State.level; } }
        public bool IsGoldenAge { get { return State.level >= Balance.GoldenAgeLevel; } }

        public int Amount(string resourceId) { return State.inventory.Get(resourceId); }
        public int WarehouseCapacity { get { return Balance.WarehouseCapacity(State.warehouseLevel); } }
        /// <summary>Workshop parts don't take warehouse space.</summary>
        public int WarehouseUsed
        {
            get
            {
                int t = 0;
                foreach (var r in State.inventory) { var d = GameDatabase.Resource(r.id); if (d == null || !d.IsPart) t += r.amount; }
                return t;
            }
        }
        public int WarehouseFree { get { return Math.Max(0, WarehouseCapacity - WarehouseUsed); } }

        public bool CanAfford(int coins, IEnumerable<ResourceAmount> resources, int nuggets = 0)
        {
            if (State.coins < coins || State.nuggets < nuggets) return false;
            if (resources != null)
                foreach (var r in resources) if (Amount(r.id) < r.amount) return false;
            return true;
        }

        string MissingText(int coins, IEnumerable<ResourceAmount> resources, int nuggets = 0)
        {
            var parts = new List<string>();
            if (State.coins < coins) parts.Add((coins - State.coins) + " coins");
            if (State.nuggets < nuggets) parts.Add((nuggets - State.nuggets) + " nuggets");
            if (resources != null)
                foreach (var r in resources)
                {
                    int have = Amount(r.id);
                    if (have < r.amount) parts.Add((r.amount - have) + " " + GameDatabase.Resource(r.id).Name);
                }
            return "Need " + string.Join(", ", parts);
        }

        void Pay(int coins, IEnumerable<ResourceAmount> resources, int nuggets = 0)
        {
            State.coins -= coins;
            State.nuggets -= nuggets;
            if (resources != null) foreach (var r in resources) State.inventory.Change(r.id, -r.amount);
        }

        void EarnCoins(int amount)
        {
            State.coins += amount;
            State.stats.coinsEarned += amount;
        }

        public void AddXp(int amount)
        {
            amount = (int)Math.Round(amount * (1 + CivicBonus(CivicEffect.Xp)));
            State.xp += amount;
            while (State.xp >= Balance.XpForNextLevel(State.level))
            {
                State.xp -= Balance.XpForNextLevel(State.level);
                State.level++;
                // Level-up perk: the tender is refilled.
                if (State.fuel < MaxFuel) { State.fuel = MaxFuel; State.fuelAt = Now; }
                State.nuggets += Balance.LevelUpNuggets(State.level);
                AddWrenches(Balance.LevelUpWrenches);
                if (WearOn) State.inventory.Change(Balance.Springs, Balance.LevelUpSprings);
                EarnCoins(Balance.LevelUpCoins(State.level));
                LeveledUp?.Invoke(State.level);
            }
        }

        public float LevelProgress { get { return (float)State.xp / Balance.XpForNextLevel(State.level); } }

        int NewUid() { return State.nextUid++; }

        // Deterministic RNG so the same seed always yields the same contracts.
        Random NextRng() { return new Random(unchecked(State.rngSeed * 486187739 + (State.rngCounter++) * 7919)); }

        // ---------------------------------------------------------------- Civic effects

        public float CivicBonus(CivicEffect fx)
        {
            float total = 0;
            foreach (var b in State.buildings)
            {
                if (!IsReady(b)) continue;
                var d = GameDatabase.Building(b.defId);
                if (d.Effect == fx) total += d.EffectValue * (fx == CivicEffect.ContractSlot ? Math.Min(b.level, Balance.MaxTelegraphLevel) : Balance.BuildingLevelMultiplier(b.level));
            }
            return total + ProjectPerk(fx) + AlbumPerk(fx) + ShelfPerk(fx) + CharterPerk(fx);
        }

        public int Population
        {
            get
            {
                int p = 0;
                foreach (var b in State.buildings)
                    if (IsReady(b)) p += (int)Math.Round(GameDatabase.Building(b.defId).Population * Balance.BuildingLevelMultiplier(b.level));
                return p;
            }
        }

        // ---------------------------------------------------------------- Goals

        public GoalDef CurrentGoal
        {
            get
            {
                foreach (var g in GameDatabase.Goals)
                    if (!State.goals.Any(p => p.goalId == g.Id && p.claimed)) return g;
                return null;
            }
        }

        public int GoalProgressValue(GoalDef g)
        {
            switch (g.Type)
            {
                case GoalType.DispatchTrains: return State.stats.dispatches;
                case GoalType.CollectResource: return State.stats.collected.Get(g.Target);
                case GoalType.ProduceResource: return State.stats.produced.Get(g.Target);
                case GoalType.ConstructBuilding: return State.buildings.Count(b => b.defId == g.Target);
                case GoalType.ReachLevel: return State.level;
                case GoalType.CompleteContracts: return State.stats.contractsCompleted;
                case GoalType.OwnLocomotives: return State.trains.Count;
                case GoalType.ReachPopulation: return Population;
            }
            return 0;
        }

        public bool IsGoalComplete(GoalDef g) { return GoalProgressValue(g) >= g.Count; }

        public ActionResult ClaimGoal()
        {
            var g = CurrentGoal;
            if (g == null) return ActionResult.Fail("No goal");
            if (!IsGoalComplete(g)) return ActionResult.Fail("Goal not complete yet");
            State.goals.Add(new GoalProgress { goalId = g.Id, claimed = true });
            EarnCoins(g.RewardCoins);
            State.nuggets += g.RewardNuggets;
            AddXp(g.RewardXp);
            GoalClaimed?.Invoke(g.Id);
            RaiseChanged();
            return ActionResult.Success("Goal complete: +" + g.RewardCoins + " coins");
        }

        // ---------------------------------------------------------------- Rush

        public ActionResult SpendNuggets(int amount)
        {
            if (State.nuggets < amount) return ActionResult.Fail("Need " + (amount - State.nuggets) + " more nuggets");
            State.nuggets -= amount;
            return ActionResult.Success();
        }
    }
}
