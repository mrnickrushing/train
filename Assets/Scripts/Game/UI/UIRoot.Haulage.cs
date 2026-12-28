using System;
using System.Collections.Generic;
using System.Linq;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironhorse.Game
{
    /// <summary>
    /// Territory projects on the map: a pin over every site (the character who wants the goods, the project's name and
    /// what it still needs), and the site view: the camera flies to the project, its stage card and character appear
    /// over the map, and a row of hauler cards along the bottom sends wagons and boats with the goods. The Depot's
    /// Haulers tab buys, upgrades and sells them.
    /// </summary>
    public sealed partial class UIRoot
    {
        // ================================================================ names and faces

        static readonly Dictionary<string, string> ShortNames = new Dictionary<string, string>
        {
            { "telegraph", "Fort Calder Wire" }, { "trestle", "Crooked River Trestle" }, { "mineshaft", "Deep Shaft" },
            { "resupply", "Fort Resupply" }, { "dam", "Silver Lake Dam" }, { "goldenspike", "The Golden Spike" },
            { "lighthouse", "Eagle Point Light" }, { "lodge", "Eagle Lake Lodge" },
            { "winery", "Valley Winery" }, { "mission", "Old Mission" }, { "opera", "Opera House" }, { "capitol", "The Capitol" },
        };

        static string ShortName(ProjectDef d) { string n; // chapters go by their own names
            return ShortNames.TryGetValue(d.Id, out n) ? n : d.Name; }

        // Where each character's face sits in their full-length art: centre x, centre y from the top, square size (of height).
        static readonly Dictionary<string, Vector3> Faces = new Dictionary<string, Vector3>
        {
            { "foreman", new Vector3(0.59f, 0.13f, 0.25f) }, { "engineer", new Vector3(0.42f, 0.11f, 0.22f) },
            { "investor", new Vector3(0.37f, 0.13f, 0.24f) }, { "rival", new Vector3(0.59f, 0.11f, 0.22f) },
            { "mags", new Vector3(0.52f, 0.08f, 0.17f) }, { "amos", new Vector3(0.57f, 0.085f, 0.18f) },
            { "zora", new Vector3(0.38f, 0.085f, 0.19f) }, { "otto", new Vector3(0.52f, 0.075f, 0.17f) },
            { "ines", new Vector3(0.45f, 0.08f, 0.17f) }, { "joss", new Vector3(0.52f, 0.075f, 0.17f) },
            { "wren", new Vector3(0.40f, 0.085f, 0.19f) }, { "tobias", new Vector3(0.45f, 0.085f, 0.18f) },
        };

        static readonly Dictionary<string, Sprite> _faceCache = new Dictionary<string, Sprite>();

        /// <summary>The character's face cropped from their portrait, for round badges.</summary>
        static Sprite Face(string character)
        {
            Sprite s;
            if (_faceCache.TryGetValue(character, out s)) return s;
            var tex = Resources.Load<Texture2D>("UI/Story/char_" + character);
            if (tex == null) return null;
            Vector3 f;
            if (!Faces.TryGetValue(character, out f)) f = new Vector3(0.5f, 0.12f, 0.24f);
            float size = f.z * tex.height;
            float cx = f.x * tex.width, cy = (1 - f.y) * tex.height;
            var r = new Rect(Mathf.Clamp(cx - size / 2, 0, tex.width - size), Mathf.Clamp(cy - size / 2, 0, tex.height - size), Mathf.Min(size, tex.width), size);
            s = Sprite.Create(tex, r, new Vector2(0.5f, 0.5f));
            _faceCache[character] = s;
            return s;
        }

        /// <summary>A round portrait in a gold rim.</summary>
        static GameObject FaceBadge(Transform p, string character, float size, bool grey = false)
        {
            var rim = UIKit.Node("Face", p);
            var ri = rim.AddComponent<Image>();
            ri.sprite = UIKit.Circle;
            ri.color = grey ? Palette.Hex(0x8A8F99) : BGold;
            ri.raycastTarget = false;
            UIKit.Size(rim, size, size);
            var inner = UIKit.Node("Mask", rim.transform);
            var mi = inner.AddComponent<Image>();
            mi.sprite = UIKit.Circle;
            mi.color = Palette.Hex(0x3A4459);
            mi.raycastTarget = false;
            inner.AddComponent<Mask>().showMaskGraphic = true;
            UIKit.Stretch(inner, size * 0.06f);
            var face = Face(character);
            if (face != null)
            {
                var fi = UIKit.Node("Art", inner.transform).AddComponent<Image>();
                fi.sprite = face;
                fi.raycastTarget = false;
                if (grey) fi.color = new Color(0.55f, 0.55f, 0.6f);
                UIKit.Stretch(fi.gameObject);
            }
            return rim;
        }

        // ================================================================ map pins

        sealed class Pin
        {
            public GameObject Go;
            public string Key;
        }

        readonly Dictionary<string, Pin> _pins = new Dictionary<string, Pin>();

        /// <summary>One pin per territory project the player can see: unlocked ones say what they need, the next
        /// locked one when it opens. Called every frame from UpdateMarkers.</summary>
        void UpdateProjectPins(bool show)
        {
            var sites = ProjectSites.Instance;
            var seen = new HashSet<string>();
            if (show && sites != null && S.HaulageUnlocked)
            {
                var cam = CameraRig.Instance.Cam;
                bool nextLockedShown = false;
                foreach (var def in S.OpenChapters.Select(c => c.Def).Concat(DepthContent.Projects.OrderBy(d => d.UnlockLevel)))
                {
                    var pr = S.Progress(def.Id);
                    bool locked = !S.IsProjectUnlocked(def);
                    if (pr.done && Stories.Chapter(def.Id) == null) continue; // a finished chapter keeps its pin for the season
                    if (def.Requires != null && !S.Progress(def.Requires).done) continue; // hidden under the cloud bank
                    if (locked) { if (nextLockedShown) continue; nextLockedShown = true; }
                    var at = sites.PinAt(def.Id);
                    if (at == null) continue;
                    var sp = cam.WorldToScreenPoint(at.Value);
                    if (sp.z < 0) continue;
                    Vector2 local;
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_markers, sp, null, out local)) continue;
                    seen.Add(def.Id);
                    string key = PinKey(def, locked);
                    Pin pin;
                    if (!_pins.TryGetValue(def.Id, out pin) || pin.Key != key)
                    {
                        if (pin != null) Destroy(pin.Go);
                        pin = new Pin { Go = BuildPin(def, locked), Key = key };
                        _pins[def.Id] = pin;
                    }
                    pin.Go.SetActive(true);
                    var rt = UIKit.RT(pin.Go);
                    float scale = Mathf.Lerp(1.0f, 0.72f, Mathf.InverseLerp(60, 320, CameraRig.Instance.Distance));
                    rt.localScale = Vector3.one * scale;
                    rt.anchoredPosition = local;
                }
            }
            foreach (var kv in _pins) if (!seen.Contains(kv.Key)) kv.Value.Go.SetActive(false);
        }

        string PinKey(ProjectDef def, bool locked)
        {
            if (locked) return "L" + S.Level;
            if (StoryDirector.Instance != null && StoryDirector.Instance.IsNew(def.Id)) return "NEW";
            var pr = S.Progress(def.Id);
            if (pr.done) return "DONE";
            int need = S.StillToSend(def.Id);
            int moving = S.HaulersTo(def.Id).Length;
            return pr.stage + ":" + need + ":" + moving;
        }

        GameObject BuildPin(ProjectDef def, bool locked)
        {
            var route = Haulage.Route(def.Id);
            var go = UIKit.Node("Pin " + def.Id, _markers);
            var rt = UIKit.RT(go);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(300, 250);
            var col = UIKit.VStack(go, -14, 0, TextAnchor.LowerCenter);
            col.childForceExpandWidth = false;
            col.childForceExpandHeight = false;
            col.reverseArrangement = false;

            var face = FaceBadge(go.transform, route != null ? route.Character : "foreman", 132, locked);
            HudShadow(face);
            bool done = S.Progress(def.Id).done;
            bool isNew = !locked && !done && StoryDirector.Instance != null && StoryDirector.Instance.IsNew(def.Id);
            if (isNew)
            {
                // The storyline hasn't started: a NEW flag, and the pin bobs to draw the eye.
                var flag = Box(face.transform, UIKit.Red, 86, 38, "New");
                Row(flag.gameObject, 0, new RectOffset(0, 0, 0, 0), TextAnchor.MiddleCenter);
                T(flag.transform, "NEW", 26, Color.white, TextAnchor.MiddleCenter, true);
                Ignore(flag);
                UIKit.Place(flag.gameObject, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-14, -12), new Vector2(86, 38));
                go.AddComponent<PinBob>();
            }
            var ribbon = Box(go.transform, Palette.Hex(0x1F2737), -1, 48, "Name");
            ribbon.color = new Color(0.1f, 0.12f, 0.17f, 0.92f);
            Row(ribbon.gameObject, 0, new RectOffset(18, 18, 0, 0), TextAnchor.MiddleCenter);
            ribbon.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            T(ribbon.transform, ShortName(def), 30, Color.white, TextAnchor.MiddleCenter, true).horizontalOverflow = HorizontalWrapMode.Overflow;

            var need = Box(go.transform, Palette.Hex(0x2B3345), -1, 46, "Need");
            need.color = new Color(0.16f, 0.19f, 0.26f, 0.95f);
            Row(need.gameObject, 8, new RectOffset(12, 16, 2, 2), TextAnchor.MiddleCenter);
            need.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (done)
            {
                T(need.transform, "Finished", 26, BGood, TextAnchor.MiddleCenter, true).horizontalOverflow = HorizontalWrapMode.Overflow;
                CheckBadge(need.transform, 34);
            }
            else if (isNew)
            {
                T(need.transform, "Tap to hear the story", 26, BGold, TextAnchor.MiddleCenter, true).horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            else if (locked)
            {
                UIKit.Icon(need.transform, "lock", 32);
                T(need.transform, S.Level >= def.UnlockLevel ? "Locked" : "Level " + def.UnlockLevel, 28, Color.white, TextAnchor.MiddleCenter, true).horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            else
            {
                var pr = S.Progress(def.Id);
                var stage = S.StageOf(def, pr);
                int toSend = S.StillToSend(def.Id);
                var moving = S.HaulersTo(def.Id);
                if (toSend <= 0 && moving.Length > 0)
                {
                    ClockIcon(need.transform, 32);
                    var t = T(need.transform, "", 28, Color.white, TextAnchor.MiddleCenter, true);
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    var pid = def.Id;
                    go.AddComponent<PinTimer>().Tick = () =>
                    {
                        var m = S.HaulersTo(pid);
                        t.text = m.Length == 0 ? "" : Fmt.Time(m.Max(h => S.HaulRemaining(h)));
                    };
                }
                else
                {
                    UIKit.ResIcon(need.transform, stage.ResourceId, 36);
                    T(need.transform, Fmt.Num(toSend), 30, S.Amount(stage.ResourceId) > 0 ? Color.white : BBad, TextAnchor.MiddleCenter, true).horizontalOverflow = HorizontalWrapMode.Overflow;
                    if (moving.Length > 0) Pill(need.transform, null, moving.Length + " en route", 22, BGood, new Color(0, 0, 0, 0.25f));
                }
            }
            string id = def.Id;
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            Clickable(go, () => { if (locked) Toast(def.Name + ": " + S.ProjectLockText(def) + ".", false); else if (done) { _ordersTab = "story"; OpenContracts(); } else OpenProjectSite(id); });
            return go;
        }

        /// <summary>The site's character stepping in from the right, once.</summary>
        sealed class StepIn : MonoBehaviour
        {
            Vector2 _to; float _t; Graphic _i;
            void Start() { _to = ((RectTransform)transform).anchoredPosition; _i = GetComponent<Graphic>(); Update(); }
            void Update()
            {
                if (_t >= 1) return;
                _t = Mathf.Min(1, _t + Time.unscaledDeltaTime / 0.3f);
                float e = 1 - Mathf.Pow(1 - _t, 4);
                ((RectTransform)transform).anchoredPosition = _to + new Vector2(140 * (1 - e), 0);
                _i.color = new Color(1, 1, 1, e);
            }
        }

        sealed class PinBob : MonoBehaviour
        {
            void LateUpdate()
            {
                var rt = (RectTransform)transform;
                rt.anchoredPosition += new Vector2(0, Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * 14f);
            }
        }

        /// <summary>Per-frame label updates on a pin.</summary>
        sealed class PinTimer : MonoBehaviour
        {
            public Action Tick;
            float _t;
            void Update() { _t -= Time.unscaledDeltaTime; if (_t > 0) return; _t = 0.25f; Tick?.Invoke(); }
        }

        // ================================================================ destination pins

        readonly Dictionary<string, Pin> _destPins = new Dictionary<string, Pin>();

        /// <summary>A pin over every destination on the map: its name and cargo (a lock and level while closed);
        /// tapping it sends a train there.</summary>
        void UpdateDestinationPins(bool show)
        {
            var seen = new HashSet<string>();
            if (show && CameraRig.Instance != null)
            {
                var cam = CameraRig.Instance.Cam;
                foreach (var d in GameDatabase.Destinations)
                {
                    var at = DestinationSites.PinAt(d.Id);
                    if (at == null) continue;
                    var sp = cam.WorldToScreenPoint(at.Value);
                    if (sp.z < 0) continue;
                    Vector2 local;
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_markers, sp, null, out local)) continue;
                    seen.Add(d.Id);
                    bool locked = !S.IsDestinationUnlocked(d);
                    string key = locked ? "L" : "U";
                    Pin pin;
                    if (!_destPins.TryGetValue(d.Id, out pin) || pin.Key != key)
                    {
                        if (pin != null) Destroy(pin.Go);
                        pin = new Pin { Go = BuildDestPin(d, locked), Key = key };
                        _destPins[d.Id] = pin;
                    }
                    pin.Go.SetActive(true);
                    var rt = UIKit.RT(pin.Go);
                    rt.localScale = Vector3.one * Mathf.Lerp(0.95f, 0.66f, Mathf.InverseLerp(60, 320, CameraRig.Instance.Distance));
                    rt.anchoredPosition = local;
                }
            }
            foreach (var kv in _destPins) if (!seen.Contains(kv.Key)) kv.Value.Go.SetActive(false);
        }

        GameObject BuildDestPin(DestinationDef d, bool locked)
        {
            var go = UIKit.Node("Dest " + d.Id, _markers);
            go.transform.SetAsFirstSibling(); // under the project pins
            var rt = UIKit.RT(go);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(300, 140);
            var col = UIKit.VStack(go, -10, 0, TextAnchor.LowerCenter);
            col.childForceExpandWidth = false;
            col.childForceExpandHeight = false;
            var badge = UIKit.Node("Badge", go.transform);
            var bi = badge.AddComponent<Image>();
            bi.sprite = UIKit.Circle;
            bi.color = locked ? Palette.Hex(0x8A8F99) : Color.white;
            UIKit.Size(badge, 84, 84);
            HudShadow(badge);
            var holder = UIKit.Node("Icon", badge.transform);
            UIKit.Stretch(holder, 10);
            UIKit.HStack(holder, 0, 0, TextAnchor.MiddleCenter);
            if (locked) UIKit.Icon(holder.transform, "lock", 52);
            else if (d.IsTown) UIKit.Icon(holder.transform, "people", 60);
            else UIKit.ResIcon(holder.transform, d.ResourceId, 58);
            var ribbon = Box(go.transform, BCardDeep, -1, 44, "Name");
            ribbon.color = new Color(0.1f, 0.12f, 0.17f, 0.9f);
            Row(ribbon.gameObject, 6, new RectOffset(14, 14, 0, 0), TextAnchor.MiddleCenter);
            ribbon.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            T(ribbon.transform, locked ? d.Name + "  ·  Lv " + d.UnlockLevel : d.Name, 26, locked ? BLabel : Color.white, TextAnchor.MiddleCenter, true).horizontalOverflow = HorizontalWrapMode.Overflow;
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            string id = d.Id;
            Clickable(go, () => { if (locked) Toast(d.Name + " opens at level " + d.UnlockLevel + ".", false); else OpenTrainTo(id); });
            return go;
        }

        // ================================================================ the site view

        string _siteId;
        string _siteFilter = "all";

        /// <summary>One thing to do on the way to a resource.</summary>
        sealed class GetStep
        {
            public string ResId, Title, Note, Button, Now; // Now: the state in a few words, when there is nothing to do but wait or collect
            public int Have, Need; // Need 0: nothing to count
            public bool Done;
            public Action Do;
        }

        /// <summary>How a resource is come by, in order: what goes into it, then where it is made. Something raw is a single step.</summary>
        List<GetStep> StepsTo(string resId)
        {
            var steps = new List<GetStep>();
            var product = S.StoryActive ? S.StorySeason.Products.FirstOrDefault(p => p.Id == resId) : null;
            var maker = MakerOf(resId);
            if (product == null && maker == null) { steps.Add(FetchStep(resId, 0, false)); return steps; }
            string name = GameDatabase.Resource(resId).Name;
            var make = new GetStep { ResId = resId, Title = "Make " + name };
            bool under = false; // a batch is on: its goods are already in it
            if (product != null)
            {
                var job = S.State.story.jobs.FirstOrDefault(j => j.productId == resId);
                under = job != null;
                bool ready = job != null && job.endsAt <= S.Now;
                string why = S.CantProduceStory(product);
                make.Note = ready ? "A batch is finished at the " + S.StorySeason.WorksName : job != null ? "Ready in " + Fmt.Time(job.endsAt - S.Now) + " at the " + S.StorySeason.WorksName
                    : product.Recipe.Inputs.All(i => S.Amount(i.id) >= i.amount) && why != null ? why : S.StorySeason.WorksName + ": " + S.WorksBatch(product) + " in " + Fmt.Time(S.WorksSeconds(product));
                make.Now = ready ? name + " ready to collect" : job != null ? name + " in the making" : null;
                make.Button = ready ? "Collect" : "Workshop";
                make.Do = () => { if (ready) Result(S.CollectWorks(), Sfx.Coin); else GoGet(resId); };
            }
            else
            {
                var b = S.State.buildings.FirstOrDefault(x => x.defId == maker.Id);
                bool ready = b != null && S.IsProductionDone(b);
                under = b != null && (ready || S.IsProducing(b));
                make.Note = b == null ? "Build a " + maker.Name + " in town first" : ready ? "Finished at the " + maker.Name : under ? "The " + maker.Name + " is at work" : "At the " + maker.Name + " in town";
                make.Now = ready ? name + " ready to collect" : under ? name + " in the making" : null;
                make.Button = ready ? "Collect" : b == null ? "Build" : "Open";
                make.Do = () => { if (ready) Result(S.CollectProduction(b.uid)); else GoGet(resId); };
            }
            foreach (var i in (product != null ? product.Recipe : maker.Recipe).Inputs) steps.Add(FetchStep(i.id, i.amount, under));
            steps.Add(make);
            return steps;
        }

        GetStep FetchStep(string id, int need, bool under)
        {
            var res = GameDatabase.Resource(id);
            var src = SourceOf(id);
            var maker = MakerOf(id);
            bool raw = S.StoryActive && id == S.StorySeason.RawId, train = raw || src != null;
            return new GetStep
            {
                ResId = id, Have = S.Amount(id), Need = need, Done = need > 0 && (under || S.Amount(id) >= need),
                Title = (train ? "Send trains for " : maker != null ? "Make " : "Get ") + res.Name,
                Note = raw ? "Every train you unload brings some"
                    : src != null ? "From " + src.Name : maker != null ? "At the " + maker.Name + " in town" : "From orders and rewards",
                Button = train ? "Trains" : "Go", Do = () => GoGet(id),
            };
        }

        /// <summary>The next thing to do for a resource, for the site's info row.</summary>
        string NextStepTo(string resId)
        {
            var next = StepsTo(resId).First(x => !x.Done);
            if (next.Now != null) return next.Now + ".";
            string t = char.ToLowerInvariant(next.Title[0]) + next.Title.Substring(1);
            return "Next: " + t + (next.Need > 0 ? " (" + next.Have + " / " + next.Need + ")" : "");
        }

        /// <summary>How to get a resource: numbered steps with what is there and what is missing, each with the button that leads to it.
        /// The step to do now is lit.</summary>
        void GetMore(string resId)
        {
            var steps = StepsTo(resId);
            bool ship = SiteOpen && steps.Count > 1;
            ClearToasts(); // they would cover its title
            var dim = UIKit.Panel(_popupLayer, new Color(0, 0, 0, 0.75f), "GetMore");
            dim.sprite = null;
            UIKit.Stretch(dim.gameObject);
            var go = dim.gameObject;
            float h = 136 + (steps.Count + (ship ? 1 : 0)) * 142;
            var card = Box(dim.transform, BCardDeep, 1280, h, "Card");
            UIKit.Place(card.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1280, h));
            card.gameObject.AddComponent<WindowIntro>();
            Stack(card.gameObject, 14, new RectOffset(28, 28, 22, 26), TextAnchor.UpperCenter);
            var top = HBox(card.transform, 0, 0, TextAnchor.MiddleLeft, -1, 74);
            UIKit.Size(T1(top.transform, "How to get " + GameDatabase.Resource(resId).Name, 48, BGold, TextAnchor.MiddleLeft, true).gameObject, -1, -1, 1);
            Big(top.transform, "X", UIKit.Red, () => Destroy(go), 84, 72, true, 42);
            int now = steps.FindIndex(x => !x.Done), n = 0;
            foreach (var st in steps)
            {
                var x = st;
                bool here = n == now;
                var row = StepRow(card.transform, ++n, x.Done, here, x.ResId, x.Title, x.Note);
                if (x.Need > 0) UIKit.Size(T1(row, x.Done && x.Have < x.Need ? "In use" : Fmt.Num(x.Have) + " / " + x.Need, 40, x.Done ? BGood : BBad, TextAnchor.MiddleCenter, true).gameObject, 170, -1);
                Big(row, x.Button, here ? UIKit.Green : BBlue, () => { Destroy(go); if (x.Button != "Collect") CloseProjectSite(); x.Do(); }, 250, 90, true, 38);
            }
            if (ship) StepRow(card.transform, ++n, false, false, "", "Send them with a hauler", "Tap Send on a wagon or a mule train right here");
        }

        Transform StepRow(Transform p, int n, bool done, bool here, string resId, string title, string note)
        {
            var row = Box(p, here ? Palette.Hex(0x35496B) : BTile, -1, 128, "Step " + n);
            if (here) { var o = row.gameObject.AddComponent<Outline>(); o.effectColor = BGold; o.effectDistance = new Vector2(3, -3); }
            Row(row.gameObject, 18, new RectOffset(18, 16, 10, 10), TextAnchor.MiddleLeft);
            var num = Box(row.transform, done ? BGreen : here ? BGold : BCardDeep, 64, 64, "No");
            Row(num.gameObject, 0, new RectOffset(0, 0, 0, 0), TextAnchor.MiddleCenter);
            T(num.transform, n.ToString(), 38, here && !done ? Palette.Hex(0x4A3306) : Color.white, TextAnchor.MiddleCenter, !here || done);
            if (resId != "") UIKit.ResIcon(row.transform, resId, 92); else UIKit.Icon(row.transform, "crate", 80);
            var col = VBox(row.transform, 2, 0, TextAnchor.MiddleLeft, -1, -1, 1);
            T1(col.transform, title, 38, done ? BGood : Color.white, TextAnchor.MiddleLeft, true);
            T(col.transform, note, 28, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            return row.transform;
        }

        // The site view stays standing while it is open: a change redraws only the parts it touches, and every card keeps its
        // place, so the strip doesn't jump under a finger and a second tap can't land on another hauler's button.
        GameObject _site, _siteHead, _siteInfo;
        Transform _siteSafe, _siteCardList;
        string _siteShown, _siteHeadSig;
        bool _siteNarrow;
        readonly List<Action> _siteLive = new List<Action>();
        readonly List<SiteCard> _siteCards = new List<SiteCard>();
        float _siteTick;

        sealed class SiteCard
        {
            public string Key, Sig;
            public HaulerDef Def;
            public HaulerState Hauler; // null: one to buy
            public GameObject Go;
            public Action[] Live = new Action[0];
        }

        public bool SiteOpen { get { return _site != null; } }
        /// <summary>The project whose delivery view is open, or null.</summary>
        public string SiteId { get { return _siteId; } }

        /// <summary>Flies to a project on the map and opens its delivery view.</summary>
        public void OpenProjectSite(string projectId)
        {
            var def = DepthContent.Project(projectId);
            if (def == null) return;
            CloseWindow();
            if (!S.IsProjectUnlocked(def)) { Toast(def.Name + ": " + S.ProjectLockText(def) + ".", false); return; }
            if (ProjectSites.Instance != null) ProjectSites.Instance.Show(projectId);
            // A storyline's first visit: the characters tell what they want built, then the site opens.
            if (StoryDirector.Instance != null && StoryDirector.Instance.IsNew(projectId))
            {
                StoryDirector.Instance.Open(projectId, () => OpenProjectSite(projectId));
                return;
            }
            if (S.Progress(projectId).done) return; // nothing left to deliver: the camera shows it
            _siteId = projectId;
            BuildSiteView();
        }

        public void CloseProjectSite()
        {
            if (_site != null) Destroy(_site);
            _site = null;
            _siteId = null;
            _siteLive.Clear();
            _siteCards.Clear();
            SetHudVisible(!WindowOpen);
        }

        /// <summary>Rebuilds the open site view (on any change) and runs its live timers.</summary>
        void UpdateSiteView(bool dirty)
        {
            if (_siteId == null) return;
            if (WindowOpen) { CloseProjectSite(); return; }
            if (dirty) BuildSiteView();
            _siteTick -= Time.unscaledDeltaTime;
            if (_siteTick > 0) return;
            _siteTick = 0.25f;
            SetHudVisible(false); // a scene or a window that closed over the site brings it back
            if (!dirty) { SiteHead(DepthContent.Project(_siteId), S.Progress(_siteId)); SiteCards(); } // a batch finishes, Speed up gets cheaper
            foreach (var a in _siteLive.ToList()) a();
            foreach (var c in _siteCards) foreach (var a in c.Live) a();
        }

        void BuildSiteView()
        {
            var def = DepthContent.Project(_siteId);
            var pr = S.Progress(_siteId);
            if (def == null || pr.done || !S.IsProjectUnlocked(def)) { CloseProjectSite(); return; } // finished, or its season ended
            if (_site != null && _siteShown == _siteId && _siteNarrow == NarrowSite) { SiteHead(def, pr); SiteCards(); return; }
            bool first = _site == null;
            int layer = first ? -1 : _site.transform.GetSiblingIndex(); // a popup on top of the site stays on top
            if (_site != null) Destroy(_site);
            _siteShown = _siteId;
            _siteNarrow = NarrowSite;
            _siteHeadSig = null;
            _siteCards.Clear();
            SetHudVisible(false);
            var route = Haulage.Route(_siteId);

            var root = UIKit.Node("Site", _popupLayer);
            UIKit.Stretch(root);
            if (layer >= 0) root.transform.SetSiblingIndex(layer);
            _site = root;
            var block = root.AddComponent<Image>();
            block.color = new Color(0, 0, 0, 0); // the map stays visible but doesn't take taps while the view is up
            var safe = UIKit.Node("Safe", root.transform);
            UIKit.Stretch(safe);
            safe.AddComponent<SafeArea>();

            // The character fills the right side, waist up, and stands behind the band and the hauler cards.
            var tex = route != null ? Resources.Load<Texture2D>("UI/Story/char_" + route.Character) : null;
            if (tex != null)
            {
                var who = UIKit.Node("Character", safe.transform).AddComponent<RawImage>();
                who.texture = tex;
                who.raycastTarget = false;
                float h = NarrowSite ? 1300 : 1480, w = h * tex.width / tex.height;
                UIKit.Place(who.gameObject, new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(NarrowSite ? -280 : -360, -120), new Vector2(w, h));
                if (first) who.gameObject.AddComponent<StepIn>();
            }

            // Bottom band behind the hauler cards.
            var band = UIKit.Node("Band", safe.transform).AddComponent<Image>();
            band.sprite = Fade(true);
            band.color = new Color(0.05f, 0.07f, 0.1f, 0.88f);
            band.raycastTarget = false;
            UIKit.Anchor(band.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(-200, -200), new Vector2(200, 520));

            if (route != null)
            {
                var tag = Box(safe.transform, BCardDeep, -1, 54, "Who");
                tag.color = new Color(0.1f, 0.12f, 0.17f, 0.94f);
                Row(tag.gameObject, 0, new RectOffset(20, 20, 0, 0), TextAnchor.MiddleCenter);
                tag.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                T(tag.transform, route.CharacterName, 32, BGold, TextAnchor.MiddleCenter, true).horizontalOverflow = HorizontalWrapMode.Overflow;
                UIKit.Place(tag.gameObject, new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(NarrowSite ? -280 : -360, StripTop + 26), new Vector2(300, 54)); // just above the hauler strip and its filter tabs
            }

            _siteSafe = safe.transform;
            _siteHead = null;
            var area = UIKit.Node("Haulers", _siteSafe);
            UIKit.Anchor(area, new Vector2(0, 0), new Vector2(1, 0), new Vector2(30, 20), new Vector2(-30, StripTop));
            Stack(area, 12, new RectOffset(0, 0, 0, 0), TextAnchor.UpperLeft);
            _siteInfo = VBox(area.transform, 12, 0, TextAnchor.UpperLeft, -1, NarrowSite ? 140 : 64);
            _siteCardList = Scroller(HBox(area.transform, 0, 0, TextAnchor.UpperLeft, -1, 310).transform, "sitehaulers", true, 18);
            SiteHead(def, pr);
            SiteCards();
        }

        /// <summary>The stage card, the money and the info row, redrawn when something on them changed.</summary>
        void SiteHead(ProjectDef def, ProjectProgress pr)
        {
            string sig = pr.stage + "|" + pr.delivered + "|" + S.InFlight(def.Id) + "|" + S.StillToSend(def.Id) + "|" + S.MustChoose(def, pr) + "|" + S.StageOf(def, pr).ResourceId
                + "|" + S.Amount(S.StageOf(def, pr).ResourceId) + "|" + S.Coins + "|" + S.Nuggets + "|" + _siteFilter + "|" + (S.Amount(S.StageOf(def, pr).ResourceId) <= 0 ? NextStepTo(S.StageOf(def, pr).ResourceId) : "");
            if (sig == _siteHeadSig) return;
            _siteHeadSig = sig;
            _siteLive.Clear();
            if (_siteHead != null) Destroy(_siteHead);
            _siteHead = UIKit.Node("Head", _siteSafe);
            UIKit.Stretch(_siteHead);
            StageCard(_siteHead.transform, def, pr);
            TopRight(_siteHead.transform);
            foreach (Transform old in _siteInfo.transform) Destroy(old.gameObject);
            SiteInfo(_siteInfo.transform, def, pr);
        }

        /// <summary>The hauler cards: those that changed are redrawn where they stand; a hauler just bought takes the place of its Buy card.</summary>
        void SiteCards()
        {
            var def = DepthContent.Project(_siteId);
            if (def == null || _siteCardList == null) return;
            var route = Haulage.Route(def.Id);
            // Haulers at work here first, then the idle ones, then the rest of the yard, then ones to buy.
            var now = S.State.haulers
                .OrderBy(h => h.projectId == def.Id ? 0 : h.IsIdle ? 1 : 2)
                .ThenBy(h => { int l; double sec; return S.CantHaul(h, def.Id, out l, out sec) == null ? 0 : 1; })
                .ThenByDescending(h => S.HaulCapacity(h))
                .Select(h => new SiteCard { Key = "#" + h.uid, Def = Haulage.Hauler(h.defId), Hauler = h })
                .Concat(Haulage.Haulers.Where(d => Haulage.Distance(d, route) > 0 && S.HaulersOwned(d.Id) == 0).Select(d => new SiteCard { Key = d.Id, Def = d })).ToList();
            foreach (var gone in _siteCards.Where(c => now.All(n => n.Key != c.Key)).ToList())
            {
                int at = _siteCards.IndexOf(gone);
                var bought = now.FirstOrDefault(n => n.Def == gone.Def && _siteCards.All(c => c.Key != n.Key));
                if (bought != null) _siteCards[at] = bought; else _siteCards.RemoveAt(at);
                if (gone.Go != null) Destroy(gone.Go);
            }
            foreach (var n in now) if (_siteCards.All(c => c.Key != n.Key)) _siteCards.Add(n);

            for (int i = 0; i < _siteCards.Count; i++)
            {
                var c = _siteCards[i];
                var h = c.Hauler = c.Hauler == null ? null : S.Hauler(c.Hauler.uid);
                int load = 0; double secs = 0;
                string sig = h == null ? S.IsHaulerUnlocked(c.Def) + "|" + (c.Def.PriceNuggets > 0 ? S.Nuggets >= c.Def.PriceNuggets : S.Coins >= c.Def.PriceCoins)
                    : h.projectId + "|" + h.arrivesAt + "|" + h.level + "|" + S.CantHaul(h, def.Id, out load, out secs) + "|" + load + "|" + secs + "|" + S.WearOn + "|" + GameSession.Rating(S.WearOf(h))
                      + "|" + (S.TripsLeft(h) <= 0) + "|" + (S.Wrenches > 0) + (h.IsIdle ? "" : "|" + S.HaulRushCost(h) + "|" + (S.Nuggets >= S.HaulRushCost(h)));
                if (c.Go == null || sig != c.Sig)
                {
                    if (c.Go != null) { c.Go.SetActive(false); Destroy(c.Go); }
                    c.Sig = sig;
                    int was = _siteLive.Count;
                    c.Go = h != null ? HaulerCard(_siteCardList, h, def) : BuyHaulerCard(_siteCardList, c.Def);
                    c.Live = _siteLive.Skip(was).ToArray();
                    _siteLive.RemoveRange(was, _siteLive.Count - was);
                }
                c.Go.transform.SetSiblingIndex(i);
                c.Go.SetActive(_siteFilter == "all" || (_siteFilter == "water" ? c.Def.OnWater : _siteFilter == "rail" ? c.Def.OnRail : !c.Def.OnWater && !c.Def.OnRail));
            }
        }

        void TopRight(Transform p)
        {
            var row = HBox(p, 14, 0, TextAnchor.MiddleRight);
            UIKit.Place(row, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -24), new Vector2(900, 84));
            Pill(row.transform, tr => UIKit.CoinIcon(tr, 46), Fmt.Num(S.Coins), 36, null, new Color(0.08f, 0.1f, 0.14f, 0.92f));
            Pill(row.transform, tr => UIKit.NuggetIcon(tr, 46), Fmt.Num(S.Nuggets), 36, null, new Color(0.08f, 0.1f, 0.14f, 0.92f));
            Big(row.transform, "X", UIKit.Red, CloseProjectSite, 90, 84, true, 46);
        }

        void StageCard(Transform p, ProjectDef def, ProjectProgress pr)
        {
            var card = Box(p, BCardDeep, 620, -1, "Stage");
            card.color = new Color(0.12f, 0.15f, 0.21f, 0.94f);
            UIKit.Place(card.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -24), new Vector2(620, 520));
            Stack(card.gameObject, 12, new RectOffset(26, 26, 22, 22), TextAnchor.UpperLeft);
            T(card.transform, "Stage " + Mathf.Min(pr.stage + 1, def.Stages.Length) + " / " + def.Stages.Length, 28, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            T1(card.transform, ShortName(def), 52, BGold, TextAnchor.MiddleLeft, true);
            var stage = S.StageOf(def, pr);
            var res = GameDatabase.Resource(stage.ResourceId);
            int inFlight = S.InFlight(def.Id), toSend = S.StillToSend(def.Id);

            if (S.MustChoose(def, pr)) { ChoiceCard(card.transform, def, pr); return; }

            var goods = Box(card.transform, Palette.Hex(0xC9D3E3), -1, 190, "Goods");
            Row(goods.gameObject, 16, new RectOffset(14, 16, 14, 14), TextAnchor.MiddleLeft);
            var art = Box(goods.transform, Color.white, 160, 160, "Art");
            Row(art.gameObject, 0, new RectOffset(0, 0, 0, 0), TextAnchor.MiddleCenter);
            UIKit.ResIcon(art.transform, stage.ResourceId, 120);
            var col = VBox(goods.transform, 8, 0, TextAnchor.MiddleLeft, -1, -1, 1);
            T(col.transform, res.Name, 30, Palette.Hex(0x2B3345), TextAnchor.MiddleLeft, false, UIKit.Heading);
            if (toSend <= 0 && inFlight > 0)
            {
                T1(col.transform, "Haulers finishing the stage", 32, Palette.Hex(0x1F2737), TextAnchor.MiddleLeft);
                var trk = HBox(col.transform, 8, 0, TextAnchor.MiddleLeft, -1, 40);
                ClockIcon(trk.transform, 38);
                var fill = Track(trk.transform, 30, BGold);
                var left = T(fill.transform.parent, "", 26, Color.white, TextAnchor.MiddleRight, true);
                UIKit.Anchor(left.gameObject, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-10, 0));
                string pid = def.Id;
                Action live = () =>
                {
                    var m = S.HaulersTo(pid);
                    if (m.Length == 0) return;
                    var last = m.OrderByDescending(h => h.arrivesAt).First();
                    UIKit.SetBar(fill, S.HaulProgress(last));
                    left.text = Fmt.Time(S.HaulRemaining(last));
                };
                live(); _siteLive.Add(live);
            }
            else
            {
                var line = HBox(col.transform, 6, 0, TextAnchor.MiddleLeft, -1, 44);
                var dl = Box(line.transform, Color.white, -1, 44, "Deliver");
                UIKit.Size(dl.gameObject, -1, 44, 1);
                Row(dl.gameObject, 4, new RectOffset(14, 14, 0, 0), TextAnchor.MiddleLeft);
                UIKit.Size(T(dl.transform, "Deliver:", 30, Palette.Hex(0x1F2737), TextAnchor.MiddleLeft).gameObject, -1, -1, 1);
                T(dl.transform, Fmt.Num(stage.Amount - pr.delivered), 32, Palette.Hex(0x1F2737), TextAnchor.MiddleRight).horizontalOverflow = HorizontalWrapMode.Overflow;
                var bar = Track(col.transform, 22, BGreen);
                UIKit.SetBar(bar, (pr.delivered + inFlight) / (float)stage.Amount);
                var have = HBox(col.transform, 8, 0, TextAnchor.MiddleRight, -1, 40);
                Flex(have.transform);
                UIKit.Icon(have.transform, "crate", 36);
                T(have.transform, Fmt.Num(S.Amount(stage.ResourceId)), 30, S.Amount(stage.ResourceId) > 0 ? BGreen : BBad, TextAnchor.MiddleRight, true).horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            T(card.transform, "Rewards", 30, BGold, TextAnchor.MiddleLeft, false, UIKit.Heading);
            StageRewards(card.transform, stage);
            if (pr.stage == def.Stages.Length - 1 && !string.IsNullOrEmpty(def.PerkText)) T1(card.transform, def.PerkText, 28, BGood, TextAnchor.MiddleLeft, false, UIKit.Heading);
        }

        /// <summary>A stage with two needs: pick which one to meet, seeing what each asks and pays on top.</summary>
        void ChoiceCard(Transform p, ProjectDef def, ProjectProgress pr)
        {
            UIKit.Size(T(p, "Two needs, one load. Your choice stands.", 30, Color.white, TextAnchor.MiddleLeft, false, UIKit.Heading).gameObject, -1, 40);
            var first = def.Stages[pr.stage];
            string id = def.Id;
            int n = 0;
            foreach (var st in new[] { first, first.Alt })
            {
                int pick = ++n;
                var b = Box(p, BTile, -1, 164, "Choice " + pick);
                Row(b.gameObject, 14, new RectOffset(14, 14, 10, 10), TextAnchor.MiddleLeft);
                var art = Box(b.transform, Color.white, 128, 128, "Art");
                Row(art.gameObject, 0, new RectOffset(0, 0, 0, 0), TextAnchor.MiddleCenter);
                UIKit.ResIcon(art.transform, st.ResourceId, 98);
                var col = VBox(b.transform, 4, 0, TextAnchor.MiddleLeft, -1, -1, 1);
                T1(col.transform, st.Label, 34, Color.white, TextAnchor.MiddleLeft, true);
                T1(col.transform, st.Amount + " " + GameDatabase.Resource(st.ResourceId).Name, 28, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
                if (st.Bonus != null) GrantPills(HBox(col.transform, 8, 0, TextAnchor.MiddleLeft, -1, 48).transform, st.Bonus, 0);
                Big(b.transform, "Pick", UIKit.Green, () => Result(S.ChooseStage(id, pick), Sfx.Bell), 130, 84, true, 38);
            }
        }

        /// <summary>4:3 screens (iPad): the site's info row splits into two rows, so the hauler strip is taller.</summary>
        bool NarrowSite { get { return ((RectTransform)_canvas.transform).rect.width < 1900; } }
        float StripTop { get { return NarrowSite ? 476 : 400; } }

        /// <summary>What to do next, and the filters. On narrow (4:3, iPad) screens in two rows: message and Get button, then notes and filters.</summary>
        void SiteInfo(Transform area, ProjectDef def, ProjectProgress pr)
        {
            var stage = S.StageOf(def, pr);
            var res = GameDatabase.Resource(stage.ResourceId);
            int toSend = S.StillToSend(def.Id);
            var info = HBox(area, 12, 0, TextAnchor.MiddleLeft, -1, 64);
            var chip = Box(info.transform, BCardDeep, -1, 60, "Info");
            chip.color = new Color(0.1f, 0.12f, 0.17f, 0.94f);
            Row(chip.gameObject, 12, new RectOffset(14, 22, 0, 0), TextAnchor.MiddleLeft);
            chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var ib = Box(chip.transform, BBlue, 44, 44, "i");
            Row(ib.gameObject, 0, new RectOffset(0, 0, 0, 0), TextAnchor.MiddleCenter);
            T(ib.transform, "i", 32, Color.white, TextAnchor.MiddleCenter, true);
            string msg = S.MustChoose(def, pr) ? "Choose which need to meet first."
                : toSend <= 0 ? "The last batch is on its way."
                : S.Amount(stage.ResourceId) <= 0 ? NextStepTo(stage.ResourceId)
                : "Tap a hauler to deliver the " + res.Name + ".";
            T(chip.transform, msg, 32, Color.white, TextAnchor.MiddleLeft, false, UIKit.Heading).horizontalOverflow = HorizontalWrapMode.Overflow;
            if (toSend > 0 && S.Amount(stage.ResourceId) <= 0 && !S.MustChoose(def, pr))
            {
                string rid = stage.ResourceId;
                Big(info.transform, "Show me how", UIKit.Green, () => GetMore(rid), 260, 60, true, 30);
            }
            if (NarrowSite) info = HBox(area, 12, 0, TextAnchor.MiddleLeft, -1, 64);
            var route = Haulage.Route(def.Id);
            if (route != null && route.WaterMeters > 0) Pill(info.transform, null, "Boats can reach it", 26, BGood, new Color(0.1f, 0.12f, 0.17f, 0.9f));
            if (route != null && route.RailMeters > 0) Pill(info.transform, null, "Work trains too", 26, BGood, new Color(0.1f, 0.12f, 0.17f, 0.9f));

            // Filter by how they travel, like the depot.
            var tabs = HBox(info.transform, 8, 0, TextAnchor.MiddleRight, -1, 60, 1);
            var ways = new List<(string, string)> { ("all", "All"), ("road", "Road") };
            if (route != null && route.WaterMeters > 0) ways.Add(("water", "River"));
            if (route != null && route.RailMeters > 0) ways.Add(("rail", "Rail"));
            if (ways.All(w => w.Item1 != _siteFilter)) _siteFilter = "all";
            if (ways.Count > 2) foreach (var f in ways)
            {
                string key = f.Item1;
                Big(tabs.transform, f.Item2, _siteFilter == key ? UIKit.Gold : UIKit.WoodLight, () => { if (_siteFilter == key) return; _siteFilter = key; BuildSiteView(); var sr = _siteCardList.GetComponentInParent<ScrollRect>(); sr.StopMovement(); sr.horizontalNormalizedPosition = 0; }, 128, 56, true, 26);
            }
        }

        static Color RarityTop(Rarity r)
        {
            switch (r)
            {
                case Rarity.Uncommon: return Palette.Hex(0x5C8A4A);
                case Rarity.Rare: return Palette.Hex(0x4F6FB8);
                case Rarity.Epic: return Palette.Hex(0x8A55C0);
                case Rarity.Legendary: return Palette.Hex(0xC08A2A);
                default: return Palette.Hex(0x8A8F99);
            }
        }

        GameObject CardShell(Transform p, HaulerDef d, out Transform artZone, out Transform foot, bool highlight)
        {
            var card = Box(p, BCardDeep, 330, 300, "Hauler " + d.Id);
            card.color = new Color(0.13f, 0.16f, 0.22f, 0.97f);
            if (highlight)
            {
                var o = card.gameObject.AddComponent<Outline>();
                o.effectColor = BGold;
                o.effectDistance = new Vector2(4, -4);
            }
            Stack(card.gameObject, 8, new RectOffset(12, 12, 10, 12), TextAnchor.UpperLeft);
            T1(card.transform, d.Name, 30, Color.white, TextAnchor.MiddleLeft, false, UIKit.Heading);
            var art = Box(card.transform, RarityTop(d.Rarity), -1, 170, "Art");
            UIKit.Size(art.gameObject, -1, 170);
            var tex = ModelIcons.Hauler(d);
            if (tex != null)
            {
                var img = ModelIcons.Image(art.transform, tex, 290, 168);
                UIKit.Place(img.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(290, 168));
            }
            artZone = art.transform;
            var f = HBox(card.transform, 8, 0, TextAnchor.MiddleLeft, -1, 74);
            foot = f.transform;
            return card.gameObject;
        }

        GameObject HaulerCard(Transform p, HaulerState h, ProjectDef def)
        {
            var d = Haulage.Hauler(h.defId);
            int load; double secs;
            string why = S.CantHaul(h, def.Id, out load, out secs);
            bool here = h.projectId == def.Id;
            Transform art, foot;
            var card = CardShell(p, d, out art, out foot, why == null);
            int uid = h.uid;

            if (here || !h.IsIdle)
            {
                // Out on a delivery: a timer over the art, Speed up underneath.
                var shade = Box(art, new Color(0.05f, 0.07f, 0.1f, 0.55f), -1, -1, "Busy");
                UIKit.Stretch(shade.gameObject);
                var tag = Pill(art, null, here ? "Delivering" : "On a delivery", 28, Color.white, new Color(0.1f, 0.12f, 0.17f, 0.9f));
                Ignore(tag);
                UIKit.Place(tag, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(240, 46));
                var trk = HBox(art, 8, 0, TextAnchor.MiddleLeft, 260, 36);
                Ignore(trk);
                UIKit.Place(trk, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(260, 36));
                ClockIcon(trk.transform, 34);
                var fill = Track(trk.transform, 28, BGold);
                var left = T(fill.transform.parent, "", 24, Color.white, TextAnchor.MiddleRight, true);
                UIKit.Anchor(left.gameObject, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-10, 0));
                Action live = () => { var x = S.Hauler(uid); if (x == null || x.IsIdle) return; UIKit.SetBar(fill, S.HaulProgress(x)); left.text = Fmt.Time(S.HaulRemaining(x)); };
                live(); _siteLive.Add(live);
                int cost = S.HaulRushCost(h);
                PriceBtn(foot, "Speed up", BBlue, tr => UIKit.NuggetIcon(tr, 40), cost.ToString(), () => Result(S.RushHauler(uid), Sfx.Deliver), 306, 70, S.Nuggets >= cost, 32);
                return card;
            }

            bool worn = S.TripsLeft(h) <= 0;
            if (S.WearOn)
            {
                var dur = Pill(art, tr => UIKit.Icon(tr, "tools", 28), GameSession.Rating(S.WearOf(h)) + " / 100", 24, worn ? BBad : Color.white, new Color(0.1f, 0.12f, 0.17f, 0.9f));
                Ignore(dur);
                UIKit.Place(dur, new Vector2(0, 0), new Vector2(0, 0), new Vector2(8, 8), new Vector2(158, 44));
            }
            if (worn)
            {
                // Worn down: the same button the Depot gives, a wrench in hand or the way to one.
                if (S.Wrenches > 0) Big(foot, "Repair +" + Balance.WrenchPoints, UIKit.Gold, () => Result(S.RepairHauler(uid), Sfx.Build), 306, 70, true, 34);
                else Big(foot, "Get wrench", UIKit.Gold, OpenRepairShop, 306, 70, true, 34);
                return card;
            }

            Pill(foot, tr => UIKit.Icon(tr, "crate", 34), (why == null ? load : S.HaulCapacity(h)) + " / " + S.HaulCapacity(h), 28, null, BTile);
            if (secs > 0) Pill(foot, tr => ClockIcon(tr, 32), Fmt.Time(secs), 28, null, BTile);
            if (h.level > 1) Pill(foot, null, "Lv " + h.level, 26, BGold, BTile);
            if (why == null)
            {
                string pid = def.Id;
                card.GetComponent<Image>().raycastTarget = true;
                Clickable(card, () => SendFromSite(uid, pid));
                var go = Big(art, "Send", UIKit.Green, () => SendFromSite(uid, pid), 150, 64, true, 34);
                Ignore(go);
                UIKit.Place(go.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-8, 8), new Vector2(150, 64));
            }
            else
            {
                var shade = Box(art, new Color(0.05f, 0.07f, 0.1f, 0.5f), -1, -1, "No");
                UIKit.Stretch(shade.gameObject);
                var msg = T(art, why, 24, Color.white, TextAnchor.MiddleCenter, true);
                UIKit.Anchor(msg.gameObject, Vector2.zero, Vector2.one, new Vector2(10, 10), new Vector2(-10, -10));
            }
            return card;
        }

        /// <summary>Takes a widget out of its parent's layout (it is placed by hand).</summary>
        static void Ignore(Component c) { Ignore(c.gameObject); }
        static void Ignore(GameObject go)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
        }

        void SendFromSite(int uid, string projectId)
        {
            var r = S.SendHauler(uid, projectId);
            Result(r, Sfx.Deliver);
            if (r.Ok) Haptics.Play(Haptic.Light);
        }

        GameObject BuyHaulerCard(Transform p, HaulerDef d)
        {
            Transform art, foot;
            bool locked = !S.IsHaulerUnlocked(d);
            var card = CardShell(p, d, out art, out foot, false);
            var shade = Box(art, new Color(0.05f, 0.07f, 0.1f, locked ? 0.65f : 0.35f), -1, -1, "Shade");
            UIKit.Stretch(shade.gameObject);
            var tag = Pill(art, locked ? (Action<Transform>)(tr => UIKit.Icon(tr, "lock", 30)) : null, locked ? "Level " + d.UnlockLevel : "Not owned", 28, Color.white, new Color(0.1f, 0.12f, 0.17f, 0.9f));
            Ignore(tag);
            UIKit.Place(tag, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(220, 46));
            if (locked)
            {
                Pill(foot, tr => UIKit.Icon(tr, "crate", 34), Haulage.CapacityAt(d, 1).ToString(), 28, BLabel, BTile);
                PriceTag(foot, d, false);
                return card;
            }
            PriceBtnFor(foot, d, 306, 70);
            return card;
        }

        void PriceTag(Transform p, HaulerDef d, bool can)
        {
            bool nug = d.PriceNuggets > 0;
            Pill(p, tr => { if (nug) UIKit.NuggetIcon(tr, 38); else UIKit.CoinIcon(tr, 38); }, Fmt.Num(nug ? d.PriceNuggets : d.PriceCoins), 28, can ? Color.white : BBad, BTile);
        }

        void PriceBtnFor(Transform p, HaulerDef d, float w, float h)
        {
            bool nug = d.PriceNuggets > 0;
            int price = nug ? d.PriceNuggets : d.PriceCoins;
            bool can = (nug ? S.Nuggets : S.Coins) >= price;
            string id = d.Id;
            PriceBtn(p, "Buy", can ? UIKit.Green : UIKit.Disabled, tr => { if (nug) UIKit.NuggetIcon(tr, 40); else UIKit.CoinIcon(tr, 40); }, Fmt.Num(price),
                () => Result(S.BuyHauler(id), Sfx.Bell), w, h, true, 32);
        }

        // ================================================================ Depot: Haulers tab

        void HaulerDepot(Transform body)
        {
            _boardSub = S.State.haulers.Count + " in the freight yard";
            var panel = Box(body, BTile, -1, -1, "Panel");
            UIKit.Stretch(panel.gameObject);
            Stack(panel.gameObject, 10, new RectOffset(14, 14, 12, 14));
            if (!S.HaulageUnlocked)
            {
                T(panel.transform, "Haulers carry goods by road and river to territory projects. They arrive with the first project at level " + Haulage.UnlockLevel + ".", 32, Color.white, TextAnchor.MiddleCenter, false, UIKit.Heading);
                return;
            }
            T1(panel.transform, "Wagons take the roads, boats the lake and the river. Tap a project's pin on the map to send them.", 30, Color.white, TextAnchor.MiddleLeft, false, UIKit.Heading);
            var cards = Scroller(panel.transform, "haulershop", true, 16);
            foreach (var d in Haulage.Haulers)
            {
                var mine = S.State.haulers.Where(h => h.defId == d.Id).ToList();
                if (mine.Count == 0) { YardBuyCard(cards, d); continue; }
                foreach (var h in mine) YardCard(cards, h, d);
            }
        }

        /// <summary>A hauler's picture on its rarity colour.</summary>
        static Image YardArt(Transform p, HaulerDef d, bool locked)
        {
            var art = Box(p, RarityTop(d.Rarity), -1, 280, "Art");
            var tex = ModelIcons.Hauler(d);
            if (tex == null) return art;
            var img = ModelIcons.Image(art.transform, tex, 480, 274);
            UIKit.Place(img.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480, 274));
            if (locked) img.color = new Color(0.2f, 0.2f, 0.25f);
            return art;
        }

        void YardBuyCard(Transform p, HaulerDef d)
        {
            var card = Box(p, BCardDeep, 520, -1, "Buy " + d.Id);
            Stack(card.gameObject, 12, new RectOffset(18, 18, 16, 18), TextAnchor.UpperLeft);
            bool locked = !S.IsHaulerUnlocked(d);
            UIKit.Size(T1(card.transform, d.Name, 46, BGold, TextAnchor.MiddleLeft, true).gameObject, -1, 54);
            YardArt(card.transform, d, locked);
            var stats = HBox(card.transform, 8, 0, TextAnchor.MiddleLeft, -1, 60);
            Pill(stats.transform, tr => UIKit.Icon(tr, "crate", 44), Haulage.CapacityAt(d, 1) + " per trip", 34, null, BTile);
            Pill(stats.transform, null, d.Speed.ToString("0.0") + " m/s", 34, null, BTile);
            T1(card.transform, (d.OnWater ? "River & lake" : d.OnRail ? "Rail · to the railhead" : d.Kind == HaulKind.Truck ? "Road · motor" : "Road · horse-drawn") + " · " + d.Rarity, 32, BLabel, TextAnchor.MiddleLeft, false, UIKit.Heading);
            Flex(card.transform);
            if (locked) Big(card.transform, Locks.Text(d.UnlockLevel), UIKit.Disabled, null, -1, 88, false, 36);
            else PriceBtnFor(card.transform, d, -1, 88);
        }

        void YardCard(Transform p, HaulerState h, HaulerDef d)
        {
            var card = Box(p, BCardDeep, 520, -1, "Own " + d.Id);
            Stack(card.gameObject, 12, new RectOffset(18, 18, 16, 18), TextAnchor.UpperLeft);
            var top = HBox(card.transform, 8, 0, TextAnchor.MiddleLeft, -1, 54);
            UIKit.Size(T1(top.transform, d.Name, 46, BGold, TextAnchor.MiddleLeft, true).gameObject, -1, -1, 1);
            Pill(top.transform, null, h.level >= Haulage.MaxLevel ? "Full" : "Lv " + h.level, 34, Color.white, BTile);
            var art = YardArt(card.transform, d, false);
            Float(Pill(art.transform, null, h.IsIdle ? (d.OnWater ? "At the landing" : d.OnRail ? "On the yard siding" : "In the yard") : "Hauling to " + ShortName(DepthContent.Project(h.projectId)), 30, h.IsIdle ? BGood : Color.white, new Color(0.06f, 0.08f, 0.11f, 0.85f)), new Vector2(0, 1), new Vector2(8, -8));
            var over = new Color(0.06f, 0.08f, 0.11f, 0.85f);
            Float(Pill(art.transform, tr => UIKit.Icon(tr, "crate", 42), S.HaulCapacity(h) + " / " + Haulage.CapacityAt(d, Haulage.MaxLevel), 34, null, over), new Vector2(0, 0), new Vector2(8, 8));
            Float(Pill(art.transform, null, d.Speed.ToString("0.0") + " m/s", 34, null, over), new Vector2(1, 0), new Vector2(-8, 8));
            int uid = h.uid;
            ConditionRow(card.transform, S.WearOf(h), h.durability, () => S.RepairHauler(uid), () => OpenVehicle(VehicleKind.Hauler, uid));
            Flex(card.transform);
            if (!S.WearOn) Big(card.transform, "Improve", BBlue, () => OpenVehicle(VehicleKind.Hauler, uid), -1, 72, true, 38);
            int sell = Haulage.SellPrice(d, h.level);
            PriceBtn(card.transform, "Sell", UIKit.Red, tr => UIKit.CoinIcon(tr, 40), Fmt.Num(sell), () =>
            {
                string why = S.CantSellHauler(S.Hauler(uid));
                if (why != null) { Toast(why, false); return; }
                Result(S.SellHauler(uid), Sfx.Coin);
            }, -1, 78, true, 38);
        }
    }
}
