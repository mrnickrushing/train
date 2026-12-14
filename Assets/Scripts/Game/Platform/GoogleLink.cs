using System;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// Optional Sign in with Google, on Android and on iPhone, beside <see cref="AppleAccount"/>: it ties purchases
    /// (RevenueCat) to Google's opaque id for the player's account so they follow the player to another device.
    /// Android asks Credential Manager (GoogleIdBridge.java). iPhone shows Google's page in the system's secure sign-in
    /// window (Plugins/iOS/IronhorseGoogleDoor.mm) for the game's iOS OAuth client, and the code that comes back is
    /// traded here for an ID token with PKCE (no secret on the phone). The game asks Google for nothing else; only the
    /// account id is kept, on this device.
    /// </summary>
    public static class GoogleLink
    {
        /// <summary>The OAuth web client id of the game's Google Cloud project. Empty: the button is not shown.</summary>
        public const string ServerClientId = "679440972330-072a93lbha3e6ilou3bu0vvfi7mhg3ou.apps.googleusercontent.com";

        const string IdKey = "google.account";
        /// <summary>The OAuth iOS client (bundle com.rushingtech.ironhorsefrontier) of the same project.</summary>
        public const string PhoneClientId = "679440972330-k49jsdlc0kbme2790rfu7ac285hmf5ef.apps.googleusercontent.com";

        public static string AccountId { get { return PlayerPrefs.GetString(IdKey, ""); } }
        public static bool SignedIn { get { return AccountId.Length > 0; } }
        public static bool Offered
        {
            get
            {
                if (Application.platform == RuntimePlatform.IPhonePlayer) return PhoneClientId.Length > 0;
                return Application.platform == RuntimePlatform.Android && ServerClientId.Length > 0;
            }
        }
        /// <summary>A sign-in is under way (also one whose caller was dropped by signing out): a new one waits for it.</summary>
        public static bool Busy { get { return _underway; } }
        /// <summary>The id purchases are filed under: prefixed, so it can never be mistaken for an Apple one.</summary>
        public static string StoreId { get { return "google-" + AccountId; } }

        // Android answers on its own thread; the answer waits here for Unity's (Pump, every frame).
        static readonly object _gate = new object();
        static bool _answered, _cancelled; static string _token;
        static Action<bool, string> _asking;
        static bool _underway;

        /// <summary>At launch: purchases of a player already signed in are filed under their Google id again.</summary>
        public static void Start() { if (Offered && SignedIn) Store.Current.Identify(StoreId); }

        public static void SignIn(Action<bool, string> done)
        {
            if (!Offered) { done(false, "Sign in with Google isn't available on this device."); return; }
            if (AppleAccount.SignedIn) { done(false, "Sign out of Apple first."); return; }
            if (_underway) return;
            AppleAccount.ForgetMail();       // an Apple sign-in still open in the browser is dropped
            _asking = done; _underway = true;
            if (Application.platform == RuntimePlatform.IPhonePlayer) OpenDoor();
            else if (!Bridge(b => b.Call("ask", new Reply()))) Answer(null, false);
        }

        public static void SignOut()
        {
            _asking = null;      // a sign-in still under way finishes unheard
            if (!SignedIn) return;
            PlayerPrefs.DeleteKey(IdKey);
            PlayerPrefs.Save();
            if (Application.platform == RuntimePlatform.Android) Bridge(b => b.Call("forget"));
            Store.Current.Identify(null);
        }

        /// <summary>Call every frame: delivers Google's answer on Unity's thread.</summary>
        public static void Pump()
        {
            PumpDoor();
            string token; bool cancelled;
            lock (_gate) { if (!_answered) return; _answered = false; token = _token; cancelled = _cancelled; _token = null; }
            _underway = false;
            var done = _asking; _asking = null;
            if (done == null) return;                    // signed out (or the game was reset) while Google answered
            string id = token != null ? SubjectOf(token) : null;
            if (id == null) { done(false, cancelled ? null : "Sign in with Google didn't go through. Please try again."); return; }
            if (AppleAccount.SignedIn) { done(false, null); return; }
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

        // ---- iPhone and iPad: the secure sign-in window, then the code traded for an ID token ----

        static string _verifier, _doorState, _doorUrl;
        static int _doorStatus = -1;                       // -1 nothing yet, 0 came back, 1 cancelled, 2 failed
        static UnityEngine.Networking.UnityWebRequest _trade;

        static string RedirectScheme { get { return "com.googleusercontent.apps." + PhoneClientId.Substring(0, PhoneClientId.IndexOf(".apps.", StringComparison.Ordinal)); } }
        static string RedirectUri { get { return RedirectScheme + ":/oauth2redirect"; } }

        static void OpenDoor()
        {
            _verifier = UrlSafeRandom(48); _doorState = UrlSafeRandom(24); _doorStatus = -1; _doorUrl = null;
            string challenge;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                challenge = Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.ASCII.GetBytes(_verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            string url = "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&scope=openid&prompt=select_account"
                + "&client_id=" + PhoneClientId + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri)
                + "&code_challenge=" + challenge + "&code_challenge_method=S256&state=" + _doorState;
#if UNITY_IOS && !UNITY_EDITOR
            IHGoogleDoorOpen(url, RedirectScheme, DoorShut);
#else
            Answer(null, false);
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        delegate void DoorAnswer(string url, int status);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void IHGoogleDoorOpen(string url, string scheme, DoorAnswer answer);

        [AOT.MonoPInvokeCallback(typeof(DoorAnswer))]
        static void DoorShut(string url, int status) { lock (_gate) { _doorUrl = url; _doorStatus = status; } }
#endif

        /// <summary>Moves the iPhone sign-in along: the window's answer, then Google's token answer.</summary>
        static void PumpDoor()
        {
            if (_trade != null)
            {
                if (!_trade.isDone) return;
                string idToken = null;
                if (_trade.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                    try { idToken = JsonUtility.FromJson<Tokens>(_trade.downloadHandler.text)?.id_token; } catch (Exception) { idToken = null; }
                _trade.Dispose(); _trade = null;
                Answer(string.IsNullOrEmpty(idToken) ? null : idToken, false);    // Google's other tokens are dropped at once
                return;
            }
            string url; int status;
            lock (_gate) { status = _doorStatus; url = _doorUrl; _doorStatus = -1; _doorUrl = null; }
            if (status < 0) return;
            if (status != 0) { Answer(null, status == 1); return; }
            string code = null, state = null, error = null;
            int q = url != null ? url.IndexOf('?') : -1;
            if (q >= 0)
                foreach (string pair in url.Substring(q + 1).Split('&'))
                {
                    int eq = pair.IndexOf('=');
                    if (eq <= 0) continue;
                    string value = Uri.UnescapeDataString(pair.Substring(eq + 1));
                    string name = pair.Substring(0, eq);
                    if (name == "code") code = value; else if (name == "state") state = value; else if (name == "error") error = value;
                }
            if (code == null || state != _doorState) { Answer(null, error == "access_denied"); return; }
            string form = "grant_type=authorization_code&client_id=" + PhoneClientId + "&code=" + Uri.EscapeDataString(code)
                + "&code_verifier=" + _verifier + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri);
            _trade = new UnityEngine.Networking.UnityWebRequest("https://oauth2.googleapis.com/token", "POST")
            {
                uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(form)),
                downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer(),
                timeout = 20,
            };
            _trade.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
            _trade.SendWebRequest();
        }

        [Serializable] sealed class Tokens { public string id_token; }

        static string UrlSafeRandom(int bytes)
        {
            var b = new byte[bytes];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(b);
            return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        sealed class Reply : AndroidJavaProxy
        {
            public Reply() : base("com.rushingtech.ironhorsefrontier.GoogleIdBridge$Listener") { }
            public void signedIn(string idToken) { Answer(idToken, false); }
            public void notSignedIn(bool cancelled) { Answer(null, cancelled); }
        }
    }
}
