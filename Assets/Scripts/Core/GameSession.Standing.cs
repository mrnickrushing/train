using System;
using System.Linq;

namespace Ironhorse.Core
{
    /// <summary>The Six O'Clock Special, the empire score and its titles, feats of the line (content in <see cref="Standing"/>).</summary>
    public sealed partial class GameSession
    {
        // ---------------------------------------------------------------- the Special

        bool _specialOn;
        double LocalSecond { get { double l = Now + UtcOffsetSeconds; return l - Math.Floor(l / 86400.0) * 86400.0; } }

        /// <summary>The outpost the day's Special runs from (they take turns by the day), or null before it opens.</summary>
        public DestinationDef SpecialToday
        {
            get
            {
                if (State.level < Standing.SpecialLevel || !PastTutorial) return null;
                var outs = GameDatabase.Destinations.Where(d => !d.IsTown && IsDestinationUnlocked(d)).ToList();
                return outs.Count == 0 ? null : outs[(LocalDay % outs.Count + outs.Count) % outs.Count];
            }
        }

        /// <summary>Seconds until today's Special starts (0 or less once it has).</summary>
        public double SpecialStartsIn { get { return Standing.SpecialHour * 3600 - LocalSecond; } }
        /// <summary>Seconds of today's Special left (0 outside it).</summary>
        public double SpecialLeft
        {
            get { double left = (Standing.SpecialHour + Standing.SpecialHours) * 3600 - LocalSecond; return SpecialStartsIn <= 0 && left > 0 ? left : 0; }
        }
        public bool SpecialAt(string destinationId) { var d = SpecialLeft > 0 ? SpecialToday : null; return d != null && d.Id == destinationId; }

        // ---------------------------------------------------------------- empire score

        public int EmpireScore
        {
            get
            {
                var s = State;
                int v = s.level * 100 + s.trains.Count * 150 + s.buildings.Count * 40 + s.stats.contractsCompleted * 10
                        + s.chaptersClaimed.Count * 250 + s.curios.Count * 30 + s.featsClaimed.Count * 200 + (s.territory - 1) * 2000
                        + Math.Min(5000, s.stats.coinsEarned / 200);
                if (v > s.empireBest) s.empireBest = v;
                return s.empireBest;
            }
        }

        public string EmpireTitle { get { int v = EmpireScore; return Standing.Titles.Last(t => v >= t.At).Name; } }
        /// <summary>The next title and the score it takes, or (0, null) at the top.</summary>
        public (int At, string Name) NextTitle { get { int v = EmpireScore; return Standing.Titles.FirstOrDefault(t => t.At > v); } }

        // ---------------------------------------------------------------- feats

        public int FeatValue(FeatDef f)
        {
            var st = State.stats;
            switch (f.Stat)
            {
                case "riskyClean": return st.riskyClean;
                case "rushOrders": return st.rushOrders;
                case "telegrams": return st.telegrams;
                case "specials": return st.specials;
                case "boomRuns": return st.boomRuns;
                case "setRuns": return st.setRuns;
                case "expressRuns": return st.expressRuns;
                default: return 0;
            }
        }

        public bool FeatClaimed(FeatDef f) { return State.featsClaimed.Contains(f.Id); }
        public int FeatsReady { get { return Standing.Feats.Count(f => !FeatClaimed(f) && FeatValue(f) >= f.Goal); } }

        public ActionResult ClaimFeat(string id)
        {
            var f = Standing.Feats.FirstOrDefault(x => x.Id == id);
            if (f == null || FeatClaimed(f)) return ActionResult.Fail("Nothing to claim");
            if (FeatValue(f) < f.Goal) return ActionResult.Fail("Not done yet");
            State.featsClaimed.Add(f.Id);
            State.nuggets += f.Nuggets;
            RaiseChanged();
            return ActionResult.Success(f.Name + ": +" + f.Nuggets + " nuggets");
        }
    }
}
