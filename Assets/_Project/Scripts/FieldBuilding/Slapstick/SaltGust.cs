using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Salt-pan gusts (lane BEAT2, D-beat2; rules in <see cref="GustRules"/>). The device root sits on the road at the zone start (local +Z along the route, +X right of travel).
    /// A fixed cycle runs by the clock: calm, a dust curtain marching in from the pan side (the warning), a ~4 s gust, a lull. A gust pushes every rig (and trailer) sideways toward the left, capped, and
    /// knocks unlashed riders on foot off their feet. Three sails stand on the windward verge: a rider (or a rig) on a sail's lashing plate keeps it taut, and the road behind it is sheltered.
    /// Nothing waits for anyone and nothing blocks: a solo driver is nudged and loses no time. Host simulates; the replicated state is the three sail fractions and the cycle time.
    /// </summary>
    public sealed class SaltGust : SlapstickDevice
    {
        [SerializeField] private Transform[] _sails = new Transform[GustRules.Panels], _plates = new Transform[GustRules.Panels];
        [SerializeField] private Vector3[] _plateLocal = new Vector3[GustRules.Panels];
        [SerializeField] private Vector3 _plateHalf = new Vector3(1.6f, 0.7f, 1.6f);
        [SerializeField] private Transform _curtain;
        [SerializeField] private Transform[] _streaks = new Transform[0];
        [SerializeField] private float[] _roadL = new float[0], _roadYaw = new float[0];   // the REAL road under the zone: lateral offset (m) and heading (rad) relative to the device frame, one sample per _step m of s from s = -_step
        [SerializeField] private float _step = 4f;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<Transform> _riders = new List<Transform>(), _plateRiders = new List<Transform>();
        private readonly Dictionary<int, int> _blown = new Dictionary<int, int>();
        private readonly float[] _up = new float[GustRules.Panels], _hold = new float[GustRules.Panels], _netUp = new float[GustRules.Panels], _press = new float[GustRules.Panels];
        private GustRules.Tune _t; private bool _hasTune;
        private GustRules.Tune Tune() { if (!_hasTune) { _t = GustRules.Tune.From(Config); _hasTune = true; } return _t; }
        private float _time, _total, _netTime; private bool _haveNet;
        private Vector3[] _sailHome = new Vector3[GustRules.Panels];

        public float CycleTime => _time;
        /// <summary>The cycle tuning (read-only, for audio and HUD).</summary>
        public GustRules.Tune CycleTune => Tune();
        public float SailUp(int i) => _up[i];
        public int RiderBlows { get; private set; }
        public int RigPushes { get; private set; }

        public void Setup(Transform[] sails, Transform[] plates, Vector3[] plateLocal, Transform curtain, Transform[] streaks, float[] roadL, float[] roadYaw, float step)
        {
            _sails = sails; _plates = plates; _plateLocal = plateLocal; _curtain = curtain; _streaks = streaks; _roadL = roadL; _roadYaw = roadYaw; _step = step;
            CacheHome();
        }

        private void CacheHome() { for (int i = 0; i < GustRules.Panels; i++) if (_plates != null && i < _plates.Length && _plates[i] != null) _sailHome[i] = _plates[i].localPosition; }

        protected override void OnEnable() { base.OnEnable(); _time = 0f; _total = 0f; _haveNet = false; _hasTune = false; _blown.Clear(); System.Array.Clear(_up, 0, _up.Length); System.Array.Clear(_hold, 0, _hold.Length); System.Array.Clear(_press, 0, _press.Length); CacheHome(); Place(); }

        private float Interp(float[] a, float s)
        {
            if (a == null || a.Length == 0) return 0f;
            float f = Mathf.Clamp((s + _step) / _step, 0f, a.Length - 1f); int i = (int)f, j = Mathf.Min(i + 1, a.Length - 1);
            return Mathf.Lerp(a[i], a[j], f - i);
        }

        /// <summary>Wind direction (device-local, unit) at route position s: toward the road's local left.</summary>
        private Vector3 WindDir(float s)
        {
            float yaw = Interp(_roadYaw, s);
            return new Vector3(-Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
        }

        private bool PlateHeld(int i)
        {
            Bodies(transform.TransformPoint(_plateLocal[i] + Vector3.up * _plateHalf.y), _plateHalf, transform.rotation, Config.PlateMinMass, _bodies);
            Riders(_plateLocal[i] + Vector3.up * _plateHalf.y, _plateHalf, _plateRiders);
            float mass = SlapstickWorld.RiderMass * _plateRiders.Count;
            for (int k = 0; k < _bodies.Count; k++) mass += _bodies[k].mass;
            return SlapstickRules.PlatePressed(mass, Config);
        }

        private bool OnAPlate(Vector3 local)
        {
            for (int i = 0; i < GustRules.Panels; i++)
            {
                Vector3 d = local - (_plateLocal[i] + Vector3.up * _plateHalf.y);
                if (Mathf.Abs(d.x) <= _plateHalf.x + 0.4f && Mathf.Abs(d.y) <= _plateHalf.y + 1.2f && Mathf.Abs(d.z) <= _plateHalf.z + 0.4f) return true;
            }

            return false;
        }

        private Vector3 ZoneCentre => new Vector3(0f, 3f, 0.5f * Tune().Length);
        private Vector3 ZoneHalf => new Vector3(16f, 6f, 0.5f * Tune().Length + 6f);

        protected override void HostStep(float dt)
        {
            GustRules.Tune c = Tune();
            _total += dt; _time = GustRules.Advance(_time, dt, c);
            for (int i = 0; i < GustRules.Panels; i++)
            {
                bool held = PlateHeld(i);
                GustRules.StepSail(ref _up[i], ref _hold[i], held, dt, c);
                _press[i] = Mathf.MoveTowards(_press[i], held ? 1f : 0f, dt * 5f);
            }

            if (GustRules.Strength(_time, c) > 0.02f) Blow(dt, c);
            Place();
        }

        private void Blow(float dt, GustRules.Tune c)
        {
            Bodies(transform.TransformPoint(ZoneCentre), ZoneHalf, transform.rotation, c.MinMass, _bodies);
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody rb = _bodies[i];
                Vector3 local = transform.InverseTransformPoint(rb.worldCenterOfMass);
                float wind = GustRules.WindAt(local.z, local.x - Interp(_roadL, local.z), _time, _up[0], _up[1], _up[2], c);
                if (wind <= 0f) continue;
                Vector3 dir = transform.TransformDirection(WindDir(local.z));
                float dv = GustRules.PushDv(Vector3.Dot(rb.linearVelocity, dir), wind, dt, c);
                if (dv <= 0f) continue;
                rb.AddForce(dir * dv, ForceMode.VelocityChange); RigPushes++;
            }

            Riders(ZoneCentre, ZoneHalf, _riders);
            int cycle = GustRules.CycleIndex(_total, c);
            for (int i = 0; i < _riders.Count; i++)
            {
                Transform r = _riders[i]; Vector3 local = transform.InverseTransformPoint(r.position);
                if (OnAPlate(local)) continue;   // lashed to a sail: the sail hand holds on
                float wind = GustRules.WindAt(local.z, local.x - Interp(_roadL, local.z), _time, _up[0], _up[1], _up[2], c);
                if (!GustRules.RiderBlown(wind, c)) continue;
                int key = r.GetInstanceID();
                if (_blown.TryGetValue(key, out int last) && last == cycle) continue;
                if (LaunchRider(r, transform.TransformDirection(WindDir(local.z)) * c.RiderDv * wind + Vector3.up * c.RiderUp)) { _blown[key] = cycle; RiderBlows++; }
            }
        }

        private void Place()
        {
            GustRules.Tune c = Tune();
            float str = GustRules.Strength(_time, c), curt = GustRules.Curtain(_time, c);
            for (int i = 0; i < GustRules.Panels; i++)
            {
                if (_sails != null && i < _sails.Length && _sails[i] != null)
                {
                    // ALCOVE2: the sail's pivot is the BOOM axis (the Canvas child sits at boom height and hangs below it), so a lowered sail is furled at the boom, a taut one hangs full height, and in a gust the cloth swings
                    // about the boom (Z = the route axis) toward the lee (-X): the cloth hangs below the pivot, hence the negative angle. The lashing ropes stay on the boom.
                    _sails[i].localScale = new Vector3(1f, Mathf.Lerp(0.14f, 1f, _up[i]), 1f);
                    float lean = 16f * str * _up[i];
                    _sails[i].localRotation = Quaternion.Euler(0f, 0f, -lean);
                }

                if (_plates != null && i < _plates.Length && _plates[i] != null) _plates[i].localPosition = _sailHome[i] + Vector3.down * 0.12f * _press[i];
            }

            if (_curtain != null)
            {
                _curtain.gameObject.SetActive(curt > 0.01f);
                _curtain.localPosition = new Vector3(Mathf.Lerp(70f, 11f, curt), 3f, 0.5f * c.Length);
                _curtain.localScale = new Vector3(Mathf.Lerp(1f, 4f, curt), Mathf.Lerp(2f, 7f, curt), c.Length + 30f);
            }

            if (_streaks != null)
                for (int i = 0; i < _streaks.Length; i++)
                {
                    if (_streaks[i] == null) continue;
                    float u = Mathf.Repeat(_time * (0.5f + 0.13f * i) + i * 0.37f, 1f);
                    _streaks[i].gameObject.SetActive(curt > 0.01f);   // the warning: dust sheets start sliding across the pan 2.5 s before the gust
                    _streaks[i].localPosition = new Vector3(Mathf.Lerp(14f, -14f, u), 0.4f + 0.5f * (i % 3), (i + 0.5f) / _streaks.Length * c.Length);
                    _streaks[i].localScale = new Vector3(2f + 8f * Mathf.Max(curt * 0.5f, str), 0.05f, 0.18f);
                }
        }

        protected override void Follow(float dt)
        {
            GustRules.Tune c = Tune();
            _time = GustRules.Advance(_time, dt, c);
            if (_haveNet)
            {
                float err = Mathf.Repeat(_netTime - _time + 0.5f * c.Period, c.Period) - 0.5f * c.Period;   // wrap-aware, in -Period/2 .. Period/2
                _time = Mathf.Repeat(_time + (Mathf.Abs(err) > 1f ? err : err * Mathf.Min(1f, 4f * dt)), c.Period);
                for (int i = 0; i < GustRules.Panels; i++) { _up[i] = Mathf.MoveTowards(_up[i], _netUp[i], 2f * dt); _press[i] = _netUp[i] > 0.05f ? 1f : 0f; }
            }

            Place();
        }

        public override SlapState Capture() => new SlapState { Pos = new Vector3(_up[0], _up[1], _up[2]), Rot = Quaternion.identity, A = _time, B = GustRules.Strength(_time, Tune()) };

        public override void Apply(in SlapState s)
        {
            _netUp[0] = s.Pos.x; _netUp[1] = s.Pos.y; _netUp[2] = s.Pos.z; _netTime = s.A;
            if (!_haveNet) { _time = s.A; for (int i = 0; i < GustRules.Panels; i++) _up[i] = _netUp[i]; }
            _haveNet = true;
        }

        private void OnDrawGizmosSelected()
        {
            DrawBox(ZoneCentre, ZoneHalf, Color.cyan);
            if (_plateLocal != null) for (int i = 0; i < _plateLocal.Length; i++) DrawBox(_plateLocal[i] + Vector3.up * _plateHalf.y, _plateHalf, Color.magenta);
        }
    }
}
