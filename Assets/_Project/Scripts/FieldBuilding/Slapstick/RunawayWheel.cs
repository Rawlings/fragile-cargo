using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Runaway stone wheel of the Sunken City avenue (lane AVENUE, D-avenue-1; rules in <see cref="WheelChaseRules"/>). The device root sits on the road at the wheel's alcove (local +Z along the route, +X right).
    /// A rig that drives past the trigger box sets the wheel rolling out of its alcove: it chases down the avenue, weaving. Riders on foot stamp one of two verge plates (left, then a second chance on the right)
    /// before the wheel reaches the matching switch point and the wheel is steered into a side channel where it crumbles. A rig the wheel catches is bowled onward (capped, never held), a rider is batted into the air.
    /// Nothing waits for anyone: the run ends by itself, so a solo driver just drives on. Host simulates; the replicated state is one distance, one diversion fraction and the phase.
    /// </summary>
    public sealed class RunawayWheel : SlapstickDevice
    {
        [SerializeField] private Transform _wheel, _plateL, _plateR;
        [SerializeField] private Vector3 _plateLocalL, _plateLocalR, _plateHalf = new Vector3(1.5f, 0.5f, 1.5f);
        [SerializeField] private Vector3 _triggerCentre = new Vector3(0f, 1.5f, 16f), _triggerHalf = new Vector3(8f, 3f, 6f);
        [SerializeField] private float[] _groundY = new float[0];   // road height under the centre line relative to the device root, one sample per _groundStep m of s
        [SerializeField] private float _groundStep = 2f;
        [SerializeField] private float _radius = 2.6f, _halfWidth = 1.2f;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<Transform> _riders = new List<Transform>();
        private readonly Dictionary<int, float> _until = new Dictionary<int, float>();
        private WheelChaseRules.Wheel _w;
        private WheelChaseRules.Tune _t; private bool _hasTune;
        private WheelChaseRules.Tune Tune() { if (!_hasTune) { _t = WheelChaseRules.Tune.From(Config); _hasTune = true; } return _t; }
        private float _pressL, _pressR, _netS, _netV; private bool _haveNet;
        private Vector3 _plateHomeL, _plateHomeR;

        public WheelChaseRules.Phase Phase => _w.Phase;
        public float Distance => _w.S;
        public float Speed => _w.V;
        public int Rolls { get; private set; }
        public int Diverts { get; private set; }
        public int RigBowls { get; private set; }
        public int RiderBats { get; private set; }
        /// <summary>The rolling stone wheel's transform (read-only, for visual effects such as dust).</summary>
        public Transform WheelTransform => _wheel;

        public void Setup(Transform wheel, Transform plateL, Transform plateR, Vector3 plateLocalL, Vector3 plateLocalR, float[] groundY, float groundStep, float radius, float halfWidth)
        {
            _wheel = wheel; _plateL = plateL; _plateR = plateR; _plateLocalL = plateLocalL; _plateLocalR = plateLocalR; _groundY = groundY; _groundStep = groundStep; _radius = radius; _halfWidth = halfWidth;
            if (plateL != null) _plateHomeL = plateL.localPosition;
            if (plateR != null) _plateHomeR = plateR.localPosition;
        }

        protected override void OnEnable() { base.OnEnable(); _w = new WheelChaseRules.Wheel(); _until.Clear(); _pressL = _pressR = 0f; _haveNet = false; _hasTune = false; if (_plateL != null) _plateHomeL = _plateL.localPosition; if (_plateR != null) _plateHomeR = _plateR.localPosition; Place(); }

        private bool PlateHeld(Vector3 localPlate)
        {
            Bodies(transform.TransformPoint(localPlate + Vector3.up * _plateHalf.y), _plateHalf, transform.rotation, Config.PlateMinMass, _bodies);
            Riders(localPlate + Vector3.up * _plateHalf.y, _plateHalf, _riders);
            float mass = SlapstickWorld.RiderMass * _riders.Count;
            for (int i = 0; i < _bodies.Count; i++) mass += _bodies[i].mass;
            return SlapstickRules.PlatePressed(mass, Config);
        }

        protected override void HostStep(float dt)
        {
            bool l = PlateHeld(_plateLocalL), r = PlateHeld(_plateLocalR);
            _pressL = Mathf.MoveTowards(_pressL, l ? 1f : 0f, dt * 5f);
            _pressR = Mathf.MoveTowards(_pressR, r ? 1f : 0f, dt * 5f);

            Bodies(transform.TransformPoint(_triggerCentre), _triggerHalf, transform.rotation, Config.WaitMinMass, _bodies);
            bool rigInTrigger = _bodies.Count > 0;
            var before = _w.Phase;
            if (_w.Phase == WheelChaseRules.Phase.Armed && rigInTrigger) { _w = WheelChaseRules.Release(_w); Rolls++; }
            else _w = WheelChaseRules.Step(_w, dt, l, r, rigInTrigger, Tune());
            if (before == WheelChaseRules.Phase.Rolling && _w.Phase == WheelChaseRules.Phase.Diverting) Diverts++;

            if (WheelChaseRules.Dangerous(_w)) Whack();
            Place();
        }

        /// <summary>World-local centre of the wheel for the current state (root space).</summary>
        private Vector3 Centre()
        {
            float lat = WheelChaseRules.Lateral(_w, Tune());
            return new Vector3(lat, GroundAt(_w.S) + _radius * (1f - 0.35f * _w.Sink), _w.S);
        }

        private float GroundAt(float s)
        {
            if (_groundY == null || _groundY.Length == 0) return 0f;
            float f = Mathf.Clamp(s / _groundStep, 0f, _groundY.Length - 1f); int i = (int)f, j = Mathf.Min(i + 1, _groundY.Length - 1);
            return Mathf.Lerp(_groundY[i], _groundY[j], f - i);
        }

        private void Whack()
        {
            Tune();
            Vector3 c = Centre();
            Vector3 half = new Vector3(_halfWidth + 0.5f, _radius, _radius * 0.9f);
            Bodies(transform.TransformPoint(c), half, transform.rotation, _t.BowlMinMass, _bodies);
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody rb = _bodies[i]; int key = rb.GetInstanceID();
                if (_until.TryGetValue(key, out float t) && Clock < t) continue;
                float fwd = Vector3.Dot(rb.linearVelocity, transform.forward);
                float dv = WheelChaseRules.BowlForward(_w.V, fwd, Tune());
                if (dv <= 0.05f) continue;   // the rig is outrunning it: nothing to bowl
                rb.AddForce(transform.forward * dv + Vector3.up * _t.BowlUp, ForceMode.VelocityChange);
                _until[key] = Clock + 2.5f; RigBowls++;
            }

            Riders(c, half, _riders);
            for (int i = 0; i < _riders.Count; i++)
            {
                int key = _riders[i].GetInstanceID();
                if (_until.TryGetValue(key, out float t) && Clock < t) continue;
                if (LaunchRider(_riders[i], transform.forward * (4f + 0.5f * _w.V) + Vector3.up * 6f)) { _until[key] = Clock + 2f; RiderBats++; }
            }
        }

        private void Place()
        {
            if (_wheel != null)
            {
                Vector3 c = Centre();
                bool hidden = _w.Phase == WheelChaseRules.Phase.Cooldown;
                _wheel.gameObject.SetActive(!hidden);
                _wheel.localPosition = c;
                float roll = _w.S / _radius * Mathf.Rad2Deg;
                _wheel.localRotation = Quaternion.Euler(roll, 0f, 0f) * Quaternion.Euler(0f, 0f, 0f);   // axle across the road (local X): the wheel visual is built with its axis on X
                float k = 1f - 0.6f * _w.Sink;
                _wheel.localScale = new Vector3(1f, k, 1f);
            }

            if (_plateL != null) _plateL.localPosition = _plateHomeL + Vector3.down * 0.12f * _pressL;
            if (_plateR != null) _plateR.localPosition = _plateHomeR + Vector3.down * 0.12f * _pressR;
        }

        protected override void Follow(float dt)
        {
            if (_haveNet)
            {
                _w.S = Mathf.Lerp(_w.S, _netS, Mathf.Min(1f, 8f * dt));
                if (Mathf.Abs(_w.S - _netS) > 12f) _w.S = _netS;
                _w.V = _netV;
            }

            _pressL = _pressR = 0f;
            Place();
        }

        public override SlapState Capture() => new SlapState
        {
            Pos = new Vector3(_w.V, _w.Sink, _w.Timer), Rot = Quaternion.identity, A = _w.S, B = _w.Div,
            Flags = (byte)((byte)_w.Phase | ((_w.Side + 1) << 3) | (_w.LatchL ? 32 : 0) | (_w.LatchR ? 64 : 0)),
        };

        public override void Apply(in SlapState s)
        {
            _w.Phase = (WheelChaseRules.Phase)(s.Flags & 7); _w.Side = (sbyte)(((s.Flags >> 3) & 3) - 1);
            _w.LatchL = (s.Flags & 32) != 0; _w.LatchR = (s.Flags & 64) != 0;
            _w.Div = s.B; _w.Sink = s.Pos.y; _w.Timer = s.Pos.z; _netS = s.A; _netV = s.Pos.x;
            if (!_haveNet || _w.Phase == WheelChaseRules.Phase.Armed) _w.S = s.A;
            _haveNet = true;
        }

        private void OnDrawGizmosSelected() { DrawBox(_plateLocalL + Vector3.up * _plateHalf.y, _plateHalf, Color.magenta); DrawBox(_plateLocalR + Vector3.up * _plateHalf.y, _plateHalf, Color.magenta); DrawBox(_triggerCentre, _triggerHalf, Color.yellow); }
    }
}
