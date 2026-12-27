using System;
using Ironhorse.Core;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>Rewarded-video abstraction: Google AdMob on the phone (<c>AdMobAds</c>), a simulated advert in the Editor.</summary>
    public interface IAds
    {
        /// <summary>The game can show adverts at all (the Watch buttons are drawn).</summary>
        bool Available { get; }
        /// <summary>An advert is loaded and can play this moment.</summary>
        bool Loaded { get; }
        /// <summary>Shows a rewarded ad; calls back true only if it was watched to completion.</summary>
        void ShowRewarded(Action<bool?> done); // true: watched, false: closed early, null: it could not be shown
    }

    public static class Ads
    {
        /// <summary>This player is owed a standing way back to the advert privacy choices (a Settings button).</summary>
        public static bool PrivacyRowDue
        {
            get
            {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
                return AdMobAds.PrivacyRowDue;
#else
                return false;
#endif
            }
        }

        public static void ReviewPrivacy(Action<bool> done)
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            AdMobAds.ReviewPrivacy(done);
#else
            done(false);
#endif
        }

        static IAds _ads;
        public static IAds Current
        {
            get
            {
                if (_ads != null) return _ads;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
                _ads = new AdMobAds();
#else
                _ads = new TestAds();
#endif
                return _ads;
            }
        }

        /// <summary>Starts the advert network early, so the first advert is loaded by the time a Watch button is tapped.</summary>
        public static void Warm() { var ready = Current.Loaded; }

        /// <summary>Shows an ad and, if completed, grants the reward through the simulation.</summary>
        public static void Watch(AdReward reward, int trainUid = 0, Action<ActionResult> done = null)
        {
            Ridership.Clip("advert.ask", reward.ToString());
            if (G.Session.AdsLeft(reward) <= 0) { Ridership.Clip("advert.none", "limit:" + reward); done?.Invoke(ActionResult.Fail("No more of these today. Come back tomorrow!")); return; }
            if (!Current.Available) { Ridership.Clip("advert.none", "off:" + reward); done?.Invoke(ActionResult.Fail("No video available right now.")); return; }
            if (!Current.Loaded) { Ridership.Clip("advert.none", "unloaded:" + reward); done?.Invoke(ActionResult.Fail("No advert is ready just now. Try again in a moment.")); return; }
            // One reward per ad, even if a network calls its completion handler more than once.
            bool finished = false;
            Current.ShowRewarded(ok =>
            {
                if (finished) return;
                finished = true;
                if (ok != true) Ridership.Clip(ok == null ? "advert.none" : "advert.short", (ok == null ? "failed:" : "") + reward);     // a finished one is "advert", as it is rewarded
                var r = ok == true ? G.Session.RewardAd(reward, trainUid) : ActionResult.Fail(ok == null ? "That advert wouldn't play. Try again in a moment." : "Watch the whole video to earn the reward.");
                if (r.Ok) GameRoot.Instance.Save(); // an earned reward is kept even if the app is closed now
                done?.Invoke(r);
            });
        }
    }

    /// <summary>Simulated 3-second "ad" in the editor and development builds.</summary>
    public sealed class TestAds : IAds
    {
        public bool Available { get { return Application.isEditor || Debug.isDebugBuild; } }
        public bool Loaded { get { return true; } }

        public void ShowRewarded(Action<bool?> done)
        {
            UIRoot.Instance.ShowFakeAd(() => done(true));
        }
    }
}
