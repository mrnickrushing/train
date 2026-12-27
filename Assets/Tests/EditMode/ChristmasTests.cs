using System;
using System.Linq;
using Ironhorse.Core;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    public class ChristmasTests
    {
        ManualClock _clock;
        GameSession _s;

        static double At(int year, int month, int day, int hour = 10) { return new DateTimeOffset(year, month, day, hour, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(); }

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualClock(At(2026, 12, 3));
            var state = GameSession.NewGame(_clock.Now, 5);
            state.level = 4;
            state.settings.tutorialDone = true;
            _s = new GameSession(state, _clock);
            _s.Tick();
        }

        void Go(int year, int month, int day, int hour = 10) { _clock.Now = At(year, month, day, hour); _s.Tick(); }

        [Test]
        public void AWrongDateSetBack_KeepsTheEventAndThePass()
        {
            _s.State.christmas.premium = true;
            _s.State.passPremium = true; _s.State.passXp = 321;
            Go(2025, 12, 3);      // the phone's year wrong
            Go(2026, 12, 4);      // and corrected
            Assert.AreEqual(2026, _s.State.christmas.year);
            Assert.IsTrue(_s.State.christmas.premium);
            Assert.IsTrue(_s.State.passPremium);
            Assert.AreEqual(321, _s.State.passXp);
        }

        [Test]
        public void Event_RunsFromDecemberFirstToTheTwentySixth_LocalTime()
        {
            Assert.IsTrue(_s.ChristmasActive);
            Assert.AreEqual(2026, _s.State.christmas.year);
            Go(2026, 11, 30);
            Assert.IsFalse(_s.ChristmasActive);
            Assert.IsFalse(_s.ChristmasSeason);
            Go(2026, 12, 26, 23);
            Assert.IsTrue(_s.ChristmasActive);
            Assert.AreEqual(3600, _s.ChristmasEndsIn, 1);
            Go(2026, 12, 27, 1);
            Assert.IsFalse(_s.ChristmasActive);
            // 11 pm on the 26th in California is already the 27th in UTC: the event goes by the player's clock.
            _clock.Now = At(2026, 12, 27, 6);
            _s.UtcOffsetSeconds = -8 * 3600;
            Assert.IsTrue(_s.ChristmasActive);
        }

        [Test]
        public void Event_WaitsForLevelTwoAndTheTutorial()
        {
            var state = GameSession.NewGame(_clock.Now, 6);
            var s = new GameSession(state, _clock);
            Assert.IsTrue(s.ChristmasSeason, "the snow comes for everyone");
            Assert.IsFalse(s.ChristmasActive);
            state.level = 3;
            Assert.IsTrue(s.ChristmasActive);
        }

        [Test]
        public void Welcome_IsNewOnce_AndCountsTheDaysLeft()
        {
            Assert.IsTrue(_s.ChristmasWelcomePending);
            Assert.AreEqual(24, _s.ChristmasDaysLeft, "December 3 to 26, today included");
            _s.MarkChristmasWelcomed();
            Assert.IsFalse(_s.ChristmasWelcomePending, "later launches show the reminder wording");
            Go(2026, 12, 26, 23);
            Assert.AreEqual(1, _s.ChristmasDaysLeft);
            Go(2026, 12, 27, 1);
            Assert.AreEqual(0, _s.ChristmasDaysLeft);
            Assert.IsTrue(Christmas.InSeason(new DateTime(2026, 12, 1)));
            Assert.IsTrue(Christmas.InSeason(new DateTime(2026, 12, 26, 23, 59, 0)));
            Assert.IsFalse(Christmas.InSeason(new DateTime(2026, 12, 27)));
            Assert.IsFalse(Christmas.InSeason(new DateTime(2026, 11, 30)));
        }

        [Test]
        public void DispatchCanes_AreWhatASentTrainEarns_AndNothingOutOfSeason()
        {
            Assert.AreEqual(Christmas.CanesFor(Balance.PassXpDispatch), _s.DispatchCanes);
            int before = _s.State.christmas.earned;
            _s.AddPassXp(Balance.PassXpDispatch);
            Assert.AreEqual(_s.DispatchCanes, _s.State.christmas.earned - before);
            Go(2026, 12, 27, 1);
            Assert.AreEqual(0, _s.DispatchCanes);
        }

        [Test]
        public void Canes_ComeWithSeasonXp_OnlyDuringTheEvent()
        {
            _s.AddPassXp(Balance.PassXpDispatch);
            Assert.AreEqual(Christmas.CanesFor(Balance.PassXpDispatch), _s.Canes);
            Assert.AreEqual(3, _s.Canes);
            Go(2027, 1, 5);
            _s.AddPassXp(100);
            Assert.AreEqual(3, _s.Canes, "no canes after Christmas");
        }

        [Test]
        public void Pass_TiersFillFromCanesEarned_AndPremiumCostsNuggets()
        {
            _s.AddPassXp(Christmas.CanesPerTier * Christmas.PassXpPerCane * Christmas.PremiumLocoTier);
            Assert.AreEqual(Christmas.PremiumLocoTier, _s.XmasTier);
            int coins = _s.Coins;
            Assert.IsTrue(_s.ClaimXmas(1, false).Ok);
            Assert.Greater(_s.Coins, coins);
            Assert.IsFalse(_s.ClaimXmas(1, false).Ok, "claimed once");
            Assert.IsFalse(_s.ClaimXmas(13, false).Ok, "not reached");
            Assert.IsFalse(_s.ClaimXmas(1, true).Ok, "premium is locked");

            _s.State.nuggets = Christmas.PremiumNuggets - 1;
            Assert.IsFalse(_s.BuyXmasPremium().Ok);
            _s.State.nuggets = Christmas.PremiumNuggets;
            Assert.IsTrue(_s.BuyXmasPremium().Ok);
            Assert.AreEqual(0, _s.Nuggets);
            Assert.IsFalse(_s.BuyXmasPremium().Ok, "bought once");

            _s.State.platforms = Balance.Platforms;
            int trains = _s.State.trains.Count;
            Assert.IsTrue(_s.ClaimXmas(Christmas.PremiumLocoTier, true).Ok);
            Assert.AreEqual(trains + 1, _s.State.trains.Count);
            Assert.IsTrue(_s.State.trains.Any(t => t.defId == Christmas.Loco));
        }

        [Test]
        public void Pass_SpendingCanesDoesNotLowerTheTier()
        {
            _s.AddPassXp(Christmas.CanesPerTier * Christmas.PassXpPerCane * 2);
            Assert.AreEqual(2, _s.XmasTier);
            Assert.IsTrue(_s.BuyMarket("fuel").Ok);
            Assert.AreEqual(2, _s.XmasTier);
            Assert.AreEqual(Christmas.CanesPerTier * 2 - Christmas.MarketItem("fuel").Canes, _s.Canes);
        }

        [Test]
        public void FreeTrack_GivesTenEvergreenBlueprintsWithTheMarket()
        {
            int plans = Enumerable.Range(1, Christmas.Tiers).Sum(t => Christmas.FreeReward(t, 5).BlueprintLoco == Christmas.Loco ? Christmas.FreeReward(t, 5).Blueprints : 0);
            plans += Christmas.MarketItem("bp").Stock;
            Assert.GreaterOrEqual(plans, GameDatabase.Locomotive(Christmas.Loco).Blueprints, "a free player can build the Evergreen Express");
        }

        [Test]
        public void Advent_TodayIsFree_MissedDoorsCostNuggets_FutureDoorsAreShut()
        {
            Assert.AreEqual(GameSession.AdventDoor.Today, _s.Advent(3));
            Assert.AreEqual(GameSession.AdventDoor.Missed, _s.Advent(1));
            Assert.AreEqual(GameSession.AdventDoor.Locked, _s.Advent(4));
            Assert.AreEqual(1, _s.ChristmasClaimable, "today's door waits on the HUD badge");

            int nuggets = _s.Nuggets;
            Assert.IsTrue(_s.OpenAdvent(3).Ok);
            Assert.AreEqual(nuggets + _s.AdventGrant(3).Nuggets, _s.Nuggets, "today's door is free");
            Assert.AreEqual(GameSession.AdventDoor.Opened, _s.Advent(3));
            Assert.IsFalse(_s.OpenAdvent(3).Ok);
            Assert.IsFalse(_s.OpenAdvent(4).Ok);
            Assert.AreEqual(0, _s.ChristmasClaimable);

            _s.State.nuggets = Christmas.AdventCatchUpNuggets - 1;
            Assert.IsFalse(_s.OpenAdvent(1).Ok);
            _s.State.nuggets = Christmas.AdventCatchUpNuggets;
            Assert.IsTrue(_s.OpenAdvent(1).Ok);
            Assert.AreEqual(_s.AdventGrant(1).Nuggets, _s.Nuggets);
            Assert.AreEqual(_s.AdventGrant(1).Canes + _s.AdventGrant(3).Canes, _s.State.christmas.earned);
        }

        [Test]
        public void Advent_AnAdvertOpensAMissedDoor()
        {
            Assert.IsTrue(_s.RewardAd(AdReward.Advent, 2).Ok);
            Assert.AreEqual(GameSession.AdventDoor.Opened, _s.Advent(2));
            Assert.IsFalse(_s.RewardAd(AdReward.Advent, 2).Ok, "already open");
            Assert.AreEqual(Balance.AdDailyLimit(AdReward.Advent) - 1, _s.AdsLeft(AdReward.Advent), "a failed open doesn't use up an advert");
        }

        [Test]
        public void Wishes_FillTheBoard_PayCanes_AndComeBackAfterAWait()
        {
            Assert.AreEqual(Christmas.WishSlots, _s.State.christmas.wishes.Count);
            Assert.AreEqual(Christmas.WishSlots, _s.State.christmas.wishes.Select(w => w.resourceId).Distinct().Count(), "different goods");
            var w = _s.State.christmas.wishes[0];
            _s.State.inventory.RemoveAll(r => r.id == w.resourceId);
            Assert.IsFalse(_s.GrantWish(w.uid).Ok, "the warehouse is short");
            _s.State.inventory.Change(w.resourceId, w.amount);
            int coins = _s.Coins;
            Assert.IsTrue(_s.GrantWish(w.uid).Ok);
            Assert.AreEqual(w.canes, _s.Canes);
            Assert.AreEqual(coins + w.coins, _s.Coins);
            Assert.AreEqual(0, _s.Amount(w.resourceId));
            Assert.AreEqual(Christmas.WishSlots - 1, _s.State.christmas.wishes.Count);
            _clock.Advance(Christmas.WishGap - 60); _s.Tick();
            Assert.AreEqual(Christmas.WishSlots - 1, _s.State.christmas.wishes.Count);
            _clock.Advance(120); _s.Tick();
            Assert.AreEqual(Christmas.WishSlots, _s.State.christmas.wishes.Count);
            Assert.IsTrue(_s.SkipWish(_s.State.christmas.wishes[0].uid).Ok);
            Assert.AreEqual(Christmas.WishSlots - 1, _s.State.christmas.wishes.Count);
            Go(2026, 12, 27);
            Assert.AreEqual(0, _s.State.christmas.wishes.Count, "wishes go when Christmas does");
        }

        [Test]
        public void Market_SpendsCanes_WithLimitedStock()
        {
            var bp = Christmas.MarketItem("bp");
            Assert.IsFalse(_s.BuyMarket("bp").Ok, "no canes yet");
            _s.AddPassXp(bp.Canes * Christmas.PassXpPerCane * (bp.Stock + 1));
            for (int i = 0; i < bp.Stock; i++) Assert.IsTrue(_s.BuyMarket("bp").Ok);
            Assert.AreEqual(bp.Stock, _s.BlueprintsOf(Christmas.Loco));
            Assert.IsFalse(_s.BuyMarket("bp").Ok, "sold out");
            Assert.AreEqual(bp.Canes, _s.Canes);
            Go(2026, 12, 28);
            Assert.IsFalse(_s.BuyMarket("fuel").Ok, "closed after Christmas");
        }

        [Test]
        public void XmasPass_Purchase_OpensThePremiumTrack_Once()
        {
            Assert.IsFalse(_s.State.christmas.premium);
            Assert.IsTrue(_s.GrantPurchase(Catalog.XmasPass, "t1").Ok);
            Assert.IsTrue(_s.State.christmas.premium);
            Assert.IsFalse(_s.GrantPurchase(Catalog.XmasPass, "t1").Ok, "same transaction");
            Assert.IsFalse(_s.CanBuy(Catalog.XmasPass).Ok, "already premium");
            int n = _s.Nuggets;
            Assert.IsTrue(_s.GrantPurchase(Catalog.XmasPass, "t2").Ok, "paid for all the same: nuggets instead");
            Assert.AreEqual(n + Christmas.PremiumNuggets, _s.Nuggets);
            Assert.IsFalse(_s.BuyXmasPremium().Ok);
        }

        [Test]
        public void AfterChristmas_NothingIsSold_AndALatePurchasePaysNuggets()
        {
            Go(2026, 12, 28);
            Assert.IsFalse(_s.CanBuy(Catalog.CanesSmall).Ok);
            int n = _s.Nuggets, canes = _s.Canes;
            Assert.IsTrue(_s.GrantPurchase(Catalog.CanesSmall, "late").Ok);
            Assert.Greater(_s.Nuggets, n);
            Assert.AreEqual(canes, _s.Canes);
        }

        [Test]
        public void CanePacks_AddCanes_AndCountTowardTheTier()
        {
            Assert.IsTrue(_s.GrantPurchase(Catalog.CanesLarge, "c1").Ok);
            Assert.AreEqual(Christmas.CanePackLarge, _s.Canes);
            Assert.AreEqual(Christmas.CanePackLarge / Christmas.CanesPerTier, _s.XmasTier);
            Assert.IsTrue(_s.GrantPurchase(Catalog.CanesSmall, "c2").Ok);
            Assert.AreEqual(Christmas.CanePackLarge + Christmas.CanePackSmall, _s.Canes);
        }

        [Test]
        public void Sleigh_CanBeCaughtOnceADay()
        {
            Assert.IsTrue(_s.SleighReady);
            int canes = _s.Canes, nuggets = _s.Nuggets;
            Assert.IsTrue(_s.CatchSleigh().Ok);
            Assert.AreEqual(canes + Christmas.SleighReward(_s.State.level).Canes, _s.Canes);
            Assert.AreEqual(nuggets + 5, _s.Nuggets);
            Assert.IsFalse(_s.SleighReady);
            Assert.IsFalse(_s.CatchSleigh().Ok, "once a day");
            Go(2026, 12, 4, 1);
            Assert.IsTrue(_s.SleighReady, "a new day, a new chance");
            Go(2026, 12, 27);
            Assert.IsFalse(_s.SleighReady, "no sleigh after Christmas");
        }

        [Test]
        public void Presents_AppearInTown_AndPayCanes()
        {
            var ev = new MapEventState { uid = 999, kind = MapEventKind.Present, startsAt = _clock.Now, expiresAt = _clock.Now + Christmas.PresentSeconds };
            _s.State.events.Add(ev);
            Assert.IsTrue(_s.ClaimEvent(999).Ok);
            Assert.AreEqual(Christmas.PresentCanes(_s.Level), _s.Canes);
            Assert.AreEqual(1, _s.State.christmas.presentsFound);
        }

        [Test]
        public void Rewards_CanBeClaimedUntilNewYearsEve_ThenANewChristmasStartsOver()
        {
            _s.AddPassXp(Christmas.CanesPerTier * Christmas.PassXpPerCane);
            Go(2026, 12, 30);
            Assert.IsFalse(_s.ChristmasActive);
            Assert.IsTrue(_s.ChristmasOpen, "tier 1 still waits");
            Assert.IsTrue(_s.ClaimXmas(1, false).Ok);
            Assert.IsFalse(_s.ChristmasOpen);
            Go(2027, 12, 2);
            Assert.IsTrue(_s.ChristmasActive);
            Assert.AreEqual(2027, _s.State.christmas.year);
            Assert.AreEqual(0, _s.State.christmas.earned);
            Assert.AreEqual(0, _s.XmasTier);
        }

        [Test]
        public void Evergreen_WithEveryPlatformFull_ComesAsAFullBlueprintSet()
        {
            _s.State.platforms = Balance.Platforms;
            while (_s.State.trains.Count < _s.FleetCapacity) _s.State.trains.Add(new TrainState { uid = 9000 + _s.State.trains.Count, defId = "lark", platform = _s.State.trains.Count });
            _s.AddPassXp(Christmas.CanesPerTier * Christmas.PassXpPerCane * Christmas.PremiumLocoTier);
            _s.State.nuggets = Christmas.PremiumNuggets;
            Assert.IsTrue(_s.BuyXmasPremium().Ok);
            int trains = _s.State.trains.Count;
            Assert.IsTrue(_s.ClaimXmas(Christmas.PremiumLocoTier, true).Ok);
            Assert.AreEqual(trains, _s.State.trains.Count);
            Assert.AreEqual(GameDatabase.Locomotive(Christmas.Loco).Blueprints, _s.BlueprintsOf(Christmas.Loco));
            Assert.AreEqual(0, _s.Nuggets, "no nugget payout instead");
        }

        [Test]
        public void Evergreen_IsNeverACrateBlueprint()
        {
            foreach (var d in GameDatabase.Locomotives.Where(d => d.Blueprints > 0 && !d.Seasonal)) _s.State.album.Add(d.Id);
            for (int i = 0; i < 300; i++)
            {
                var t = _s.State.trains[0];
                t.crate = true;
                _s.OpenCrate(t.uid);
                Assert.AreNotEqual(Christmas.Loco, _s.LastCrate.BlueprintLoco);
            }
        }
    }
}
