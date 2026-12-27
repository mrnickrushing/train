using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    /// <summary>One line on the story leaderboard.</summary>
    public sealed class RaceRow
    {
        public string Name;
        public int Score;
        public bool Me;
        /// <summary>Run by the game: fills a board that has few players on it yet.</summary>
        public bool Game;
    }

    /// <summary>A round that ended with the player on the online board: its place is still to be asked for.</summary>
    [Serializable]
    public class RaceDue
    {
        public int run;
        public int round;
        public int renown;
        /// <summary>The place last seen before the round ended.</summary>
        public int place;
    }

    /// <summary>Railroad names on the online board. A name is three numbers that pick words from these lists, so nothing a player
    /// typed is ever sent or shown. The server takes 0-99 for each; only ever add words at the end.</summary>
    public static class RaceNames
    {
        static readonly string[] First =
        {
            "Copper", "Silver", "Golden", "Iron", "Red", "Blue", "Green", "White", "Amber", "Crystal", "Eagle", "Falcon", "Buffalo", "Elk",
            "Bear", "Wolf", "Mustang", "Coyote", "Cedar", "Willow", "Aspen", "Juniper", "Cottonwood", "Prairie", "Thunder", "Summit",
            "Granite", "Sunset", "Northern", "Western", "Lucky", "Old",
        };
        static readonly string[] Second =
        {
            "Ridge", "Canyon", "Creek", "River", "Valley", "Mesa", "Pass", "Peak", "Hollow", "Falls", "Springs", "Lake", "Bluff", "Fork",
            "Crossing", "Bend", "Meadow", "Gap", "Butte", "Flats", "Point", "Junction", "Grove", "Hills",
        };
        static readonly string[] Third = { "Railroad", "Railway", "Line", "Lines", "Express", "& Pacific", "Central", "Short Line" };

        public static string Draw(Random rng) { return rng.Next(First.Length) + "-" + rng.Next(Second.Length) + "-" + rng.Next(Third.Length); }

        public static string Spell(string name)
        {
            var n = new int[3];
            var parts = (name ?? "").Split('-');
            for (int i = 0; i < 3; i++) if (i < parts.Length) int.TryParse(parts[i], out n[i]);
            return Word(First, n[0]) + " " + Word(Second, n[1]) + " " + Word(Third, n[2]);
        }

        static string Word(string[] from, int i) { return from[(i & 0x7fff) % from.Length]; }
    }

    // The story leaderboard across players (Tools/ridership, /v1/race; sent by Platform/RaceWire). The server keeps the round's time
    // and the boards; this decides what is filed, what the board shows and what a finished round pays.
    public sealed partial class GameSession
    {
        /// <summary>Lines on a board before the game stops filling it with its own.</summary>
        public const int RaceFill = 9;

        List<RaceRow> _raceOthers = new List<RaceRow>();
        int _raceRun = -1, _raceRound = -1, _raceBest;

        void RepairRace()
        {
            if (State.raceDue == null) State.raceDue = new List<RaceDue>();
            if (State.raceKey == null) State.raceKey = "";
            if (string.IsNullOrEmpty(State.raceName)) State.raceName = RaceNames.Draw(new Random());
        }

        public bool RaceOnline { get { return StoryActive && State.settings.onlineRace; } }
        /// <summary>The board of the round being played has come in from the server.</summary>
        public bool RaceBoardIn { get { return RaceOnline && _raceRun == State.story.run && _raceRound == State.story.round; } }

        /// <summary>The railroad's key to its own line on the board, made the first time it is needed.</summary>
        public string RaceKey
        {
            get
            {
                if (State.raceKey.Length == 0)
                    using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
                    {
                        var b = new byte[32];
                        rng.GetBytes(b);
                        State.raceKey = Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
                    }
                return State.raceKey;
            }
        }

        /// <summary>The server's answer for a round: everyone on the player's board.</summary>
        public void RaceBoard(int run, int round, IEnumerable<RaceRow> rows)
        {
            if (!RaceOnline || run != State.story.run || round != State.story.round) return;
            var all = rows.ToList();
            var me = all.FirstOrDefault(r => r.Me);
            _raceOthers = all.Where(r => !r.Me).ToList();
            _raceRun = run; _raceRound = round;
            _raceBest = me != null ? me.Score : 0;
            if (me != null) { State.story.filed = true; State.story.seen = Math.Max(StoryPlaceNow, all.IndexOf(me) + 1); } // a tie goes the server's way
            RaiseChanged();
        }

        /// <summary>The final place of a finished round. place 0: the server has no line for it, so it is judged against the game's own.</summary>
        public void RaceResult(int run, int round, int place, int score, int of)
        {
            var due = State.raceDue.FirstOrDefault(d => d.run == run && d.round == round);
            if (due == null) return;
            State.raceDue.Remove(due);
            bool counted = place > 0;
            if (!counted) { place = 1; of = 1; score = due.renown; }
            var fill = Fillers(round, of);
            place += fill.Count(r => Stories.RivalFinal(r, round) > score);
            if (!counted) place = Math.Max(place, due.place);
            string line = PayRound(place, Math.Max(place, of + fill.Count));
            State.story.report = State.story.report.Length > 0 ? State.story.report + "\n" + line : "Leaderboard results\n" + Stories.At(run).Name + "\n" + line;
            RaiseChanged();
        }

        /// <summary>The Settings switch. Off: the board is the game's own again, and rounds still being counted are settled against it.</summary>
        public void SetRaceOnline(bool on)
        {
            State.settings.onlineRace = on;
            if (!on)
            {
                State.story.filed = false;
                State.raceKey = "";
                foreach (var d in State.raceDue.ToList()) RaceResult(d.run, d.round, 0, 0, 0);
            }
            RaiseChanged();
        }

        public void NewRaceName() { State.raceName = RaceNames.Draw(new Random()); RaiseChanged(); }

        /// <summary>The game's own lines that fill a board with this many players: the slowest first, so real railroads get to lead.</summary>
        static List<int> Fillers(int round, int players)
        {
            return Enumerable.Range(0, Stories.Rivals.Length).OrderBy(i => Stories.RivalFinal(i, round)).Take(Math.Max(0, RaceFill - players)).ToList();
        }

        string PayRound(int place, int of)
        {
            return "Finished " + Ordinal(place) + " of " + of + ": " + Apply(Stories.RankReward(place));
        }

        /// <summary>The board as it stands, best first.</summary>
        public List<RaceRow> RaceRows()
        {
            var rows = RaceBoardIn ? new List<RaceRow>(_raceOthers) : new List<RaceRow>();
            var game = Fillers(State.story.round, rows.Count + 1);
            rows.AddRange(game.Select(i => new RaceRow { Name = Stories.Rivals[i].Name, Score = RivalRenown(i, StoryRoundShare), Game = true }));
            rows.Add(new RaceRow
            {
                Me = true, Score = Math.Max(State.story.roundRenown, RaceBoardIn ? _raceBest : 0),
                Name = State.settings.onlineRace ? RaceNames.Spell(State.raceName) : State.townName + " Railroad",
            });
            return rows.OrderByDescending(r => r.Score).ThenByDescending(r => r.Me).ToList();
        }

        public int StoryPlaceNow { get { return RaceRows().FindIndex(r => r.Me) + 1; } }
    }
}
