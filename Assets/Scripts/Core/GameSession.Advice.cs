using System.Linq;

namespace Ironhorse.Core
{
    public enum AdviceKind { Unload, WarehouseFull, Deliver, Payday, CollectGoods, DailyTask, LayPlatform, Dispatch, Rent, CollectTruck, SendTruck, CollectWorks, MakeStory, HaulStory }

    /// <summary>The one thing worth doing right now, for the HUD's next-step button.</summary>
    public sealed class Advice
    {
        public AdviceKind Kind;
        /// <summary>Short verb phrase for the button ("Unload Dusty").</summary>
        public string Text;
        /// <summary>What it pays or why, under the verb ("+40 timber"), may be empty.</summary>
        public string Detail = "";
        /// <summary>Train, building or contract uid the advice is about (0 when none).</summary>
        public int Uid;
        /// <summary>Resource id for the button's icon, or null.</summary>
        public string Icon;
    }

    public sealed partial class GameSession
    {
        /// <summary>
        /// The most useful next step, or null when there's nothing to do but wait. Money waiting to be picked up
        /// comes first (trains home, orders you can fill, payday, finished goods), then what keeps the railroad
        /// moving (a free platform, idle trains, a truck order that's ready to go), then rent piling up.
        /// </summary>
        public Advice NextAction()
        {
            bool Fits(TrainState t) { var r = GameDatabase.Resource(t.cargoId); return r == null || r.IsPassenger || t.cargoAmount <= 0 || WarehouseFree > 0; }
            var home = State.trains.Where(HasArrived).OrderBy(t => Fits(t) ? 0 : 1).ThenBy(t => t.arrivesAt).FirstOrDefault();
            if (home != null)
            {
                var res = GameDatabase.Resource(home.cargoId);
                if (Fits(home))
                    return new Advice { Kind = AdviceKind.Unload, Uid = home.uid, Icon = res != null ? res.Id : null, Text = "Unload " + ShortName(home),
                                        Detail = (res != null && home.cargoAmount > 0 ? "+" + home.cargoAmount + " " + res.Name : "")
                                            + (StoryActive && home.storyRaw > 0 ? ", +" + home.storyRaw + " " + GameDatabase.Resource(StorySeason.RawId).Name : "") };
                if (!State.contracts.Any(CanDeliver)) return new Advice { Kind = AdviceKind.WarehouseFull, Text = "Warehouse full", Detail = ShortName(home) + " can't unload: upgrade or sell goods" };
            }

            var truckBack = State.trucks.Where(TruckBack).OrderBy(t => t.returnsAt).FirstOrDefault();
            if (truckBack != null)
                return new Advice { Kind = AdviceKind.CollectTruck, Uid = truckBack.uid, Text = TruckName(truckBack) + " is back",
                                    Detail = "+" + truckBack.job.rewardCoins.ToString("#,0") + " coins" };

            var order = State.contracts.Where(CanDeliver).OrderByDescending(c => c.express).ThenByDescending(c => c.rewardCoins).FirstOrDefault();
            if (order != null)
                return new Advice { Kind = AdviceKind.Deliver, Uid = order.uid, Text = "Fill " + order.client + "'s order",
                                    Icon = order.requirements.Count > 0 ? order.requirements[0].id : null, Detail = "+" + order.rewardCoins + " coins" + (order.express ? " · express" : "") };

            if (PastTutorial && CanClaimPayday) return new Advice { Kind = AdviceKind.Payday, Text = "Collect payday", Detail = "Day " + PaydayDay + " of " + Hooks.PaydayDays };

            foreach (var b in State.buildings)
            {
                var d = GameDatabase.Building(b.defId);
                if (d == null || d.Recipe == null) continue;
                int done = FinishedJobs(b);
                if (done == 0) continue;
                int amount = d.Recipe.Output.amount * done;
                if (WarehouseFree < amount) continue;
                var r = GameDatabase.Resource(d.Recipe.Output.id);
                return new Advice { Kind = AdviceKind.CollectGoods, Uid = b.uid, Icon = d.Recipe.Output.id, Text = "Collect at the " + d.Name,
                                    Detail = "+" + amount + " " + (r != null ? r.Name : d.Recipe.Output.id) };
            }

            var story = StoryAdvice();
            if (story != null) return story;

            if (PastTutorial && State.dailyTasks.Count > 0 && DailyClaimable > 0) return new Advice { Kind = AdviceKind.DailyTask, Text = "Claim a daily reward", Detail = "Dispatcher's board" };

            if (CanLayPlatform().Ok)
                return new Advice { Kind = AdviceKind.LayPlatform, Text = "Lay platform " + (PlatformsBuilt + 1), Detail = "Room for one more engine" };

            var idle = State.trains.Where(t => t.IsIdle && WagonsOf(t).Count > 0 && GameDatabase.Destinations.Any(d => PreviewDispatch(t, d).Possible)).OrderBy(t => t.platform).FirstOrDefault();
            if (idle != null) return new Advice { Kind = AdviceKind.Dispatch, Uid = idle.uid, Text = "Send " + ShortName(idle) + " out", Detail = StoryActive ? "Brings home " + GameDatabase.Resource(StorySeason.RawId).Name + " too" : "Idle at platform " + (idle.platform + 1) };

            TruckState truck;
            var job = BestDelivery(out truck);
            if (job != null)
            {
                var c = Motor.Customer(job.customerId);
                return new Advice { Kind = AdviceKind.SendTruck, Uid = job.uid, Icon = job.resourceId, Text = "Truck " + job.amount + " " + GameDatabase.Resource(job.resourceId).Name + " to " + c.Short,
                                    Detail = "+" + job.rewardCoins.ToString("#,0") + " coins · " + TruckName(truck) };
            }

            var full = State.buildings.FirstOrDefault(b => PendingRent(b) > 0 && Now - b.lastCollectAt >= RentStorageSeconds);
            if (full != null)
            {
                int total = State.buildings.Sum(PendingRent);
                return new Advice { Kind = AdviceKind.Rent, Text = "Collect rent", Detail = "+" + total + " coins waiting" };
            }
            return null;
        }

        /// <summary>The open chapter's order, a step at a time: collect it at the works, haul it to the site, or make it.</summary>
        Advice StoryAdvice()
        {
            if (!StoryActive) return null;
            if (WorksReady > 0)
            {
                string made = State.story.jobs.First(j => Now >= j.endsAt).productId;
                return new Advice { Kind = AdviceKind.CollectWorks, Icon = made, Text = "Collect " + GameDatabase.Resource(made).Name, Detail = "At the " + StorySeason.WorksName };
            }
            var ch = CurrentStoryChapter;
            if (ch == null) return null;
            var pr = Progress(ch.Def.Id);
            if (MustChoose(ch.Def, pr) || StillToSend(ch.Def.Id) <= 0) return null;
            string id = StageOf(ch.Def, pr).ResourceId, name = GameDatabase.Resource(id).Name;
            int load; double secs;
            if (State.haulers.Any(h => CantHaul(h, ch.Def.Id, out load, out secs) == null))
                return new Advice { Kind = AdviceKind.HaulStory, Icon = id, Text = "Haul " + name, Detail = "To " + ch.Def.Name };
            var p = StorySeason.Products.FirstOrDefault(x => x.Id == id);
            if (p == null || Amount(id) >= StillToSend(ch.Def.Id) || State.story.jobs.Any(j => j.productId == id) || CantProduceStory(p) != null) return null;
            return new Advice { Kind = AdviceKind.MakeStory, Icon = id, Text = "Make " + name, Detail = "For " + ch.Def.Name };
        }
    }
}
