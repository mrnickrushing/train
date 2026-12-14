using System;
using System.Collections;
using System.Security.Cryptography;
using System.Text;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Ironhorse.Game
{
    /// <summary>
    /// Sends the anonymous play statistics kept by <see cref="RidershipLog"/> to the `ironhorse-stats` Worker
    /// (Tools/ridership; `report.py` reads them). The player is a hash of a random id made on this device:
    /// no name, account, advertising id or IP address. Off in the Editor (set <see cref="SendFromEditor"/> to
    /// try it; those rows are marked test, like TestFlight and development copies), and off when the player
    /// turns "Share play statistics" off in Settings. "Delete account and data" removes what was sent (<see cref="Forget"/>).
    /// </summary>
    public static class Ridership
    {
        public const string Endpoint = "https://ironhorse-stats.mrnickrushing.workers.dev";
        const float SendEvery = 120f;
        const string IdKey = "ih_ridership_id", QueueKey = "ih_ridership_queue", ForgetKey = "ih_ridership_forget";

        public static bool SendFromEditor;

        static readonly RidershipLog Log = new RidershipLog();
        static GameSession _session;
        static Driver _driver;
        static string _player;
        static bool _sending;

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern bool IHIsTestFlight();
        static bool TestCopy { get { try { return Debug.isDebugBuild || IHIsTestFlight(); } catch (Exception) { return Debug.isDebugBuild; } } }
#else
        static bool TestCopy { get { return Application.isEditor || Debug.isDebugBuild; } }
#endif

        static bool Allowed { get { return (!Application.isEditor || SendFromEditor) && _session != null && _session.State.settings.shareStats; } }
        static double Now { get { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0; } }
        static int Level { get { return _session != null ? _session.State.level : 0; } }

        /// <summary>Called by GameRoot once the session exists (again after a charter rebuilds the world).</summary>
        public static void Attach(GameSession session, bool freshRailroad)
        {
            if (_session != null)
            {
                _session.LeveledUp -= OnLevel;
                _session.GoalClaimed -= OnGoal;
                _session.PurchaseGranted -= OnPurchase;
                _session.AdRewarded -= OnAdvert;
            }
            _session = session;
            session.LeveledUp += OnLevel;
            session.GoalClaimed += OnGoal;
            session.PurchaseGranted += OnPurchase;
            session.AdRewarded += OnAdvert;
            _guideDone = session.State.settings.tutorialDone;
            _territory = session.State.territory;

            if (_driver == null)
            {
                var go = new GameObject("Ridership");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _driver = go.AddComponent<Driver>();
                Log.LoadQueue(PlayerPrefs.GetString(QueueKey, ""), JsonUtility.FromJson);
            }
            if (Allowed && !Log.Started) Log.Launch(Now, Level, freshRailroad);
        }

        static void OnLevel(int level) { Note("level.up", null, level); }
        static void OnGoal(string id) { Note("goal.done", id); }
        static void OnPurchase(string productId) { Note("purchase", productId); }
        static void OnAdvert(AdReward r) { Note("advert", r.ToString()); }

        static void Note(string name, string detail = null, int level = -1)
        {
            if (!Allowed) return;
            if (!Log.Started) Log.Launch(Now, Level, false);
            Log.Add(name, Now, level >= 0 ? level : Level, detail);
        }

        /// <summary>The Settings switch.</summary>
        public static void SetSharing(bool on)
        {
            if (_session == null) return;
            _session.State.settings.shareStats = on;
            if (on) { Log.Launch(Now, Level, false); SendSoon(); }
            else { Log.Stop(); Keep(); }
        }

        /// <summary>Sends what's waiting within a second or two.</summary>
        public static void SendSoon() { if (_driver != null) _driver.SendTimer = 1f; }

        /// <summary>"Delete account and data": asks the server to delete what this device sent, then starts a new id.</summary>
        public static void Forget()
        {
            Log.Stop();
            string old = PlayerPrefs.GetString(IdKey, "");
            if (old.Length > 0) PlayerPrefs.SetString(ForgetKey, Hash(old)); // retried on later launches until it goes through
            PlayerPrefs.DeleteKey(IdKey);
            PlayerPrefs.DeleteKey(QueueKey);
            PlayerPrefs.Save();
            _player = null;
            if (_driver != null) _driver.StartCoroutine(SendForget());
        }

        /// <summary>"Delete account and data" for a player signed in with Apple: the server uses Apple's one-time
        /// authorization code to take the game off their Apple ID. after(true) when Apple confirmed it.</summary>
        public static void EndAppleSignIn(string authorization, Action<bool> after)
        {
            if (_driver == null || string.IsNullOrEmpty(authorization)) { after(false); return; }
            _driver.StartCoroutine(SendAppleSignout(authorization, after));
        }

        [Serializable] sealed class SignoutBody { public string authorization; }
        [Serializable] sealed class MailBody { public string key; }
        [Serializable] sealed class Mail { public string token; public string given; public string refresh; }
        [Serializable] sealed class WebSignoutBody { public string refresh; }

        /// <summary>"Delete account and data" for a player who signed in with Apple on Android: the worker ends the
        /// sign-in with the refresh token Apple gave for the web sign-in. after(true) when Apple confirmed it.</summary>
        public static void EndAppleWebSignIn(string refresh, Action<bool> after)
        {
            if (string.IsNullOrEmpty(refresh)) { after(false); return; }
            // Owed until Apple confirms: offline, or the game closed first, it is sent again at the next launch. Each
            // owed one is kept (a line each), so deleting twice before the first goes through loses neither.
            string owed = PlayerPrefs.GetString(WebRevokeKey, "");
            if (("\n" + owed + "\n").IndexOf("\n" + refresh + "\n", StringComparison.Ordinal) < 0)
                PlayerPrefs.SetString(WebRevokeKey, owed.Length > 0 ? owed + "\n" + refresh : refresh);
            PlayerPrefs.Save();
            if (_driver == null) { after(false); return; }
            _driver.StartCoroutine(SendWebSignout(after));
        }

        const string WebRevokeKey = "ih_apple_web_revoke";

        static bool _revoking;

        static IEnumerator SendWebSignout(Action<bool> after)
        {
            if (_revoking) { after?.Invoke(false); yield break; }     // the run under way sends every owed one
            _revoking = true;
            bool all = true;
            foreach (string refresh in PlayerPrefs.GetString(WebRevokeKey, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                using (var req = Post("/v1/apple-signout", JsonUtility.ToJson(new WebSignoutBody { refresh = refresh })))
                {
                    yield return req.SendWebRequest();
                    bool ended = req.result == UnityWebRequest.Result.Success && req.responseCode == 200;
                    // 400 is a token Apple's side can't use: retrying it forever would do nothing.
                    if (ended || req.responseCode == 400)
                    {
                        var left = new System.Collections.Generic.List<string>(PlayerPrefs.GetString(WebRevokeKey, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
                        left.Remove(refresh);
                        if (left.Count > 0) PlayerPrefs.SetString(WebRevokeKey, string.Join("\n", left)); else PlayerPrefs.DeleteKey(WebRevokeKey);
                        PlayerPrefs.Save();
                    }
                    all &= ended;
                }
            }
            _revoking = false;
            after?.Invoke(all && PlayerPrefs.GetString(WebRevokeKey, "").Length == 0);
        }

        /// <summary>Sign in with Apple on Android: takes Apple's answer from the worker with the key only this phone
        /// holds. done(identity token, first name, refresh token); token "" when nothing is waiting, null when the
        /// server couldn't be asked (then the answer may still be there).</summary>
        public static void PickUpAppleMail(string key, Action<string, string, string> done)
        {
            if (_driver == null) { done(null, null, null); return; }
            _driver.StartCoroutine(SendPickUp(key, done));
        }

        static IEnumerator SendPickUp(string key, Action<string, string, string> done)
        {
            using (var req = Post("/v1/apple-mail/pickup", JsonUtility.ToJson(new MailBody { key = key })))
            {
                yield return req.SendWebRequest();
                Mail mail = null;
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                    try { mail = JsonUtility.FromJson<Mail>(req.downloadHandler.text); } catch (Exception) { mail = null; }
                if (req.responseCode == 404) done("", null, null);
                else if (mail == null || string.IsNullOrEmpty(mail.token)) done(null, null, null);
                else done(mail.token, mail.given, mail.refresh);
            }
        }

        static IEnumerator SendAppleSignout(string authorization, Action<bool> after)
        {
            using (var req = Post("/v1/apple-signout", JsonUtility.ToJson(new SignoutBody { authorization = authorization })))
            {
                yield return req.SendWebRequest();
                after(req.result == UnityWebRequest.Result.Success && req.responseCode == 200);
            }
        }

        static string Player
        {
            get
            {
                if (_player != null) return _player;
                string id = PlayerPrefs.GetString(IdKey, "");
                if (id.Length == 0) { id = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString(IdKey, id); PlayerPrefs.Save(); }
                return _player = Hash(id);
            }
        }

        static string Hash(string id)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes("ironhorse-frontier:" + id));
                var sb = new StringBuilder(64);
                foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        static void Keep()
        {
            PlayerPrefs.SetString(QueueKey, Log.Queue.Count > 0 ? Log.SaveQueue(o => JsonUtility.ToJson(o)) : "");
            PlayerPrefs.Save();
        }

        static UnityWebRequest Post(string path, string json)
        {
            var req = new UnityWebRequest(Endpoint + path, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 20,
            };
            req.SetRequestHeader("Content-Type", "application/json");
            return req;
        }

        static IEnumerator Send()
        {
            if (_sending || !Allowed) yield break;
            Log.Checkpoint(Now, Level);
            Keep();
            var batch = Log.NextBatch();
            if (batch.Count == 0) yield break;
            _sending = true;
            string os = Application.platform == RuntimePlatform.Android ? "android" : "ios";
            using (var req = Post("/v1/plays", RidershipLog.BatchJson(Player, os, Application.version, TestCopy, batch)))
            {
                yield return req.SendWebRequest();
                // 400 means the server refused the batch as malformed: drop it rather than retry it forever.
                if (req.result == UnityWebRequest.Result.Success || req.responseCode == 400)
                {
                    Log.Sent(batch.Count);
                    Keep();
                }
            }
            _sending = false;
        }

        static IEnumerator SendForget()
        {
            string hash = PlayerPrefs.GetString(ForgetKey, "");
            if (hash.Length == 0) yield break;
            using (var req = Post("/v1/forget", "{\"player\":\"" + hash + "\"}"))
            {
                yield return req.SendWebRequest();
                // Only the deletion this request was for is ticked off: a newer one asked meanwhile stays owed.
                if (req.result == UnityWebRequest.Result.Success && PlayerPrefs.GetString(ForgetKey, "") == hash) { PlayerPrefs.DeleteKey(ForgetKey); PlayerPrefs.Save(); }
            }
        }

        static bool _guideDone;
        static int _territory;

        /// <summary>Things the game doesn't raise an event for: the end of the first-launch guide and a new territory.</summary>
        static void Watch()
        {
            if (_session == null) return;
            var st = _session.State;
            if (!_guideDone && st.settings.tutorialDone)
            {
                _guideDone = true;
                var goal = _session.CurrentGoal;
                bool skipped = goal != null && Array.IndexOf(new[] { "g1", "g2", "g3", "g4", "g5" }, goal.Id) >= 0;
                Note("guide.done", skipped ? "skipped:" + goal.Id : "finished");
            }
            if (st.territory != _territory)
            {
                _territory = st.territory;
                Note("charter", "territory" + st.territory);
            }
        }

        sealed class Driver : MonoBehaviour
        {
            public float SendTimer = 15f;
            float _watchTimer = 1f;

            void Start() { StartCoroutine(SendForget()); StartCoroutine(SendWebSignout(null)); }

            void Update()
            {
                _watchTimer -= Time.unscaledDeltaTime;
                if (_watchTimer <= 0) { _watchTimer = 1f; Watch(); }
                SendTimer -= Time.unscaledDeltaTime;
                if (SendTimer <= 0) { SendTimer = SendEvery; StartCoroutine(Send()); }
            }

            void OnApplicationPause(bool paused)
            {
                if (!Allowed) return;
                if (paused) { Log.Pause(Now, Level); Keep(); StartCoroutine(Send()); }
                else { Log.Resume(Now, Level); SendTimer = Mathf.Min(SendTimer, 15f); }
            }

            void OnApplicationQuit()
            {
                if (Allowed) { Log.Pause(Now, Level); Keep(); }
            }
        }
    }
}
