using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Tyre dust and dirt kick-up for the local car: a red-earth dust puff behind every grounded wheel that scales with speed, wheelspin / sideways slip and
    /// hard landings, plus a few flung clods. Gives the car its sense of speed and surface. Code-built particles on the splash shader. Presentation only
    /// (each machine makes its own); no allocations per frame.
    /// </summary>
    public sealed class WheelDustFx : MonoBehaviour
    {
        private RaycastVehicle _car;
        private ParticleSystem _dust, _clods;
        private float[] _carry, _prevSpring;
        private Texture2D _tex;
        private Material _mat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            NetworkEvents.LocalVehicleStarted += OnVehicle;
        }

        private static void OnVehicle(LocalVehicle v)
        {
            if (v == null || v.Vehicle == null) return;
            var go = new GameObject("WheelDustFx");
            go.AddComponent<WheelDustFx>().Begin(v.Vehicle);
        }

        private void Begin(RaycastVehicle car)
        {
            _car = car;
            _carry = new float[car.WheelCount];
            _prevSpring = new float[car.WheelCount];
            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            _tex = WaterSplash.Sprite(false);
            _mat = new Material(sh) { name = "WheelDust (runtime)", mainTexture = _tex, renderQueue = 3001 };
            _dust = Make("Dust", 1.1f, 1.9f, 0.8f, 1.5f, -0.03f, 0.4f, 2.0f, new Color(0.93f, 0.80f, 0.66f), 0.32f, 1200);
            _clods = Make("Clods", 0.5f, 0.9f, 0.08f, 0.16f, 1.0f, 1f, 0.8f, new Color(0.45f, 0.27f, 0.16f), 1f, 300);
        }

        private ParticleSystem Make(string name, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float gravity, float sizeStart, float sizeEnd, Color tint, float peakAlpha, int max)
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
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(Color.Lerp(tint, new Color(0.8f, 0.7f, 0.6f), 0.4f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, sizeStart), new Keyframe(1f, sizeEnd)));
            ParticleSystem.VelocityOverLifetimeModule vol = ps.velocityOverLifetime;
            vol.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
        }

        private void Update()
        {
            if (_car == null) { Destroy(gameObject); return; }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            VehicleTelemetry t = _car.Telemetry;
            float fwd = t.ForwardSpeed;
            float speed = Mathf.Abs(fwd);
            float slip = Mathf.Abs(t.LateralSpeed);
            Transform body = _car.Body != null ? _car.Body.transform : _car.transform;
            Vector3 vel = _car.Body != null ? _car.Body.linearVelocity : Vector3.zero;
            float waterY = FragileCargo.Core.Level.LevelContext.Current.WaterY;
            // wheelspin: throttle with little motion, or a hard launch
            float throttle = Mathf.Abs(_car.CurrentInput.Throttle);
            float spin = throttle > 0.5f ? Mathf.Clamp01((6f - speed) / 6f) : 0f;
            int w = _car.WheelCount;
            for (int i = 0; i < w; i++)
            {
                WheelState s = _car.GetWheelState(i);
                float prev = _prevSpring[i];
                _prevSpring[i] = s.SpringLength;
                if (!s.Grounded) continue;
                Vector3 p = s.ContactPoint;
                if (float.IsFinite(waterY) && p.y < waterY + 0.05f) continue; // no dust over water
                bool rear = body.InverseTransformPoint(p).z < 0f;
                float intensity = Mathf.Clamp01((speed - 2.5f) / 12f) * (rear ? 1f : 0.55f) + spin * (rear ? 0.5f : 0.1f) + Mathf.Clamp01(slip / 5f) * 0.9f;
                // landing thump: suspension compressing fast
                float squash = prev > 0f ? Mathf.Max(0f, prev - s.SpringLength) / dt : 0f;
                float burst = Mathf.Clamp01(squash / 2.5f);
                _carry[i] += (intensity * 30f + burst * 150f) * dt;
                int n = (int)_carry[i];
                if (n <= 0) continue;
                _carry[i] -= n;
                n = Mathf.Min(n, 8);
                float size = 0.8f + intensity * 0.7f + burst;
                for (int k = 0; k < n; k++)
                {
                    Vector2 r = Random.insideUnitCircle;
                    Vector3 pos = p + new Vector3(r.x * 0.2f, 0.12f, r.y * 0.2f);
                    Vector3 v = vel * 0.28f + new Vector3(r.x * 0.9f, Random.Range(0.5f, 1.4f) + burst * 1.2f, r.y * 0.9f);
                    var ep = new ParticleSystem.EmitParams { position = pos, velocity = v, startSize = Random.Range(0.7f, 1.3f) * size };
                    _dust.Emit(ep, 1);
                    if (intensity > 0.45f && Random.value < 0.18f)
                    {
                        Vector3 cv = new Vector3(r.x * 1.8f, Random.Range(1.8f, 3.6f), r.y * 1.8f) + vel * -0.15f - body.forward * Mathf.Sign(fwd + 0.01f) * speed * 0.15f;
                        _clods.Emit(new ParticleSystem.EmitParams { position = pos, velocity = cv }, 1);
                    }
                }
            }
        }
    }
}
