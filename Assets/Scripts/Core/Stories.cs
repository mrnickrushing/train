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
    /// season ten chapters open one after another (OpensOnDay) and the ranking starts again every three days. The rules are in GameSession.Stories.cs, the dialogue in
    /// UI/StorySeasonLines.cs, the art in Tools/art/ai_story.py.
    /// </summary>
    public static class Stories
    {
        public const int SeasonDays = 14, RoundDays = 3, Chapters = 10;
        static readonly double[] OpenDays = { 0, 1, 2.5, 4, 5.5, 7, 8, 9.5, 10.5, 12 };
        /// <summary>Days into the season a chapter opens (noon or midnight UTC). The last leaves two days to finish it.</summary>
        public static double OpensOnDay(int index) { return OpenDays[index]; }
        /// <summary>Renown of each pair of chapters. The leaderboard server allows a round every pair up to it and 500 more (mostRenown).</summary>
        static readonly int[] RoundRenown = { 150, 190, 230, 270, 400 };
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

        static ChapterStory Ch(string season, int index, int pairStages, int site, string who, string whoName, string name, string desc, params ProjectStage[] stages)
        {
            for (int s = 0; s < stages.Length; s++)
                for (var st = stages[s]; st != null; st = st.Alt)
                {
                    // Shared evenly by the pair's stages; what is left over goes to the last of them.
                    int total = RoundRenown[index / 2];
                    st.Renown = total / pairStages + (index % 2 == 1 && s == stages.Length - 1 ? total % pairStages : 0);
                    st.Medals = st.Renown / 2;
                }
            return new ChapterStory
            {
                Index = index, Site = site, Character = who, CharacterName = whoName,
                Def = new ProjectDef
                {
                    Id = season + (index + 1), Name = name, Description = desc, UnlockLevel = UnlockLevel, Stages = stages,
                    Reward = new Grant { Nuggets = 3 + 2 * index / 3, Coins = 400 + 130 * index, Medals = 20 + 10 * index / 3 },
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
            Func<(int site, string who, string whoName, string name, string desc, string a, string b), ProjectStage, string, int, ProjectStage> Pick = (x, make, good, n) => Choice(x.a, make, x.b, good, n);
            // Every second chapter is a short one: a player with two short sessions a day should see the last one finished.
            ProjectStage[][] orders =
            {
                new[] { S(raw, 30), one(a, 0), Pick(c[0], one(a, 0), good1, 40) },
                new[] { one(a, 1), Pick(c[1], one(a, 1), good3, 45) },
                new[] { one(a, 2), S(raw, 30), Pick(c[2], one(a, 2), good2, 50) },
                new[] { one(b, 0), Pick(c[3], one(b, 0), good3, 55) },
                new[] { one(a, 3), one(b, 1), Pick(c[4], one(b, 1), good1, 60) },
                new[] { one(b, 1), Pick(c[5], one(a, 3), good2, 60) },
                new[] { S(good3, 40), one(b, 2), Pick(c[6], one(e, 0), good1, 65) },
                new[] { one(e, 0), Pick(c[7], one(b, 2), good3, 70) },
                new[] { one(b, 3), S(raw, 60), Pick(c[8], one(e, 1), good1, 75) },
                new[] { one(a, 4), Pick(c[9], one(b, 4), good2, 80), one(e, 2) },
            };
            d.Chapters = orders.Select((st, i) => Ch(id, i, orders[i / 2 * 2].Length + orders[i / 2 * 2 + 1].Length, c[i].site, c[i].who, c[i].whoName, c[i].name, c[i].desc, st)).ToArray();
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
                    (2, "amos", Amos, "The Frozen Pump", "The town pump froze, and the school stove with it.", "Grit the school path", "Stack the school stove"),
                    (3, "amos", Amos, "The Doctor's Road", "A road of ice, and a doctor with rounds to make.", "Grit the hill", "Feed the ward"),
                    (1, "mags", Mags, "Lanterns on the Ridge", "Three farms on the ridge have gone dark.", "Send supper up", "Send firewood up"),
                    (4, "mags", Mags, "The Snowbound Herd", "Two hundred cattle are standing in a white canyon.", "Feed the drovers", "Keep the fires lit"),
                    (0, "amos", Amos, "Wires Under Ice", "The wire is down. Nobody knows who needs help.", "Grit the pole road", "Feed the linemen"),
                    (2, "amos", Amos, "Fever at Fort Calder", "Medicine for the fort is frozen in the yard.", "Thaw the points", "Heat the infirmary"),
                    (3, "mags", Mags, "The Schoolhouse Train", "Nineteen children, one teacher, one stopped train.", "Pack their suppers", "Shore up the snowshed"),
                    (1, "mags", Mags, "The Last Drift", "One drift before the pass, taller than the depot.", "Melt the face", "Fire the plow"),
                    (4, "mags", Mags, "Open the Pass", "One last push and trains run over the top again.", "Provision the crew", "Stock the pass house"),
                }),
            Season("expo", "The Grand Exposition", "The biggest show in the West picked your valley. Build it before the crowds arrive.",
                "Exposition Workshop", 0xC8402E, "ev_canvas", "ev_tents", "ev_stalls", "ev_balloons", "timber", "grain", "coal", new[]
                {
                    (4, "zora", Zora, "Raise the Big Top", "No tents, no show.", "Raise the side show", "Build the grandstand"),
                    (1, "zora", Zora, "Two Elephants, One Bridge", "The elephants do not care for the bridge.", "Tent the elephants", "Heat the elephant barn"),
                    (0, "otto", Otto, "Hungry Crowds", "Ten thousand visitors and one bakery.", "Shade the picnic field", "Bake for opening day"),
                    (2, "zora", Zora, "The Midway", "Every great fair needs a street of wonders.", "Open more stalls", "Light the midway"),
                    (3, "otto", Otto, "Thirty-One Horses", "The carousel came in crates, without instructions.", "Open the ticket stalls", "Build the turntable"),
                    (4, "zora", Zora, "The Great Parade", "No one buys a ticket to a fair they haven't heard.", "Dress the wagons", "Feed the marching band"),
                    (1, "otto", Otto, "Up, Up and Away", "Otto promised balloons. Plural.", "Fly a second balloon", "Build the launch deck"),
                    (0, "otto", Otto, "Rehearsal in the Rain", "The last rehearsal, and the sky has other plans.", "Cover the food stalls", "Dry the costumes"),
                    (2, "zora", Zora, "Blackwell's Bigger Fair", "A second fair opens down the road. It's Blackwell's.", "Fly a banner balloon", "Raise a bigger gate"),
                    (3, "zora", Zora, "Opening Night", "The governor is coming, and so is Blackwell.", "Feed the governor's party", "Feed the whole town"),
                }),
            Season("highwater", "High Water", "Spring melt has the river over its banks. Hold the levees and keep the town dry.",
                "Flood Works", 0x2E8C8A, "ev_clay", "ev_bricks", "ev_skiffs", "ev_crocks", "coal", "timber", "grain", new[]
                {
                    (3, "joss", Joss, "Hold the West Bank", "The levee is weeping. It will not weep for long.", "Double the wall", "Fire the pumps"),
                    (2, "ines", Ines, "The Mail Must Float", "The post office is an island this morning.", "Raise the front steps", "Feed the mail crew"),
                    (0, "ines", Ines, "The Drowned Road", "The north road is under four feet of river.", "Brick the culvert", "Plank the crossing"),
                    (1, "ines", Ines, "Boats for Low Street", "Families are waiting on their roofs.", "Launch more boats", "Carry food to the roofs"),
                    (4, "joss", Joss, "Save the Seed Barn", "Next year's whole harvest is sitting in one barn.", "Row the seed out", "Dry the seed"),
                    (3, "ines", Ines, "The Loose Barge", "Sixty tons of barge slipped its rope in the night.", "Brace the pier", "Lay a log boom"),
                    (2, "joss", Joss, "Supper on the Levee", "Two hundred shovels and not one hot meal.", "Cook for the night shift", "Keep the fires going"),
                    (0, "ines", Ines, "The Island School", "The schoolhouse hill has water on every side.", "Row them home", "Send up supper"),
                    (1, "joss", Joss, "The Night Watch", "Someone has to watch the wall until the crest comes.", "Hot supper for the watch", "Light the whole bank"),
                    (4, "ines", Ines, "The Crest", "The river peaks tonight.", "Man the rescue line", "Brace the bridge"),
                }),
            Season("bonerush", "The Bone Rush", "A flood cut open the red canyon and something enormous looked out. Get it to the museum before Blackwell does.",
                "Field Workshop", 0xC98A3A, "ev_plaster", "ev_jackets", "ev_casts", "ev_fossils", "grain", "coal", "timber", new[]
                {
                    (2, "wren", Wren, "A Tooth in the Wall", "One tooth, as long as your hand.", "Wrap the jaw", "Feed the diggers"),
                    (3, "tobias", Tobias, "What the Rain Uncovered", "One night of rain, and now there are more of them.", "Cover the new bones", "Roof the dig"),
                    (1, "tobias", Tobias, "Front Page News", "The paper wants proof, and so does the bank.", "Wrap the ribs", "Run the presses"),
                    (0, "wren", Wren, "The Missing Leg", "She has one leg here and one leg somewhere else.", "Cast the footprints", "Shore up the trench"),
                    (4, "tobias", Tobias, "The Man Who Said Cow", "A famous expert from the east says she is a cow.", "Send him a cast", "Host the doubters"),
                    (2, "wren", Wren, "The Nest", "Eleven round stones, in a ring. They are not stones.", "Wrap the eggs", "Keep the tent warm"),
                    (3, "tobias", Tobias, "Claim Jumpers", "Someone moved the survey stakes in the night.", "Crate the skull", "Lay a night's supplies"),
                    (1, "wren", Wren, "Crossing the Canyon", "She has to cross a canyon to reach the railroad.", "Brace the long bones", "Build the loading ramp"),
                    (0, "tobias", Tobias, "The Midnight Train", "The Syndicate plans to stop our train. We planned too.", "Load decoy crates", "Feed the night guard"),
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

        public static int Rounds { get { return (SeasonDays + RoundDays - 1) / RoundDays; } }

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
