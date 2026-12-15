using System.Collections.Generic;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.SocialPlatforms;

namespace Ironhorse.Game
{
    /// <summary>
    /// Game Center sign-in, achievements and leaderboards (definitions: Core/GameCenterContent). Active on
    /// iOS devices only; everywhere else every call is a no-op.
    /// On Android the same achievements and boards go to Google Play Games (ids <c>GameCenterContent.PlayIds</c>)
    /// through <see cref="Signalbox"/> once the player is signed in there: one request per achievement or board out at
    /// a time, none counted after 30 s without an answer, and what Play confirmed remembered per Play player.
    /// </summary>
    public static class GameCenter
    {
        const string ReportedKey = "gc.reported"; // achievements already accepted by Game Center
        static readonly HashSet<string> _reported = new HashSet<string>();
        static readonly Dictionary<string, long> _lastScore = new Dictionary<string, long>();
        static bool _started;

        public static bool Supported { get { return Application.platform == RuntimePlatform.IPhonePlayer; } }
        public static bool SignedIn { get { return Supported && Social.localUser.authenticated; } }
        /// <summary>Android: Google Play Games stands in for Game Center.</summary>
        public static bool OnPlay { get { return Signalbox.Supported; } }
        public static bool PlaySignedIn { get { return OnPlay && Signalbox.OnDuty; } }

        /// <summary>Signs the player in (iOS shows its own banner or sheet), then catches up on progress.</summary>
        public static void Start()
        {
            if (_started || !Supported) return;
            _started = true;
            foreach (var id in PlayerPrefs.GetString(ReportedKey, "").Split(',')) if (id.Length > 0) _reported.Add(id);
            Social.localUser.Authenticate(ok =>
            {
                // A refused or cancelled sign-in leaves the door open: the next Start (the SIGN IN row) asks again.
                if (!ok) { _started = false; Debug.Log("[GameCenter] not signed in"); return; }
#if UNITY_IOS || UNITY_STANDALONE_OSX // the GameCenter namespace only exists on Apple platforms
                UnityEngine.SocialPlatforms.GameCenter.GameCenterPlatform.ShowDefaultAchievementCompletionBanner(true);
#endif
                Sync();
            });
        }

        /// <summary>Reports newly earned achievements and improved leaderboard scores.</summary>
        public static void Sync()
        {
            if (OnPlay) { PlaySync(); return; }
            if (!SignedIn || G.Session == null) return;
            var s = G.Session.State;
            foreach (var a in GameCenterContent.Achievements)
            {
                if (_reported.Contains(a.Id) || GameCenterContent.Value(s, a.Stat) < a.Goal) continue;
                var id = a.Id;
                _reported.Add(id); // optimistic; undone below if Game Center refuses
                Social.ReportProgress(id, 100.0, ok =>
                {
                    if (ok) PlayerPrefs.SetString(ReportedKey, string.Join(",", _reported));
                    else _reported.Remove(id);
                });
            }
            foreach (var l in GameCenterContent.Leaderboards)
            {
                long v = GameCenterContent.Value(s, l.Stat);
                long last;
                // A seasonal board starts from zero each season, so remember the best report per season.
                string key = l.Seasonal ? l.Id + "@" + s.passSeason : l.Id;
                if (v <= 0 || (_lastScore.TryGetValue(key, out last) && last >= v)) continue;
                _lastScore[key] = v;
                Social.ReportScore(v, l.Id, ok => { if (!ok) _lastScore.Remove(key); });
            }
        }

        public static void ShowAchievements()
        {
            if (OnPlay) { if (PlaySignedIn) Signalbox.ShowAchievements(); else PlaySignIn(null); return; }
            if (SignedIn) Social.ShowAchievementsUI(); else Start();
        }

        public static void ShowLeaderboards()
        {
            if (OnPlay) { if (PlaySignedIn) Signalbox.ShowBoard(""); else PlaySignIn(null); return; }
            if (SignedIn) Social.ShowLeaderboardUI(); else Start();
        }

        /// <summary>Android: Play's own sign-in sheet; afterwards whatever is owed is posted.</summary>
        public static void PlaySignIn(System.Action<bool> done)
        {
            Signalbox.SignIn(ok => { if (ok) _playNext = 0; if (done != null) done(ok); });
        }

        // ---- Google Play Games (Android) ----

        sealed class Request { public string What; public float At; public System.Action<bool> Answer; }
        static readonly Dictionary<string, Request> _out = new Dictionary<string, Request>();
        static int _requestNo;
        static bool _hooked;
        static float _playNext;
        static string _playPlayer;                  // the player _playReported and _playScores belong to
        static HashSet<string> _playReported;
        static readonly Dictionary<string, long> _playScores = new Dictionary<string, long>();

        static string PlayReportedKey(string player)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var h = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(player ?? ""));
                return ReportedKey + ".gpg." + System.BitConverter.ToString(h, 0, 8).Replace("-", "").ToLowerInvariant();
            }
        }

        static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            Signalbox.Tallied += (ticket, ok) =>
            {
                Request r;
                if (!_out.TryGetValue(ticket, out r)) return;   // given up on, or for a player who has gone
                _out.Remove(ticket);
                r.Answer(ok);
            };
            Signalbox.Changed += () => _playNext = 0;
        }

        static void Recall()
        {
            var all = new List<Request>(_out.Values);
            _out.Clear();
            foreach (var r in all) r.Answer(false);
        }

        static bool Ask(string what, System.Action<bool> answer, System.Func<string, bool> send)
        {
            foreach (var r in _out.Values) if (r.What == what) return false;
            string ticket = "gc" + (++_requestNo).ToString(System.Globalization.CultureInfo.InvariantCulture);
            _out[ticket] = new Request { What = what, At = Time.unscaledTime, Answer = answer };
            if (send(ticket)) return true;
            _out.Remove(ticket);
            return false;
        }

        static void PlaySync()
        {
            Hook();
            List<string> stale = null;
            foreach (var kv in _out) if (Time.unscaledTime - kv.Value.At > 30f) (stale ?? (stale = new List<string>())).Add(kv.Key);
            if (stale != null) foreach (var t in stale) { var r = _out[t]; _out.Remove(t); r.Answer(false); }
            if (!PlaySignedIn || G.Session == null || Time.unscaledTime < _playNext) return;
            _playNext = Time.unscaledTime + 20f;
            string player = Signalbox.PlayerId;
            if (player != _playPlayer) { Recall(); _playPlayer = player; _playReported = null; _playScores.Clear(); }
            var s = G.Session.State;
            string key = PlayReportedKey(player);
            if (_playReported == null) _playReported = new HashSet<string>(PlayerPrefs.GetString(key, "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
            var reported = _playReported;
            foreach (var a in GameCenterContent.Achievements)
            {
                string playId;
                if (reported.Contains(a.Id) || GameCenterContent.Value(s, a.Stat) < a.Goal || !GameCenterContent.PlayIds.TryGetValue(a.Id, out playId)) continue;
                string id = a.Id;
                reported.Add(id);   // on its way; forgotten again if Play refuses it
                if (!Ask("ach:" + id, ok =>
                {
                    if (!ok) { reported.Remove(id); return; }
                    // Only what Play confirmed is written down, under the player it was sent for.
                    var kept = new HashSet<string>(PlayerPrefs.GetString(key, "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
                    if (kept.Add(id)) { PlayerPrefs.SetString(key, string.Join(",", kept)); PlayerPrefs.Save(); }
                }, t => Signalbox.Unlock(playId, t))) reported.Remove(id);
            }
            var scores = _playScores;
            foreach (var l in GameCenterContent.Leaderboards)
            {
                long v = GameCenterContent.Value(s, l.Stat);
                long last;
                string playId;
                string mark = l.Seasonal ? l.Id + "@" + s.passSeason : l.Id;
                if (v <= 0 || (scores.TryGetValue(mark, out last) && last >= v) || !GameCenterContent.PlayIds.TryGetValue(l.Id, out playId)) continue;
                scores[mark] = v;
                if (!Ask("lb:" + l.Id, ok => { long now; if (!ok && scores.TryGetValue(mark, out now) && now == v) scores.Remove(mark); },
                    t => Signalbox.PostScore(playId, v, t))) scores.Remove(mark);
            }
        }

        /// <summary>Delete account and data: this device forgets what it reported to Play Games for this player.</summary>
        public static void ForgetPlay()
        {
            if (OnPlay && Signalbox.PlayerId.Length > 0) PlayerPrefs.DeleteKey(PlayReportedKey(Signalbox.PlayerId));
            Recall();
            _playReported = null; _playScores.Clear(); _playPlayer = null;
        }

        /// <summary>One row of a leaderboard: rank, player name, score; Me marks the local player.</summary>
        public struct Row { public int Rank; public string Name; public long Score; public bool Me; }

        /// <summary>The top of the Season Pass leaderboard for this season and the player's own row (null when
        /// Game Center isn't available or the player hasn't scored yet). Calls back on the main thread.</summary>
        public static void LoadSeason(int top, System.Action<List<Row>, Row?> done)
        {
            if (!SignedIn) { done(null, null); return; }
            var board = Social.CreateLeaderboard();
            board.id = GameCenterContent.SeasonBoard;
            board.timeScope = TimeScope.AllTime; // a recurring board only holds the current occurrence
            board.range = new Range(1, top);
            board.LoadScores(ok =>
            {
                if (!ok || board.scores == null) { done(null, null); return; }
                var ids = new List<string>();
                foreach (var sc in board.scores) ids.Add(sc.userID);
                Social.LoadUsers(ids.ToArray(), users =>
                {
                    var names = new Dictionary<string, string>();
                    if (users != null) foreach (var u in users) names[u.id] = u.userName;
                    var rows = new List<Row>();
                    string me = Social.localUser.id;
                    foreach (var sc in board.scores)
                    {
                        string n;
                        rows.Add(new Row { Rank = sc.rank, Name = names.TryGetValue(sc.userID, out n) ? n : "Railroader", Score = sc.value, Me = sc.userID == me });
                    }
                    Row? mine = null;
                    var ls = board.localUserScore;
                    if (ls != null && ls.rank > 0) mine = new Row { Rank = ls.rank, Name = Social.localUser.userName, Score = ls.value, Me = true };
                    done(rows, mine);
                });
            });
        }

        public static void ShowSeasonBoard()
        {
            if (OnPlay)
            {
                string playId;
                if (!PlaySignedIn) PlaySignIn(null);
                else if (GameCenterContent.PlayIds.TryGetValue(GameCenterContent.SeasonBoard, out playId)) Signalbox.ShowBoard(playId);
                return;
            }
            if (!SignedIn) { Start(); return; }
#if UNITY_IOS || UNITY_STANDALONE_OSX
            UnityEngine.SocialPlatforms.GameCenter.GameCenterPlatform.ShowLeaderboardUI(GameCenterContent.SeasonBoard, TimeScope.AllTime);
#endif
        }
    }
}
