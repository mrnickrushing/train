using System;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// Optional Sign in with Google on Android, the counterpart of <see cref="AppleAccount"/>: it ties purchases
    /// (RevenueCat) to Google's opaque id for the player's account so they follow the player to another device.
    /// The game has no server and asks Google for nothing else; only that id is kept, on this device.
    /// </summary>
    public static class GoogleLink
    {
        /// <summary>The OAuth web client id of the game's Google Cloud project. Empty: the button is not shown.</summary>
        public const string ServerClientId = "679440972330-072a93lbha3e6ilou3bu0vvfi7mhg3ou.apps.googleusercontent.com";

        const string IdKey = "google.account";
        public static string AccountId { get { return PlayerPrefs.GetString(IdKey, ""); } }
        public static bool SignedIn { get { return AccountId.Length > 0; } }
        public static bool Offered { get { return Application.platform == RuntimePlatform.Android && ServerClientId.Length > 0; } }
        /// <summary>The id purchases are filed under: prefixed, so it can never be mistaken for an Apple one.</summary>
        public static string StoreId { get { return "google-" + AccountId; } }

        // Android answers on its own thread; the answer waits here for Unity's (Pump, every frame).
        static readonly object _gate = new object();
        static bool _answered, _cancelled; static string _token;
        static Action<bool, string> _asking;

        /// <summary>At launch: purchases of a player already signed in are filed under their Google id again.</summary>
        public static void Start() { if (Offered && SignedIn) Store.Current.Identify(StoreId); }

        public static void SignIn(Action<bool, string> done)
        {
            if (!Offered) { done(false, "Sign in with Google isn't available on this device."); return; }
            if (_asking != null) return;
            _asking = done;
            if (!Bridge(b => b.Call("ask", new Reply()))) Answer(null, false);
        }

        public static void SignOut()
        {
            if (!SignedIn) return;
            PlayerPrefs.DeleteKey(IdKey);
            PlayerPrefs.Save();
            Bridge(b => b.Call("forget"));
            Store.Current.Identify(null);
        }

        /// <summary>Call every frame: delivers Google's answer on Unity's thread.</summary>
        public static void Pump()
        {
            if (_asking == null) return;
            string token; bool cancelled;
            lock (_gate) { if (!_answered) return; _answered = false; token = _token; cancelled = _cancelled; _token = null; }
            var done = _asking; _asking = null;
            string id = token != null ? SubjectOf(token) : null;
            if (id == null) { done(false, cancelled ? null : "Sign in with Google didn't go through. Please try again."); return; }
            PlayerPrefs.SetString(IdKey, id);
            PlayerPrefs.Save();
            Store.Current.Identify(StoreId);
            done(true, null);
        }

        static void Answer(string token, bool cancelled) { lock (_gate) { _token = token; _cancelled = cancelled; _answered = true; } }

        /// <summary>Google's id for the account: the "sub" in the token's middle part.</summary>
        static string SubjectOf(string idToken)
        {
            try
            {
                string[] parts = idToken.Split('.');
                if (parts.Length != 3) return null;
                string mid = parts[1].Replace('-', '+').Replace('_', '/');
                mid = mid.PadRight(mid.Length + (4 - mid.Length % 4) % 4, '=');
                var payload = JsonUtility.FromJson<Payload>(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(mid)));
                return payload == null || string.IsNullOrEmpty(payload.sub) ? null : payload.sub;
            }
            catch (Exception) { return null; }
        }

        [Serializable] sealed class Payload { public string sub; }

        static bool Bridge(Action<AndroidJavaObject> use)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaObject("com.rushingtech.ironhorsefrontier.GoogleIdBridge", activity, ServerClientId))
                    use(bridge);
                return true;
            }
            catch (Exception) { return false; }
#else
            return false;
#endif
        }

        sealed class Reply : AndroidJavaProxy
        {
            public Reply() : base("com.rushingtech.ironhorsefrontier.GoogleIdBridge$Listener") { }
            public void signedIn(string idToken) { Answer(idToken, false); }
            public void notSignedIn(bool cancelled) { Answer(null, cancelled); }
        }
    }
}
