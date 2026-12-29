using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Small dust puffs under the local character's feet: a scuff every stride while running (bigger when sprinting) and a thump of dust when landing from
    /// a jump or fall, so walking on the red earth has weight and a landing reads as a landing. Skipped while driving or riding in the cabin. Code-built
    /// particles on the splash shader; presentation only; no per-frame allocations.
    /// </summary>
    public sealed class FootDustFx : MonoBehaviour
    {
        private LocalPlayerView _view;
        private ParticleSystem _puff;
        private Texture2D _tex;
        private Material _mat;
        private Vector3 _last;
        private float _lastVy, _stride;
        private bool _has;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            PlayerBridge.LocalPlayerStarted += OnPlayer;
        }

        private static void OnPlayer(LocalPlayerView v)
        {
            if (v == null || v.Root == null) return;
            var go = new GameObject("FootDustFx");
            go.AddComponent<FootDustFx>().Begin(v);
        }

        private void Begin(LocalPlayerView view)
        {
            _view = view;
            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            _tex = WaterSplash.Sprite(false);
            _mat = new Material(sh) { name = "FootDust (runtime)", mainTexture = _tex, renderQueue = 3001 };
            var go = new GameObject("Puff");
            go.transform.SetParent(transform, false);
            _puff = go.AddComponent<ParticleSystem>();
            _puff.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = _puff.main;
            m.loop = false; m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = Color.white;
            m.gravityModifier = -0.02f;
            m.maxParticles = 200;
            ParticleSystem.EmissionModule e = _puff.emission; e.enabled = false;
            ParticleSystem.ShapeModule s = _puff.shape; s.enabled = false;
            ParticleSystem.ColorOverLifetimeModule col = _puff.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            var tint = new Color(0.9f, 0.76f, 0.62f);
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint * 0.92f, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sz = _puff.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.4f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
        }

        private void Burst(Vector3 at, int n, float size, float spread)
        {
            for (int i = 0; i < n; i++)
            {
                Vector2 r = Random.insideUnitCircle;
                var ep = new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(r.x * 0.15f, 0.06f, r.y * 0.15f),
                    velocity = new Vector3(r.x * spread, Random.Range(0.25f, 0.7f), r.y * spread),
                    startSize = Random.Range(0.45f, 0.8f) * size
                };
                _puff.Emit(ep, 1);
            }
        }

        private void Update()
        {
            if (_view == null || _view.Root == null) { Destroy(gameObject); return; }
            Vector3 p = _view.Root.position;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (!_has || _view.Driving) { _last = p; _has = true; _lastVy = 0f; return; }
            Vector3 d = p - _last;
            _last = p;
            float vy = d.y / dt;
            Vector2 h = new Vector2(d.x, d.z);
            float speed = h.magnitude / dt;
            if (speed > 25f || Mathf.Abs(vy) > 60f) { _lastVy = 0f; return; } // teleport / respawn / seat snap
            // landing: was falling, now not
            if (_lastVy < -2.5f && vy > -0.8f) Burst(p, Mathf.Clamp(Mathf.RoundToInt(-_lastVy * 2f), 5, 16), Mathf.Clamp01(-_lastVy / 7f) + 0.8f, 1.6f);
            _lastVy = vy;
            if (speed > 1.5f && Mathf.Abs(vy) < 1.2f)
            {
                _stride += h.magnitude;
                float step = speed > 5f ? 0.8f : 1.0f;
                if (_stride >= step)
                {
                    _stride = 0f;
                    Burst(p, speed > 5f ? 4 : 3, speed > 5f ? 1.3f : 1f, 0.6f);
                }
            }
        }
    }
}
