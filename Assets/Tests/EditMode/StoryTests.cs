using System;
using System.Linq;
using Ironhorse.Core;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    public class StoryTests
    {
        const double Day = 86400;
        ManualClock _clock;
        GameSession _s;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualClock { Now = Stories.FirstDay * Day + 3600 };
            _s = new GameSession(GameSession.NewGame(_clock.Now, 5), _clock);
            _s.State.settings.tutorialDone = true;
            _s.State.level = Stories.UnlockLevel;
            _s.Tick();
        }

        StoryState St { get { return _s.State.story; } }

        /// <summary>Hands over everything the open stages of a chapter need, straight from the warehouse.</summary>
        void Finish(ChapterStory c)
        {
            var pr = _s.Progress(c.Def.Id);
            while (!pr.done)
            {
                if (_s.MustChoose(c.Def, pr)) Assert.IsTrue(_s.ChooseStage(c.Def.Id, 1).Ok);
                var st = _s.StageOf(c.Def, pr);
                _s.State.inventory.Change(st.ResourceId, st.Amount);
                Assert.IsTrue(_s.DeliverToProject(c.Def.Id).Ok);
            }
        }

        [Test]
        public void EverySeason_UsesFiveDifferentPlaces()
        {
            foreach (var season in Stories.Seasons)
                Assert.AreEqual(Stories.SiteMeters.Length, season.Chapters.Select(c => c.Site).Distinct().Count(), season.Id);
        }

        [Test]
        public void Content_IsComplete()
        {
            var ids = Stories.Seasons.SelectMany(s => s.Chapters).Select(c => c.Def.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            foreach (var s in Stories.Seasons)
            {
                Assert.AreEqual(Stories.Chapters, s.Chapters.Length);
                for (int i = 5; i < s.Chapters.Length; i++) Assert.AreEqual(s.Chapters[i - 5].Site, s.Chapters[i].Site, "a place is used again five chapters later");
                Assert.AreEqual(s.Id, GameDatabase.Resource(s.RawId).Season);
                foreach (var c in s.Chapters)
                {
                    Assert.Greater(Haulage.Route(c.Def.Id).RoadMeters, 0);
                    Assert.AreEqual(1, c.Def.Stages.Count(x => x.Alt != null), c.Def.Id);
                    foreach (var st in c.Def.Stages)
                        for (var x = st; x != null; x = x.Alt)
                        {
                            var r = GameDatabase.Resource(x.ResourceId);
                            Assert.IsTrue(r.Season == null || r.Season == s.Id, c.Def.Id + " asks for another season's " + r.Name);
                        }
                }
            }
        }

        [Test]
        public void Chapters_OpenThroughTheSeason()
        {
            Assert.IsTrue(_s.StoryActive);
            double start = Math.Floor(_clock.Now / Day) * Day;
            var days = new[] { 0, 1, 2.5, 4, 5.5, 7, 8, 9.5, 10.5, 12 };
            for (int i = 0; i < Stories.Chapters; i++)
            {
                Assert.AreEqual(days[i], Stories.OpensOnDay(i));
                _clock.Now = start + days[i] * Day + 60;
                _s.Tick();
                Assert.AreEqual(i + 1, _s.OpenChapters.Count());
                Assert.AreEqual(i < Stories.Chapters - 1, _s.NextStoryChapter != null);
                Finish(_s.StorySeason.Chapters[i]);
            }
        }

        [Test]
        public void SmallerOrderInAnUpdate_CanStillBeFinished()
        {
            var c = _s.StorySeason.Chapters[0];
            var pr = _s.Progress(c.Def.Id);
            pr.delivered = 500;
            pr.stage = 0;
            var s = new GameSession(_s.State, _clock);
            string id = c.Def.Stages[0].ResourceId;
            s.State.inventory.Change(id, 50);
            Assert.IsTrue(s.DeliverToProject(c.Def.Id).Ok);
            Assert.AreEqual(1, s.Progress(c.Def.Id).stage);
        }

        [Test]
        public void SecondChapterAtAPlace_WaitsForTheFirst()
        {
            var c = _s.StorySeason.Chapters;
            _clock.Now += 8 * Day;
            _s.Tick();
            Assert.AreEqual(0, _s.ChapterOpensIn(c[5]));
            Assert.IsFalse(_s.IsChapterOpen(c[5]));
            Assert.AreSame(c[0], _s.ChapterWaitsFor(c[5]));
            StringAssert.Contains(c[0].Def.Name, _s.ProjectLockText(c[5].Def));
            Finish(c[0]);
            Assert.IsTrue(_s.IsChapterOpen(c[5]));
        }

        [Test]
        public void ARound_PaysWhatTheServerAllows()
        {
            var most = new[] { 150, 190, 230, 270, 400 }; // mostRenown in Tools/ridership/worker.js
            foreach (var s in Stories.Seasons)
                for (int r = 0; r < most.Length; r++)
                {
                    Assert.AreEqual(most[r], s.Chapters.Where(c => c.Index / 2 == r).Sum(c => c.Def.Stages.Sum(st => st.Renown)));
                    int open = s.Chapters.Where(c => Stories.OpensOnDay(c.Index) < (r + 1) * Stories.RoundDays).Sum(c => c.Def.Stages.Sum(st => st.Renown));
                    Assert.LessOrEqual(open, most.Take(r + 1).Sum() + 250, "all of it done in one round stays well under the server's limit (500 more)");
                }
        }

        [Test]
        public void EverySeason_CanBeFinished_AndTheNextBringsNewGoods()
        {
            for (int run = 0; run < Stories.Seasons.Count + 1; run++)
            {
                var season = _s.StorySeason;
                Assert.AreSame(Stories.Seasons[run % Stories.Seasons.Count], season);
                _clock.Now += 13 * Day;
                _s.Tick();
                foreach (var c in season.Chapters) Finish(c);
                Assert.IsNull(_s.CurrentStoryChapter);
                Assert.Greater(St.renown, 1000);
                _s.State.inventory.Change(season.RawId, 40);
                int coins = _s.Coins;
                _clock.Now += 1 * Day;
                _s.Tick();
                Assert.AreEqual(run + 1, St.run);
                Assert.AreEqual(0, _s.Amount(season.RawId), "last season's goods are sold");
                Assert.Greater(_s.Coins, coins);
                Assert.AreEqual(0, St.renown);
                Assert.IsNotEmpty(St.report);
                Assert.IsTrue(St.chapters.All(p => !p.done));
            }
        }

        [Test]
        public void Leftovers_SellForACappedSum()
        {
            _s.State.inventory.Change("ev_brine", 100000);
            int coins = _s.Coins;
            _clock.Now += 14 * Day;
            _s.Tick();
            Assert.LessOrEqual(_s.Coins - coins, Stories.MaxLeftoverCoins);
        }

        [Test]
        public void Rollover_PaysUnclaimedTiersOnce()
        {
            St.renown = Stories.RenownPerTier * 5;
            Assert.AreEqual(5, _s.StoryClaimable);
            Assert.IsTrue(_s.ClaimStory(1, false).Ok);
            Assert.IsFalse(_s.ClaimStory(1, false).Ok);
            Assert.IsFalse(_s.ClaimStory(1, true).Ok);
            int medals = St.medals;
            _clock.Now += 14 * Day;
            _s.Tick();
            Assert.Greater(St.medals, medals);
            Assert.AreEqual(0, _s.StoryClaimable);
            string report = St.report;
            _s.Tick();
            Assert.AreEqual(report, St.report);
        }

        [Test]
        public void ClockSetForwardAndBack_DoesNotSkipOrRepeatASeason()
        {
            Finish(_s.StorySeason.Chapters[0]);
            _clock.Now += 14 * Day;
            _s.Tick();
            Assert.AreEqual(1, St.run);
            _clock.Now -= Day; // a flight west over the last midnight
            _s.Tick();
            Assert.AreEqual(1, St.run);
            Assert.AreEqual(0, St.renown);
        }

        [Test]
        public void ClockFarBack_PaysWhatWasEarned_BeforeStartingOver()
        {
            _clock.Now += 28 * Day;
            _s.Tick();
            Finish(_s.StorySeason.Chapters[0]);
            int medals = St.medals;
            _clock.Now -= 28 * Day;
            _s.Tick();
            Assert.AreEqual(0, St.run);
            Assert.Greater(St.medals, medals);
            StringAssert.StartsWith("Season over", St.report);
        }

        [Test]
        public void Trains_BringRawMaterial_WithTheirLoad()
        {
            var t = _s.State.trains[0];
            Assert.IsTrue(_s.Dispatch(t.uid, "pinecrest").Ok);
            Assert.GreaterOrEqual(t.storyRaw, Stories.RawMin);
            int raw = t.storyRaw;
            _clock.Now += Day / 2;
            _s.Tick();
            Assert.IsTrue(_s.Unload(t.uid).Ok);
            Assert.AreEqual(raw, _s.Amount(_s.StorySeason.RawId));
            Assert.AreEqual(0, t.storyRaw);
        }

        [Test]
        public void Works_QueuesWearsAndMends()
        {
            var p = _s.StorySeason.Products[0];
            foreach (var i in p.Recipe.Inputs) _s.State.inventory.Change(i.id, i.amount * 50);
            int before = _s.Amount(p.Id);
            for (int i = 0; i < _s.WorksSlots; i++) Assert.IsTrue(_s.ProduceStory(p.Id).Ok);
            Assert.IsFalse(_s.ProduceStory(p.Id).Ok, "every slot is busy");
            Assert.AreEqual(_s.WorksSlots * _s.WorksSeconds(p), St.jobs.Last().endsAt - _clock.Now, 0.01);
            _clock.Now += _s.WorksSeconds(p) + 1;
            Assert.AreEqual(1, _s.WorksReady);
            Assert.IsTrue(_s.CollectWorks().Ok);
            Assert.AreEqual(before + p.Recipe.Output.amount, _s.Amount(p.Id));
            Assert.IsFalse(_s.ProduceStory(_s.StorySeason.Products[2].Id).Ok, "needs a higher works level");

            St.jobs.Clear();
            while (_s.WorksUsesLeft > 0) { Assert.IsTrue(_s.ProduceStory(p.Id).Ok); St.jobs.Clear(); }
            Assert.IsFalse(_s.ProduceStory(p.Id).Ok);
            _clock.Now += _s.WorksMendSeconds + 1;
            Assert.AreEqual(1, _s.WorksUsesLeft);
            _s.State.wrenches = 1;
            Assert.IsTrue(_s.RepairWorks().Ok);
            Assert.AreEqual(2, _s.WorksUsesLeft, "a wrench gives back one");
            Assert.AreEqual(0, _s.Wrenches);
        }

        [Test]
        public void Choice_ComesBeforeTheLoad_AndPaysItsOwnThanks()
        {
            var c = _s.StorySeason.Chapters[0];
            var pr = _s.Progress(c.Def.Id);
            pr.stage = 2;
            var wagon = _s.State.haulers[0];
            _s.State.inventory.Change("coal", 100);
            Assert.IsFalse(_s.SendHauler(wagon.uid, c.Def.Id).Ok);
            Assert.IsTrue(_s.ChooseStage(c.Def.Id, 2).Ok);
            Assert.IsFalse(_s.ChooseStage(c.Def.Id, 1).Ok, "no going back");
            Assert.AreEqual("coal", _s.StageOf(c.Def, pr).ResourceId);
            int wrenches = _s.Wrenches;
            Assert.IsTrue(_s.SendHauler(wagon.uid, c.Def.Id).Ok);
            Assert.AreEqual(20, _s.InFlight(c.Def.Id));
            _clock.Now = wagon.arrivesAt + 1;
            _s.Tick();
            Assert.AreEqual(20, pr.delivered);
            _s.DeliverToProject(c.Def.Id);
            Assert.AreEqual(3, pr.stage);
            Assert.AreEqual(0, pr.pick);
            Assert.AreEqual(wrenches + 1, _s.Wrenches);
        }

        [Test]
        public void Orders_AskForTheNextUpgrade_ChapterByChapter()
        {
            foreach (var season in Stories.Seasons)
            {
                var a = season.Products[0];
                Assert.AreEqual(new[] { 50, 50, 60 }, season.Chapters.SelectMany(c => c.Def.Stages).Where(x => x.ResourceId == a.Id).Take(3).Select(x => x.Amount).ToArray(), "the third order needs an upgrade");
                var had = season.Products.ToDictionary(p => p.Id, p => 0);
                foreach (var c in season.Chapters)
                    foreach (var stage in c.Def.Stages)
                    {
                        var p = season.Products.FirstOrDefault(x => x.Id == stage.ResourceId);
                        if (p == null) continue;
                        int need = Enumerable.Range(0, Stories.UpgradeSteps + 1).First(n => p.Batch(n) >= stage.Amount);
                        Assert.That(need, Is.InRange(had[p.Id], had[p.Id] + 1), c.Def.Id + ": one upgrade at a time, never back");
                        had[p.Id] = need;
                        // What the story had fitted by now, and at most one upgrade of the player's own choice, opens the product.
                        Assert.GreaterOrEqual(1 + had.Values.Sum() + 1, p.WorksLevel, c.Def.Id + " asks for something the works can make");
                    }
            }
        }

        void Fit(string id)
        {
            _s.State.coins = 1000000;
            _s.State.inventory.Change(_s.StorySeason.RawId, 500);
            Assert.IsTrue(_s.UpgradeWorks(id).Ok, _s.CantUpgradeWorks(id));
            Assert.IsFalse(_s.ClaimWorksUpgrade(id).Ok, "it takes time");
            _clock.Now = _s.Fitting(id).endsAt;
            Assert.IsTrue(_s.ClaimWorksUpgrade(id).Ok);
        }

        [Test]
        public void BatchUpgrade_TakesMaterialAndTime_AndCountsFromTheNextBatch()
        {
            var p = _s.StorySeason.Products[0];
            _s.State.coins = 100000;
            _s.State.inventory.Change(_s.StorySeason.RawId, -_s.Amount(_s.StorySeason.RawId));
            Assert.IsFalse(_s.UpgradeWorks(p.Id).Ok, "coins alone don't do it");
            foreach (var i in p.Recipe.Inputs) _s.State.inventory.Change(i.id, i.amount);
            Assert.IsTrue(_s.ProduceStory(p.Id).Ok);
            Fit(p.Id);
            Assert.AreEqual(60, _s.WorksBatch(p));
            Assert.AreEqual(2, _s.StoryWorksLevel);
            int before = _s.Amount(p.Id);
            _s.CollectWorks();
            Assert.AreEqual(before + 50, _s.Amount(p.Id), "a batch started before the upgrade stays as it was");
            _clock.Now += 14 * Day; _s.Tick();
            Assert.AreEqual(1, _s.StoryWorksLevel, "the next season opens a works of its own");
        }

        [Test]
        public void Durability_StartsAtFour_AndIsUpgradedLikeRepairTime()
        {
            Assert.AreEqual(4, _s.WorksUses);
            Fit(Stories.Durability);
            Assert.AreEqual(5, _s.WorksUses);
            Assert.AreEqual(3600, _s.WorksMendSeconds);
            Fit(Stories.Mend);
            Assert.AreEqual(3300, _s.WorksMendSeconds);
            for (int i = 1; i < Stories.UpgradeSteps; i++) { Fit(Stories.Durability); Fit(Stories.Mend); }
            Assert.AreEqual(10, _s.WorksUses);
            Assert.AreEqual(1800, _s.WorksMendSeconds);
            Assert.IsFalse(_s.UpgradeWorks(Stories.Mend).Ok);
        }

        [Test]
        public void OnlyTwoUpgradesAtATime()
        {
            _s.State.coins = 1000000;
            _s.State.inventory.Change(_s.StorySeason.RawId, 500);
            Assert.IsTrue(_s.UpgradeWorks(Stories.Durability).Ok);
            Assert.IsFalse(_s.UpgradeWorks(Stories.Durability).Ok);
            Assert.IsTrue(_s.UpgradeWorks(Stories.Mend).Ok);
            Assert.IsFalse(_s.UpgradeWorks(_s.StorySeason.Products[0].Id).Ok);
            Assert.IsFalse(_s.UpgradeWorks(_s.StorySeason.Products[2].Id).Ok, "not made here yet");
        }

        [Test]
        public void UpgradeNotClaimedWhenTheSeasonEnds_GivesItsCoinsBack()
        {
            _s.State.coins = 10000;
            _s.State.inventory.Change(_s.StorySeason.RawId, 500);
            Assert.IsTrue(_s.UpgradeWorks(Stories.Durability).Ok);
            _clock.Now += 14 * Day;
            _s.Tick();
            StringAssert.Contains("1,500 coins back", St.report);
            // A season begun at a higher level gives back its own, higher price, whatever level it ends at.
            St.level = 24; _s.State.coins = 10000;
            _s.State.inventory.Change(_s.StorySeason.RawId, 500);
            int coins = _s.State.coins;
            Assert.IsTrue(_s.UpgradeWorks(Stories.Durability).Ok);
            Assert.AreEqual(6000, coins - _s.State.coins);
            _s.State.level = 30;
            _clock.Now += 14 * Day;
            _s.Tick();
            StringAssert.Contains("6,000 coins back", St.report);
            Assert.AreEqual(0, St.fitting.Count);
        }

        [Test]
        public void AWrenchIsNotSpentOnAWorksThatMendedItself()
        {
            St.used = 1; St.usedAt = _clock.Now;
            _s.State.wrenches = 1;
            _clock.Now += _s.WorksMendSeconds;
            Assert.IsFalse(_s.RepairWorks().Ok);
            Assert.AreEqual(1, _s.Wrenches);
            Assert.AreEqual(0, St.used);
        }

        [Test]
        public void LoadOnTheRoad_CountsWhenTheSeasonEnds()
        {
            var c = _s.StorySeason.Chapters[0];
            _s.Progress(c.Def.Id).delivered = c.Def.Stages[0].Amount - 20; // the wagon has the last of it aboard
            _s.State.inventory.Change(c.Def.Stages[0].ResourceId, 20);
            Assert.IsTrue(_s.SendHauler(_s.State.haulers[0].uid, c.Def.Id).Ok);
            _clock.Now += 14 * Day; // closed the game before it arrived
            _s.Tick();
            Assert.IsTrue(_s.State.haulers[0].IsIdle);
            StringAssert.Contains("Finished", St.report);
        }

        [Test]
        public void Ranking_StartsAgainEveryThreeDays_AndPaysOnce()
        {
            St.roundRenown = St.renown = 5000;
            Assert.AreEqual(1, _s.StoryPlaceNow);
            int nuggets = _s.Nuggets;
            _clock.Now += 3 * Day;
            _s.Tick();
            Assert.AreEqual(1, St.round);
            Assert.AreEqual(0, St.roundRenown);
            Assert.AreEqual(5000, St.renown, "the pass keeps its renown");
            Assert.AreEqual(nuggets + Stories.RankReward(1).Nuggets, _s.Nuggets);
            StringAssert.Contains("Finished 1st", St.report);
            _clock.Now -= 3 * Day; // back and forth pays nothing more
            _s.Tick();
            _clock.Now += 3 * Day;
            _s.Tick();
            Assert.AreEqual(nuggets + Stories.RankReward(1).Nuggets, _s.Nuggets);
            Assert.LessOrEqual(_s.StoryRoundEndsIn, 3 * Day);
            _clock.Now += 9 * Day;
            _s.Tick();
            Assert.AreEqual(Stories.Rounds - 1, St.round);
            Assert.AreEqual(_s.StoryEndsIn, _s.StoryRoundEndsIn, 1, "the last round ends with the season");
            for (int r = 1; r < Stories.Rounds; r++)
                Assert.AreNotEqual(Leader(r - 1), Leader(r), "another line leads each round");
        }

        static int Leader(int round) { return Enumerable.Range(0, Stories.Rivals.Length).OrderByDescending(i => Stories.RivalFinal(i, round)).First(); }

        [Test]
        public void Shop_HasStock_AndRegularOrdersNeverAskForSeasonGoods()
        {
            St.medals = 1000;
            var item = Stories.Shop.First(i => i.Id == "raw");
            for (int i = 0; i < item.Stock; i++) Assert.IsTrue(_s.BuyStoryItem("raw").Ok);
            Assert.IsFalse(_s.BuyStoryItem("raw").Ok);
            Assert.AreEqual(0, _s.WarehouseUsed - _s.State.inventory.Where(r => !GameDatabase.Resource(r.id).IsPart).Sum(r => r.amount));
            Assert.IsTrue(_s.ObtainableResources().All(id => GameDatabase.Resource(id).Season == null));
        }

        [Test]
        public void LateJoiner_GetsRawMaterialToCatchUp()
        {
            Assert.AreEqual(0, _s.Amount("ev_salt"), "day one needs none");
            var clock = new ManualClock { Now = _clock.Now + 5 * Day };
            var s = new GameSession(GameSession.NewGame(clock.Now, 9), clock);
            s.State.settings.tutorialDone = true;
            s.State.level = Stories.UnlockLevel;
            s.Tick();
            Assert.AreEqual(5 * Stories.LateRawPerDay, s.Amount("ev_salt"));
        }

        [Test]
        public void OldSave_WithoutAStory_JoinsTheSeason()
        {
            _s.State.story = null;
            var s = new GameSession(_s.State, _clock);
            s.Tick();
            Assert.IsTrue(s.StoryActive);
            Assert.AreEqual(Stories.Chapters, s.State.story.chapters.Count);
        }

        [Test]
        public void WorksPrices_GoByTheLevelTheSeasonBeganAt()
        {
            int first = _s.WorksUpgradeOf(Stories.Durability).Coins;
            _s.State.level = 24;
            Assert.AreEqual(first, _s.WorksUpgradeOf(Stories.Durability).Coins, "a level gained during the season doesn't raise them");
            _clock.Advance(Stories.SeasonDays * Day);
            _s.Tick();
            Assert.AreEqual(4 * first, _s.WorksUpgradeOf(Stories.Durability).Coins);
            St.level = 0; // a save from before the level was kept
            Assert.AreEqual(first, _s.WorksUpgradeOf(Stories.Durability).Coins);
        }
    }
}
