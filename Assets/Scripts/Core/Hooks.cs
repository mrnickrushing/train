using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    /// <summary>A Roundhouse album set: own every engine or car in it once for a permanent bonus.</summary>
    public sealed class AlbumSetDef
    {
        public string Id;
        public string Name;
        public string Description;
        public string[] Locos = new string[0];
        public string[] Wagons = new string[0];
        public CivicEffect Perk;
        public float PerkValue;
        public string PerkText;
        public int Nuggets;

        public IEnumerable<string> Members { get { return Locos.Concat(Wagons); } }
        public int Count { get { return Locos.Length + Wagons.Length; } }
    }

    /// <summary>Tuning and content for the daily hooks: payday, crates, telegrams, map events and the album.</summary>
    public static class Hooks
    {
        // Payday
        public const int PaydayDays = 7;
        public const int PaydayBlueprints = 1;

        // Away summary: shown when the player was gone at least this long and something is waiting.
        public const double AwayMinSeconds = 10 * 60;

        // Mystery crates
        public const double CrateChance = 0.16;
        /// <summary>After this many crate-less trips the next one always brings a crate.</summary>
        public const int CrateDrySpell = 7;
        /// <summary>The first few trips (the tutorial) never bring one.</summary>
        public const int CrateMinDispatches = 4;
        /// <summary>At most this many crates a day, however many trains run (keeps crates a treat, not a farm).</summary>
        public const int CratesPerDay = 4;

        // How a run is made (chosen at dispatch, outposts only)
        public const int RunKindLevel = 3;
        public const double ScenicTime = 1.5; public const float ScenicLoad = 1.25f;
        public const double ExpressTime = 0.5; public const float ExpressLoad = 0.8f;
        /// <summary>A risky run through bandit country: clean, it brings three loads home; held up, a third of one.</summary>
        public const float RiskyLoad = 3f, RiskyLoss = 0.65f;
        public const double RiskyClean = 0.35;

        public static string RunName(RunKind k)
        {
            switch (k) { case RunKind.Scenic: return "Scenic"; case RunKind.Express: return "Express"; case RunKind.Risky: return "Risky"; default: return "Standard"; }
        }

        public static string RunBlurb(RunKind k)
        {
            switch (k)
            {
                case RunKind.Scenic: return "The long way round: half as long again, a quarter more aboard";
                case RunKind.Express: return "Full throttle: back in half the time with a fifth less aboard";
                case RunKind.Risky: return "Through bandit country: three loads if she gets through, a third of one if she's held up";
                default: return "The timetable run";
            }
        }

        // Consist sets: how the wagons are made up earns a little more from an outpost run. The best one counts.
        public static readonly ConsistSet[] ConsistSets =
        {
            new ConsistSet("unit", "Unit Train", "Three or more wagons, every one for this cargo", 0.12f,
                (w, cargo) => w.Count >= 3 && w.All(x => x.Cargo == cargo)),
            new ConsistSet("cattle", "Cattle and Crates", "A stock car and a boxcar on a livestock or goods run", 0.10f,
                (w, cargo) => (cargo == CargoClass.Livestock || cargo == CargoClass.Box) && w.Any(x => x.Cargo == CargoClass.Livestock) && w.Any(x => x.Cargo == CargoClass.Box)),
            new ConsistSet("rake", "Mixed Rake", "Two different wagons for this cargo, an old one and a new one", 0.08f,
                (w, cargo) => w.Where(x => x.Cargo == cargo).Select(x => x.Id).Distinct().Count() >= 2),
        };

        // Rumours: a gold strike or bandits are heard of this long before they start
        public const double RumorMin = 15 * 60, RumorMax = 45 * 60;

        // The day's rush order: posted at local midnight, gone at the next
        public const int RushLevel = 5;
        public const int RushPayMultiplier = 2;

        // Express telegrams
        public const int ExpressLevel = 3;
        public const double ExpressSeconds = 2 * 3600;
        public const double ExpressGap = 4 * 3600;
        public const double ExpressFirstDelay = 5 * 60;
        public const int ExpressPayMultiplier = 3;

        // Map events
        public const int EventLevel = 2;
        public const int MaxEvents = 3;
        public const double EventFirstDelay = 2 * 60;
        public const double EventGapMin = 10 * 60, EventGapMax = 20 * 60;
        public const double BanditChance = 0.5;
        public const float BanditLoss = 0.3f;

        public static double EventSeconds(MapEventKind k)
        {
            switch (k)
            {
                case MapEventKind.Tumbleweed: return 8 * 60;
                case MapEventKind.Traveler: return 30 * 60;
                case MapEventKind.Windfall: return 40 * 60;
                default: return 3600;
            }
        }

        public static int EventLevelFor(MapEventKind k)
        {
            switch (k)
            {
                case MapEventKind.GoldStrike: return 3;
                case MapEventKind.Bandits: return 4;
                default: return EventLevel;
            }
        }

        public static string EventName(MapEventKind k)
        {
            switch (k)
            {
                case MapEventKind.Traveler: return "Stranded Traveler";
                case MapEventKind.GoldStrike: return "Gold Strike!";
                case MapEventKind.Tumbleweed: return "Tumbleweeds";
                case MapEventKind.Windfall: return "Windfall";
                case MapEventKind.Present: return "Christmas Present";
                default: return "Bandits!";
            }
        }

        public static int TravelerCoins(int level) { return 60 + 40 * level; }
        public static int TravelerXp(int level) { return 10 + 3 * level; }
        public static int TumbleweedCoins(int level) { return 20 + 12 * level; }
        /// <summary>Goods in a windfall cache at an outpost (logs, coal, ore...).</summary>
        public static int WindfallAmount(int level) { return 12 + 3 * level; }
        public static int EscortCoins(int level) { return 80 + 50 * level; }
        public static int EscortXp(int level) { return 15 + 4 * level; }

        static readonly string[] BlueprintLocos = { "sundown", "silverarrow", "thunderhead" };

        public static string PaydayBlueprintLoco(int weeks) { return BlueprintLocos[((weeks % BlueprintLocos.Length) + BlueprintLocos.Length) % BlueprintLocos.Length]; }

        /// <summary>The reward for day 1..7 of the payday calendar; coins grow with level, day 7 is a locomotive blueprint.</summary>
        public static Grant PaydayReward(int day, int level, int weeks)
        {
            switch (day)
            {
                case 1: return new Grant { Coins = 300 + 100 * level };
                case 2: return new Grant { Fuel = 30 };
                case 3: return new Grant { Nuggets = 5 };
                case 4: return new Grant { Resources = new[] { new ResourceAmount(level < 6 ? "rivets" : "bearings", 8 + level / 2) } };
                case 5: return new Grant { Coins = 600 + 200 * level };
                case 6: return new Grant { Nuggets = 10, Fuel = 40 };
                default: return new Grant { Nuggets = 15, BlueprintLoco = PaydayBlueprintLoco(weeks), Blueprints = PaydayBlueprints };
            }
        }

        public static readonly List<AlbumSetDef> AlbumSets = new List<AlbumSetDef>
        {
            new AlbumSetDef { Id = "frontier", Name = "Frontier Steam", Description = "Every engine of the Frontier era.",
                Locos = new[] { "dusty", "lark", "redmesa", "copperqueen", "ironbison" }, Perk = CivicEffect.TrainSpeed, PerkValue = 0.05f, PerkText = "+5% train speed", Nuggets = 50 },
            new AlbumSetDef { Id = "goldenage", Name = "Golden Age Streamliners", Description = "The art-deco giants of the Golden Age.",
                Locos = new[] { "sundown", "silverarrow", "thunderhead" }, Perk = CivicEffect.Yield, PerkValue = 0.10f, PerkText = "+10% cargo from every run", Nuggets = 150 },
            new AlbumSetDef { Id = "freight", Name = "Freight Yard", Description = "One of every everyday freight car.",
                Wagons = new[] { "flatcar", "hopper", "boxcar", "stockcar", "tankcar" }, Perk = CivicEffect.Yield, PerkValue = 0.05f, PerkText = "+5% cargo from every run", Nuggets = 30 },
            new AlbumSetDef { Id = "heavy", Name = "Heavy Haulers", Description = "The big cars for long, heavy runs.",
                Wagons = new[] { "longflat", "steelhopper", "reefer" }, Perk = CivicEffect.Xp, PerkValue = 0.05f, PerkText = "+5% XP", Nuggets = 40 },
            new AlbumSetDef { Id = "passenger", Name = "Passenger Service", Description = "Mail by day, sleepers by night.",
                Wagons = new[] { "mailcoach", "pullman" }, Perk = CivicEffect.Income, PerkValue = 0.05f, PerkText = "+5% town income", Nuggets = 40 },
        };

        static Hooks()
        {
            // Later sets (kept after the first five so the album's order is unchanged).
            AlbumSets.Add(new AlbumSetDef { Id = "mainline", Name = "Mainline Power", Description = "The three big engines that pull the long runs.",
                Locos = new[] { "copperqueen", "ironbison", "sundown" }, Perk = CivicEffect.Xp, PerkValue = 0.05f, PerkText = "+5% XP", Nuggets = 60 });
            AlbumSets.Add(new AlbumSetDef { Id = "minerals", Name = "Mineral Line", Description = "Everything a mine and a refinery ship in.",
                Wagons = new[] { "hopper", "steelhopper", "tankcar" }, Perk = CivicEffect.TrainSpeed, PerkValue = 0.03f, PerkText = "+3% train speed", Nuggets = 40 });
        }

        public static AlbumSetDef AlbumSet(string id) { return AlbumSets.FirstOrDefault(a => a.Id == id); }
    }

    /// <summary>What happened while the player was away, and what is waiting to be collected.</summary>
    public sealed class AwayReport
    {
        public double Seconds;
        public int Trains;
        public List<ResourceAmount> Cargo = new List<ResourceAmount>();
        public int Fares;
        public int Rent;
        public List<ResourceAmount> Goods = new List<ResourceAmount>();
        public int Crates;
        public int Robbed;
        public List<CurioDef> Curios = new List<CurioDef>();

        public bool HasAnything { get { return Trains > 0 || Rent > 0 || Goods.Count > 0 || Curios.Count > 0; } }
    }

    /// <summary>Something done well on the line, counted in <see cref="Stats"/> and paid once in nuggets.</summary>
    public sealed class FeatDef
    {
        public readonly string Id, Name, Text, Stat;
        public readonly int Goal, Nuggets;
        public FeatDef(string id, string name, string text, string stat, int goal, int nuggets) { Id = id; Name = name; Text = text; Stat = stat; Goal = goal; Nuggets = nuggets; }
    }

    /// <summary>Standing: the Six O'Clock Special, the empire score and its titles, feats of the line.</summary>
    public static class Standing
    {
        public const int SpecialLevel = 4;
        /// <summary>Local hour the day's Special starts, how long it runs and what a load from its outpost is worth.</summary>
        public const int SpecialHour = 18, SpecialHours = 2;
        public const float SpecialLoad = 1.5f;

        public static readonly (int At, string Name)[] Titles =
        {
            (0, "Section Hand"), (1500, "Stationmaster"), (3500, "Division Boss"), (6000, "Line Superintendent"),
            (9000, "Railroad Baron"), (13000, "Empire Builder"), (18000, "Legend of the Iron Horse"),
        };

        /// <summary>The Empire Ledger: every so much empire score, for ever, pays a little.</summary>
        public const int LedgerEvery = 1000, LedgerNuggets = 3;
        public static int LedgerCoins(int level) { return 200 * level; }

        /// <summary>The wagon works: each step makes every wagon of that kind carry a little more.</summary>
        public const int WorksMax = 3;
        public const float WorksStep = 0.15f;
        public static readonly string[] WorksNames = { "", "Braced", "Reinforced", "Heavy-duty" };
        public static int WorksCost(WagonDef d, int level) { return d.PriceCoins * 5 * (level + 1); }

        /// <summary>Blackwell's weekly freight race: loads unloaded this week against his, which grow steadily to this.</summary>
        public const int RaceLevel = 6, RaceNuggets = 15;
        public static int RaceTarget(int level) { return 400 + 150 * level; }
        public static int RaceCoins(int level) { return 500 * level; }

        /// <summary>Founders' Day (every Saturday): stake coins that the town's orders will be met today.</summary>
        public const int PledgeLevel = 5, PledgeOrders = 3, PledgeNuggets = 5;
        public static int PledgeStake(int level) { return 300 * level; }

        public static readonly FeatDef[] Feats =
        {
            new FeatDef("gauntlet", "Through the Gauntlet", "Bring 5 risky runs home with the triple load.", "riskyClean", 5, 10),
            new FeatDef("midnight", "Before Midnight", "Deliver 5 rush orders before the day is out.", "rushOrders", 5, 10),
            new FeatDef("wire", "Fast on the Wire", "Answer 10 express telegrams in time.", "telegrams", 10, 10),
            new FeatDef("special", "Six O'Clock Regular", "Send a train on the Special on 7 runs.", "specials", 7, 10),
            new FeatDef("strike", "Struck It Rich", "Send 10 trains into a gold strike.", "boomRuns", 10, 8),
            new FeatDef("rake", "Train Master", "Send 50 trains made up as a set.", "setRuns", 50, 8),
            new FeatDef("timetable", "Express Agent", "Make 25 express runs.", "expressRuns", 25, 5),
        };
    }

    /// <summary>A way of making up a train that an outpost run pays a little more for.</summary>
    public sealed class ConsistSet
    {
        public readonly string Id, Name, Blurb;
        public readonly float Bonus;
        public readonly Func<List<WagonDef>, CargoClass, bool> Made;
        public ConsistSet(string id, string name, string blurb, float bonus, Func<List<WagonDef>, CargoClass, bool> made) { Id = id; Name = name; Blurb = blurb; Bonus = bonus; Made = made; }
    }
}
