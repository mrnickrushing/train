using Ironhorse.Core;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// The valley in December (1st to 26th, the player's clock): snow on the ground (Terrain.shader _SnowCover),
    /// gently falling snow around the camera, and the town Christmas tree with its lights. Everything goes
    /// away by itself when the season ends (checked every few seconds).
    /// </summary>
    public sealed class ChristmasWorld : MonoBehaviour
    {
        /// <summary>The town Christmas tree: the open ground in front of the depot, east of the platform steps.</summary>
        public static readonly Vector3 TreeSpot = new Vector3(18f, 0, -10f);

        ParticleSystem _snow;
        GameObject _tree;
        GameObject _twinkle;
        GameObject _sleigh;
        float _lightScan;
        readonly System.Collections.Generic.List<GameObject> _eaveLights = new System.Collections.Generic.List<GameObject>();
        Vector3 _from, _to;
        float _flyT = -1, _flyLen, _nextFlight;
        bool _wasNight;

        /// <summary>Where Santa's sleigh is while it crosses the sky (null otherwise); the UI pins its marker here.</summary>
        public static Vector3? SleighAt { get; private set; }
        public static ChristmasWorld Instance { get; private set; }
        float _twinkleAt;
        bool _on, _snowOn;
        float _check;
        float _cover;

        void Awake() { Instance = this; }

        /// <summary>Snow lies at Christmas and while the story season calls for it.</summary>
        static bool WantSnow { get { var s = G.Session; return s != null && (s.ChristmasSeason || (s.StoryActive && s.StorySeason.Snow)); } }

        void Start() { Apply(G.Session != null && G.Session.ChristmasSeason); Snowfall(WantSnow); _cover = _snowOn ? 1 : 0; Shader.SetGlobalFloat("_SnowCover", _cover); }

        void Update()
        {
            _check -= Time.unscaledDeltaTime;
            if (_check <= 0)
            {
                _check = 5;
                bool want = G.Session != null && G.Session.ChristmasSeason;
                if (want != _on) Apply(want);
                if (WantSnow != _snowOn) Snowfall(!_snowOn);
            }
            // The snow settles (or melts) over a few seconds rather than popping.
            float target = _snowOn ? 1 : 0;
            if (!Mathf.Approximately(_cover, target))
            {
                _cover = Mathf.MoveTowards(_cover, target, Time.unscaledDeltaTime * 0.25f);
                Shader.SetGlobalFloat("_SnowCover", _cover);
            }
            if (_snow != null && CameraRig.Instance != null) FollowCamera();
            UpdateSleigh();
            if (_on && Time.unscaledTime >= _lightScan) LightNextBuilding();
            // Half the fairy lights blink off now and then: a slow, uneven twinkle.
            if (_twinkle != null && Time.unscaledTime >= _twinkleAt)
            {
                _twinkle.SetActive(!_twinkle.activeSelf);
                _twinkleAt = Time.unscaledTime + (_twinkle.activeSelf ? Random.Range(0.6f, 1.6f) : Random.Range(0.25f, 0.5f));
            }
        }

        void OnDestroy() { Shader.SetGlobalFloat("_SnowCover", 0); SleighAt = null; if (Instance == this) Instance = null; }

        // ---------------------------------------------------------------- lights on the eaves

        /// <summary>Hangs a string of bulbs on one unlit building per call (spreads the collider work over frames).</summary>
        void LightNextBuilding()
        {
            _lightScan = Time.unscaledTime + 0.05f;
            foreach (var b in ModelRegistry.LiveBuildings)
            {
                if (b == null || !b.activeInHierarchy || b.name == "xmas_tree" || b.name == "construction_site") continue;
                if (b.transform.Find("Christmas Lights") != null) continue;
                var lights = EaveLights(b);
                if (lights != null) _eaveLights.Add(lights);
                return;
            }
            _lightScan = Time.unscaledTime + 2f; // all lit: look again for new buildings in a while
        }

        /// <summary>
        /// Bulbs along the roof edges: rays straight down just inside the model's footprint outline find the eaves;
        /// hits low on the walls or on the ground are skipped. Same glow-at-night bulbs as the tree.
        /// </summary>
        static GameObject EaveLights(GameObject art)
        {
            var holder = new GameObject("Christmas Lights");
            holder.transform.SetParent(art.transform, true); // world-aligned under the (rotated) model
            var b = ModelRegistry.RendererBounds(art);
            if (b.size.y < 4 || Mathf.Max(b.size.x, b.size.z) < 5 || b.size.x > 90 || b.size.z > 90 || art.name == "fountain") return holder; // not on hay and log stacks
            var cols = new System.Collections.Generic.List<MeshCollider>();
            foreach (var mf in art.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponentInParent<ChristmasWorld>() != null) continue;
                var c = mf.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = mf.sharedMesh;
                cols.Add(c);
            }
            Physics.SyncTransforms();
            var mb = new MeshBuilder();
            mb.Mat(0.5f, 0, true);
            Color[] bulbs = { new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.85f, 0.4f), new Color(1f, 0.8f, 0.25f), new Color(0.35f, 0.55f, 1f) };
            float inset = Mathf.Min(b.size.x, b.size.z) * 0.015f + 0.2f, step = 0.85f, minY = b.min.y + b.size.y * 0.22f;
            var corners = new[] { new Vector2(b.min.x + inset, b.min.z + inset), new Vector2(b.max.x - inset, b.min.z + inset), new Vector2(b.max.x - inset, b.max.z - inset), new Vector2(b.min.x + inset, b.max.z - inset) };
            int n = 0;
            for (int e = 0; e < 4; e++)
            {
                var a = corners[e]; var c2 = corners[(e + 1) % 4];
                int steps = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, c2) / step));
                for (int i = 0; i < steps; i++)
                {
                    var xz = Vector2.Lerp(a, c2, i / (float)steps);
                    // Porches, steps and lean-tos can stick out past the roof: step inward until a ray meets the roof.
                    var inward = (new Vector2(b.center.x, b.center.z) - xz).normalized;
                    RaycastHit best = default; bool found = false;
                    for (float d = 0; d <= Mathf.Min(b.extents.x, b.extents.z) * 0.45f && !found; d += 0.45f)
                    {
                        var q = xz + inward * d;
                        var ray = new Ray(new Vector3(q.x, b.max.y + 1, q.y), Vector3.down);
                        RaycastHit top = default; bool any = false;
                        foreach (var c in cols)
                            if (c.Raycast(ray, out var hit, b.size.y + 2) && (!any || hit.distance < top.distance)) { top = hit; any = true; }
                        if (any && top.point.y >= minY && top.normal.y > 0.25f) { best = top; found = true; }
                    }
                    if (!found) continue;
                    mb.Box(holder.transform.InverseTransformPoint(best.point + best.normal * 0.12f), Vector3.one * 0.22f, bulbs[n++ % bulbs.Length]); // on the roof, just inside its edge
                }
            }
            foreach (var c in cols) Destroy(c);
            if (n > 0) mb.ToObject("Bulbs", holder.transform, false);
            return holder;
        }

        // ---------------------------------------------------------------- Santa's sleigh

        /// <summary>
        /// Every night of the season Santa's sleigh crosses the sky through the middle of the view, jingling, with a
        /// trail of gold glints and its lantern lit. Once a day it can be caught (tap the marker) for a gift.
        /// </summary>
        void UpdateSleigh()
        {
            var cycle = DayNightCycle.Instance;
            bool night = _on && cycle != null && cycle.Night > 0.55f;
            if (night && !_wasNight) _nextFlight = Time.unscaledTime + Random.Range(4f, 20f);
            _wasNight = night;
            if (night && _flyT < 0 && _nextFlight > 0 && Time.unscaledTime >= _nextFlight) { _nextFlight = 0; FlySleigh(); }
            if (_flyT < 0) return;

            _flyT += Time.unscaledDeltaTime / _flyLen;
            if (_flyT >= 1 || _sleigh == null)
            {
                _flyT = -1;
                SleighAt = null;
                if (_sleigh != null) _sleigh.SetActive(false);
                return;
            }
            var p = Vector3.Lerp(_from, _to, _flyT);
            p.y += Mathf.Sin(_flyT * Mathf.PI) * 6 + Mathf.Sin(Time.unscaledTime * 2.2f) * 0.8f; // a gentle arc and bob
            var dir = (_to - _from).normalized;
            _sleigh.transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(-4 + Mathf.Sin(Time.unscaledTime * 2.2f) * 2, 0, 0));
            SleighAt = p;
        }

        /// <summary>Sends the sleigh across now (also for captures and tests). False when there's no sleigh model.</summary>
        public bool FlySleigh(float progress = 0)
        {
            if (_sleigh == null) _sleigh = MakeSleigh();
            if (_sleigh == null || CameraRig.Instance == null) return false;
            var rig = CameraRig.Instance;
            float d = rig.Distance;
            float ang = Random.Range(0f, Mathf.PI * 2);
            var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            float half = Mathf.Clamp(d * 1.6f, 110, 260);
            // Through the point where the line of sight to the focus is at rooftop height: the middle of the screen.
            float h = rig.Focus.y + Mathf.Clamp(d * 0.16f, 14, 26);
            var mid = rig.Focus + Vector3.up * (h - rig.Focus.y);
            var cam = Camera.main;
            if (cam != null && cam.transform.position.y > h + 1)
            {
                var c = cam.transform.position;
                float t = (c.y - h) / (c.y - rig.Focus.y);
                mid = c + (rig.Focus - c) * t;
            }
            _from = mid - dir * half;
            _to = mid + dir * half;
            _flyLen = Mathf.Lerp(26, 38, Mathf.InverseLerp(110, 260, half));
            _flyT = Mathf.Clamp01(progress);
            _sleigh.SetActive(true);
            AudioManager.Play(Sfx.Bell);
            if (G.Session != null && G.Session.SleighReady && UIRoot.Instance != null)
                UIRoot.Instance.Toast("Santa's sleigh is crossing the sky! Tap it for a gift.", true);
            return true;
        }

        GameObject MakeSleigh()
        {
            var root = new GameObject("Santa's Sleigh");
            root.transform.SetParent(transform, false);
            var art = ModelRegistry.Spawn("Props", "sleigh", root.transform);
            if (art == null) { Destroy(root); return null; }
            root.transform.localScale = Vector3.one * 1.6f; // seen from far below: a little larger than life
            NightLights.Attach(root.transform, new Vector3(0, 4, -2), LightType.Point, 24, 16, NightLights.Warm);
            var trail = new GameObject("Glints");
            trail.transform.SetParent(root.transform, false);
            trail.transform.localPosition = new Vector3(0, 1, -5);
            var ps = trail.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f, 1f), new Color(1f, 1f, 0.85f, 0.9f));
            main.gravityModifier = 0.05f;
            main.maxParticles = 400;
            var em = ps.emission;
            em.rateOverTime = 90;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.2f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, 0.8f, 0.4f), 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = trail.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(Shader.Find("Ironhorse/Smoke")) { mainTexture = Flake(), name = "Glint", renderQueue = 3095 };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            root.SetActive(false);
            return root;
        }

        void Snowfall(bool on)
        {
            _snowOn = on;
            if (on && _snow == null) _snow = MakeSnowfall();
            if (on) _snow.Play();
            else if (_snow != null) _snow.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void Apply(bool on)
        {
            _on = on;
            if (on)
            {
                if (_tree == null) _tree = MakeTree();
            }
            else
            {
                if (_tree != null) { Destroy(_tree); _tree = null; }
                if (_sleigh != null) { Destroy(_sleigh); _sleigh = null; _flyT = -1; SleighAt = null; }
                foreach (var l in _eaveLights) if (l != null) Destroy(l);
                _eaveLights.Clear();
            }
        }

        // ---------------------------------------------------------------- falling snow

        /// <summary>The emitter hangs over the camera's focus and widens with the zoom, so flakes always fill the view.</summary>
        void FollowCamera()
        {
            var rig = CameraRig.Instance;
            float d = rig.Distance;
            var sh = _snow.shape;
            float span = Mathf.Clamp(d * 1.6f, 60, 360);
            sh.scale = new Vector3(span, 1, span);
            _snow.transform.position = rig.Focus + Vector3.up * Mathf.Clamp(d * 0.55f, 30, 140);
            var em = _snow.emission;
            em.rateOverTime = (QualitySetup.Lite ? 0.5f : 1f) * Mathf.Lerp(160, 520, Mathf.InverseLerp(40, 300, d));
            var main = _snow.main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f + d * 0.003f, 0.34f + d * 0.006f);
        }

        ParticleSystem MakeSnowfall()
        {
            var go = new GameObject("Snowfall");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 13f);
            main.startSpeed = 0;
            main.gravityModifier = 0;
            main.maxParticles = QualitySetup.Lite ? 2500 : 5000;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, 0.85f), new Color(0.92f, 0.95f, 1f, 0.6f));
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(120, 1, 120);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            vel.y = new ParticleSystem.MinMaxCurve(-7.5f, -5f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.9f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(1, 0.85f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = new Material(Shader.Find("Ironhorse/Smoke")) { mainTexture = Flake(), name = "Snowflake", renderQueue = 3090 };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.minParticleSize = 0.0012f;
            r.maxParticleSize = 0.011f;
            ps.Simulate(10, true, true); // start mid-snowfall, not with an empty sky
            ps.Play();
            return ps;
        }

        static Texture2D Flake()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Flake" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                    float a = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
                    a = Mathf.SmoothStep(0, 1, a * 1.6f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        // ---------------------------------------------------------------- the town tree

        GameObject MakeTree()
        {
            var root = new GameObject("Christmas Tree");
            root.transform.SetParent(transform, false);
            var p = TreeSpot;
            p.y = ValleyTerrain.Height(p.x, p.z);
            root.transform.position = p;
            var art = ModelRegistry.Spawn(ModelRegistry.Buildings, "xmas_tree", root.transform);
            if (art == null) ProceduralTree(root.transform);
            root.transform.rotation = Quaternion.Euler(0, 200, 0); // the model's own root keeps its import rotation
            if (art != null) FairyLights(art, root.transform);
            // A warm glow from the lights after dark, and the star.
            NightLights.Attach(root.transform, new Vector3(0, 5, 0), LightType.Point, 16, 6, NightLights.Warm);
            NightLights.Attach(root.transform, new Vector3(0, 13.5f, 0), LightType.Point, 10, 4, new Color(1f, 0.85f, 0.4f));
            return root;
        }

        /// <summary>
        /// Strings of bulbs spiralling down the modelled tree, set on its foliage (rays against a temporary mesh
        /// collider). Glow vertices (MeshBuilder.Glow) light up after dusk with _NightGlow; by day they read as
        /// small coloured baubles. Every other bulb goes in a second mesh that the Update loop blinks.
        /// </summary>
        void FairyLights(GameObject art, Transform root)
        {
            var b = ModelRegistry.RendererBounds(art);
            var cols = new System.Collections.Generic.List<MeshCollider>();
            foreach (var mf in art.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var c = mf.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = mf.sharedMesh;
                cols.Add(c);
            }
            Physics.SyncTransforms();
            var sets = new[] { new MeshBuilder(), new MeshBuilder() };
            Color[] bulbs = { new Color(1f, 0.85f, 0.55f), new Color(1f, 0.25f, 0.2f), new Color(1f, 0.75f, 0.2f), new Color(0.35f, 0.6f, 1f), new Color(1f, 0.85f, 0.55f), new Color(0.4f, 1f, 0.5f) };
            var rng = new System.Random(1225);
            const int count = 150;
            const float turns = 7.5f;
            float r = Mathf.Max(b.extents.x, b.extents.z) + 2f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                float y = Mathf.Lerp(b.min.y + b.size.y * 0.12f, b.max.y - b.size.y * 0.1f, t);
                float ang = t * turns * Mathf.PI * 2 + (float)rng.NextDouble() * 0.25f;
                var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                var ray = new Ray(new Vector3(b.center.x, y, b.center.z) + dir * r, -dir);
                RaycastHit best = default;
                bool found = false;
                foreach (var c in cols)
                    if (c.Raycast(ray, out var hit, r) && (!found || hit.distance < best.distance)) { best = hit; found = true; }
                if (!found) continue;
                var mb = sets[i % 2];
                mb.Mat(0.5f, 0, true);
                var local = root.InverseTransformPoint(best.point + best.normal * 0.08f);
                mb.Box(local, Vector3.one * 0.2f, bulbs[rng.Next(bulbs.Length)]);
            }
            foreach (var c in cols) Destroy(c);
            sets[0].ToObject("Fairy Lights", root, false);
            _twinkle = sets[1].ToObject("Fairy Lights (twinkle)", root, false);
        }

        /// <summary>Stand-in until the modelled tree is imported: stacked cones, baubles and a gold star.</summary>
        static void ProceduralTree(Transform parent)
        {
            var mb = new MeshBuilder();
            var green = Palette.Hex(0x1F4D2B);
            mb.Cylinder(Vector3.zero, new Vector3(0, 1.4f, 0), 0.45f, 8, Palette.Hex(0x5A3A22));
            float[] radius = { 3.6f, 3.0f, 2.3f, 1.6f, 0.9f };
            for (int i = 0; i < radius.Length; i++)
                mb.Cylinder(new Vector3(0, 1.2f + i * 2.1f, 0), new Vector3(0, 4.6f + i * 2.1f, 0), radius[i], 0.05f, 12, Color.Lerp(green, Palette.Hex(0x2C6A3A), i / 5f));
            var rng = new System.Random(25);
            Color[] baubles = { Palette.Hex(0xC8202E), Palette.Hex(0xE8C26A), Palette.Hex(0xF4F1E8), Palette.Hex(0x2A62C9) };
            for (int i = 0; i < 46; i++)
            {
                float h = 1.6f + (float)rng.NextDouble() * 9.5f;
                float r = Mathf.Lerp(3.3f, 0.6f, (h - 1.2f) / 11f) * 0.92f;
                float a = (float)rng.NextDouble() * Mathf.PI * 2;
                mb.Box(new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r), Vector3.one * 0.38f, baubles[i % baubles.Length]);
            }
            mb.Box(new Vector3(0, 12.9f, 0), new Vector3(0.9f, 0.9f, 0.25f), Palette.Hex(0xF6C744));
            mb.ToObject("Tree", parent);
        }
    }
}
