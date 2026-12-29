using System.Collections.Generic;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Spray, a spreading foam wake and ring ripples where anything solid crosses the river: the local car, and every moving rigidbody (trailer, crate,
    /// props, the barge's riders) found by a slow scan. Rate scales with speed, only where the terrain is under the water level. Code-built particles on
    /// a self-contained shader (<c>FragileCargo/Splash</c>, in Resources). Presentation only; each machine makes its own.
    /// </summary>
    public sealed class WaterSplash : MonoBehaviour
    {
        private struct Tracked
        {
            public Rigidbody Body;
            public Vector3 Last;
            public float Carry;
        }

        private Transform _car;
        private Vector3 _carLast;
        private float _carCarry;
        private ParticleSystem _spray, _foam, _ring;
        private readonly List<Tracked> _bodies = new List<Tracked>(32);
        private float _nextScan;
        private bool _wasIn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            NetworkEvents.LocalVehicleStarted += OnVehicle;
        }

        private static void OnVehicle(LocalVehicle v)
        {
            if (v == null || v.Root == null || !float.IsFinite(FragileCargo.Core.Level.LevelContext.Current.WaterY)) return;
            var go = new GameObject("WaterSplash");
            var splash = go.AddComponent<WaterSplash>();
            splash._car = v.Root;
            splash._carLast = v.Root.position;
            splash.Build();
        }

        /// <summary>Editor/look harness: a standalone splash at <paramref name="pos"/> moving along <paramref name="dir"/> at <paramref name="speed"/>, simulated for a moment so it can be photographed.</summary>
        public static GameObject DebugBurst(Vector3 pos, Vector3 dir, float speed)
        {
            var go = new GameObject("WaterSplashDebug") { hideFlags = HideFlags.HideAndDontSave };
            var s = go.AddComponent<WaterSplash>();
            s.Build();
            dir.y = 0f;
            dir.Normalize();
            for (int k = 0; k < 14; k++)
            {
                Vector3 at = pos - dir * (13 - k) * 0.35f;
                s.EmitAt(at, dir, speed, 1f, 18);
                foreach (var ps in new[] { s._spray, s._foam, s._ring }) ps.Simulate(0.06f, false, false);
            }

            return go;
        }

        private static WaterSplash _active;

        private void OnEnable() { _active = this; FragileCargo.Core.Events.RiverEvents.RaftBumped.Subscribe(OnBump); }
        private void OnDisable() { if (_active == this) _active = null; FragileCargo.Core.Events.RiverEvents.RaftBumped.Unsubscribe(OnBump); }

        private void OnBump(FragileCargo.Core.Events.RaftBump b)
        {
            if (_spray == null) return;
            EmitAt(b.Point, Vector3.forward, 6f, 1.6f, Mathf.Clamp(Mathf.RoundToInt(b.Speed * 14f), 10, 40));
        }

        private void Build()
        {
            Shader shader = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var dot = new Material(shader) { name = "Splash dot (runtime)", mainTexture = Sprite(false), renderQueue = 3000 };
            var ring = new Material(shader) { name = "Splash ring (runtime)", mainTexture = Sprite(true), renderQueue = 3000 };
            _spray = MakeSystem("Spray", dot, 0.8f, 1.6f, 0.5f, 1.1f, 1.0f, false, 0.5f, 1.2f);
            _foam = MakeSystem("Wake", dot, 2.0f, 3.6f, 1.2f, 2.4f, 0f, true, 0.5f, 2.4f);
            _ring = MakeSystem("Rings", ring, 1.4f, 2.2f, 0.8f, 1.5f, 0f, true, 0.4f, 4.5f);
        }

        private ParticleSystem MakeSystem(string name, Material mat, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float gravity, bool flat, float sizeStart, float sizeEnd)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = false;
            m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            m.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            m.startColor = Color.white;
            m.gravityModifier = gravity;
            m.maxParticles = 600;
            ParticleSystem.EmissionModule e = ps.emission;
            e.enabled = false; // emitted by hand
            ParticleSystem.ShapeModule s = ps.shape;
            s.enabled = false;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.95f, 0.96f, 0.92f), 0f), new GradientColorKey(new Color(0.78f, 0.78f, 0.70f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(flat ? 0.8f : 0.9f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, sizeStart), new Keyframe(1f, sizeEnd)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = flat ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        /// <summary>A soft disc, or a soft ring (the ripple a body leaves on the surface).</summary>
        internal static Texture2D Sprite(bool ring)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = ring ? "SplashRing" : "SplashDot" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                    float a = ring ? Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.16f) : Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }

            tex.Apply(true, true);
            return tex;
        }

        private static bool InWater(Vector3 p)
        {
            return p.y < FragileCargo.Core.Level.LevelContext.Current.WaterY + 1.1f && p.y > FragileCargo.Core.Level.LevelContext.Current.WaterY - 3f && FragileCargo.Core.Level.LevelContext.Current.HeightAt(p.x, p.z) < FragileCargo.Core.Level.LevelContext.Current.WaterY - 0.05f;
        }

        private void EmitAt(Vector3 p, Vector3 forward, float speed, float size, int count)
        {
            float v = Mathf.Min(speed, 20f);
            for (int i = 0; i < count; i++)
            {
                Vector2 side = Random.insideUnitCircle;
                Vector3 pos = new Vector3(p.x + side.x * 1.1f * size, FragileCargo.Core.Level.LevelContext.Current.WaterY + 0.04f, p.z + side.y * 1.6f * size);
                Vector3 vel = new Vector3(side.x * 2.4f, Random.Range(2.0f, 4.2f) * Mathf.Min(1f, v / 8f + 0.4f), side.y * 2.4f) - forward * v * 0.12f;
                _spray.Emit(new ParticleSystem.EmitParams { position = pos, velocity = vel }, 1);
                if ((i & 1) == 0) _foam.Emit(new ParticleSystem.EmitParams { position = pos, velocity = new Vector3(side.x, 0f, side.y) * 0.9f }, 1);
                if ((i & 3) == 0) _ring.Emit(new ParticleSystem.EmitParams { position = new Vector3(pos.x, FragileCargo.Core.Level.LevelContext.Current.WaterY + 0.03f, pos.z), velocity = Vector3.zero }, 1);
            }
        }

        private void Update()
        {
            if (_car == null) { Destroy(gameObject); return; }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            bool inWater = InWater(_car.position);
            float carSpeed = (_car.position - _carLast).magnitude / dt;
            Step(_car.position, _car.forward, ref _carLast, ref _carCarry, 1f, dt);
            if (inWater && !_wasIn && carSpeed > 3f) FragileCargo.Core.Audio.AudioEvents.Impact.Raise(new FragileCargo.Core.Audio.ImpactEvent(FragileCargo.Core.Audio.ImpactKind.Splash, carSpeed));
            _wasIn = inWater;
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 2.5f; // a slow scan, never per frame
                Rescan();
            }

            for (int i = _bodies.Count - 1; i >= 0; i--)
            {
                Tracked t = _bodies[i];
                if (t.Body == null) { _bodies.RemoveAt(i); continue; }
                Vector3 pos = t.Body.position;
                Step(pos, t.Body.transform.forward, ref t.Last, ref t.Carry, Mathf.Clamp(t.Body.mass / 400f, 0.35f, 1.2f), dt);
                _bodies[i] = t;
            }
        }

        private void Rescan()
        {
            _bodies.Clear();
            foreach (Rigidbody rb in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (rb.isKinematic || rb.transform == _car || rb.transform.IsChildOf(_car)) continue;
                _bodies.Add(new Tracked { Body = rb, Last = rb.position });
            }
        }

        private void Step(Vector3 p, Vector3 forward, ref Vector3 last, ref float carry, float size, float dt)
        {
            float speed = (p - last).magnitude / dt;
            last = p;
            if (speed < 1.0f || !InWater(p)) return;
            carry += Mathf.Min(speed, 20f) * 30f * size * dt;
            int n = (int)carry;
            carry -= n;
            if (n > 0) EmitAt(p, forward, speed, size, n);
        }
    }
}
