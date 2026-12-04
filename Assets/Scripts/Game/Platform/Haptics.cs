using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ironhorse.Game
{
    public enum Haptic { Light, Medium, Heavy, Success, Error }

    /// <summary>
    /// Taptic feedback on iPhone (Plugins/iOS/IronhorseHaptics.mm) and the system haptics on Android (the view's
    /// performHapticFeedback: no VIBRATE permission, and it follows the phone's touch-feedback setting); nothing elsewhere. AudioManager
    /// triggers it with the matching sound, so every tap, collect and reward is felt as well as heard.
    /// </summary>
    public static class Haptics
    {
        public static bool On = true;
        static float _last = -1;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void IronhorseHaptic(int kind);
#endif

        public static void Play(Haptic kind)
        {
            if (!On) return;
            float now = Time.unscaledTime;
            if (kind < Haptic.Success && now - _last < 0.06f) return; // a burst of coins is one buzz, not a rattle
            _last = now;
#if UNITY_IOS && !UNITY_EDITOR
            IronhorseHaptic((int)kind);
#elif UNITY_ANDROID && !UNITY_EDITOR
            Android(kind);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _activity;

        static void Android(Haptic kind)
        {
            // HapticFeedbackConstants: CLOCK_TICK 4, VIRTUAL_KEY 1, LONG_PRESS 0, CONFIRM 16 / REJECT 17 (Android 11+).
            bool api30 = AndroidSdk >= 30;
            int c = kind == Haptic.Light ? 4 : kind == Haptic.Medium ? 1 : kind == Haptic.Heavy ? 0
                  : kind == Haptic.Success ? (api30 ? 16 : 1) : (api30 ? 17 : 0);
            try
            {
                if (_activity == null)
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        _activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                var act = _activity;
                act.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    using (var window = act.Call<AndroidJavaObject>("getWindow"))
                    using (var view = window.Call<AndroidJavaObject>("getDecorView"))
                        view.Call<bool>("performHapticFeedback", c);
                }));
            }
            catch (System.Exception) { } // haptics are a nicety; never let them break a tap
        }

        static int _sdk;
        static int AndroidSdk
        {
            get
            {
                if (_sdk == 0) using (var v = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = v.GetStatic<int>("SDK_INT");
                return _sdk;
            }
        }
#endif
    }
}
