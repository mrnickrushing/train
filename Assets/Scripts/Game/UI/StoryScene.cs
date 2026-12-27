using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ironhorse.Game
{
    /// <summary>One line of dialogue: who says it and what they say.</summary>
    public struct StoryLine
    {
        public string Speaker, Text;
        public StoryLine(string speaker, string text) { Speaker = speaker; Text = text; }
    }

    /// <summary>
    /// Story scene: black bars above and below the live map (or a painted backdrop when one is given), two large
    /// characters at the sides with the listener dimmed, and one big speech box with the speaker's name on a tab. Tap
    /// finishes the line, then advances. Skip asks once more ("Skip all") so a stray tap doesn't lose the story.
    /// </summary>
    public static class StoryScene
    {
        public sealed class Actor
        {
            public string Name, Role, Art;
            public Color Tab;
            public Actor(string name, string role, string art, uint tab) { Name = name; Role = role; Art = art; Tab = Palette.Hex(tab); }
        }

        public static readonly Dictionary<string, Actor> Cast = new Dictionary<string, Actor>
        {
            { "hank", new Actor("Hank", "Foreman", "char_foreman", 0x2F6FB5) },
            { "clara", new Actor("Clara Whitlock", "Engineer", "char_engineer", 0xE0A52C) },
            { "silas", new Actor("Mr. Pemberton", "Investor", "char_investor", 0x3F7A4A) },
            { "cyrus", new Actor("Cyrus Blackwell", "Rival Baron", "char_rival", 0x7A1E22) },
            { "mags", new Actor("Mags Tull", "Snow Boss", "char_mags", 0x3E86B8) },
            { "amos", new Actor("Dr. Amos Reed", "Physician", "char_amos", 0x7C3040) },
            { "zora", new Actor("Zora Bellamy", "Showrunner", "char_zora", 0xB93A2C) },
            { "otto", new Actor("Otto Lindqvist", "Aeronaut", "char_otto", 0x8A5A2A) },
            { "ines", new Actor("Inés Calderón", "River Captain", "char_ines", 0x2C5E92) },
            { "joss", new Actor("Joss Harlan", "Levee Boss", "char_joss", 0xB98516) },
            { "wren", new Actor("Prof. Wren Adeyemi", "Bone Hunter", "char_wren", 0x5F7A3A) },
            { "tobias", new Actor("Tobias Quill", "Reporter", "char_tobias", 0x3F6B4F) },
        };

        const float Bar = 92; // letterbox bars

        /// <summary>Queues the scene behind any other full-screen moment. No backdrop: the live map shows.</summary>
        public static void Play(string backdrop, StoryLine[] lines)
        {
            if (Celebrations.Instance == null || lines == null || lines.Length == 0) return;
            Celebrations.Instance.Enqueue(() => Run(backdrop, lines));
        }

        static Texture2D LoadBackdrop(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var folder in new[] { "UI/Story/", "UI/Cinematics/", "UI/" })
            {
                var t = Resources.Load<Texture2D>(folder + id);
                if (t != null) return t;
            }
            return null;
        }

        static float EaseOut(float t) { return 1 - Mathf.Pow(1 - Mathf.Clamp01(t), 4); }

        static IEnumerator Run(string backdrop, StoryLine[] lines)
        {
            var layer = Celebrations.Instance.transform;
            if (UIRoot.Instance != null) UIRoot.Instance.SetHudVisible(false);
            var root = UIKit.Panel(layer, new Color(0, 0, 0, 0.12f), "Story");
            root.sprite = null;
            UIKit.Stretch(root.gameObject);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;

            var bg = LoadBackdrop(backdrop);
            if (bg != null)
            {
                root.color = Color.black;
                var raw = UIKit.Node("Backdrop", root.transform).AddComponent<RawImage>();
                raw.texture = bg;
                raw.color = new Color(0.86f, 0.86f, 0.88f);
                raw.raycastTarget = false;
                UIKit.Stretch(raw.gameObject);
                var fit = raw.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = bg.width / (float)bg.height;
            }

            // Cast: first speaker stands left, the second right; a third takes the second's place when their line comes.
            var sides = new Dictionary<string, int>();
            foreach (var l in lines) if (!sides.ContainsKey(l.Speaker)) sides[l.Speaker] = sides.Count == 0 ? -1 : 1;
            var figures = new Dictionary<string, Image>();
            foreach (var kv in sides)
            {
                var tex = Resources.Load<Texture2D>("UI/Story/" + Cast[kv.Key].Art);
                if (tex == null) continue;
                var img = UIKit.Node("Figure " + kv.Key, root.transform).AddComponent<Image>();
                img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0));
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = new Color(1, 1, 1, 0);
                // Waist up: the figure is taller than the picture and stands behind the lower bar.
                float h = 1380, w = h * tex.width / tex.height;
                float x = kv.Value < 0 ? 0 : 1;
                UIKit.Place(img.gameObject, new Vector2(x, 0), new Vector2(0.5f, 0), new Vector2(-kv.Value * 330, 840 - h), new Vector2(w, h));
                figures[kv.Key] = img;
            }

            Image top = LetterBar(root.transform, 1), bottom = LetterBar(root.transform, 0);

            // Speech box, with the speaker's role and name on a tab and a pointer toward them.
            var box = UIKit.Panel(root.transform, Palette.Hex(0xE9E6D3), "Speech", UIKit.RoundedSmall, true);
            var brt = UIKit.Place(box.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, Bar + 96), new Vector2(1120, 206));
            var boxGroup = box.gameObject.AddComponent<CanvasGroup>();
            var tip = UIKit.Panel(box.transform, box.color, "Pointer", UIKit.RoundedSmall);
            tip.transform.localRotation = Quaternion.Euler(0, 0, 45);
            var tab = UIKit.Panel(box.transform, UIKit.Blue, "NameTab", UIKit.RoundedSmall);
            UIKit.HStack(tab.gameObject, 14, 0, TextAnchor.MiddleCenter).padding = new RectOffset(20, 20, 0, 0);
            tab.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var role = Label(tab.transform, 30, new Color(1, 1, 1, 0.82f));
            var rule = UIKit.Panel(tab.transform, new Color(0, 0, 0, 0.35f), "Rule", null);
            rule.sprite = null;
            UIKit.Size(rule.gameObject, 3, 34);
            var who = Label(tab.transform, 34, Color.white);
            UIKit.Stroke(who, new Color(0, 0, 0, 0.55f), 1.6f);
            var trt = UIKit.RT(tab.gameObject);
            trt.sizeDelta = new Vector2(400, 58);
            var body = Label(box.transform, 44, Palette.Hex(0x3A3F47), TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            UIKit.Anchor(body.gameObject, Vector2.zero, Vector2.one, new Vector2(38, 18), new Vector2(-38, -34));
            var hint = Label(root.transform, 34, Palette.Hex(0xE9E6D3), TextAnchor.MiddleCenter);
            hint.text = "Tap Anywhere to Continue";
            UIKit.Stroke(hint, new Color(0, 0, 0, 0.8f), 2f);
            UIKit.Place(hint.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, Bar + 22), new Vector2(900, 52));

            bool tapped = false, skip = false, asked = false;
            var tap = root.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(() => tapped = true);
            var corner = UIKit.Node("Corner", root.transform);
            UIKit.Stretch(corner);
            corner.AddComponent<SafeArea>();
            Button skipBtn = null;
            System.Action makeSkip = null;
            makeSkip = () =>
            {
                if (skipBtn != null) Object.Destroy(skipBtn.gameObject);
                float w = asked ? 240 : 130;
                skipBtn = UIKit.Btn(corner.transform, asked ? "Skip All" : "Skip", UIKit.WoodLight, () => { if (asked) skip = true; else { asked = true; makeSkip(); } }, 28, w, 76);
                UIKit.Place(skipBtn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -Bar - 18), new Vector2(w, 76));
            };
            makeSkip();

            // Everything eases in together: bars close, the first speaker steps in from their side.
            string speaker = null, right = null;
            float since = 0;
            System.Action pose = () =>
            {
                foreach (var kv in figures)
                {
                    int side = sides[kv.Key];
                    bool on = side < 0 || kv.Key == right, speaking = kv.Key == speaker;
                    float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 11);
                    var want = speaking ? Color.white : new Color(0.5f, 0.52f, 0.58f, 1);
                    want.a = on ? 1 : 0;
                    kv.Value.color = Color.Lerp(kv.Value.color, want, k);
                    var rt = kv.Value.rectTransform;
                    float x = -side * (on ? 330 : 210);
                    rt.anchoredPosition = new Vector2(Mathf.Lerp(rt.anchoredPosition.x, x, k), rt.anchoredPosition.y);
                }
                since += Time.unscaledDeltaTime;
                float e = EaseOut(since / 0.22f);
                boxGroup.alpha = e;
                box.transform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1, e);
            };
            foreach (var kv in figures) kv.Value.rectTransform.anchoredPosition += new Vector2(sides[kv.Key] * 120, 0);
            foreach (var l in lines) if (sides[l.Speaker] > 0) { right = l.Speaker; break; }
            boxGroup.alpha = 0;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / 0.28f)
            {
                float e = EaseOut(t);
                group.alpha = e;
                top.rectTransform.anchoredPosition = new Vector2(0, Bar * (1 - e));
                bottom.rectTransform.anchoredPosition = new Vector2(0, -Bar * (1 - e));
                yield return null;
            }
            group.alpha = 1;
            top.rectTransform.anchoredPosition = bottom.rectTransform.anchoredPosition = Vector2.zero;

            foreach (var line in lines)
            {
                if (skip) break;
                var a = Cast[line.Speaker];
                int side = sides[line.Speaker];
                if (side > 0) right = line.Speaker;
                if (speaker != line.Speaker) since = 0;
                speaker = line.Speaker;
                float edge = side < 0 ? 0 : 1;
                brt.anchoredPosition = new Vector2(side * 40, brt.anchoredPosition.y);
                trt.anchorMin = trt.anchorMax = new Vector2(edge, 1);
                trt.pivot = new Vector2(edge, 0);
                trt.anchoredPosition = new Vector2(-side * 34, -14);
                UIKit.Place(tip.gameObject, new Vector2(edge, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34));
                role.text = a.Role;
                who.text = a.Name;
                tab.color = a.Tab;
                AudioManager.Play(Sfx.Click, 0.4f);

                // Typewriter
                tapped = false;
                float shown = 0;
                while (shown < line.Text.Length && !tapped && !skip)
                {
                    shown += Time.unscaledDeltaTime * 55f;
                    body.text = line.Text.Substring(0, Mathf.Min(line.Text.Length, (int)shown));
                    pose();
                    yield return null;
                }
                body.text = line.Text;
                tapped = false;
                while (!tapped && !skip) { pose(); yield return null; }
            }

            for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / 0.18f) { group.alpha = t; yield return null; }
            Object.Destroy(root.gameObject);
            if (UIRoot.Instance != null) UIRoot.Instance.SetHudVisible(!UIRoot.Instance.WindowOpen && !UIRoot.Instance.SiteOpen);
        }

        static Image LetterBar(Transform p, float y)
        {
            var bar = UIKit.Panel(p, Color.black, "Bar", null);
            bar.sprite = null;
            bar.raycastTarget = false;
            UIKit.Anchor(bar.gameObject, new Vector2(0, y), new Vector2(1, y), new Vector2(0, y > 0 ? -Bar : 0), new Vector2(0, y > 0 ? 0 : Bar));
            bar.rectTransform.pivot = new Vector2(0.5f, y);
            return bar;
        }

        static Text Label(Transform p, int px, Color c, TextAnchor a = TextAnchor.MiddleCenter)
        {
            var t = UIKit.Label(p, "", 20, c, a);
            t.font = UIKit.Display;
            t.fontStyle = FontStyle.Normal;
            t.fontSize = px;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
