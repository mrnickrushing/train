using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    /// <summary>A one-time store transaction as the store reports it (unix seconds).</summary>
    public readonly struct StoreReceipt
    {
        public readonly string ProductId, TransactionId;
        public readonly double PurchasedAt;
        public StoreReceipt(string productId, string transactionId, double purchasedAt) { ProductId = productId; TransactionId = transactionId; PurchasedAt = purchasedAt; }
    }

    public sealed partial class GameSession
    {
        public event Action<string> PurchaseGranted;
        /// <summary>A watched advert paid its reward.</summary>
        public event Action<AdReward> AdRewarded;

        void RepairMonetization()
        {
            // Saves from before the season leaderboard: this season's score starts from the pass XP already earned.
            if (State.seasonScore < State.passXp) State.seasonScore = State.passXp;
            if (State.ownedProducts == null) State.ownedProducts = new List<string>();
            if (State.transactions == null) State.transactions = new List<string>();
            if (State.paid == null) State.paid = new List<PaidItem>();
            if (State.pendingPurchases == null) State.pendingPurchases = new List<PendingPurchase>();
            State.pendingPurchases.RemoveAll(p => p == null || Catalog.Product(p.productId) == null);
            if (State.offerPurchases == null) State.offerPurchases = new List<string>();
            if (State.passClaimedFree == null) State.passClaimedFree = new List<int>();
            if (State.passClaimedPremium == null) State.passClaimedPremium = new List<int>();
            if (State.adCounts == null) State.adCounts = new List<ResourceAmount>();
            if (State.fuel < 0) { State.fuel = MaxFuel; State.fuelAt = Now; }
        }

        // ================================================================ Fuel

        public bool HasFuelTank { get { return State.ownedProducts.Contains(Catalog.FuelTank); } }
        public int MaxFuel { get { return Balance.MaxFuel(State.level, HasFuelTank); } }

        /// <summary>Current fuel including regeneration since the last settle (regen stops at max).</summary>
        public int Fuel
        {
            get
            {
                if (State.fuel >= MaxFuel) return State.fuel;
                int regen = (int)Math.Floor(Math.Max(0, Now - State.fuelAt) / Balance.FuelRegenSeconds);
                return Math.Min(MaxFuel, State.fuel + regen);
            }
        }

        /// <summary>Seconds until the next unit of fuel (0 when full).</summary>
        public double NextFuelIn
        {
            get
            {
                if (Fuel >= MaxFuel) return 0;
                double elapsed = Math.Max(0, Now - State.fuelAt) % Balance.FuelRegenSeconds;
                return Balance.FuelRegenSeconds - elapsed;
            }
        }

        public double FullFuelIn { get { int missing = MaxFuel - Fuel; return missing <= 0 ? 0 : NextFuelIn + (missing - 1) * Balance.FuelRegenSeconds; } }

        /// <summary>Folds regeneration into the stored value, keeping the partial tick.</summary>
        void SettleFuel()
        {
            if (State.fuel >= MaxFuel) { State.fuelAt = Now; return; }
            double elapsed = Math.Max(0, Now - State.fuelAt);
            int regen = (int)Math.Floor(elapsed / Balance.FuelRegenSeconds);
            int newFuel = State.fuel + regen;
            if (newFuel >= MaxFuel) { State.fuel = MaxFuel; State.fuelAt = Now; }
            else { State.fuel = newFuel; State.fuelAt += regen * Balance.FuelRegenSeconds; }
        }

        public void AddFuel(int amount)
        {
            SettleFuel();
            State.fuel += amount; // purchases may overfill the tender
            if (State.fuel >= MaxFuel) State.fuelAt = Now;
        }

        bool TrySpendFuel(int amount)
        {
            SettleFuel();
            if (State.fuel < amount) return false;
            bool wasFull = State.fuel >= MaxFuel;
            State.fuel -= amount;
            if (wasFull && State.fuel < MaxFuel) State.fuelAt = Now; // regen clock starts now
            return true;
        }

        public int FuelCost(TrainState t, DestinationDef d)
        {
            int cost = Balance.FuelCost(WagonsOf(t).Count, d);
            float cut = EngineerValue(t, EngineerPerk.Fuel);
            return cut > 0 ? Math.Max(1, (int)Math.Round(cost * (1 - cut))) : cost;
        }

        public int RefillCost { get { return Balance.RefillNuggets(MaxFuel - Fuel); } }

        public ActionResult RefillFuelWithNuggets()
        {
            int missing = MaxFuel - Fuel;
            if (missing <= 0) return ActionResult.Fail("The tender is already full");
            var r = SpendNuggets(Balance.RefillNuggets(missing));
            if (!r) return r;
            AddFuel(missing);
            RaiseChanged();
            return ActionResult.Success("Tender topped up: +" + missing + " fuel");
        }

        // ================================================================ Rail Season Pass

        /// <summary>The season in play. It follows the calendar but never steps back behind the saved one: a wrong date,
        /// later corrected, would otherwise wipe a paid pass and its claims.</summary>
        public int CurrentSeason { get { return Math.Max((int)Math.Floor((StoryNow - Balance.SeasonEpoch) / Balance.SeasonSeconds), State.passSeason); } }
        public double SeasonEndsIn { get { return Balance.SeasonEpoch + (CurrentSeason + 1) * Balance.SeasonSeconds - StoryNow; } }

        void RollSeason()
        {
            int season = CurrentSeason;
            if (State.passSeason == season || AwaitingServerTime) return; // a phone's clock alone doesn't end a season that may be paid for
            // What was reached and never tapped is paid now: a season ending overnight must not take a paid track with it.
            var due = new List<Grant>();
            for (int t = 1; t <= PassTier; t++)
            {
                if (CanClaimPass(t, false)) due.Add(Catalog.PassTiers[t - 1].Free);
                if (CanClaimPass(t, true)) due.Add(Catalog.PassTiers[t - 1].Premium);
            }
            State.passSeason = season;
            State.passXp = 0;
            State.seasonScore = 0;
            State.passPremium = false;
            State.passClaimedFree.Clear();
            State.passClaimedPremium.Clear();
            foreach (var g in due) Apply(g);
            if (due.Count > 0) _news.Add("The rail season is over: " + due.Count + (due.Count > 1 ? " pass rewards" : " pass reward") + " you hadn't collected " + (due.Count > 1 ? "were" : "was") + " paid out.");
        }

        public int PassTier { get { return Math.Min(Balance.PassTiers, State.passXp / Balance.PassXpPerTier); } }
        public float PassTierProgress { get { return PassTier >= Balance.PassTiers ? 1 : (State.passXp % Balance.PassXpPerTier) / (float)Balance.PassXpPerTier; } }

        public void AddPassXp(int amount)
        {
            RollSeason();
            State.passXp = Math.Min(State.passXp + amount, Balance.PassTiers * Balance.PassXpPerTier);
            State.seasonScore += Math.Max(0, amount); // the season leaderboard keeps counting past the last tier
            EarnCanes(Christmas.CanesFor(amount));
        }

        public bool CanClaimPass(int tier, bool premium)
        {
            if (tier < 1 || tier > PassTier) return false;
            if (premium && !State.passPremium) return false;
            return !(premium ? State.passClaimedPremium : State.passClaimedFree).Contains(tier);
        }

        public int ClaimablePassRewards
        {
            get
            {
                int n = 0;
                for (int t = 1; t <= PassTier; t++) { if (CanClaimPass(t, false)) n++; if (CanClaimPass(t, true)) n++; }
                return n;
            }
        }

        public ActionResult ClaimPass(int tier, bool premium)
        {
            RollSeason();
            if (!CanClaimPass(tier, premium))
                return ActionResult.Fail(premium && !State.passPremium ? "Unlock the Premium Pass to claim this" : "Not available yet");
            var t = Catalog.PassTiers[tier - 1];
            (premium ? State.passClaimedPremium : State.passClaimedFree).Add(tier);
            string text = Apply(premium ? t.Premium : t.Free);
            RaiseChanged();
            return ActionResult.Success("Season reward: " + text);
        }

        // ================================================================ Offers

        public int WeekIndex { get { return (int)Math.Floor((Now - Balance.SeasonEpoch) / Balance.WeekSeconds); } }
        public double WeekEndsIn { get { return Balance.SeasonEpoch + (WeekIndex + 1) * Balance.WeekSeconds - Now; } }

        /// <summary>The weekly featured bundle: rotates every Monday among offers the player has unlocked.</summary>
        public OfferDef WeeklyOffer
        {
            get
            {
                var pool = Catalog.Offers.Where(o => o.Schedule == OfferSchedule.Weekly && State.level >= o.UnlockLevel).ToList();
                if (pool.Count == 0) return null;
                var o2 = pool[((WeekIndex % pool.Count) + pool.Count) % pool.Count];
                return State.offerPurchases.Contains(o2.Id + "@" + WeekIndex) ? null : o2;
            }
        }

        public bool StarterAvailable { get { return !State.ownedProducts.Contains(Catalog.StarterPack); } }

        public List<OfferDef> ActiveOffers()
        {
            var list = new List<OfferDef>();
            if (StarterAvailable) list.Add(Catalog.Offer("starter"));
            var w = WeeklyOffer;
            if (w != null) list.Add(w);
            list.AddRange(Catalog.Offers.Where(o => o.Schedule == OfferSchedule.Always && State.level >= o.UnlockLevel));
            return list;
        }

        /// <summary>Featured offer to pop up on launch at most every 8 hours.</summary>
        public OfferDef OfferToShow()
        {
            if (State.level < 2 || Now - State.lastOfferShownAt < 8 * 3600) return null;
            var o = StarterAvailable ? Catalog.Offer("starter") : WeeklyOffer;
            if (o == null) return null;
            State.lastOfferShownAt = Now;
            return o;
        }

        public ActionResult BuyNuggetOffer(string offerId)
        {
            var o = Catalog.Offer(offerId);
            if (o == null || o.ProductId != null) return ActionResult.Fail("Unknown offer");
            if (State.level < o.UnlockLevel) return ActionResult.Fail("Unlocks at level " + o.UnlockLevel);
            var r = SpendNuggets(o.NuggetPrice);
            if (!r) return r;
            string text = Apply(o.Grant);
            RaiseChanged();
            return ActionResult.Success("Delivered: " + text);
        }

        // ================================================================ Real-money purchases

        public bool Owns(string productId) { return State.ownedProducts.Contains(productId); }

        /// <summary>
        /// Grants a verified store purchase. Idempotent per transaction id, so a purchase replayed by
        /// the store (restore, crash mid-flow) is never granted twice.
        /// </summary>
        /// <param name="marker">What <see cref="BeginPurchase"/> gave for this purchase; without it, the newest one of the product.</param>
        public ActionResult GrantPurchase(string productId, string transactionId, PendingPurchase marker = null)
        {
            // RevenueCat may report the purchase to its listener before it answers the buyer, under an id of its own: it was
            // delivered then, and the store's id must not deliver it again. A marker still standing is settled by the next
            // ReconcilePurchases, which counts.
            if (marker != null && marker.settled > 0) return ActionResult.Success("Thank you! Your purchase has arrived.");
            return Grant(productId, transactionId, marker ?? State.pendingPurchases.LastOrDefault(m => m.productId == productId), StoryNow);
        }

        ActionResult Grant(string productId, string transactionId, PendingPurchase marker, double paidAt)
        {
            var p = Catalog.Product(productId);
            if (p == null) return ActionResult.Fail("Unknown product " + productId);
            if (!string.IsNullOrEmpty(transactionId) && State.transactions.Contains(transactionId)) return ActionResult.Fail("Already delivered");
            // Only this purchase is answered: an earlier try at the same product may still be owed.
            State.pendingPurchases.Remove(marker);
            foreach (var m in State.pendingPurchases) if (m.productId == p.Id && paidAt >= m.startedAt - PurchaseClockSlack) m.settled++;
            if (marker != null) marker.settled++;
            if (p.Kind == ProductKind.NonConsumable && Owns(p.Id)) return ActionResult.Fail("Already owned");
            var grant = PaidGrant(p);

            if (!string.IsNullOrEmpty(transactionId)) State.transactions.Add(transactionId); // kept for good: a few bytes a purchase
            if (p.Kind == ProductKind.NonConsumable) State.ownedProducts.Add(p.Id);
            else State.paid.Add(new PaidItem { productId = p.Id, transactionId = transactionId, startedAt = marker != null ? marker.startedAt : 0 });
            var weekly = Catalog.Offers.FirstOrDefault(o => o.ProductId == p.Id && o.Schedule == OfferSchedule.Weekly);
            if (weekly != null) State.offerPurchases.Add(weekly.Id + "@" + WeekIndex);
            string text = Apply(grant);
            PurchaseGranted?.Invoke(p.Id);
            RaiseChanged();
            return ActionResult.Success("Thank you! " + text);
        }

        /// <summary>What the money buys at this moment. A pass already unlocked (with nuggets, while the payment was still being
        /// approved) or a Christmas purchase that arrives after the event pays nuggets instead: nobody pays for nothing.</summary>
        Grant PaidGrant(ProductDef p)
        {
            int instead = 0;
            if (p.Grant.PassPremium) { RollSeason(); if (State.passPremium) instead = SeasonPassNuggets; }
            else if (p.Grant.XmasPremium)
            {
                RollChristmas();
                if (State.christmas.premium || !ChristmasSeason) instead = Christmas.PremiumNuggets;
            }
            else if (p.Grant.Canes > 0 && !ChristmasSeason) instead = p.Grant.Canes * 2 / 3; // what the same money buys in nuggets, about
            return instead > 0 ? new Grant { Nuggets = instead } : p.Grant;
        }

        /// <summary>About what $7.99 buys in nuggets.</summary>
        const int SeasonPassNuggets = 900;

        /// <summary>Whether the shop may take money for this product now (a board left open past the end of an event).</summary>
        public ActionResult CanBuy(string productId)
        {
            var p = Catalog.Product(productId);
            if (p == null) return ActionResult.Fail("Unknown product " + productId);
            if ((p.Grant.XmasPremium || p.Grant.Canes > 0) && !ChristmasActive) return ActionResult.Fail("Christmas on the Frontier is over for this year");
            if (p.Grant.XmasPremium && State.christmas.year == LocalDate.Year && State.christmas.premium) return ActionResult.Fail("The Christmas premium track is already yours");
            if (p.Grant.PassPremium && State.passPremium) return ActionResult.Fail("Premium Pass already active this season");
            if (p.Kind == ProductKind.NonConsumable && Owns(p.Id)) return ActionResult.Fail("Already owned");
            return ActionResult.Success();
        }

        // ---------------------------------------------------------------- crash-proof delivery
        //
        // The store finishes (charges) a purchase before the game hears about it. If the app dies in
        // between, or the reward isn't saved yet, the player has paid for nothing. So a marker is saved
        // before the purchase sheet opens; while it stands, a store transaction for that product made after
        // it is delivered. Only purchases this device started are recovered: a signed-in player's purchases
        // from another device stay with that device's railroad.
        // RevenueCat's list names a transaction by its own id, the purchase answer by the store's, so ids alone
        // can't tell what was delivered: each marker also counts the deliveries since it was set (settled).

        /// <summary>How long an unanswered purchase is watched for (covers Ask to Buy approvals).</summary>
        public const double PendingPurchaseSeconds = 3 * 86400;
        /// <summary>Tolerated difference between this device's clock and the store's purchase time.</summary>
        public const double PurchaseClockSlack = 60;
        const double UnsureClock = 900;

        public bool HasPendingPurchases { get { return State.pendingPurchases.Count > 0; } }

        /// <summary>Records that a purchase is about to start. Save the game before opening the store.</summary>
        public PendingPurchase BeginPurchase(string productId)
        {
            // An earlier unanswered try at the same product keeps its own marker: it may still have been charged.
            var m = new PendingPurchase { productId = productId, startedAt = StoryNow - (_serverHeard ? 0 : UnsureClock) }; // the server's time; without it the phone's clock may be ahead
            State.pendingPurchases.Add(m);
            return m;
        }

        /// <summary>The player cancelled: nothing was charged, nothing to recover.</summary>
        public void EndPurchase(string productId)
        {
            int i = State.pendingPurchases.FindLastIndex(m => m.productId == productId);
            if (i >= 0) State.pendingPurchases.RemoveAt(i);
        }

        /// <summary>
        /// Delivers purchases this device started whose reward never landed, from the store's list of
        /// one-time transactions. Returns the messages of what was delivered (empty when nothing was).
        /// </summary>
        public List<string> ReconcilePurchases(IEnumerable<StoreReceipt> receipts)
        {
            var delivered = new List<string>();
            if (State.pendingPurchases.Count == 0 || receipts == null) return delivered;   // no answer from the store: nothing expires unseen
            var list = receipts.Where(r => !string.IsNullOrEmpty(r.ProductId)).ToList();
            foreach (var m in State.pendingPurchases.OrderByDescending(x => x.startedAt).ToList()) // the newest try takes the newest payment
            {
                var paid = list.Where(r => r.ProductId == m.productId && r.PurchasedAt >= m.startedAt - PurchaseClockSlack).ToList();
                var hit = paid.Where(r => string.IsNullOrEmpty(r.TransactionId) || !State.transactions.Contains(r.TransactionId))
                              .OrderByDescending(r => r.PurchasedAt).FirstOrDefault();
                if (hit.ProductId == null || paid.Count <= m.settled) continue; // not charged (yet), or all of it delivered: keep watching
                var r2 = Grant(m.productId, string.IsNullOrEmpty(hit.TransactionId) ? null : hit.TransactionId, m, hit.PurchasedAt);
                if (r2.Ok) delivered.Add(r2.Message);
            }
            // Only now, with the receipts looked at, do old unanswered markers lapse: a purchase approved late
            // (Ask to Buy, days offline) is delivered above first.
            State.pendingPurchases.RemoveAll(m => StoryNow - m.startedAt > PendingPurchaseSeconds);
            return delivered;
        }

        /// <summary>This railroad, from the cloud, takes the place of <paramref name="old"/>: what was paid for there and isn't here comes along,
        /// with the payments still being approved (Ask to Buy).</summary>
        public void CarryPurchases(GameState old)
        {
            // Each payment here answers for one there: the surest pairs first (id and beginning), so a payment delivered under another's marker can't use up the wrong one.
            var here = State.paid.ToList(); var missing = old.paid.ToList();
            foreach (var match in new Func<PaidItem, PaidItem, bool>[] { (x, y) => x.SameId(y) && x.Began(y.productId, y.startedAt), (x, y) => x.SameId(y), (x, y) => x.Began(y.productId, y.startedAt) })
                missing.RemoveAll(x => { var y = here.FirstOrDefault(o => match(x, o)); return y != null && here.Remove(y); });
            // A waiting marker counts what was paid since it was set, also what the other railroad received.
            void Settle(IEnumerable<PendingPurchase> markers, PaidItem x) { foreach (var m in markers) if (m.productId == x.productId && x.startedAt >= m.startedAt - PurchaseClockSlack) m.settled++; }
            var waiting = old.pendingPurchases.Where(m => !State.pendingPurchases.Any(x => x.productId == m.productId && x.startedAt == m.startedAt))
                .Select(m => new PendingPurchase { productId = m.productId, startedAt = m.startedAt, settled = m.settled }).ToList();
            foreach (var y in here) Settle(waiting, y);
            foreach (var x in missing)
            {
                bool before = State.transactions.Contains(x.transactionId) && !State.paid.Any(x.SameId); // delivered here by an older version
                var p = Catalog.Product(x.productId);
                if (p == null || before) continue;
                Apply(PaidGrant(p));
                State.paid.Add(x);
                Settle(State.pendingPurchases, x);
            }
            State.pendingPurchases.AddRange(waiting);
            State.pendingPurchases.RemoveAll(m => State.paid.Any(x => x.Began(m.productId, m.startedAt))); // delivered on one of the two
            State.transactions.AddRange(old.transactions.Except(State.transactions).ToList());
            RestoreNonConsumables(old.ownedProducts);
        }

        /// <summary>Re-grants non-consumables reported by the store's restore flow.</summary>
        public int RestoreNonConsumables(IEnumerable<string> ownedProductIds)
        {
            int n = 0;
            foreach (var id in ownedProductIds)
            {
                var p = Catalog.Product(id);
                if (p == null || p.Kind != ProductKind.NonConsumable || Owns(id)) continue;
                // Fuel Tank restores its permanent bonus; Starter Pack restores ownership so it isn't offered again.
                State.ownedProducts.Add(id);
                // The engine that came with it is the lasting part of the purchase: on a railroad without one it comes
                // back. The coins and supplies were spent once and don't.
                string loco = p.Grant != null ? p.Grant.LocomotiveId : null;
                if (loco != null && !State.trains.Any(t => t.defId == loco)) Apply(new Grant { LocomotiveId = loco });
                n++;
            }
            if (n > 0) RaiseChanged();
            return n;
        }

        // ================================================================ Rewarded ads

        int Today { get { return (int)Math.Floor(Now / 86400.0); } }

        public int AdsLeft(AdReward r)
        {
            if (Today > State.adDay) return Balance.AdDailyLimit(r);
            return Math.Max(0, Balance.AdDailyLimit(r) - State.adCounts.Get(r.ToString()));
        }

        /// <summary>Call after the ad network confirms the user watched a rewarded ad.</summary>
        public ActionResult RewardAd(AdReward r, int trainUid = 0)
        {
            if (Today > State.adDay) { State.adDay = Today; State.adCounts.Clear(); }
            if (AdsLeft(r) <= 0) return ActionResult.Fail("No more of these today. Come back tomorrow!");
            string msg;
            switch (r)
            {
                case AdReward.Fuel:
                    AddFuel(Balance.AdFuel);
                    msg = "+" + Balance.AdFuel + " fuel";
                    break;
                case AdReward.Nuggets:
                    State.nuggets += Balance.AdNuggets;
                    msg = "+" + Balance.AdNuggets + " nuggets";
                    break;
                case AdReward.Wrench:
                    if (State.wrenches >= Balance.WrenchesHeld) return ActionResult.Fail("The toolbox is full");
                    AddWrenches(1);
                    msg = "+1 wrench";
                    break;
                case AdReward.Advent:
                    var door = OpenAdventDoor(trainUid, false);
                    // Christmas ended while the advert played: it was watched all the same.
                    if (!door && ChristmasActive) return door;
                    if (!door) { AddFuel(Balance.AdFuel); msg = "+" + Balance.AdFuel + " fuel"; }
                    else msg = door.Message;
                    break;
                case AdReward.Story:
                    State.story.medals += Stories.AdMedals;
                    msg = "+" + Stories.AdMedals + " medallions";
                    break;
                default:
                    var t = Train(trainUid);
                    if (t == null) return ActionResult.Fail("That train isn't on a trip");
                    if (!IsEnRoute(t))
                    {
                        // It came home while the advert played: the time was watched, so it pays the fuel advert's reward.
                        AddFuel(Balance.AdFuel);
                        msg = Name(t) + " is already home: +" + Balance.AdFuel + " fuel instead";
                        break;
                    }
                    double cut = Math.Min(Balance.AdRushSeconds, t.arrivesAt - Now);
                    t.arrivesAt -= cut;
                    t.departedAt -= cut;
                    msg = Name(t) + " arrives " + (int)(cut / 60) + " min sooner";
                    break;
            }
            State.adCounts.Change(r.ToString(), 1);
            AdRewarded?.Invoke(r);
            RaiseChanged();
            return ActionResult.Success(msg);
        }

        // ================================================================ Grants

        /// <summary>Applies a grant and returns a human-readable summary.</summary>
        public string Apply(Grant g)
        {
            if (g.Coins > 0) EarnCoins(g.Coins);
            State.nuggets += g.Nuggets;
            if (g.Fuel > 0) AddFuel(g.Fuel);
            foreach (var r in g.Resources) State.inventory.Change(r.id, r.amount); // gifts may exceed warehouse space
            if (g.PassPremium) { RollSeason(); State.passPremium = true; }
            if (g.FuelTank && !State.ownedProducts.Contains(Catalog.FuelTank)) State.ownedProducts.Add(Catalog.FuelTank);
            if (g.BlueprintLoco != null && g.Blueprints > 0) State.blueprints.Change(g.BlueprintLoco, g.Blueprints);
            State.wrenches += g.Wrenches; // paid for or earned: the toolbox takes them all
            if (g.Canes > 0) GiveCanes(g.Canes);
            State.story.medals += g.Medals;
            if (g.XmasPremium) { RollChristmas(); State.christmas.premium = true; }
            string extra = "";
            if (g.LocomotiveId != null)
            {
                var d = GameDatabase.Locomotive(g.LocomotiveId);
                // A bought engine never waits for track: if every platform is taken, the crew lays the next one now.
                if (State.trains.Count >= FleetCapacity && State.platforms < Balance.Platforms)
                {
                    bool laying = LayingPlatform;
                    int coins = NextPlatformCoins;
                    var goods = NextPlatformResources;
                    OpenPlatform();
                    // A platform the player was already paying for: that comes back.
                    if (laying) { State.coins += coins; foreach (var r in goods) State.inventory.Change(r.id, r.amount); }
                    extra = " (and platform " + State.platforms + " was laid for it)";
                }
                if (State.trains.Count < FleetCapacity)
                {
                    var granted = new TrainState { uid = NewUid(), defId = d.Id, platform = FreePlatform() };
                    State.trains.Add(granted);
                    RaiseLocomotiveAdded(granted);
                }
                else if (d.Seasonal && d.Blueprints > 0)
                {
                    // A holiday engine can't be bought later: hand over a full set of blueprints to assemble it.
                    State.blueprints.Change(d.Id, d.Blueprints);
                    extra = " (platforms full: the full set of " + d.Blueprints + " blueprints is in the depot, assemble it when a platform is free)";
                }
                else
                {
                    // Platforms full: pay out the locomotive's value instead of losing it.
                    int value = Math.Max(150, d.PriceNuggets > 0 ? d.PriceNuggets : d.PriceCoins / 100);
                    State.nuggets += value;
                    extra = " (platforms full, received " + value + " nuggets instead of " + d.Name + ")";
                }
            }
            return g + extra;
        }
    }
}
