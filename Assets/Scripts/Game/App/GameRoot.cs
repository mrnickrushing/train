using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ironhorse.Game
{
    /// <summary>Global access to the running game.</summary>
    public static class G
    {
        public static GameSession Session;
    }

    /// <summary>Wall-clock time in unix seconds, plus a debug offset for skipping ahead.</summary>
    public sealed class UnityClock : IClock
    {
        public double Offset;
        public double Now { get { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0 + Offset; } }
    }

    /// <summary>JSON save file in the app's persistent data folder, written atomically.</summary>
    public static class SaveSystem
    {
        /// <summary>Where saves live; tests point it at a scratch folder (null = the app's data folder).</summary>
        public static string Folder;
        public static string PathFor(string name) { return Path.Combine(Folder ?? Application.persistentDataPath, name); }
        static string Main { get { return PathFor("ironhorse_save.json"); } }

        /// <summary>The newest save that reads back whole: the main file, else a checked temp file left by
        /// a crash between writing and moving it into place, else the previous save.</summary>
        public static GameState Load()
        {
            foreach (var path in new[] { Main, Main + ".tmp", Main + ".bak" })
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    var s = JsonUtility.FromJson<GameState>(File.ReadAllText(path));
                    if (Runnable(s)) return s;
                }
                catch (Exception e) { Debug.LogWarning("Save load failed for " + path + ": " + e.Message); }
            }
            return null;
        }

        /// <summary>A save the railroad can run on: at least one train whose locomotive the game knows. A file that
        /// parses but would be repaired down to an empty yard is passed over for the next copy.</summary>
        static bool Runnable(GameState s)
        {
            if (s == null || s.trains == null) return false;
            foreach (var t in s.trains) if (t != null && !string.IsNullOrEmpty(t.defId) && GameDatabase.Locomotive(t.defId) != null) return true;
            return false;
        }

        static bool RunnableFile(string path)
        {
            try { return Runnable(JsonUtility.FromJson<GameState>(File.ReadAllText(path))); } catch (Exception) { return false; }
        }

        /// <summary>Writes the save through a temp file, checks it reads back, keeps the previous save as .bak.
        /// Returns false (and leaves the last good save in place) when anything goes wrong.</summary>
        public static bool Save(GameState s)
        {
            string tmp = Main + ".tmp";
            try
            {
                string json = JsonUtility.ToJson(s);
                File.WriteAllText(tmp, json);
                var check = JsonUtility.FromJson<GameState>(File.ReadAllText(tmp));
                if (check == null || check.trains == null || check.trains.Count != s.trains.Count) throw new IOException("save did not read back");
                if (File.Exists(Main) && RunnableFile(Main)) File.Copy(Main, Main + ".bak", true);      // a damaged main never replaces the good spare
                if (File.Exists(Main)) File.Delete(Main);
                File.Move(tmp, Main);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Save failed: " + e.Message);
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
                return false;
            }
        }

        public static void Delete()
        {
            foreach (var p in new[] { Main, Main + ".bak", Main + ".tmp" })
                if (File.Exists(p)) File.Delete(p);
        }
    }

    /// <summary>
    /// Creates the entire game at runtime — no scene setup required. Works in an empty scene
    /// (or Unity's default SampleScene; its camera and light are replaced).
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance { get; private set; }
        public UnityClock Clock { get; private set; }
        float _saveTimer, _tickTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += (scene, mode) => { if (Instance == null) Create(); };
            if (Instance == null) Create();
        }

        static void Create()
        {
            // Replace the template scene's camera and light with our own.
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None)) Destroy(cam.gameObject);
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None)) Destroy(light.gameObject);
            new GameObject("Ironhorse Frontier").AddComponent<GameRoot>();
        }

        void Awake()
        {
            Instance = this;
            QualitySetup.Apply();
            Clock = new UnityClock();
            var state = SaveSystem.Load();
            bool fresh = state == null;
            if (fresh) state = GameSession.NewGame(Clock.Now, Environment.TickCount);
            // Android: Google Play Games signs in and reads its saved game a moment after launch (Strongbox offers it then).
            Signalbox.Begin();
            // iCloud: a new install takes the railroad kept there; a newer one from another device is offered later.
            Strongbox.Crate adopted;
            state = Strongbox.Choose(state, fresh, out adopted);
            if (adopted != null)
            {
                fresh = false;
                if (SaveSystem.Save(state)) Strongbox.Accepted(adopted);
                PendingWelcome = "Your railroad is back from " + Strongbox.Cloud + ". Welcome home, " + state.townName + "!";
            }
            G.Session = new GameSession(state, Clock);
            Ridership.Attach(G.Session, fresh);
            RaceWire.Attach(G.Session);
            if (adopted != null) Ridership.Clip("cloud.adopt");   // a new install took the railroad kept in iCloud
            QualitySetup.SetLite(QualitySetup.WantsLite(state.settings));
            ReadTimeZone();
            AudioManager.MusicOn = state.settings.music;
            AudioManager.SfxOn = state.settings.sfx;
            Haptics.On = state.settings.haptics;

            _loading = LoadingScreen.Show();
            StartCoroutine(BuildWorld(state, fresh));
        }

        LoadingScreen _loading;

        /// <summary>Builds the world over several frames so the loading screen can draw and animate.</summary>
        System.Collections.IEnumerator BuildWorld(GameState state, bool fresh)
        {
            double lastPlayed = state.lastSavedAt; // before the first save of this launch
            _loading.SetProgress(0.05f, "Surveying the valley...");
            yield return null;
            var world = new GameObject("World").transform;
            world.SetParent(transform, false);
            ValleyTerrain.Build(world);
            ValleyTerrain.BuildWater(world);
            _loading.SetProgress(0.3f, "Planting the pines...");
            yield return null;
            Scenery.Build(world);
            HaulWorld.Build(world);
            Countryside.Build(world);
            GroundTint.Build();
            _loading.SetProgress(0.55f, "Laying track...");
            yield return null;
            Yard.Build(world);
            new GameObject("Platforms", typeof(StationPlatforms)).transform.SetParent(world, false);
            var loop = new MeshBuilder();
            TrackBuilder.Build(loop, WorldLayout.ScenicLoop, 0, -1, trestleOverWater: true);
            loop.ToObject("Scenic Loop", world);
            Child<Clouds>("Clouds");
            _loading.SetProgress(0.7f, "Firing up the boilers...");
            yield return null;

            Child<DayNightCycle>("Day & Night");
            Child<CameraRig>("Camera");
            Child<ProjectSites>("Project Sites");
            Child<DestinationSites>("Destinations");
            Child<RegionFog>("Region Fog");
            Child<Museum>("Museum");
            Child<StoryWorks>("Story Works");
            Child<ChristmasWorld>("Christmas");
            Child<PostFx>("Post FX");
            Child<Life>("Townsfolk");
            Child<AudioManager>("Audio");
            Child<TrainManager>("Trains");
            Child<HaulerViews>("Haulers");
            Child<TruckManager>("Trucks");
            _loading.SetProgress(0.85f, "Raising the town...");
            yield return null;
            Child<TownView>("Town");
            Child<TownStreets>("Streets");
            Child<UIRoot>("UI");
            Child<PlatformServices>("Apple Services");

            yield return null; // let Start() run on everything before revealing the world
            if (PendingWelcome != null)
            {
                string msg = PendingWelcome;
                PendingWelcome = null;
                StartCoroutine(Delayed(1.5f, () => Celebrations.Instance.Play("project", "Welcome to " + state.townName + "!", msg, force: true)));
            }
            else if (!fresh) WelcomeBack(state, lastPlayed);
            else Invoke(nameof(Intro), 2.2f);
            _worldUp = true;
            yield return _loading.Finish();
        }

        T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        void Intro()
        {
            UIRoot.Instance.Toast("Welcome to " + G.Session.State.townName + "! Tap Trains to send Dusty out for timber.", true);
        }

        void WelcomeBack(GameState state, double lastPlayed)
        {
            double away = Clock.Now - lastPlayed;
            UIRoot.Instance.QueueWelcome(); // the away summary and today's payday
            if (away < 60 || G.Session.Away != null) return;
            int arrived = 0;
            foreach (var t in state.trains) if (!t.IsIdle && Clock.Now >= t.arrivesAt) arrived++;
            string msg = "Welcome back! You were away " + Fmt.Time(away) + ".";
            if (arrived > 0) msg += " " + arrived + " train" + (arrived > 1 ? "s have" : " has") + " arrived.";
            StartCoroutine(Delayed(1f, () => UIRoot.Instance.Toast(msg, true)));
        }

        System.Collections.IEnumerator Delayed(float s, Action a) { yield return new WaitForSeconds(s); a(); }

        void Update()
        {
            _tickTimer -= Time.unscaledDeltaTime;
            if (_worldUp && _tickTimer <= 0) { _tickTimer = 0.25f; /* not before the screens listen: what finished while the app was closed is told in the first tick */ G.Session.Tick(); if (G.Session.State.level >= 2) Ads.Warm(); }      // not in the very first minutes
            _saveTimer -= Time.unscaledDeltaTime;
            if (_saveTimer <= 0) { _saveTimer = 20f; if (Save() && _reloadDue) Reload(); }
            // A newer railroad in iCloud (found at launch, or when iCloud caught up): put the question once the world is up.
            if (_worldUp && (_offerIn -= Time.unscaledDeltaTime) <= 0)
            {
                _offerIn = 3f;
                var offer = Strongbox.TakeNewOffer();
                if (offer != null && UIRoot.Instance != null) UIRoot.Instance.OfferCloudRailroad(offer);
            }
        }

        float _saveWarnedAt = -999;
        bool _reloadDue;
        bool _worldUp;
        float _offerIn = 2.5f;

        /// <summary>Saves now; on failure retries on the next timer tick (5 s) and warns the player, at most once a minute.</summary>
        public bool Save()
        {
            if (!enabled) return false;     // being replaced (iCloud railroad, erase): nothing may be written over it
            G.Session.State.lastSavedAt = Clock.Now;
            bool ok = SaveSystem.Save(G.Session.State);
            if (ok) Strongbox.Put(G.Session.State, false);
            if (!ok)
            {
                _saveTimer = Mathf.Min(_saveTimer, 5f);
                if (Time.unscaledTime - _saveWarnedAt > 60 && UIRoot.Instance != null)
                {
                    _saveWarnedAt = Time.unscaledTime;
                    UIRoot.Instance.Toast("Couldn't save your railroad. Check your phone's free storage.", false);
                }
            }
            return ok;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) { if (Save()) Strongbox.Put(G.Session.State, true); }
            else
            {
                ReadTimeZone(); // the player may have flown somewhere, or the clocks changed, while the game slept
                Store.Reconcile();
                Signalbox.Resume();     // Android: the Google account may have changed; the saved game is read again
            }
        }

        static void ReadTimeZone()
        {
            TimeZoneInfo.ClearCachedData();
            G.Session.UtcOffsetSeconds = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalSeconds;
        }
        void OnApplicationQuit() { Save(); }

        /// <summary>Set before <see cref="Reload"/> to greet the player in the rebuilt world.</summary>
        public static string PendingWelcome;

        /// <summary>Saves and rebuilds the whole world from the save (after a new-territory charter).</summary>
        public void Reload()
        {
            if (!Save()) { _reloadDue = true; return; } // the world would come back as it was before: again after the next save that works
            Instance = null;
            enabled = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>The player chose the railroad from iCloud: it replaces this one (without saving this one over it).</summary>
        public void Adopt(GameState state, Strongbox.Crate from)
        {
            state.lastSavedAt = Math.Max(state.lastSavedAt, Clock.Now);
            // A payment still being approved (Ask to Buy) is owed to the player, whichever railroad they play.
            var here = G.Session.State;
            if (state.pendingPurchases == null) state.pendingPurchases = new List<PendingPurchase>();
            if (state.transactions == null) state.transactions = new List<string>();
            state.pendingPurchases.AddRange(here.pendingPurchases.Where(m => !state.pendingPurchases.Any(x => x.productId == m.productId && x.startedAt == m.startedAt)));
            state.transactions.AddRange(here.transactions.Except(state.transactions).ToList());
            new GameSession(state, Clock).RestoreNonConsumables(here.ownedProducts); // so are the one-time items
            if (!SaveSystem.Save(state)) { UIRoot.Instance.Toast("Couldn't load the " + Strongbox.Cloud + " railroad. Check your phone's free storage.", false); Strongbox.AskAgain(); return; }
            Strongbox.Accepted(from);
            if (here.raceKey != state.raceKey) RaceWire.Leave(here); // the replaced railroad leaves the leaderboard
            PendingWelcome = "Your railroad from " + Strongbox.Cloud + " is here. Welcome back to " + state.townName + "!";
            Instance = null;
            enabled = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void ResetGame()
        {
            Strongbox.Empty();
            RaceWire.Leave(G.Session.State);
            GameCenter.ForgetPlay();    // Android: what was reported to Play Games for this player (nothing on iPhone)
            SaveSystem.Delete();
            Instance = null;
            enabled = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    /// <summary>Rendering defaults tuned for modern iPhones.</summary>
    public static class QualitySetup
    {
        public static void Apply()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 4;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.shadowDistance = 260;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowCascade2Split = 0.3f;
            QualitySettings.pixelLightCount = 2;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            QualitySettings.lodBias = 1.5f;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        /// <summary>Battery saver: thinner distant scenery, shorter shadows, a slightly lower render resolution.</summary>
        public static bool Lite { get; private set; }

        static float _shadowFar;

        /// <summary>Shadows reach a little past what the camera sees, so zooming in spends the whole shadow map on the
        /// town in view and its edges sharpen. Moves in 20 m steps: every change re-fits the map.</summary>
        public static void FitShadows(float cameraDistance)
        {
            float far = Mathf.Round(Mathf.Clamp(cameraDistance * 1.7f + 50, 80, Lite ? 150 : 260) / 20) * 20;
            if (far == _shadowFar) return;
            _shadowFar = far;
            QualitySettings.shadowDistance = far;
#if IRONHORSE_URP && !UNITY_EDITOR // see SetLite
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp != null) urp.shadowDistance = far;
#endif
        }

        /// <summary>Automatic means battery saver on phones with under about 3.5 GB of memory (iPhone X and older).</summary>
        public static bool WantsLite(Settings s) { return s.graphics == 2 || (s.graphics == 0 && SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize < 3500); }

        public static void SetLite(bool lite)
        {
            Lite = lite;
            _shadowFar = 0; // FitShadows sets it again
            QualitySettings.shadowDistance = lite ? 150 : 260;
            QualitySettings.antiAliasing = lite ? 2 : 4;
            QualitySettings.shadowResolution = lite ? ShadowResolution.Medium : ShadowResolution.High;
#if IRONHORSE_URP && !UNITY_EDITOR // at runtime in the Editor this would rewrite the pipeline asset on disk
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp != null) { urp.renderScale = lite ? 0.85f : 1f; urp.shadowDistance = lite ? 150 : 260; urp.msaaSampleCount = lite ? 2 : 4; }
#endif
        }
    }

    /// <summary>Puffy low-poly clouds that drift across the valley and cast soft shadows.</summary>
    public sealed class Clouds : MonoBehaviour
    {
        readonly System.Collections.Generic.List<Transform> _clouds = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.List<MeshRenderer> _renderers = new System.Collections.Generic.List<MeshRenderer>();
        MaterialPropertyBlock _block;
        bool _shown = true;

        void Start()
        {
            var rng = new System.Random(11);
            // Soft painted cloud sprites (UI/Fx/clouds.png, 3 variants stacked) lying flat high over the
            // valley: from the high camera they read as drifting wisps, not solid lumps.
            var tex = Resources.Load<Texture2D>("UI/Fx/clouds");
            var mat = new Material(Shader.Find("Ironhorse/Smoke")) { mainTexture = tex, name = "Clouds", renderQueue = 3100 };
            for (int i = 0; i < 9; i++)
            {
                int v = rng.Next(3);
                float w = 70 + (float)rng.NextDouble() * 60, h = w * 0.5f;
                var mesh = new Mesh { name = "Cloud" };
                mesh.vertices = new[] { new Vector3(-w / 2, 0, -h / 2), new Vector3(w / 2, 0, -h / 2), new Vector3(w / 2, 0, h / 2), new Vector3(-w / 2, 0, h / 2) };
                float v0 = v / 3f, v1 = (v + 1) / 3f;
                mesh.uv = new[] { new Vector2(0, v0), new Vector2(1, v0), new Vector2(1, v1), new Vector2(0, v1) };
                var alpha = new Color(1, 1, 1, 0.4f + (float)rng.NextDouble() * 0.2f);
                mesh.colors = new[] { alpha, alpha, alpha, alpha };
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                mesh.RecalculateBounds();
                var go = new GameObject("Cloud");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.transform.position = new Vector3((float)rng.NextDouble() * 900 - 450, 150 + (float)rng.NextDouble() * 40, (float)rng.NextDouble() * 700 - 250);
                go.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 40 - 20, 0);
                _clouds.Add(go.transform);
                _renderers.Add(mr);
            }
        }

        void Update()
        {
            // Only part of the far, zoomed-out panorama, and kept off the middle of the view: a cloud fades
            // out as it drifts over the point the camera looks at.
            var rig = CameraRig.Instance;
            bool show = rig == null || rig.Distance > 190;
            Vector3 focus = rig != null ? rig.Focus : Vector3.zero;
            float zoomFade = rig == null ? 1 : Mathf.InverseLerp(190, 300, rig.Distance);
            if (_block == null) _block = new MaterialPropertyBlock();
            if (show != _shown) { _shown = show; foreach (var c in _clouds) c.gameObject.SetActive(show); }
            for (int i = 0; i < _clouds.Count; i++)
            {
                var c = _clouds[i];
                c.position += new Vector3(Fx.Wind.x, 0, Fx.Wind.z) * 1.6f * Time.deltaTime;
                if (c.position.x > 480) c.position -= new Vector3(960, 0, 0);
                if (c.position.z > 470) c.position -= new Vector3(0, 0, 740);
                if (!show) continue;
                // Fade by where the cloud lands on screen: only the outer edges of the view keep their wisps, so the
                // territory map stays clear in the middle (the camera is tilted, so ground distance doesn't tell).
                float edge = 1;
                if (rig != null && rig.Cam != null)
                {
                    var vp = rig.Cam.WorldToViewportPoint(c.position);
                    float off = Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f));
                    edge = vp.z < 0 ? 0 : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.36f, 0.56f, off));
                }
                _block.SetColor("_Color", new Color(1, 1, 1, zoomFade * edge));
                _renderers[i].SetPropertyBlock(_block);
            }
        }
    }
}
