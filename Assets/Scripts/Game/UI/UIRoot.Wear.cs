using System;
using System.Collections.Generic;
using System.Linq;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironhorse.Game
{
    /// <summary>
    /// Durability and upgrades of everything that travels: the condition block on a card, the vehicle's own board (repair on
    /// the left, capacity and durability upgrades on the right) and the repair shop, where wrenches and springs are sold.
    /// </summary>
    public sealed partial class UIRoot
    {
        /// <summary>The durability block on a vehicle's card. Nothing is shown before wear begins.</summary>
        void ConditionRow(Transform p, float wear, int durability, Func<ActionResult> repair, Action open, int px = 34)
        {
            if (!S.WearOn) return;
            int rating = GameSession.Rating(wear), cost = GameSession.TripCost(durability);
            bool out_ = S.TripsLeft(wear, durability) <= 0;
            // One compact block: the rating and what a trip takes, the bar, then the two buttons side by side.
            var box = VBox(p, 6, 0, TextAnchor.UpperLeft, -1, 132);
            var head = HBox(box.transform, 8, 0, TextAnchor.MiddleLeft, -1, 38);
            UIKit.Size(T1(head.transform, "Durability " + rating + " / 100", 30, out_ ? BBad : BLabel, TextAnchor.MiddleLeft, true, UIKit.Heading).gameObject, -1, -1, 1);
            T(head.transform, out_ ? "rested in " + Fmt.Time(S.RestNeeded(wear, durability)) : "a trip takes " + cost, 26, out_ ? BBad : BLabel, TextAnchor.MiddleRight, true, UIKit.Heading);
            var bar = Track(box.transform, 14, out_ ? BBad : rating < cost * 2 ? BGold : BGood);
            UIKit.SetBar(bar, Mathf.Max(0.04f, 1 - wear));
            var row = HBox(box.transform, 8, 0, TextAnchor.MiddleLeft, -1, 66);
            UIKit.Size(RepairBtn(row.transform, wear, repair, -1, 66, px).gameObject, -1, 66, 1);
            UIKit.Size(Big(row.transform, "Improve", BBlue, open, -1, 66, true, px).gameObject, -1, 66, 1);
        }

        /// <summary>One wrench for so many points of durability; with none in hand, the way to one.</summary>
        Button RepairBtn(Transform p, float wear, Func<ActionResult> repair, float w, float h, int px)
        {
            if (wear < 0.02f) return Big(p, "Good as new", UIKit.Disabled, null, w, h, false, px);
            if (S.Wrenches > 0)
                return PriceBtn(p, (w > 300 ? "Repair +" : "+") + Mathf.Min(Balance.WrenchPoints, 100 - GameSession.Rating(wear)), UIKit.Green, t => UIKit.Icon(t, "wrench", h * 0.55f), "1", () => Result(repair(), Sfx.Build), w, h, true, px);
            return Big(p, "Get wrench", UIKit.Gold, OpenRepairShop, w, h, true, px);
        }

        // ================================================================ One vehicle

        enum VehicleKind { Train, Truck, Hauler }

        /// <summary>What the vehicle board shows, whatever it is.</summary>
        sealed class Vehicle
        {
            public string Name, Status, Unit = "";
            public Rarity Rarity;
            public Texture Art;
            public int Level, Durability, Load, NextLoad, MaxLoad, Coins;
            public bool Full;
            public float Wear;
            public ResourceAmount[] Pieces;
            public Func<ActionResult> Repair, Toughen, Upgrade;
        }

        VehicleKind _vehicleKind;
        int _vehicleUid;

        List<int> VehicleUids(VehicleKind k)
        {
            return k == VehicleKind.Train ? S.State.trains.Select(t => t.uid).ToList() : k == VehicleKind.Truck ? S.State.trucks.Select(t => t.uid).ToList() : S.State.haulers.Select(h => h.uid).ToList();
        }

        Vehicle VehicleOf(VehicleKind k, int uid)
        {
            if (k == VehicleKind.Train)
            {
                var t = S.Train(uid);
                if (t == null) return null;
                var d = GameDatabase.Locomotive(t.defId);
                Func<int, int> load = l => Mathf.RoundToInt(100 * Balance.LocoCapacityMultiplier(l));
                return new Vehicle
                {
                    Name = d.Name, Rarity = d.Rarity, Art = ModelIcons.Locomotive(d), Status = S.IsEnRoute(t) ? "On the line" : "At the station", Unit = "%",
                    Level = t.level, Durability = t.durability, Wear = S.WearOf(t), Full = t.level >= Balance.MaxLocoLevel,
                    Load = load(t.level), NextLoad = load(t.level + 1), MaxLoad = load(Balance.MaxLocoLevel), Coins = S.LocoUpgradeCoins(t), Pieces = S.LocoUpgradeResources(t),
                    Repair = () => S.RepairTrain(uid), Toughen = () => S.ToughenTrain(uid), Upgrade = () => S.UpgradeLocomotive(uid),
                };
            }
            if (k == VehicleKind.Truck)
            {
                var t = S.Truck(uid);
                if (t == null) return null;
                var d = Motor.Truck(t.defId);
                Func<int, int> load = l => (int)Math.Round(d.Capacity * Motor.LoadMultiplier(l));
                return new Vehicle
                {
                    Name = d.Name, Rarity = d.Rarity, Art = ModelIcons.Truck(d), Status = S.TruckOut(t) ? "Out on a delivery" : "In bay " + (t.bay + 1),
                    Level = t.level, Durability = t.durability, Wear = S.WearOf(t), Full = t.level >= Motor.MaxTruckLevel,
                    Load = load(t.level), NextLoad = load(t.level + 1), MaxLoad = load(Motor.MaxTruckLevel), Coins = S.TruckUpgradeCoins(t), Pieces = S.TruckUpgradeResources(t),
                    Repair = () => S.RepairTruck(uid), Toughen = () => S.ToughenTruck(uid), Upgrade = () => S.UpgradeTruck(uid),
                };
            }
            var h = S.Hauler(uid);
            if (h == null) return null;
            var hd = Haulage.Hauler(h.defId);
            return new Vehicle
            {
                Name = hd.Name, Rarity = hd.Rarity, Art = ModelIcons.Hauler(hd), Status = h.IsIdle ? "Ready to haul" : "Hauling to " + ShortName(DepthContent.Project(h.projectId)),
                Level = h.level, Durability = h.durability, Wear = S.WearOf(h), Full = h.level >= Haulage.MaxLevel,
                Load = Haulage.CapacityAt(hd, h.level), NextLoad = Haulage.CapacityAt(hd, h.level + 1), MaxLoad = Haulage.CapacityAt(hd, Haulage.MaxLevel), Coins = S.HaulerUpgradeCoins(h), Pieces = S.HaulerUpgradeResources(h),
                Repair = () => S.RepairHauler(uid), Toughen = () => S.ToughenHauler(uid), Upgrade = () => S.UpgradeHauler(uid),
            };
        }

        void OpenVehicle(VehicleKind kind, int uid)
        {
            var v = VehicleOf(kind, uid);
            if (v == null) return;
            _vehicleKind = kind; _vehicleUid = uid;
            CloseProjectSite();
            ShowBoard(v.Name, VehicleBoard);
        }

        void VehicleBoard(Transform body, Transform right)
        {
            var v = VehicleOf(_vehicleKind, _vehicleUid);
            if (v == null) { CloseWindow(); return; }
            _boardSub = "Level " + v.Level;
            Pill(right, t => UIKit.ResIcon(t, Balance.Springs, 46), Fmt.Num(S.Amount(Balance.Springs)), 34);
            Pill(right, t => UIKit.Icon(t, "wrench", 46), S.Wrenches.ToString(), 34);
            Big(right, "Repair shop", BBlue, OpenRepairShop, 290, 80, true, 38);

            var row = UIKit.Node("Row", body);
            UIKit.Stretch(row);
            Row(row, 12, new RectOffset(0, 0, 0, 0)).childForceExpandHeight = true;

            // The vehicle, its condition and the repair.
            var left = Box(row.transform, BDeep, -1, -1, "Vehicle");
            UIKit.Size(left.gameObject, -1, -1, 1);
            Stack(left.gameObject, 14, new RectOffset(18, 18, 18, 18), TextAnchor.UpperLeft);
            var art = Box(left.transform, RarityTop(v.Rarity), -1, -1, "Art");
            UIKit.Size(art.gameObject, -1, -1, 1, 1);
            if (v.Art != null) UIKit.Place(ModelIcons.Image(art.transform, v.Art, 760, 437).gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 437));
            var status = Pill(art.transform, null, v.Status, 28, Color.white, new Color(0.06f, 0.08f, 0.11f, 0.85f));
            Ignore(status);
            UIKit.Place(status, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -14), new Vector2(400, 50));
            var all = VehicleUids(_vehicleKind);
            if (all.Count > 1)
                foreach (int dir in new[] { -1, 1 })
                {
                    int to = all[(all.IndexOf(_vehicleUid) + dir + all.Count) % all.Count];
                    var b = Big(art.transform, dir < 0 ? "<" : ">", BBlue, () => OpenVehicle(_vehicleKind, to), 84, 100, true, 54);
                    Ignore(b.gameObject);
                    UIKit.Place(b.gameObject, new Vector2(dir < 0 ? 0 : 1, 0.5f), new Vector2(dir < 0 ? 0 : 1, 0.5f), new Vector2(-14 * dir, 0), new Vector2(84, 100));
                }
            int rating = GameSession.Rating(v.Wear), cost = GameSession.TripCost(v.Durability), trips = S.TripsLeft(v.Wear, v.Durability);
            var dur = HBox(left.transform, 14, 0, TextAnchor.MiddleLeft, -1, 52);
            T1(dur.transform, "Durability", 36, Color.white, TextAnchor.MiddleLeft, true);
            var bar = Track(dur.transform, 26, trips <= 0 ? BBad : rating < cost * 2 ? BGold : BGood);
            UIKit.Size(bar.transform.parent.gameObject, -1, 26, 1);
            UIKit.SetBar(bar, Mathf.Max(0.02f, 1 - v.Wear));
            T1(dur.transform, rating + " / 100", 38, trips <= 0 ? BBad : Color.white, TextAnchor.MiddleRight, true);
            var foot = HBox(left.transform, 14, 0, TextAnchor.MiddleLeft, -1, 88);
            string note = !S.WearOn ? "Wear starts at level " + Balance.WearFromLevel
                : trips <= 0 ? "Too worn for a trip. Rested in " + Fmt.Time(S.RestNeeded(v.Wear, v.Durability))
                : trips + (trips == 1 ? " trip" : " trips") + " left. " + (rating >= 100 ? "Good as new" : "Full repair by itself in " + Fmt.Time(v.Wear * Balance.WearMendSeconds));
            UIKit.Size(T1(foot.transform, note, 30, trips <= 0 ? BBad : BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading).gameObject, -1, -1, 1);
            RepairBtn(foot.transform, v.Wear, v.Repair, 370, 88, 40);

            // What it can be made into.
            var side = Box(row.transform, BCardDeep, 700, -1, "Improve");
            Stack(side.gameObject, 16, new RectOffset(26, 26, 22, 22), TextAnchor.UpperLeft);
            ImproveBlock(side.transform, "crate", _vehicleKind == VehicleKind.Train ? "Cargo and speed" : "Capacity", v.Load + v.Unit, v.MaxLoad + v.Unit, (float)v.Load / v.MaxLoad,
                v.Full, "+" + (v.NextLoad - v.Load) + v.Unit, v.Coins, v.Pieces, v.Upgrade);
            Box(side.transform, BLine, -1, 3, "Line");
            bool tough = v.Durability >= Balance.MaxDurability;
            ImproveBlock(side.transform, "springs", "Durability a trip takes", cost.ToString(), GameSession.TripCost(Balance.MaxDurability).ToString(), (float)v.Durability / Balance.MaxDurability,
                tough, tough ? "" : cost + " → " + GameSession.TripCost(v.Durability + 1), S.DurabilityCost(v.Durability), GameSession.DurabilityPieces(v.Durability), v.Toughen);
            Flex(side.transform);
        }

        void ImproveBlock(Transform p, string icon, string title, string now, string most, float share, bool full, string gain, int coins, ResourceAmount[] pieces, Func<ActionResult> improve)
        {
            var head = HBox(p, 12, 0, TextAnchor.MiddleLeft, -1, 58);
            UIKit.Icon(head.transform, icon, 54);
            UIKit.Size(T1(head.transform, title, 34, Color.white, TextAnchor.MiddleLeft, true).gameObject, -1, -1, 1);
            T1(head.transform, full ? now : now + "  (best " + most + ")", 36, full ? BGood : Color.white, TextAnchor.MiddleRight, true);
            UIKit.SetBar(Track(p, 20, BGold), share);
            if (full) { T1(p, "Fully upgraded", 32, BGood, TextAnchor.MiddleRight, true); return; }
            var need = HBox(p, 10, 0, TextAnchor.MiddleLeft, -1, 90);
            Pill(need.transform, t => UIKit.CoinIcon(t, 42), Fmt.Num(coins), 30, S.Coins >= coins ? Color.white : BBad, BTile);
            foreach (var r in pieces)
            {
                string id = r.id;
                Well(need.transform, 88, t => UIKit.ResIcon(t, id, 54), S.Amount(id) + "/" + r.amount, null, S.Amount(id) >= r.amount ? Color.white : BBad);
            }
            bool can = S.Coins >= coins && pieces.All(r => S.Amount(r.id) >= r.amount);
            Big(p, "Upgrade  " + gain, can ? UIKit.Green : UIKit.Disabled, () => Result(improve(), Sfx.Build), -1, 84, true, 40);
        }

        // ================================================================ Repair shop

        public void OpenRepairShop()
        {
            CloseProjectSite();
            ShowBoard("Repair shop", RepairShopBoard);
        }

        /// <summary>A free wrench for an advert, packs for nuggets and for money, and the works' own repair along the bottom.</summary>
        void RepairShopBoard(Transform body, Transform right)
        {
            Pill(right, t => UIKit.ResIcon(t, Balance.Springs, 46), Fmt.Num(S.Amount(Balance.Springs)), 34);
            Pill(right, t => UIKit.Icon(t, "wrench", 46), S.Wrenches.ToString(), 34);
            var col = UIKit.Node("Col", body);
            UIKit.Stretch(col);
            Stack(col, 14, new RectOffset(0, 0, 0, 0));
            var row = HBox(col.transform, 12, 0, TextAnchor.MiddleLeft, -1, -1, -1, 1);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;

            int left = S.AdsLeft(AdReward.Wrench);
            bool room = S.Wrenches < Balance.WrenchesHeld;
            RepairCard(row.transform, "Free wrench", "wrench", "wrench", 1, left <= 0 ? "Back tomorrow" : !room ? "Toolbox full" : left + " left today", "Free", BBlue, p =>
                Big(p, "Watch ad", UIKit.Green, () => Ads.Watch(AdReward.Wrench, 0, r => AdDone(AdReward.Wrench, r)), -1, 80, left > 0 && room && Ads.Current.Available, 34));
            RepairCard(row.transform, "Wrench pack", "wrench_few", "wrench", Balance.WrenchPack, "", null, default, p =>
                PriceBtn(p, "", Premium, t => UIKit.NuggetIcon(t, 44), Balance.WrenchPackNuggets.ToString(), () => Result(S.BuyWrench(true), Sfx.Coin), -1, 80, S.Nuggets >= Balance.WrenchPackNuggets, 40));
            RepairCard(row.transform, "Axle springs", "springs", "springs", Balance.SpringPack, "For durability", null, default, p =>
                PriceBtn(p, "", Premium, t => UIKit.NuggetIcon(t, 44), Balance.SpringPackNuggets.ToString(), () => Result(S.BuySprings(), Sfx.Coin), -1, 80, S.Nuggets >= Balance.SpringPackNuggets, 40));
            var art = new[] { "wrench_box", "wrench_crate", "wrench_stack" };
            var names = new[] { "Toolbox", "Crate", "Freight load" };
            for (int i = 0; i < Catalog.WrenchPacks.Length; i++)
            {
                string id = Catalog.WrenchPacks[i];
                RepairCard(row.transform, names[i], art[i], "wrench", Catalog.Product(id).Grant.Wrenches, "", i == Catalog.WrenchPacks.Length - 1 ? "Best value" : null, UIKit.Gold, p =>
                    Big(p, Store.PriceOf(id), UIKit.Green, () => BuyProduct(id), -1, 80, true, 38));
            }

            if (!S.StoryActive) return;
            int uses = S.WorksUses, now = S.WorksUsesLeft;
            Live(() => { if (S.WorksUsesLeft != now) _dirty = true; });
            var strip = Box(col.transform, BCardDeep, -1, 116, "Works");
            Row(strip.gameObject, 16, new RectOffset(24, 18, 12, 12), TextAnchor.MiddleLeft);
            T1(strip.transform, S.StorySeason.WorksName, 34, BGold, TextAnchor.MiddleLeft, true);
            Segs(strip.transform, uses, now, 0, 34);
            T1(strip.transform, now + " / " + uses, 38, now > 0 ? Color.white : BBad, TextAnchor.MiddleRight, true);
            Big(strip.transform, "Repair +1", now < uses && S.Wrenches > 0 ? UIKit.Green : UIKit.Disabled, () => Result(S.RepairWorks(), Sfx.Build), 270, 88, true, 40);
            Big(strip.transform, "Workshop", BBlue, () => OpenWorks(), 250, 88, true, 38);
        }

        void RepairCard(Transform p, string title, string art, string unit, int amount, string note, string tag, Color tagColor, Action<Transform> buy)
        {
            var card = Box(p, BCardDeep, -1, -1, title);
            UIKit.Size(card.gameObject, -1, -1, 1);
            Stack(card.gameObject, 10, new RectOffset(16, 16, 16, 16), TextAnchor.UpperCenter);
            T1(card.transform, title, 32, Color.white, TextAnchor.MiddleCenter, true);
            var plate = Box(card.transform, tag != null ? tagColor : new Color(0, 0, 0, 0), -1, 46, "Tag");
            if (tag != null) UIKit.Stretch(T1(plate.transform, tag, 28, Color.white, TextAnchor.MiddleCenter, true).gameObject);
            var pic = HBox(card.transform, 0, 0, TextAnchor.MiddleCenter, -1, -1, -1, 1);
            UIKit.Icon(pic.transform, art, 210);
            T1(card.transform, note, 26, BLabel, TextAnchor.MiddleCenter, false, UIKit.Heading);
            var n = HBox(card.transform, 0, 0, TextAnchor.MiddleCenter, -1, 60);
            Pill(n.transform, t => UIKit.Icon(t, unit, 46), amount.ToString(), 38, null, BTile);
            buy(card.transform);
        }
    }
}
