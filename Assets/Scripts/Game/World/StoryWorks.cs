using Ironhorse.Core;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// The season's works, on its own lot south of the tracks across from the station. The building changes with the
    /// season (Models/Buildings/works_{season}); its chimney smokes while something is being made. Tap it to open it.
    /// </summary>
    public sealed class StoryWorks : MonoBehaviour, ISelectable
    {
        public static readonly Vector3 Spot = new Vector3(-22, 0, -72);
        public static StoryWorks Instance { get; private set; }

        /// <summary>Keeps scenery off the lot.</summary>
        public static bool Blocks(float x, float z) { return Mathf.Abs(x - Spot.x) < 12 && Mathf.Abs(z - Spot.z) < 11; }

        GameObject _built;
        ParticleSystem _smoke;
        string _season;
        float _poll, _top;

        /// <summary>Where the works' map marker floats; null while there is no works.</summary>
        public Vector3? PinAt { get { return _built == null ? (Vector3?)null : new Vector3(Spot.x, _top + 1, Spot.z); } }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void OnTapped() { AudioManager.Play(Sfx.Click); UIRoot.Instance.OpenWorks(); }

        void Update()
        {
            _poll -= Time.unscaledDeltaTime;
            if (_poll > 0) return;
            _poll = 0.5f;
            var s = G.Session;
            if (s == null) return;
            string want = s.StoryActive ? s.StorySeason.Id : null;
            if (want != _season) Build(want);
            if (_smoke == null) return;
            var em = _smoke.emission;
            em.enabled = s.State.story.jobs.Exists(j => j.endsAt > s.Now);
        }

        void Build(string season)
        {
            _season = season;
            if (_built != null) Destroy(_built);
            _built = null;
            _smoke = null;
            if (season == null) return;
            string id = "works_" + season;
            _built = ModelRegistry.Spawn(ModelRegistry.Buildings, ModelRegistry.Has(ModelRegistry.Buildings, id) ? id : "packing", transform);
            if (_built == null) return;
            var at = new Vector3(Spot.x, Mathf.Max(0, ValleyTerrain.Height(Spot.x, Spot.z)), Spot.z);
            _built.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 180, 0) * _built.transform.rotation);
            var b = ModelRegistry.RendererBounds(_built);
            _top = b.max.y;
            var hit = new GameObject("Tap");
            hit.transform.SetParent(_built.transform, true);
            hit.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            hit.transform.localScale = new Vector3(1 / hit.transform.parent.lossyScale.x, 1 / hit.transform.parent.lossyScale.y, 1 / hit.transform.parent.lossyScale.z);
            var col = hit.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = b.size;
            _smoke = Fx.Create(FxKind.Chimney, _built.transform, Vector3.zero);
            _smoke.transform.position = new Vector3(b.center.x, _top - 0.4f, b.center.z);
        }
    }
}
