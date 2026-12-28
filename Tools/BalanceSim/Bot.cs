// Balance simulator: a bot plays Ironhorse Frontier's game logic for a month of short daily sessions
// and prints how fast it levels and how many coins, nuggets and blueprints it collects.
//
//   dotnet run --project Tools/BalanceSim/current          # today's logic (HOOKS defined)
//   dotnet run --project Tools/BalanceSim/baseline         # the logic before the daily hooks
//   BALANCE_SAVE_OUT=/abs/save.json dotnet run --project Tools/BalanceSim/current -- 60 1
//                                     # also writes seed 1's game as a save the Editor loads (for store shots)
//
//   BOT=casual dotnet run --project Tools/BalanceSim/current -c Release "-p:BotExtra=STORY%3BWAVES" -- 29 3
//                                     # plays the story seasons too and prints how each chapter went (BOT=casual: two short sessions)
//   PAY=2600/260/1 ...                # a paying player: nuggets / wrenches bought at the start of every season, and the premium
//                                     # pass; spends them on whatever holds the story up. PAY=0/0/0 spends only what play earns.
//
// The bot plays like an engaged free player: five 12-minute sessions a day, everything collected,
// every train kept busy, every free reward claimed, nuggets never spent.
using System;
using System.Collections.Generic;
using System.Linq;
using Ironhorse.Core;

static class Program
{
    static ManualClock _clock;
    static GameSession S;
    static int _nuggetsSeen, _nuggetsEarned, _blueprintsEarned, _locosBuilt;
    static readonly Dictionary<string, int> _bpSeen = new Dictionary<string, int>();
    static readonly Dictionary<string, int> _sources = new Dictionary<string, int>();
    static int _jobs;
    static readonly Dictionary<string, int> _missed = new Dictionary<string, int>();
#if HOOKS
    static int _lastDay = -1;
    static List<DailyTask> _yesterday;
#endif

    /// <summary>Runs an action and books the nuggets ("n:") and blueprints ("bp:") it gave under a label.</summary>
    static void Src(string label, Action a)
    {
        int n = S.State.nuggets, bp = S.State.blueprints.Total() + S.State.trains.Count * 100;
        long xp = TotalXp(), coins = S.State.stats.coinsEarned;
        a();
        AddBig("c:" + label, S.State.stats.coinsEarned - coins);
        AddBig("xp:" + label, TotalXp() - xp);
        Add("n:" + label, S.State.nuggets - n);
        Add("bp:" + label, S.State.blueprints.Total() + S.State.trains.Count * 100 - bp);
    }

    static long TotalXp()
    {
        long t = S.State.xp;
        for (int l = 1; l < S.State.level; l++) t += Balance.XpForNextLevel(l);
        return t;
    }

    static readonly Dictionary<string, long> _xp = new Dictionary<string, long>();

    static void AddBig(string k, long v)
    {
        if (v <= 0) return;
        long have;
        _xp.TryGetValue(k, out have);
        _xp[k] = have + v;
    }

    static void Add(string k, int v)
    {
        if (v <= 0 || v >= 100) return;
        int have;
        _sources.TryGetValue(k, out have);
        _sources[k] = have + v;
    }

    static void Main(string[] args)
    {
        int days = args.Length > 0 ? int.Parse(args[0]) : 30;
        int seeds = args.Length > 1 ? int.Parse(args[1]) : 3;
        var results = new List<List<string>>();
        for (int seed = 1; seed <= seeds; seed++)
        {
            results.Add(Run(days, seed));
            var saveOut = Environment.GetEnvironmentVariable("BALANCE_SAVE_OUT");
            if (seed == 1 && !string.IsNullOrEmpty(saveOut))
                System.IO.File.WriteAllText(saveOut, System.Text.Json.JsonSerializer.Serialize(S.State,
                    new System.Text.Json.JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true }));
            var stt = S.State.stats;
            Console.WriteLine("seed " + seed + " totals: dispatches " + stt.dispatches + ", contracts " + stt.contractsCompleted + ", passengers " + stt.passengers + ", produced " + stt.produced.Total() + ", collected " + stt.collected.Total()
#if HOOKS
                + ", crates " + S.State.cratesOpened + ", events " + stt.eventsDone + ", daily jobs claimed " + _jobs + ", missed " + string.Join("/", _missed.Select(k => k.Key + " " + k.Value))
#endif
            );
            long all = _xp.Where(k => k.Key.StartsWith("xp:")).Sum(k => k.Value);
            long allc = _xp.Where(k => k.Key.StartsWith("c:")).Sum(k => k.Value);
            Console.WriteLine("seed " + seed + " coins: " + string.Join(", ", _xp.Where(k => k.Key.StartsWith("c:")).OrderByDescending(k => k.Value).Take(10).Select(k => k.Key.Substring(2) + " " + (100 * k.Value / Math.Max(1, allc)) + "%")));
            Console.WriteLine("seed " + seed + " xp: " + string.Join(", ", _xp.Where(k => k.Key.StartsWith("xp:")).OrderByDescending(k => k.Value).Take(10).Select(k => k.Key.Substring(3) + " " + (100 * k.Value / Math.Max(1, all)) + "%")));
            Console.WriteLine("seed " + seed + ": " + string.Join(", ", _sources.OrderByDescending(k => k.Value).Select(k => k.Key + " " + k.Value)));
        }
        Console.WriteLine("day | level | coins earned | nuggets earned | blueprints | locos | pop");
        for (int i = 0; i < results[0].Count; i++) Console.WriteLine(string.Join("   ||   ", results.Select(r => r[i])));
    }

    static List<string> Run(int days, int seed)
    {
        // Start on a Monday morning, local time = UTC.
#if STORY
        double firstDay = Stories.FirstDay * 86400.0;
        _tale.Clear(); _seenStage.Clear(); _batches = 0; _storyRun = -1;
#else
        double firstDay = 1767571200 + 14 * 86400;
#endif
        _clock = new ManualClock(firstDay + 8 * 3600);
        var state = GameSession.NewGame(_clock.Now, seed);
        state.settings.tutorialDone = true;
        S = new GameSession(state, _clock);
        _nuggetsSeen = state.nuggets; _nuggetsEarned = 0; _blueprintsEarned = 0; _locosBuilt = 0;
        _bpSeen.Clear();
        _sources.Clear();
        _xp.Clear();
        _jobs = 0;
        _missed.Clear();
#if HOOKS
        _lastDay = -1;
        _yesterday = null;
#endif
        var report = new List<string>();
        bool casual = Environment.GetEnvironmentVariable("BOT") == "casual";
        double[] sessionHours = casual ? new[] { 8.0, 19.5 } : new[] { 8, 12.5, 17, 20, 22.5 };
        int[] marks = { 1, 2, 3, 5, 7, 10, 14, 21, 30, 45, 60 };
        for (int day = 0; day < days; day++)
        {
            double dayStart = firstDay + day * 86400;
            foreach (double h in sessionHours)
            {
                double at = dayStart + h * 3600;
                if (at > _clock.Now) { _clock.Now = at; S.State.lastSavedAt = at; }
                Session((casual ? 8 : 12) * 60);
            }
            if (marks.Contains(day + 1))
                report.Add(string.Format("{0,3} | {1,5} | {2,12:#,0} | {3,14} | {4,10} | {5,5} | {6,4}",
                    day + 1, S.Level, S.State.stats.coinsEarned, _nuggetsEarned, _blueprintsEarned, S.State.trains.Count, S.Population));
        }
#if STORY
        foreach (var line in _tale) Console.WriteLine("seed " + seed + " " + line);
#endif
        return report;
    }

#if STORY
    static readonly List<string> _tale = new List<string>();
    static readonly Dictionary<string, string> _seenStage = new Dictionary<string, string>();
    static string _rounds = "", _last = "";
    static int _round = -1, _batches, _storyRun = -1, _tier, _medals, _bestRound, _worksCoins;

    static readonly int[] _pay = (Environment.GetEnvironmentVariable("PAY") ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
    static readonly Dictionary<string, int> _spent = new Dictionary<string, int>();

    static bool Spend(string what, int most, Func<ActionResult> buy)
    {
        int had = S.State.nuggets;
        if (had < most || !buy().Ok) return false;
        _spent[what] = _spent.TryGetValue(what, out int n) ? n + had - S.State.nuggets : had - S.State.nuggets;
        return true;
    }

    /// <summary>A paying player: buys off whatever the story waits for.</summary>
    static void Pay()
    {
        var st = S.State;
        if (_pay.Length < 3 || !S.StoryActive) return;
        if (_pay[2] == 1 && !st.story.premium) Spend("premium", Stories.PremiumNuggets, () => S.BuyStoryPremium());
        var ch = S.CurrentStoryChapter;
        if (ch == null) return; // nothing to hurry: keep the rest for the next chapter
        if (st.wrenches < 4) Spend("wrenches", Balance.WrenchPackNuggets, () => S.BuyWrench(true));
        if (S.Fuel < 12) Spend("fuel", 20, () => S.RefillFuelWithNuggets());
        if (S.WorksRushCost > 0) Spend("bench", S.WorksRushCost, () => S.RushWorks());
        foreach (var id in S.WorksUpgradeIds) if (S.FittingRushCost(id) > 0) Spend("fitting", S.FittingRushCost(id), () => S.RushWorksUpgrade(id));
        foreach (var h in st.haulers.Where(h => !h.IsIdle && S.HaulRushCost(h) > 0).ToList()) Spend("haulers", S.HaulRushCost(h), () => S.RushHauler(h.uid));
        foreach (var t in st.trains.ToList())
        {
            if (t.IsIdle && S.WearOf(t) > 0.76f && st.wrenches > 0) S.RepairTrain(t.uid);
            if (S.IsEnRoute(t) && S.TrainRushCost(t) > 0) Spend("trains", S.TrainRushCost(t), () => S.RushTrain(t.uid));
        }
        if (st.coins < 5000) Spend("coins", 100, () => S.BuyNuggetOffer("n_coins"));
    }

    /// <summary>Plays the season: makes what the chapter asks for, enlarges the works when an order is more than a batch, hauls, collects.</summary>
    static void Story()
    {
        var st = S.State;
        if (!S.StoryActive) return;
        var x = st.story;
        if (x.run != _storyRun)
        {
            if (_storyRun >= 0) _tale.Add("   season ended: pass tier " + _tier + " of " + Stories.Tiers + ", medallions " + _medals + ", renown by round" + _rounds + " " + _bestRound + ", last seen: " + _last + ", coins into the works " + _worksCoins);
            if (_spent.Count > 0) { _tale.Add("   nuggets spent: " + string.Join(", ", _spent.Select(k => k.Key + " " + k.Value)) + "; left " + st.nuggets + ", wrenches left " + st.wrenches); _spent.Clear(); }
            if (_pay.Length > 1) { st.nuggets += _pay[0]; st.wrenches += _pay[1]; }
            _storyRun = x.run; _bestRound = 0; _round = x.round; _rounds = ""; _tier = 0; _worksCoins = 0;
            _tale.Add("SEASON " + (x.run + 1) + " " + S.StorySeason.Name + ", player level " + S.Level + ", coins " + st.coins);
        }
        if (x.round != _round) { if (_round >= 0) _rounds += " " + _bestRound; _round = x.round; _bestRound = 0; }
        if (S.StoryTier == Stories.Tiers && _tier < Stories.Tiers) _tale.Add(string.Format("   pass complete on day {0:0.0}", (S.StoryNow / 86400 - Stories.FirstDay - x.run * 14)));
        _tier = S.StoryTier; _medals = x.medals; _bestRound = Math.Max(_bestRound, x.roundRenown);
        if (S.WorksReady > 0) S.CollectWorks();
        foreach (var id in S.WorksUpgradeIds) S.ClaimWorksUpgrade(id);
        if (S.WorksUsesLeft == 0 && st.wrenches > 3) S.RepairWorks();
        for (int t = 1; t <= S.StoryTier; t++) if (S.CanClaimStory(t, false)) Src("story pass", () => S.ClaimStory(t, false));
        string raw = S.StorySeason.RawId;
        foreach (var c in S.OpenChapters)
        {
            var pr = S.Progress(c.Def.Id);
            string now = pr.done ? "done" : pr.stage.ToString(), was;
            _seenStage.TryGetValue(x.run + c.Def.Id, out was);
            if (now != was && (was != null || now != "done"))
            {
                _seenStage[x.run + c.Def.Id] = now;
                if (pr.done) _tale.Add(string.Format("   chapter {0}: finished {1:0} h after opening, works level {2} (durability " + S.WorksUses + "), batches so far {3}, raw left {4}, player level {5}, coins {6:#,0}",
                    c.Index + 1, (S.StoryNow - (Stories.FirstDay + x.run * Stories.SeasonDays + Stories.OpensOnDay(c.Index)) * 86400.0) / 3600, S.StoryWorksLevel, _batches, S.Amount(raw), S.Level, st.coins));
            }
        }
        var ch = S.CurrentStoryChapter;
        if (ch == null) { _last = "all done"; return; }
        var p = S.Progress(ch.Def.Id);
        if (S.MustChoose(ch.Def, p)) S.ChooseStage(ch.Def.Id, 1 + (ch.Index + x.run) % 2);
        var stage = S.StageOf(ch.Def, p);
        _last = "chapter " + (ch.Index + 1) + " stage " + (p.stage + 1) + " " + p.delivered + "/" + stage.Amount + " " + stage.ResourceId + ", have " + S.Amount(stage.ResourceId) + ", works " + S.StoryWorksLevel + ", raw " + S.Amount(raw) + ", cannot: " + (S.StorySeason.Products.Where(q => q.Id == stage.ResourceId).Select(q => S.CantProduceStory(q)).FirstOrDefault() ?? "-") + ", " + string.Join(" ", S.StorySeason.Products.Select(q => q.Recipe.Inputs[1].id + " " + S.Amount(q.Recipe.Inputs[1].id))) + ", idle haulers " + st.haulers.Count(h => h.IsIdle) + ", wear " + string.Join("/", st.haulers.Select(h => S.WearOf(h).ToString("0.0")));
        foreach (var h in st.haulers.Where(h => h.IsIdle).ToList())
        {
            if (st.wrenches > 2 && S.StillToSend(ch.Def.Id) > 0 && S.Amount(stage.ResourceId) > 0 && S.WearOf(h) > 0.76f) S.RepairHauler(h.uid);
            Src("story", () => S.SendHauler(h.uid, ch.Def.Id));
        }
        var made = S.StorySeason.Products.FirstOrDefault(y => y.Id == stage.ResourceId);
        if (made == null) return;
        int order = S.StillToSend(ch.Def.Id) - S.Amount(made.Id);
        Upgrade(made, stage.Amount);
        foreach (var j in x.jobs.Where(j => j.productId == made.Id)) order -= Batch(made);
        var fit = S.Fitting(made.Id); // a bigger batch is minutes away: wait for it
        if (order > Batch(made) && fit != null && fit.endsAt < _sessionEnd) return;
        while (order > 0 && S.ProduceStory(made.Id).Ok) { order -= Batch(made); _batches++; }
        if (order > 0 && S.Amount(raw) < made.Recipe.Inputs[0].amount) S.BuyStoryItem("raw");
    }

    static int Batch(WorksProduct p) { return S.WorksBatch(p); }

    /// <summary>What a player would fit: the batch the order needs, whatever opens a product still shut, then durability and repair time from spare coins.</summary>
    static void Upgrade(WorksProduct p, int order)
    {
        int before = S.State.coins;
        if (order > Batch(p)) S.UpgradeWorks(p.Id);
        if (S.StoryWorksLevel + S.State.story.fitting.Count < p.WorksLevel)
            foreach (var id in S.WorksUpgradeIds.OrderBy(u => S.WorksUpgradeOf(u).Coins)) if (S.UpgradeWorks(id).Ok) break;
        foreach (var id in new[] { Stories.Durability, Stories.Mend })
            if (S.State.coins > S.WorksUpgradeOf(id).Coins * 3 && S.Amount(S.StorySeason.RawId) > S.WorksUpgradeOf(id).Raw + p.Recipe.Inputs[0].amount * 2) S.UpgradeWorks(id);
        _worksCoins += before - S.State.coins;
    }
#endif

    static double _sessionEnd;

    static void Session(double seconds)
    {
        double end = _clock.Now + seconds;
        _sessionEnd = end;
#if HOOKS
        Src("payday", () => S.ClaimPayday());
        Src("collect", () => S.CollectAll());
#endif
        while (_clock.Now < end)
        {
            Src("tick", () => S.Tick());
            Step();
            Track();
            _clock.Advance(20);
        }
    }

    static void Track()
    {
        if (S.State.nuggets > _nuggetsSeen) _nuggetsEarned += S.State.nuggets - _nuggetsSeen;
        _nuggetsSeen = S.State.nuggets;
        foreach (var b in S.State.blueprints)
        {
            int seen;
            _bpSeen.TryGetValue(b.id, out seen);
            if (b.amount > seen) _blueprintsEarned += b.amount - seen;
            _bpSeen[b.id] = b.amount;
        }
        foreach (var id in _bpSeen.Keys.ToList()) if (S.BlueprintsOf(id) == 0) _bpSeen[id] = 0;
    }

    /// <summary>Goods the bot holds back for the next platform (like a player saving up for it).</summary>
    static readonly HashSet<string> _save = new HashSet<string>();
    static bool Saved(string id) { return _save.Contains(id); }

    static void Step()
    {
        var st = S.State;
        _save.Clear();
#if PLATFORMS
        if (st.trains.Count >= S.FleetCapacity && !S.StationComplete && !S.LayingPlatform && st.level >= S.NextPlatformLevel && NextLoco() != null)
            foreach (var r in S.NextPlatformResources) _save.Add(r.id);
#endif
#if STORY
        // Goods the story's next batch needs are held back from factories and orders until it is made.
        var storyWants = S.CurrentStoryChapter;
        if (storyWants != null)
        {
            var goods = S.StageOf(storyWants.Def, S.Progress(storyWants.Def.Id)).ResourceId;
            var recipe = S.StorySeason.Products.FirstOrDefault(p => p.Id == goods);
            string hold = recipe != null ? recipe.Recipe.Inputs[1].id : goods;
            if (S.Amount(hold) < (recipe != null ? recipe.Recipe.Inputs[1].amount : S.StillToSend(storyWants.Def.Id))) _save.Add(hold);
        }
#endif
        // Trains home: unload (and open crates).
        foreach (var t in st.trains.ToList())
        {
            if (S.HasArrived(t)) Src("unload", () => S.Unload(t.uid));
#if HOOKS
            if (t.crate && !S.IsEnRoute(t)) { Add("crates", 1); Src("crate", () => S.OpenCrate(t.uid)); }
#endif
        }
        foreach (var b in st.buildings.ToList())
        {
            if (S.IsProductionDone(b)) Src("production", () => S.CollectProduction(b.uid));
            if (S.PendingRent(b) > 0 && S.RentFill(b) > 0.3f) Src("rent", () => S.CollectRent(b.uid));
            if (GameDatabase.Building(b.defId).Recipe != null && !GameDatabase.Building(b.defId).Recipe.Inputs.Any(i => Saved(i.id)) && S.IsReady(b)) while (S.Enqueue(b.uid).Ok) { }
        }
        foreach (var c in st.contracts.ToList()) if (S.CanDeliver(c) && !c.requirements.Any(r => Saved(r.id))) Src(Express(c) ? "telegram" : "contract", () => S.DeliverContract(c.uid));
        // Contracts needing what we can't get for a long time are skipped now and then.
        foreach (var c in st.contracts.ToList())
            if (c.requirements.Any(r => !S.ObtainableResources().Contains(r.id))) S.DiscardContract(c.uid);
#if STORY
        Story();
        Pay();
#endif
        foreach (var p in DepthContent.Projects)
        {
            var stage = S.IsProjectUnlocked(p) ? S.CurrentStage(p) : null;
#if HAULAGE
            // Projects are supplied by haulers: send every idle one that can reach the site with a load.
            if (stage != null && !Saved(stage.ResourceId))
                foreach (var h in st.haulers.Where(x => x.IsIdle).ToList()) { int l; double sec; if (S.CantHaul(h, p.Id, out l, out sec) == null && l >= Math.Min(4, S.StillToSend(p.Id))) Src("project", () => S.SendHauler(h.uid, p.Id)); }
#else
            if (stage != null && !Saved(stage.ResourceId) && S.Amount(stage.ResourceId) >= Math.Min(20, stage.Amount)) Src("project", () => S.DeliverToProject(p.Id));
#endif
        }
#if WAVES
        Src("ledger", () => { while (S.LedgerReady > 0) S.ClaimLedger(); });
        Src("feats", () => { foreach (var f in Standing.Feats) S.ClaimFeat(f.Id); });
        Src("race", () => { while (S.RacePrize) S.ClaimRace(); });
        if (S.FoundersDay && !S.Pledged && st.coins > Standing.PledgeStake(S.Level) * 4) Src("pledge", () => S.MakePledge());
        foreach (var w in GameDatabase.Wagons)
            if (S.WagonsOwned(w.Id) > 1 && S.WorksLevel(w.Id) < Standing.WorksMax && st.coins > Standing.WorksCost(w, S.WorksLevel(w.Id)) * 3) S.UpgradeWagons(w.Id);
#endif
        Src("goals", () => { while (S.CurrentGoal != null && S.IsGoalComplete(S.CurrentGoal)) S.ClaimGoal(); });
        if (S.CanClaimTaskSet) Src("foreman", () => S.ClaimTaskSet());
        var ch = S.CurrentChapter;
        if (ch != null && S.IsChapterComplete(ch)) Src("chapter", () => S.ClaimChapter(ch.Id));
        Src("pass", () => { for (int tier = 1; tier <= S.PassTier; tier++) if (S.CanClaimPass(tier, false)) S.ClaimPass(tier, false); });
        foreach (var d in GameDatabase.Locomotives) if (S.CanAssemble(d) && S.AssembleLocomotive(d.Id).Ok) _locosBuilt++;
#if HOOKS
        if (st.dailyDay != _lastDay)
        {
            if (_yesterday != null) foreach (var t in _yesterday.Where(x => !x.claimed)) { int m; _missed.TryGetValue(t.kind.ToString(), out m); _missed[t.kind.ToString()] = m + 1; }
            _lastDay = st.dailyDay;
        }
        for (int i = 0; i < st.dailyTasks.Count; i++) { int k = i; if (!st.dailyTasks[k].claimed && S.IsDailyDone(st.dailyTasks[k])) Src("daily jobs", () => { if (S.ClaimDailyTask(k).Ok) _jobs++; }); }
        _yesterday = st.dailyTasks.Select(x => new DailyTask { kind = x.kind, claimed = x.claimed }).ToList(); // snapshot for the end of the day
        Src("daily chest", () => { foreach (int at in Frontier.DailyChestAt) if (S.CanClaimDailyChest(at)) S.ClaimDailyChest(at); });
        Src("weekly chest", () => { foreach (int at in Frontier.WeeklyChestAt) if (S.CanClaimWeeklyChest(at)) S.ClaimWeeklyChest(at); });
        foreach (var e in st.events.ToList())
        {
            if (e.kind == MapEventKind.Traveler || e.kind == MapEventKind.Tumbleweed) Src("events", () => S.ClaimEvent(e.uid));
            else if (e.kind == MapEventKind.Bandits && st.coins > S.EscortCost * 5) S.PayEscort(e.uid);
        }
        foreach (var a in Hooks.AlbumSets) if (S.IsAlbumComplete(a) && !S.IsAlbumClaimed(a)) Src("album", () => S.ClaimAlbumSet(a.Id));
        foreach (var sh in Frontier.Shelves) if (S.IsShelfComplete(sh) && !S.IsShelfClaimed(sh)) Src("museum", () => S.ClaimShelf(sh.Id));
        foreach (var d in Frontier.Engineers) { var e = S.Crew(d.Id); if (e != null && e.shards >= S.TrainingShards(e) && e.level < Frontier.MaxEngineerLevel) Src("engineers", () => S.TrainEngineer(d.Id)); }
        foreach (var e in st.engineers.Where(x => x.level > 0 && x.trainUid == 0))
        {
            var free = st.trains.FirstOrDefault(t => S.EngineerOn(t) == null);
            if (free != null) S.AssignEngineer(e.id, free.uid);
        }
        if (S.PeddlerHere)
            for (int i = 0; i < st.deals.Count; i++)
                if (!st.deals[i].sold && st.deals[i].nuggets == 0 && st.coins > st.deals[i].coins * 4) { int k = i; Src("peddler", () => S.BuyDeal(k)); }
#endif
        Build();
        Rolling();
        Dispatch();
    }

    static bool Express(ContractState c)
    {
#if HOOKS
        return c.express;
#else
        return false;
#endif
    }

    static void Build()
    {
        var st = S.State;
        if (S.WarehouseUsed > S.WarehouseCapacity * 0.6f) S.UpgradeWarehouse();
        // Like a player, sell surplus when the warehouse is nearly full, keeping what orders and factories need.
        if (S.WarehouseFree < S.WarehouseCapacity * 0.2f)
        {
            var keep = new HashSet<string>(st.contracts.SelectMany(c => c.requirements).Select(r => r.id));
            foreach (var b in st.buildings) { var d = GameDatabase.Building(b.defId); if (d.Recipe != null) foreach (var i in d.Recipe.Inputs) keep.Add(i.id); }
            var surplus = st.inventory.Where(r => !GameDatabase.Resource(r.id).IsPart && !Saved(r.id)).OrderByDescending(r => keep.Contains(r.id) ? r.amount / 3 : r.amount).FirstOrDefault();
            if (surplus.amount > 0) Src("sell", () => S.Sell(surplus.id, Math.Max(1, surplus.amount / 2)));
        }
        if (S.FreePlots().Count == 0 && S.CanBuyPlot && st.level >= S.NextPlotLevel && st.coins > S.NextPlotCost * 2) S.BuyPlot();
        var plots = S.FreePlots();
        if (plots.Count == 0) return;
        // Production first (one of each), then civic, then houses; keep a coin cushion.
        var wish = GameDatabase.Buildings.Where(d => S.IsBuildingUnlocked(d) && d.Category != BuildingCategory.Decoration)
            .OrderBy(d => d.Category == BuildingCategory.Production && S.CountBuilt(d.Id) == 0 ? 0 : d.Category == BuildingCategory.Civic ? 1 : d.Category == BuildingCategory.Residential ? 2 : 3)
            .ThenBy(d => d.CostCoins);
        foreach (var d in wish)
        {
            if (d.Category == BuildingCategory.Production && S.CountBuilt(d.Id) > 0) continue;
            if (st.coins < d.CostCoins * 1.5) continue;
            if (d.Category != BuildingCategory.Production && d.CostResources != null && d.CostResources.Any(r => Saved(r.id))) continue;
            if (S.CanConstruct(d.Id).Ok && S.Construct(d.Id, plots[0]).Ok) return;
        }
    }

    /// <summary>The cheapest coin-priced engine the bot doesn't own yet.</summary>
    static LocomotiveDef NextLoco()
    {
        return GameDatabase.Locomotives.Where(d => S.IsLocoUnlocked(d) && d.PriceNuggets == 0 && d.PriceCoins > 0 && S.State.trains.All(t => t.defId != d.Id))
            .OrderBy(d => d.PriceCoins).FirstOrDefault();
    }

    static void Rolling()
    {
        var st = S.State;
        var loco = NextLoco();
#if HAULAGE
        // A second and third wagon once the projects open, then boats and trucks as they unlock.
        foreach (var hd in Haulage.Haulers)
            if (S.IsHaulerUnlocked(hd) && hd.PriceNuggets == 0 && S.HaulersOwned(hd.Id) == 0 && st.coins > hd.PriceCoins * 2.5) { S.BuyHauler(hd.Id); break; }
#endif
#if PLATFORMS
        // A full station with an engine waiting to be bought: lay the next platform.
        if (loco != null && st.trains.Count >= S.FleetCapacity && S.CanLayPlatform().Ok && st.coins > S.NextPlatformCoins * 1.5) S.LayPlatform();
#endif
        if (loco != null && st.trains.Count < S.FleetCapacity && st.coins > loco.PriceCoins * 1.6) S.BuyLocomotive(loco.Id);
        var classes = GameDatabase.Destinations.Where(d => S.IsDestinationUnlocked(d)).Select(d => GameDatabase.Resource(d.ResourceId).Cargo).Distinct().ToList();
        foreach (var t in st.trains.Where(x => x.IsIdle && !S.HasArrived(x)))
        {
            int power = GameDatabase.Locomotive(t.defId).Power;
            if (S.WagonsOf(t).Count >= power) continue;
            // Each train specialises in one cargo class, spread across the fleet.
            var cls = classes[st.trains.IndexOf(t) % classes.Count];
            var w = GameDatabase.Wagons.Where(x => x.Cargo == cls && S.IsWagonUnlocked(x)).OrderByDescending(x => x.Capacity).FirstOrDefault();
            if (w != null && st.coins > w.PriceCoins * 3) S.BuyWagon(w.Id, t.uid);
        }
    }

    static void Dispatch()
    {
        var st = S.State;
        var need = new HashSet<string>(st.contracts.SelectMany(c => c.requirements).Where(r => S.Amount(r.id) < r.amount).Select(r => r.id));
#if STORY
        string fetch = null; // the story waits for this good: one train goes for it first, as a player would
        if (S.CurrentStoryChapter != null)
        {
            var sp = S.Progress(S.CurrentStoryChapter.Def.Id);
            var want = S.StageOf(S.CurrentStoryChapter.Def, sp);
            var by = S.StorySeason.Products.FirstOrDefault(y => y.Id == want.ResourceId);
            foreach (var i in by != null ? by.Recipe.Inputs : new[] { new ResourceAmount(want.ResourceId, want.Amount) }) if (S.Amount(i.id) < i.amount) { need.Add(i.id); if (st.trains.All(t => t.IsIdle || S.HasArrived(t) || GameDatabase.Destination(t.destinationId).ResourceId != i.id)) fetch = i.id; }
        }
#endif
        foreach (var t in st.trains.Where(x => x.IsIdle && !S.HasArrived(x)).ToList())
        {
            DestinationDef best = null;
            double bestScore = 0;
#if WAVES
            RunKind bestRun = RunKind.Standard;
#endif
            foreach (var d in GameDatabase.Destinations)
            {
                if (!S.IsDestinationUnlocked(d)) continue;
#if WAVES
                // An engaged player picks the run: express while playing, the long or the risky one when about to leave.
                bool leaving = _sessionEnd - _clock.Now < 240;
                foreach (RunKind k in Enum.GetValues(typeof(RunKind)))
                {
                    var p = S.PreviewDispatch(t, d, k);
                    if (p.Run != k || !p.Possible || p.Amount <= 0) continue;
                    var res = GameDatabase.Resource(d.ResourceId);
                    double amount = k == RunKind.Risky ? p.Amount * (Hooks.RiskyClean * Hooks.RiskyLoad + (1 - Hooks.RiskyClean) * (1 - Hooks.RiskyLoss)) : p.Amount;
                    double value = d.IsTown ? amount * Balance.FarePerPassenger : amount * res.Value * (need.Contains(d.ResourceId) ? 3 : 1);
                    double score = leaving ? value : value / Math.Max(60, p.Seconds);
                    if (score > bestScore) { bestScore = score; best = d; bestRun = k; }
                }
#else
                var p = S.PreviewDispatch(t, d);
                if (!p.Possible || p.Amount <= 0) continue;
                var res = GameDatabase.Resource(d.ResourceId);
                double value = d.IsTown ? p.Amount * Balance.FarePerPassenger : p.Amount * res.Value * (need.Contains(d.ResourceId) ? 3 : 1);
                double score = value / Math.Max(60, p.Seconds);
                if (score > bestScore) { bestScore = score; best = d; }
#endif
            }
#if WAVES
            var run = bestRun;
#if STORY
            var ask = GameDatabase.Destinations.FirstOrDefault(d => d.ResourceId == fetch && S.IsDestinationUnlocked(d) && S.PreviewDispatch(t, d).Possible && S.PreviewDispatch(t, d).Amount > 0);
            if (ask != null) { best = ask; run = RunKind.Standard; fetch = null; }
#endif
            if (best != null) Src("dispatch", () => S.Dispatch(t.uid, best.Id, run));
#else
            if (best != null) Src("dispatch", () => S.Dispatch(t.uid, best.Id));
#endif
        }
    }
}
