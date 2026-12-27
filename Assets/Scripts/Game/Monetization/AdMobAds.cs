#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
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

        bool _sdkUp;             // consent allowed requests and the advert SDK was started
        float _consentRetryAt;   // when to ask the consent service again (0: not waiting)
        int _privacyRound;       // each visit to the privacy choices starts a new round; older fetches are discarded
        static AdMobAds _only;

        public AdMobAds()
        {
            _only = this;
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            // Consent answers travel on the plugin's main-thread queue, which is otherwise created by the SDK start
            // that is waiting on those very answers.
            GoogleMobileAds.Common.MobileAdsEventExecutor.Initialize();
            RequestConsent();
        }

        /// <summary>Google's consent service decides whether adverts may be requested for this player (and shows its own
        /// form where one is required). Nothing is asked of the advert network before it says yes.</summary>
        void RequestConsent()
        {
            _consentRetryAt = 0;
            ConsentInformation.Update(new ConsentRequestParameters(), err =>
            {
                if (err != null) { StartSdkIfAllowed(); return; }
                ConsentForm.LoadAndShowConsentFormIfRequired(_ => StartSdkIfAllowed());
            });
        }

        void StartSdkIfAllowed()
        {
            if (_sdkUp) return;
            if (!ConsentInformation.CanRequestAds()) { _consentRetryAt = Time.unscaledTime + 200; return; }
            _sdkUp = true;
            MobileAds.SetiOSAppPauseOnBackground(true);
            MobileAds.SetRequestConfiguration(new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.G, TestDeviceIds = TestDevices }); // family-safe adverts only
            MobileAds.Initialize(_ => Load());
        }

        /// <summary>Settings must offer the advert privacy choices again for this player.</summary>
        public static bool PrivacyRowDue
        {
            get { return _only != null && ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required; }
        }

        public static void ReviewPrivacy(Action<bool> done)
        {
            var me = _only;
            if (me == null) { done(false); return; }
            ConsentForm.ShowPrivacyOptionsForm(err =>
            {
                me._privacyRound++;
                if (me._ad != null) { me._ad.Destroy(); me._ad = null; }
                if (me._sdkUp) { if (ConsentInformation.CanRequestAds()) me.Load(); } else me.StartSdkIfAllowed();
                done(err == null);
            });
        }

        // The Watch buttons are always there: a button that comes and goes with the advert network reads as broken.
        public bool Available { get { return true; } }

        public bool Loaded
        {
            get
            {
                // Google's adverts lapse an hour after loading, and only say so when they are shown.
                if (_ad != null && (DateTime.UtcNow - _loadedAt).TotalMinutes > 55) { _ad.Destroy(); _ad = null; Load(); }
                if (_ad != null && _ad.CanShowAd()) return true;
                // A load that failed is tried again a minute later, the next time someone asks.
                if (_sdkUp && _ad == null && !_loading && _retryAt > 0 && Time.unscaledTime >= _retryAt) Load();
                // No consent answer yet (offline at the time, say): ask again when someone next looks.
                if (!_sdkUp && _consentRetryAt > 0 && Time.unscaledTime >= _consentRetryAt) RequestConsent();
                return false;
            }
        }

        DateTime _loadedAt;

        void Load()
        {
            if (_loading || !_sdkUp) return;
            if (!ConsentInformation.CanRequestAds()) { _retryAt = Time.unscaledTime + 60; return; }
            _loading = true; _retryAt = 0;
            int round = _privacyRound;
            var request = new AdRequest();
            request.Extras.Add("npa", "1");
            RewardedAd.Load(RewardedUnit, request, (ad, error) =>
            {
                _loading = false;
                if (error != null || ad == null) { _retryAt = Time.unscaledTime + 60; return; }
                if (round != _privacyRound) { ad.Destroy(); _retryAt = Time.unscaledTime + 2; return; }   // fetched before the choices changed
                _ad = ad;
                _loadedAt = DateTime.UtcNow;
            });
        }

        public void ShowRewarded(Action<bool?> done)
        {
            if (_ad == null || !_ad.CanShowAd()) { done(null); return; }
            var ad = _ad; _ad = null;
            bool? earned = false; bool told = false;
            Action finish = () => { if (told) return; told = true; ad.Destroy(); Load(); done(earned); };
            ad.OnAdFullScreenContentClosed += finish;
            ad.OnAdFullScreenContentFailed += _ => { if (earned == false) earned = null; finish(); };
            ad.Show(_ => earned = true);
        }
    }
}
#endif
