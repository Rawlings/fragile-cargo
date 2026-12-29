using FragileCargo.CargoSystem;
using FragileCargo.Core.Events;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// When the crate takes a hit it visibly breaks: a burst of wood splinters, packing straw and a puff of dust flies off it, sized by how much integrity
    /// was lost. Before this the only feedback was the HUD bar, a camera jolt and a sound. Code-built particles on the splash shader; presentation only
    /// (each machine makes its own from the replicated integrity change).
    /// </summary>
    public sealed class CrateHitFx : MonoBehaviour
    {
        private Transform _crate;
        private ParticleSystem _splinters, _straw, _puff;
        private Texture2D _tex;
        private Material _mat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            NetworkEvents.LocalCrateStarted += OnCrate;
        }

        private static void OnCrate(Crate crate)
        {
            if (crate == null) return;
            var go = new GameObject("CrateHitFx");
            go.AddComponent<CrateHitFx>().Begin(crate.transform);
        }

        private void Begin(Transform crate)
        {
            _crate = crate;
            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            _tex = WaterSplash.Sprite(false);
            _mat = new Material(sh) { name = "CrateHit (runtime)", mainTexture = _tex, renderQueue = 3002 };
            _splinters = Make("Splinters", 0.9f, 1.6f, 0.14f, 0.28f, 1.6f, new Color(0.62f, 0.42f, 0.22f), 1f, 1f, 1f, 200);
            _straw = Make("Straw", 1.0f, 1.8f, 0.18f, 0.34f, 0.5f, new Color(0.92f, 0.80f, 0.45f), 1f, 1f, 0.8f, 200);
            _puff = Make("Puff", 0.9f, 1.5f, 1.0f, 1.8f, -0.02f, new Color(0.9f, 0.82f, 0.7f), 0.7f, 0.5f, 2.4f, 120);
            CargoEvents.LocalCrateIntegrity.Subscribe(OnIntegrity);
        }

        private ParticleSystem Make(string name, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float gravity, Color tint, float peakAlpha, float sizeStart, float sizeEnd, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = false; m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            m.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = Color.white;
            m.gravityModifier = gravity;
            m.maxParticles = max;
            ParticleSystem.EmissionModule e = ps.emission; e.enabled = false;
            ParticleSystem.ShapeModule s = ps.shape; s.enabled = false;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint * 0.85f, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, 0.05f), new GradientAlphaKey(peakAlpha, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, sizeStart), new Keyframe(1f, sizeEnd)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private void OnDestroy()
        {
            CargoEvents.LocalCrateIntegrity.Unsubscribe(OnIntegrity);
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
        }

        private void OnIntegrity(CargoIntegrity v)
        {
            if (_crate == null) { Destroy(gameObject); return; }
            if (v.Damage <= 0f || _splinters == null) return;
            Burst(v.Damage);
            Flash();
        }

        private const float FlashSeconds = 0.45f;
        private Renderer[] _flashing;
        private MaterialPropertyBlock _block;
        private float _flashUntil;

        /// <summary>The crate itself blinks red for a moment, so the driver sees which thing got hurt without a marker or pointer.</summary>
        private void Flash()
        {
            _flashing = _crate.GetComponentsInChildren<Renderer>();
            _flashUntil = Time.time + FlashSeconds;
        }

        private void UpdateFlash()
        {
            if (_flashing == null) return;
            float k = Mathf.Clamp01((_flashUntil - Time.time) / FlashSeconds);
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.SetColor("_BaseColor", Color.Lerp(Color.white, new Color(1f, 0.22f, 0.15f), k));
            foreach (Renderer r in _flashing) if (r != null) r.SetPropertyBlock(k > 0f ? _block : null);
            if (k <= 0f) _flashing = null;
        }

        private float _demoNext = -1f;
        private bool _demo;

        private void Start()
        {
            foreach (string a in System.Environment.GetCommandLineArgs()) if (a == "-cratefx") _demo = true; // test hook: a hit every 2 s from 3 s in, to photograph the burst
        }

        private void Update()
        {
            UpdateFlash();
            if (!_demo || _crate == null) return;
            if (_demoNext < 0f) _demoNext = Time.time + 1f;
            if (Time.time < _demoNext) return;
            _demoNext = Time.time + 1.5f;
            Burst(12f);
        }

        private void Burst(float damage)
        {
            if (_demo) Debug.Log("[CRATEFX] burst at " + _crate.position + " alive=" + _splinters.particleCount + "/" + _puff.particleCount + " cam=" + (Camera.main != null ? Vector3.Distance(Camera.main.transform.position, _crate.position).ToString("F1") : "-") + " active=" + gameObject.activeInHierarchy + " playing=" + _splinters.isPlaying);
            float k = Mathf.Clamp01(damage / 12f);
            int n = 6 + Mathf.RoundToInt(k * 26f);
            Vector3 c;
            c = _crate.position + Vector3.up * 0.7f; // the crate's resting centre sits low: burst from just above it
            Rigidbody rb = _crate.GetComponent<Rigidbody>();
            Vector3 carry = rb != null ? rb.linearVelocity * 0.5f : Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.8f + 0.25f;
                Vector3 p = c + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.1f, 0.3f), Random.Range(-0.4f, 0.4f));
                _splinters.Emit(new ParticleSystem.EmitParams { position = p, velocity = carry + dir * Random.Range(2.5f, 5.5f), startSize = Random.Range(0.22f, 0.42f), startLifetime = Random.Range(0.9f, 1.6f), startColor = Color.white }, 1);
                if ((i & 1) == 0) _straw.Emit(new ParticleSystem.EmitParams { position = p, velocity = carry + dir * Random.Range(1.2f, 3.2f), startSize = Random.Range(0.3f, 0.5f), startLifetime = Random.Range(1.0f, 1.8f), startColor = Color.white }, 1);
                if ((i & 3) == 0) _puff.Emit(new ParticleSystem.EmitParams { position = p, velocity = carry * 0.5f + dir * Random.Range(0.4f, 1.2f), startSize = Random.Range(0.8f, 1.3f) * (0.8f + k), startLifetime = Random.Range(0.9f, 1.5f), startColor = Color.white }, 1);
            }
        }
    }
}
