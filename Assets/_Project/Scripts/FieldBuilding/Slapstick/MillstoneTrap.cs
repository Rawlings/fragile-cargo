using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Rolling millstone trap. A pressure plate on the road; when a rider (or the bus) puts at least the minimum weight on it, a portcullis lifts and a carved millstone rolls down a chute across the road.
    /// The driver outruns it, rides it out, or uses the plate as a dare for a rider. The stone tosses riders it hits. After the run the stone is craned back and the plate re-arms. Host simulates; clients follow the
    /// replicated stone transform (Pos/Rot) while it rolls.
    /// </summary>
    public sealed class MillstoneTrap : SlapstickDevice
    {
        public enum State : byte { Armed, Opening, Rolling, Rearm }

        [SerializeField] private Rigidbody _stone;
        [SerializeField] private Transform _gate;
        [SerializeField] private Transform _plate;
        [SerializeField] private Vector3 _plateHalf = new Vector3(1.5f, 0.5f, 1.5f);
        [SerializeField] private Vector3 _gateLift = new Vector3(0f, 3.0f, 0f);

        [SerializeField] private Transform _roadGate;            // optional portcullis across the road: shut until the plate is pressed
        [SerializeField] private Vector3 _roadGateLift = new Vector3(0f, 5f, 0f);
        [SerializeField] private Vector3 _corridorCentre, _corridorHalf = new Vector3(7.5f, 3f, 3f); [SerializeField] private Quaternion _corridorRot = Quaternion.identity;
        [SerializeField] private Vector3 _roadGateHome; private float _roadOpen;   // Setup-time state serializes: see GateLatch
        // SOLO FALLBACK: a rig waiting before the road gate lifts it by itself (the stone stays put)
        [SerializeField] private float _autoSeconds;
        private float _waitT, _waitFrac, _autoHold;
        [SerializeField] private Vector3 _waitCentre, _waitHalf; [SerializeField] private Quaternion _waitRot = Quaternion.identity;
        public int AutoOpens { get; private set; }
        public float WaitFraction => _waitFrac;
        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<Transform> _riders = new List<Transform>(), _near = new List<Transform>();
        private readonly Dictionary<int, float> _until = new Dictionary<int, float>();
        [SerializeField] private Vector3 _stoneHome, _gateHome, _plateHome; [SerializeField] private Quaternion _stoneRot = Quaternion.identity;
        private float _timer, _open, _press;
        private State _state;
        private Vector3 _netPos; private Quaternion _netRot = Quaternion.identity; private bool _hasNet;

        public State Phase => _state;
        public Rigidbody Stone => _stone;
        public int Rolls { get; private set; }
        public int Tosses { get; private set; }

        public void Setup(Rigidbody stone, Transform gate, Transform plate, Vector3 plateHalf, Vector3 gateLift)
        {
            _stone = stone; _gate = gate; _plate = plate; _plateHalf = plateHalf; _gateLift = gateLift;
            _stoneHome = stone.position; _stoneRot = stone.rotation; _gateHome = gate.position; _plateHome = plate != null ? plate.localPosition : Vector3.zero;
            stone.mass = Config.StoneMass; stone.isKinematic = true;
        }

        /// <summary>Adds the road gate: lifted when the plate is pressed, lowered after the rearm once nothing car-sized is in the gateway.</summary>
        public void SetupRoadGate(Transform roadGate, Vector3 lift, Vector3 corridorCentre, Vector3 corridorHalf, Quaternion corridorRot)
        {
            _roadGate = roadGate; _roadGateLift = lift; _roadGateHome = roadGate.position; _corridorCentre = corridorCentre; _corridorHalf = corridorHalf; _corridorRot = corridorRot;
        }

        public float RoadOpen => _roadOpen;

        /// <summary>Enables the solo fallback for the road gate (see <see cref="GateLatch.SetupAuto"/>).</summary>
        public void SetupAuto(float seconds, Vector3 waitCentre, Vector3 waitHalf, Quaternion waitRot) { _autoSeconds = seconds; _waitCentre = waitCentre; _waitHalf = waitHalf; _waitRot = waitRot; }

        private bool AutoStep(float dt)
        {
            if (_autoSeconds <= 0f || _roadGate == null) return false;
            float secs = _autoSeconds * SlapstickWorld.FallbackScale;
            bool waiting = false;
            if (_state == State.Armed && _autoHold <= 0f)
            {
                Bodies(_waitCentre, _waitHalf, _waitRot, Config.WaitMinMass, _bodies);
                waiting = _bodies.Count > 0;
            }

            if (waiting) SlapstickWorld.HoldStuck();
            _waitT = SlapstickRules.WaitStep(_waitT, waiting, dt, secs);
            _waitFrac = SlapstickRules.WaitFraction(_waitT, secs);
            if (waiting && _waitT >= secs) { _autoHold = 22f; AutoOpens++; _waitT = 0f; _waitFrac = 0f; SlapstickWorld.HoldStuck(6f); }
            if (_autoHold > 0f) _autoHold -= dt;
            return _autoHold > 0f;
        }

        protected override void HostStep(float dt)
        {
            _press = Mathf.MoveTowards(_press, _state == State.Armed ? 0f : 1f, dt * 4f);
            switch (_state)
            {
                case State.Armed:
                    Bodies(transform.TransformPoint(Vector3.up * _plateHalf.y), _plateHalf, transform.rotation, 10f, _bodies);
                    Riders(Vector3.up * _plateHalf.y, _plateHalf, _riders);
                    float mass = SlapstickWorld.RiderMass * _riders.Count;
                    for (int i = 0; i < _bodies.Count; i++) mass += _bodies[i].mass;
                    if (SlapstickRules.PlatePressed(mass, Config)) { _state = State.Opening; _timer = 0f; }
                    break;
                case State.Opening:
                    _timer += dt; _open = Mathf.Clamp01(_timer / Config.GateOpenSeconds);
                    if (_timer >= Config.GateOpenSeconds) { _stone.isKinematic = false; _stone.WakeUp(); _state = State.Rolling; _timer = 0f; Rolls++; }
                    break;
                case State.Rolling:
                    _timer += dt;
                    TossRiders();
                    // CATCH: the stone crosses the road and must stay at the far verge (the first build let it bounce back and roll 80 m down the route, blocking the road and the next challenge). Past the verge it is damped hard,
                    // and once nearly stopped (or after 14 s anywhere) it is frozen where it is until the rearm craning.
                    float lat = Vector3.Dot(_stone.position - transform.position, transform.right);
                    bool pastVerge = lat < SlapstickRules.MillStoneCatchLat;
                    if (pastVerge) { _stone.linearDamping = SlapstickRules.MillStoneCatchDamping; _stone.angularDamping = SlapstickRules.MillStoneCatchDamping; }
                    if (_timer > 14f || (pastVerge && _stone.linearVelocity.sqrMagnitude < 1.4f) || (_timer > 3f && _stone.linearVelocity.sqrMagnitude < 0.04f))
                    {
                        _stone.linearVelocity = Vector3.zero; _stone.angularVelocity = Vector3.zero; _stone.isKinematic = true;
                        _state = State.Rearm; _timer = 0f;
                    }
                    break;
                case State.Rearm:
                    _timer += dt;
                    _open = Mathf.MoveTowards(_open, 0f, dt * 0.5f);
                    if (_timer >= Config.PlateRearmSeconds) Rearm();
                    break;
            }

            bool wantOpen = _state != State.Armed || AutoStep(dt);
            if (!wantOpen && _roadOpen > 0f && _roadGate != null)
            {
                Bodies(_corridorCentre, _corridorHalf, _corridorRot, 150f, _bodies);   // a rig still in the gateway keeps it open
                if (_bodies.Count > 0) wantOpen = true;
            }

            _roadOpen = Mathf.MoveTowards(_roadOpen, wantOpen ? 1f : 0f, dt * (wantOpen ? 1.4f : 0.4f));
            Show();
        }

        private void TossRiders()
        {
            Vector3 v = _stone.linearVelocity;
            if (v.sqrMagnitude < 16f) return;
            Riders(transform.InverseTransformPoint(_stone.position), new Vector3(2.6f, 3f, 2.6f) * 1.0f + Vector3.one * Config.StoneRadius, _near);   // local frame of the device root; generous reach round the stone
            for (int i = 0; i < _near.Count; i++)
            {
                int k = _near[i].GetInstanceID();
                if (_until.TryGetValue(k, out float t) && Clock < t) continue;
                if (LaunchRider(_near[i], v.normalized * 6f + Vector3.up * 6f)) { _until[k] = Clock + 2.5f; Tosses++; }
            }
        }

        private void Rearm()
        {
            if (!_stone.isKinematic) { _stone.linearVelocity = Vector3.zero; _stone.angularVelocity = Vector3.zero; }
            _stone.linearDamping = 0f; _stone.angularDamping = 0.15f;
            _stone.isKinematic = true; _open = 0f; _state = State.Armed;
            _stone.transform.SetPositionAndRotation(_stoneHome, _stoneRot);
        }

        protected override void Follow(float dt)
        {
            if (_hasNet && _stone != null) _stone.transform.SetPositionAndRotation(Vector3.Lerp(_stone.position, _netPos, Mathf.Clamp01(dt * 14f)), Quaternion.Slerp(_stone.rotation, _netRot, Mathf.Clamp01(dt * 14f)));
            Show();
        }

        private void Show()
        {
            if (_roadGate != null) _roadGate.position = _roadGateHome + _roadGateLift * _roadOpen + Vector3.up * (_waitFrac * (1f - _roadOpen) * Config.AutoCreep + (_waitFrac > 0f ? Mathf.Sin(Time.time * 45f) * 0.03f * _waitFrac : 0f));
            if (_gate != null) _gate.position = _gateHome + transform.TransformVector(_gateLift) * _open;
            if (_plate != null) _plate.localPosition = _plateHome + Vector3.down * 0.12f * _press;
        }

        public override SlapState Capture() => new SlapState { Pos = _stone != null ? _stone.position : Vector3.zero, Rot = _stone != null ? _stone.rotation : Quaternion.identity, A = _open, B = _waitFrac, Flags = (byte)((byte)_state | (Mathf.RoundToInt(_roadOpen * 63f) << 2)) };

        public override void Apply(in SlapState s)
        {
            if (_stone == null) return;
            _state = (State)(s.Flags & 3); _roadOpen = (s.Flags >> 2) / 63f; _open = s.A; _waitFrac = s.B; _press = _state == State.Armed ? 0f : 1f;
            _stone.isKinematic = true;
            if (_state == State.Armed) { _stone.transform.SetPositionAndRotation(_stoneHome, _stoneRot); _hasNet = false; }
            else { _netPos = s.Pos; _netRot = s.Rot; if (!_hasNet) _stone.transform.SetPositionAndRotation(s.Pos, s.Rot); _hasNet = true; }
        }

        private void OnDrawGizmosSelected() => DrawBox(Vector3.up * _plateHalf.y, _plateHalf, Color.magenta);
    }
}
