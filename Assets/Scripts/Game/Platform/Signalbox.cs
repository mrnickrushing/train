using System;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// Google Play Games on Android: the Play Games sign-in (Play signs a returning player in by itself at launch; the
    /// Settings button asks), one saved game (the "shed") that holds the railroad's crate the way iCloud's key-value
    /// store does on iPhone (<see cref="Strongbox"/> keeps the logic), and the requests <see cref="GameCenter"/> sends
    /// to Play's leaderboards and achievements.
    /// <para>The shed is read after sign-in and every time the app comes back to the front, once the player has been
    /// looked up again (they may have switched Google accounts while away; until then nothing is read, written or
    /// posted). A write carries the whole crate and goes out only if the shed still holds what this device last saw:
    /// otherwise nothing is written and the newer crate is taken in (<see cref="Changed"/>), so Strongbox offers it.
    /// Answers carry the ticket or write number they belong to; one for a request given up on, or for the player
    /// before a switch, is dropped. Off an Android device every call does nothing. Java: Plugins/Android/SignalboxBridge.java.</para>
    /// </summary>
    public sealed class Signalbox : MonoBehaviour
    {
        const string ObjectName = "PlayGamesSignalbox", Shed = "railroad", Java = "com.rushingtech.ironhorsefrontier.SignalboxBridge";
        const float Patience = 30f, SheetPatience = 300f, TryAgain = 60f;

        static Signalbox _box;
        static string _shed;                // the shed as last read or written; null = not read for this player
        // The next crate to write (null: none), and the shed it was decided over: the write only goes over that.
        static string _queued, _queuedNote, _queuedOver;
        static string _aloftText, _aloftOver;   // the write out now (null: none)
        static string _gaveUp;              // a write given up on: if it landed after all, it is still ours
        static int _aloftNo, _writes;
        static float _aloftAt = -1, _readAt = -1, _lookedAt = -1, _lastTry = -1, _lastRead = -1;
        static string _lookTicket = "", _readTicket = "";
        static int _tickets;
        static Action<bool> _askedBy;       // the sign-in button's callback while Play's sheet is up
        static bool _readOwed;              // the last read failed: it is tried again

        public static bool Supported { get { return Application.platform == RuntimePlatform.Android; } }
        public static bool SignedIn { get; private set; }
        public static string PlayerId { get; private set; } = "";
        public static string PlayerName { get; private set; } = "";
        /// <summary>Who is signed in is being found out: nothing goes out until the answer.</summary>
        public static bool Looking { get { return _lookedAt >= 0; } }
        /// <summary>Signed in and settled: scores and achievements may go out under <see cref="PlayerId"/>.</summary>
        public static bool OnDuty { get { return SignedIn && !Looking && PlayerId.Length > 0; } }
        /// <summary>The shed has been read for this player: it can be looked at and written.</summary>
        public static bool Ready { get { return OnDuty && _shed != null; } }
        /// <summary>The shed as it is in the player's account ("" empty), null until read. Never what is still on its way.</summary>
        public static string Contents { get { return Ready ? _shed : null; } }
        /// <summary>A write is out or waiting to go.</summary>
        public static bool Writing { get { return _queued != null || (_aloftText != null && Time.unscaledTime - _aloftAt < Patience); } }

        /// <summary>Signed in or out, another player, or the shed was read and is not what it was.</summary>
        public static event Action Changed;
        /// <summary>Play confirmed a write: what is in the shed now.</summary>
        public static event Action<string> Stored;
        /// <summary>A score or achievement answered: its ticket and whether Play took it.</summary>
        public static event Action<string, bool> Tallied;

        static string Ticket() { return (++_tickets).ToString(System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>At launch: starts Play Games and finds out who is signed in.</summary>
        public static void Begin()
        {
            if (!Supported || _box != null) return;
            Build();
            Look();
        }

        static void Build()
        {
            if (_box != null) return;
            var go = new GameObject(ObjectName);
            DontDestroyOnLoad(go);
            _box = go.AddComponent<Signalbox>();
        }

        static void Look()
        {
            _lookedAt = Time.unscaledTime;
            _lookTicket = Ticket();
            if (!Call("open", ObjectName, _lookTicket)) { _lookTicket = ""; _lookedAt = -1; }
        }

        /// <summary>The Settings button: Play's own sign-in sheet.</summary>
        public static void SignIn(Action<bool> done)
        {
            if (!Supported) { if (done != null) done(false); return; }
            Build();
            Hear(false);    // an earlier button press still waiting is over
            _askedBy = done;
            _lookedAt = Time.unscaledTime;
            _lookTicket = Ticket();
            if (!Call("board", _lookTicket)) { _lookTicket = ""; _lookedAt = -1; Hear(false); }
        }

        /// <summary>The app is back in front: look up the player again (and, signed in, read the shed again).</summary>
        public static void Resume()
        {
            if (_box == null || Looking) return;
            Look();
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (Looking && now - _lookedAt > (_askedBy != null ? SheetPatience : Patience))
            {
                _lookTicket = ""; _lookedAt = -1;
                Hear(false);
                Look();
                return;
            }
            if (!OnDuty) return;
            if (_aloftText != null && now - _aloftAt > Patience) { Requeue(); _gaveUp = _aloftText; _aloftText = null; _aloftNo = 0; }   // given up on
            if (_readAt >= 0 && now - _readAt > Patience) { _readAt = -1; _readTicket = ""; }
            if ((_shed == null || _readOwed) && _readAt < 0 && _aloftText == null && now - _lastRead > TryAgain) Inspect();
            else if (_queued != null && now - _lastTry > TryAgain) Dispatch();
        }

        // The write given up on or failed goes again, unless a newer crate is already waiting.
        static void Requeue()
        {
            if (_queued == null && _aloftText != null) { _queued = _aloftText; _queuedNote = ""; _queuedOver = _aloftOver; }
        }

        static void Inspect()
        {
            if (!OnDuty || _readAt >= 0 || _aloftText != null) return;
            _readAt = _lastRead = Time.unscaledTime;
            _readTicket = Ticket();
            if (!Call("inspect", Shed, _readTicket)) { _readAt = -1; _readTicket = ""; }
        }

        /// <summary>Sends a crate to the shed (it replaces anything still waiting). False when it can't go now
        /// (not signed in, or the shed not read yet).</summary>
        public static bool Send(string crate, string note)
        {
            if (!Ready) return false;
            _queued = crate ?? "";
            _queuedNote = note ?? "";
            _queuedOver = _shed;
            Dispatch();
            return true;
        }

        static void Dispatch()
        {
            if (_queued == null || !Ready || _readAt >= 0 || _aloftText != null) return;
            _aloftText = _queued;
            _aloftOver = _queuedOver ?? _shed;
            string note = _queuedNote;
            _queued = null;
            _aloftNo = ++_writes;
            _aloftAt = _lastTry = Time.unscaledTime;
            if (!Call("store", Shed, _aloftText, _aloftOver, note, _aloftNo)) { Requeue(); _aloftText = null; _aloftNo = 0; }
        }

        static void Take(string text)
        {
            text = text ?? "";
            if (_shed == text) return;
            _shed = text;
            if (Changed != null) Changed();
        }

        // Everything known of the player's shed goes; answers still owed for it are dropped when they come.
        static void Clear()
        {
            _shed = null;
            _queued = _queuedNote = _queuedOver = null;
            _aloftText = _aloftOver = _gaveUp = null; _aloftNo = 0; _aloftAt = -1;
            _readTicket = ""; _readAt = -1; _lastRead = -1; _readOwed = false;
        }

        /// <summary>Drops a crate still waiting to go (the railroad was erased). One already out may still land.</summary>
        public static void DropWaiting() { _queued = _queuedNote = _queuedOver = null; _gaveUp = null; }

        static void Hear(bool ok)
        {
            var cb = _askedBy;
            _askedBy = null;
            if (cb != null) cb(ok);
        }

        static bool Ours(string message, ref string expected, out string rest)
        {
            message = message ?? "";
            int nl = message.IndexOf('\n');
            string tag = nl < 0 ? message : message.Substring(0, nl);
            rest = nl < 0 ? "" : message.Substring(nl + 1);
            if (expected.Length == 0 || tag != expected) return false;
            expected = "";
            return true;
        }

        static bool OurWrite(string message, out string rest)
        {
            message = message ?? "";
            int nl = message.IndexOf('\n');
            int n;
            rest = nl < 0 ? "" : message.Substring(nl + 1);
            return nl > 0 && int.TryParse(message.Substring(0, nl), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out n)
                && n > 0 && n == _aloftNo && _aloftText != null;
        }

        // ---- answers from SignalboxBridge.java ----

        void OnCrewAboard(string message)
        {
            string who;
            if (!Ours(message, ref _lookTicket, out who)) return;
            _lookedAt = -1;
            var f = who.Split('\n');
            if (f[0].Length == 0) { Ashore("no player id"); return; }
            bool other = f[0] != PlayerId, was = SignedIn;
            if (other) Clear();     // another player: nothing of the last one's shed carries over
            PlayerId = f[0];
            PlayerName = f.Length > 1 ? f[1] : "";
            SignedIn = true;
            Hear(true);
            if ((other || !was) && Changed != null) Changed();
            Inspect();
        }

        void OnCrewAshore(string message)
        {
            string why;
            if (!Ours(message, ref _lookTicket, out why)) return;
            _lookedAt = -1;
            Ashore(why);
        }

        static void Ashore(string why)
        {
            if (!string.IsNullOrEmpty(why)) Debug.Log("[Signalbox] not signed in to Play Games: " + why);
            bool was = SignedIn;
            Clear();
            SignedIn = false;
            PlayerId = PlayerName = "";
            Hear(false);
            if (was && Changed != null) Changed();
        }

        void OnShedRead(string message)
        {
            string text;
            if (!Ours(message, ref _readTicket, out text)) return;
            _readAt = -1;
            _readOwed = false;
            if (_gaveUp != null && text == _gaveUp && _shed != text)
            {
                // A write given up on landed after all: it is ours, not another device's.
                _gaveUp = null;
                _shed = text;
                if (Stored != null) Stored(text);
                if (_queued != null) _queuedOver = text;
                Dispatch();
                return;
            }
            Take(text);
            Dispatch();
        }

        void OnShedUnread(string message)
        {
            string why;
            if (!Ours(message, ref _readTicket, out why)) return;
            _readAt = -1;
            _readOwed = true;
            Debug.LogWarning("[Signalbox] saved game not read: " + why);
        }

        void OnShedStored(string message)
        {
            string text;
            if (!OurWrite(message, out text)) return;
            // A newer crate decided over the same copy as this write now goes over this write (it is ours).
            if (_queued != null && _queuedOver == _aloftOver) _queuedOver = text;
            _aloftText = null; _aloftNo = 0; _gaveUp = null;
            _shed = text;
            if (Stored != null) Stored(text);
            Dispatch();
        }

        void OnShedTaken(string message)
        {
            string text;
            if (!OurWrite(message, out text)) return;
            if (text == _aloftText || (_gaveUp != null && text == _gaveUp))
            {
                // Our own crate is there: an earlier write given up on landed after all.
                string mine = _aloftText;
                _aloftText = null; _aloftNo = 0; _gaveUp = null;
                _shed = text;
                if (Stored != null) Stored(text);
                if (mine != text && _queued == null) { _queued = mine; _queuedNote = ""; _queuedOver = text; }
                else if (_queued != null && _queuedOver != text) _queuedOver = text;
                Dispatch();
                return;
            }
            _aloftText = null; _aloftNo = 0; _gaveUp = null;
            _queued = _queuedNote = _queuedOver = null;      // another device wrote first: nothing of ours goes over it
            _shed = null;
            Take(text);                        // Strongbox offers it to the player
        }

        void OnShedNotStored(string message)
        {
            string why;
            if (!OurWrite(message, out why)) return;
            Requeue();
            _aloftText = null; _aloftNo = 0;
            Debug.LogWarning("[Signalbox] saved game not written: " + why);
        }

        void OnTally(string message)
        {
            message = message ?? "";
            int nl = message.IndexOf('\n');
            if (nl < 0) return;
            if (Tallied != null) Tallied(message.Substring(0, nl), message.Substring(nl + 1) == "1");
        }

        // ---- leaderboards and achievements ----

        public static bool PostScore(string playBoard, long score, string ticket) { return OnDuty && Call("tally", playBoard, score, ticket); }
        public static bool Unlock(string playAchievement, string ticket) { return OnDuty && Call("award", playAchievement, ticket); }
        /// <summary>Play's own leaderboard screen: one board (Play id), or all ("").</summary>
        public static void ShowBoard(string playBoard) { if (OnDuty) Call("showBoard", playBoard ?? ""); }
        public static void ShowAchievements() { if (OnDuty) Call("showAwards"); }

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool Call(string method, params object[] args)
        {
            try { using (var j = new AndroidJavaClass(Java)) j.CallStatic(method, args); return true; }
            catch (Exception e) { Debug.LogWarning("[Signalbox] " + method + ": " + e.Message); return false; }
        }
#else
        static bool Call(string method, params object[] args) { return false; }
#endif
    }
}
