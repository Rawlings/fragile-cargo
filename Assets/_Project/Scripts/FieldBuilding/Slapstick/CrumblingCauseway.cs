using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// The crumbling crater-rim causeway (lane BEAT3, D-beat3; rules in <see cref="CausewayRules"/>). The device root sits on the road at the zone start (local +Z along the route, +X right of travel).
    /// Three huge slabs rest SAGGED (alternately to the left and the right of the road) and slide every rig toward their low edge, capped and eased out before the road's edge. A support rider on a slab's ballast plate
    /// (or a rig hugging the high edge) levels it; it sags again a few seconds after the weight leaves. Riders on foot who wander over a sagged slab slip. Nothing waits, nothing blocks, the road itself is unchanged
    /// (the slabs are visual: no collider moves, so client prediction sees the same ground). Host simulates; the replicated state is the three sag fractions.
    /// </summary>
    public sealed class CrumblingCauseway : SlapstickDevice
    {
        [SerializeField] private Transform[] _slabs = new Transform[CausewayRules.Slabs], _plates = new Transform[CausewayRules.Slabs], _bobs = new Transform[CausewayRules.Slabs];   // _slabs = the roll node at each slab centre
        [SerializeField] private Vector3[] _plateLocal = new Vector3[CausewayRules.Slabs];
        [SerializeField] private Vector3 _plateHalf = new Vector3(1.6f, 0.7f, 1.6f);
        [SerializeField] private float[] _roadL = new float[0], _roadYaw = new float[0];   // the REAL road under the zone: lateral offset (m) and heading (rad) relative to the device frame, one sample per _step m of s from s = -_step
        [SerializeField] private float _step = 4f;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>(), _plateBodies = new List<Rigidbody>();
        private readonly List<Transform> _riders = new List<Transform>(), _plateRiders = new List<Transform>();
        private readonly Dictionary<int, float> _slipped = new Dictionary<int, float>();
        private readonly float[] _sag = { 1f, 1f, 1f }, _netSag = { 1f, 1f, 1f }, _press = new float[CausewayRules.Slabs], _level = new float[CausewayRules.Slabs], _lean = new float[CausewayRules.Slabs];
        private readonly Vector3[] _plateHome = new Vector3[CausewayRules.Slabs];
        private CausewayRules.Tune _t; private bool _hasTune, _haveNet;
        private CausewayRules.Tune Tune() { if (!_hasTune) { _t = CausewayRules.Tune.From(Config); _hasTune = true; } return _t; }
        private float _total;

        public float Sag(int i) => _sag[i];
        public float Level(int i) => _level[i];
        /// <summary>-1 when the gauge model is yawed 180 degrees so the bob still swings toward the low side.</summary>
        public float BobSign = 1f;
        public int RigPushes { get; private set; }
        public int RiderSlips { get; private set; }

        public void Setup(Transform[] slabs, Transform[] plates, Vector3[] plateLocal, Transform[] bobs, float[] roadL, float[] roadYaw, float step)
        {
            _slabs = slabs; _plates = plates; _plateLocal = plateLocal; _bobs = bobs; _roadL = roadL; _roadYaw = roadYaw; _step = step;
            CacheHome();
        }

        private void CacheHome() { for (int i = 0; i < CausewayRules.Slabs; i++) if (_plates != null && i < _plates.Length && _plates[i] != null) _plateHome[i] = _plates[i].localPosition; }

        protected override void OnEnable()
        {
            base.OnEnable(); _total = 0f; _haveNet = false; _hasTune = false; _slipped.Clear();
            for (int i = 0; i < CausewayRules.Slabs; i++) { _sag[i] = 1f; _netSag[i] = 1f; _press[i] = 0f; _level[i] = 0f; _lean[i] = 0f; }
            CacheHome(); Place();
        }

        private float Interp(float[] a, float s)
        {
            if (a == null || a.Length == 0) return 0f;
            float f = Mathf.Clamp((s + _step) / _step, 0f, a.Length - 1f); int i = (int)f, j = Mathf.Min(i + 1, a.Length - 1);
            return Mathf.Lerp(a[i], a[j], f - i);
        }

        /// <summary>The road's right-hand direction (device-local, unit) at route position s.</summary>
        private Vector3 RightDir(float s) { float yaw = Interp(_roadYaw, s); return new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw)); }

        private float PlateMass(int i)
        {
            Bodies(transform.TransformPoint(_plateLocal[i] + Vector3.up * _plateHalf.y), _plateHalf, transform.rotation, Config.PlateMinMass, _plateBodies);
            Riders(_plateLocal[i] + Vector3.up * _plateHalf.y, _plateHalf, _plateRiders);
            float mass = SlapstickWorld.RiderMass * _plateRiders.Count;
            for (int k = 0; k < _plateBodies.Count; k++) mass += _plateBodies[k].mass;
            return mass;
        }

        private bool OnAPlate(Vector3 local)
        {
            for (int i = 0; i < CausewayRules.Slabs; i++)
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
            CausewayRules.Tune c = Tune();
            _total += dt;
            Bodies(transform.TransformPoint(ZoneCentre), ZoneHalf, transform.rotation, c.MinMass, _bodies);
            for (int i = 0; i < CausewayRules.Slabs; i++)
            {
                float lean = 0f; int bias = CausewayRules.Bias(i);
                for (int k = 0; k < _bodies.Count; k++)
                {
                    Vector3 local = transform.InverseTransformPoint(_bodies[k].worldCenterOfMass);
                    if (CausewayRules.SlabWeight(local.z, i, c) < 0.5f) continue;
                    lean = Mathf.Max(lean, CausewayRules.RigLean(local.x - Interp(_roadL, local.z), bias, c));
                }

                _lean[i] = lean;
                float pm = PlateMass(i);
                _level[i] = CausewayRules.Level(pm, lean, c);
                CausewayRules.StepSag(ref _sag[i], _level[i], dt, c);
                _press[i] = Mathf.MoveTowards(_press[i], pm >= Config.PlateMinMass ? 1f : 0f, dt * 5f);
            }

            Push(dt, c);
            Place();
        }

        private void Push(float dt, CausewayRules.Tune c)
        {
            for (int k = 0; k < _bodies.Count; k++)
            {
                Rigidbody rb = _bodies[k];
                Vector3 local = transform.InverseTransformPoint(rb.worldCenterOfMass);
                int i = CausewayRules.SlabAt(local.z, c); if (i < 0) continue;
                int bias = CausewayRules.Bias(i);
                float lateral = local.x - Interp(_roadL, local.z);
                Vector3 dir = transform.TransformDirection(RightDir(local.z)) * bias;
                float dv = CausewayRules.PushDv(Vector3.Dot(rb.linearVelocity, dir), _sag[i], CausewayRules.SlabWeight(local.z, i, c), CausewayRules.LowRoom(lateral, bias, c), dt, c);
                if (dv <= 0f) continue;
                rb.AddForce(dir * dv, ForceMode.VelocityChange); RigPushes++;
            }

            Riders(ZoneCentre, ZoneHalf, _riders);
            for (int k = 0; k < _riders.Count; k++)
            {
                Transform r = _riders[k]; Vector3 local = transform.InverseTransformPoint(r.position);
                int i = CausewayRules.SlabAt(local.z, c); if (i < 0 || OnAPlate(local) || !CausewayRules.RiderSlips(_sag[i], c)) continue;
                if (Mathf.Abs(local.x - Interp(_roadL, local.z)) > c.SlabHalf + 0.5f) continue;   // off the slab (on the verge)
                int key = r.GetInstanceID() * 4 + i;
                if (_slipped.TryGetValue(key, out float last) && _total - last < c.SlipCooldown) continue;
                int bias = CausewayRules.Bias(i);
                if (LaunchRider(r, transform.TransformDirection(RightDir(local.z)) * bias * c.RiderDv * _sag[i] + Vector3.up * c.RiderUp)) { _slipped[key] = _total; RiderSlips++; }
            }
        }

        private void Place()
        {
            CausewayRules.Tune c = Tune();
            for (int i = 0; i < CausewayRules.Slabs; i++)
            {
                int bias = CausewayRules.Bias(i);
                if (_slabs != null && i < _slabs.Length && _slabs[i] != null) _slabs[i].localRotation = Quaternion.Euler(0f, 0f, CausewayRules.RollDeg(_sag[i], bias, c));
                if (_bobs != null && i < _bobs.Length && _bobs[i] != null) _bobs[i].localRotation = Quaternion.Euler(0f, 0f, bias * _sag[i] * 24f * BobSign);   // the plumb bob hangs toward the low side: the gauge riders read from the plate
                if (_plates != null && i < _plates.Length && _plates[i] != null) _plates[i].localPosition = _plateHome[i] + Vector3.down * 0.12f * _press[i];
            }
        }

        protected override void Follow(float dt)
        {
            if (_haveNet) for (int i = 0; i < CausewayRules.Slabs; i++) { _sag[i] = Mathf.MoveTowards(_sag[i], _netSag[i], 0.6f * dt); _press[i] = _netSag[i] < 0.5f ? 1f : 0f; }
            Place();
        }

        /// <summary>Dev/look hook: snap every slab to a sag / level state and re-place (stills of sagged vs levelled).</summary>
        public void ForceState(float sag, float level) { for (int i = 0; i < CausewayRules.Slabs; i++) { _sag[i] = sag; _netSag[i] = sag; _level[i] = level; } Place(); }

        public override SlapState Capture() => new SlapState { Pos = new Vector3(_sag[0], _sag[1], _sag[2]), Rot = Quaternion.identity, A = Mathf.Max(_sag[0], Mathf.Max(_sag[1], _sag[2])), B = (_level[0] + _level[1] + _level[2]) / 3f };

        public override void Apply(in SlapState s)
        {
            _netSag[0] = s.Pos.x; _netSag[1] = s.Pos.y; _netSag[2] = s.Pos.z;
            if (!_haveNet) for (int i = 0; i < CausewayRules.Slabs; i++) _sag[i] = _netSag[i];
            _haveNet = true;
        }

        private void OnDrawGizmosSelected()
        {
            DrawBox(ZoneCentre, ZoneHalf, Color.cyan);
            if (_plateLocal != null) for (int i = 0; i < _plateLocal.Length; i++) DrawBox(_plateLocal[i] + Vector3.up * _plateHalf.y, _plateHalf, Color.magenta);
        }
    }
}
