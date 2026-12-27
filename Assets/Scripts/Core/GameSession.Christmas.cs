using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    // Christmas on the Frontier: December 1 to 26 (local time). Candy canes come from everything that earns Season
    // Pass XP, daily jobs, advent doors, wishes and presents; they fill the Christmas Pass and buy things at the
    // Christmas Market. Content and tuning live in Christmas.cs.
    public sealed partial class GameSession
    {
        public event Action<WishState> WishArrived;

        void RepairChristmas()
        {
            if (State.christmas == null) State.christmas = new ChristmasState();
            var x = State.christmas;
            if (x.claimedFree == null) x.claimedFree = new List<int>();
            if (x.claimedPremium == null) x.claimedPremium = new List<int>();
            if (x.advent == null) x.advent = new List<int>();
            if (x.wishes == null) x.wishes = new List<WishState>();
            if (x.market == null) x.market = new List<ResourceAmount>();
            x.wishes.RemoveAll(w => w == null || GameDatabase.Resource(w.resourceId) == null);
            if (x.canes < 0) x.canes = 0;
        }

        // ================================================================ Calendar

        /// <summary>Today's date on the player's clock.</summary>
        public DateTime LocalDate { get { return DateTimeOffset.FromUnixTimeSeconds((long)Math.Floor(Now + UtcOffsetSeconds)).UtcDateTime; } }

        /// <summary>December 1 to 26: snow on the ground and the town tree up, whatever the player's level.</summary>
        public bool ChristmasSeason { get { return Christmas.InSeason(LocalDate); } }

        /// <summary>The event is on for this player: canes can be earned, wishes arrive, presents turn up.</summary>
        public bool ChristmasActive { get { return ChristmasSeason && State.level >= Christmas.UnlockLevel && PastTutorial; } }

        /// <summary>The Christmas board can be opened: during the event, and until the 31st while rewards wait.</summary>
        public bool ChristmasOpen
        {
            get
            {
                if (ChristmasActive) return true;
                var d = LocalDate;
                return d.Month == Christmas.Month && d.Day <= Christmas.ClaimUntilDay && State.christmas.year == d.Year && ChristmasClaimable > 0;
            }
        }

        /// <summary>Day of the month (1..31) in December, 0 otherwise.</summary>
        public int ChristmasDay { get { var d = LocalDate; return d.Month == Christmas.Month ? d.Day : 0; } }

        /// <summary>Seconds until the event ends (local midnight after the 26th); 0 when it isn't on.</summary>
        public double ChristmasEndsIn
        {
            get
            {
                var d = LocalDate;
                if (!ChristmasSeason) return 0;
                var end = new DateTime(d.Year, Christmas.Month, Christmas.LastDay, 0, 0, 0, DateTimeKind.Utc).AddDays(1);
                return Math.Max(0, (end - d).TotalSeconds);
            }
        }

        /// <summary>Seconds until the last day to claim rewards ends.</summary>
        public double ChristmasClaimEndsIn
        {
            get
            {
                var d = LocalDate;
                if (d.Month != Christmas.Month) return 0;
                var end = new DateTime(d.Year, Christmas.Month, Christmas.ClaimUntilDay, 0, 0, 0, DateTimeKind.Utc).AddDays(1);
                return Math.Max(0, (end - d).TotalSeconds);
            }
        }

        /// <summary>A new Christmas starts the progress over (canes, pass, calendar, market stock).</summary>
        void RollChristmas()
        {
            int year = LocalDate.Year;
            if (!ChristmasSeason || year <= State.christmas.year) return;      // an earlier year on the clock is a wrong clock
            State.christmas = new ChristmasState { year = year };
        }

        bool TickChristmas()
        {
            if (!ChristmasActive)
            {
                // Wishes and presents don't outlast the event.
                bool cleared = State.christmas.wishes.Count > 0;
                State.christmas.wishes.Clear();
                if (State.events.RemoveAll(e => e.kind == MapEventKind.Present) > 0) cleared = true;
                return cleared;
            }
            int before = State.christmas.year;
            RollChristmas();
            bool changed = before != State.christmas.year;
            if (TickWishes()) changed = true;
            return changed;
        }

        // ================================================================ Candy canes

        public int Canes { get { return State.christmas.canes; } }

        /// <summary>Canes earned by playing; only while the event is on.</summary>
        void EarnCanes(int n)
        {
            if (n <= 0 || !ChristmasActive) return;
            GiveCanes(n);
        }

        /// <summary>Canes from a reward (advent door, pass, wish): counted even on the last minutes of the event.</summary>
        void GiveCanes(int n)
        {
            RollChristmas();
            State.christmas.canes += n;
            State.christmas.earned += n;
        }

        // ================================================================ Christmas Pass

        public int XmasTier { get { return Math.Min(Christmas.Tiers, State.christmas.earned / Christmas.CanesPerTier); } }

        public float XmasTierProgress
        {
            get { return XmasTier >= Christmas.Tiers ? 1 : (State.christmas.earned % Christmas.CanesPerTier) / (float)Christmas.CanesPerTier; }
        }

        public Grant XmasReward(int tier, bool premium)
        {
            return premium ? Christmas.PremiumReward(tier, State.level) : Christmas.FreeReward(tier, State.level);
        }

        public bool CanClaimXmas(int tier, bool premium)
        {
            if (tier < 1 || tier > XmasTier) return false;
            if (premium && !State.christmas.premium) return false;
            return !(premium ? State.christmas.claimedPremium : State.christmas.claimedFree).Contains(tier);
        }

        /// <summary>Pass rewards ready to claim and an advent door waiting today (for the HUD badge).</summary>
        public int ChristmasClaimable
        {
            get
            {
                int n = 0;
                for (int t = 1; t <= XmasTier; t++) { if (CanClaimXmas(t, false)) n++; if (CanClaimXmas(t, true)) n++; }
                if (ChristmasActive && AdventFreeToday) n++;
                return n;
            }
        }

        public ActionResult ClaimXmas(int tier, bool premium)
        {
            if (!CanClaimXmas(tier, premium))
                return ActionResult.Fail(premium && !State.christmas.premium ? "Unlock the Christmas Pass premium track to claim this" : "Not reached yet");
            (premium ? State.christmas.claimedPremium : State.christmas.claimedFree).Add(tier);
            string text = Apply(XmasReward(tier, premium));
            RaiseChanged();
            return ActionResult.Success("Christmas Pass: " + text);
        }

        public ActionResult BuyXmasPremium()
        {
            if (!ChristmasActive) return ActionResult.Fail("Christmas is over for this year");
            if (State.christmas.premium) return ActionResult.Fail("The premium track is already yours");
            var r = SpendNuggets(Christmas.PremiumNuggets);
            if (!r) return r;
            RollChristmas();
            State.christmas.premium = true;
            RaiseChanged();
            return ActionResult.Success("Merry Christmas! The premium track is open");
        }

        // ================================================================ Advent calendar

        public enum AdventDoor { Locked, Today, Missed, Opened }

        public AdventDoor Advent(int day)
        {
            if (State.christmas.advent.Contains(day)) return AdventDoor.Opened;
            int today = ChristmasActive ? Math.Min(ChristmasDay, Christmas.AdventDays) : 0;
            if (day > today) return AdventDoor.Locked;
            return day == ChristmasDay ? AdventDoor.Today : AdventDoor.Missed;
        }

        bool AdventFreeToday { get { return ChristmasDay >= 1 && ChristmasDay <= Christmas.AdventDays && Advent(ChristmasDay) == AdventDoor.Today; } }

        public Grant AdventGrant(int day) { return Christmas.AdventReward(day, State.level); }

        /// <summary>Opens today's door for free, or a missed one for nuggets.</summary>
        public ActionResult OpenAdvent(int day)
        {
            var state = Advent(day);
            if (state == AdventDoor.Missed)
            {
                if (!CanAfford(0, null, Christmas.AdventCatchUpNuggets)) return ActionResult.Fail(MissingText(0, null, Christmas.AdventCatchUpNuggets));
                var r = OpenAdventDoor(day, true);
                if (!r) return r;
                Pay(0, null, Christmas.AdventCatchUpNuggets);
                RaiseChanged();
                return r;
            }
            var r2 = OpenAdventDoor(day, false);
            if (r2) RaiseChanged();
            return r2;
        }

        /// <summary>Opens a door; <paramref name="catchUp"/> = a missed door paid for (nuggets or an advert).</summary>
        ActionResult OpenAdventDoor(int day, bool catchUp)
        {
            var state = Advent(day);
            if (state == AdventDoor.Opened) return ActionResult.Fail("Already opened");
            if (state == AdventDoor.Locked) return ActionResult.Fail(ChristmasActive ? "This door opens on December " + day : "Christmas is over for this year");
            RollChristmas();
            State.christmas.advent.Add(day);
            return ActionResult.Success("December " + day + ": " + Apply(AdventGrant(day)));
        }

        // ================================================================ Christmas wishes

        public double NextWishIn { get { return Math.Max(0, State.christmas.nextWishAt - Now); } }

        /// <summary>The board fills to three wishes at once; after a wish is granted or passed over, new ones come after a wait.</summary>
        bool TickWishes()
        {
            var x = State.christmas;
            bool changed = false;
            while (x.wishes.Count < Christmas.WishSlots && Now >= x.nextWishAt)
            {
                var w = NewWish();
                if (w == null) { x.nextWishAt = Now + Christmas.WishGap; break; }
                x.wishes.Add(w);
                WishArrived?.Invoke(w);
                changed = true;
            }
            return changed;
        }

        WishState NewWish()
        {
            var rng = NextRng();
            var taken = State.christmas.wishes.Select(w => w.resourceId).ToList();
            var pool = ObtainableResources().Where(id => { var r = GameDatabase.Resource(id); return r != null && !r.IsPassenger && !r.IsPart; }).ToList();
            var fresh = pool.Where(id => !taken.Contains(id)).ToList();
            if (fresh.Count > 0) pool = fresh;
            if (pool.Count == 0) return null;
            var folk = Christmas.WishFolk.Where(n => State.christmas.wishes.All(w => w.who != n)).ToList();
            string id = pool[rng.Next(pool.Count)];
            var res = GameDatabase.Resource(id);
            double scale = res.Manufactured ? 3 + State.level * 0.9 : 10 + State.level * 3;
            int amt = Math.Max(3, (int)Math.Round(scale * (0.85 + rng.NextDouble() * 0.3)));
            if (amt >= 10) amt = (amt + 2) / 5 * 5;
            amt = Math.Max(3, Math.Min(amt, WarehouseCapacity / 3));
            int value = res.Value * amt;
            return new WishState
            {
                uid = NewUid(),
                who = folk.Count > 0 ? folk[rng.Next(folk.Count)] : Christmas.WishFolk[0],
                resourceId = id,
                amount = amt,
                canes = (res.Manufactured ? 40 : 30) + State.level,
                coins = (int)Math.Round(value * 1.4 + 60),
                xp = Math.Max(10, (int)Math.Round(value * 0.6)),
            };
        }

        public WishState Wish(int uid) { return State.christmas.wishes.FirstOrDefault(w => w.uid == uid); }

        public static string WishText(WishState w)
        {
            return CapFirst(w.who) + (w.who.EndsWith("children") ? " wish for " : " wishes for ") + w.amount + " " + GameDatabase.Resource(w.resourceId).Name + " " + Christmas.WishReason(w.resourceId) + ".";
        }

        static string CapFirst(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        public bool CanGrantWish(WishState w) { return w != null && Amount(w.resourceId) >= w.amount; }

        /// <summary>Wraps the goods from the warehouse and sends them to the townsperson.</summary>
        public ActionResult GrantWish(int uid)
        {
            var w = Wish(uid);
            if (w == null || !ChristmasActive) return ActionResult.Fail("That wish is gone");
            if (!CanGrantWish(w)) return ActionResult.Fail("Need " + (w.amount - Amount(w.resourceId)) + " more " + GameDatabase.Resource(w.resourceId).Name);
            State.inventory.Change(w.resourceId, -w.amount);
            var x = State.christmas;
            x.wishes.Remove(w);
            x.wishesGranted++;
            GiveCanes(w.canes);
            EarnCoins(w.coins);
            AddXp(w.xp);
            if (x.nextWishAt <= Now) x.nextWishAt = Now + Christmas.WishGap;
            RaiseChanged();
            return ActionResult.Success("Merry Christmas, " + w.who + "! +" + w.canes + " candy canes, +" + Fmt(w.coins) + " coins");
        }

        /// <summary>Passes a wish over; a new one comes after the usual wait.</summary>
        public ActionResult SkipWish(int uid)
        {
            var w = Wish(uid);
            if (w == null) return ActionResult.Fail("That wish is gone");
            State.christmas.wishes.Remove(w);
            if (State.christmas.nextWishAt <= Now) State.christmas.nextWishAt = Now + Christmas.WishGap;
            RaiseChanged();
            return ActionResult.Success("Passed on " + w.who + "'s wish");
        }

        static string Fmt(int n) { return n.ToString("#,0"); }

        // ================================================================ Christmas Market

        public int MarketBought(string id) { return State.christmas.market.Get(id); }
        public int MarketLeft(MarketItemDef m) { return Math.Max(0, m.Stock - MarketBought(m.Id)); }

        public ActionResult BuyMarket(string id)
        {
            var m = Christmas.MarketItem(id);
            if (m == null) return ActionResult.Fail("Unknown item");
            if (!ChristmasActive) return ActionResult.Fail("The Christmas Market has closed");
            if (MarketLeft(m) <= 0) return ActionResult.Fail("Sold out until next Christmas");
            if (Canes < m.Canes) return ActionResult.Fail("Need " + (m.Canes - Canes) + " more candy canes");
            var g = m.Grant(State.level);
            if (g.Wrenches > 0 && State.wrenches >= Balance.WrenchesHeld) return ActionResult.Fail("The toolbox is full");
            State.christmas.canes -= m.Canes;
            State.christmas.market.Change(m.Id, 1);
            string text = Apply(g);
            RaiseChanged();
            return ActionResult.Success("Christmas Market: " + text);
        }

        // ================================================================ Presents around town

        /// <summary>Santa's sleigh can be caught today (it flies every night; the gift comes once a day).</summary>
        public bool SleighReady { get { return ChristmasActive && State.christmas.sleighDay < LocalDay; } }

        public ActionResult CatchSleigh()
        {
            if (!ChristmasActive) return ActionResult.Fail("Christmas is over");
            if (!SleighReady) return ActionResult.Fail("Santa has been by today. Look up again tomorrow night!");
            var g = Christmas.SleighReward(State.level);
            State.christmas.sleighDay = LocalDay;
            State.christmas.sleighsCaught++;
            var text = Apply(g);
            RaiseChanged();
            return ActionResult.Success("Santa waved! " + text);
        }

        /// <summary>What the last present held (for the gift card).</summary>
        public Grant LastPresent { get; private set; }

        string ClaimPresent()
        {
            var rng = NextRng();
            int canes = Christmas.PresentCanes(State.level), coins = Christmas.PresentCoins(State.level);
            EarnCanes(canes);
            EarnCoins(coins);
            State.christmas.presentsFound++;
            int nuggets = rng.NextDouble() < 0.2 ? 2 + rng.Next(3) : 0;
            State.nuggets += nuggets;
            LastPresent = new Grant { Canes = canes, Coins = coins, Nuggets = nuggets };
            return "A present! +" + canes + " candy canes, +" + coins + " coins" + (nuggets > 0 ? ", +" + nuggets + " nuggets" : "");
        }

        /// <summary>Candy canes every dispatched train earns while the event is on (shown on the Send a Train board).</summary>
        public int DispatchCanes { get { return ChristmasActive ? Christmas.CanesFor(Balance.PassXpDispatch) : 0; } }

        // ================================================================ Welcome

        /// <summary>The player hasn't seen this year's welcome card yet (it then comes back on every launch as a reminder).</summary>
        public bool ChristmasWelcomePending { get { return ChristmasActive && !State.christmas.welcomed; } }

        /// <summary>Days of the event left, today included (1 on the 26th); 0 when it isn't on.</summary>
        public int ChristmasDaysLeft { get { return ChristmasSeason ? Christmas.LastDay - LocalDate.Day + 1 : 0; } }

        public void MarkChristmasWelcomed()
        {
            RollChristmas();
            State.christmas.welcomed = true;
        }
    }
}
