using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Giant swinging log across a gate corridor. The device sits at the beam (road level, local +Z along the route); the pivot hangs <c>beamHeight</c> above it and the log swings along the route on
    /// <c>SwingRope</c> m ropes (<see cref="BalanceRules"/>). The log is clear of a car only near the ends of its swing: time the dash. Teamwork: a rider (or any body &gt;= PlateMinMass) on the pin plate hoists
    /// the log to its forward extreme for <c>SwingParkSeconds</c>. Solo fallback: a rig that waits in front for <c>SwingAutoSeconds</c> makes the road gang hoist it. The log knocks riders flying.
    /// Host-only effect; the phase is the replicated state (clients free-run and are nudged to it).
    /// </summary>
    public sealed class SwingingLogGate : SlapstickDevice
    {
        [SerializeField] private Transform _pivot;
        [SerializeField] private Rigidbody _pivotBody;
        [SerializeField] private float _beamHeight = 10.6f, _logRadius = 0.8f, _logHalfLength = 7.2f;
        [SerializeField] private Vector3 _plateHalf = new Vector3(1.5f, 0.5f, 1.5f);
        [SerializeField] private Vector3 _waitCentre, _waitHalf;
        [SerializeField] private Quaternion _waitRot = Quaternion.identity;
        [SerializeField] private Transform _plate;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<Transform> _riders = new List<Transform>();
        private readonly Dictionary<int, float> _until = new Dictionary<int, float>();
        [SerializeField] private Vector3 _plateLocal;
        private Vector3 _plateHome;
        private float _phase, _park, _waitT, _waitFrac, _press;
        private float _targetPhase; private bool _haveTarget; private bool _hoisted;

        public float Phase => _phase;
        public bool Hoisted => _hoisted;
        public int Hits { get; private set; }
        public int AutoHoists { get; private set; }
        public int Pins { get; private set; }
        /// <summary>Multiplier the crash ledger applies to this log's contact impulses (SlapstickConfig.SwingCrashScale).</summary>
        public override float CrashImpulseScale => Config != null ? Config.SwingCrashScale : 1f;

        public void Setup(Transform pivot, Rigidbody body, Transform plateVisual, float beamHeight, float logRadius, float logHalfLength, Vector3 plateHalf, Vector3 plateLocal)
        {
            _plateLocal = plateLocal;
            _pivot = pivot; _pivotBody = body; _plate = plateVisual; _beamHeight = beamHeight; _logRadius = logRadius; _logHalfLength = logHalfLength; _plateHalf = plateHalf;
            if (plateVisual != null) _plateHome = plateVisual.localPosition;
        }

        public void SetupAuto(Vector3 worldCentre, Vector3 half, Quaternion rot) { _waitCentre = worldCentre; _waitHalf = half; _waitRot = rot; }

        protected override void OnEnable() { base.OnEnable(); _phase = 0f; if (_plate != null) _plateHome = _plate.localPosition; Place(); }

        protected override void HostStep(float dt)
        {
            Bodies(transform.TransformPoint(_plateLocal + Vector3.up * _plateHalf.y), _plateHalf, transform.rotation, Config.PlateMinMass, _bodies);
            Riders(_plateLocal + Vector3.up * _plateHalf.y, _plateHalf, _riders);
            float mass = SlapstickWorld.RiderMass * _riders.Count;
            for (int i = 0; i < _bodies.Count; i++) mass += _bodies[i].mass;
            bool pressed = SlapstickRules.PlatePressed(mass, Config);
            _press = Mathf.MoveTowards(_press, pressed ? 1f : 0f, dt * 5f);
            if (pressed) { if (_park <= 0f) Pins++; _park = Config.SwingParkSeconds; }

            // solo fallback: a rig that waits in front of the beam gets the log hoisted
            float secs = Config.SwingAutoSeconds * SlapstickWorld.FallbackScale;
            bool waiting = false;
            if (_park <= 0f && secs > 0f)
            {
                Bodies(_waitCentre, _waitHalf, _waitRot, Config.WaitMinMass, _bodies);
                waiting = _bodies.Count > 0;
            }

            if (waiting) SlapstickWorld.HoldStuck();
            _waitT = SlapstickRules.WaitStep(_waitT, waiting, dt, secs);
            _waitFrac = SlapstickRules.WaitFraction(_waitT, secs);
            if (waiting && _waitT >= secs) { _park = Config.SwingParkSeconds; AutoHoists++; _waitT = 0f; _waitFrac = 0f; SlapstickWorld.HoldStuck(6f); }

            if (_park > 0f && !pressed)
            {
                _park -= dt;
                if (_park <= 0f)
                {
                    Bodies(transform.TransformPoint(new Vector3(0f, 1.5f, 0f)), new Vector3(8f, 3f, 5f), transform.rotation, 150f, _bodies);   // never drop the log on a rig still under it
                    if (_bodies.Count > 0) _park = 1.5f;
                }
            }

            _hoisted = _park > 0f;
            _phase = BalanceRules.SwingPhaseStep(_phase, _hoisted, dt, Config.SwingOmega);
            if (_phase > 1000f) _phase -= 2f * Mathf.PI * 100f;
            float speed = _hoisted ? 0f : BalanceRules.LogSpeed(_phase, Config.SwingOmega, Config.SwingAmp, Config.SwingRope);
            Whack(speed);
            Place();
        }

        /// <summary>Riders in the log's path are batted along its direction of travel.</summary>
        private void Whack(float speed)
        {
            if (Mathf.Abs(speed) < Config.SwingHitSpeed) return;
            float ang = BalanceRules.SwingAngle(_phase, Config.SwingAmp);
            Vector3 c = new Vector3(0f, _beamHeight - Config.SwingRope * Mathf.Cos(ang * Mathf.Deg2Rad), BalanceRules.LogAlong(ang, Config.SwingRope));
            Riders(c, new Vector3(_logHalfLength, _logRadius + 1f, _logRadius + 0.4f), _riders);
            for (int i = 0; i < _riders.Count; i++)
            {
                int key = _riders[i].GetInstanceID();
                if (_until.TryGetValue(key, out float t) && Clock < t) continue;
                Vector3 dv = transform.forward * Mathf.Sign(speed) * (4f + Mathf.Abs(speed)) + Vector3.up * 5f;
                if (LaunchRider(_riders[i], dv)) { _until[key] = Clock + 1.5f; Hits++; }
            }
        }

        private void Place()
        {
            if (_pivot != null)
            {
                float ang = BalanceRules.SwingAngle(_phase, Config.SwingAmp);
                Quaternion q = transform.rotation * Quaternion.Euler(-ang, 0f, 0f);   // -x rotation swings the hanging log toward +Z
                if (_pivotBody != null && Application.isPlaying) _pivotBody.MoveRotation(q); else _pivot.rotation = q;
            }

            if (_plate != null) _plate.localPosition = _plateHome + Vector3.down * 0.12f * _press;
        }

        protected override void Follow(float dt)
        {
            if (_haveTarget)
            {
                float d = Mathf.Repeat(_targetPhase - _phase + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;
                _phase += d * Mathf.Min(1f, 6f * dt);
            }

            _phase = BalanceRules.SwingPhaseStep(_phase, _hoisted, dt, Config.SwingOmega);
            _press = _hoisted ? 1f : 0f;
            Place();
        }

        public override SlapState Capture() => new SlapState { A = Mathf.Repeat(_phase, 2f * Mathf.PI), B = _waitFrac, Rot = Quaternion.identity, Flags = (byte)(_hoisted ? 1 : 0) };
        public override void Apply(in SlapState s) { _targetPhase = s.A; _haveTarget = true; _hoisted = s.Flags != 0; _waitFrac = s.B; }

        private void OnDrawGizmosSelected() => DrawBox(_plateLocal + Vector3.up * _plateHalf.y, _plateHalf, Color.magenta);
    }
}
