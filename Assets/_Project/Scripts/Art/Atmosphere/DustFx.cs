using System.Collections.Generic;
using FragileCargo.CargoSystem;
using FragileCargo.Core.Audio;
using FragileCargo.Core.Slapstick;
using FragileCargo.FieldBuilding;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// DUSTFX: the dust the rig kicks up. Three pooled particle systems (stock URP particles, one shared soft-disc material, everything emitted with <c>Emit</c>: no allocation
    /// per frame, hard cap on live particles) driven by client-side reads of state that already exists: the local car's wheel contacts and speed, the trailer's body, and the
    /// audio impact events. Visual only (no colliders, no networking, no gameplay state).
    /// <list type="bullet">
    /// <item>Wheel trails: speed- and slip-dependent puffs behind each car wheel and the two trailer wheels, tinted and scaled by the terrain layer under the tyre.</item>
    /// <item>Sand spray on hard landings (suspension thump) and on the Sunken City runaway wheel when it rolls, bowls the rig or crumbles.</item>
    /// <item>A settling cloud when a plank snaps, a build collapses, or the crate is hit or breaks.</item>
    /// </list>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DustFx : MonoBehaviour
    {
        // ---- surface profiles (terrain layer name -> tint + how much it kicks up) ----
        private struct Profile { public Color Tint; public float Amount; }

        private static readonly Dictionary<string, Profile> Cache = new Dictionary<string, Profile>();
        private static readonly Profile None = new Profile { Tint = new Color(0.8f, 0.7f, 0.55f), Amount = 0.35f };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Cache.Clear();

        /// <summary>Terrain layer (or collider) name to a dust profile. Pure string rules, cached per name (no allocation after the first lookup of each name).</summary>
        private static Profile ProfileFor(string name, SurfaceKind kind)
        {
            string key = name ?? kind.ToString();
            if (Cache.TryGetValue(key, out Profile p)) return p;
            string n = key.ToLowerInvariant();
            if (n.Contains("salt")) p = new Profile { Tint = new Color(0.90f, 0.88f, 0.82f), Amount = 0.9f };
            else if (n.Contains("sandpale")) p = new Profile { Tint = new Color(0.90f, 0.78f, 0.58f), Amount = 1.15f };
            else if (n.Contains("sand")) p = new Profile { Tint = new Color(0.84f, 0.68f, 0.46f), Amount = 1.15f };
            else if (n.Contains("crack")) p = new Profile { Tint = new Color(0.66f, 0.52f, 0.40f), Amount = 0.8f };
            else if (n.Contains("cinder")) p = new Profile { Tint = new Color(0.40f, 0.34f, 0.31f), Amount = 0.6f };
            else if (n.Contains("road")) p = new Profile { Tint = new Color(0.74f, 0.64f, 0.50f), Amount = 0.7f };
            else if (n.Contains("gravel") || n.Contains("rock")) p = new Profile { Tint = new Color(0.62f, 0.55f, 0.47f), Amount = 0.8f };
            else if (kind == SurfaceKind.Wood) p = new Profile { Tint = new Color(0.62f, 0.54f, 0.44f), Amount = 0.25f };
            else if (kind == SurfaceKind.Water) p = new Profile { Tint = new Color(0.8f, 0.85f, 0.9f), Amount = 0f };
            else if (kind == SurfaceKind.Mud) p = new Profile { Tint = new Color(0.36f, 0.28f, 0.2f), Amount = 0.2f };
            else if (kind == SurfaceKind.Grass) p = new Profile { Tint = new Color(0.55f, 0.5f, 0.38f), Amount = 0.3f };
            else p = new Profile { Tint = new Color(0.74f, 0.64f, 0.50f), Amount = 0.6f };
            Cache[key] = p;
            return p;
        }

        // ---- tunables (visual only) ----
        private const int MaxWheels = 8;           // 4 car + 2 trailer + headroom
        private const float MinSpeed = 3f, FullSpeed = 17f;
        private const float PuffsPerSecond = 17f;   // per wheel at full speed on full-dust ground
        private const int SurfaceRaysPerFrame = 1;

        private RaycastVehicle _vehicle;
        private Rigidbody _carBody;
        private Crate _crate;
        private Transform _trailer; private Rigidbody _trailerBody; private float _nextTrailerSearch;
        private ParticleSystem _trail, _spray, _cloud;
        private Material _mat;
        private readonly Profile[] _prof = new Profile[MaxWheels];
        private readonly float[] _acc = new float[MaxWheels];
        private readonly Vector3[] _wheelPos = new Vector3[MaxWheels];
        private readonly bool[] _wheelDown = new bool[MaxWheels];
        private int _rayWheel;
        private System.Random _rng = new System.Random(8081);

        // runaway wheel (Sunken City avenue): found once per level, polled cheaply while one is near
        private RunawayWheel[] _wheels = new RunawayWheel[0];
        private int[] _wheelBowls = new int[0];
        private WheelChaseRules.Phase[] _wheelPhase = new WheelChaseRules.Phase[0];
        private float _wheelAcc, _nextWheelSearch; private bool _wheelsSearched;
        private Profile _wheelProf;

        private float R() => (float)_rng.NextDouble();

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { enabled = false; return; }
            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            _mat = new Material(sh) { name = "DustFx (runtime)", mainTexture = WaterSplash.Sprite(false), renderQueue = 3002, hideFlags = HideFlags.DontSave };
            // trail: slow-growing, long-lived, very soft; spray: small and ballistic; cloud: big, slow, settles
            _trail = Make("DustTrail", 420, 0f, -0.012f, 0.1f, 1.4f, 3.6f);
            _spray = Make("DustSpray", 220, 0.85f, 0f, 0.0f, 1f, 1.7f);
            _cloud = Make("DustCloud", 180, 0.015f, 0f, 0.3f, 0.55f, 1.7f);
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }

        private void OnEnable()
        {
            NetworkEvents.LocalVehicleStarted += Bind; NetworkEvents.LocalCrateStarted += BindCrate;
            AudioEvents.Impact.Subscribe(OnImpact);
        }

        private void OnDisable()
        {
            NetworkEvents.LocalVehicleStarted -= Bind; NetworkEvents.LocalCrateStarted -= BindCrate;
            AudioEvents.Impact.Unsubscribe(OnImpact);
        }

        private void Bind(LocalVehicle v)
        {
            _vehicle = v.Vehicle; _carBody = _vehicle != null ? _vehicle.Body : null;
            _trailer = null; _trailerBody = null; _nextTrailerSearch = 0f; _nextWheelSearch = Time.unscaledTime + 3f; _wheelsSearched = false; _wheels = new RunawayWheel[0];
            for (int i = 0; i < MaxWheels; i++) { _prof[i] = None; _acc[i] = 0f; _wheelDown[i] = false; }
        }

        private void BindCrate(Crate c) => _crate = c;

        private ParticleSystem Make(string name, int max, float gravity, float drag, float rotSpeed, float s0, float s1)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.loop = false; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = gravity; m.maxParticles = max;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var e = ps.emission; e.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-rotSpeed, rotSpeed);
            var lim = ps.limitVelocityOverLifetime; lim.enabled = name != "DustSpray"; lim.dampen = 0.1f; lim.limit = name == "DustCloud" ? 0.6f : 0.9f;   // soft drag: puffs bleed off their kick speed and hang in the air
            var cl = ps.colorOverLifetime; cl.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.9f, 0.88f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.55f, 0.55f), new GradientAlphaKey(0f, 1f) });
            cl.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, s0 / s1), new Keyframe(1f, 1f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingFudge = 2f;
            ps.Play();
            return ps;
        }

        private void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float life, Color col)
        {
            var p = new ParticleSystem.EmitParams { position = pos, velocity = vel, startSize = size, startLifetime = life, startColor = col };
            ps.Emit(p, 1);
        }

        // ---------------------------------------------------------------- per-frame wheel trails (reads only)
        private void Update()
        {
            if (_vehicle == null || _carBody == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 vel = _carBody.linearVelocity;
            float speed = vel.magnitude;
            Vector3 back = speed > 0.1f ? -vel / speed : -_carBody.transform.forward;
            float lateral = _vehicle.Telemetry.LateralSpeed;
            int n = Mathf.Min(_vehicle.WheelCount, MaxWheels - 2);

            // car wheels
            for (int i = 0; i < n; i++)
            {
                WheelState w = _vehicle.GetWheelState(i);
                _wheelDown[i] = w.Grounded; _wheelPos[i] = w.ContactPoint;
            }

            // trailer wheels: no wheel state exists for the trailer, so ground-ray under the two axle ends (found lazily, a few times a second at most)
            TrailerWheels(n);
            int total = n + 2;

            // refresh one wheel's surface per frame (round robin): a single short ray, no allocation
            for (int k = 0; k < SurfaceRaysPerFrame; k++)
            {
                _rayWheel = (_rayWheel + 1) % total;
                if (_wheelDown[_rayWheel] && Physics.Raycast(_wheelPos[_rayWheel] + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                {
                    string layer = SurfaceProbe.LayerNameAt(hit);
                    _prof[_rayWheel] = ProfileFor(layer ?? hit.collider.name, layer != null ? SurfaceKind.Grass : AudioMath.SurfaceFromName(hit.collider.name));
                }
            }

            float trailerSpeed = _trailerBody != null ? _trailerBody.linearVelocity.magnitude : speed;
            for (int i = 0; i < total; i++)
            {
                if (!_wheelDown[i]) { _acc[i] = 0f; continue; }
                bool isTrailer = i >= n;
                float sp = isTrailer ? trailerSpeed : speed;
                float f = Mathf.Clamp01((sp - MinSpeed) / (FullSpeed - MinSpeed));
                f *= f * (3f - 2f * f);
                float slip = Mathf.Clamp01(Mathf.Abs(lateral) / 5f);
                float rate = PuffsPerSecond * f * _prof[i].Amount * (1f + slip * 1.2f);
                _acc[i] += rate * dt;
                while (_acc[i] >= 1f)
                {
                    _acc[i] -= 1f;
                    float a = Mathf.Lerp(0.06f, 0.2f, f) * Mathf.Clamp(_prof[i].Amount, 0.3f, 1.1f);
                    Color c = _prof[i].Tint; c.a = a;
                    Vector3 v = back * (0.3f + 0.12f * sp) + new Vector3((R() - 0.5f) * 1.2f, 0.5f + R() * 0.9f + f * 0.7f, (R() - 0.5f) * 1.2f);
                    Vector3 at = _wheelPos[i] + new Vector3((R() - 0.5f) * 0.4f, 0.12f, (R() - 0.5f) * 0.4f);
                    Emit(_trail, at, v, 0.9f + R() * 0.8f + f * 0.9f, 1.3f + R() * 1.1f, c);
                }
            }

            RunawayWheelFx(dt);
        }

        private void TrailerWheels(int n)
        {
            if (_trailer == null)
            {
                if (Time.unscaledTime < _nextTrailerSearch) { _wheelDown[n] = _wheelDown[n + 1] = false; return; }
                _nextTrailerSearch = Time.unscaledTime + 1f;
                var art = FindFirstObjectByType<TrailerBodyArt>();
                if (art == null) { _wheelDown[n] = _wheelDown[n + 1] = false; return; }
                _trailerBody = art.GetComponentInParent<Rigidbody>(); _trailer = _trailerBody != null ? _trailerBody.transform : art.transform;
            }

            float half = 0.95f * VehiclePhysics.Greybox.GreyboxVehicleBuilder.TrailerTrackScale;
            for (int s = 0; s < 2; s++)
            {
                Vector3 top = _trailer.TransformPoint(new Vector3(s == 0 ? -half : half, 0f, -0.4f));
                bool hit = Physics.Raycast(top + Vector3.up * 0.5f, Vector3.down, out RaycastHit h, 2.2f, ~0, QueryTriggerInteraction.Ignore);
                _wheelDown[n + s] = hit;
                if (hit) _wheelPos[n + s] = h.point;
            }
        }

        // ---------------------------------------------------------------- the Sunken City runaway wheel
        private void RunawayWheelFx(float dt)
        {
            if (!_wheelsSearched && Time.unscaledTime >= _nextWheelSearch)
            {
                _wheelsSearched = true;   // once per bound vehicle (a level change rebinds); no periodic scene queries, no allocation afterwards
                _nextWheelSearch = Time.unscaledTime + 3f;
                _wheels = FindObjectsByType<RunawayWheel>(FindObjectsSortMode.None);
                _wheelBowls = new int[_wheels.Length]; _wheelPhase = new WheelChaseRules.Phase[_wheels.Length];
                _wheelProf = new Profile { Tint = new Color(0.8f, 0.66f, 0.48f), Amount = 1f };
            }

            Vector3 car = _carBody.position;
            for (int i = 0; i < _wheels.Length; i++)
            {
                RunawayWheel rw = _wheels[i];
                if (rw == null || rw.WheelTransform == null) continue;
                Vector3 wp = rw.WheelTransform.position;
                if ((wp - car).sqrMagnitude > 160f * 160f) { _wheelPhase[i] = rw.Phase; _wheelBowls[i] = rw.RigBowls; continue; }
                WheelChaseRules.Phase ph = rw.Phase;
                Vector3 ground = new Vector3(wp.x, wp.y - 2.4f, wp.z);
                if (Physics.Raycast(wp + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore)) ground = hit.point;
                if (ph == WheelChaseRules.Phase.Rolling || ph == WheelChaseRules.Phase.Diverting)
                {
                    // a 5 m stone disc grinding down the road: a fat dust wake along its width, plus gravel flicked up and back
                    _wheelAcc += dt * 46f;
                    Vector3 side = rw.WheelTransform.right;
                    while (_wheelAcc >= 1f)
                    {
                        _wheelAcc -= 1f;
                        Color c = _wheelProf.Tint; c.a = 0.22f;
                        Vector3 at = ground + side * ((R() - 0.5f) * 2.4f) + Vector3.up * 0.2f;
                        Emit(_trail, at, new Vector3((R() - 0.5f) * 2f, 1.2f + R() * 1.6f, (R() - 0.5f) * 2f), 2.2f + R() * 2.0f, 1.8f + R() * 1.4f, c);
                        if (R() < 0.35f) Emit(_spray, at, new Vector3((R() - 0.5f) * 5f, 2f + R() * 3f, (R() - 0.5f) * 5f), 0.16f + R() * 0.18f, 0.6f + R() * 0.6f, new Color(_wheelProf.Tint.r, _wheelProf.Tint.g, _wheelProf.Tint.b, 0.6f));
                    }
                }

                if (rw.RigBowls > _wheelBowls[i]) { Burst(ground + Vector3.up * 0.8f, 2.4f, 16, 22, 1f, _wheelProf.Tint); }
                if (ph == WheelChaseRules.Phase.Crumbling && _wheelPhase[i] != ph) { Burst(ground + Vector3.up * 1.2f, 3.4f, 24, 30, 1.2f, _wheelProf.Tint); }
                _wheelBowls[i] = rw.RigBowls; _wheelPhase[i] = ph;
            }
        }

        // ---------------------------------------------------------------- events
        /// <summary>A burst of settling dust (big soft puffs) plus <paramref name="spray"/> flung grains around <paramref name="at"/>.</summary>
        private void Burst(Vector3 at, float radius, int puffs, int spray, float strength, Color tint)
        {
            for (int i = 0; i < puffs; i++)
            {
                Vector3 o = new Vector3(R() - 0.5f, R() * 0.4f, R() - 0.5f) * radius;
                Color c = tint; c.a = Mathf.Clamp01(0.20f + 0.14f * strength);
                Emit(_cloud, at + o, new Vector3(o.x, 0.5f + R() * 1.2f, o.z) * 0.9f, (1.4f + R() * 2.2f) * Mathf.Clamp(0.7f + 0.3f * strength, 0.7f, 1.6f), 2.4f + R() * 1.8f, c);
            }

            for (int i = 0; i < spray; i++)
            {
                Vector3 d = new Vector3(R() - 0.5f, 0.2f + R() * 0.9f, R() - 0.5f).normalized;
                Emit(_spray, at + d * 0.3f, d * (2.5f + R() * 5.5f * Mathf.Clamp(strength, 0.6f, 1.6f)), 0.12f + R() * 0.2f, 0.7f + R() * 0.7f, new Color(Mathf.Min(1f, tint.r * 1.08f), Mathf.Min(1f, tint.g * 1.05f), tint.b, 0.55f));
            }
        }

        private void OnImpact(ImpactEvent e)
        {
            if (_vehicle == null && e.Kind != ImpactKind.Collapse) return;
            switch (e.Kind)
            {
                case ImpactKind.SuspensionThump:
                {
                    // hard landing: grains and a puff at every grounded wheel (strength is the summed spring-load jump / 2000)
                    float s = Mathf.Clamp(e.Strength / 4f, 0.4f, 2f);
                    int n = Mathf.Min(_vehicle.WheelCount, MaxWheels - 2);
                    for (int i = 0; i < n; i++)
                    {
                        WheelState w = _vehicle.GetWheelState(i);
                        if (!w.Grounded) continue;
                        Burst(w.ContactPoint + Vector3.up * 0.1f, 1.4f, 2, Mathf.RoundToInt(8f * s), s * _prof[i].Amount, _prof[i].Tint);
                    }

                    break;
                }
                case ImpactKind.PlankSnap:
                {
                    Plank nearest = null; float best = float.MaxValue; Vector3 cp = _carBody != null ? _carBody.position : transform.position;
                    foreach (Plank p in FindObjectsByType<Plank>(FindObjectsSortMode.None)) { float d = (p.transform.position - cp).sqrMagnitude; if (d < best) { best = d; nearest = p; } }
                    if (nearest != null && best < 60f * 60f) Burst(nearest.transform.position + Vector3.up * 0.3f, 3.2f, 14, 16, 1f, new Color(0.62f, 0.52f, 0.4f));
                    break;
                }
                case ImpactKind.Collapse:
                {
                    BuildCollapseFx nearest = null; float best = float.MaxValue; Vector3 cp = _carBody != null ? _carBody.position : Vector3.zero;
                    foreach (BuildCollapseFx f in FindObjectsByType<BuildCollapseFx>(FindObjectsSortMode.None)) { float d = (f.transform.position - cp).sqrMagnitude; if (d < best) { best = d; nearest = f; } }
                    if (nearest != null) Burst(nearest.transform.position, 3.4f, 12, 0, 1f, new Color(0.7f, 0.6f, 0.46f));   // the fx has its own first cloud; this is the slow settling cloud on top
                    break;
                }
                case ImpactKind.CrateHit:
                case ImpactKind.CrateBreak:
                    if (_crate != null) Burst(_crate.transform.position + Vector3.up * 0.4f, 1.9f, e.Kind == ImpactKind.CrateBreak ? 16 : 5, e.Kind == ImpactKind.CrateBreak ? 18 : 6, e.Kind == ImpactKind.CrateBreak ? 1.3f : Mathf.Clamp(e.Strength / 8f, 0.4f, 1f), new Color(0.78f, 0.66f, 0.5f));
                    break;
            }
        }
    }
}
