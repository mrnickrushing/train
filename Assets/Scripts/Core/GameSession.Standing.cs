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

        // ---------------------------------------------------------------- the Empire Ledger

        public int LedgerReady { get { return Math.Max(0, EmpireScore / Standing.LedgerEvery - State.ledgerClaimed); } }
        public int LedgerNextAt { get { return (EmpireScore / Standing.LedgerEvery + 1) * Standing.LedgerEvery; } }

        public ActionResult ClaimLedger()
        {
            if (LedgerReady <= 0) return ActionResult.Fail("Nothing to collect yet");
            State.ledgerClaimed++;
            State.nuggets += Standing.LedgerNuggets;
            EarnCoins(Standing.LedgerCoins(State.level));
            RaiseChanged();
            return ActionResult.Success("Ledger page " + State.ledgerClaimed + ": +" + Standing.LedgerNuggets + " nuggets, +" + Standing.LedgerCoins(State.level) + " coins");
        }

        // ---------------------------------------------------------------- the wagon works

        public int WorksLevel(string wagonId) { return Math.Min(Standing.WorksMax, State.wagonWorks.Get(wagonId)); }
        public int WagonCapacity(WagonDef d) { return (int)Math.Round(d.Capacity * (1 + Standing.WorksStep * WorksLevel(d.Id))); }

        public ActionResult UpgradeWagons(string wagonId)
        {
            var d = GameDatabase.Wagon(wagonId);
            if (d == null || WagonsOwned(d.Id) == 0) return ActionResult.Fail("Own one first");
            int level = WorksLevel(d.Id);
            if (level >= Standing.WorksMax) return ActionResult.Fail("Already heavy-duty");
            int cost = Standing.WorksCost(d, level);
            if (!CanAfford(cost, null)) return ActionResult.Fail(MissingText(cost, null));
            Pay(cost, null);
            State.wagonWorks.Change(d.Id, 1);
            RaiseChanged();
            return ActionResult.Success(Standing.WorksNames[level + 1] + " " + d.Name + ": carries " + WagonCapacity(d));
        }

        // ---------------------------------------------------------------- Blackwell's race

        public bool RaceOpen { get { return State.level >= Standing.RaceLevel; } }
        public int RaceScore { get { return State.raceWeek >= LocalWeek ? State.raceScore : 0; } }
        public double RaceLeft { get { return WeeklyResetIn; } }
        /// <summary>Blackwell's loads so far: a steady climb to the week's target.</summary>
        public int RivalScore { get { return State.raceSpan <= 0 ? 0 : (int)(State.raceGoal * Math.Max(0, Math.Min(1, 1 - RaceLeft / State.raceSpan))); } }
        /// <summary>What Blackwell will have hauled by Monday: the loads to beat.</summary>
        public int RaceGoal { get { return State.raceGoal; } }

        void StartRace()
        {
            State.raceWeek = LocalWeek;
            State.raceScore = 0;
            State.raceSpan = Math.Max(1, RaceLeft);
            State.raceGoal = (int)Math.Ceiling(Standing.RaceTarget(State.level) * Math.Min(1, State.raceSpan / (7 * 86400.0)));
        }
        public bool RacePrize { get { return State.racePrizes > 0; } }

        void CountRace(int loads)
        {
            if (!RaceOpen) return;
            if (State.raceWeek < LocalWeek) TurnRace(); // unloaded before the week's first tick; flying west into last week changes nothing
            State.raceScore += loads;
        }

        /// <summary>Closes a finished week (called as the weekly board turns over).</summary>
        void TurnRace()
        {
            if (State.raceWeek > 0 && State.raceWeek < LocalWeek) // a won week is paid even after a charter
            {
                bool won = State.raceScore >= State.raceGoal;
                if (won) State.racePrizes++;
                Notify?.Invoke(won ? "You out-hauled Blackwell this week! Your prize is in the Ledger." : "Blackwell's syndicate out-hauled you this week." + (RaceOpen ? " A new race starts today." : ""));
            }
            if (RaceOpen) StartRace(); else State.raceWeek = 0;
        }

        public ActionResult ClaimRace()
        {
            if (State.racePrizes <= 0) return ActionResult.Fail("No prize waiting");
            State.racePrizes--;
            State.nuggets += Standing.RaceNuggets;
            EarnCoins(Standing.RaceCoins(State.level));
            RaiseChanged();
            return ActionResult.Success("Race prize: +" + Standing.RaceNuggets + " nuggets, +" + Standing.RaceCoins(State.level) + " coins");
        }

        // ---------------------------------------------------------------- Founders' Day

        public bool FoundersDay { get { return State.level >= Standing.PledgeLevel && ((LocalDay + 3) % 7 + 7) % 7 == 5; } } // Saturday
        public bool Pledged { get { return State.pledgeStake > 0; } }
        public int PledgeDone { get { return Math.Min(Standing.PledgeOrders, State.stats.contractsCompleted - State.pledgeFrom); } }

        public ActionResult MakePledge()
        {
            if (!FoundersDay) return ActionResult.Fail("Founders' Day is on Saturday");
            if (State.pledgeDay == LocalDay) return ActionResult.Fail("One pledge a Founders' Day");
            int stake = Standing.PledgeStake(State.level);
            if (!CanAfford(stake, null)) return ActionResult.Fail(MissingText(stake, null));
            Pay(stake, null);
            State.pledgeDay = LocalDay; State.pledgeFrom = State.stats.contractsCompleted; State.pledgeStake = stake;
            RaiseChanged();
            return ActionResult.Success("Pledged " + stake + " coins: fill " + Standing.PledgeOrders + " orders before midnight");
        }

        /// <summary>Pays a kept pledge at once and forfeits one the day has run out on.</summary>
        bool TickPledge()
        {
            if (!Pledged) return false;
            if (LocalDay <= State.pledgeDay && PledgeDone >= Standing.PledgeOrders) // orders are counted as they are delivered
            {
                int back = State.pledgeStake * 2;
                State.pledgeStake = 0;
                EarnCoins(back); State.nuggets += Standing.PledgeNuggets;
                Notify?.Invoke("Pledge kept! The town pays you " + back + " coins and " + Standing.PledgeNuggets + " nuggets.");
                return true;
            }
            if (LocalDay <= State.pledgeDay) return false;
            Notify?.Invoke("Founders' Day is over and the pledge went unmet: the " + State.pledgeStake + " coins stay with the town.");
            State.pledgeStake = 0;
            return true;
        }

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
