using Ironhorse.Core;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    public class WearTests
    {
        ManualClock _clock;
        GameSession _s;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualClock(Balance.SeasonEpoch + 3 * 86400);
            _s = new GameSession(GameSession.NewGame(_clock.Now, 7), _clock);
        }

        TrainState Starter { get { return _s.State.trains[0]; } }

        [Test]
        public void NoWearInTheFirstLevels()
        {
            Assert.IsFalse(_s.WearOn);
            Assert.IsTrue(_s.Dispatch(Starter.uid, "pinecrest").Ok);
            Assert.AreEqual(0, Starter.wear);
            Starter.wear = 1;
            Assert.AreEqual(4, _s.TripsLeft(Starter), "wear means nothing before it begins");
        }

        [Test]
        public void ATripTakesTwentyFiveOfTheHundred()
        {
            _s.State.level = Balance.WearFromLevel;
            Assert.AreEqual(25, GameSession.TripCost(0));
            var d = GameDatabase.Destination("pinecrest");
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(100 - 25 * i, GameSession.Rating(_s.WearOf(Starter)));
                _s.State.fuel = _s.MaxFuel;
                Assert.IsTrue(_s.Dispatch(Starter.uid, "pinecrest").Ok, "trip " + (i + 1));
                Starter.arrivesAt = _clock.Now;             // home at once: no time for it to mend
                Assert.IsTrue(_s.Unload(Starter.uid).Ok);
            }
            Assert.AreEqual(0, GameSession.Rating(_s.WearOf(Starter)));
            Assert.AreEqual(0, _s.TripsLeft(Starter));
            _s.State.fuel = _s.MaxFuel;
            var p = _s.PreviewDispatch(Starter, d);
            Assert.IsFalse(p.Possible);
            StringAssert.Contains("worn down", p.Reason);
            Assert.IsFalse(_s.Dispatch(Starter.uid, "pinecrest").Ok);
        }

        [Test]
        public void WornDownItGoesAgainAfterAWrenchOrARest()
        {
            _s.State.level = Balance.WearFromLevel;
            Starter.wear = 1; Starter.wearAt = _clock.Now;
            Assert.AreEqual(0, _s.TripsLeft(Starter));
            Assert.AreEqual(Balance.WearMendSeconds / 4, _s.RestNeeded(_s.WearOf(Starter), Starter.durability), 1, "25 points of rest: a quarter of twelve hours");
            _clock.Advance(Balance.WearMendSeconds / 4 - 600);
            Assert.AreEqual(0, _s.TripsLeft(Starter), "not quite enough yet");
            _clock.Advance(700);
            Assert.AreEqual(1, _s.TripsLeft(Starter), "rested enough for one trip");
            Assert.IsTrue(_s.Dispatch(Starter.uid, "pinecrest").Ok);

            Starter.wear = 1; Starter.wearAt = _clock.Now;
            int had = _s.Wrenches;
            Assert.IsTrue(_s.RepairTrain(Starter.uid).Ok);
            Assert.AreEqual(25, GameSession.Rating(_s.WearOf(Starter)), "a wrench gives back 25, not all of it");
            Assert.AreEqual(1, _s.TripsLeft(Starter), "enough for a trip");
            Assert.AreEqual(had - 1, _s.Wrenches);
            Starter.wear = 0.1f;
            Assert.IsTrue(_s.RepairTrain(Starter.uid).Ok);
            Assert.AreEqual(100, GameSession.Rating(_s.WearOf(Starter)), "never above fresh");
            Assert.IsFalse(_s.RepairTrain(Starter.uid).Ok, "nothing to mend");
            Starter.wear = 0.8f; _s.State.wrenches = 0;
            Assert.IsFalse(_s.RepairTrain(Starter.uid).Ok, "no wrench");
        }

        [Test]
        public void TimeMendsItAllInTwelveHours()
        {
            _s.State.level = Balance.WearFromLevel;
            Starter.wear = 1; Starter.wearAt = _clock.Now;
            _clock.Advance(Balance.WearMendSeconds / 2);
            Assert.AreEqual(50, GameSession.Rating(_s.WearOf(Starter)));
            _clock.Advance(Balance.WearMendSeconds);
            Assert.AreEqual(100, GameSession.Rating(_s.WearOf(Starter)), "never above fresh");
            Assert.AreEqual(12 * 3600, Balance.WearMendSeconds);
        }

        [Test]
        public void HaulersWearAndAreMendedToo()
        {
            var h = new HaulerState { uid = 9001, defId = Haulage.Haulers[0].Id, wear = 0.9f };
            _s.State.haulers.Add(h);
            Assert.IsTrue(_s.RepairHauler(h.uid).Ok);
            Assert.AreEqual(35, GameSession.Rating(h.wear));
            h.wear = 0;
            Assert.IsFalse(_s.RepairHauler(h.uid).Ok, "nothing to mend");
        }

        [Test]
        public void ADurabilityUpgradeMakesATripTakeLess()
        {
            _s.State.level = Balance.WearFromLevel;
            _s.State.coins = 0;
            Assert.IsFalse(_s.ToughenTrain(Starter.uid).Ok, "it costs coins");
            _s.State.coins = _s.DurabilityCost(0);
            Assert.IsFalse(_s.ToughenTrain(Starter.uid).Ok, "and springs");
            _s.State.inventory.Change(Balance.Springs, Balance.DurabilitySprings(0));
            Assert.IsTrue(_s.ToughenTrain(Starter.uid).Ok);
            Assert.AreEqual(0, _s.State.coins);
            Assert.AreEqual(0, _s.Amount(Balance.Springs));
            Assert.AreEqual(21, GameSession.TripCost(Starter.durability));
            Assert.IsTrue(_s.Dispatch(Starter.uid, "pinecrest").Ok);
            Assert.AreEqual(79, GameSession.Rating(Starter.wear));
            for (int d = 1; d <= Balance.MaxDurability; d++) Assert.Less(GameSession.TripCost(d), GameSession.TripCost(d - 1), "each upgrade takes less");
            Starter.durability = Balance.MaxDurability; _s.State.coins = 1000000;
            Assert.IsFalse(_s.ToughenTrain(Starter.uid).Ok, "there is a top");
        }

        [Test]
        public void BoughtWrenches_AllArrive_AndFreeOnesNeverTakeThemAway()
        {
            _s.State.wrenches = 5;
            for (int i = 0; i < Catalog.WrenchPacks.Length; i++) Assert.IsTrue(_s.GrantPurchase(Catalog.WrenchPacks[i], "w" + i).Ok);
            Assert.AreEqual(5 + 50 + 115 + 260, _s.Wrenches);
            _s.AddWrenches(1);
            Assert.AreEqual(430, _s.Wrenches, "a full toolbox takes no free one, and loses none");
            _s.State.nuggets = Balance.WrenchPackNuggets;
            Assert.IsTrue(_s.BuyWrench(true).Ok);
            Assert.AreEqual(440, _s.Wrenches);
        }

        [Test]
        public void WrenchPacks_AreWorthMoreThanTheSameMoneyInNuggets()
        {
            var nuggets = new[] { 1200, 2600, 2 * 2600 }; // what $9.99, $19.99 and $39.99 buy as nuggets
            var prices = new[] { "$9.99", "$19.99", "$39.99" };
            for (int i = 0; i < nuggets.Length; i++)
            {
                var p = Catalog.Product(Catalog.WrenchPacks[i]);
                Assert.AreEqual(prices[i], p.FallbackPrice);
                Assert.Greater(p.Grant.Wrenches, (float)nuggets[i] / Balance.WrenchPackNuggets * Balance.WrenchPack);
            }
        }

        [Test]
        public void HurryingCosts_MoreForLonger_AndLessPerMinute()
        {
            Assert.AreEqual(0, Balance.RushCost(0));
            Assert.AreEqual(15, Balance.RushCost(5 * 60));
            Assert.AreEqual(106, Balance.RushCost(3600));
            Assert.AreEqual(1346, Balance.RushCost(86400));
            for (int m = 1; m < 1440; m *= 2)
            {
                Assert.Greater(Balance.RushCost(m * 120), Balance.RushCost(m * 60));
                Assert.LessOrEqual(Balance.RushCost(m * 120), 2 * Balance.RushCost(m * 60));
            }
        }

        [Test]
        public void WrenchesFromAnAdvertNuggetsAndLevels()
        {
            _s.State.wrenches = 0;
            Assert.IsTrue(_s.RewardAd(AdReward.Wrench).Ok);
            Assert.AreEqual(1, _s.Wrenches);
            _s.State.nuggets = Balance.WrenchNuggets;
            Assert.IsTrue(_s.BuyWrench().Ok);
            Assert.AreEqual(2, _s.Wrenches);
            Assert.AreEqual(0, _s.State.nuggets);
            Assert.IsFalse(_s.BuyWrench().Ok);
            _s.AddXp(Balance.XpForNextLevel(_s.State.level));
            Assert.AreEqual(2 + Balance.LevelUpWrenches, _s.Wrenches);
            for (int i = 0; i < 10; i++) _s.RewardAd(AdReward.Wrench);
            Assert.AreEqual(0, _s.AdsLeft(AdReward.Wrench), "a daily limit");
        }
    }
}
