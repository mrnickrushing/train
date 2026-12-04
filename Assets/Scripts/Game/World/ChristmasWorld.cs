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
        float _twinkleAt;
        bool _on;
        float _check;
        float _cover;

        void Start() { Apply(G.Session != null && G.Session.ChristmasSeason); _cover = _on ? 1 : 0; Shader.SetGlobalFloat("_SnowCover", _cover); }

        void Update()
        {
            _check -= Time.unscaledDeltaTime;
            if (_check <= 0)
            {
                _check = 5;
                bool want = G.Session != null && G.Session.ChristmasSeason;
                if (want != _on) Apply(want);
            }
            // The snow settles (or melts) over a few seconds rather than popping.
            float target = _on ? 1 : 0;
            if (!Mathf.Approximately(_cover, target))
            {
                _cover = Mathf.MoveTowards(_cover, target, Time.unscaledDeltaTime * 0.25f);
                Shader.SetGlobalFloat("_SnowCover", _cover);
            }
            if (_snow != null && CameraRig.Instance != null) FollowCamera();
            // Half the fairy lights blink off now and then: a slow, uneven twinkle.
            if (_twinkle != null && Time.unscaledTime >= _twinkleAt)
            {
                _twinkle.SetActive(!_twinkle.activeSelf);
                _twinkleAt = Time.unscaledTime + (_twinkle.activeSelf ? Random.Range(0.6f, 1.6f) : Random.Range(0.25f, 0.5f));
            }
        }

        void OnDestroy() { Shader.SetGlobalFloat("_SnowCover", 0); }

        void Apply(bool on)
        {
            _on = on;
            if (on)
            {
                if (_snow == null) _snow = MakeSnowfall();
                if (_tree == null) _tree = MakeTree();
                _snow.Play();
            }
            else
            {
                if (_snow != null) _snow.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (_tree != null) { Destroy(_tree); _tree = null; }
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
