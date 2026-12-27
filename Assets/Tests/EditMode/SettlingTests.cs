using System.Collections.Generic;
using System.Linq;
using Ironhorse.Core;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    /// <summary>What was earned, paid for or under way survives the turn of a season, a night, a charter and a phone clock put right.</summary>
    public class SettlingTests
    {
        ManualClock _clock;
        GameSession _s;
        readonly List<string> _said = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualClock(Balance.SeasonEpoch + Balance.SeasonSeconds * 3 + 3600);
            _said.Clear();
            Play(GameSession.NewGame(_clock.Now, 9));
            _s.State.level = 12;
            _s.State.settings.tutorialDone = true;
            _s.Tick();
        }

        void Play(GameState st) { _s = new GameSession(st, _clock); _s.Notify += _said.Add; }

        [Test]
        public void RailPass_RewardsNotTapped_ArePaidWhenTheSeasonTurns()
        {
            var st = _s.State;
            st.passXp = Balance.PassTiers * Balance.PassXpPerTier;
            st.passPremium = true;
            Assert.IsTrue(_s.ClaimPass(1, false).Ok);
            int nuggets = 0, trains = st.trains.Count;
            for (int t = 1; t <= Balance.PassTiers; t++) nuggets += Catalog.PassTiers[t - 1].Premium.Nuggets + (t > 1 ? Catalog.PassTiers[t - 1].Free.Nuggets : 0);
            int had = st.nuggets, level = st.level;
            _clock.Advance(Balance.SeasonSeconds);
            Play(st);
            _s.Tick();
            Assert.GreaterOrEqual(st.nuggets, had + nuggets, "every nugget reward of both tracks but the one already taken");
            Assert.Greater(st.trains.Count, trains, "the pass engine arrives");
            Assert.IsTrue(_said.Any(x => x.Contains("pass rewards")));
            Assert.IsFalse(st.passPremium);
            Assert.AreEqual(0, st.passXp);
            int after = st.nuggets;
            _s.Tick();
            Assert.AreEqual(after, st.nuggets, "once");
        }

        [Test]
        public void RailPass_WaitsForTheServersTime()
        {
            _s.State.passPremium = true;
            _s.AwaitingServerTime = true;
            _clock.Advance(Balance.SeasonSeconds);          // the phone's clock was set ahead
            _s.Tick();
            Assert.IsTrue(_s.State.passPremium);
            _s.ServerTime(_clock.Now - Balance.SeasonSeconds);
            _s.Tick();
            Assert.IsTrue(_s.State.passPremium, "the server says the season is still on");
        }

        [Test]
        public void DailyJobsAndChests_FinishedButNotTapped_ArePaidAtMidnight()
        {
            var st = _s.State;
            foreach (var t in st.dailyTasks) t.baseline = -10000000;
            Assert.IsTrue(st.dailyTasks.Count > 0 && Enumerable.Range(0, st.dailyTasks.Count).All(i => _s.IsDailyDone(st.dailyTasks[i])));
            int xp = st.dailyTasks.Count * Frontier.DailyTaskPoints, week = st.weeklyPoints;
            _clock.Advance(86400);
            _s.Tick();
            if (st.weeklyPoints != 0) Assert.AreEqual(week + xp, st.weeklyPoints);
            Assert.IsTrue(_said.Any(x => x.Contains("dispatcher paid out")));
            Assert.IsTrue(st.dailyTasks.All(t => !t.claimed));
        }

        [Test]
        public void ClockSetAheadAndPutRight_NothingStandsStill()
        {
            var st = _s.State;
            _clock.Advance(20 * 86400);
            _s.Tick();
            Assert.IsTrue(_s.ClaimPayday().Ok);
            st.fuel = 5; st.fuelAt = _clock.Now;
            var t = st.trains[0];
            Assert.IsTrue(_s.Dispatch(t.uid, "pinecrest").Ok);
            double trip = t.arrivesAt - t.departedAt;
            t.wear = 0.5f; t.wearAt = _clock.Now;
            st.contracts.Add(new ContractState { uid = 9001, express = true, expiresAt = _clock.Now + Hooks.ExpressSeconds });
            st.contracts.Add(new ContractState { uid = 9002, rush = true, expiresAt = _clock.Now + 3600 });
            st.comboUntil = _clock.Now + Frontier.ComboWindow;
            _clock.Advance(-20 * 86400);
            _s.Tick();
            double now = _clock.Now;
            Assert.IsTrue(st.contracts.All(c => c.expiresAt <= now + 86400), "telegrams and rush orders still run out");
            Assert.LessOrEqual(st.comboUntil, now + Frontier.ComboWindow);
            Assert.AreEqual(trip, t.arrivesAt - t.departedAt, 0.01);
            Assert.LessOrEqual(t.arrivesAt, now + trip + 1);
            foreach (double at in new[] { st.fuelAt, t.wearAt }.Concat(st.buildings.Select(b => b.lastCollectAt))) Assert.LessOrEqual(at, now + 5);
            Assert.LessOrEqual(st.nextContractAt, now + Balance.ContractRefreshSeconds);
            Assert.LessOrEqual(st.nextPeddlerAt, now + Frontier.PeddlerGapMax + Frontier.PeddlerStay);
            int fuel = _s.Fuel;
            _clock.Advance(3600);
            Assert.Greater(_s.Fuel, fuel, "the tender fills again");
            _clock.Advance(86400);
            Assert.IsTrue(_s.CanClaimPayday, "without closing the game");
        }

        [Test]
        public void AwayForADay_TheOrderBoardIsFull()
        {
            _s.State.contracts.RemoveAll(c => !c.express && !c.rush);
            _s.State.nextContractAt = _clock.Now + 10;
            _clock.Advance(86400);
            _s.Tick();
            Assert.AreEqual(_s.ContractSlots, _s.State.contracts.Count(c => !c.express && !c.rush));
        }

        [Test]
        public void Charter_KeepsTheStoryAndWhatWasBought()
        {
            var st = _s.State;
            st.level = 18;
            _s.Tick();
            foreach (var p in st.projects) { p.done = true; p.stage = 99; }
            string raw = _s.StorySeason.RawId;
            st.inventory.Change(raw, 40);
            st.inventory.Change(Balance.Springs, 12);
            st.hiredCrew = 2;
            _s.Apply(new Grant { Fuel = 500 });
            int springs = _s.Amount(Balance.Springs), had = _s.Amount(raw), fuel = _s.Fuel;
            st.dailyTasks[0].baseline = -10000000; // finished, not tapped
            int points = st.dailyPoints;
            Assert.IsTrue(_s.CharterNewTerritory().Ok);
            Assert.AreEqual(points + Frontier.DailyTaskPoints, st.dailyPoints);
            Assert.AreEqual(springs, _s.Amount(Balance.Springs));
            Assert.AreEqual(had, _s.Amount(raw));
            Assert.AreEqual(2, st.hiredCrew);
            Assert.AreEqual(fuel, _s.Fuel);
            Assert.IsTrue(_s.StoryActive, "a season under way isn't shut by going back to level 1");
        }

        [Test]
        public void Rivets_KeepComingAtEveryLevel()
        {
            foreach (int level in new[] { 1, 5, 9, 30 }) CollectionAssert.Contains(Balance.PartsAt(level), "rivets");
        }

        [Test]
        public void Advice_SaysFillTheOrder_NotThatTheWarehouseIsFull()
        {
            var st = _s.State;
            st.inventory.Clear();
            st.inventory.Change("timber", _s.WarehouseCapacity);
            st.contracts.Clear();
            var c = new ContractState { uid = 9999, client = "Mayor Quill", rewardCoins = 10 };
            c.requirements.Add(new ResourceAmount("timber", 5));
            st.contracts.Add(c);
            var t = st.trains[0]; // home, with no room to unload
            t.destinationId = "pinecrest"; t.cargoId = "timber"; t.cargoAmount = 10; t.departedAt = _clock.Now - 100; t.arrivesAt = _clock.Now - 1;
            Assert.AreNotEqual(AdviceKind.WarehouseFull, _s.NextAction().Kind);
            st.contracts.Clear();
            var people = new TrainState { uid = 777, defId = t.defId, destinationId = "pinecrest", cargoId = GameDatabase.Resources.First(r => r.IsPassenger).Id, cargoAmount = 5, departedAt = t.departedAt, arrivesAt = _clock.Now };
            st.trains.Add(people); // passengers need no room
            Assert.AreEqual(777, _s.NextAction().Uid);
        }

        [Test]
        public void Payday_ClaimedAheadOffline_IsWaitedOut()
        {
            _s.ServerTime(_clock.Now);
            Assert.IsTrue(_s.ClaimPayday().Ok);
            for (int i = 0; i < 4; i++) { _clock.Advance(86400); Assert.IsTrue(_s.ClaimPayday().Ok); } // no server to ask
            _clock.Advance(-4 * 86400);
            _s.Tick();
            _s.ServerTime(_clock.Now);
            for (int day = 0; day < 4; day++) { Assert.IsFalse(_s.CanClaimPayday, "day " + day); _clock.Advance(86400); _s.ServerTime(_clock.Now); }
            _clock.Advance(86400);
            Assert.IsTrue(_s.CanClaimPayday, "waited out, not locked for good");
        }

        [Test]
        public void Payday_HonestDaysOffline_AreAllPaid()
        {
            _s.ServerTime(_clock.Now);
            for (int i = 0; i < 5; i++) { Assert.IsTrue(_s.ClaimPayday().Ok); _clock.Advance(86400); }
            _s.ServerTime(_clock.Now);
            Assert.IsTrue(_s.CanClaimPayday);
            Assert.AreEqual(5, _s.PaydayStreak);
        }

        [Test]
        public void Payday_WithTheServersTime_IgnoresThePhonesClock()
        {
            _s.ServerTime(_clock.Now);
            Assert.IsTrue(_s.ClaimPayday().Ok);
            double real = _clock.Now;
            _clock.Advance(3 * 86400);
            _s.ServerTime(real + 60);
            Assert.IsFalse(_s.CanClaimPayday);
        }

        [Test]
        public void CloudRailroad_BringsWhatWasPaidForHere_Once()
        {
            var cloud = GameSession.NewGame(_clock.Now, 9);
            Assert.IsTrue(_s.GrantPurchase("ironhorse.nuggets_550", "tx-1").Ok);
            var there = new GameSession(cloud, _clock);
            int had = there.Nuggets;
            there.CarryPurchases(_s.State);
            Assert.AreEqual(had + 550, there.Nuggets);
            there.CarryPurchases(_s.State);
            Assert.AreEqual(had + 550, there.Nuggets, "the same payment isn't paid twice");
            Assert.IsFalse(there.GrantPurchase("ironhorse.nuggets_550", "tx-1").Ok);
        }

        [Test]
        public void CloudRailroad_KnowsOnePaymentByEitherName_AndTwoPaymentsApart()
        {
            var m = _s.BeginPurchase("ironhorse.nuggets_550");
            var cloud = GameSession.NewGame(_clock.Now, 9);
            cloud.pendingPurchases.Add(new PendingPurchase { productId = m.productId, startedAt = m.startedAt }); // both copies wait for the same payment
            var there = new GameSession(cloud, _clock);
            int had = there.Nuggets;
            Assert.IsTrue(_s.GrantPurchase("ironhorse.nuggets_550", "store-1", m).Ok);
            Assert.IsTrue(_s.GrantPurchase("ironhorse.nuggets_550", "store-2").Ok); // a second one, at the same moment
            _clock.Advance(3600);
            Assert.AreEqual(1, there.ReconcilePurchases(new[] { new StoreReceipt("ironhorse.nuggets_550", "rc-1", m.startedAt + 5) }).Count);
            there.CarryPurchases(_s.State);
            Assert.AreEqual(had + 2 * 550, there.Nuggets);
            Assert.IsFalse(there.HasPendingPurchases);
        }

        [Test]
        public void CloudRailroad_WithOneOfTwoPaymentsUnderTheOthersMarker_GetsBoth()
        {
            const string pack = "ironhorse.nuggets_550";
            var a = _s.BeginPurchase(pack);
            var cloud = GameSession.NewGame(_clock.Now, 9);
            cloud.pendingPurchases.Add(new PendingPurchase { productId = pack, startedAt = a.startedAt });
            var there = new GameSession(cloud, _clock);
            int had = there.Nuggets;
            _clock.Advance(600);
            var b = _s.BeginPurchase(pack);
            var paid = new[] { new StoreReceipt(pack, "rc-a", a.startedAt + 5), new StoreReceipt(pack, "rc-b", b.startedAt + 5) };
            Assert.AreEqual(2, _s.ReconcilePurchases(paid).Count);
            Assert.AreEqual(1, there.ReconcilePurchases(paid).Count); // takes the newest payment for its only marker
            for (int again = 0; again < 2; again++) { there.CarryPurchases(_s.State); Assert.AreEqual(had + 2 * 550, there.Nuggets); }
        }

        [Test]
        public void CloudRailroad_PaymentsUnderSwappedMarkers_AreNotPaidAThirdTime()
        {
            const string pack = "ironhorse.nuggets_550";
            PaidItem P(string id, double at) { return new PaidItem { productId = pack, transactionId = id, startedAt = at }; }
            var old = GameSession.NewGame(_clock.Now, 9);
            old.paid.Add(P("b", 100)); old.paid.Add(P("b", 700));
            _s.State.paid.Add(P("a", 100)); _s.State.paid.Add(P("b", 700));
            int had = _s.Nuggets;
            _s.CarryPurchases(old);
            Assert.AreEqual(had, _s.Nuggets);
            Assert.AreEqual(2, _s.State.paid.Count);
        }

        [Test]
        public void CloudRailroad_WithAnEarlierTryStillWaiting_DoesNotGetACarriedPackAgain()
        {
            const string pack = "ironhorse.nuggets_550";
            var a = _s.BeginPurchase(pack);
            var cloud = GameSession.NewGame(_clock.Now, 9);
            cloud.pendingPurchases.Add(new PendingPurchase { productId = pack, startedAt = a.startedAt });
            var there = new GameSession(cloud, _clock);
            int had = there.Nuggets;
            _clock.Advance(600);
            var b = _s.BeginPurchase(pack);
            Assert.IsTrue(_s.GrantPurchase(pack, "store-b", b).Ok);
            there.CarryPurchases(_s.State);
            Assert.AreEqual(had + 550, there.Nuggets);
            // RevenueCat names the same payment differently; the earlier try was never charged.
            there.ReconcilePurchases(new[] { new StoreReceipt(pack, "rc-b", b.startedAt + 5) });
            Assert.AreEqual(had + 550, there.Nuggets);
            // It is approved after all: that one is owed.
            there.ReconcilePurchases(new[] { new StoreReceipt(pack, "rc-b", b.startedAt + 5), new StoreReceipt(pack, "rc-a", b.startedAt + 90) });
            Assert.AreEqual(had + 2 * 550, there.Nuggets);
        }

        [Test]
        public void Purchase_OnAPhoneWithItsClockAhead_AndNoServer_IsStillDelivered()
        {
            _clock.Advance(480);
            _s.BeginPurchase("ironhorse.nuggets_100");
            _clock.Advance(-480); // put right before the game is opened again
            Assert.AreEqual(1, _s.ReconcilePurchases(new[] { new StoreReceipt("ironhorse.nuggets_100", "tx-late", _clock.Now + 20) }).Count);
        }

        [Test]
        public void FlyingWestAcrossMonday_KeepsTheRaceScore()
        {
            var st = _s.State;
            st.raceScore = 7;
            int week = st.raceWeek;
            Assert.Greater(week, 0);
            _s.UtcOffsetSeconds = -((_clock.Now % (7 * 86400)) + 86400 * 4);   // still last week over there
            _s.Tick();
            Assert.AreEqual(week, st.raceWeek);
            Assert.AreEqual(7, _s.RaceScore);
        }

        [Test]
        public void TerritoryMap_PinsDontCoverEachOther()
        {
            // The board is 1756 x 580 units inside its margins, a pin 260 x 160, the town's own badge in the middle.
            var at = GameDatabase.Destinations.Select(d => (d.Id, x: d.MapX * 1756, y: d.MapY * 580)).ToList();
            foreach (var a in at)
            {
                Assert.IsTrue(System.Math.Abs(a.x - 878) >= 260 || a.y - 80 >= 332 || a.y + 80 <= 190, a.Id + " and the town");
                foreach (var b in at)
                    if (a.Id != b.Id) Assert.IsTrue(System.Math.Abs(a.x - b.x) >= 260 || System.Math.Abs(a.y - b.y) >= 160, a.Id + " and " + b.Id);
            }
        }
    }
}
