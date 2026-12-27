using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    /// <summary>One thing the season's works makes from its raw material and a common good.</summary>
    public sealed class WorksProduct
    {
        /// <summary>The recipe; its output is the batch before any upgrade.</summary>
        public Recipe Recipe;
        /// <summary>The works level that can first make it.</summary>
        public int WorksLevel;
        /// <summary>How much every batch upgrade adds.</summary>
        public int Step;
        public int Batch(int upgrades) { return Recipe.Output.amount + Step * upgrades; }
        public string Id { get { return Recipe.Output.id; } }
    }

    /// <summary>One line of the works' upgrades as it stands: what the next step changes, and what it takes.</summary>
    public sealed class WorksUpgrade
    {
        /// <summary><see cref="Stories.Durability"/>, <see cref="Stories.Mend"/> or a product's id (its batch size).</summary>
        public string Id;
        public int Steps, Max, From, To, Coins, Raw;
        public double Seconds;
        public bool Full { get { return Steps >= Max; } }
    }

    /// <summary>A story chapter: a contract of a few stages, delivered by haulers like a territory project.</summary>
    public sealed class ChapterStory
    {
        public ProjectDef Def;
        public int Index;
        /// <summary>Character who asks for the goods (portrait UI/Story/char_{id}).</summary>
        public string Character;
        public string CharacterName;
        /// <summary>Which of the <see cref="Stories.SiteMeters"/> spots in the valley it happens at.</summary>
        public int Site;
    }

    /// <summary>Two weeks of story: its own cast, works, goods, chapters and look.</summary>
    public sealed class StorySeasonDef
    {
        public string Id;
        public string Name;
        public string Tagline;
        public string WorksName;
        public string RawId;
        public uint Accent;
        /// <summary>Snow lies in the valley while it runs.</summary>
        public bool Snow;
        public WorksProduct[] Products;
        public ChapterStory[] Chapters;
    }

    public sealed class RivalLine
    {
        public string Name;
        public float Pace; // above 1 starts slowly and finishes strong
    }

    public sealed class StoryShopItem
    {
        public string Id, Name, Icon;
        public int Medals, Stock;
        public Func<StorySeasonDef, Grant> Grant;
    }

    /// <summary>
    /// Story seasons: every 14 days the story, the works in the valley and everything it makes change; within a
    /// season a new chapter opens, and the ranking starts again, every three days. The rules are in GameSession.Stories.cs, the dialogue in
    /// UI/StorySeasonLines.cs, the art in Tools/art/ai_story.py.
    /// </summary>
    public static class Stories
    {
        public const int SeasonDays = 14, ChapterDays = 3;
        /// <summary>Day (UTC, days since 1970) the first season starts: 27 December 2026. The leaderboard server counts from the same one.</summary>
        public const int FirstDay = 20814;
        public const int UnlockLevel = 4;

        // ---- earning
        public const float PremiumRaw = 1.25f;
        /// <summary>Raw material a trip brings: a little more for a big train, never so much that an old railroad has it for nothing.</summary>
        public const int RawMin = 5, RawMax = 12, RawPerLoad = 20;
        public const int RenownPerBatch = 3;
        /// <summary>Raw material for each day already gone when a railroad first joins, so a late start can catch up.</summary>
        public const int LateRawPerDay = 25, LateRawMax = 200;
        /// <summary>Renown for a trip goes by its load, so short empty runs can't climb the board.</summary>
        public static int TripRenown(int load) { return Math.Min(4, load / 12); }

        // ---- the works: a new one every season, starting at level 1; each upgrade fitted (durability, repair time, a product's batch)
        // is a level. Orders grow with the batches the story expects by then, so a works that isn't upgraded needs a second batch, and
        // the later goods can't be made at all.
        public const string Durability = "durability", Mend = "mend";
        public const int BaseSlots = 3, SlotNuggets = 250, SlotLevelA = 4, SlotLevelB = 8;
        /// <summary>Upgrades that can be fitted at the same time.</summary>
        public const int WorksCrews = 2;
        public const int UpgradeSteps = 6;
        /// <summary>Batches before the works needs repair, and how long one takes to mend by itself.</summary>
        public const int Uses = 4, PremiumUses = 2, MendMinutes = 60, MendStepMinutes = 5;
        /// <summary>Coins for a step: more for a railroad that began the season at a higher level, whose town earns many times as much.</summary>
        static int UpgradeCoins(int first, int steps, int level) { return (int)Math.Round(first * Math.Pow(steps + 1, 1.4) * Math.Max(1, level / 6.0) / 100) * 100; }
        /// <summary>A little quicker with every works level.</summary>
        public static float WorksTime(int level) { return Math.Max(0.5f, 1 - 0.02f * (level - 1)); }

        /// <summary>The next step of an upgrade that has had this many, for a railroad that began the season at this level.</summary>
        public static WorksUpgrade Upgrade(StorySeasonDef season, string id, int steps, int level)
        {
            if (id == Durability)
                return new WorksUpgrade { Id = id, Steps = steps, Max = UpgradeSteps, From = Uses + steps, To = Uses + steps + 1, Coins = UpgradeCoins(1500, steps, level), Raw = 15 + 10 * steps, Seconds = 1800 * (steps + 1) };
            if (id == Mend)
                return new WorksUpgrade { Id = id, Steps = steps, Max = UpgradeSteps, From = MendMinutes - MendStepMinutes * steps, To = MendMinutes - MendStepMinutes * (steps + 1), Coins = UpgradeCoins(1000, steps, level), Raw = 10 + 10 * steps, Seconds = 1200 * (steps + 1) };
            int tier = Array.FindIndex(season.Products, x => x.Id == id);
            var p = season.Products[tier];
            return new WorksUpgrade { Id = id, Steps = steps, Max = UpgradeSteps, From = p.Batch(steps), To = p.Batch(steps + 1), Coins = UpgradeCoins(800 + 400 * tier, steps, level), Raw = 20 + 10 * steps, Seconds = 300 * (steps + 1) * (tier + 1) };
        }

        // ---- the pass
        public const int Tiers = 20, RenownPerTier = 100, PremiumNuggets = 450;
        public const int AdMedals = 25;
        public const int MaxLeftoverCoins = 3000;

        /// <summary>Road distance from the freight yard to each story site, metres (HaulRoutes "story0".."story4").</summary>
        public static readonly float[] SiteMeters = { 89, 243, 189, 96, 154 };

        static WorksProduct Make(string raw, int rawAmt, string good, int goodAmt, string output, int amount, int step, int seconds, int level)
        {
            return new WorksProduct
            {
                WorksLevel = level, Step = step,
                Recipe = new Recipe { Inputs = new[] { new ResourceAmount(raw, rawAmt), new ResourceAmount(good, goodAmt) }, Output = new ResourceAmount(output, amount), Seconds = seconds },
            };
        }

        static ProjectStage S(string res, int amount)
        {
            int value = GameDatabase.Resource(res).Value * amount;
            return new ProjectStage { ResourceId = res, Amount = amount, Coins = value * 2, Xp = Math.Max(10, value / 3) };
        }

        /// <summary>A stage where the player picks which of two needs to meet: same renown, different thanks.</summary>
        static ProjectStage Choice(string labelA, ProjectStage a, string labelB, string resB, int amtB)
        {
            a.Label = labelA; a.Bonus = new Grant { Medals = 40 };
            var b = S(resB, amtB); b.Label = labelB; b.Bonus = new Grant { Wrenches = 1, Fuel = 60 };
            a.Alt = b;
            return a;
        }

        static ChapterStory Ch(string season, int index, int site, string who, string whoName, string name, string desc, params ProjectStage[] stages)
        {
            for (int s = 0; s < stages.Length; s++)
                for (var st = stages[s]; st != null; st = st.Alt)
                {
                    st.Renown = 30 + 10 * index + 5 * s;
                    st.Medals = st.Renown / 2;
                }
            return new ChapterStory
            {
                Index = index, Site = site, Character = who, CharacterName = whoName,
                Def = new ProjectDef
                {
                    Id = season + (index + 1), Name = name, Description = desc, UnlockLevel = UnlockLevel, Stages = stages,
                    Reward = new Grant { Nuggets = 5 + 3 * index, Coins = 800 + 600 * index, Medals = 40 + 15 * index },
                },
            };
        }

        /// <summary>The four seasons share one shape (amounts, recipes, pacing) and differ in everything the player sees.</summary>
        static StorySeasonDef Season(string id, string name, string tagline, string works, uint accent, string raw, string p1, string p2, string p3,
            string good1, string good2, string good3, (int site, string who, string whoName, string name, string desc, string a, string b)[] c)
        {
            var d = new StorySeasonDef { Id = id, Name = name, Tagline = tagline, WorksName = works, RawId = raw, Accent = accent };
            WorksProduct a = Make(raw, 20, good1, 10, p1, 50, 10, 120, 1), b = Make(raw, 30, good2, 15, p2, 30, 6, 210, 3), e = Make(raw, 45, good3, 12, p3, 20, 5, 390, 6);
            d.Products = new[] { a, b, e };
            // One batch with the upgrades the story has got to: the third order of the season is the first that needs one.
            Func<WorksProduct, int, ProjectStage> one = (p, upgrades) => S(p.Id, p.Batch(upgrades));
            Func<int, ProjectStage[], ChapterStory> ch = (i, st) => Ch(id, i, c[i].site, c[i].who, c[i].whoName, c[i].name, c[i].desc, st);
            d.Chapters = new[]
            {
                ch(0, new[] { S(raw, 30), one(a, 0), Choice(c[0].a, one(a, 0), c[0].b, good1, 40), one(a, 1) }),
                ch(1, new[] { one(a, 1), S(raw, 60), Choice(c[1].a, one(a, 2), c[1].b, good2, 60), one(b, 0) }),
                ch(2, new[] { one(a, 3), one(b, 0), Choice(c[2].a, one(b, 1), c[2].b, good3, 80), one(b, 2) }),
                ch(3, new[] { S(raw, 120), one(b, 2), Choice(c[3].a, one(e, 0), c[3].b, good1, 100), one(e, 1) }),
                ch(4, new[] { one(a, 4), one(b, 3), Choice(c[4].a, one(b, 4), c[4].b, good2, 120), S(raw, 90), one(e, 2) }),
            };
            return d;
        }

        const string Mags = "Mags Tull", Amos = "Dr. Amos Reed", Zora = "Zora Bellamy", Otto = "Otto Lindqvist";
        const string Ines = "Inés Calderón", Joss = "Joss Harlan", Wren = "Prof. Wren Adeyemi", Tobias = "Tobias Quill";

        public static readonly List<StorySeasonDef> Seasons = new List<StorySeasonDef>
        {
            Season("whiteout", "The Long White", "A blizzard has buried the pass and everyone on it. Thaw the line, load the relief and bring them home.",
                "Thaw Works", 0x5FA8D8, "ev_salt", "ev_grit", "ev_rations", "ev_brine", "coal", "grain", "timber", new[]
                {
                    (0, "mags", Mags, "Dig Out the Mail", "The night mail is stuck in a drift with forty aboard.", "Clear the siding", "Keep the boiler lit"),
                    (3, "amos", Amos, "The Doctor's Road", "The hospital road is a sheet of ice and the doctor has rounds to make.", "Grit the hill", "Feed the ward"),
                    (1, "mags", Mags, "Lanterns on the Ridge", "Three farms on the ridge have gone dark.", "Send supper up", "Send firewood up"),
                    (2, "amos", Amos, "Fever at Fort Calder", "Medicine for the fort is frozen in the yard.", "Thaw the points", "Heat the infirmary"),
                    (4, "mags", Mags, "Open the Pass", "One last push and trains run over the top again.", "Provision the crew", "Stock the pass house"),
                }),
            Season("expo", "The Grand Exposition", "The biggest show in the West picked your valley. Build it before the crowds arrive.",
                "Exposition Workshop", 0xC8402E, "ev_canvas", "ev_tents", "ev_stalls", "ev_balloons", "timber", "grain", "coal", new[]
                {
                    (4, "zora", Zora, "Raise the Big Top", "No tents, no show.", "Raise the side show", "Build the grandstand"),
                    (0, "otto", Otto, "Hungry Crowds", "Ten thousand visitors and one bakery.", "Shade the picnic field", "Bake for opening day"),
                    (2, "zora", Zora, "The Midway", "Every great fair needs a street of wonders.", "Open more stalls", "Light the midway"),
                    (1, "otto", Otto, "Up, Up and Away", "Otto promised balloons. Plural.", "Fly a second balloon", "Build the launch deck"),
                    (3, "zora", Zora, "Opening Night", "The governor is coming, and so is Blackwell.", "Feed the governor's party", "Feed the whole town"),
                }),
            Season("highwater", "High Water", "Spring melt has the river over its banks. Hold the levees and keep the town dry.",
                "Flood Works", 0x2E8C8A, "ev_clay", "ev_bricks", "ev_skiffs", "ev_crocks", "coal", "timber", "grain", new[]
                {
                    (3, "joss", Joss, "Hold the West Bank", "The levee is weeping. It will not weep for long.", "Double the wall", "Fire the pumps"),
                    (0, "ines", Ines, "The Drowned Road", "The north road is under four feet of river.", "Brick the culvert", "Plank the crossing"),
                    (1, "ines", Ines, "Boats for Low Street", "Families are waiting on their roofs.", "Launch more boats", "Carry food to the roofs"),
                    (2, "joss", Joss, "Supper on the Levee", "Two hundred shovels and not one hot meal.", "Cook for the night shift", "Keep the fires going"),
                    (4, "ines", Ines, "The Crest", "The river peaks tonight.", "Man the rescue line", "Brace the bridge"),
                }),
            Season("bonerush", "The Bone Rush", "A flood cut open the red canyon and something enormous looked out. Get it to the museum before Blackwell does.",
                "Field Workshop", 0xC98A3A, "ev_plaster", "ev_jackets", "ev_casts", "ev_fossils", "grain", "coal", "timber", new[]
                {
                    (2, "wren", Wren, "A Tooth in the Wall", "One tooth, as long as your hand.", "Wrap the jaw", "Feed the diggers"),
                    (1, "tobias", Tobias, "Front Page News", "The paper wants proof, and so does the bank.", "Wrap the ribs", "Run the presses"),
                    (0, "wren", Wren, "The Missing Leg", "She has one leg here and one leg somewhere else.", "Cast the footprints", "Shore up the trench"),
                    (3, "tobias", Tobias, "Claim Jumpers", "Someone moved the survey stakes in the night.", "Crate the skull", "Lay a night's supplies"),
                    (4, "wren", Wren, "She Stands", "Sixty feet of queen, and a town to see her.", "Cast a second skeleton", "Light the great hall"),
                }),
        };

        static Stories() { Seasons[0].Snow = true; }

        /// <summary>The season that runs in the given two-week slot (0 = the first).</summary>
        public static StorySeasonDef At(int run) { return Seasons[Math.Max(0, run) % Seasons.Count]; }

        public static ChapterStory Chapter(string id)
        {
            foreach (var s in Seasons) foreach (var c in s.Chapters) if (c.Def.Id == id) return c;
            return null;
        }

        /// <summary>How haulers reach a chapter's site: by road only.</summary>
        public static SiteRoute Route(string chapterId)
        {
            var c = Chapter(chapterId);
            return c == null ? null : new SiteRoute { ProjectId = chapterId, RoadMeters = SiteMeters[c.Site], Character = c.Character, CharacterName = c.CharacterName };
        }

        // ================================================================ Pass, shop, rivals

        public static PassTier Tier(int i)
        {
            var free = new Grant();
            var prem = new Grant();
            switch (i % 4)
            {
                case 1: free.Coins = 400 + i * 100; prem.Medals = 40 + i * 2; break;
                case 2: free.Resources = new[] { new ResourceAmount(Balance.Springs, 6) }; prem.Coins = 1200 + i * 200; break;
                case 3: free.Medals = 30; prem.Nuggets = 15; prem.Fuel = 40; break;
                default: free.Wrenches = 1; prem.Wrenches = 2; prem.Nuggets = 10; break;
            }
            if (i % 5 == 0) { free = new Grant { Nuggets = 8 }; prem = new Grant { BlueprintLoco = i % 10 == 0 ? "silverarrow" : "sundown", Blueprints = i == Tiers ? 4 : 2, Nuggets = 20 }; }
            return new PassTier { Tier = i, Free = free, Premium = prem };
        }

        public static readonly List<StoryShopItem> Shop = new List<StoryShopItem>
        {
            new StoryShopItem { Id = "raw", Name = "Raw material", Medals = 30, Stock = 10, Grant = s => new Grant { Resources = new[] { new ResourceAmount(s.RawId, 25) } } },
            new StoryShopItem { Id = "plans", Name = "Sundown Express plan", Icon = "blueprint", Medals = 160, Stock = 3, Grant = s => new Grant { BlueprintLoco = "sundown", Blueprints = 1 } },
            new StoryShopItem { Id = "wrench", Name = "Two wrenches", Icon = "tools", Medals = 40, Stock = 5, Grant = s => new Grant { Wrenches = 2 } },
            new StoryShopItem { Id = "nuggets", Name = "Ten nuggets", Icon = "shop_nuggets_1", Medals = 90, Stock = 4, Grant = s => new Grant { Nuggets = 10 } },
            new StoryShopItem { Id = "fuel", Name = "A tender of coal", Icon = "shop_fuel", Medals = 35, Stock = 5, Grant = s => new Grant { Fuel = 80 } },
            new StoryShopItem { Id = "springs", Name = "Axle springs", Icon = "springs", Medals = 50, Stock = 5, Grant = s => new Grant { Resources = new[] { new ResourceAmount(Balance.Springs, 10) } } },
            new StoryShopItem { Id = "parts", Name = "Workshop parts", Icon = "bearings", Medals = 60, Stock = 4, Grant = s => new Grant { Resources = new[] { new ResourceAmount("rivets", 15), new ResourceAmount("bearings", 8) } } },
        };

        /// <summary>Railroads run by the game (the board says so) that fill a board with few players (Race.cs). The ranking starts again every three days, and
        /// another of them leads each round (<see cref="RivalFinal"/>).</summary>
        public static readonly RivalLine[] Rivals =
        {
            new RivalLine { Name = "Iron Range Syndicate", Pace = 1.15f },
            new RivalLine { Name = "Sweetwater & Western", Pace = 0.9f },
            new RivalLine { Name = "Copper Canyon Line", Pace = 1.3f },
            new RivalLine { Name = "Three Forks Railway", Pace = 1f },
            new RivalLine { Name = "Badlands Short Line", Pace = 0.85f },
            new RivalLine { Name = "Lone Pine & Northern", Pace = 1.2f },
            new RivalLine { Name = "Juniper Valley Transit", Pace = 1f },
            new RivalLine { Name = "Dusty Gulch Tramway", Pace = 0.9f },
        };

        public static int Rounds { get { return (SeasonDays + ChapterDays - 1) / ChapterDays; } }

        /// <summary>The renown that wins a round: about what finishing its chapter and running trains in between earns.</summary>
        public static int TopScore(int round) { return 260 + 50 * round; }

        /// <summary>The renown a rival ends a round on: the best has the top score, each of the others a step less.</summary>
        public static int RivalFinal(int rival, int round) { return (int)(TopScore(round) * (1 - 0.125 * ((rival + round * 3) % Rivals.Length))); }

        /// <summary>What a place on the board pays when a round ends (1 = first).</summary>
        public static Grant RankReward(int place)
        {
            if (place <= 1) return new Grant { Nuggets = 12, Coins = 2000, Medals = 50 };
            if (place == 2) return new Grant { Nuggets = 8, Coins = 1500, Medals = 35 };
            if (place == 3) return new Grant { Nuggets = 5, Coins = 1200, Medals = 25 };
            if (place <= 6) return new Grant { Nuggets = 3, Coins = 700, Medals = 15 };
            return new Grant { Coins = 350, Medals = 8 };
        }
    }
}
