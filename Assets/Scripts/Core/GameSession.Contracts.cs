using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    public sealed partial class GameSession
    {
        static readonly string[] Clients =
        {
            "Widow McAllister", "Sheriff Barlow", "The Halvorsen Brothers", "Doc Pettibone", "Mayor Quill",
            "Two Rivers Trading Co.", "Cavalry Quartermaster", "Miss Adelaide's Hotel", "Prospector Gus",
            "The Union Telegraph Co.", "Reverend Ashby", "Captain Vance", "Golden Spur Saloon", "Territorial Survey",
            "Hollister & Sons", "The Iron Range Syndicate",
        };

        public int ContractSlots { get { return Balance.BaseContractSlots + (int)Math.Round(CivicBonus(CivicEffect.ContractSlot)); } }

        public double NextContractIn { get { return Math.Max(0, State.nextContractAt - Now); } }

        /// <summary>Resources the player can currently obtain: raw ones from unlocked outposts, goods from owned factories.</summary>
        public List<string> ObtainableResources()
        {
            var list = new List<string>();
            foreach (var d in GameDatabase.Destinations)
                if (IsDestinationUnlocked(d) && !d.IsTown && !list.Contains(d.ResourceId)) list.Add(d.ResourceId);
            foreach (var b in State.buildings)
            {
                var d = GameDatabase.Building(b.defId);
                if (d.Recipe != null && !list.Contains(d.Recipe.Output.id)) list.Add(d.Recipe.Output.id);
            }
            return list;
        }

        /// <summary>Ordinary orders on the board (the express telegram doesn't take a slot).</summary>
        public int RegularContracts { get { return State.contracts.Count(c => !c.express && !c.rush); } }

        bool FillContracts(bool force)
        {
            if (RegularContracts >= ContractSlots) return false;
            if (force)
            {
                // Fresh board: fill every slot at once.
                while (RegularContracts < ContractSlots) State.contracts.Add(GenerateContract());
                State.nextContractAt = Now + Balance.ContractRefreshSeconds;
                return true;
            }
            if (Now < State.nextContractAt) return false;
            // Afterwards orders trickle in one at a time, also while the app is closed.
            for (double at = State.nextContractAt; at <= Now && RegularContracts < ContractSlots; at += Balance.ContractRefreshSeconds) State.contracts.Add(GenerateContract());
            State.nextContractAt = Now + Balance.ContractRefreshSeconds;
            return true;
        }

        ContractState GenerateContract()
        {
            var rng = NextRng();
            var pool = ObtainableResources();
            int reqCount = pool.Count < 2 ? 1 : (rng.NextDouble() < Math.Min(0.65, 0.2 + State.level * 0.05) ? 2 : 1);
            var c = new ContractState { uid = NewUid(), client = Clients[rng.Next(Clients.Length)] };
            int value = 0;
            for (int i = 0; i < reqCount; i++)
            {
                string id;
                int guard = 0;
                do { id = pool[rng.Next(pool.Count)]; } while (c.requirements.Any(r => r.id == id) && ++guard < 20);
                if (c.requirements.Any(r => r.id == id)) break;
                var res = GameDatabase.Resource(id);
                double scale = res.Manufactured ? 2 + State.level * 0.9 : 8 + State.level * 3.2;
                int amt = Math.Max(2, (int)Math.Round(scale * (0.75 + rng.NextDouble() * 0.6)));
                // Never ask for more than a fraction of the warehouse.
                amt = Math.Min(amt, WarehouseCapacity / 3);
                c.requirements.Add(new ResourceAmount(id, amt));
                value += res.Value * amt;
            }
            c.rewardCoins = (int)Math.Round(value * 1.8 + 40);
            c.rewardXp = Math.Max(5, (int)Math.Round(value * 0.45));
            c.rewardNuggets = rng.NextDouble() < 0.15 ? 1 + rng.Next(3) : 0;
            if (rng.NextDouble() < Balance.ContractPartsChance)
            {
                var parts = Balance.PartsAt(State.level);
                c.rewardParts.Add(new ResourceAmount(parts[rng.Next(parts.Length)], 2 + rng.Next(2 + State.level / 2)));
            }
            return c;
        }

        public bool CanDeliver(ContractState c)
        {
            foreach (var r in c.requirements) if (Amount(r.id) < r.amount) return false;
            return true;
        }

        public ActionResult DeliverContract(int uid)
        {
            var c = State.contracts.FirstOrDefault(x => x.uid == uid);
            if (c == null) return ActionResult.Fail("Unknown contract");
            if (!CanDeliver(c)) return ActionResult.Fail(MissingText(0, c.requirements));
            if ((c.express || c.rush) && Now >= c.expiresAt) return ActionResult.Fail("Too late: that order has run out");
            Pay(0, c.requirements);
            EarnCoins(c.rewardCoins);
            State.nuggets += c.rewardNuggets;
            if (c.rewardParts != null) foreach (var p in c.rewardParts) State.inventory.Change(p.id, p.amount);
            AddXp(c.rewardXp);
            State.contracts.Remove(c);
            State.stats.contractsCompleted++;
            TickPledge();
            if (c.rush) State.stats.rushOrders++;
            if (c.express) State.stats.telegrams++;
            AddPassXp(Balance.PassXpContract);
            // A fresh order arrives shortly after a delivery; the next telegram after a gap.
            if (c.express) State.nextExpressAt = Now + Hooks.ExpressGap;
            else if (!c.rush) State.nextContractAt = Math.Min(State.nextContractAt, Now + 10);
            ContractCompleted?.Invoke(c);
            RaiseChanged();
            return ActionResult.Success(c.client + " pays " + c.rewardCoins + " coins");
        }

        /// <summary>
        /// The tutorial's last step needs an order the player can fill right away: when none can be delivered, a
        /// small one for planks (or timber) already in the warehouse is posted. Returns true when one was posted.
        /// </summary>
        public bool PostTutorialOrder()
        {
            if (State.contracts.Any(CanDeliver)) return false;
            string id = Amount("planks") >= 3 ? "planks" : Amount("timber") >= 5 ? "timber" : null;
            if (id == null) return false;
            int amount = id == "planks" ? 3 : 5;
            int value = GameDatabase.Resource(id).Value * amount;
            var c = new ContractState { uid = NewUid(), client = "Mayor Quill", rewardCoins = (int)Math.Round(value * 1.8 + 60), rewardXp = Math.Max(10, (int)Math.Round(value * 0.45)), rewardNuggets = 3 };
            c.requirements.Add(new ResourceAmount(id, amount));
            State.contracts.Insert(0, c);
            RaiseChanged();
            return true;
        }

        public ActionResult DiscardContract(int uid)
        {
            var c = State.contracts.FirstOrDefault(x => x.uid == uid);
            if (c == null) return ActionResult.Fail("Unknown contract");
            State.contracts.Remove(c);
            if (c.rush) { RaiseChanged(); return ActionResult.Success("Rush order turned down"); }
            if (c.express)
            {
                State.nextExpressAt = Now + Hooks.ExpressGap;
                RaiseChanged();
                return ActionResult.Success("Telegram declined");
            }
            State.nextContractAt = Now + Balance.ContractRefreshSeconds;
            RaiseChanged();
            return ActionResult.Success("Contract torn up. A new one arrives in " + (int)Balance.ContractRefreshSeconds / 60 + " min");
        }
    }
}
