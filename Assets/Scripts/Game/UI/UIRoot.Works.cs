using System;
using System.Linq;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironhorse.Game
{
    /// <summary>
    /// The season's works: products down the left, the chosen one's recipe beside them, and the workshop itself with its
    /// benches and durability on the right. The building on the map is World/StoryWorks.cs.
    /// </summary>
    public sealed partial class UIRoot
    {
        string _worksSel;

        public void OpenWorks(string productId = null)
        {
            if (!S.StoryActive) { Toast("The works opens at level " + Stories.UnlockLevel + ".", false); return; }
            if (productId != null) _worksSel = productId;
            CloseProjectSite();
            ShowBoard(S.StorySeason.WorksName, WorksBoard);
        }

        void WorksBoard(Transform body, Transform right)
        {
            if (!S.StoryActive) { CloseWindow(); return; }
            var season = S.StorySeason;
            var x = S.State.story;
            _boardSub = "Level " + x.worksLevel;
            var sel = season.Products.FirstOrDefault(p => p.Id == _worksSel) ?? season.Products[0];
            Pill(right, t => UIKit.Icon(t, "tools", 46), S.Wrenches.ToString(), 34);
            if (x.worksLevel < Stories.MaxWorksLevel)
            {
                int coins = Stories.WorksUpgradeCoins(x.worksLevel);
                var goods = S.WorksUpgradeGoods[0];
                bool enough = S.Amount(goods.id) >= goods.amount;
                Pill(right, t => UIKit.ResIcon(t, goods.id, 46), S.Amount(goods.id) + " / " + goods.amount, 34);
                PriceBtn(right, "Upgrade", BBlue, t => UIKit.CoinIcon(t, 42), Fmt.Num(coins), () => Result(S.UpgradeWorks(), Sfx.Build), 380, 80, S.Coins >= coins && enough, 36);
            }

            var row = UIKit.Node("Row", body);
            UIKit.Stretch(row);
            Row(row, 10, new RectOffset(0, 0, 0, 0)).childForceExpandHeight = true;

            // Products.
            var pick = Box(row.transform, BDeep, 170, -1, "Products");
            Stack(pick.gameObject, 10, new RectOffset(10, 10, 10, 10), TextAnchor.UpperCenter);
            foreach (var p in season.Products)
            {
                bool locked = x.worksLevel < p.WorksLevel, on = p == sel;
                var tile = Box(pick.transform, on ? BGold : BCard, 150, 150, "Product " + p.Id);
                tile.raycastTarget = true;
                Stack(tile.gameObject, 0, new RectOffset(4, 4, 6, 6), TextAnchor.MiddleCenter);
                var ic = UIKit.ResIcon(tile.transform, p.Id, locked ? 84 : 108);
                foreach (var tap in ic.GetComponentsInChildren<ResourceInfoTap>()) Destroy(tap); // the tile picks the product
                foreach (var g in ic.GetComponentsInChildren<Graphic>()) { g.raycastTarget = false; if (locked) g.color = new Color(0.35f, 0.4f, 0.5f); }
                if (locked) T1(tile.transform, "Level " + p.WorksLevel, 28, Color.white, TextAnchor.MiddleCenter, true);
                string id = p.Id;
                Clickable(tile.gameObject, () => { _worksSel = id; RebuildWindow(); });
            }

            WorksRecipe(row.transform, season, sel);
            WorksRoom(row.transform, season);
        }

        void WorksRecipe(Transform p, StorySeasonDef season, WorksProduct sel)
        {
            var res = GameDatabase.Resource(sel.Id);
            var card = Box(p, BCardDeep, 460, -1, "Recipe");
            Stack(card.gameObject, 12, new RectOffset(20, 20, 16, 18), TextAnchor.UpperLeft);
            T1(card.transform, res.Name, 44, BGold, TextAnchor.MiddleCenter, true);
            var made = Box(card.transform, BTile, -1, 146, "Made");
            Row(made.gameObject, 10, new RectOffset(16, 20, 8, 8), TextAnchor.MiddleLeft);
            UIKit.ResIcon(made.transform, sel.Id, 120);
            Flex(made.transform);
            var n = VBox(made.transform, 4, 0, TextAnchor.MiddleRight, 190);
            T1(n.transform, "×" + S.WorksBatch(sel), 58, Color.white, TextAnchor.MiddleRight, true);
            var have = HBox(n.transform, 0, 0, TextAnchor.MiddleRight, -1, 42);
            Pill(have.transform, t => UIKit.Icon(t, "crate", 32), Fmt.Num(S.Amount(sel.Id)), 26);

            // What the story asks for against what a batch makes: the reason to enlarge the works.
            var ch = S.CurrentStoryChapter;
            var stage = ch != null ? S.StageOf(ch.Def, S.Progress(ch.Def.Id)) : null;
            int level = S.State.story.worksLevel;
            bool ordered = stage != null && stage.ResourceId == sel.Id, small = ordered && stage.Amount > S.WorksBatch(sel);
            string next = level >= Stories.MaxWorksLevel || level < sel.WorksLevel ? "" : "Level " + (level + 1) + " makes ×" + sel.Batch(level + 1);
            string line = ordered ? "Order: " + stage.Amount + (next == "" ? "" : ".  " + next) : next;
            if (line != "") T1(card.transform, line, 28, small ? BGold : BLabel, TextAnchor.MiddleCenter);

            T(card.transform, "Requirements", 30, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            foreach (var i in sel.Recipe.Inputs)
            {
                string id = i.id;
                bool ok = S.Amount(id) >= i.amount;
                var need = Box(card.transform, BTile, -1, 92, "Need " + id);
                Row(need.gameObject, 10, new RectOffset(14, 10, 8, 8), TextAnchor.MiddleLeft);
                UIKit.ResIcon(need.transform, id, 68);
                UIKit.Size(T1(need.transform, S.Amount(id) + " / " + i.amount, 40, ok ? Color.white : BBad, TextAnchor.MiddleCenter, true).gameObject, -1, -1, 1);
                Big(need.transform, "+", BBlue, () => GetMore(id), 76, 72, true, 48);
            }
            Flex(card.transform);
            string why = S.CantProduceStory(sel);
            var time = HBox(card.transform, 8, 0, TextAnchor.MiddleLeft, -1, 46);
            UIKit.Size(T(time.transform, why != null && why.Contains("level") ? why : "Making time", 28, why != null && why.Contains("level") ? BBad : BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading).gameObject, -1, -1, 1);
            Pill(time.transform, t => ClockIcon(t, 34), Fmt.Time(S.WorksSeconds(sel)), 28);
            string pid = sel.Id;
            Big(card.transform, "Produce", why == null ? UIKit.Green : UIKit.Disabled, () => Result(S.ProduceStory(pid), Sfx.Build), -1, 92, true, 46);
        }

        void WorksRoom(Transform p, StorySeasonDef season)
        {
            var x = S.State.story;
            var room = Box(p, BDeep, -1, -1, "Room");
            UIKit.Size(room.gameObject, -1, -1, 1, 1);
            var photo = Photo(room.transform, StoryArt("room_" + season.Id), -1, -1);
            UIKit.Anchor(photo.gameObject, new Vector2(0, 0), Vector2.one, new Vector2(0, 190), Vector2.zero);
            photo.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Overlay(photo.transform, Fade(true), new Color(0.07f, 0.1f, 0.16f, 0.95f));

            var v = UIKit.Node("V", room.transform);
            UIKit.Stretch(v);
            Stack(v, 12, new RectOffset(22, 22, 0, 18), TextAnchor.LowerCenter);

            // Benches: jobs, free ones, one to buy, and those a higher works level opens.
            var benches = HBox(v.transform, 14, 0, TextAnchor.MiddleCenter, -1, 206);
            int slots = S.WorksSlots;
            const int most = Stories.BaseSlots + 3;
            for (int i = 0; i < most; i++)
            {
                var col = VBox(benches.transform, 8, 0, TextAnchor.UpperCenter, 158);
                col.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
                bool buy = i == slots && x.extraSlots == 0, shut = i > slots || (i == slots && !buy);
                var job = i < x.jobs.Count ? x.jobs[i] : null;
                bool done = job != null && job.endsAt <= S.Now;
                var box = Box(col.transform, done ? Palette.Hex(0x4B5A3C) : new Color(0.07f, 0.1f, 0.16f, 0.86f), 158, 142, "Bench");
                var rim = box.gameObject.AddComponent<Outline>();
                rim.effectColor = done ? BGood : new Color(0.72f, 0.77f, 0.85f, shut ? 0.35f : 0.9f);
                rim.effectDistance = new Vector2(3, -3);
                Stack(box.gameObject, 2, new RectOffset(6, 6, 6, 6), TextAnchor.MiddleCenter);
                var plate = Box(col.transform, BTile, 158, 48, "Plate");
                var label = T1(plate.transform, "Empty", 26, BLabel, TextAnchor.MiddleCenter, true);
                UIKit.Stretch(label.gameObject, 4);
                if (job != null)
                {
                    var ic = UIKit.ResIcon(box.transform, job.productId, 92);
                    foreach (var tap in ic.GetComponentsInChildren<ResourceInfoTap>()) Destroy(tap);
                    var bar = Track(box.transform, 12, BGreen);
                    Action live = () =>
                    {
                        double left = job.endsAt - S.Now;
                        label.text = left <= 0 ? "Ready" : S.Now < job.startsAt ? "Next" : Fmt.Time(left);
                        UIKit.SetBar(bar, Mathf.Clamp01((float)((S.Now - job.startsAt) / Math.Max(1, job.endsAt - job.startsAt))));
                    };
                    live(); Live(live);
                    if (done) { box.raycastTarget = true; Clickable(box.gameObject, () => Result(S.CollectWorks(), Sfx.Coin)); }
                }
                else if (buy)
                {
                    box.raycastTarget = true;
                    UIKit.Icon(box.transform, "lock", 58);
                    Pill(box.transform, t => UIKit.NuggetIcon(t, 36), Stories.SlotNuggets.ToString(), 28, S.Nuggets >= Stories.SlotNuggets ? Color.white : BBad);
                    label.text = "Add bench";
                    Clickable(box.gameObject, () => Result(S.BuyWorksSlot(), Sfx.Build));
                }
                else if (shut)
                {
                    UIKit.Icon(box.transform, "lock", 64);
                    label.text = i == most - 1 ? "Level 6" : "Level 3";
                }
            }

            // Durability: every batch takes one; it mends by itself or at once with a wrench.
            int uses = S.WorksUses, left_ = S.WorksUsesLeft;
            var dur = HBox(v.transform, 14, 0, TextAnchor.MiddleLeft, -1, 48);
            UIKit.Icon(dur.transform, "tools", 44);
            T(dur.transform, "Durability", 32, Color.white, TextAnchor.MiddleLeft, true, UIKit.Heading).horizontalOverflow = HorizontalWrapMode.Overflow;
            Segs(dur.transform, uses, left_, 0, 28);
            T(dur.transform, left_ + " / " + uses, 34, left_ > 0 ? Color.white : BBad, TextAnchor.MiddleRight, true).horizontalOverflow = HorizontalWrapMode.Overflow;

            var foot = HBox(v.transform, 12, 0, TextAnchor.MiddleLeft, -1, 92);
            var notes = VBox(foot.transform, 6, 0, TextAnchor.MiddleLeft, -1, -1, 1);
            var mend = T1(notes.transform, "", 28, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            Action tick = () => { double m = S.WorksMendsIn; mend.text = m <= 0 ? "In full repair" : "+1 in " + Fmt.Time(m); };
            tick(); Live(tick);
            T1(notes.transform, x.premium ? "Pass bonus: +" + Stories.PremiumUses : "Premium pass: +" + Stories.PremiumUses + " durability", 26, x.premium ? BGold : BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            if (S.WorksReady > 0) Big(foot.transform, "Collect", UIKit.Gold, () => Result(S.CollectWorks(), Sfx.Coin), 250, 88, true, 42);
            else if (x.jobs.Count > 0)
                PriceBtn(foot.transform, "Speed up", BBlue, t => UIKit.NuggetIcon(t, 40), S.WorksRushCost.ToString(), () => Result(S.RushWorks(), Sfx.Click), 300, 88, S.Nuggets >= S.WorksRushCost, 36);
            if (left_ < uses)
            {
                if (S.Wrenches > 0) Big(foot.transform, "Repair", BBlue, () => Result(S.RepairWorks(), Sfx.Build), 230, 88, true, 42);
                else PriceBtn(foot.transform, "Wrench", Premium, t => UIKit.NuggetIcon(t, 38), Balance.WrenchNuggets.ToString(), () => Result(S.BuyWrench(), Sfx.Coin), 290, 88, S.Nuggets >= Balance.WrenchNuggets, 34);
            }
        }

        /// <summary>The works' marker on the map: finished goods to collect, the batch under way, or the season's emblem.</summary>
        void WorksMarker()
        {
            var w = StoryWorks.Instance;
            var at = w != null ? w.PinAt : null;
            if (at == null || !S.StoryActive) return;
            var x = S.State.story;
            if (x.jobs.Count == 0) { string em = EmblemOf(S.StorySeason); ShowMarker(at.Value, em, h => UIKit.Icon(h, em, 72), null, -1, () => OpenWorks(), false); return; }
            var job = x.jobs[0];
            var made = S.StorySeason.Products.First(p => p.Id == job.productId);
            string id = job.productId;
            int ready = S.WorksReady;
            float done = ready > 0 ? -1 : Mathf.Clamp01((float)((S.Now - job.startsAt) / Math.Max(1, job.endsAt - job.startsAt)));
            ShowMarker(at.Value, "res:" + id, h => UIKit.ResIcon(h, id, 56), ready > 0 ? "+" + S.WorksBatch(made) * ready : null, done, () => { if (S.WorksReady > 0) Result(S.CollectWorks(), Sfx.Coin); else OpenWorks(); }, ready > 0);
        }
    }
}
