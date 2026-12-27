using Ironhorse.Core;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// Asking for a rating. The game asks at a good moment only: just after the level-up celebration at levels 6, 12
    /// and 20, past the tutorial, when nothing else is open (it waits in the welcome queue). On iPhone that is Apple's
    /// own rating sheet, shown over the map (Apple decides whether it appears, at most three times a year). On Android it
    /// is Google Play's in-app review sheet (Play decides whether it appears, under its own quota); only if Play cannot
    /// offer it at all (no Play Store, an error) does one small card ask, once, and open the game's Play Store page.
    /// Settings keeps a Rate button that goes straight to the store's review page; after it nothing is asked again.
    /// </summary>
    public sealed partial class UIRoot
    {
        const string RatedPref = "rate.done", RateAskedPref = "rate.asked";
        public const string ReviewUrl = "https://apps.apple.com/app/id6830036020?action=write-review";
        const string PlayPackage = "com.rushingtech.ironhorsefrontier";
        const string PlayAppUrl = "market://details?id=" + PlayPackage, PlayWebUrl = "https://play.google.com/store/apps/details?id=" + PlayPackage;

        bool _rateQueued;

        static string StoreWord { get { return Application.platform == RuntimePlatform.Android ? "Google Play" : "the App Store"; } }

        /// <summary>The levels whose level-up is followed by the question.</summary>
        public static bool RateLevel(int level) { return level == 6 || level == 12 || level == 20; }

        /// <summary>A level was just gained: queue the question for when the celebration is over and nothing is open.</summary>
        void RateSoon(int level)
        {
            if (_rateQueued || !RateLevel(level) || !S.State.settings.tutorialDone || PlayerPrefs.GetInt(RatedPref, 0) != 0) return;
            _rateQueued = true;
            _welcome.Enqueue(AskForRating);
        }

        void AskForRating()
        {
            _rateQueued = false;
            if (PlayerPrefs.GetInt(RatedPref, 0) != 0) return;
#if UNITY_IOS && !UNITY_EDITOR
            UnityEngine.iOS.Device.RequestStoreReview();   // Apple's sheet; it may decide not to show
            Ridership.Clip("rate.ask", "apple");
#elif UNITY_ANDROID && !UNITY_EDITOR
            StartCoroutine(PlayReview());   // Google Play's sheet; the card only if Play can't offer it
#else
            RateCardOnce();
#endif
        }

        /// <summary>The game's own card, asked once ever (Android without Play's sheet, and the Editor).</summary>
        void RateCardOnce()
        {
            if (PlayerPrefs.GetInt(RateAskedPref, 0) != 0) return;
            PlayerPrefs.SetInt(RateAskedPref, 1);
            PlayerPrefs.Save();
            Ridership.Clip("rate.ask", "card");
            ShowRateCard();
        }

        /// <summary>The card (Android, and the Editor): one question, two answers.</summary>
        public void ShowRateCard() { ShowBoard("Enjoying the Ride?", RateBoard, 1180, 470); }

        void RateBoard(Transform body, Transform right)
        {
            var panel = Box(body, BDeep, -1, -1, "Panel");
            UIKit.Stretch(panel.gameObject);
            Stack(panel.gameObject, 22, new RectOffset(36, 36, 30, 28), TextAnchor.UpperCenter);
            T(panel.transform, S.State.townName + " is growing fast. If you're enjoying Ironhorse Frontier, a rating on " + StoreWord + " helps other railroaders find it.",
                36, Color.white, TextAnchor.MiddleCenter, false, UIKit.Heading);
            var gap = UIKit.Node("Gap", panel.transform);
            UIKit.Size(gap, -1, -1, -1, 1);
            var bar = HBox(panel.transform, 18, 0, TextAnchor.MiddleCenter, -1, 104);
            Big(bar.transform, "Not now", UIKit.WoodLight, CloseWindow, 340, 100, true, 40);
            Big(bar.transform, "Rate the game", UIKit.Green, () => { CloseWindow(); Ridership.Clip("rate.tap", "card"); RateNow(); }, 520, 100, true, 44);
        }

        /// <summary>Straight to the store's review page (the card's button and the Settings row).</summary>
        void RateNow()
        {
            PlayerPrefs.SetInt(RatedPref, 1);
            PlayerPrefs.Save();
            OpenStorePage(ReviewUrl);
        }

        /// <summary>The game's page in this phone's store.</summary>
        static void OpenStorePage(string appleUrl)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!OpenPlayStoreApp()) Application.OpenURL(PlayWebUrl);
#else
            Application.OpenURL(appleUrl);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        const string PlayReviewFactory = "com.google.android.play.core.review.ReviewManagerFactory";

        /// <summary>
        /// Google Play's in-app review (com.google.android.play:review, declared in Assets/Editor/PlayReviewDependencies.xml):
        /// ask Play for a review flow, then launch it over the game. Play's tasks are polled from here, on Unity's thread,
        /// so no Java callback ever touches Unity. Play may show nothing (its quota, a tester build): that is not an error
        /// and the card is not shown. The card appears only when Play could not be reached at all.
        /// </summary>
        System.Collections.IEnumerator PlayReview()
        {
            AndroidJavaObject manager = Jni(() => { using (var f = new AndroidJavaClass(PlayReviewFactory)) using (var a = Activity()) return f.CallStatic<AndroidJavaObject>("create", a); });
            AndroidJavaObject request = manager == null ? null : Jni(() => manager.Call<AndroidJavaObject>("requestReviewFlow"));
            float waited = 0;
            while (request != null && !TaskDone(request) && waited < 10f) { waited += Time.unscaledDeltaTime; yield return null; }
            AndroidJavaObject info = request != null && TaskDone(request) && Jni(() => request.Call<bool>("isSuccessful"))
                ? Jni(() => request.Call<AndroidJavaObject>("getResult")) : null;
            AndroidJavaObject launch = info == null ? null
                : Jni(() => { using (var a = Activity()) return manager.Call<AndroidJavaObject>("launchReviewFlow", a, info); });
            if (launch == null) RateCardOnce(); else Ridership.Clip("rate.ask", "play");
            launch?.Dispose(); info?.Dispose(); request?.Dispose(); manager?.Dispose();
        }

        static AndroidJavaObject Activity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        static bool TaskDone(AndroidJavaObject task) { return Jni(() => task.Call<bool>("isComplete")); }

        /// <summary>A Java call that may fail (no Play Store, an old Play Services): default instead of an exception.</summary>
        static T Jni<T>(System.Func<T> call)
        {
            try { return call(); }
            catch (System.Exception e) { Debug.LogWarning("[Ironhorse] Play review: " + e.Message); return default(T); }
        }

        /// <summary>The game's page in the Play Store app; false when nothing takes market:// links (no Play Store).</summary>
        static bool OpenPlayStoreApp()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var uris = new AndroidJavaClass("android.net.Uri"))
                using (var page = uris.CallStatic<AndroidJavaObject>("parse", PlayAppUrl))
                using (var view = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW", page))
                    activity.Call("startActivity", view);
                return true;
            }
            catch (System.Exception) { return false; }
        }
#endif
    }
}
