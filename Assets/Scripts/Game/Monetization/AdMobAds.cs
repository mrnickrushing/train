#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
using System;
using GoogleMobileAds.Api;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// Rewarded adverts from Google AdMob. Only ever shown because the player tapped a Watch button. Requests are
    /// non-personalised ("npa"), so nothing is tracked and iOS never asks for tracking permission. The SDK starts the
    /// first time a screen asks whether an advert is available, not at launch.
    /// </summary>
    public sealed class AdMobAds : IAds
    {
        // The rewarded unit from the AdMob account. Development and TestFlight builds use Google's public test unit,
        // which only ever serves test adverts and always has one: nobody testing taps a real advert (Google closes
        // accounts for that), and a new ad unit that isn't serving yet doesn't hide the feature from testers.
#if UNITY_ANDROID
        // Android: development builds use the test unit. Play testing tracks run the release build that goes to
        // production, so testers' tablets are registered as AdMob test devices instead (TestDevices).
        const string LiveUnit = "ca-app-pub-2509790196257770/2052065102", TestUnit = "ca-app-pub-3940256099942544/5224354917";
        static bool TestBuild { get { return Debug.isDebugBuild; } }
#else
        const string LiveUnit = "ca-app-pub-2509790196257770/8616657817", TestUnit = "ca-app-pub-3940256099942544/1712485313";
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern bool IHIsTestFlight();
        static bool TestBuild { get { try { return Debug.isDebugBuild || IHIsTestFlight(); } catch (Exception) { return Debug.isDebugBuild; } } }
#endif
        /// <summary>AdMob test device ids (the hashed id AdMob prints in the device log on the first ad request): these
        /// devices only ever get test adverts, even from the live unit.</summary>
        static readonly System.Collections.Generic.List<string> TestDevices = new System.Collections.Generic.List<string>();
        static string RewardedUnit { get { return TestBuild ? TestUnit : LiveUnit; } }

        RewardedAd _ad;
        bool _loading;
        float _retryAt;

        public AdMobAds()
        {
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.SetiOSAppPauseOnBackground(true);
            MobileAds.SetRequestConfiguration(new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.G, TestDeviceIds = TestDevices }); // family-safe adverts only
            MobileAds.Initialize(_ => Load());
        }

        // The Watch buttons are always there: a button that comes and goes with the advert network reads as broken.
        public bool Available { get { return true; } }

        public bool Loaded
        {
            get
            {
                if (_ad != null && _ad.CanShowAd()) return true;
                // A load that failed is tried again a minute later, the next time someone asks.
                if (_ad == null && !_loading && _retryAt > 0 && Time.unscaledTime >= _retryAt) Load();
                return false;
            }
        }

        void Load()
        {
            if (_loading) return;
            _loading = true; _retryAt = 0;
            var request = new AdRequest();
            request.Extras.Add("npa", "1");
            RewardedAd.Load(RewardedUnit, request, (ad, error) =>
            {
                _loading = false;
                if (error != null || ad == null) { _retryAt = Time.unscaledTime + 60; return; }
                _ad = ad;
            });
        }

        public void ShowRewarded(Action<bool> done)
        {
            if (_ad == null || !_ad.CanShowAd()) { done(false); return; }
            var ad = _ad; _ad = null;
            bool earned = false, told = false;
            Action finish = () => { if (told) return; told = true; ad.Destroy(); Load(); done(earned); };
            ad.OnAdFullScreenContentClosed += finish;
            ad.OnAdFullScreenContentFailed += _ => finish();
            ad.Show(_ => earned = true);
        }
    }
}
#endif
