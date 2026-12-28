using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    // Story seasons: a new story, works and set of goods every 14 days, a new chapter and ranking round every three (midnight UTC, for everyone at once). Chapters are
    // delivered by the haulers (GameSession.Haulage) like territory projects. Content and tuning live in Stories.cs.
    public sealed partial class GameSession
    {
        /// <summary>The last delivery of a chapter arrived.</summary>
        public event Action<ChapterStory> StoryChapterFinished;
        /// <summary>A new season took over from the last one.</summary>
        public event Action<StorySeasonDef> StorySeasonStarted;

        void RepairStory()
        {
            if (State.story == null) State.story = new StoryState();
            if (State.storyPast == null) State.storyPast = new List<StoryState>();
            if (State.storyRuns == null) State.storyRuns = new List<int>();
            RepairRace();
            var x = State.story;
            if (x.claimedFree == null) x.claimedFree = new List<int>();
            if (x.claimedPremium == null) x.claimedPremium = new List<int>();
            if (x.chapters == null) x.chapters = new List<ProjectProgress>();
            if (x.shop == null) x.shop = new List<ResourceAmount>();
            if (x.jobs == null) x.jobs = new List<WorksJob>();
            if (x.report == null) x.report = "";
            if (x.upgrades == null) x.upgrades = new List<ResourceAmount>();
            if (x.fitting == null) x.fitting = new List<WorksJob>();
            x.medals = Math.Max(0, x.medals);
            x.used = Math.Max(0, x.used);
            if (x.run < 0) return;
            x.jobs.RemoveAll(j => j == null || StorySeason.Products.All(p => p.Id != j.productId));
            foreach (var j in x.jobs) if (j.amount <= 0) j.amount = StorySeason.Products.First(p => p.Id == j.productId).Recipe.Output.amount;
            x.fitting.RemoveAll(j => j == null || !WorksUpgradeIds.Contains(j.productId));
            x.chapters.RemoveAll(p => p == null || StorySeason.Chapters.All(c => c.Def.Id != p.id));
            foreach (var c in StorySeason.Chapters)
                if (x.chapters.All(p => p.id != c.Def.Id)) x.chapters.Add(new ProjectProgress { id = c.Def.Id });
            // A chapter that changed in an update must not point past its end, nor hold more than its order asks for.
            foreach (var p in x.chapters)
            {
                if (p.done) continue;
                var stages = Stories.Chapter(p.id).Def.Stages;
                p.stage = Math.Max(0, Math.Min(p.stage, stages.Length - 1));
                var st = stages[p.stage];
                p.delivered = Math.Max(0, Math.Min(p.delivered, Math.Min(st.Amount, st.Alt != null ? st.Alt.Amount : st.Amount) - 1));
            }
        }

        // ================================================================ Calendar

        double _serverAhead;
        bool _serverHeard;
        /// <summary>The app is asking the server for the time: no season or round turns over until it answers or gives up.</summary>
        public bool AwaitingServerTime { get; set; }

        /// <summary>The time the story calendar goes by: the server's when it has answered, so a phone's clock can't move it, and
        /// never before the last time the server gave.</summary>
        public double StoryNow { get { return Math.Max(Now + _serverAhead, State.serverSeen); } }

        public void ServerTime(double now)
        {
            _serverAhead = now - Now;
            _serverHeard = true;
            State.serverSeen = now;
            AwaitingServerTime = false;
            SettlePaydays();
        }

        int StoryDay { get { return (int)Math.Floor(StoryNow / 86400.0); } }
        int StoryRunToday { get { return Math.Max(0, (StoryDay - Stories.FirstDay) / Stories.SeasonDays); } }
        int StoryStartDay { get { return Stories.FirstDay + State.story.run * Stories.SeasonDays; } }

        public bool StoryUnlocked { get { return (State.level >= Stories.UnlockLevel || State.territory > 1) && PastTutorial; } }

        /// <summary>A season is running for this player: raw material comes home on the trains and the works is open.</summary>
        public bool StoryActive { get { return StoryUnlocked && State.story.run >= 0; } }

        /// <summary>The season on now (the one the calendar shows before the player has joined).</summary>
        public StorySeasonDef StorySeason { get { return Stories.At(State.story.run >= 0 ? State.story.run : StoryRunToday); } }

        public double StoryEndsIn { get { return Math.Max(0, (StoryStartDay + Stories.SeasonDays) * 86400.0 - StoryNow); } }

        // Ranking rounds: three days each from the season's first midnight; the season's end cuts the last one short.
        int StoryRoundToday { get { return Math.Max(0, Math.Min(Stories.Rounds - 1, (StoryDay - StoryStartDay) / Stories.RoundDays)); } }
        int StoryRoundDays { get { return Math.Min(Stories.RoundDays, Stories.SeasonDays - State.story.round * Stories.RoundDays); } }
        public double StoryRoundEndsIn { get { return Math.Max(0, (StoryStartDay + State.story.round * Stories.RoundDays + StoryRoundDays) * 86400.0 - StoryNow); } }
        double StoryRoundShare { get { return Math.Max(0, 1 - StoryRoundEndsIn / (StoryRoundDays * 86400.0)); } }

        /// <summary>Seconds until a chapter opens (0 = open).</summary>
        public double ChapterOpensIn(ChapterStory c)
        {
            return Math.Max(0, (StoryStartDay + Stories.OpensOnDay(c.Index)) * 86400.0 - StoryNow);
        }

        /// <summary>The unfinished chapter at the same place that has to be done before this one can start, or null.</summary>
        public ChapterStory ChapterWaitsFor(ChapterStory c)
        {
            var before = StorySeason.Chapters.LastOrDefault(x => x.Site == c.Site && x.Index < c.Index);
            return before != null && !Progress(before.Def.Id).done ? before : null;
        }

        public bool IsChapterOpen(ChapterStory c) { return StoryActive && StorySeason.Chapters.Contains(c) && ChapterOpensIn(c) <= 0 && ChapterWaitsFor(c) == null; }

        public IEnumerable<ChapterStory> OpenChapters { get { return StoryActive ? StorySeason.Chapters.Where(IsChapterOpen) : Enumerable.Empty<ChapterStory>(); } }

        /// <summary>The chapter to work on: the first open one that isn't finished, or null.</summary>
        public ChapterStory CurrentStoryChapter { get { return OpenChapters.FirstOrDefault(c => !Progress(c.Def.Id).done); } }

        /// <summary>The next chapter that hasn't opened yet, or null.</summary>
        public ChapterStory NextStoryChapter { get { return StoryActive ? StorySeason.Chapters.FirstOrDefault(c => ChapterOpensIn(c) > 0) : null; } }

        int _worksReady, _worksFitted;

        bool TickStory()
        {
            if (!StoryUnlocked) return false;
            int ready = WorksReady, fitted = WorksFitted;
            bool finished = ready > _worksReady || fitted > _worksFitted; // a batch came off a bench or an upgrade is done: the open board shows it
            _worksReady = ready; _worksFitted = fitted;
            if (AwaitingServerTime) return finished;
            int today = StoryRunToday, run = State.story.run;
            // Up to a day early is a phone whose clock runs ahead at the season's last midnight.
            if (run == today || (run == today + 1 && StoryStartDay * 86400.0 - StoryNow < 86400))
            {
                // Only ever forward: a clock set ahead and back can't play a round twice.
                if (StoryRoundToday <= State.story.round) return finished;
                string got = SettleStoryRound();
                if (got != null) State.story.report = "Leaderboard results\n" + StorySeason.Name + "\n" + got;
                State.story.round = StoryRoundToday;
                return true;
            }
            // Played long ago and no longer kept: the clock is far off, so the season stays as it is until the calendar is right.
            if (run >= 0 && State.storyRuns.Contains(today) && State.storyPast.All(p => p.run != today)) return finished;
            if (run >= 0) SettleStory(); // also when the clock went back: what was earned is still paid
            StartStory(today);
            return true;
        }

        const int PastStories = 4;

        void StartStory(int run)
        {
            var old = State.story;
            if (old.run >= 0) State.storyPast.Add(old);
            var back = State.storyPast.FirstOrDefault(p => p.run == run); // a season left early goes on where it was
            State.storyPast.Remove(back);
            while (State.storyPast.Count > PastStories) State.storyPast.RemoveAt(0);
            if (!State.storyRuns.Contains(run)) State.storyRuns.Add(run);
            State.story = back ?? new StoryState { run = run, level = State.level };
            State.story.medals = old.medals;
            State.story.extraSlots = old.extraSlots;
            State.story.report = old.report;
            foreach (var r in State.inventory.Where(r => GameDatabase.Resource(r.id)?.Season != null).ToList()) State.inventory.Change(r.id, -r.amount);
            foreach (var t in State.trains) t.storyRaw = Math.Max(0, t.storyRaw); // still aboard: it is the new season's material when unloaded
            RepairStory();
            State.story.round = StoryRoundToday;
            if (old.run < 0)
                State.inventory.Change(StorySeason.RawId, Math.Min(Stories.LateRawMax, (StoryDay - StoryStartDay) * Stories.LateRawPerDay));
            // The same theme comes round again: its story can be told again.
            if (back == null) foreach (var c in StorySeason.Chapters) { State.storySeen.Remove("pitch_" + c.Def.Id); State.storySeen.Remove("finale_" + c.Def.Id); State.storySeen.Remove("news_" + c.Def.Id); }
            StorySeasonStarted?.Invoke(StorySeason);
        }

        /// <summary>Pays out a season that ended: loads on the road, batches in the works (their material is spent), rewards not collected, the place
        /// on the board, and the leftover goods.</summary>
        void SettleStory()
        {
            var x = State.story;
            var season = StorySeason;
            foreach (var h in State.haulers)
                if (!h.IsIdle && Stories.Chapter(h.projectId) != null) ArriveHauler(h);
            CollectWorksJobs(true);
            var lines = new List<string>();
            int tiers = 0;
            for (int t = 1; t <= StoryTier; t++)
                foreach (bool premium in new[] { false, true })
                    if (CanClaimStory(t, premium)) { TakeStoryTier(t, premium); tiers++; }
            if (tiers > 0) lines.Add(tiers + " pass reward" + (tiers > 1 ? "s" : "") + " you hadn't collected");
            // An upgrade nobody can claim any more: its coins come back.
            int refund = x.fitting.Sum(j => Stories.Upgrade(season, j.productId, WorksSteps(j.productId), x.level).Coins);
            if (refund > 0) { State.coins += refund; lines.Add(refund.ToString("#,0") + " coins back for upgrades not claimed in time"); }
            x.fitting.Clear();
            string rank = SettleStoryRound();
            if (rank != null) lines.Add(rank);
            // Capped: the works must not become the best coin mill in the valley.
            int sold = Math.Min(Stories.MaxLeftoverCoins, State.inventory.Where(r => GameDatabase.Resource(r.id)?.Season != null).Sum(r => r.amount * GameDatabase.Resource(r.id).Value));
            if (sold > 0) { EarnCoins(sold); lines.Add("Leftover goods sold for " + sold.ToString("#,0") + " coins" + (sold == Stories.MaxLeftoverCoins ? " (the most a season pays)" : "")); }
            if (lines.Count > 0 && x.upgrades.Count > 0) lines.Add(season.WorksName + " has closed. The new season's works starts at level 1");
            x.report = lines.Count == 0 ? "" : "Season over\n" + season.Name + "\n" + string.Join("\n", lines);
        }

        /// <summary>Pays the place in the round being played and clears its score; null when nothing was earned in it or the
        /// server has yet to give the place.</summary>
        string SettleStoryRound()
        {
            var x = State.story;
            int earned = x.roundRenown, seen = x.seen;
            bool filed = x.filed && State.settings.onlineRace;
            x.roundRenown = 0;
            x.filed = false;
            x.seen = 0;
            if (earned <= 0 || x.round < x.paidRounds) return null;
            x.paidRounds = x.round + 1;
            // On the online board: the place comes from the server once everyone's score is in (RaceResult).
            if (filed) { State.raceDue.Add(new RaceDue { run = x.run, round = x.round, renown = earned, place = seen }); return null; }
            int place = Math.Max(seen, 1 + Stories.Rivals.Where((r, i) => Stories.RivalFinal(i, x.round) > earned).Count());
            return PayRound(place, Math.Max(place, Stories.Rivals.Length + 1));
        }

        /// <summary>Renown climbs the pass for the whole season and the ranking for the round.</summary>
        void EarnRenown(int n) { State.story.renown += n; State.story.roundRenown += n; }

        public static string Ordinal(int n)
        {
            int t = n % 100;
            return n + (t >= 11 && t <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th");
        }

        public void DismissStoryReport() { State.story.report = ""; RaiseChanged(); }

        // ================================================================ Chapters

        /// <summary>The stage as it stands: at a choice, the need the player picked (the first one until they do).</summary>
        public ProjectStage StageOf(ProjectDef def, ProjectProgress pr)
        {
            var st = def.Stages[pr.stage];
            return st.Alt != null && pr.pick == 2 ? st.Alt : st;
        }

        public bool MustChoose(ProjectDef def, ProjectProgress pr) { return !pr.done && def.Stages[pr.stage].Alt != null && pr.pick == 0; }

        /// <summary>Picks which of a stage's two needs to meet (1 or 2). It can't be changed afterwards.</summary>
        public ActionResult ChooseStage(string chapterId, int pick)
        {
            var c = Stories.Chapter(chapterId);
            if (c == null || !IsChapterOpen(c)) return ActionResult.Fail("That chapter isn't open");
            var pr = Progress(chapterId);
            if (!MustChoose(c.Def, pr) || pick < 1 || pick > 2) return ActionResult.Fail("Nothing to choose here");
            pr.pick = pick;
            RaiseChanged();
            return ActionResult.Success(StageOf(c.Def, pr).Label);
        }

        void CreditStage(ProjectStage stage, ProjectProgress pr)
        {
            EarnRenown(stage.Renown);
            State.story.medals += stage.Medals;
            if (stage.Bonus != null) Apply(stage.Bonus);
            pr.pick = 0;
        }

        /// <summary>Raw material a train brings home from a trip, beside its load.</summary>
        public int StoryRawFor(DispatchPreview p)
        {
            if (!StoryActive) return 0;
            return (int)Math.Round(Math.Min(Stories.RawMax, Stories.RawMin + p.BaseAmount / Stories.RawPerLoad) * (State.story.premium ? Stories.PremiumRaw : 1));
        }

        /// <summary>Takes the season's material off an unloading train; "" when it carries none.</summary>
        string UnloadStoryRaw(TrainState t)
        {
            int n = t.storyRaw;
            t.storyRaw = 0;
            if (n <= 0 || !StoryActive) return "";
            State.inventory.Change(StorySeason.RawId, n);
            return ", +" + n + " " + GameDatabase.Resource(StorySeason.RawId).Name;
        }

        // ================================================================ The works

        public int WorksSlots { get { int l = StoryWorksLevel; return Stories.BaseSlots + (l >= Stories.SlotLevelA ? 1 : 0) + (l >= Stories.SlotLevelB ? 1 : 0) + State.story.extraSlots; } }
        public int WorksUses { get { return Stories.Uses + WorksSteps(Stories.Durability) + (State.story.premium ? Stories.PremiumUses : 0); } }

        int WorksMended { get { return (int)Math.Max(0, Math.Floor((Now - State.story.usedAt) / WorksMendSeconds)); } }
        /// <summary>How long the works takes to recover one batch by itself.</summary>
        public double WorksMendSeconds { get { return 60.0 * (Stories.MendMinutes - Stories.MendStepMinutes * WorksSteps(Stories.Mend)); } }
        public int WorksUsesLeft { get { return Math.Max(0, WorksUses - Math.Max(0, State.story.used - WorksMended)); } }
        /// <summary>Seconds until the works recovers one more batch (0 = in full repair).</summary>
        public double WorksMendsIn
        {
            get
            {
                if (State.story.used - WorksMended <= 0) return 0;
                return WorksMendSeconds - (Now - State.story.usedAt) % WorksMendSeconds;
            }
        }

        /// <summary>Goods a batch started now comes out as.</summary>
        public int WorksBatch(WorksProduct p) { return p.Batch(WorksSteps(p.Id)); }
        public double WorksSeconds(WorksProduct p) { return p.Recipe.Seconds * Stories.WorksTime(StoryWorksLevel); }
        public int WorksReady { get { return State.story.jobs.Count(j => Now >= j.endsAt); } }

        public string CantProduceStory(WorksProduct p)
        {
            if (!StoryActive) return "The works opens at level " + Stories.UnlockLevel;
            if (StoryWorksLevel < p.WorksLevel) return "Needs works level " + p.WorksLevel;
            if (State.story.jobs.Count >= WorksSlots) return WorksReady > 0 ? "Collect the finished goods first" : "Every slot is busy";
            if (WorksUsesLeft <= 0) return "The works needs repair";
            return CanAfford(0, p.Recipe.Inputs) ? null : MissingText(0, p.Recipe.Inputs);
        }

        public ActionResult ProduceStory(string productId)
        {
            var p = StorySeason.Products.FirstOrDefault(x => x.Id == productId);
            if (p == null) return ActionResult.Fail("The works doesn't make that");
            string why = CantProduceStory(p);
            if (why != null) return ActionResult.Fail(why);
            Pay(0, p.Recipe.Inputs);
            var s = State.story;
            BookMending();
            s.used++;
            double start = s.jobs.Count == 0 ? Now : Math.Max(Now, s.jobs[s.jobs.Count - 1].endsAt);
            s.jobs.Add(new WorksJob { productId = productId, amount = WorksBatch(p), startsAt = start, endsAt = start + WorksSeconds(p) });
            RaiseChanged();
            return ActionResult.Success(WorksBatch(p) + " " + GameDatabase.Resource(productId).Name + " on the bench");
        }

        string CollectWorksJobs(bool all)
        {
            var got = new List<ResourceAmount>();
            foreach (var j in State.story.jobs.Where(j => all || Now >= j.endsAt).ToList())
            {
                var p = StorySeason.Products.First(x => x.Id == j.productId);
                State.inventory.Change(p.Id, j.amount);
                State.stats.produced.Change(p.Id, j.amount);
                got.Change(p.Id, j.amount);
                EarnRenown(Stories.RenownPerBatch);
                State.story.jobs.Remove(j);
            }
            return string.Join(", ", got.Select(r => "+" + r.amount + " " + GameDatabase.Resource(r.id).Name));
        }

        public ActionResult CollectWorks()
        {
            string got = CollectWorksJobs(false);
            if (got == "") return ActionResult.Fail("Nothing is finished yet");
            RaiseChanged();
            return ActionResult.Success(got);
        }

        public int WorksRushCost { get { var j = State.story.jobs; return j.Count == 0 ? 0 : Balance.RushCost(Math.Max(0, j[j.Count - 1].endsAt - Now)); } }

        /// <summary>Finishes everything on the benches.</summary>
        public ActionResult RushWorks()
        {
            if (State.story.jobs.All(j => Now >= j.endsAt)) return ActionResult.Fail("Nothing is being made");
            var r = SpendNuggets(WorksRushCost);
            if (!r) return r;
            foreach (var j in State.story.jobs) { j.startsAt = Math.Min(j.startsAt, Now); j.endsAt = Math.Min(j.endsAt, Now); }
            RaiseChanged();
            return ActionResult.Success();
        }

        public ActionResult RepairWorks()
        {
            BookMending();
            if (State.story.used <= 0) return ActionResult.Fail("The works is in fine shape");
            if (State.wrenches <= 0) return ActionResult.Fail("No wrench in the toolbox");
            State.wrenches--;
            State.story.used--;
            State.stats.repairs++;
            RaiseChanged();
            return ActionResult.Success("Durability " + WorksUsesLeft + " / " + WorksUses);
        }

        /// <summary>Takes the repair so far off the count, before the next batch or a quicker repair time.</summary>
        void BookMending()
        {
            var s = State.story;
            int mended = WorksMended;
            if (s.used - mended <= 0) { s.used = 0; s.usedAt = Now; }
            else { s.used -= mended; s.usedAt += mended * WorksMendSeconds; }
        }

        // ---- upgrades: paid for, fitted by one of the crews over time, then claimed

        public IEnumerable<string> WorksUpgradeIds { get { return new[] { Stories.Durability, Stories.Mend }.Concat(StorySeason.Products.Select(p => p.Id)); } }
        int WorksSteps(string id) { return State.story.upgrades.Get(id); }
        /// <summary>One, and one more for every upgrade fitted.</summary>
        public int StoryWorksLevel { get { return 1 + State.story.upgrades.Sum(u => u.amount); } }
        public WorksUpgrade WorksUpgradeOf(string id) { return Stories.Upgrade(StorySeason, id, WorksSteps(id), State.story.level); }
        /// <summary>The upgrade being fitted (or waiting to be claimed), or null.</summary>
        public WorksJob Fitting(string id) { return State.story.fitting.FirstOrDefault(j => j.productId == id); }
        /// <summary>Upgrades finished and waiting to be claimed.</summary>
        public int WorksFitted { get { return State.story.fitting.Count(j => Now >= j.endsAt); } }

        public string CantUpgradeWorks(string id)
        {
            if (!StoryActive) return "The works opens at level " + Stories.UnlockLevel;
            if (!WorksUpgradeIds.Contains(id)) return "Unknown upgrade";
            var p = StorySeason.Products.FirstOrDefault(x => x.Id == id);
            if (p != null && StoryWorksLevel < p.WorksLevel) return "Needs works level " + p.WorksLevel;
            var u = WorksUpgradeOf(id);
            if (u.Full) return "Fully upgraded";
            if (Fitting(id) != null) return "Already being fitted";
            if (State.story.fitting.Count >= Stories.WorksCrews) return WorksFitted > 0 ? "Claim the finished upgrade first" : "Both crews are busy";
            var raw = new[] { new ResourceAmount(StorySeason.RawId, u.Raw) };
            return CanAfford(u.Coins, raw) ? null : MissingText(u.Coins, raw);
        }

        public ActionResult UpgradeWorks(string id)
        {
            string why = CantUpgradeWorks(id);
            if (why != null) return ActionResult.Fail(why);
            var u = WorksUpgradeOf(id);
            Pay(u.Coins, new[] { new ResourceAmount(StorySeason.RawId, u.Raw) });
            State.story.fitting.Add(new WorksJob { productId = id, startsAt = Now, endsAt = Now + u.Seconds });
            RaiseChanged();
            return ActionResult.Success("A crew is on it");
        }

        public int FittingRushCost(string id) { var j = Fitting(id); return j == null ? 0 : Balance.RushCost(Math.Max(0, j.endsAt - Now)); }

        public ActionResult RushWorksUpgrade(string id)
        {
            var j = Fitting(id);
            if (j == null || Now >= j.endsAt) return ActionResult.Fail("Nothing is being fitted");
            var r = SpendNuggets(FittingRushCost(id));
            if (!r) return r;
            j.endsAt = Now;
            RaiseChanged();
            return ActionResult.Success();
        }

        public ActionResult ClaimWorksUpgrade(string id)
        {
            var j = Fitting(id);
            if (j == null || Now < j.endsAt) return ActionResult.Fail("Not finished yet");
            BookMending();
            State.story.fitting.Remove(j);
            State.story.upgrades.Change(id, 1);
            RaiseChanged();
            return ActionResult.Success(StorySeason.WorksName + " is now level " + StoryWorksLevel);
        }

        public ActionResult BuyWorksSlot()
        {
            if (State.story.extraSlots > 0) return ActionResult.Fail("You already have the extra bench");
            var r = SpendNuggets(Stories.SlotNuggets);
            if (!r) return r;
            State.story.extraSlots = 1;
            RaiseChanged();
            return ActionResult.Success("A new bench, yours in every season");
        }

        // ================================================================ Pass

        public int StoryTier { get { return Math.Min(Stories.Tiers, State.story.renown / Stories.RenownPerTier); } }

        public bool CanClaimStory(int tier, bool premium)
        {
            if (tier < 1 || tier > StoryTier || (premium && !State.story.premium)) return false;
            return !(premium ? State.story.claimedPremium : State.story.claimedFree).Contains(tier);
        }

        public int StoryClaimable
        {
            get
            {
                int n = 0;
                for (int t = 1; t <= StoryTier; t++) n += (CanClaimStory(t, false) ? 1 : 0) + (CanClaimStory(t, true) ? 1 : 0);
                return n;
            }
        }

        string TakeStoryTier(int tier, bool premium)
        {
            (premium ? State.story.claimedPremium : State.story.claimedFree).Add(tier);
            var t = Stories.Tier(tier);
            return Apply(premium ? t.Premium : t.Free);
        }

        public ActionResult ClaimStory(int tier, bool premium)
        {
            if (!CanClaimStory(tier, premium)) return ActionResult.Fail(premium && !State.story.premium ? "Part of the premium pass" : "Not reached yet");
            string got = TakeStoryTier(tier, premium);
            RaiseChanged();
            return ActionResult.Success(got);
        }

        public ActionResult BuyStoryPremium()
        {
            if (!StoryActive) return ActionResult.Fail("Opens at level " + Stories.UnlockLevel);
            if (State.story.premium) return ActionResult.Fail("You already have it");
            var r = SpendNuggets(Stories.PremiumNuggets);
            if (!r) return r;
            State.story.premium = true;
            RaiseChanged();
            return ActionResult.Success("Premium pass active until the season ends");
        }

        // ================================================================ Shop and rivals

        public int StoryStock(StoryShopItem i) { return i.Stock - State.story.shop.Get(i.Id); }

        public ActionResult BuyStoryItem(string id)
        {
            var i = Stories.Shop.FirstOrDefault(x => x.Id == id);
            if (i == null || !StoryActive) return ActionResult.Fail("Not for sale");
            if (StoryStock(i) <= 0) return ActionResult.Fail("Sold out this season");
            if (State.story.medals < i.Medals) return ActionResult.Fail("Need " + (i.Medals - State.story.medals) + " more medallions");
            State.story.medals -= i.Medals;
            State.story.shop.Change(i.Id, 1);
            string got = Apply(i.Grant(StorySeason));
            RaiseChanged();
            return ActionResult.Success(got);
        }

        /// <summary>A game-run rival's renown in this round so far (index into <see cref="Stories.Rivals"/>).</summary>
        int RivalRenown(int rival, double share) { return (int)(Stories.RivalFinal(rival, State.story.round) * Math.Pow(share, Stories.Rivals[rival].Pace)); }
    }
}
