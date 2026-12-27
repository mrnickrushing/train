using System;
using System.Collections.Generic;
using System.Linq;
using Ironhorse.Core;
using UnityEngine;

namespace Ironhorse.Game
{
    public enum PurchaseOutcome { Paid, Cancelled, Failed }

    /// <summary>Real-money store abstraction. The game only talks to this interface.</summary>
    public interface IStore
    {
        bool Ready { get; }
        /// <summary>Localized price ("$4.99", "4,99 €") or null if unknown.</summary>
        string Price(string productId);
        /// <summary>Calls back with the outcome and the transaction id (Paid, may be null) or a message.</summary>
        void Purchase(string productId, Action<PurchaseOutcome, string> done);
        void Restore(Action<int> done);
        /// <summary>The account's one-time transactions, for <see cref="GameSession.ReconcilePurchases"/> (null if unavailable).</summary>
        void Receipts(Action<List<StoreReceipt>> done);
        /// <summary>Ties purchases to a signed-in account (Sign in with Apple user id), or null to go anonymous.</summary>
        void Identify(string appUserId);
    }

    /// <summary>
    /// Picks the store implementation:
    ///  • RevenueCat (App Store) on device when the RevenueCat Unity SDK is installed (which defines
    ///    IRONHORSE_REVENUECAT) and RevenueCatStore.ApiKey is set (see docs/MONETIZATION.md).
    ///  • TestStore otherwise: instant fake purchases in the editor and development builds only.
    ///    In a release build without RevenueCat, purchases are disabled, never free.
    /// </summary>
    public static class Store
    {
        static IStore _store;
        static float _openUntil;
        static bool _unanswered;
        public static IStore Current
        {
            get
            {
                if (_store != null) return _store;
#if IRONHORSE_REVENUECAT
                // The RevenueCat package is installed (Ironhorse.Game.asmdef versionDefines); it's used once the
                // project's Apple SDK key is filled in, and on device only (the Editor has no StoreKit).
                _store = RevenueCatStore.Configured && !Application.isEditor ? RevenueCatStore.Create() : (IStore)new TestStore();
#else
                _store = new TestStore();
#endif
                return _store;
            }
        }

        public static string PriceOf(string productId)
        {
            var p = Current.Price(productId);
            if (!string.IsNullOrEmpty(p)) return p;
            var def = Catalog.Product(productId);
            return def != null ? def.FallbackPrice : "?";
        }

        /// <summary>
        /// Buys a product and grants it through the simulation (idempotent per transaction). A pending
        /// marker is saved first, so a purchase charged while the app dies is delivered by <see cref="Reconcile"/>.
        /// </summary>
        public static void Buy(string productId, Action<ActionResult> done = null)
        {
            // One at a time: RevenueCat keeps a single callback, so a second tap would take over the first purchase's answer.
            if (Time.realtimeSinceStartup < _openUntil) { if (done != null) done(ActionResult.Fail("The store is still answering. Try again in a moment.")); return; }
            var can = G.Session.CanBuy(productId);
            if (!can.Ok) { if (done != null) done(can); return; }
            // Offline nothing can be charged, and a marker left behind could later take a purchase made on another device for this one.
            if (Application.internetReachability == NetworkReachability.NotReachable) { if (done != null) done(ActionResult.Fail("No internet connection. Connect and try again.")); return; }
            var markers = G.Session.State.pendingPurchases;
            var before = new System.Collections.Generic.List<PendingPurchase>(markers);
            var marker = G.Session.BeginPurchase(productId);
            if (!GameRoot.Instance.Save())
            {
                // The marker never reached the disk. Paying now and crashing would leave a charge nothing could deliver.
                // The markers go back as they were: an earlier attempt at this product may still be owed.
                markers.Clear(); markers.AddRange(before);
                Ridership.Clip("buy.fail", "unsaved:" + productId);
                if (done != null) done(ActionResult.Fail("The game couldn't save just now, so nothing was bought. Free up some space and try again."));
                return;
            }
            Ridership.Clip("buy.start", productId);
            _openUntil = Time.realtimeSinceStartup + 120; // shortcut: an answer that never comes frees the shop after two minutes
            bool late = _unanswered; // an earlier purchase never answered, so this answer may be that one's
            _unanswered = true;
            Current.Purchase(productId, (outcome, txOrMessage) =>
            {
                _openUntil = 0;
                _unanswered = late;
                ActionResult r;
                switch (outcome)
                {
                    case PurchaseOutcome.Paid when late: // for this try or the earlier one: the store's list says which
                        r = ActionResult.Success("Thank you! Your purchase is on its way.");
                        Reconcile();
                        break;
                    case PurchaseOutcome.Paid:
                        r = G.Session.GrantPurchase(productId, txOrMessage, marker);     // "purchase" is counted as it is granted
                        Reconcile(); // an earlier try at it may have been charged too
                        break;
                    case PurchaseOutcome.Cancelled:
                        if (!late) G.Session.EndPurchase(productId); // else the marker stays and the store's list decides
                        Ridership.Clip("buy.cancel", productId);
                        r = ActionResult.Fail(txOrMessage);
                        break;
                    default: // the store may still have charged (network drop, Ask to Buy): keep watching
                        Ridership.Clip("buy.fail", Hitch(txOrMessage) + ":" + productId);
                        r = ActionResult.Fail(txOrMessage);
                        Reconcile();
                        break;
                }
                GameRoot.Instance.Save(); // persist at once after a paid grant (retried if it fails)
                done?.Invoke(r);
            });
        }

        /// <summary>Why a purchase failed, as one fixed word (the store's own wording never leaves the phone).</summary>
        static string Hitch(string said)
        {
            var w = (said ?? "").ToLowerInvariant();
            if (w.Length == 0) return "unknown";
            if (w.Contains("network") || w.Contains("connect") || w.Contains("internet") || w.Contains("offline") || w.Contains("timed out")) return "network";
            if (w.Contains("pending") || w.Contains("deferred") || w.Contains("approv")) return "pending";
            if (w.Contains("not allowed") || w.Contains("restrict") || w.Contains("permission")) return "notallowed";
            if (w.Contains("already") || w.Contains("owned")) return "owned";
            if (w.Contains("not available") || w.Contains("unavailable") || w.Contains("not ready") || w.Contains("store")) return "store";
            if (w.Contains("payment") || w.Contains("billing") || w.Contains("declin") || w.Contains("card")) return "payment";
            return "other";
        }

        /// <summary>Restore purchases (the Settings and shop buttons): counted as tapped and with how many came back.</summary>
        public static void RestoreAll(Action<int> done)
        {
            Ridership.Clip("restore.tap");
            Current.Restore(n =>
            {
                Ridership.Clip("restore.done", n.ToString(System.Globalization.CultureInfo.InvariantCulture));
                done(n);
            });
        }

        /// <summary>Delivers purchases this device started that never got their reward (crash, lost callback).</summary>
        public static void Reconcile()
        {
            if (G.Session == null || !G.Session.HasPendingPurchases) return;
            Current.Receipts(Deliver);
        }

        /// <summary>Matches the store's transactions against this device's pending purchases.</summary>
        public static void Deliver(List<StoreReceipt> receipts)
        {
            if (G.Session == null || !G.Session.HasPendingPurchases || receipts == null) return;
            var got = G.Session.ReconcilePurchases(receipts);
            GameRoot.Instance.Save();
            if (got.Count > 0 && UIRoot.Instance != null) UIRoot.Instance.Toast("Your purchase arrived. " + string.Join(" ", got), true);
        }
    }

    public sealed class TestStore : IStore
    {
        static bool Allowed { get { return Application.isEditor || Debug.isDebugBuild; } }
        public bool Ready { get { return Allowed; } }
        public string Price(string productId) { return null; }

        public void Purchase(string productId, Action<PurchaseOutcome, string> done)
        {
            if (!Allowed) { done(PurchaseOutcome.Failed, "The store isn't available yet."); return; }
            Debug.Log("[TestStore] Simulated purchase of " + productId);
            done(PurchaseOutcome.Paid, "test-" + Guid.NewGuid().ToString("N"));
        }

        public void Restore(Action<int> done) { done(-1); }
        public void Receipts(Action<List<StoreReceipt>> done) { done(new List<StoreReceipt>()); }
        public void Identify(string appUserId) { }
    }

#if IRONHORSE_REVENUECAT
    /// <summary>
    /// App Store purchases via RevenueCat. Requires the RevenueCat Unity SDK (Purchases) and your
    /// Apple public SDK key in <see cref="ApiKey"/>. Product ids must match Catalog.Products and
    /// App Store Connect. Compiled only when IRONHORSE_REVENUECAT is defined.
    /// </summary>
    public sealed class RevenueCatStore : IStore
    {
        /// <summary>RevenueCat → Project → API keys: the App Store (appl_...) and Play Store (goog_...) public keys.
        /// Public by design (they ship in the app).</summary>
        public const string AppleKey = "appl_hOYAoqSxxCnnylmiftOJFDxdFmi", GoogleKey = "goog_pPToQbJOJTUAoGaeeLPBrDJJVvU";
#if UNITY_ANDROID
        public const string ApiKey = GoogleKey;
#else
        public const string ApiKey = AppleKey;
#endif
        public static bool Configured { get { return (ApiKey.StartsWith("appl_") || ApiKey.StartsWith("goog_")) && !ApiKey.Contains("REPLACE"); } }

        Purchases _purchases;
        bool _booted; // Purchases configures itself in its Start(); calls before that hit an unset native wrapper
        string _pendingUser; bool _hasPendingUser; // Identify() before boot
        readonly Dictionary<string, string> _prices = new Dictionary<string, string>();
        public bool Ready { get; private set; }

        sealed class Boot : MonoBehaviour
        {
            public RevenueCatStore Store;
            System.Collections.IEnumerator Start()
            {
                yield return null;
                Store._booted = true;
                if (Store._hasPendingUser) Store.Identify(Store._pendingUser); // reconciles once logged in
                else Ironhorse.Game.Store.Reconcile();
                Store.LoadPrices();
            }
        }

        /// <summary>RevenueCat reports transactions StoreKit re-delivers at launch (after a crash mid-purchase) here.</summary>
        sealed class Listener : Purchases.UpdatedCustomerInfoListener
        {
            public override void CustomerInfoReceived(Purchases.CustomerInfo info)
            {
                // While the account is being switched an update may still be the outgoing account's: the switch
                // delivers for the incoming one when it lands.
                if (Switching) return;
                if (G.Session != null && G.Session.HasPendingPurchases) Ironhorse.Game.Store.Deliver(ToReceipts(info));
            }
        }

        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        static List<StoreReceipt> ToReceipts(Purchases.CustomerInfo info)
        {
            if (info == null || info.NonSubscriptionTransactions == null) return null;
            return info.NonSubscriptionTransactions.Where(t => t != null)
                .Select(t => new StoreReceipt(t.ProductIdentifier, t.TransactionIdentifier, (t.PurchaseDate - Epoch).TotalSeconds)).ToList();
        }

        public static RevenueCatStore Create()
        {
            var s = new RevenueCatStore();
            var go = new GameObject("RevenueCat");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.SetActive(false);
            s._purchases = go.AddComponent<Purchases>();
            s._purchases.revenueCatAPIKeyApple = AppleKey;
            s._purchases.revenueCatAPIKeyGoogle = GoogleKey; // the SDK picks the key for the platform it runs on
            s._purchases.useRuntimeSetup = false;
            s._purchases.productIdentifiers = Catalog.Products.Select(p => p.Id).ToArray();
            s._purchases.listener = go.AddComponent<Listener>();
            go.AddComponent<Boot>().Store = s; // load prices one frame after Purchases.Start has configured the SDK
            go.SetActive(true);
            return s;
        }

        int _priceTries;

        /// <summary>Asked again until the shop has its prices: offline at launch, or (Android) the SDK's own first question about
        /// subscriptions answered in place of ours, with nothing in it.</summary>
        System.Collections.IEnumerator PricesLater()
        {
            yield return new WaitForSecondsRealtime(Mathf.Min(300, 3 << Mathf.Min(_priceTries++, 7)));
            LoadPrices();
        }

        void LoadPrices()
        {
            var ids = Catalog.Products.Select(p => p.Id).ToArray();
            _purchases.GetProducts(ids, (products, error) =>
            {
                if (error != null) Debug.LogWarning("[RevenueCat] " + error.Message);
                if (error != null || products == null || products.Count == 0) { _purchases.StartCoroutine(PricesLater()); return; }
                foreach (var p in products) _prices[p.Identifier] = p.PriceString;
                Ready = true;
            }, "inapp");
        }

        public string Price(string productId) { string p; return _prices.TryGetValue(productId, out p) ? p : null; }

        public void Purchase(string productId, Action<PurchaseOutcome, string> done)
        {
            if (!_booted) { done(PurchaseOutcome.Cancelled, "The store is still loading. Try again in a moment."); return; }
            _purchases.PurchaseProduct(productId, result =>
            {
                if (result.UserCancelled) { done(PurchaseOutcome.Cancelled, "Purchase cancelled."); return; }
                if (result.Error != null) { done(PurchaseOutcome.Failed, result.Error.Message); return; }
                var tx = result.StoreTransaction;
                // The answer to an earlier purchase, given up on after two minutes: its own marker delivers that one.
                if (tx != null && !string.IsNullOrEmpty(tx.ProductIdentifier) && tx.ProductIdentifier != productId) { done(PurchaseOutcome.Failed, "The store is still answering. Your purchase will arrive in a moment."); return; }
                // The id RevenueCat's own list uses, so the list never looks like a second payment. The store's id only if the
                // list that came along doesn't have this purchase yet (shortcut: buying the same pack again within a minute of
                // that could deliver the first twice; holding everyone's reward back until the list agrees would be worse).
                var r = ToReceipts(result.CustomerInfo);
                string id = r != null ? r.Where(x => x.ProductId == productId).OrderByDescending(x => x.PurchasedAt).Select(x => x.TransactionId).FirstOrDefault() : null;
                if (tx != null && (string.IsNullOrEmpty(id) || G.Session.State.transactions.Contains(id))) id = tx.TransactionIdentifier;
                done(PurchaseOutcome.Paid, id);
            }, "inapp");
        }

        public void Receipts(Action<List<StoreReceipt>> done)
        {
            if (!_booted || Switching) { done(null); return; }      // mid-switch the answer could be the outgoing account's
            _purchases.GetCustomerInfo((info, error) =>
            {
                if (error != null) { Debug.LogWarning("[RevenueCat] customer info: " + error.Message); done(null); return; }
                done(ToReceipts(info));
            });
        }

        // RevenueCat keeps one answer slot per call, so one log in or out runs at a time; asking again meanwhile only
        // changes what is wanted, and the newest wish is carried out when the running call answers.
        string _askedFor; bool _switching;
        static bool Switching;      // the listener's view of _switching (it has no reference to the store)

        public void Identify(string appUserId)
        {
            if (!_booted) { _pendingUser = appUserId; _hasPendingUser = true; return; }
            _hasPendingUser = false;
            _askedFor = appUserId;
            if (_switching) return;
            _switching = Switching = true;
            Action<Purchases.CustomerInfo> settled = info =>
            {
                _switching = Switching = false;
                if (_askedFor != appUserId) { Identify(_askedFor); return; }   // asked for another account meanwhile
                if (info == null) return;
                Ironhorse.Game.Store.Deliver(ToReceipts(info)); // first: a Starter Pack still owed comes with its coins and nuggets
                if (!string.IsNullOrEmpty(appUserId)) G.Session.RestoreNonConsumables(info.AllPurchasedProductIdentifiers); // one-time items follow the account
            };
            if (!string.IsNullOrEmpty(appUserId))
                _purchases.LogIn(appUserId, (info, created, error) =>
                {
                    if (error != null) Debug.LogWarning("[RevenueCat] log in: " + error.Message);
                    settled(error != null ? null : info);
                });
            else
                _purchases.LogOut((info, error) =>
                {
                    if (error != null) Debug.LogWarning("[RevenueCat] log out: " + error.Message);
                    settled(error != null ? null : info);
                });
        }

        public void Restore(Action<int> done)
        {
            if (!_booted) { done(-1); return; }      // below zero: the store never answered (not "you own nothing")
            _purchases.RestorePurchases((info, error) =>
            {
                if (error != null) { done(-1); return; }
                Ironhorse.Game.Store.Deliver(ToReceipts(info)); // what is still owed comes whole, before ownership is restored
                done(G.Session.RestoreNonConsumables(info.AllPurchasedProductIdentifiers));
            });
        }
    }
#endif
}
