using FragileCargo.Core.Audio;
using FragileCargo.Core.Items;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Putting materials into the vehicle stash (or taking them out) reads in the world: sparkles fly from the player to the trailer (or back out),
    /// scaled by how many items moved, with a thump and a pop ring on the deck when they land. Presentation only; reacts to the synced stash.
    /// </summary>
    public sealed class StashFx : MonoBehaviour
    {
        private ParticleSystem _fly, _pop;
        private Texture2D _dot, _ringTex;
        private Material _dotMat, _ringMat;
        private int _total = -1;
        private float _armedAt;
        private bool _subscribed;
        private Vector3 _pendingDest;
        private float _popAt = -1f;
        private bool _popWasAdd;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var go = new GameObject("StashFx");
            DontDestroyOnLoad(go);
            go.AddComponent<StashFx>();
        }

        private void Awake()
        {
            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            _dot = WaterSplash.Sprite(false);
            _ringTex = WaterSplash.Sprite(true);
            _dotMat = new Material(sh) { name = "StashFx dot (runtime)", mainTexture = _dot, renderQueue = 3004 };
            _ringMat = new Material(sh) { name = "StashFx ring (runtime)", mainTexture = _ringTex, renderQueue = 3004 };
            _fly = Make("Fly", _dotMat, new Color(1f, 0.95f, 0.6f), false, 0.7f, 1f, 0.5f);
            _pop = Make("Pop", _ringMat, new Color(1f, 0.9f, 0.55f), true, 0.5f, 0.6f, 3.2f);
        }

        private void OnDestroy()
        {
            if (_dotMat != null) Destroy(_dotMat);
            if (_ringMat != null) Destroy(_ringMat);
            if (_dot != null) Destroy(_dot);
            if (_ringTex != null) Destroy(_ringTex);
            InventoryHub.Vehicle.Changed -= OnChanged;
        }

        private ParticleSystem Make(string name, Material mat, Color tint, bool flat, float life, float s0, float s1)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = false; m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = life; m.startSize = 1f; m.startColor = Color.white; m.maxParticles = 120;
            ParticleSystem.EmissionModule e = ps.emission; e.enabled = false;
            ParticleSystem.ShapeModule sh = ps.shape; sh.enabled = false;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, s0), new Keyframe(1f, s1)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = flat ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static int Sum()
        {
            int n = 0;
            Inventory inv = InventoryHub.Vehicle;
            for (int i = 0; i < inv.SlotCount; i++) n += inv.Get(i).Count;
            return n;
        }

        private void Update()
        {
            if (!_subscribed) { InventoryHub.Vehicle.Changed += OnChanged; _subscribed = true; _armedAt = Time.unscaledTime + 6f; }
            if (_popAt > 0f && Time.unscaledTime >= _popAt)
            {
                _popAt = -1f;
                _pop.Emit(new ParticleSystem.EmitParams { position = _pendingDest, velocity = Vector3.zero, startSize = 1f, startLifetime = 0.5f, startColor = Color.white }, 1);
                AudioEvents.Impact.Raise(new ImpactEvent(_popWasAdd ? ImpactKind.BuildPlace : ImpactKind.BuildRemove, 6f));
            }
        }

        private void OnChanged()
        {
            int now = Sum();
            Debug.Log("[STASHFX] changed total " + _total + " -> " + now + " armed=" + (Time.unscaledTime >= _armedAt) + " valid=" + PlayerBridge.StashValid);
            int delta = _total < 0 ? 0 : now - _total;
            _total = now;
            if (delta == 0 || Time.unscaledTime < _armedAt || !PlayerBridge.StashValid) return;
            Vector3 player = PlayerBridge.StashPlayer + Vector3.up * 1.2f;
            Vector3 deck = PlayerBridge.StashDeck + Vector3.up * 1.1f;
            bool add = delta > 0;
            Vector3 from = add ? player : deck, to = add ? deck : player;
            float life = 0.55f;
            int n = Mathf.Clamp(Mathf.Abs(delta) * 3, 14, 36);
            for (int i = 0; i < n; i++)
            {
                Vector3 jitter = Random.insideUnitSphere * 0.25f;
                Vector3 v = (to - from) / life + Vector3.up * Random.Range(0.8f, 1.6f);
                _fly.Emit(new ParticleSystem.EmitParams { position = from + jitter, velocity = v, startSize = Random.Range(0.4f, 0.65f), startLifetime = life * Random.Range(0.8f, 1.05f), startColor = Color.white }, 1);
            }

            _pendingDest = (add ? deck : player) + Vector3.down * 0.9f;
            _popAt = Time.unscaledTime + life;
            _popWasAdd = add;
        }
    }
}
