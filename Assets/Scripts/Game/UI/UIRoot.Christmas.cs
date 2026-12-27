using System;
using System.Linq;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironhorse.Game
{
    /// <summary>
    /// Christmas on the Frontier: the HUD button, the Christmas board (pass, advent calendar, wishes, market),
    /// the welcome card and presents around town. Logic: Core/GameSession.Christmas.cs.
    /// </summary>
    public sealed partial class UIRoot
    {
        static readonly Color Holly = Palette.Hex(0x1E5631);
        static readonly Color HollyDeep = Palette.Hex(0x143D23);
        static readonly Color Berry = Palette.Hex(0xB3202A);
        static readonly Color BerryDeep = Palette.Hex(0x6E1218);

        string _xmasTab = "pass";
        GameObject _xmasButton, _welcomeCard;
        bool _xmasGreeted, _xmasSeenLocked, _xmasQueued;
        Text _xmasBadge, _xmasTimer;

        // ================================================================ HUD

        /// <summary>A tile of its own at the bottom right, beside the Shop and above the story season's banner.</summary>
        void BuildChristmasButton()
        {
            var slot = UIKit.Node("ChristmasSlot", _safe);
            UIKit.Place(slot, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-206, 200), new Vector2(170, 180));
            UIKit.VStack(slot, 0, 0, TextAnchor.LowerCenter);
            _xmasBadge = SideButton(slot.transform, "Christmas", Berry, () => OpenChristmas(), t => Ico("xmas_tree", 110)(t), out _xmasTimer);
            _xmasButton = slot;
            _xmasButton.SetActive(false);
        }

        void RefreshChristmasHud()
        {
            if (_xmasButton == null) return;
            // A player who reaches the event while playing (level 2, tutorial done) gets the card then, not at the next launch.
            if (!S.ChristmasActive) _xmasSeenLocked = true;
            else if (_xmasSeenLocked && !_xmasGreeted && !_xmasQueued && S.State.settings.tutorialDone)
            {
                _xmasQueued = true;
                _welcome.Enqueue(MaybeWelcomeChristmas);
            }
            bool open = S.ChristmasOpen;
            if (_xmasButton.activeSelf != open) _xmasButton.SetActive(open);
            if (!open) return;
            int n = S.ChristmasClaimable;
            _xmasBadge.text = n.ToString();
            _xmasBadge.transform.parent.gameObject.SetActive(n > 0);
            _xmasTimer.text = S.ChristmasActive ? Fmt.Time(S.ChristmasEndsIn) : "CLAIM";
        }

        // ================================================================ Board

        public void OpenChristmas(string tab = null)
        {
            if (!S.ChristmasOpen) { Toast("Christmas on the Frontier comes back next December!", false); return; }
            if (tab != null) _xmasTab = tab;
            if (!S.ChristmasActive) _xmasTab = "pass";
            ShowBoard("Christmas", ChristmasBoard);
        }

        void ChristmasBoard(Transform body, Transform right)
        {
            if (!S.ChristmasOpen) { CloseWindow(); return; } // it ended while the board was open
            if (!S.ChristmasActive) _xmasTab = "pass";
            Pill(right, t => UIKit.Icon(t, "candy_cane", 46), Fmt.Num(S.Canes), 34, Color.white, BerryDeep);
            var ends = Pill(right, tr => ClockIcon(tr, 40), "", 30);
            var et = ends.GetComponentInChildren<Text>();
            Action live = () => et.text = S.ChristmasActive ? "Ends in " + Fmt.Time(S.ChristmasEndsIn) : "Claim by Dec " + Christmas.ClaimUntilDay;
            live(); Live(live);

            var row = UIKit.Node("Row", body);
            UIKit.Stretch(row);
            Row(row, 12, new RectOffset(0, 0, 0, 0)).childForceExpandHeight = true;
            if (S.ChristmasActive)
            {
                int wishes = S.State.christmas.wishes.Count(S.CanGrantWish);
                bool door = S.Advent(S.ChristmasDay) == GameSession.AdventDoor.Today;
                SideTabs(row.transform, 200, 168, new (string, Action<Transform>, bool, Action)[]
                {
                    ("Pass", Ico("xmas_tree", 92), _xmasTab == "pass", () => _xmasTab = "pass"),
                    ("Advent" + (door ? " (1)" : ""), Ico("advent", 92), _xmasTab == "advent", () => _xmasTab = "advent"),
                    ("Wishes" + (wishes > 0 ? " (" + wishes + ")" : ""), Ico("wish", 92), _xmasTab == "wishes", () => _xmasTab = "wishes"),
                    ("Market", Ico("xmas_market", 92), _xmasTab == "market", () => _xmasTab = "market"),
                });
            }
            var holder = UIKit.Node("Holder", row.transform);
            UIKit.Size(holder, -1, -1, 1, 1);
            switch (_xmasTab)
            {
                case "advent": AdventBoard(holder.transform); break;
                case "wishes": WishesBoard(holder.transform); break;
                case "market": MarketBoard(holder.transform); break;
                default: XmasPassBoard(holder.transform); break;
            }
        }

        // ---------------------------------------------------------------- Christmas Pass

        void XmasPassBoard(Transform body)
        {
            _boardSub = "Christmas Pass";
            var panel = Box(body, BDeep, -1, -1, "Panel");
            UIKit.Stretch(panel.gameObject);
            Stack(panel.gameObject, 12, new RectOffset(16, 16, 14, 14));

            // Header: tier medal, progress, how to earn, and the premium track.
            var head = UIKit.KitImage(panel.transform, "hero_red", "Head", 170);
            UIKit.Size(head.gameObject, -1, 170);
            var hh = UIKit.HStack(head.gameObject, 22, 0, TextAnchor.MiddleLeft);
            hh.padding = new RectOffset(22, 22, 14, 18);
            var medal = UIKit.KitImage(head.transform, "round_gold", "Tier");
            UIKit.Size(medal.gameObject, 124, 124);
            var mt = UIKit.Label(medal.transform, S.XmasTier.ToString(), 56, Color.white, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            mt.font = UIKit.Display; mt.fontStyle = FontStyle.Normal;
            UIKit.Stretch(mt.gameObject, 8);
            UIKit.Stroke(mt, new Color(0.36f, 0.2f, 0.02f, 0.95f), 3f);
            var hc = VBox(head.transform, 8, 0, TextAnchor.MiddleLeft, -1, -1, 1);
            hc.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            var title = UIKit.Label(hc.transform, "TIER " + S.XmasTier + " / " + Christmas.Tiers, 40, Color.white, TextAnchor.MiddleLeft, false, FontStyle.Bold);
            title.font = UIKit.Display; title.fontStyle = FontStyle.Normal;
            UIKit.Size(title.gameObject, -1, 48);
            UIKit.Stroke(title, new Color(0.3f, 0.03f, 0.03f, 0.9f), 2.5f);
            var bar = Track(hc.transform, 30, BGold);
            UIKit.SetBar(bar, S.XmasTierProgress);
            var bt = T(bar.transform.parent, S.XmasTier >= Christmas.Tiers ? "Every tier reached. Merry Christmas!" :
                (S.State.christmas.earned % Christmas.CanesPerTier) + " / " + Christmas.CanesPerTier + " candy canes to the next tier", 24, Color.white, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(bt.gameObject);
            var how = T(hc.transform, "Every train, contract, batch of goods, daily job, wish and present earns candy canes.", 24, new Color(1, 0.93f, 0.86f), TextAnchor.MiddleLeft, false, UIKit.Heading);
            UIKit.Size(how.gameObject, -1, 32);
            var buy = VBox(head.transform, 8, 0, TextAnchor.MiddleCenter, 330);
            if (S.State.christmas.premium) Tag(buy.transform, "PREMIUM ACTIVE", UIKit.Green, 280);
            else if (S.ChristmasActive)
            {
                // Real money (App Store, Catalog.XmasPass) or nuggets: the same premium track.
                Big(buy.transform, "Premium  " + Store.PriceOf(Catalog.XmasPass), UIKit.Green, () => BuyProduct(Catalog.XmasPass), 320, 70, true, 32);
                PriceBtn(buy.transform, "Unlock", UIKit.Gold, tr => UIKit.NuggetIcon(tr, 38), Fmt.Num(Christmas.PremiumNuggets),
                    () => { var r = S.BuyXmasPremium(); Result(r, Sfx.LevelUp); if (r.Ok) Celebrations.Instance.Confetti(); }, 320, 60, true, 28);
            }

            // Tiers left to right: tier medal, free reward, premium reward.
            var strip = HBox(panel.transform, 12, 0, TextAnchor.UpperLeft, -1, -1, -1, 1);
            var labels = VBox(strip.transform, 12, 0, TextAnchor.UpperCenter, 128);
            labels.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            UIKit.Size(UIKit.Node("Pad", labels.transform), 128, 70);
            XmasTrackLabel(labels.transform, "FREE", Holly);
            XmasTrackLabel(labels.transform, "PREMIUM", Berry);
            if (!_scrollMemo.ContainsKey("xpass")) _scrollMemo["xpass"] = new Vector2(Mathf.Clamp01((S.XmasTier - 2) / (float)(Christmas.Tiers - 6)), 0);
            var list = Scroller(strip.transform, "xpass", true, 10);
            for (int tier = 1; tier <= Christmas.Tiers; tier++) XmasTierColumn(list, tier);
        }

        static void XmasTrackLabel(Transform p, string text, Color c)
        {
            var b = Box(p, c, 128, 196, text);
            var t = T(b.transform, text, 26, Color.white, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(t.gameObject, 4);
            t.transform.localRotation = Quaternion.Euler(0, 0, 90);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        /// <summary>One column's piece of a pass's progress rail: the medal of its tier on a groove filled up to
        /// <paramref name="pos"/> (tier plus the share of the next one), with an icon at the end of the fill.</summary>
        static void PassRail(Transform col, int tier, int tiers, float pos, string endIcon)
        {
            const float W = 216, Gap = 10, RailH = 30;
            int at = (int)pos;
            bool reached = tier <= at, next = tier == at + 1;
            var top = UIKit.Node("Rail", col);
            UIKit.Size(top, W, 70);

            // The rail segment of this column reaches half a gap into its neighbours so the segments join up.
            float x0 = tier == 1 ? 0 : -Gap / 2, x1 = tier == tiers ? W / 2 : W + Gap / 2;
            float leftLen = W / 2 - x0, rightLen = x1 - W / 2;
            float left = tier == 1 ? Mathf.Clamp01(pos) : Mathf.Clamp01((pos - (tier - 0.5f)) / 0.5f);
            float right = Mathf.Clamp01((pos - tier) / 0.5f);
            float fill = left * leftLen + right * rightLen;
            var groove = UIKit.Panel(top.transform, Palette.Hex(0x0B0F17), "Groove");
            groove.sprite = null; groove.raycastTarget = false;
            UIKit.Place(groove.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x0, 0), new Vector2(x1 - x0, RailH));
            var rim = UIKit.Panel(top.transform, Palette.Hex(0x4A566D), "Rim");
            rim.sprite = null; rim.raycastTarget = false;
            UIKit.Place(rim.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x0, 0), new Vector2(x1 - x0, RailH - 10));
            if (fill > 0.5f)
            {
                var gold = UIKit.Panel(top.transform, BGold, "Fill");
                gold.sprite = null; gold.raycastTarget = false;
                UIKit.Place(gold.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x0, 0), new Vector2(fill, RailH - 10));
                bool endsHere = fill < x1 - x0 - 0.5f && Mathf.Abs(x0 + fill - W / 2) > 34; // not hidden under the medal
                if (endsHere)
                {
                    var cane = UIKit.Icon(top.transform, endIcon, 46);
                    if (cane != null) UIKit.Place(cane, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x0 + fill, 0), new Vector2(46, 46));
                }
            }

            float m = next ? 70 : 62;
            var tb = UIKit.KitImage(top.transform, reached ? "round_gold" : "round_brown", "Tier");
            UIKit.Place(tb.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(m, m));
            var tl = T(tb.transform, tier.ToString(), next ? 34 : 30, reached ? Color.white : next ? BGold : new Color(0.85f, 0.8f, 0.74f), TextAnchor.MiddleCenter, true);
            UIKit.Stretch(tl.gameObject);
        }

        /// <summary>
        /// One tier: its medal on the progress rail, then the free and the premium reward. The rail runs through every
        /// medal and is filled up to where the player stands (tier plus the share of the next one), with a candy cane
        /// at the end of the fill. Tier 1's left half stands for the whole way from 0 to tier 1.
        /// </summary>
        void XmasTierColumn(Transform list, int tier)
        {
            var col = VBox(list, 12, 0, TextAnchor.UpperCenter, 216);
            col.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            PassRail(col.transform, tier, Christmas.Tiers, S.XmasTier >= Christmas.Tiers ? Christmas.Tiers : S.XmasTier + S.XmasTierProgress, "candy_cane");
            XmasCell(col.transform, tier, false);
            XmasCell(col.transform, tier, true);
        }

        // Reward cells are cards of their own colour (the panel behind them is near-black navy): green for the free
        // track, red for premium; brighter once the tier is reached, dull once claimed.
        static readonly Color XFree = Palette.Hex(0x2C4A3A), XFreeOn = Palette.Hex(0x2E7A47), XPrem = Palette.Hex(0x55262C), XPremOn = Palette.Hex(0xA3262F),
            XDone = Palette.Hex(0x33403A);

        void XmasCell(Transform p, int tier, bool premium)
        {
            var g = S.XmasReward(tier, premium);
            var claimed = (premium ? S.State.christmas.claimedPremium : S.State.christmas.claimedFree).Contains(tier);
            bool reached = tier <= S.XmasTier;
            bool locked = premium && !S.State.christmas.premium;
            var bg = claimed ? XDone : reached && !locked ? (premium ? XPremOn : XFreeOn) : premium ? XPrem : XFree;
            var cell = Box(p, bg, 216, 196, "Cell");
            if (g.LocomotiveId != null || (!claimed && S.CanClaimXmas(tier, premium))) { var o = cell.gameObject.AddComponent<Outline>(); o.effectColor = BGold; o.effectDistance = new Vector2(3, -3); }
            Stack(cell.gameObject, 6, new RectOffset(8, 8, 10, 10), TextAnchor.UpperCenter);
            var art = HBox(cell.transform, 6, 0, TextAnchor.MiddleCenter, -1, 104);
            if (g.LocomotiveId != null)
            {
                LocoArt(art.transform, GameDatabase.Locomotive(g.LocomotiveId), 196, 92);
            }
            else
            {
                var tiles = HBox(art.transform, 0, 0, TextAnchor.MiddleCenter, -1, 98);
                GrantTiles(tiles.transform, g, ChristmasTileSize(g));
            }
            var act = HBox(cell.transform, 0, 0, TextAnchor.MiddleCenter, -1, 64);
            if (claimed) CheckBadge(act.transform, 54);
            else if (S.CanClaimXmas(tier, premium))
            {
                int t = tier; bool pr = premium;
                Big(act.transform, "Claim", premium ? UIKit.Gold : UIKit.Green, () =>
                {
                    var r = S.ClaimXmas(t, pr);
                    Result(r, Sfx.Coin);
                    if (r.Ok && S.XmasReward(t, pr).LocomotiveId != null) Celebrations.Instance.Confetti();
                }, 180, 62, true, 30);
            }
            else if (locked) UIKit.Icon(act.transform, "lock", 50);
            else if (g.LocomotiveId != null) T(act.transform, "Evergreen Express", 22, BGold, TextAnchor.MiddleCenter, true);
        }

        /// <summary>Smaller tiles when a reward has several parts, so they fit a pass cell.</summary>
        static float ChristmasTileSize(Grant g)
        {
            int parts = (g.Nuggets > 0 ? 1 : 0) + (g.Coins > 0 ? 1 : 0) + (g.Fuel > 0 ? 1 : 0) + (g.Resources != null ? g.Resources.Length : 0)
                        + (g.Wrenches > 0 ? 1 : 0) + (g.Canes > 0 ? 1 : 0) + (g.Medals > 0 ? 1 : 0) + (g.Blueprints > 0 ? 1 : 0);
            return parts <= 1 ? 96 : parts == 2 ? 92 : 60;
        }

        // ---------------------------------------------------------------- Advent calendar

        void AdventBoard(Transform body)
        {
            _boardSub = "Advent calendar";
            var panel = Box(body, BDeep, -1, -1, "Panel");
            UIKit.Stretch(panel.gameObject);
            Stack(panel.gameObject, 10, new RectOffset(16, 16, 14, 14), TextAnchor.UpperCenter);

            // Header: today's date, how many doors are open (the bar), what waits, and today's door one tap away.
            int opened = S.State.christmas.advent.Count;
            int today = S.ChristmasActive ? Mathf.Min(S.ChristmasDay, Christmas.AdventDays) : 0;
            int missed = 0;
            for (int d = 1; d <= Christmas.AdventDays; d++) if (S.Advent(d) == GameSession.AdventDoor.Missed) missed++;
            bool waiting = today > 0 && S.Advent(S.ChristmasDay) == GameSession.AdventDoor.Today;
            var head = UIKit.KitImage(panel.transform, "hero_green", "Head", 140);
            UIKit.Size(head.gameObject, -1, 140);
            var hh = UIKit.HStack(head.gameObject, 22, 0, TextAnchor.MiddleLeft);
            hh.padding = new RectOffset(24, 24, 14, 18);
            var medal = UIKit.KitImage(head.transform, "round_gold", "Day");
            UIKit.Size(medal.gameObject, 94, 94);
            var mt = T(medal.transform, today > 0 ? today.ToString() : "-", 46, Color.white, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(mt.gameObject);
            var hc = VBox(head.transform, 6, 0, TextAnchor.MiddleLeft, -1, -1, 1);
            hc.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            UIKit.Size(T(hc.transform, opened + " / " + Christmas.AdventDays + " DOORS OPENED", 34, Color.white, TextAnchor.MiddleLeft, true).gameObject, -1, 38);
            var bar = Track(hc.transform, 26, BGold);
            UIKit.SetBar(bar, opened / (float)Christmas.AdventDays);
            string note = waiting ? "Door " + today + " is waiting for you today!"
                : missed > 0 ? missed + " missed door" + (missed > 1 ? "s" : "") + ": open with " + Christmas.AdventCatchUpNuggets + " nuggets or an advert."
                : today > 0 && today < Christmas.AdventDays ? "Door " + (today + 1) + " opens tomorrow. Christmas Day holds the biggest gift."
                : "A door a day until Christmas. Christmas Day holds the biggest gift.";
            UIKit.Size(T1(hc.transform, note, 26, new Color(0.92f, 1f, 0.92f), TextAnchor.MiddleLeft, false, UIKit.Heading).gameObject, -1, 30);
            var side = VBox(head.transform, 0, 0, TextAnchor.MiddleCenter, 330);
            if (waiting) { int d0 = S.ChristmasDay; Big(side.transform, "Open door " + today, UIKit.Gold, () => OpenDoor(d0), 320, 78, true, 36); }
            else if (today > 0 && today < Christmas.AdventDays)
            {
                var next = Pill(side.transform, tr => ClockIcon(tr, 38), "", 28);
                var nt = next.GetComponentInChildren<Text>();
                Action live = () => nt.text = "Next door in " + Fmt.Time(S.ChristmasEndsIn % 86400.0); // the event ends at a local midnight
                live(); Live(live);
            }

            // Three rows of nine; Christmas Day takes the last three places.
            for (int r = 0; r < 3; r++)
            {
                var row = HBox(panel.transform, 10, 0, TextAnchor.MiddleCenter, -1, -1, -1, 1);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;
                for (int day = r * 9 + 1; day <= Mathf.Min(r * 9 + 9, Christmas.AdventDays); day++) AdventTile(row.transform, day);
            }
        }

        void AdventTile(Transform p, int day)
        {
            var state = S.Advent(day);
            bool big = day == Christmas.AdventDays, now = state == GameSession.AdventDoor.Today;
            // Doors are painted like a real calendar: green and winter blue in turn, gold for today, red for a missed
            // one, dull once opened; Christmas Day is the wide red one with the gold edge.
            Color bg = state == GameSession.AdventDoor.Opened ? XDone
                     : now ? Palette.Hex(0xB07E16)
                     : state == GameSession.AdventDoor.Missed ? Palette.Hex(0x93303A)
                     : big ? Palette.Hex(0x7A1F2A) : day % 2 == 0 ? Palette.Hex(0x2E6A47) : Palette.Hex(0x255480);
            var tile = Box(p, bg, big ? 166 * 3 + 20 : 166, -1, "Door " + day);
            // Today's door keeps its gold edge after it is opened: it marks where the player is in the month.
            if (now || big || (S.ChristmasActive && day == S.ChristmasDay)) { var o = tile.gameObject.AddComponent<Outline>(); o.effectColor = BGold; o.effectDistance = new Vector2(3, -3); }
            Stack(tile.gameObject, 2, new RectOffset(6, 6, 6, 8), TextAnchor.UpperCenter);
            var num = T1(tile.transform, big ? "25 · CHRISTMAS DAY" : now ? day + " · TODAY" : day.ToString(), big || now ? 34 : 44,
                state == GameSession.AdventDoor.Locked && !big ? new Color(1, 0.93f, 0.72f) : Color.white, TextAnchor.MiddleCenter, true);
            UIKit.Size(num.gameObject, -1, 44);
            var mid = HBox(tile.transform, 0, 0, TextAnchor.MiddleCenter, -1, 56, -1, 1);
            var g = S.AdventGrant(day);
            if (state == GameSession.AdventDoor.Opened || state == GameSession.AdventDoor.Today || big) GrantTiles(mid.transform, g, 60);
            else if (UIKit.Icon(mid.transform, state == GameSession.AdventDoor.Locked ? "lock" : "gift", state == GameSession.AdventDoor.Locked ? 50 : 62) == null) { }
            var act = HBox(tile.transform, 6, 0, TextAnchor.MiddleCenter, -1, 52);
            int d = day;
            switch (state)
            {
                case GameSession.AdventDoor.Opened: CheckBadge(act.transform, 46); break;
                case GameSession.AdventDoor.Today:
                    Big(act.transform, "Open", UIKit.Green, () => OpenDoor(d), 150, 54, true, 28);
                    break;
                case GameSession.AdventDoor.Missed:
                    PriceBtn(act.transform, "", UIKit.Gold, tr => UIKit.NuggetIcon(tr, 30), Christmas.AdventCatchUpNuggets.ToString(), () => OpenDoor(d), 80, 52, S.Nuggets >= Christmas.AdventCatchUpNuggets, 24);
                    if (S.AdsLeft(AdReward.Advent) > 0 && Ads.Current.Available)
                        Big(act.transform, "Ad", UIKit.Green, () => Ads.Watch(AdReward.Advent, d, r => AdDone(AdReward.Advent, r)), 72, 52, true, 26);
                    break;
                default:
                    T(act.transform, "Dec " + day, 24, new Color(1, 1, 1, 0.82f), TextAnchor.MiddleCenter, false, UIKit.Heading);
                    break;
            }
        }

        void OpenDoor(int day)
        {
            var gift = S.AdventGrant(day);
            var r = S.OpenAdvent(day);
            if (!r.Ok) { Result(r); return; }
            GiftCard(day == Christmas.AdventDays ? "Merry Christmas!" : "December " + day, "advent", "Behind door " + day + ":", gift, day == Christmas.AdventDays);
        }

        /// <summary>
        /// The Christmas reward card (advent doors, wishes, presents): a red ribbon, the art, what came out,
        /// confetti. Sits on the popup layer, so it shows over the board or the map.
        /// </summary>
        void GiftCard(string ribbon, string icon, string line, Grant g, bool big = false)
        {
            AudioManager.Play(big ? Sfx.LevelUp : Sfx.Bell);
            foreach (Transform old in _popupLayer) if (old.name == "XmasGift") Destroy(old.gameObject);
            var dim = UIKit.Panel(_popupLayer, new Color(0.03f, 0.04f, 0.06f, 0.86f), "XmasGift"); // linear UI: a high alpha reads as a dim
            dim.sprite = null;
            UIKit.Stretch(dim.gameObject);
            var go = dim.gameObject;
            var stack = UIKit.Node("Stack", dim.transform);
            UIKit.Place(stack, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 680));
            UIKit.VStack(stack, 0, 0, TextAnchor.UpperCenter).childForceExpandWidth = false;
            stack.AddComponent<WindowIntro>();
            UIDeco.Ribbon(stack.transform, ribbon, Berry, 640, 110);
            var card = UIKit.Panel(stack.transform, new Color(0.07f, 0.15f, 0.09f, 0.98f), "Card", null, true);
            UIKit.Size(card.gameObject, 760, 550);
            card.gameObject.AddComponent<Outline>().effectColor = UIKit.Brass;
            var v = UIKit.Node("V", card.transform);
            UIKit.Stretch(v, 30);
            UIKit.VStack(v, 14, 0, TextAnchor.UpperCenter);
            var art = UIKit.Row(v.transform, 150, 0, TextAnchor.MiddleCenter);
            Ico(icon, 150)(art.transform);
            var what = UIKit.Label(v.transform, line, 38, UIKit.Gold, TextAnchor.MiddleCenter, true, FontStyle.Normal);
            what.font = UIKit.Heading;
            UIKit.Size(what.gameObject, 680, 50);
            UIKit.OneLine(what, 24);
            var tiles = UIKit.Row(v.transform, 120, 14, TextAnchor.MiddleCenter);
            GrantTiles(tiles.transform, g, 112);
            var row = UIKit.Row(v.transform, 96, 0, TextAnchor.MiddleCenter);
            UIKit.Btn(row.transform, "Collect", UIKit.Green, () => { AudioManager.Play(Sfx.Coin); Destroy(go); }, 36, 320, 88);
            Celebrations.Instance.Confetti(dim.transform, big ? 160 : 80);
        }

        // ---------------------------------------------------------------- Wishes

        void WishesBoard(Transform body)
        {
            _boardSub = "Christmas wishes";
            var panel = Box(body, BDeep, -1, -1, "Panel");
            UIKit.Stretch(panel.gameObject);
            Stack(panel.gameObject, 14, new RectOffset(18, 18, 14, 16));
            T1(panel.transform, "The townsfolk have written to Santa, care of the railroad. Wrap the goods from your warehouse and send them for candy canes.",
                28, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            var row = HBox(panel.transform, 16, 0, TextAnchor.UpperLeft, -1, -1, -1, 1);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;
            var wishes = S.State.christmas.wishes;
            for (int i = 0; i < Christmas.WishSlots; i++)
            {
                if (i < wishes.Count) WishCard(row.transform, wishes[i]);
                else EmptyWish(row.transform);
            }
        }

        void WishCard(Transform p, WishState w)
        {
            bool can = S.CanGrantWish(w);
            var card = Box(p, can ? Palette.Hex(0x2E4A2C) : BCard, -1, -1, "Wish");
            UIKit.Size(card.gameObject, -1, -1, 1, 1);
            Stack(card.gameObject, 12, new RectOffset(20, 20, 16, 18), TextAnchor.UpperCenter);
            var top = HBox(card.transform, 12, 0, TextAnchor.MiddleLeft, -1, 110);
            UIKit.Icon(top.transform, "wish", 104);
            var who = T1(top.transform, w.who.Length > 0 ? char.ToUpperInvariant(w.who[0]) + w.who.Substring(1) : w.who, 36, BGold, TextAnchor.MiddleLeft, true);
            UIKit.Size(who.gameObject, -1, -1, 1);
            var text = T(card.transform, "“" + GameSession.WishText(w) + "”", 28, Color.white, TextAnchor.UpperLeft, false, UIKit.Body);
            text.fontStyle = FontStyle.Italic;
            UIKit.Size(text.gameObject, -1, 110);
            var need = HBox(card.transform, 14, 0, TextAnchor.MiddleCenter, -1, 110);
            string id = w.resourceId;
            Well(need.transform, 104, tr => UIKit.ResIcon(tr, id, 70), S.Amount(id) + "/" + w.amount, null, can ? Color.white : BBad);
            T(need.transform, "→", 48, BLabel, TextAnchor.MiddleCenter, true);
            GrantTiles(need.transform, new Grant { Canes = w.canes, Coins = w.coins }, 96);
            Flex(card.transform);
            int uid = w.uid;
            var btns = HBox(card.transform, 12, 0, TextAnchor.MiddleCenter, -1, 84);
            Big(btns.transform, can ? "Wrap & send" : "Need more", can ? UIKit.Green : UIKit.Disabled, () =>
            {
                var who = w.who;
                var gift = new Grant { Canes = w.canes, Coins = w.coins };
                var r = S.GrantWish(uid);
                if (!r.Ok) { Result(r); return; }
                AudioManager.Play(Sfx.Deliver);
                GiftCard("Wish granted!", "wish", (who.Length > 0 ? char.ToUpperInvariant(who[0]) + who.Substring(1) : who) + " sends thanks:", gift);
            }, 300, 80, can, 34);
            Big(btns.transform, "Pass", UIKit.WoodLight, () => Result(S.SkipWish(uid), Sfx.Click), 130, 80, true, 30);
        }

        void EmptyWish(Transform p)
        {
            var card = Box(p, BCardDeep, -1, -1, "Wish");
            UIKit.Size(card.gameObject, -1, -1, 1, 1);
            Stack(card.gameObject, 14, new RectOffset(20, 20, 20, 20), TextAnchor.MiddleCenter);
            Flex(card.transform);
            var ic = HBox(card.transform, 0, 0, TextAnchor.MiddleCenter, -1, 130);
            var img = UIKit.Icon(ic.transform, "wish", 120);
            if (img != null) foreach (var g in img.GetComponentsInChildren<Image>()) g.color = new Color(1, 1, 1, 0.35f);
            var t = T(card.transform, "", 30, BLabel, TextAnchor.MiddleCenter, false, UIKit.Heading);
            UIKit.Size(t.gameObject, -1, 80);
            Action live = () => t.text = "A new letter arrives in\n" + Fmt.Time(S.NextWishIn);
            live(); Live(live);
            Flex(card.transform);
        }

        // ---------------------------------------------------------------- Christmas Market

        void MarketBoard(Transform body)
        {
            _boardSub = "Christmas Market";
            var panel = Box(body, BDeep, -1, -1, "Panel");
            UIKit.Stretch(panel.gameObject);
            Stack(panel.gameObject, 12, new RectOffset(18, 18, 14, 16));
            T1(panel.transform, "Spend your candy canes. Spending them never lowers your Christmas Pass tier. Stock lasts until Christmas is over.",
                28, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            // More canes for real money (App Store consumables).
            var packs = HBox(panel.transform, 16, 0, TextAnchor.MiddleLeft, -1, 76);
            var more = T(packs.transform, "More candy canes:", 30, BGold, TextAnchor.MiddleLeft, true);
            UIKit.Size(more.gameObject, 300, 76);
            foreach (var (pid, n) in new[] { (Catalog.CanesSmall, Christmas.CanePackSmall), (Catalog.CanesLarge, Christmas.CanePackLarge) })
            {
                string id = pid;
                PriceBtn(packs.transform, Store.PriceOf(id), UIKit.Green, tr => UIKit.Icon(tr, "candy_cane", 46), n.ToString(), () => BuyProduct(id), 330, 72, true, 30);
            }
            var grid = UIKit.Node("Grid", panel.transform);
            UIKit.Size(grid, -1, -1, 1, 1);
            var gl = grid.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(500, 262);
            gl.spacing = new Vector2(16, 16);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gl.constraintCount = 3;
            gl.childAlignment = TextAnchor.UpperCenter;
            foreach (var m in Christmas.Market) MarketCard(grid.transform, m);
        }

        void MarketCard(Transform p, MarketItemDef m)
        {
            int left = S.MarketLeft(m);
            bool can = left > 0 && S.Canes >= m.Canes;
            var card = Box(p, left > 0 ? BCard : BCardDeep, -1, -1, m.Id);
            Row(card.gameObject, 16, new RectOffset(16, 18, 14, 14));
            var art = Box(card.transform, HollyDeep, 180, 226, "Art");
            Stack(art.gameObject, 0, new RectOffset(4, 4, 4, 4), TextAnchor.MiddleCenter);
            if (m.Icon != null) Ico(m.Icon, 170)(art.transform);
            else LocoArt(art.transform, GameDatabase.Locomotive(Christmas.Loco), 180, 90);
            var col = VBox(card.transform, 8, 0, TextAnchor.UpperLeft, -1, -1, 1);
            col.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            var name = T(col.transform, m.Name, 32, BGold, TextAnchor.UpperLeft, true);
            UIKit.Size(name.gameObject, -1, 72);
            var g = m.Grant(S.Level);
            var what = T(col.transform, g.ToString(), 26, Color.white, TextAnchor.UpperLeft, false, UIKit.Heading);
            UIKit.Size(what.gameObject, -1, 56);
            T(col.transform, left > 0 ? left + " of " + m.Stock + " left" : "Sold out", 24, left > 0 ? BLabel : BBad, TextAnchor.MiddleLeft, false, UIKit.Heading);
            Flex(col.transform);
            string id = m.Id;
            PriceBtn(col.transform, "Buy", can ? UIKit.Green : UIKit.Disabled, tr => UIKit.Icon(tr, "candy_cane", 40), m.Canes.ToString(),
                () => Result(S.BuyMarket(id), Sfx.Coin), -1, 62, can, 30);
        }

        // ================================================================ Welcome card

        /// <summary>Shown on every launch for as long as the event runs (once per launch).</summary>
        void MaybeWelcomeChristmas()
        {
            if (!S.ChristmasActive || _xmasGreeted) return;
            _xmasGreeted = true;
            bool first = S.ChristmasWelcomePending;
            int left = S.ChristmasDaysLeft;
            S.MarkChristmasWelcomed();
            AudioManager.Play(Sfx.Bell);
            foreach (Transform old in _popupLayer) if (old.name == "Christmas") Destroy(old.gameObject);
            var dim = UIKit.Panel(_popupLayer, new Color(0.03f, 0.03f, 0.05f, 0.9f), "Christmas"); // linear colour space: this reads about two-thirds dark
            dim.sprite = null;
            UIKit.Stretch(dim.gameObject);
            _welcomeCard = dim.gameObject;
            var go = dim.gameObject;
            var stack = UIKit.Node("Stack", dim.transform);
            UIKit.Place(stack, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 900));
            UIKit.VStack(stack, 0, 0, TextAnchor.UpperCenter).childForceExpandWidth = false;
            stack.AddComponent<WindowIntro>();
            UIDeco.Ribbon(stack.transform, "Christmas on the Frontier", Berry, 1040, 120);
            var card = UIKit.Panel(stack.transform, new Color(0.08f, 0.1f, 0.13f, 0.97f), "Card", null, true);
            UIKit.Size(card.gameObject, 1400, 760);
            card.gameObject.AddComponent<Outline>().effectColor = UIKit.Brass;
            var v = UIKit.Node("V", card.transform);
            UIKit.Stretch(v, 24);
            UIKit.VStack(v, 14, 0, TextAnchor.UpperCenter);

            // What the event is: the key art with the days left on it, and the three things to do.
            var top = HBox(v.transform, 22, 0, TextAnchor.UpperLeft, -1, 290);
            var tex = Resources.Load<Texture2D>("UI/Cinematics/christmas");
            var photo = Photo(top.transform, tex, 560, 290);
            var days = Tag(photo.transform, left <= 1 ? "LAST DAY" : left + " DAYS LEFT", Berry, 250);
            UIKit.Place(days.transform.parent.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -12), new Vector2(250, 44));
            var info = VBox(top.transform, 10, 0, TextAnchor.UpperLeft, -1, 290, 1);
            string headline = first ? "Snow has come to the valley! Limited time, until December " + Christmas.LastDay + "."
                : left <= 1 ? "Last day of Christmas on the Frontier! It ends tonight."
                : "Limited time: " + left + " days left, until December " + Christmas.LastDay + ".";
            UIKit.Size(T1(info.transform, headline, 36, UIKit.Gold, TextAnchor.MiddleLeft, false, UIKit.Heading).gameObject, -1, 50);
            foreach (var line in new[]
            {
                "Every train, contract and job earns candy canes for the " + Christmas.Tiers + "-tier Christmas Pass.",
                "Open an advent door each day, grant the townsfolk's wishes and find presents in town.",
                "Build the Evergreen Express from blueprints, or get it at tier " + Christmas.PremiumLocoTier + " of the premium track.",
            })
            {
                var row = HBox(info.transform, 12, 0, TextAnchor.MiddleLeft, -1, 68);
                UIKit.Size(UIKit.Icon(row.transform, "candy_cane", 40), 40, 40);
                UIKit.Size(T(row.transform, line, 27, UIKit.Cream, TextAnchor.MiddleLeft, false, UIKit.Heading).gameObject, -1, 68, 1);
            }

            // What can be bought: the premium track and the two candy cane packs, each with its own price button.
            UIKit.Size(T(v.transform, "IN THE CHRISTMAS SHOP", 30, UIKit.Gold, TextAnchor.MiddleCenter, true).gameObject, -1, 38);
            var offers = HBox(v.transform, 16, 0, TextAnchor.MiddleCenter, -1, 252);
            bool premium = S.State.christmas.premium;
            Action<string, string> buy = (id, tab) => Store.Buy(id, r =>
            {
                Result(r, Sfx.LevelUp);
                if (!r.Ok) return;
                Destroy(go);
                OpenChristmas(tab);
                Celebrations.Instance.Confetti();
            });
            var pass = WelcomeOffer(offers.transform, "Christmas Pass Premium",
                "The Evergreen Express at tier " + Christmas.PremiumLocoTier + " and a second reward on every tier.",
                t => LocoArt(t, GameDatabase.Locomotive(Christmas.Loco), 150, 76));
            if (premium) Big(pass, "View your pass", UIKit.Blue, () => { Destroy(go); OpenChristmas("pass"); }, -1, 74, true, 34);
            else Big(pass, Store.PriceOf(Catalog.XmasPass), UIKit.Green, () => buy(Catalog.XmasPass, "pass"), -1, 74, true, 40);
            foreach (var (pid, n) in new[] { (Catalog.CanesSmall, Christmas.CanePackSmall), (Catalog.CanesLarge, Christmas.CanePackLarge) })
            {
                string id = pid;
                var pack = WelcomeOffer(offers.transform, n + " Candy Canes",
                    "Climb the Christmas Pass faster and spend them at the Christmas Market.",
                    t => UIKit.Icon(t, "candy_cane", n > Christmas.CanePackSmall ? 104 : 84));
                Big(pack, Store.PriceOf(id), UIKit.Green, () => buy(id, "market"), -1, 74, true, 40);
            }

            var btns = HBox(v.transform, 20, 0, TextAnchor.MiddleCenter, -1, 88);
            UIKit.Btn(btns.transform, "Later", UIKit.WoodLight, () => Destroy(go), 32, 240, 88);
            UIKit.Btn(btns.transform, "Let's go!", UIKit.Green, () => { Destroy(go); OpenChristmas("advent"); }, 36, 360, 88);
            var close = Big(card.transform, "X", UIKit.Red, () => Destroy(go), 84, 76, true, 40);
            UIKit.Place(close.gameObject, Vector2.one, Vector2.one, new Vector2(26, 26), new Vector2(84, 76));
            Celebrations.Instance.Confetti(dim.transform, 90);
        }

        /// <summary>One thing for sale on the welcome card: art, name, what it gives; the caller adds the price button.</summary>
        static Transform WelcomeOffer(Transform p, string title, string what, Action<Transform> art)
        {
            var box = Box(p, BCard, -1, 252, "Offer");
            UIKit.Size(box.gameObject, -1, 252, 1);
            Stack(box.gameObject, 10, new RectOffset(16, 16, 14, 14), TextAnchor.UpperCenter);
            var head = HBox(box.transform, 14, 0, TextAnchor.MiddleLeft, -1, 140);
            var well = Box(head.transform, BChip, 160, 132, "Art");
            Row(well.gameObject, 0, new RectOffset(0, 0, 0, 0), TextAnchor.MiddleCenter);
            art(well.transform);
            var col = VBox(head.transform, 4, 0, TextAnchor.UpperLeft, -1, 132, 1);
            UIKit.Size(T1(col.transform, title, 30, Color.white, TextAnchor.MiddleLeft, true).gameObject, -1, 38);
            UIKit.Size(T(col.transform, what, 23, BLabel, TextAnchor.UpperLeft, false, UIKit.Heading).gameObject, -1, 90);
            return box.transform;
        }

        // ================================================================ Christmas dress for other boards

        /// <summary>Fairy lights along the top edge of a board panel and snow drifting down over it (neither takes taps).</summary>
        static void XmasDress(Transform panel)
        {
            var lights = UIKit.Node("Fairy lights", panel);
            lights.AddComponent<LayoutElement>().ignoreLayout = true;
            UIKit.Anchor(lights, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -30), new Vector2(-18, -4));
            lights.AddComponent<FairyLights>();
            var snow = UIKit.Node("Snow", panel);
            snow.AddComponent<LayoutElement>().ignoreLayout = true;
            UIKit.Stretch(snow, 6);
            snow.AddComponent<RectMask2D>();
            snow.AddComponent<BoardSnow>();
        }

        /// <summary>Snow lying along the top edge of a masked picture: a row of overlapping white bumps.</summary>
        static void XmasSnowCap(Transform photo, float width)
        {
            float x = -8;
            for (int i = 0; x < width + 8; i++)
            {
                float r = 20 + (i * 37 % 17);            // 20..36, the same every time
                var bump = UIKit.Panel(photo, new Color(0.97f, 0.98f, 1f, 0.96f), "Snow", UIKit.Circle);
                bump.raycastTarget = false;
                UIKit.Place(bump.gameObject, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(x + r * 0.6f, r * 0.12f), new Vector2(r * 2, r * 2));
                x += r * 1.15f;
            }
        }

        // ================================================================ Presents around town

        /// <summary>A present sits somewhere in town (the spot is fixed per present) until tapped.</summary>
        static Vector3 PresentPosition(MapEventState e)
        {
            var town = WorldLayout.TownRect;
            float u = 0.12f + (e.spot % 89) / 89f * 0.76f;
            float w = 0.12f + (e.spot * 7 % 83) / 83f * 0.76f;
            float x = Mathf.Lerp(town.xMin, town.xMax, u), z = Mathf.Lerp(town.yMin, town.yMax, w);
            return new Vector3(x, ValleyTerrain.Height(x, z) + 6, z);
        }

        /// <summary>A marker riding on Santa's sleigh while it can be caught today.</summary>
        void SleighMarker()
        {
            var at = ChristmasWorld.SleighAt;
            if (at == null || !S.SleighReady) return;
            var pos = at.Value + Vector3.up * 5;
            ShowMarker(pos, "sleigh", h => UIKit.Icon(h, "gift", 70), "Catch!", -1, CatchSleigh, true);
        }

        void CatchSleigh()
        {
            var gift = Christmas.SleighReward(S.Level);
            var r = S.CatchSleigh();
            if (!r.Ok) { Result(r); return; }
            if (ChristmasWorld.SleighAt != null) Fx.Burst(ChristmasWorld.SleighAt.Value, 40);
            GiftCard("Ho ho ho!", "gift", "Santa dropped a gift from his sleigh:", gift, true);
        }

        void PresentMarker(MapEventState e)
        {
            int uid = e.uid;
            var pos = PresentPosition(e);
            ShowMarker(pos, "gift", h => UIKit.Icon(h, "gift", 66), Fmt.Time(S.EventLeft(e)), -1, () => ClaimMapEvent(uid, pos), true);
        }
    }

    /// <summary>A string of coloured bulbs that twinkle; fills its own width once the layout has given it one.</summary>
    public sealed class FairyLights : MonoBehaviour
    {
        static readonly Color[] Bulbs = { Palette.Hex(0xFF5A4F), Palette.Hex(0xFFD35A), Palette.Hex(0x6BE37A), Palette.Hex(0x7FC4FF) };
        readonly System.Collections.Generic.List<Image> _glow = new System.Collections.Generic.List<Image>();
        bool _built;

        void Update()
        {
            if (!_built)
            {
                float w = ((RectTransform)transform).rect.width;
                if (w < 10) return;
                _built = true;
                var wire = UIKit.Panel(transform, Palette.Hex(0x0C2416), "Wire");
                wire.sprite = null; wire.raycastTarget = false;
                UIKit.Anchor(wire.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -5), new Vector2(0, -2));
                int n = Mathf.Max(2, Mathf.RoundToInt(w / 46f));
                for (int i = 0; i <= n; i++)
                {
                    var c = Bulbs[i % Bulbs.Length];
                    float x = w * i / n, y = -12 - (i % 2) * 5;
                    var glow = UIKit.Panel(transform, new Color(c.r, c.g, c.b, 0.3f), "Glow", UIKit.Circle);
                    glow.raycastTarget = false;
                    UIKit.Place(glow.gameObject, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(34, 34));
                    var bulb = UIKit.Panel(transform, c, "Bulb", UIKit.Circle);
                    bulb.raycastTarget = false;
                    UIKit.Place(bulb.gameObject, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(15, 15));
                    _glow.Add(glow);
                }
            }
            float t = Time.unscaledTime;
            for (int i = 0; i < _glow.Count; i++)
            {
                var c = _glow[i].color;
                c.a = 0.16f + 0.26f * (0.5f + 0.5f * Mathf.Sin(t * 2.2f + i * 1.9f));
                _glow[i].color = c;
            }
        }
    }

    /// <summary>
    /// Snowflakes drifting down over a board. Every flake's place comes from the clock alone, so a board that is
    /// rebuilt (they are, on every change) carries on snowing without a jump.
    /// </summary>
    public sealed class BoardSnow : MonoBehaviour
    {
        const int Count = 30;
        RectTransform[] _flakes;

        void Update()
        {
            var rect = ((RectTransform)transform).rect;
            if (rect.width < 10) return;
            if (_flakes == null)
            {
                _flakes = new RectTransform[Count];
                for (int i = 0; i < Count; i++)
                {
                    float size = 5 + i * 13 % 6;
                    var f = UIKit.Panel(transform, new Color(1, 1, 1, 0.3f + (i * 7 % 5) * 0.09f), "Flake", UIKit.Circle);
                    f.raycastTarget = false;
                    _flakes[i] = UIKit.Place(f.gameObject, new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
                }
            }
            float t = Time.unscaledTime, h = rect.height + 24;
            for (int i = 0; i < Count; i++)
            {
                float speed = 34 + i * 11 % 30;
                float y = Mathf.Repeat(i * 97.3f + t * speed, h);
                float x = Mathf.Repeat(i * 211.7f + Mathf.Sin(t * 0.6f + i) * 22f, rect.width);
                _flakes[i].anchoredPosition = new Vector2(x, 12 - y);
            }
        }
    }
}
