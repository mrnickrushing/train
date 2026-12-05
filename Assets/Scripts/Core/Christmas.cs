using System;
using System.Collections.Generic;
using System.Linq;

namespace Ironhorse.Core
{
    /// <summary>An item in the Christmas Market, bought with candy canes. Stock is per Christmas.</summary>
    public sealed class MarketItemDef
    {
        public string Id;
        public string Name;
        public string Icon;
        public int Canes;
        public int Stock;
        /// <summary>What it gives at the player's level.</summary>
        public Func<int, Grant> Grant;
    }

    /// <summary>
    /// Content and tuning for Christmas on the Frontier: a December event (1st to 26th, local time) with its own
    /// currency (candy canes), a 25-tier Christmas Pass, an advent calendar, townsfolk's Christmas wishes, presents
    /// left around town, the Christmas Market and the Evergreen Express. Logic: GameSession.Christmas.cs.
    /// </summary>
    public static class Christmas
    {
        public const int Month = 12;
        /// <summary>The event runs from December 1 to the end of this day (local time).</summary>
        public const int LastDay = 26;
        /// <summary>Pass rewards and advent doors already earned can still be claimed until the end of this day.</summary>
        public const int ClaimUntilDay = 31;
        public const int UnlockLevel = 2;

        /// <summary>December 1 to 26 on this (local) date. The loading screen asks before a save is loaded.</summary>
        public static bool InSeason(DateTime local) { return local.Month == Month && local.Day <= LastDay; }

        /// <summary>The holiday locomotive: assembled from blueprints, or given on the premium track.</summary>
        public const string Loco = "evergreen";

        // Candy canes
        /// <summary>Every Season Pass XP point earned during the event also pays canes: 1 per this many XP (at least 1).</summary>
        public const int PassXpPerCane = 5;
        public const int DailyTaskCanes = 10;
        public static int CanesFor(int passXp) { return passXp <= 0 ? 0 : Math.Max(1, passXp / PassXpPerCane); }

        // Christmas Pass
        public const int Tiers = 25;
        public const int CanesPerTier = 120;
        public const int PremiumNuggets = 450;
        /// <summary>The premium track hands over the Evergreen Express at this tier.</summary>
        public const int PremiumLocoTier = 12;

        // Advent calendar: one door a day from December 1 to 25. Today's is free; a missed one costs nuggets or an advert.
        public const int AdventDays = 25;
        public const int AdventCatchUpNuggets = 10;

        // Christmas wishes
        public const int WishSlots = 3;
        /// <summary>A new wish arrives this long after one is granted or passed over.</summary>
        public const double WishGap = 40 * 60;

        // Presents left around town (a map event)
        public const int PresentWeight = 45;
        public const double PresentSeconds = 25 * 60;
        public static int PresentCanes(int level) { return 8 + level / 2; }
        public static int PresentCoins(int level) { return 40 + 20 * level; }

        /// <summary>Candy cane packs (real money): a little over one and four and a half tiers of the pass.</summary>
        public const int CanePackSmall = 150, CanePackLarge = 550;

        /// <summary>Catching Santa's sleigh as it crosses the night sky (once a day).</summary>
        public static Grant SleighReward(int level) { return new Grant { Canes = 40 + level, Coins = 150 + 50 * level, Nuggets = 5 }; }

        static List<Grant> _free, _premium;

        /// <summary>Free track: coins, fuel, wrenches, parts and five Evergreen blueprints (tiers 5, 10, 15, 20, 25).</summary>
        public static Grant FreeReward(int tier, int level)
        {
            if (tier % 5 == 0) return new Grant { BlueprintLoco = Loco, Blueprints = 1, Nuggets = tier == Tiers ? 25 : 0 };
            switch (tier % 4)
            {
                case 1: return new Grant { Coins = 400 + 120 * level + 60 * tier };
                case 2: return new Grant { Fuel = 30 };
                case 3: return new Grant { Wrenches = 1 };
                default: return new Grant { Resources = new[] { new ResourceAmount(level < 6 ? "rivets" : "bearings", 6 + tier / 3) } };
            }
        }

        /// <summary>Premium track: nuggets, blueprints, wrenches, the Evergreen Express at tier 12 and a big Christmas haul at 25.</summary>
        public static Grant PremiumReward(int tier, int level)
        {
            if (tier == PremiumLocoTier) return new Grant { LocomotiveId = Loco };
            if (tier == Tiers) return new Grant { Nuggets = 250, Wrenches = 5, BlueprintLoco = "thunderhead", Blueprints = 4 };
            if (tier % 6 == 0) return new Grant { BlueprintLoco = "silverarrow", Blueprints = 2, Nuggets = 20 };
            switch (tier % 3)
            {
                case 1: return new Grant { Nuggets = 15 + tier };
                case 2: return new Grant { Coins = 1500 + 300 * level + 150 * tier, Wrenches = 1 };
                default: return new Grant { Fuel = 60, Resources = new[] { new ResourceAmount(level < 6 ? "bearings" : "rods", 5 + tier / 4) } };
            }
        }

        /// <summary>Door 1..25 of the advent calendar. Christmas Day is the big one.</summary>
        public static Grant AdventReward(int day, int level)
        {
            if (day == AdventDays) return new Grant { Canes = 100, Nuggets = 50, BlueprintLoco = Loco, Blueprints = 2 };
            if (day == 24) return new Grant { Canes = 40, Nuggets = 25 };
            if (day % 6 == 0) return new Grant { Canes = 30, BlueprintLoco = Loco, Blueprints = 1 };
            switch (day % 5)
            {
                case 1: return new Grant { Canes = 25, Coins = 300 + 100 * level };
                case 2: return new Grant { Canes = 25, Fuel = 30 };
                case 3: return new Grant { Canes = 25, Wrenches = 1 };
                case 4: return new Grant { Canes = 25, Nuggets = 5 };
                default: return new Grant { Canes = 35 };
            }
        }

        public static readonly List<MarketItemDef> Market = new List<MarketItemDef>
        {
            new MarketItemDef { Id = "bp", Name = "Evergreen Express blueprint", Icon = null, Canes = 90, Stock = 6, Grant = l => new Grant { BlueprintLoco = Loco, Blueprints = 1 } },
            new MarketItemDef { Id = "wrench", Name = "Wrench", Icon = "tools", Canes = 50, Stock = 6, Grant = l => new Grant { Wrenches = 1 } },
            new MarketItemDef { Id = "fuel", Name = "Coal & water", Icon = "shop_fuel", Canes = 40, Stock = 10, Grant = l => new Grant { Fuel = 60 } },
            new MarketItemDef { Id = "coins", Name = "Christmas bonus", Icon = "shop_coins", Canes = 60, Stock = 8, Grant = l => new Grant { Coins = 1500 + 400 * l } },
            new MarketItemDef { Id = "parts", Name = "Workshop stocking", Icon = "bearings", Canes = 70, Stock = 5, Grant = l => new Grant { Resources = new[] { new ResourceAmount("bearings", 10), new ResourceAmount("rods", 4) } } },
            new MarketItemDef { Id = "nuggets", Name = "Stocking of nuggets", Icon = "shop_nuggets_2", Canes = 120, Stock = 6, Grant = l => new Grant { Nuggets = 15 } },
        };

        public static MarketItemDef MarketItem(string id) { return Market.FirstOrDefault(m => m.Id == id); }

        /// <summary>Townsfolk who send Christmas wishes.</summary>
        public static readonly string[] WishFolk =
        {
            "Widow Hargrove", "the schoolchildren", "Pastor Ellis", "Sheriff Boone", "Miss Abigail", "the orphans' home",
            "Doc Whitfield", "Old Man Pike", "the church choir", "Little Tommy", "the Delgado family", "Grandma Tilly",
        };

        /// <summary>Why someone wants this good for Christmas.</summary>
        public static string WishReason(string resourceId)
        {
            switch (resourceId)
            {
                case "timber": return "for the Yule log";
                case "coal": return "to keep the stove going";
                case "grain": return "to bake Christmas bread";
                case "cattle": return "for the Christmas feast";
                case "iron_ore": return "for new sleigh runners";
                case "mail": return "with letters from home";
                case "copper_ore": return "for the bell foundry";
                case "gold_ore": return "for a gold star on the tree";
                case "oil": return "for the lamps on Christmas Eve";
                case "planks": return "to build a sled";
                case "flour": return "for Christmas pies";
                case "provisions": return "for the Christmas dinner";
                case "steel": return "for new church bells";
                case "tools": return "for the toy workshop";
                case "copper_wire": return "to string up lights";
                case "gold_bars": return "for the church's new organ";
                case "fuel": return "for the stoves on Christmas Eve";
                default: return "for Christmas";
            }
        }
    }
}
