using FragileCargo.Core.Audio;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// A package that is put down (loaded onto the trailer or dropped) lands with presence: a thunk, a puff of dust from under it, a few flecks and, on the
    /// trailer deck, a brief warm ring flash marking the slot it took. The squash-and-rebound of the box itself lives in <see cref="NetworkedPackage"/>.
    /// Code-built particles on the splash shader; presentation only, every machine makes its own from the same release.
    /// </summary>
    public sealed class PackagePlaceFx : MonoBehaviour
    {
        private ParticleSystem _dust, _flecks, _ring, _slot;
        private float _nextSlotPulse;
        private Texture2D _dot, _ringTex;
        private Material _dotMat, _ringMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var go = new GameObject("PackagePlaceFx");
            DontDestroyOnLoad(go);
            go.AddComponent<PackagePlaceFx>();
        }

        private void Awake()
        {
            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            _dot = WaterSplash.Sprite(false);
            _ringTex = WaterSplash.Sprite(true);
            _dotMat = new Material(sh) { name = "PackagePlace dot (runtime)", mainTexture = _dot, renderQueue = 3003 };
            _ringMat = new Material(sh) { name = "PackagePlace ring (runtime)", mainTexture = _ringTex, renderQueue = 3003 };
            _dust = Make("Dust", _dotMat, new Color(0.92f, 0.8f, 0.64f), 0.7f, false, 1.5f, 0.4f, 2.4f);
            _flecks = Make("Flecks", _dotMat, new Color(0.55f, 0.36f, 0.2f), 1f, false, 0.9f, 1f, 0.8f);
            _slot = Make("SlotCue", _ringMat, new Color(0.55f, 1f, 0.6f), 0.95f, true, 0.8f, 0.5f, 1.7f);
            _ring = Make("Ring", _ringMat, new Color(1f, 0.86f, 0.5f), 0.9f, true, 0.55f, 0.35f, 2.2f);
        }

        private void Update()
        {
            // carrying a box within reach of the trailer: a green ring pulses on the deck slot it will take (loading reads at a glance)
            if (!PlayerBridge.LoadCue || Time.unscaledTime < _nextSlotPulse) return;
            _nextSlotPulse = Time.unscaledTime + 0.45f;
            _slot.Emit(P(PlayerBridge.LoadCueSlot + Vector3.down * 0.12f, Vector3.zero, 1.5f, 0.8f), 1);
        }

        private float _born;
        private void OnEnable() { _born = Time.unscaledTime; NetworkedPackage.Settled += OnSettled; NetworkedBuildPiece.Placed += OnBuilt; }
        private void OnDisable() { NetworkedPackage.Settled -= OnSettled; NetworkedBuildPiece.Placed -= OnBuilt; }

        /// <summary>A built piece (ramp, plank, stairs...) is nailed down: thump, a dust ring along its footprint and a bright flash.</summary>
        private void OnBuilt(Vector3 pos, float size)
        {
            if (Time.unscaledTime - _born < 3f) return; // pieces already standing when the scene loads
            AudioEvents.Impact.Raise(new ImpactEvent(ImpactKind.BuildPlace, 12f));
            int n = 10 + Mathf.RoundToInt(size * 2f);
            for (int i = 0; i < n; i++)
            {
                Vector2 r = Random.insideUnitCircle;
                Vector3 outward = new Vector3(r.x, 0f, r.y);
                Vector3 at = pos + outward * size * 0.35f;
                _dust.Emit(P(at, outward * Random.Range(0.8f, 1.8f) + Vector3.up * Random.Range(0.2f, 0.6f), Random.Range(0.9f, 1.5f), Random.Range(0.9f, 1.4f)), 1);
                if ((i & 1) == 0) _flecks.Emit(P(at + Vector3.up * 0.2f, outward * Random.Range(1.2f, 2.6f) + Vector3.up * Random.Range(1.6f, 3f), Random.Range(0.06f, 0.12f), Random.Range(0.5f, 0.8f)), 1);
            }

            _ring.Emit(P(pos + Vector3.up * 0.1f, Vector3.zero, size * 1.2f, 0.6f), 1);
        }

        private void OnDestroy()
        {
            if (_dotMat != null) Destroy(_dotMat);
            if (_ringMat != null) Destroy(_ringMat);
            if (_dot != null) Destroy(_dot);
            if (_ringTex != null) Destroy(_ringTex);
        }

        private ParticleSystem Make(string name, Material mat, Color tint, float alpha, bool flat, float life, float s0, float s1)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = false; m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = life;
            m.startSize = 1f;
            m.startColor = Color.white;
            m.gravityModifier = name == "Flecks" ? 1.4f : -0.02f;
            m.maxParticles = 160;
            ParticleSystem.EmissionModule e = ps.emission; e.enabled = false;
            ParticleSystem.ShapeModule sh = ps.shape; sh.enabled = false;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint * 0.9f, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.08f), new GradientAlphaKey(0f, 1f) });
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

        private static ParticleSystem.EmitParams P(Vector3 pos, Vector3 vel, float size, float life)
        {
            return new ParticleSystem.EmitParams { position = pos, velocity = vel, startSize = size, startLifetime = life, startColor = Color.white };
        }

        private void OnSettled(Vector3 pos, bool onDeck, float strength)
        {
            Vector3 foot = pos + Vector3.down * 0.18f;
            AudioEvents.Impact.Raise(new ImpactEvent(ImpactKind.BuildPlace, 4f + 8f * strength));
            int n = onDeck ? 14 : 6 + Mathf.RoundToInt(strength * 5f);
            for (int i = 0; i < n; i++)
            {
                Vector2 r = Random.insideUnitCircle;
                Vector3 outward = new Vector3(r.x, 0f, r.y);
                _dust.Emit(P(foot + outward * 0.35f, outward * Random.Range(0.8f, 1.7f) + Vector3.up * Random.Range(0.2f, 0.6f), Random.Range(0.8f, 1.3f) * (0.9f + strength), Random.Range(0.9f, 1.4f)), 1);
                if ((i & 1) == 0) _flecks.Emit(P(foot + outward * 0.3f, outward * Random.Range(1.2f, 2.4f) + Vector3.up * Random.Range(1.4f, 2.6f), Random.Range(0.06f, 0.12f), Random.Range(0.5f, 0.8f)), 1);
            }

            if (onDeck) _ring.Emit(P(foot + Vector3.up * 0.04f, Vector3.zero, 2.6f, 0.6f), 1); // warm flash on the slot it took
        }
    }
}
