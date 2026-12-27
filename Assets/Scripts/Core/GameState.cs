using System;
using System.Collections.Generic;

namespace Ironhorse.Core
{
    // All persistent state. Kept to plain public fields and Lists so Unity's JsonUtility
    // (and any other serializer) can round-trip it. No dictionaries, no properties.

    [Serializable]
    public class GameState
    {
        public int version = 1;
        public string townName = "Dry Creek";
        /// <summary>Story beats already shown (see StoryContent), so each plays once per save.</summary>
        public List<string> storySeen = new List<string>();
        /// <summary>Chapter rewards already claimed (ChapterContent ids).</summary>
        public List<string> chaptersClaimed = new List<string>();
        public int coins;
        public int nuggets;
        /// <summary>Wrenches in the toolbox: one gives an engine or a truck back 25 durability (GameSession.Wear).</summary>
        public int wrenches = 3;
        public int xp;
        public int level = 1;
        public int warehouseLevel = 1;
        /// <summary>Platforms laid at the station (0 in saves from before platforms were laid one at a time).</summary>
        public int platforms;
        /// <summary>When the track crew finishes the next platform (0 = no work under way).</summary>
        public double platformReadyAt;
        public int unlockedPlots;
        public int nextUid = 1;
        public int rngSeed;
        public int rngCounter;
        public double createdAt;
        public double lastSavedAt;
        public double nextContractAt;

        public List<ResourceAmount> inventory = new List<ResourceAmount>();
        public List<TrainState> trains = new List<TrainState>();
        public List<WagonState> wagons = new List<WagonState>();
        public List<BuildingState> buildings = new List<BuildingState>();
        public List<ContractState> contracts = new List<ContractState>();
        public List<GoalProgress> goals = new List<GoalProgress>();
        // Monetization
        public int fuel = -1;               // -1 = fill to max on first load
        public double fuelAt;               // last time fuel was settled
        public List<string> ownedProducts = new List<string>();
        public List<string> transactions = new List<string>();
        /// <summary>Nugget packs, passes and the like paid for on this railroad (from 2.0): they follow the player to a cloud copy.</summary>
        public List<PaidItem> paid = new List<PaidItem>();
        /// <summary>Store purchases opened on this device whose reward isn't saved yet (see ReconcilePurchases).</summary>
        public List<PendingPurchase> pendingPurchases = new List<PendingPurchase>();
        public List<string> offerPurchases = new List<string>();
        public int passSeason = -1;
        public int passXp;
        /// <summary>Season Pass XP earned this season without the tier cap: the season leaderboard's score.</summary>
        public int seasonScore;
        public bool passPremium;
        public List<int> passClaimedFree = new List<int>();
        public List<int> passClaimedPremium = new List<int>();
        public int adDay = -1;
        public List<ResourceAmount> adCounts = new List<ResourceAmount>();
        public double lastOfferShownAt;

        // Gameplay depth
        public int hiredCrew;
        public List<ResourceAmount> blueprints = new List<ResourceAmount>();
        public List<ProjectProgress> projects = new List<ProjectProgress>();
        /// <summary>Road and river vehicles that carry goods out to territory projects (see GameSession.Haulage.cs).</summary>
        public List<HaulerState> haulers = new List<HaulerState>();
        /// <summary>The free starter freight wagon has been handed out.</summary>
        public bool haulerGranted;
        public int taskSet;
        public List<int> taskBaselines = new List<int>();
        /// <summary>Per task in the current set: true when it was swapped for a repeatable fallback at set start.</summary>
        public List<bool> taskFallback = new List<bool>();

        // Daily hooks (see GameSession.Hooks.cs)
        /// <summary>Consecutive paydays claimed; missing a day starts again at day 1.</summary>
        public int paydayStreak;
        /// <summary>Local day number of the last payday claimed (-1 = never).</summary>
        public int paydayLastDay = -1;
        /// <summary>Paydays claimed since <see cref="paydayKnown"/>, the last claimed day the server's calendar agreed with.</summary>
        public int paydayClaims, paydayKnown;
        /// <summary>Full 7-day weeks completed, which picks the next day-7 blueprint.</summary>
        public int paydayWeeks;
        public double nextExpressAt;
        public double nextEventAt;
        public List<MapEventState> events = new List<MapEventState>();
        /// <summary>Dispatches since the last mystery crate (a dry spell guarantees one).</summary>
        public int crateDry;
        public int cratesOpened;
        /// <summary>Local day of the last crate and how many have come that day (crates are capped per day).</summary>
        public int crateDay = -1;
        public int cratesToday;
        /// <summary>Every locomotive and wagon ever owned, for the Roundhouse album.</summary>
        public List<string> album = new List<string>();
        public List<string> albumClaimed = new List<string>();

        // Dispatcher's board (see GameSession.Daily.cs)
        public int dailyDay = -1;
        public List<DailyTask> dailyTasks = new List<DailyTask>();
        public int dailyPoints;
        public List<int> dailyChests = new List<int>();
        public int weeklyWeek = -1;
        public int weeklyPoints;
        public List<int> weeklyChests = new List<int>();
        // Engineers
        public List<EngineerState> engineers = new List<EngineerState>();
        // Traveling peddler
        public double peddlerUntil;
        public double nextPeddlerAt;
        public List<DealState> deals = new List<DealState>();
        // Full Steam combo
        public int comboCount;
        public double comboUntil;
        // Frontier curios
        public List<string> curios = new List<string>();
        public List<string> shelvesClaimed = new List<string>();
        // New territory charters: 1 for the first town, +1 for each charter
        public int territory = 1;
        public List<string> featsClaimed = new List<string>();
        /// <summary>The highest empire score reached: a new territory never takes a title away.</summary>
        public int empireBest;
        public int ledgerClaimed;
        /// <summary>Wagon works level by wagon kind.</summary>
        public List<ResourceAmount> wagonWorks = new List<ResourceAmount>();
        // Blackwell's race: the week it counts for, loads unloaded in it, and a won week's prize waiting
        public int raceWeek, raceScore, raceGoal;
        /// <summary>Seconds the race runs for (a first race joined mid-week is shorter, and its goal smaller).</summary>
        public double raceSpan;
        public int racePrizes;
        // Founders' Day pledge: the day it was made, orders done before it, coins staked
        public int pledgeDay, pledgeFrom, pledgeStake;
        // Motor Age (see GameSession.Trucks.cs)
        public List<TruckState> trucks = new List<TruckState>();
        public List<DeliveryState> deliveries = new List<DeliveryState>();
        public double nextDeliveryAt;
        /// <summary>The free Dart Runabout that comes with the first Motor Garage has been given.</summary>
        public bool starterTruck;

        // Christmas on the Frontier (see GameSession.Christmas.cs)
        public ChristmasState christmas = new ChristmasState();
        public StoryState story = new StoryState();
        /// <summary>The last few seasons as they were left, and every season ever played: one that comes back (a clock set
        /// back) goes on from there, so nothing in it can be collected twice.</summary>
        public List<StoryState> storyPast = new List<StoryState>();
        public List<int> storyRuns = new List<int>();
        /// <summary>The latest time the server gave (unix seconds): the story calendar never goes back before it.</summary>
        public double serverSeen;
        /// <summary>The online leaderboard (Race.cs): this railroad's key and name on it, and finished rounds awaiting their place.</summary>
        public string raceKey = "";
        public string raceName = "";
        public List<RaceDue> raceDue = new List<RaceDue>();

        public Stats stats = new Stats();
        public Settings settings = new Settings();
    }

    /// <summary>The story season being played (Stories.cs). The medallions and the works' level carry over; the rest starts over.</summary>
    [Serializable]
    public class StoryState
    {
        /// <summary>Which two-week slot this progress belongs to (-1 = never joined).</summary>
        public int run = -1;
        /// <summary>The player's level when the season began: sets the coin prices in the works for all of it.</summary>
        public int level;
        public int medals;
        public int renown;
        /// <summary>The three-day ranking round being played, and the renown earned in it.</summary>
        public int round;
        public int roundRenown;
        /// <summary>The server has this round's score, so its place is the server's to give.</summary>
        public bool filed;
        /// <summary>Rounds already settled this season; none pays twice.</summary>
        public int paidRounds;
        /// <summary>The place last seen on the online board this round: leaving the board can't better it.</summary>
        public int seen;
        public bool premium;
        public List<int> claimedFree = new List<int>();
        public List<int> claimedPremium = new List<int>();
        public List<ProjectProgress> chapters = new List<ProjectProgress>();
        public List<ResourceAmount> shop = new List<ResourceAmount>();
        /// <summary>Upgrades fitted in this season's works, by id (Stories.Upgrade), and those being fitted.</summary>
        public List<ResourceAmount> upgrades = new List<ResourceAmount>();
        public List<WorksJob> fitting = new List<WorksJob>();
        public int extraSlots;
        /// <summary>Batches made since the works was last in full repair, as it stood at <see cref="usedAt"/>.</summary>
        public int used;
        public double usedAt;
        public List<WorksJob> jobs = new List<WorksJob>();
        /// <summary>What the ranking round or season that just ended paid out (heading, title, lines), until the player has seen it.</summary>
        public string report = "";
    }

    [Serializable]
    public class WorksJob
    {
        public string productId;
        /// <summary>Goods the batch comes out as, settled when it is started.</summary>
        public int amount;
        public double startsAt;
        public double endsAt;
    }

    /// <summary>This Christmas's event progress. Starts over each year (see <see cref="year"/>).</summary>
    [Serializable]
    public class ChristmasState
    {
        /// <summary>The Christmas this progress belongs to (0 = never joined).</summary>
        public int year;
        /// <summary>Candy canes to spend at the Christmas Market.</summary>
        public int canes;
        /// <summary>Candy canes earned this Christmas, spent or not: they fill the Christmas Pass.</summary>
        public int earned;
        public bool premium;
        public List<int> claimedFree = new List<int>();
        public List<int> claimedPremium = new List<int>();
        /// <summary>Advent calendar doors opened (1..25).</summary>
        public List<int> advent = new List<int>();
        public List<WishState> wishes = new List<WishState>();
        public double nextWishAt;
        public int wishesGranted;
        public int presentsFound;
        public int sleighDay;    // local day Santa's sleigh was last caught (once a day)
        public int sleighsCaught;
        /// <summary>Christmas Market purchases: item id, how many bought.</summary>
        public List<ResourceAmount> market = new List<ResourceAmount>();
        /// <summary>This year's Christmas welcome card has been shown at least once (later launches show the reminder wording).</summary>
        public bool welcomed;
    }

    /// <summary>A townsperson's Christmas wish: one good from the warehouse, paid in candy canes and coins.</summary>
    [Serializable]
    public class WishState
    {
        public int uid;
        public string who = "";
        public string resourceId = "";
        public int amount;
        public int canes;
        public int coins;
        public int xp;
    }

    public enum DailyKind { Dispatch, Contracts, Produce, Collect, Passengers, Crates, Events, Rent, EarnCoins, ProjectDeliveries, TruckDeliveries }

    [Serializable]
    public class DailyTask
    {
        public DailyKind kind;
        public int count;
        /// <summary>The metric's value when the day started.</summary>
        public int baseline;
        public bool claimed;
    }

    [Serializable]
    public class EngineerState
    {
        public string id;
        /// <summary>0 until recruited.</summary>
        public int level;
        public int shards;
        /// <summary>Locomotive they ride (0 = in the bunkhouse).</summary>
        public int trainUid;
    }

    public enum DealKind { Goods, Parts, Blueprint, Shards, Fuel }

    /// <summary>One of the traveling peddler's offers.</summary>
    [Serializable]
    public class DealState
    {
        public DealKind kind;
        public string id = "";
        public int amount;
        public int coins;
        public int nuggets;
        public bool sold;
    }

    /// <summary>How a run is made: the timetable, the long way round, full throttle, or through bandit country.</summary>
    public enum RunKind { Standard, Scenic, Express, Risky }

    public enum MapEventKind { Traveler, GoldStrike, Tumbleweed, Bandits, Windfall, Present }

    /// <summary>Something happening on the map for a while: a traveler, a gold strike, tumbleweeds, bandits.</summary>
    [Serializable]
    public class MapEventState
    {
        public int uid;
        public MapEventKind kind;
        /// <summary>Outpost the gold strike or the bandits are at.</summary>
        public string destinationId = "";
        /// <summary>Random number the world uses to place it.</summary>
        public int spot;
        public double startsAt;
        public double expiresAt;
    }

    [Serializable]
    public class TrainState
    {
        public int uid;
        public string defId;
        public int level = 1;
        /// <summary>0 fresh .. 1 worn out, as it stood at <see cref="wearAt"/> (GameSession.Wear: time mends it).</summary>
        public float wear;
        public double wearAt;
        /// <summary>Durability upgrades bought: each is one more trip before it is worn out.</summary>
        public int durability;
        public string nickname;
        /// <summary>Empty when idle at the station.</summary>
        public string destinationId = "";
        public double departedAt;
        public double arrivesAt;
        public string cargoId = "";
        public int cargoAmount;
        /// <summary>Platform the train parks at (0..platforms-1).</summary>
        public int platform;
        /// <summary>A mystery crate rode home with this trip; it stays until tapped.</summary>
        public bool crate;
        /// <summary>Cargo bandits took on this trip (shown when it arrives).</summary>
        public int robbed;
        /// <summary>This trip went to a gold strike and brought home double.</summary>
        public bool boom;
        /// <summary>Full Steam bonus on this trip, in percent (0 = none).</summary>
        public int combo;
        /// <summary>A curio found on this trip, collected when the train gets home.</summary>
        public string curio = "";
        /// <summary>Cargo on this trip that earns XP: the normal load, without Full Steam, engineer or gold-strike
        /// extras (those pay in goods, not levels). -1 for trips from older saves: all of it counts.</summary>
        public int xpCargo = -1;
        /// <summary>The story season's raw material aboard, unloaded with the cargo.</summary>
        public int storyRaw;
        /// <summary>How this trip was run, and whether a risky one got through (told when it arrives).</summary>
        public RunKind run;
        public bool riskyClean;

        public bool IsIdle { get { return string.IsNullOrEmpty(destinationId); } }
    }

    /// <summary>A motor truck in the garage or out on a delivery.</summary>
    [Serializable]
    public class TruckState
    {
        public int uid;
        public string defId;
        public int level = 1;
        /// <summary>0 fresh .. 1 worn out, as it stood at <see cref="wearAt"/> (GameSession.Wear: time mends it).</summary>
        public float wear;
        public double wearAt;
        /// <summary>Durability upgrades bought: each is one more trip before it is worn out.</summary>
        public int durability;
        /// <summary>Garage bay it parks in (0..bays-1).</summary>
        public int bay;
        /// <summary>The delivery it's out on; uid 0 when it's in the garage (JsonUtility never leaves it null).</summary>
        public DeliveryState job = new DeliveryState();
        public double departedAt;
        public double returnsAt;

        public bool OnJob { get { return job != null && job.uid != 0; } }
    }

    /// <summary>An order on the local delivery board: one good for one customer, carried by truck.</summary>
    [Serializable]
    public class DeliveryState
    {
        public int uid;
        public string customerId = "";
        public string resourceId = "";
        public int amount;
        public int rewardCoins;
        public int rewardXp;
        public List<ResourceAmount> rewardParts = new List<ResourceAmount>();
    }

    [Serializable]
    public class WagonState
    {
        public int uid;
        public string defId;
        /// <summary>0 when sitting in the depot.</summary>
        public int trainUid;
        /// <summary>Order in the consist.</summary>
        public int slot;
    }

    [Serializable]
    public class BuildingState
    {
        public int uid;
        public string defId;
        public int plot;
        public int level = 1;
        public double builtAt;
        /// <summary>Construction finishes at this time.</summary>
        public double readyAt;
        /// <summary>Residential: time rent was last collected.</summary>
        public double lastCollectAt;
        /// <summary>Production: 0 when idle.</summary>
        /// <summary>Legacy single-batch production (migrated into <see cref="queue"/> on load).</summary>
        public double productionEndsAt;
        public int productionBatches;
        /// <summary>Conveyor of production jobs, one batch each, running back to back.</summary>
        public List<ProductionJob> queue = new List<ProductionJob>();
        /// <summary>Conveyor slots bought with nuggets.</summary>
        public int extraSlots;
    }

    [Serializable]
    public class ProductionJob
    {
        public double startsAt;
        public double endsAt;
    }

    [Serializable]
    public class HaulerState
    {
        public int uid;
        public string defId;
        public int level = 1;
        /// <summary>0 fresh .. 1 worn out, as it stood at <see cref="wearAt"/> (GameSession.Wear: time mends it).</summary>
        public float wear;
        public double wearAt;
        /// <summary>Durability upgrades bought: each is one more trip before it is worn out.</summary>
        public int durability;
        /// <summary>Project the current load is bound for (empty when the vehicle is in the yard).</summary>
        public string projectId = "";
        public string resourceId = "";
        public int amount;
        /// <summary>Which stage the load is for: it only counts toward that stage.</summary>
        public int stage;
        public double departedAt;
        public double arrivesAt;

        public bool IsIdle { get { return string.IsNullOrEmpty(projectId); } }
    }

    [Serializable]
    public class ProjectProgress
    {
        public string id;
        public int stage;
        public int delivered;
        public bool done;
        /// <summary>Story chapters: which of a stage's two needs was picked (0 = not yet).</summary>
        public int pick;
    }

    [Serializable]
    public class ContractState
    {
        public int uid;
        public string client;
        public List<ResourceAmount> requirements = new List<ResourceAmount>();
        public int rewardCoins;
        public int rewardXp;
        public int rewardNuggets;
        public List<ResourceAmount> rewardParts = new List<ResourceAmount>();
        /// <summary>Express telegram: a rush order that pays triple and disappears at <see cref="expiresAt"/>.</summary>
        public bool express;
        /// <summary>The day's rush order: double pay and nuggets, gone at local midnight (also outside the slots).</summary>
        public bool rush;
        public double expiresAt;
    }

    [Serializable]
    public class GoalProgress
    {
        public string goalId;
        public bool claimed;
    }

    [Serializable]
    public class PaidItem
    {
        public string productId, transactionId;
        /// <summary>When the purchase began (its marker's time; 0 = unknown): the store's two lists may name one payment by two ids.</summary>
        public double startedAt;

        public bool Same(PaidItem o)
        {
            return (!string.IsNullOrEmpty(transactionId) && transactionId == o.transactionId) || Began(o.productId, o.startedAt);
        }

        public bool Began(string product, double at) { return at > 0 && productId == product && startedAt == at; }
    }

    [Serializable]
    public class PendingPurchase
    {
        public string productId;
        public double startedAt;
        /// <summary>Purchases of this product paid since then that have been delivered.</summary>
        public int settled;
    }

    [Serializable]
    public class Stats
    {
        public int dispatches;
        public int contractsCompleted;
        public int coinsEarned;
        public int passengers;
        public int projectDeliveries;
        public int eventsDone;
        public int rentCollections;
        public int truckDeliveries;
        public int repairs;
        // Feats of the line (Standing.Feats)
        public int riskyClean, rushOrders, telegrams, specials, boomRuns, setRuns, expressRuns;
        public List<ResourceAmount> collected = new List<ResourceAmount>();
        public List<ResourceAmount> produced = new List<ResourceAmount>();
    }

    [Serializable]
    public class Settings
    {
        public bool music = true;
        public bool sfx = true;
        public bool haptics = true;
        public bool notifications = true; // local reminders (train arrivals, fuel, production)
        public bool tutorialDone;
        /// <summary>One-time feature tips already shown (after the first-launch guide).</summary>
        public List<string> tipsSeen = new List<string>();
        /// <summary>Graphics: 0 = automatic (battery saver on phones with little memory), 1 = full detail, 2 = battery saver.</summary>
        public int graphics;
        /// <summary>Send anonymous play statistics (sessions, levels, guide steps, purchases). Settings can turn it off.</summary>
        public bool shareStats = true;
        /// <summary>Race other players on the story leaderboard, under a made-up name.</summary>
        public bool onlineRace = true;
    }

    public static class ResourceListExt
    {
        public static int Get(this List<ResourceAmount> list, string id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].id == id) return list[i].amount;
            return 0;
        }

        public static void Change(this List<ResourceAmount> list, string id, int delta)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].id == id)
                {
                    var r = list[i];
                    r.amount += delta;
                    if (r.amount <= 0) list.RemoveAt(i); else list[i] = r;
                    return;
                }
            }
            if (delta > 0) list.Add(new ResourceAmount(id, delta));
        }

        public static int Total(this List<ResourceAmount> list)
        {
            int t = 0;
            for (int i = 0; i < list.Count; i++) t += list[i].amount;
            return t;
        }
    }
}
