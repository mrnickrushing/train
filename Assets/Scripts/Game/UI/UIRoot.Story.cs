using System;
using System.Collections.Generic;
using System.Linq;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironhorse.Game
{
    /// <summary>
    /// Story seasons on screen: the HUD banner, the season board (overview, pass, shop, leaderboard), the Story tab of the
    /// contract board, and the cards that announce a season, a chapter and a season's results. The works is in
    /// UIRoot.Works.cs, deliveries in UIRoot.Haulage.cs, the rules in Core/GameSession.Stories.cs.
    /// </summary>
    public sealed partial class UIRoot
    {
        string _storyTab = "overview";
        GameObject _storyBanner;
        string _storyBannerFor;
        Text _storyTimer, _storyBadge;
        bool _storyQueued;

        static Texture2D StoryArt(string id) { return Resources.Load<Texture2D>("UI/Story/" + id); }
        static Color SeasonColor(StorySeasonDef s) { return Palette.Hex(s.Accent); }
        static string EmblemOf(StorySeasonDef s) { return "emblem_" + s.Id; }

        static GameObject MedalIcon(Transform t, float size) { return UIKit.Icon(t, "medallion", size); }
        static GameObject RenownIcon(Transform t, float size) { return UIKit.Icon(t, "renown", size); }

        // ================================================================ HUD

        /// <summary>Bottom right: the season's art, emblem and time left. Rebuilt when the season changes.</summary>
        void RefreshStoryHud()
        {
            string want = S.StoryActive ? S.StorySeason.Id : null;
            if (want != _storyBannerFor)
            {
                _storyBannerFor = want;
                if (_storyBanner != null) Destroy(_storyBanner);
                _storyBanner = want == null ? null : BuildStoryBanner(S.StorySeason);
            }
            if (want == null) return;
            _storyTimer.text = "Ends in " + Fmt.Time(S.StoryEndsIn);
            int n = S.StoryClaimable + S.OpenChapters.Count(c => StoryDirector.Instance != null && StoryDirector.Instance.IsNew(c.Def.Id));
            _storyBadge.text = n.ToString();
            _storyBadge.transform.parent.gameObject.SetActive(n > 0);
            if (!_storyQueued && StoryNews() != null) { _storyQueued = true; _welcome.Enqueue(ShowStoryNews); }
        }

        GameObject BuildStoryBanner(StorySeasonDef season)
        {
            var slot = UIKit.Node("StoryBanner", _safe);
            UIKit.Place(slot, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 16), new Vector2(300, 168));
            var frame = UIKit.KitImage(slot.transform, "tile_dark", "Frame");
            UIKit.Anchor(frame.gameObject, Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(0, -20));
            HudShadow(frame.gameObject);
            var photo = Photo(frame.transform, StoryArt("key_" + season.Id), -1, -1);
            UIKit.Anchor(photo.gameObject, Vector2.zero, Vector2.one, new Vector2(7, 7), new Vector2(-7, -7));
            Overlay(photo.transform, Fade(true), new Color(0.04f, 0.06f, 0.1f, 0.96f));
            var emblem = UIKit.Icon(slot.transform, EmblemOf(season), 124);
            if (emblem != null) UIKit.Place(emblem, new Vector2(0, 1), new Vector2(0, 1), new Vector2(-10, 10), new Vector2(124, 124));
            var name = T1(slot.transform, season.Name, 30, BGold, TextAnchor.MiddleCenter, true);
            UIKit.Anchor(name.gameObject, Vector2.zero, new Vector2(1, 0), new Vector2(12, 42), new Vector2(-12, 80));
            _storyTimer = T1(slot.transform, "", 24, Color.white, TextAnchor.MiddleCenter, true);
            UIKit.Anchor(_storyTimer.gameObject, Vector2.zero, new Vector2(1, 0), new Vector2(12, 12), new Vector2(-12, 44));
            _storyBadge = UIKit.Badge(frame.transform, "", UIKit.Red);
            var hit = slot.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            Clickable(slot, () => OpenStory());
            return slot;
        }

        // ================================================================ Season board

        public void OpenStory(string tab = null)
        {
            if (!S.StoryActive) { Toast("Story seasons open at level " + Stories.UnlockLevel + ".", false); return; }
            if (tab != null) _storyTab = tab;
            ShowBoard(S.StorySeason.Name, StoryBoard);
        }

        void StoryBoard(Transform body, Transform right)
        {
            if (!S.StoryActive || _windowTitle != S.StorySeason.Name) { CloseWindow(); return; }
            var season = S.StorySeason;
            Pill(right, t => MedalIcon(t, 50), Fmt.Num(S.State.story.medals), 34);
            Pill(right, t => RenownIcon(t, 50), Fmt.Num(S.State.story.renown), 34);
            var ends = Pill(right, tr => ClockIcon(tr, 40), "", 32);
            var et = ends.GetComponentInChildren<Text>();
            Action live = () => et.text = Fmt.Time(S.StoryEndsIn);
            live(); Live(live);

            var row = UIKit.Node("Row", body);
            UIKit.Stretch(row);
            Row(row, 12, new RectOffset(0, 0, 0, 0)).childForceExpandHeight = true;
            int claim = S.StoryClaimable;
            SideTabs(row.transform, 200, 168, new (string, Action<Transform>, bool, Action)[]
            {
                ("Overview", Ico(EmblemOf(season), 104), _storyTab == "overview", () => _storyTab = "overview"),
                ("Pass" + (claim > 0 ? " (" + claim + ")" : ""), Ico("renown", 96), _storyTab == "pass", () => _storyTab = "pass"),
                ("Shop", Ico("medallion", 92), _storyTab == "shop", () => _storyTab = "shop"),
                ("Ranking", Ico("nav_trains", 96), _storyTab == "rank", () => _storyTab = "rank"),
            });
            var holder = UIKit.Node("Holder", row.transform);
            UIKit.Size(holder, -1, -1, 1, 1);
            switch (_storyTab)
            {
                case "pass": StoryPass(holder.transform); break;
                case "shop": StoryShop(holder.transform); break;
                case "rank": StoryRanking(holder.transform, right); break;
                default: StoryOverview(holder.transform, season); break;
            }
        }

        // ---------------------------------------------------------------- overview

        void StoryOverview(Transform body, StorySeasonDef season)
        {
            _boardSub = "Two weeks only";
            var row = UIKit.Node("Row", body);
            UIKit.Stretch(row);
            Row(row, 12, new RectOffset(0, 0, 0, 0)).childForceExpandHeight = true;

            // The story over its own painting, what the season brings around the emblem, and what the pass pays.
            var main = Photo(row.transform, StoryArt("key_" + season.Id), -1, -1, new Color(0.72f, 0.74f, 0.8f));
            UIKit.Size(main.gameObject, -1, -1, 1, 1);
            var v = UIKit.Node("V", main.transform);
            UIKit.Stretch(v);
            Stack(v, 10, new RectOffset(22, 22, 14, 0), TextAnchor.UpperCenter);
            UIKit.Size(T(v.transform, "Story", 48, BGold, TextAnchor.MiddleCenter, true).gameObject, -1, 54);
            var tag = T(v.transform, season.Tagline, 33, Color.white, TextAnchor.UpperCenter, true, UIKit.Heading);
            UIKit.Size(tag.gameObject, -1, 80);
            var mid = HBox(v.transform, 0, 0, TextAnchor.MiddleCenter, -1, 262);
            var l = VBox(mid.transform, 10, 0, TextAnchor.MiddleCenter, -1, 262, 1);
            NewsCard(l.transform, "Medallions", "Spend them in the season shop", t => MedalIcon(t, 100), true);
            NewsCard(l.transform, "Renown", "Climbs the pass and the ranking", t => RenownIcon(t, 100), true);
            var em = UIKit.Icon(mid.transform, EmblemOf(season), 262);
            if (em != null) UIKit.Size(em, 250, 262);
            var r = VBox(mid.transform, 10, 0, TextAnchor.MiddleCenter, -1, 262, 1);
            string star = season.Products[2].Id;
            NewsCard(r.transform, "New goods", string.Join(", ", season.Products.Select(p => GameDatabase.Resource(p.Id).Name)), t => UIKit.ResIcon(t, star, 92), false);
            NewsCard(r.transform, "New material", GameDatabase.Resource(season.RawId).Name + " rides home on every train", t => UIKit.ResIcon(t, season.RawId, 92), false);
            Flex(v.transform);
            UIKit.Size(T(v.transform, "Pass Rewards", 36, BGold, TextAnchor.MiddleCenter, true).gameObject, -1, 44);
            var gold = Box(v.transform, Palette.Hex(0xD9A83A), -1, 172, "Prizes");
            Row(gold.gameObject, 10, new RectOffset(20, 20, 8, 8), TextAnchor.MiddleCenter).childForceExpandWidth = true;
            Prize(gold.transform, "Sundown Express plans", t => LocoArt(t, GameDatabase.Locomotive("sundown"), 230, 104));
            Prize(gold.transform, "Silver Arrow plans", t => LocoArt(t, GameDatabase.Locomotive("silverarrow"), 230, 104));
            Prize(gold.transform, "Wrenches", t => UIKit.Icon(t, "wrench", 104));
            Prize(gold.transform, "Nuggets and coins", t => UIKit.Icon(t, "shop_nuggets_1", 112));

            // Where to go next.
            var side = VBox(row.transform, 12, 0, TextAnchor.UpperLeft, 400);
            side.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            var cur = S.CurrentStoryChapter;
            var next = S.NextStoryChapter;
            var ch = Box(side.transform, BCard, -1, -1, "Contracts");
            UIKit.Size(ch.gameObject, -1, -1, 1, 1);
            Stack(ch.gameObject, 10, new RectOffset(18, 18, 14, 16), TextAnchor.UpperLeft);
            T1(ch.transform, "Contracts", 42, BGold, TextAnchor.MiddleLeft, true);
            var chRow = HBox(ch.transform, 14, 0, TextAnchor.MiddleLeft, -1, 110);
            var face = cur ?? season.Chapters[Mathf.Max(0, S.OpenChapters.Count() - 1)];
            FaceBadge(chRow.transform, face.Character, 104);
            var chText = VBox(chRow.transform, 2, 0, TextAnchor.MiddleLeft, -1, -1, 1);
            T1(chText.transform, cur != null ? "Chapter " + (cur.Index + 1) + " of " + season.Chapters.Length : "Up to date", 26, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            var cn = T(chText.transform, cur != null ? cur.Def.Name : "Every open chapter is finished", 32, Color.white, TextAnchor.UpperLeft, true);
            UIKit.Size(cn.gameObject, -1, 74);
            Big(ch.transform, cur != null ? "Go" : "View", BBlue, () => { if (cur != null) OpenProjectSite(cur.Def.Id); else { _ordersTab = "story"; OpenContracts(); } }, -1, 84, true, 42);
            Flex(ch.transform);
            if (next != null)
            {
                var nt = T1(ch.transform, "", 28, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
                Action live = () => nt.text = "Chapter " + (next.Index + 1) + " opens in " + Fmt.Time(S.ChapterOpensIn(next));
                live(); Live(live);
            }

            var fac = Box(side.transform, BCard, -1, -1, "Works");
            UIKit.Size(fac.gameObject, -1, -1, 1, 1);
            Stack(fac.gameObject, 10, new RectOffset(18, 18, 14, 16), TextAnchor.UpperLeft);
            T1(fac.transform, season.WorksName, 42, BGold, TextAnchor.MiddleLeft, true);
            var fp = Photo(fac.transform, StoryArt("room_" + season.Id), -1, 130);
            Overlay(fp.transform, Fade(true), new Color(0.1f, 0.13f, 0.2f, 0.6f));
            Flex(fac.transform);
            int ready = S.WorksReady;
            Big(fac.transform, ready > 0 ? "Collect (" + ready + ")" : "Go", ready > 0 ? UIKit.Gold : BBlue, () => OpenWorks(), -1, 84, true, 42);
        }

        static void NewsCard(Transform p, string title, string text, Action<Transform> icon, bool iconRight)
        {
            var b = Box(p, new Color(0.07f, 0.1f, 0.16f, 0.88f), -1, 126, title);
            UIKit.Size(b.gameObject, -1, 126, 1);
            Row(b.gameObject, 12, new RectOffset(16, 16, 8, 8), TextAnchor.MiddleCenter);
            if (!iconRight) icon(b.transform);
            var col = VBox(b.transform, 2, 0, TextAnchor.MiddleCenter, -1, -1, 1);
            var a = iconRight ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            T1(col.transform, title, 34, BGold, a, true);
            var tx = T(col.transform, text, 25, Color.white, iconRight ? TextAnchor.UpperRight : TextAnchor.UpperLeft, false, UIKit.Heading);
            tx.lineSpacing = 0.85f;
            UIKit.Size(tx.gameObject, -1, 66);
            if (iconRight) icon(b.transform);
        }

        static void Prize(Transform p, string name, Action<Transform> art)
        {
            var col = VBox(p, 2, 0, TextAnchor.MiddleCenter, -1, -1, 1);
            var a = HBox(col.transform, 0, 0, TextAnchor.MiddleCenter, -1, 112);
            art(a.transform);
            T1(col.transform, name, 27, Palette.Hex(0x2B1D08), TextAnchor.MiddleCenter, false, UIKit.Heading);
        }

        // ---------------------------------------------------------------- pass

        void StoryPass(Transform body)
        {
            _boardSub = "Season Pass";
            var row = UIKit.Node("Row", body);
            UIKit.Stretch(row);
            Row(row, 12, new RectOffset(0, 0, 0, 0)).childForceExpandHeight = true;
            bool prem = S.State.story.premium;

            var left = Box(row.transform, BCardDeep, 390, -1, "Premium");
            Stack(left.gameObject, 12, new RectOffset(18, 18, 16, 18), TextAnchor.UpperLeft);
            T1(left.transform, "Premium Pass", 42, BGold, TextAnchor.MiddleLeft, true);
            Perk(left.transform, t => UIKit.ResIcon(t, S.StorySeason.RawId, 62), "+" + Mathf.RoundToInt((Stories.PremiumRaw - 1) * 100) + "% material", "on every train");
            Perk(left.transform, t => UIKit.Icon(t, "tools", 62), "+" + Stories.PremiumUses + " durability", "at the " + S.StorySeason.WorksName);
            Perk(left.transform, t => LocoArt(t, GameDatabase.Locomotive("silverarrow"), 74, 44), "Gold track", "a second reward on every tier");
            Flex(left.transform);
            if (prem) Pill(left.transform, t => CheckBadge(t, 48), "Active", 36, BGood, BTile);
            else
            {
                UIKit.Size(T(left.transform, "Tiers you have already reached can be claimed at once.", 25, BLabel, TextAnchor.LowerLeft, false, UIKit.Heading).gameObject, -1, 60);
                PriceBtn(left.transform, "Unlock", UIKit.Gold, t => UIKit.NuggetIcon(t, 44), Fmt.Num(Stories.PremiumNuggets), () =>
                {
                    var r = S.BuyStoryPremium();
                    Result(r, Sfx.LevelUp);
                    if (r.Ok) Celebrations.Instance.Confetti();
                }, -1, 88, S.Nuggets >= Stories.PremiumNuggets, 38);
            }

            var panel = Box(row.transform, BDeep, -1, -1, "Track");
            UIKit.Size(panel.gameObject, -1, -1, 1, 1);
            Stack(panel.gameObject, 10, new RectOffset(14, 14, 12, 12), TextAnchor.UpperLeft);
            int tier = S.StoryTier;
            var head = HBox(panel.transform, 14, 0, TextAnchor.MiddleLeft, -1, 56);
            RenownIcon(head.transform, 56);
            var bar = Track(head.transform, 36, BGold);
            UIKit.Size(bar.transform.parent.gameObject, -1, 36, 1);
            int into = S.State.story.renown - tier * Stories.RenownPerTier;
            UIKit.SetBar(bar, tier >= Stories.Tiers ? 1 : into / (float)Stories.RenownPerTier);
            var bt = T(bar.transform.parent, tier >= Stories.Tiers ? "Every tier reached" : into + " / " + Stories.RenownPerTier + " renown to tier " + (tier + 1), 26, Color.white, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(bt.gameObject);
            if (!_scrollMemo.ContainsKey("spass")) _scrollMemo["spass"] = new Vector2(Mathf.Clamp01((tier - 1) / (float)(Stories.Tiers - 5)), 0);
            var list = Scroller(panel.transform, "spass", true, 10);
            float at = tier >= Stories.Tiers ? Stories.Tiers : S.State.story.renown / (float)Stories.RenownPerTier;
            for (int i = 1; i <= Stories.Tiers; i++)
            {
                var col = VBox(list, 8, 0, TextAnchor.UpperCenter, 216);
                col.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
                StoryCell(col.transform, i, true);
                PassRail(col.transform, i, Stories.Tiers, at, "renown");
                StoryCell(col.transform, i, false);
            }
            T1(panel.transform, "Story deliveries, batches from the works and full trains earn renown.", 26, BLabel, TextAnchor.MiddleCenter, false, UIKit.Heading);
        }

        static void Perk(Transform p, Action<Transform> icon, string title, string text)
        {
            var b = Box(p, BTile, -1, 100, title);
            Row(b.gameObject, 12, new RectOffset(12, 12, 6, 6), TextAnchor.MiddleLeft);
            var h = HBox(b.transform, 0, 0, TextAnchor.MiddleCenter, 78, 78);
            icon(h.transform);
            var col = VBox(b.transform, 0, 0, TextAnchor.MiddleLeft, -1, -1, 1);
            T1(col.transform, title, 32, Color.white, TextAnchor.MiddleLeft, true);
            T1(col.transform, text, 25, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
        }

        static readonly Color SPrem = Palette.Hex(0x6B4F1B), SPremOn = Palette.Hex(0xC08A22), SFree = Palette.Hex(0x3A4459), SFreeOn = Palette.Hex(0x4C6A9C), SDone = Palette.Hex(0x2B3345);

        void StoryCell(Transform p, int tier, bool premium)
        {
            var t0 = Stories.Tier(tier);
            var g = premium ? t0.Premium : t0.Free;
            bool claimed = (premium ? S.State.story.claimedPremium : S.State.story.claimedFree).Contains(tier);
            bool can = S.CanClaimStory(tier, premium), locked = premium && !S.State.story.premium;
            var cell = Box(p, claimed ? SDone : can ? (premium ? SPremOn : SFreeOn) : premium ? SPrem : SFree, 216, 212, "Cell");
            if (can) { var o = cell.gameObject.AddComponent<Outline>(); o.effectColor = BGold; o.effectDistance = new Vector2(3, -3); }
            Stack(cell.gameObject, 6, new RectOffset(8, 8, 12, 12), TextAnchor.MiddleCenter);
            var tiles = HBox(cell.transform, 0, 0, TextAnchor.MiddleCenter, -1, 110);
            GrantTiles(tiles.transform, g, ChristmasTileSize(g));
            var act = HBox(cell.transform, 0, 0, TextAnchor.MiddleCenter, -1, 62);
            if (claimed) CheckBadge(act.transform, 52);
            else if (can) Big(act.transform, "Claim", UIKit.Green, () => Result(S.ClaimStory(tier, premium), Sfx.Coin), 180, 62, true, 32);
            else if (locked) UIKit.Icon(act.transform, "lock", 48);
        }

        // ---------------------------------------------------------------- shop

        void StoryShop(Transform body)
        {
            _boardSub = "Season Shop";
            var panel = Box(body, BDeep, -1, -1, "Panel");
            UIKit.Stretch(panel.gameObject);
            Stack(panel.gameObject, 10, new RectOffset(14, 14, 12, 14), TextAnchor.UpperLeft);
            T1(panel.transform, "Chapters and pass tiers pay medallions. Leftover medallions stay with you for the next season.", 28, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            var cards = Scroller(panel.transform, "sshop", true, 14);

            int ads = S.AdsLeft(AdReward.Story);
            var free = StoryShopCard(cards, "Free medallions", t => MedalIcon(t, 190), "+" + Stories.AdMedals, ads > 0 ? ads + " left today" : "Back tomorrow", ads > 0);
            Big(free, "Watch", UIKit.Green, () => Ads.Watch(AdReward.Story, 0, r => AdDone(AdReward.Story, r)), -1, 84, ads > 0 && Ads.Current.Available, 40);

            foreach (var item in Stories.Shop)
            {
                string id = item.Id;
                int left = S.StoryStock(item);
                var g = item.Grant(S.StorySeason);
                bool raw = item.Icon == null;
                Action<Transform> art = t =>
                {
                    if (g.BlueprintLoco != null) LocoArt(t, GameDatabase.Locomotive(g.BlueprintLoco), 270, 130);
                    else if (raw) UIKit.ResIcon(t, S.StorySeason.RawId, 180);
                    else Ico(item.Icon, 190)(t);
                };
                var card = StoryShopCard(cards, raw ? GameDatabase.Resource(S.StorySeason.RawId).Name : item.Name, art, g.ToString(), left > 0 ? left + " of " + item.Stock + " left" : "Sold out", left > 0);
                bool can = left > 0 && S.State.story.medals >= item.Medals;
                PriceBtn(card, "Buy", can ? UIKit.Green : UIKit.Disabled, t => MedalIcon(t, 48), item.Medals.ToString(), () => Result(S.BuyStoryItem(id), Sfx.Coin), -1, 84, left > 0, 38);
            }
        }

        static Transform StoryShopCard(Transform p, string name, Action<Transform> art, string what, string stock, bool on)
        {
            var card = Box(p, on ? BCard : BCardDeep, 330, -1, name);
            Stack(card.gameObject, 10, new RectOffset(16, 16, 16, 16), TextAnchor.UpperCenter);
            T1(card.transform, name, 34, BGold, TextAnchor.MiddleCenter, true);
            var well = Box(card.transform, BTile, -1, 250, "Art");
            Row(well.gameObject, 0, new RectOffset(0, 0, 0, 0), TextAnchor.MiddleCenter);
            var rays = Overlay(well.transform, Rays(), new Color(1, 1, 1, on ? 0.5f : 0.1f));
            rays.preserveAspect = true;
            art(well.transform);
            UIKit.Size(T(card.transform, what, 30, Color.white, TextAnchor.MiddleCenter, true).gameObject, -1, 78);
            T1(card.transform, stock, 27, on ? BLabel : BBad, TextAnchor.MiddleCenter, false, UIKit.Heading);
            Flex(card.transform);
            return card.transform;
        }

        // ---------------------------------------------------------------- ranking

        void StoryRanking(Transform body, Transform right)
        {
            RaceWire.Look();
            var rows = S.RaceRows();
            _boardSub = "You are " + GameSession.Ordinal(rows.FindIndex(r => r.Me) + 1);
            var panel = Box(body, BDeep, -1, -1, "Panel");
            UIKit.Stretch(panel.gameObject);
            Stack(panel.gameObject, 8, new RectOffset(14, 14, 10, 12), TextAnchor.UpperLeft);
            var head = HBox(panel.transform, 14, 0, TextAnchor.MiddleLeft, -1, 54);
            T(head.transform, "Round " + (S.State.story.round + 1) + " of " + Stories.Rounds, 36, BGold, TextAnchor.MiddleLeft, true).horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Size(T1(head.transform, !S.State.settings.onlineRace ? "Every line here is run by the game. Turn on Online leaderboard in Settings to race players."
                : !S.RaceBoardIn ? "Waiting for the telegraph. Until it answers, every other line is run by the game."
                : rows.Any(r => r.Game) ? "Players start again from zero every " + Stories.RoundDays + " days. Lines marked Game fill the empty places."
                : "Every line here is a player. All start again from zero every " + Stories.RoundDays + " days.", 26, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading).gameObject, -1, -1, 1);
            var reset = Pill(head.transform, t => ClockIcon(t, 36), "", 28);
            var rt = reset.GetComponentInChildren<Text>();
            Action live = () => rt.text = "Resets in " + Fmt.Time(S.StoryRoundEndsIn);
            live(); Live(live);
            var list = Scroller(panel.transform, "srank", false, 8);
            var colours = new[] { 0x8C3B2Eu, 0x2F6F8Fu, 0xA8662Bu, 0x4E7A3Au, 0x6B4A86u, 0x3C5A7Au, 0x2F7A66u, 0x8A6A2Au };
            // Every line in order; the player's own row stays in view under the list when it is far down.
            int mine = rows.FindIndex(r => r.Me);
            for (int i = 0; i < rows.Count; i++) AddRow(list, i);
            if (mine >= 5) AddRow(panel.transform, mine);

            void AddRow(Transform into, int i)
            {
                var r = rows[i];
                var b = Box(into, r.Me ? Palette.Hex(0x4C6A9C) : BCard, -1, 92, r.Name);
                if (r.Me) { var o = b.gameObject.AddComponent<Outline>(); o.effectColor = BGold; o.effectDistance = new Vector2(3, -3); }
                Row(b.gameObject, 18, new RectOffset(18, 18, 6, 6), TextAnchor.MiddleLeft);
                var place = UIKit.KitImage(b.transform, i == 0 ? "round_gold" : i < 3 ? "round_brown" : "round_blue", "Place");
                UIKit.Size(place.gameObject, 68, 68);
                UIKit.Stretch(T(place.transform, (i + 1).ToString(), 36, Color.white, TextAnchor.MiddleCenter, true).gameObject);
                if (r.Me) FaceBadge(b.transform, "foreman", 72);
                else
                {
                    var disc = UIKit.Panel(b.transform, Palette.Hex(colours[r.Name.Sum(c => c) % colours.Length]), "Badge", UIKit.Circle);
                    disc.raycastTarget = false;
                    UIKit.Size(disc.gameObject, 72, 72);
                    UIKit.Stretch(T(disc.transform, string.Concat(r.Name.Split(' ').Where(w => char.IsLetter(w[0])).Take(2).Select(w => w[0])), 30, Color.white, TextAnchor.MiddleCenter, true).gameObject);
                }
                UIKit.Size(T1(b.transform, r.Name, 36, Color.white, TextAnchor.MiddleLeft, true).gameObject, -1, -1, 1);
                if (r.Game) UIKit.Size(T(b.transform, "Game", 26, BLabel, TextAnchor.MiddleRight, false, UIKit.Heading).gameObject, 90, 60);
                if (r.Me && S.State.settings.onlineRace) Big(b.transform, "New name", BBlue, () => { RaceWire.Rename(); _dirty = true; }, 200, 68, true, 28);
                Pill(b.transform, t => RenownIcon(t, 44), Fmt.Num(r.Score), 32);
                var g = HBox(b.transform, 0, 0, TextAnchor.MiddleRight, 380, 76);
                GrantTiles(g.transform, Stories.RankReward(i + 1), 72);
            }
        }

        // ================================================================ Contracts: Story tab

        void StoryChapters(Transform panel, Transform right)
        {
            var season = S.StorySeason;
            _boardSub = season.Name;
            var next = S.NextStoryChapter;
            if (next != null)
            {
                var timer = Pill(right, tr => ClockIcon(tr, 40), "", 30);
                var tt = timer.GetComponentInChildren<Text>();
                Action live = () => tt.text = "Next chapter in " + Fmt.Time(S.ChapterOpensIn(next));
                live(); Live(live);
            }
            Big(right, "Season", UIKit.Gold, () => OpenStory("overview"), 210, 76, true, 34);
            var cards = Scroller(panel, "story", true, 16);
            foreach (var c in season.Chapters.OrderBy(c => S.IsChapterOpen(c) && !S.Progress(c.Def.Id).done ? 0 : S.IsChapterOpen(c) ? 2 : 1)) ChapterCard(cards, c);
        }

        void ChapterCard(Transform p, ChapterStory c)
        {
            var def = c.Def;
            var pr = S.Progress(def.Id);
            bool open = S.IsChapterOpen(c);
            var card = Box(p, BCardDeep, 540, -1, "Chapter " + def.Id);
            Stack(card.gameObject, 10, new RectOffset(14, 14, 14, 16), TextAnchor.UpperLeft);

            // Who is asking, in front of the season's painting.
            var photo = Photo(card.transform, StoryArt("key_" + S.StorySeason.Id), -1, 166, open ? new Color(0.8f, 0.82f, 0.88f) : new Color(0.3f, 0.34f, 0.44f));
            var tex = StoryArt("char_" + c.Character);
            if (tex != null)
            {
                var who = UIKit.Node("Who", photo.transform).AddComponent<RawImage>();
                who.texture = tex;
                who.raycastTarget = false;
                if (!open) who.color = new Color(0.35f, 0.4f, 0.5f);
                float h = 620;
                UIKit.Place(who.gameObject, new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(-116, -10), new Vector2(h * tex.width / tex.height, h));
            }
            Overlay(photo.transform, Fade(false), new Color(0.08f, 0.11f, 0.17f, 0.85f));
            var st = T(photo.transform, pr.done ? "Finished" : open ? "Stage " + (pr.stage + 1) + " / " + def.Stages.Length : "Chapter " + (c.Index + 1), 30, BLabel, TextAnchor.UpperLeft, true, UIKit.Heading);
            UIKit.Anchor(st.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -54), new Vector2(-200, -12));
            var name = T(photo.transform, def.Name, 44, BGold, TextAnchor.UpperLeft, true);
            UIKit.Anchor(name.gameObject, Vector2.zero, Vector2.one, new Vector2(18, 10), new Vector2(-196, -52));
            if (pr.done) Float(CheckBadge(photo.transform, 60), new Vector2(0, 0), new Vector2(18, 14));

            if (!open)
            {
                var hold = VBox(card.transform, 10, 0, TextAnchor.MiddleCenter, -1, -1, -1, 1);
                UIKit.Icon(hold.transform, "lock", 96);
                T(hold.transform, def.Description, 30, BLabel, TextAnchor.MiddleCenter, false, UIKit.Heading);
                var t = T(hold.transform, "", 36, Color.white, TextAnchor.MiddleCenter, true);
                Action live = () => { double left = S.ChapterOpensIn(c); var first = S.ChapterWaitsFor(c); t.text = left > 0 || first == null ? "Opens in " + Fmt.Time(left) : "Finish chapter " + (first.Index + 1) + " first"; };
                live(); Live(live);
                return;
            }
            T1(card.transform, def.Description, 27, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            Segs(card.transform, def.Stages.Length, pr.done ? def.Stages.Length : pr.stage, 0, 14);
            if (pr.done)
            {
                Flex(card.transform);
                T(card.transform, "The chapter is closed. " + c.CharacterName + " sends their thanks.", 30, Color.white, TextAnchor.MiddleCenter, false, UIKit.Heading);
                Flex(card.transform);
                Big(card.transform, "Visit", UIKit.WoodLight, () => { CloseWindow(); if (ProjectSites.Instance != null) ProjectSites.Instance.Show(def.Id); }, -1, 88, true, 40);
                return;
            }

            bool choose = S.MustChoose(def, pr);
            var stage = S.StageOf(def, pr);
            if (choose)
            {
                var ask = Box(card.transform, UIKit.Parchment, -1, 116, "Choice");
                Row(ask.gameObject, 12, new RectOffset(12, 12, 8, 8), TextAnchor.MiddleCenter);
                UIKit.ResIcon(ask.transform, stage.ResourceId, 80);
                T(ask.transform, "or", 34, UIKit.InkSoft, TextAnchor.MiddleCenter).horizontalOverflow = HorizontalWrapMode.Overflow;
                UIKit.ResIcon(ask.transform, stage.Alt.ResourceId, 80);
                UIKit.Size(T(ask.transform, "Two needs, one load. You decide.", 28, UIKit.Ink, TextAnchor.MiddleLeft, false, UIKit.Heading).gameObject, -1, -1, 1);
            }
            else GoodsBox(card.transform, stage, pr.delivered + S.InFlight(def.Id), 122);

            var idle = S.State.haulers.Where(h => h.IsIdle && S.TripsLeft(h) > 0 && Haulage.TripSeconds(Haulage.Hauler(h.defId), Haulage.Route(def.Id)) > 0).ToList();
            var facts = HBox(card.transform, 10, 0, TextAnchor.MiddleLeft, -1, 48);
            T(facts.transform, "Haulers ready", 27, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading).horizontalOverflow = HorizontalWrapMode.Overflow;
            Pill(facts.transform, null, idle.Count.ToString(), 28, idle.Count > 0 ? BGood : BBad);
            if (idle.Count > 0) Pill(facts.transform, tr => ClockIcon(tr, 32), Fmt.Time(idle.Min(h => Haulage.TripSeconds(Haulage.Hauler(h.defId), Haulage.Route(def.Id)))), 28);
            Flex(card.transform);
            StageRewards(card.transform, stage);
            bool send = idle.Count > 0 || choose;
            Big(card.transform, choose ? "Choose" : "Go", send ? UIKit.Green : BBlue, () => OpenProjectSite(def.Id), -1, 88, true, 44);
        }

        /// <summary>The light goods panel of a delivery: icon, name, how much is still to come, a bar and what's in stock.</summary>
        void GoodsBox(Transform p, ProjectStage stage, int coming, float h)
        {
            int have = S.Amount(stage.ResourceId);
            var goods = Box(p, Palette.Hex(0x8D9BB3), -1, h, "Goods");
            Row(goods.gameObject, 12, new RectOffset(10, 12, 10, 10), TextAnchor.MiddleLeft);
            var art = Box(goods.transform, Color.white, h - 20, h - 20, "Art");
            Row(art.gameObject, 0, new RectOffset(0, 0, 0, 0), TextAnchor.MiddleCenter);
            UIKit.ResIcon(art.transform, stage.ResourceId, (h - 20) * 0.76f);
            var col = VBox(goods.transform, 4, 0, TextAnchor.MiddleLeft, -1, -1, 1);
            var top = HBox(col.transform, 6, 0, TextAnchor.MiddleLeft, -1, 34);
            UIKit.Size(T1(top.transform, GameDatabase.Resource(stage.ResourceId).Name, 28, Color.white, TextAnchor.MiddleLeft, true).gameObject, -1, -1, 1);
            Pill(top.transform, t => UIKit.Icon(t, "crate", 30), Fmt.Num(have), 24, have > 0 ? BGood : BBad);
            var line = Box(col.transform, Color.white, -1, h - 74, "Deliver");
            Stack(line.gameObject, 2, new RectOffset(12, 12, 4, 6), TextAnchor.MiddleLeft);
            var dl = HBox(line.transform, 6, 0, TextAnchor.MiddleLeft, -1, 34);
            UIKit.Size(T(dl.transform, "Deliver:", 30, Palette.Hex(0x1F2737), TextAnchor.MiddleLeft).gameObject, -1, -1, 1);
            T(dl.transform, Fmt.Num(Mathf.Max(0, stage.Amount - coming)), 32, Palette.Hex(0x1F2737), TextAnchor.MiddleRight).horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.SetBar(Track(line.transform, 14, BGreen), coming / (float)stage.Amount);
        }

        static void StageRewards(Transform p, ProjectStage stage)
        {
            var rw = HBox(p, 12, 0, TextAnchor.MiddleCenter, -1, 100);
            rw.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            if (stage.Renown > 0) RewardCell(rw.transform, t => RenownIcon(t, 60), stage.Renown.ToString());
            if (stage.Medals > 0) RewardCell(rw.transform, t => MedalIcon(t, 60), stage.Medals.ToString());
            if (stage.Coins > 0) RewardCell(rw.transform, t => UIKit.CoinIcon(t, 60), Fmt.Num(stage.Coins));
            if (stage.Xp > 0) RewardCell(rw.transform, t => UIDeco.XpIcon(t, 60), stage.Xp.ToString());
        }

        // ================================================================ News: last season's results, a new season, a new chapter

        /// <summary>What the player hasn't been told yet: "report", "season", a chapter id, or null.</summary>
        string StoryNews()
        {
            if (!S.StoryActive || !S.State.settings.tutorialDone) return null;
            if (!string.IsNullOrEmpty(S.State.story.report)) return "report";
            if (!S.State.storySeen.Contains("season_" + S.State.story.run)) return "season";
            var c = S.OpenChapters.LastOrDefault(x => x.Index > 0 && !S.State.storySeen.Contains("news_" + x.Def.Id) && !S.Progress(x.Def.Id).done);
            return c != null ? c.Def.Id : null;
        }

        void ShowStoryNews()
        {
            _storyQueued = false;
            string news = StoryNews();
            if (news == null) return;
            var season = S.StorySeason;
            if (news == "report")
            {
                var lines = S.State.story.report.Split('\n');
                NewsPage(season, lines[0], lines[1], string.Join("\n", lines.Skip(2)), null, "Collect", () => S.DismissStoryReport());
                return;
            }
            if (news == "season")
            {
                // The first chapter needs no card of its own; nor does one that opened before this player joined.
                S.State.storySeen.Add("season_" + S.State.story.run);
                foreach (var c in S.OpenChapters) S.State.storySeen.Add("news_" + c.Def.Id);
                NewsPage(season, "New story", season.Name, season.Tagline, season.Chapters[0].Character, "Begin", () => OpenStory("overview"));
                return;
            }
            var ch = Stories.Chapter(news);
            foreach (var open in S.OpenChapters) if (!S.State.storySeen.Contains("news_" + open.Def.Id)) S.State.storySeen.Add("news_" + open.Def.Id); // several opened while away: one page
            NewsPage(season, "Chapter " + (ch.Index + 1), ch.Def.Name, ch.Def.Description, ch.Character, "Go", () => OpenProjectSite(news));
        }

        /// <summary>A full-screen page over the season's painting: kicker, title, text, the character who has news, one button.</summary>
        void NewsPage(StorySeasonDef season, string kicker, string title, string text, string character, string button, Action go)
        {
            AudioManager.Play(Sfx.Bell);
            var dim = UIKit.Panel(_popupLayer, Color.black, "StoryNews");
            dim.sprite = null;
            UIKit.Stretch(dim.gameObject);
            _welcomeCard = dim.gameObject;
            var page = dim.gameObject;
            page.AddComponent<FadeIn>();
            var photo = Photo(dim.transform, StoryArt("key_" + season.Id), -1, -1);
            photo.sprite = null;
            UIKit.Stretch(photo.gameObject);
            Overlay(photo.transform, Fade(false), new Color(0.03f, 0.05f, 0.09f, 0.94f));
            Overlay(photo.transform, Fade(true), new Color(0.03f, 0.05f, 0.09f, 0.7f));
            var tex = character != null ? StoryArt("char_" + character) : null;
            if (tex != null)
            {
                var who = UIKit.Node("Who", dim.transform).AddComponent<RawImage>();
                who.texture = tex;
                who.raycastTarget = false;
                float h = 1380;
                UIKit.Place(who.gameObject, new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(-400, 900 - h), new Vector2(h * tex.width / tex.height, h));
            }
            var safe = UIKit.Node("Safe", dim.transform);
            UIKit.Stretch(safe);
            safe.AddComponent<SafeArea>();
            var col = VBox(safe.transform, 16, 0, TextAnchor.MiddleLeft);
            UIKit.Anchor(col, new Vector2(0, 0), new Vector2(0, 1), new Vector2(90, 60), new Vector2(1130, -60));
            var em = HBox(col.transform, 0, 0, TextAnchor.MiddleLeft, -1, 210);
            UIKit.Icon(em.transform, EmblemOf(season), 210);
            T(col.transform, kicker, 38, Color.white, TextAnchor.MiddleLeft, true, UIKit.Heading);
            T1(col.transform, title, 96, BGold, TextAnchor.MiddleLeft, true);
            T(col.transform, text, 38, Color.white, TextAnchor.UpperLeft, true, UIKit.Heading);
            var btns = HBox(col.transform, 18, 0, TextAnchor.MiddleLeft, -1, 120);
            Action close = () => { if (_welcomeCard == page) _welcomeCard = null; Destroy(page); };
            Big(btns.transform, button, UIKit.Green, () => { close(); go(); }, 380, 104, true, 50);
            if (button != "Collect") Big(btns.transform, "Later", UIKit.WoodLight, () => close(), 220, 104, true, 38);
            float i = 0;
            foreach (Transform child in col.transform) { var r = child.gameObject.AddComponent<RiseIn>(); r.Delay = 0.05f * i++; }
        }

        /// <summary>Fades a page in over a fifth of a second.</summary>
        sealed class FadeIn : MonoBehaviour
        {
            CanvasGroup _g;
            void Awake() { _g = gameObject.AddComponent<CanvasGroup>(); _g.alpha = 0; }
            void Update() { if (_g.alpha < 1) _g.alpha = Mathf.MoveTowards(_g.alpha, 1, Time.unscaledDeltaTime * 5); }
        }

        /// <summary>A line of a page arriving: fades and grows the last few percent into place after its delay.</summary>
        sealed class RiseIn : MonoBehaviour
        {
            public float Delay;
            CanvasGroup _g;
            float _t;
            void Awake() { _g = gameObject.AddComponent<CanvasGroup>(); _g.alpha = 0; }
            void Update()
            {
                if (_t >= 1) return;
                Delay -= Time.unscaledDeltaTime;
                if (Delay > 0) return;
                _t = Mathf.Min(1, _t + Time.unscaledDeltaTime / 0.26f);
                float e = 1 - Mathf.Pow(1 - _t, 4);
                _g.alpha = e;
                transform.localScale = Vector3.one * Mathf.Lerp(0.95f, 1, e);
            }
        }
    }
}
