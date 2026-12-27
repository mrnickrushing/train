using System;
using System.Collections;
using System.Linq;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Ironhorse.Game
{
    /// <summary>
    /// The telegraph line to the story leaderboard (Tools/ridership, /v1/race): asks the server for the time at launch and on
    /// every return (the story calendar goes by it, GameSession.StoryNow), files the round's renown, brings the board back
    /// and asks for the place in rounds that ended. What is sent: a random key made for the board, a made-up name (three
    /// numbers, RaceNames), the round and the score. Without a connection the game plays on against its own lines.
    /// Off in the Editor, where the clock is moved about by hand, unless <see cref="InEditor"/> is set (test boards).
    /// </summary>
    public static class RaceWire
    {
        public static bool InEditor;
        const float Patience = 8f, FileEvery = 45f, ReadEvery = 600f;
        const string LeaveKey = "ih_race_leave";

        static GameSession _session;
        static Driver _driver;
        static bool _busy;

        static bool On { get { return _session != null && (!Application.isEditor || InEditor); } }

        [Serializable] sealed class Filing { public string key; public int run; public int round; public int score; public string name; public int test; }
        [Serializable] sealed class Leaving { public string key; }
#pragma warning disable 0649
        [Serializable] sealed class Line { public string name; public int score; public bool me; }
        [Serializable] sealed class Board { public double now; public bool open; public Line[] rows; }
        [Serializable] sealed class Outcome { public double now; public bool done; public int place; public int score; public int of; }
#pragma warning restore 0649

        /// <summary>Called by GameRoot before the session's first tick.</summary>
        public static void Attach(GameSession session)
        {
            _session = session;
            if (_driver == null)
            {
                var go = new GameObject("Race Wire");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _driver = go.AddComponent<Driver>();
            }
            _driver.Ask();
        }

        /// <summary>The ranking is on screen: fetch it if the last one is a few seconds old.</summary>
        public static void Look() { if (On && _driver != null) _driver.Hurry(10f); }

        /// <summary>A new name goes out in a moment (several taps count as one).</summary>
        public static void Rename() { _session.NewRaceName(); if (_driver != null) _driver.Soon(); }

        /// <summary>The Settings switch.</summary>
        public static void SetOnline(bool on)
        {
            if (_session == null) return;
            if (!on) Leave(_session.State);
            _session.SetRaceOnline(on);
            if (on && _driver != null) _driver.Hurry(0);
        }

        /// <summary>Takes a railroad off the boards (switched off, or being erased). Owed until the server has done it.</summary>
        public static void Leave(GameState state)
        {
            if (state == null || string.IsNullOrEmpty(state.raceKey)) return;
            string owed = PlayerPrefs.GetString(LeaveKey, "");
            PlayerPrefs.SetString(LeaveKey, owed.Length > 0 ? owed + "\n" + state.raceKey : state.raceKey);
            PlayerPrefs.Save();
            if (_driver != null) _driver.StartCoroutine(SendLeaving());
        }

        static IEnumerator SendLeaving()
        {
            while (_busy) yield return null; // a score still on its way would put the line back
            foreach (string key in Owed())
                using (var req = Ridership.Post("/v1/race/leave", JsonUtility.ToJson(new Leaving { key = key })))
                {
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success && req.responseCode != 400) continue;
                    PlayerPrefs.SetString(LeaveKey, string.Join("\n", Owed().Where(k => k != key)));
                    PlayerPrefs.Save();
                }
        }

        static string[] Owed() { return PlayerPrefs.GetString(LeaveKey, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries); }

        static T Read<T>(UnityWebRequest req) where T : class
        {
            if (req.result != UnityWebRequest.Result.Success || req.responseCode != 200) return null;
            try { return JsonUtility.FromJson<T>(req.downloadHandler.text); } catch (Exception) { return null; }
        }

        /// <summary>One exchange with the server: the score out, the time and the board back, then any place still owed.</summary>
        static IEnumerator Exchange()
        {
            if (_busy) yield break;
            _busy = true;
            var s = _session;
            var story = s.State.story;
            int run = story.run, round = story.round, score = story.roundRenown, test = Ridership.TestCopy ? 1 : 0;
            bool racing = s.RaceOnline;
            var ask = racing
                ? Ridership.Post("/v1/race", JsonUtility.ToJson(new Filing { key = s.RaceKey, run = run, round = round, score = score, name = s.State.raceName, test = test }))
                : UnityWebRequest.Get(Ridership.Endpoint + "/v1/now");
            using (ask)
            {
                ask.timeout = 20;
                var asked = DateTime.UtcNow;
                yield return ask.SendWebRequest();
                var board = Read<Board>(ask);
                if (s != _session) { _busy = false; yield break; } // another railroad took over meanwhile
                // An answer read long after it was sent (the app slept in between) tells the wrong time: ask again instead.
                if (board != null && Math.Abs((DateTime.UtcNow - asked).TotalSeconds) > 40) board = null;
                if (board != null && board.now > 1e9)
                {
                    s.ServerTime(board.now);
                    if (racing && board.open && board.rows != null)
                    {
                        _driver.Filed = score;
                        s.RaceBoard(run, round, board.rows.Select(r => new RaceRow { Name = RaceNames.Spell(r.name), Score = r.score, Me = r.me }));
                    }
                }
                else s.AwaitingServerTime = false;
            }
            foreach (var due in s.State.raceDue.ToList())
            {
                using (var req = Ridership.Post("/v1/race/result", JsonUtility.ToJson(new Filing { key = s.RaceKey, run = due.run, round = due.round, test = test })))
                {
                    yield return req.SendWebRequest();
                    var o = Read<Outcome>(req);
                    if (s != _session) break;
                    if (o != null && o.done) s.RaceResult(due.run, due.round, o.place, o.score, o.of);
                }
            }
            _busy = false;
            if (Owed().Length > 0) _driver.StartCoroutine(SendLeaving());
        }

        [DefaultExecutionOrder(-500)] // before GameRoot ticks the session
        sealed class Driver : MonoBehaviour
        {
            public int Filed = -1;
            float _next, _since = 999, _patience;
            double _drift = double.NaN; // the phone's clock against the time since launch: it moves only when the clock is set

            /// <summary>The clock may have been touched: hold the calendar until the server answers, for a few seconds at most.</summary>
            public void Ask()
            {
                if (!On) return;
                _session.AwaitingServerTime = true;
                _patience = Patience;
                _next = 0;
            }

            public void Hurry(float notWithin) { if (_since >= notWithin) _next = 0; }

            public void Soon() { _next = 2; }

            void Start() { StartCoroutine(SendLeaving()); }

            void Update()
            {
                if (!On) return;
                double drift = _session.Now - Time.realtimeSinceStartupAsDouble;
                if (Math.Abs(drift - _drift) > 30) Ask();
                _drift = drift;
                float dt = Time.unscaledDeltaTime;
                if (_patience > 0 && (_patience -= dt) <= 0) _session.AwaitingServerTime = false;
                _since += dt;
                _next -= dt;
                var x = _session.State.story;
                bool news = _session.RaceOnline && x.roundRenown > 0 && (x.roundRenown != Filed || !_session.RaceBoardIn);
                // The last minutes of a round count: file those within seconds.
                float wait = _session.State.raceDue.Count > 0 ? FileEvery : news ? (_session.StoryRoundEndsIn < 180 ? 8f : FileEvery) : ReadEvery;
                if (_busy || (_next > 0 && _since < wait)) return;
                _since = 0;
                _next = ReadEvery;
                StartCoroutine(Exchange());
            }

            void OnApplicationPause(bool paused)
            {
                if (!On) return;
                if (!paused) Ask();
                else if (!_busy && _session.RaceOnline && _session.State.story.roundRenown > Filed) StartCoroutine(Exchange());
            }
        }
    }
}
