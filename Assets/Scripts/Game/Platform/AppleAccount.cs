using System;
using AppleAuth;
using AppleAuth.Enums;
using AppleAuth.Extensions;
using AppleAuth.Interfaces;
using AppleAuth.Native;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// Optional Sign in with Apple, on iPhone (the system sheet) and on Android (Apple's own page in the browser).
    /// Signing in ties purchases (RevenueCat) to the player's Apple ID, so they come back on any device, iPhone or
    /// Android, and gives the HUD the player's name.
    ///
    /// Android has no Sign in with Apple of its own. The game opens Apple's page for the Services ID
    /// com.rushingtech.ironhorsefrontier.signin, which is grouped under the app, so Apple gives the same user id as on an
    /// iPhone. The phone makes a random key and keeps it (PlayerPrefs, so it survives Android closing the game while the
    /// browser is up); Apple only ever sees SHA-256 hashes of it, as state and nonce. Apple posts its answer to the stats
    /// worker (/v1/apple-mail), which checks it and holds it for ten minutes, then sends the browser back to
    /// ironhorse://apple-mail. The game picks the answer up with the key (Ridership.PickUpAppleMail).
    /// </summary>
    public static class AppleAccount
    {
        const string UserKey = "apple.user", NameKey = "apple.name";
        static IAppleAuthManager _auth;

        public static bool Supported
        {
            get
            {
                if (Application.platform == RuntimePlatform.Android) return true;
                return Application.platform == RuntimePlatform.IPhonePlayer && AppleAuthManager.IsCurrentPlatformSupported;
            }
        }
        /// <summary>Signed in through Apple's web page (Android): the game can't ask Apple for a code to end it.</summary>
        public static bool ThroughBrowser { get { return Application.platform == RuntimePlatform.Android; } }
        public static string UserId { get { return PlayerPrefs.GetString(UserKey, ""); } }
        public static bool SignedIn { get { return UserId.Length > 0; } }
        public static string DisplayName { get { return PlayerPrefs.GetString(NameKey, ""); } }
        public static event Action Changed;

        /// <summary>Call once at startup: checks a saved sign-in is still valid and links purchases to it.</summary>
        public static void Start()
        {
            if (Application.platform == RuntimePlatform.Android)
            {
                if (SignedIn) Store.Current.Identify(UserId);
                else CheckMail(true);     // an answer may still be waiting from before Android closed the game
                return;
            }
            if (!Supported) return;
            _auth = new AppleAuthManager(new PayloadDeserializer());
            if (!SignedIn) return;
            string checking = UserId; int turn = _turn;
            Func<bool> stillSo = () => turn == _turn && UserId == checking;   // not signed out or in another way meanwhile
            _auth.GetCredentialState(checking, state =>
            {
                if (!stillSo()) return;
                if (state == CredentialState.Authorized) Store.Current.Identify(checking);
                else SignOut(); // revoked in Settings, or a different Apple ID
            }, error => { if (stillSo()) Store.Current.Identify(checking); }); // offline: keep the saved sign-in
        }

        /// <summary>Pumps the native callbacks (call every frame).</summary>
        public static void Update() { if (_auth != null) _auth.Update(); }

        public static void SignIn(Action<bool, string> done)
        {
            if (GoogleLink.SignedIn) { done(false, "Sign out of Google first."); return; }
            if (GoogleLink.Busy) return;
            if (Application.platform == RuntimePlatform.Android)
            {
                // An answer may already be waiting from the last try (the connection dropped as it came back): take it
                // rather than starting again, which would leave it behind.
                if (HeldKey() != null) { _mailFor = done; CheckMail(false, () => OpenApplePage(done)); }
                else OpenApplePage(done);
                return;
            }
            if (_auth == null) { done(false, "Sign in with Apple isn't available on this device."); return; }
            int turn = ++_turn;
            _auth.LoginWithAppleId(new AppleAuthLoginArgs(LoginOptions.IncludeFullName), credential =>
            {
                if (turn != _turn || GoogleLink.SignedIn) { done(false, null); return; }   // signed out or deleted meanwhile
                var apple = credential as IAppleIDCredential;
                PlayerPrefs.SetString(UserKey, credential.User);
                // Apple sends the name only on the very first sign-in; keep what we had otherwise.
                if (apple != null && apple.FullName != null && !string.IsNullOrEmpty(apple.FullName.GivenName))
                    PlayerPrefs.SetString(NameKey, apple.FullName.GivenName);
                PlayerPrefs.Save();
                Store.Current.Identify(credential.User);
                Changed?.Invoke();
                done(true, null);
            }, error =>
            {
                var cancelled = error.GetAuthorizationErrorCode() == AuthorizationErrorCode.Canceled;
                done(false, cancelled ? null : "Sign in with Apple failed. Please try again.");
            });
        }

        /// <summary>For "Delete account and data": a one-time authorization code from the Apple ID signed in here
        /// (Apple's quick sign-in), for the server to revoke Sign in with Apple. code(null) when there is none.</summary>
        public static void FreshCode(Action<string> code)
        {
#if UNITY_IOS
            if (_auth != null && SignedIn)
            {
                string expected = UserId;
                _auth.QuickLogin(c =>
                {
                    var a = c as IAppleIDCredential;
                    code(a != null && a.User == expected && a.AuthorizationCode != null && a.AuthorizationCode.Length > 0
                        ? System.Text.Encoding.UTF8.GetString(a.AuthorizationCode) : null);
                }, e => code(null));
                return;
            }
#endif
            code(null);
        }

        // ---- Android: Apple's page in the browser ----

        const string MailKey = "apple.mailkey";       // "key|unix seconds" while a sign-in is open
        const string WebRefreshKey = "apple.webrefresh";  // Apple's refresh token, sent back only to end the sign-in

        /// <summary>Android: what the worker needs to end the Apple sign-in when the player deletes their account.</summary>
        public static string WebRefresh { get { return PlayerPrefs.GetString(WebRefreshKey, ""); } }
        const long MailSeconds = 600;
        static int _turn;                             // moved on by sign-out and by each new try: older answers are dropped
        static Action<bool, string> _mailFor;

        static void OpenApplePage(Action<bool, string> done)
        {
            string key = RandomKey();
            PlayerPrefs.SetString(MailKey, key + "|" + DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            PlayerPrefs.Save();
            _turn++;
            _mailFor = done;
            Application.OpenURL("https://appleid.apple.com/auth/authorize?response_type=code%20id_token&response_mode=form_post&scope=name"
                + "&client_id=com.rushingtech.ironhorsefrontier.signin"
                + "&redirect_uri=" + Uri.EscapeDataString(Ridership.Endpoint + "/v1/apple-mail")
                + "&state=" + Sha(key) + "&nonce=" + Sha("nonce:" + key));
        }

        /// <summary>ironhorse://apple-mail?state=... : the browser coming back from Apple's page (UIRoot.OnDeepLink).</summary>
        public static void MailLink(string url)
        {
            string key = HeldKey();
            if (key == null || Query(url, "state") != Sha(key)) return;      // not the sign-in this phone opened
            string error = Query(url, "error");
            if (error != null)
            {
                // The key stays until it lapses: a link anyone can open must not be able to end the sign-in.
                var done = _mailFor; _mailFor = null;
                done?.Invoke(false, error == "cancelled" ? null : "Sign in with Apple didn't go through. Please try again.");
                return;
            }
            CheckMail(false, null);
        }

        static void CheckMail(bool quietly, Action nothingThere = null)
        {
            string key = HeldKey();
            if (key == null || Application.isEditor) { nothingThere?.Invoke(); return; }
            int turn = _turn;
            Ridership.PickUpAppleMail(key, (token, given, refresh) =>
            {
                if (turn != _turn) return;
                var done = _mailFor;
                if (token == null)
                {
                    // Couldn't ask (offline, timed out): the key is kept, so the answer is still there to take next time.
                    if (!quietly) { _mailFor = null; done?.Invoke(false, "Couldn't reach the server. Check your connection and try again."); }
                    return;
                }
                string user = token.Length > 0 ? TokenSubject(token) : null;
                if (user == null)
                {
                    if (nothingThere != null) nothingThere();
                    else if (!quietly) { _mailFor = null; done?.Invoke(false, "Sign in with Apple didn't go through. Please try again."); }
                    return;
                }
                ForgetMail();
                if (SignedIn || GoogleLink.SignedIn) { done?.Invoke(false, null); return; }
                PlayerPrefs.SetString(UserKey, user);
                if (!string.IsNullOrEmpty(given)) PlayerPrefs.SetString(NameKey, given);
                if (!string.IsNullOrEmpty(refresh)) PlayerPrefs.SetString(WebRefreshKey, refresh);
                PlayerPrefs.Save();
                Store.Current.Identify(user);
                Changed?.Invoke();
                done?.Invoke(true, null);
            });
        }

        /// <summary>Ends a web sign-in still open: its answer, if it comes, is no longer taken.</summary>
        public static void ForgetMail() { PlayerPrefs.DeleteKey(MailKey); PlayerPrefs.Save(); _mailFor = null; _turn++; }

        static string HeldKey()
        {
            string[] held = PlayerPrefs.GetString(MailKey, "").Split('|');
            long made;
            if (held.Length != 2 || held[0].Length != 43 || !long.TryParse(held[1], out made)) return null;
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds() - made <= MailSeconds ? held[0] : null;
        }

        static string Query(string url, string name)
        {
            int q = url.IndexOf('?');
            if (q < 0) return null;
            foreach (string pair in url.Substring(q + 1).Split('&'))
                if (pair.StartsWith(name + "=", StringComparison.Ordinal)) return Uri.UnescapeDataString(pair.Substring(name.Length + 1));
            return null;
        }

        static string Sha(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static string RandomKey()
        {
            var bytes = new byte[32];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');   // 43 characters
        }

        /// <summary>Apple's user id: the "sub" of the identity token (the worker has checked Apple's signature).</summary>
        static string TokenSubject(string token)
        {
            try
            {
                string[] parts = token.Split('.');
                if (parts.Length != 3) return null;
                string mid = parts[1].Replace('-', '+').Replace('_', '/');
                mid = mid.PadRight(mid.Length + (4 - mid.Length % 4) % 4, '=');
                var claims = JsonUtility.FromJson<Claims>(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(mid)));
                return claims == null || string.IsNullOrEmpty(claims.sub) ? null : claims.sub;
            }
            catch (Exception) { return null; }
        }

        [Serializable] sealed class Claims { public string sub; }

        public static void SignOut()
        {
            ForgetMail();
            PlayerPrefs.DeleteKey(WebRefreshKey);
            PlayerPrefs.DeleteKey(UserKey);
            PlayerPrefs.DeleteKey(NameKey);
            PlayerPrefs.Save();
            Store.Current.Identify(null);
            Changed?.Invoke();
        }
    }
}
