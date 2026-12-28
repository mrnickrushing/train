using System.Collections.Generic;
using System.Linq;
using Ironhorse.Core;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    /// <summary>The story calendar against a phone's clock, and the leaderboard across players.</summary>
    public class RaceTests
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

        void Finish(ChapterStory c)
        {
            var pr = _s.Progress(c.Def.Id);
            while (!pr.done)
            {
                if (_s.MustChoose(c.Def, pr)) _s.ChooseStage(c.Def.Id, 1);
                var st = _s.StageOf(c.Def, pr);
                _s.State.inventory.Change(st.ResourceId, st.Amount);
                Assert.IsTrue(_s.DeliverToProject(c.Def.Id).Ok);
            }
        }

        static RaceRow Row(string name, int score, bool me = false) { return new RaceRow { Name = name, Score = score, Me = me }; }

        // ---- the clock

        [Test]
        public void ClockBack_ResumesTheSeason_AndPaysNothingTwice()
        {
            Finish(_s.StorySeason.Chapters[0]);
            St.renown = 400;
            Assert.IsTrue(_s.ClaimStory(1, false).Ok);
            St.medals = 500;
            Assert.IsTrue(_s.BuyStoryItem("raw").Ok);
            _clock.Now += 28 * Day;
            _s.Tick();
            Assert.AreEqual(2, St.run);
            int medals = St.medals, nuggets = _s.Nuggets, coins = _s.Coins;
            for (int i = 0; i < 3; i++)
            {
                _clock.Now -= 28 * Day; _s.Tick();
                Assert.AreEqual(0, St.run);
                Assert.IsTrue(_s.Progress("whiteout1").done, "the chapter stays finished");
                Assert.AreEqual(0, _s.StoryClaimable, "the pass stays collected");
                Assert.AreEqual(1, St.shop.Get("raw"), "the shop stays as it was");
                _clock.Now += 28 * Day; _s.Tick();
            }
            Assert.AreEqual(medals, St.medals);
            Assert.AreEqual(nuggets, _s.Nuggets);
            Assert.AreEqual(coins, _s.Coins);
        }

        [Test]
        public void ClockBack_DoesNotPayARoundTwice()
        {
            St.roundRenown = 5000;
            _clock.Now += 14 * Day; _s.Tick();
            _clock.Now -= 14 * Day; _s.Tick();
            Assert.AreEqual(0, St.run);
            int nuggets = _s.Nuggets;
            St.roundRenown = 5000;
            _clock.Now += 3 * Day; _s.Tick();
            Assert.AreEqual(1, St.round);
            Assert.AreEqual(nuggets, _s.Nuggets);
        }

        [Test]
        public void SeasonNoLongerKept_StaysShut()
        {
            for (int i = 0; i < 8; i++) { _clock.Now += 14 * Day; _s.Tick(); }
            _clock.Now -= 8 * 14 * Day; _s.Tick();
            Assert.AreEqual(8, St.run, "it isn't handed out afresh");
            Assert.LessOrEqual(_s.State.storyPast.Count, 4);
        }

        [Test]
        public void ServerTime_DecidesTheStory_WhateverThePhoneSays()
        {
            _s.ServerTime(_clock.Now);
            _s.ServerTime(_clock.Now); // answering twice changes nothing
            _clock.Now += 28 * Day;    // the player sets the clock on; the app asks again when it comes back
            _s.AwaitingServerTime = true;
            _s.Tick();
            Assert.AreEqual(0, St.run, "nothing turns over while the server is being asked");
            _s.ServerTime(_clock.Now - 28 * Day + 60);
            _s.Tick();
            Assert.AreEqual(0, St.run);
            Assert.AreEqual(1, _s.OpenChapters.Count());
            Assert.AreEqual(14 * Day - 3660, _s.StoryEndsIn, 1);
        }

        [Test]
        public void Offline_TheStoryNeverGoesBackBeforeTheServersLastTime()
        {
            _clock.Now += 4 * Day;
            _s.ServerTime(_clock.Now);
            _s.Tick();
            _clock.Now -= 40 * Day;
            var offline = new GameSession(_s.State, _clock);
            offline.Tick();
            Assert.AreEqual(4, offline.OpenChapters.Count());
            Assert.AreEqual(1, offline.State.story.round);
        }

        // ---- the leaderboard

        [Test]
        public void Chapters_PayNoMoreThanTheServerAllows()
        {
            var most = new[] { 150, 190, 230, 270, 400 }; // mostRenown in Tools/ridership/worker.js
            foreach (var c in Stories.Seasons.SelectMany(s => s.Chapters))
                Assert.LessOrEqual(c.Def.Stages.Sum(st => st.Renown), most[c.Index / 2], c.Def.Id);
        }

        [Test]
        public void Board_FillsWithTheGamesLines_UntilThereArePlayers()
        {
            St.roundRenown = 30;
            Assert.AreEqual(Stories.Rivals.Length, _s.RaceRows().Count(r => r.Game));
            _s.RaceBoard(0, 0, new[] { Row("A", 50), Row("me", 30, true), Row("B", 10) });
            var rows = _s.RaceRows();
            Assert.AreEqual(GameSession.RaceFill, rows.Count);
            Assert.AreEqual(6, rows.Count(r => r.Game));
            Assert.AreEqual("A", rows[0].Name);
            Assert.AreEqual(2, _s.StoryPlaceNow);
            _s.RaceBoard(0, 0, Enumerable.Range(1, 12).Select(i => Row("P" + i, i)).Append(Row("me", 30, true)));
            Assert.AreEqual(0, _s.RaceRows().Count(r => r.Game));
            Assert.AreEqual(1, _s.StoryPlaceNow);
        }

        [Test]
        public void Round_IsPaidByTheServersPlace_Once()
        {
            St.roundRenown = 200;
            _s.RaceBoard(0, 0, new[] { Row("me", 200, true) });
            int nuggets = _s.Nuggets;
            _clock.Now += 3 * Day; _s.Tick();
            Assert.AreEqual(nuggets, _s.Nuggets, "nothing until the place is known");
            Assert.AreEqual(1, _s.State.raceDue.Count);
            _s.RaceResult(0, 0, 2, 200, 12);
            Assert.AreEqual(nuggets + Stories.RankReward(2).Nuggets, _s.Nuggets);
            StringAssert.Contains("Finished 2nd of 12", St.report);
            _s.RaceResult(0, 0, 1, 200, 12);
            Assert.AreEqual(nuggets + Stories.RankReward(2).Nuggets, _s.Nuggets);
        }

        [Test]
        public void Round_NeverFiled_IsSettledAgainstTheGame()
        {
            St.roundRenown = 5000;
            _clock.Now += 3 * Day; _s.Tick();
            Assert.AreEqual(0, _s.State.raceDue.Count);
            StringAssert.Contains("Finished 1st of 9", St.report);
        }

        [Test]
        public void LeavingTheBoard_SettlesWhatIsDue_AndForgetsTheKey()
        {
            string key = _s.RaceKey;
            Assert.AreEqual(43, key.Length);
            St.roundRenown = 5000;
            _s.RaceBoard(0, 0, new[] { Row("me", 5000, true) });
            _clock.Now += 3 * Day; _s.Tick();
            _s.SetRaceOnline(false);
            Assert.AreEqual(0, _s.State.raceDue.Count);
            StringAssert.Contains("Finished 1st", St.report);
            Assert.AreNotEqual(key, _s.RaceKey);
        }

        [Test]
        public void LeavingTheBoard_CantBetterThePlace()
        {
            St.roundRenown = 5000;
            _s.RaceBoard(0, 0, new[] { Row("A", 7000), Row("B", 6000), Row("me", 5000, true) });
            _s.SetRaceOnline(false);
            _clock.Now += 3 * Day; _s.Tick();
            StringAssert.Contains("Finished 3rd of 9", St.report);
        }

        [Test]
        public void Names_AreAlwaysSpelled_AndFitWhatTheServerTakes()
        {
            var rng = new System.Random(3);
            var seen = new HashSet<string>();
            for (int i = 0; i < 500; i++)
            {
                string n = RaceNames.Draw(rng);
                StringAssert.IsMatch("^\\d{1,2}-\\d{1,2}-\\d{1,2}$", n);
                seen.Add(RaceNames.Spell(n));
            }
            Assert.Greater(seen.Count, 400);
            foreach (var odd in new[] { null, "", "x", "99-99-99", "-5--1-2" }) Assert.IsNotEmpty(RaceNames.Spell(odd));
        }
    }
}
