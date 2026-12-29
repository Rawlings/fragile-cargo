using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Big Jump's SOLO FALLBACK (D-bigjump-1): a girder section of the broken viaduct parked beside the gap. The jump itself is the normal way across; a rig that waits in the approach box for
    /// <c>BigJumpAutoSeconds</c> makes the section slide in over the 6 m gap (host simulates, clients follow the replicated slide fraction in <see cref="SlapState.A"/>). It stays across for <see cref="HoldSeconds"/>
    /// and never retracts while a heavy body is on it. Local axes of this transform: +Z along the route, +X right; the plank slides along local X from <c>_parkX</c> to 0.
    /// </summary>
    public sealed class ViaductPlank : SlapstickDevice
    {
        public enum State : byte { Parked, Across }

        [SerializeField] private Transform _plank;
        [SerializeField] private Rigidbody _plankBody;
        [SerializeField] private float _parkX = -11f;
        [SerializeField] private float _holdSeconds = 40f;
        [SerializeField] private Vector3 _spanCentre = new Vector3(0f, 1.2f, 3f), _spanHalf = new Vector3(3f, 1.4f, 4.5f);   // local box over the gap: anything car-sized in it holds the plank out
        [SerializeField] private Quaternion _baseRot = Quaternion.identity;
        [SerializeField] private Vector3 _plankHome;
        [SerializeField] private float _autoSeconds;
        [SerializeField] private Vector3 _waitCentre, _waitHalf;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private float _open, _timer, _waitT, _waitFrac;
        private State _state;

        public State Phase => _state;
        public float Open => _open;
        public float WaitFraction => _waitFrac;
        public float HoldSeconds => _holdSeconds;
        public int AutoOpens { get; private set; }
        protected override Quaternion FrameRotation => _baseRot;

        /// <summary>The girder is road: register its kinematic body as ghost scenery so the bus's low step boards cannot catch its edge (BIGJUMP2; the seg 100 soft-lock). Runtime, not Setup: Setup runs in the scene builder.</summary>
        protected override void OnEnable() { base.OnEnable(); FragileCargo.Core.GhostScenery.Register(_plankBody); }

        public void Setup(Transform plank, Rigidbody body, float parkX, float holdSeconds)
        {
            _baseRot = transform.rotation; _plank = plank; _plankBody = body; _parkX = parkX; _holdSeconds = holdSeconds;
            _plankHome = plank.position; Show(true);
        }

        /// <summary>Enables the solo fallback; the waiting box is in this device's local space (the approach in front of the lip).</summary>
        public void SetupAuto(float seconds, Vector3 waitCentreLocal, Vector3 waitHalf) { _autoSeconds = seconds; _waitCentre = waitCentreLocal; _waitHalf = waitHalf; }

        private Vector3 W(Vector3 local) => transform.position + _baseRot * local;

        protected override void HostStep(float dt)
        {
            bool waiting = false;
            float secs = _autoSeconds * SlapstickWorld.FallbackScale;
            if (_autoSeconds > 0f && _state == State.Parked)
            {
                Bodies(W(_waitCentre), _waitHalf, _baseRot, Config.WaitMinMass, _bodies);
                waiting = _bodies.Count > 0;
            }

            if (waiting) SlapstickWorld.HoldStuck();
            _waitT = SlapstickRules.WaitStep(_waitT, waiting, dt, secs);
            _waitFrac = _autoSeconds > 0f ? SlapstickRules.WaitFraction(_waitT, secs) : 0f;
            if (waiting && _waitT >= secs) { _state = State.Across; _timer = _holdSeconds; AutoOpens++; _waitT = 0f; _waitFrac = 0f; SlapstickWorld.HoldStuck(6f); }
            else if (_state == State.Across)
            {
                _timer -= dt;
                if (_timer <= 0f)
                {
                    Bodies(W(_spanCentre), _spanHalf, _baseRot, 150f, _bodies);
                    if (_bodies.Count > 0) _timer = 1.5f; else _state = State.Parked;
                }
            }

            _open = Mathf.MoveTowards(_open, _state == State.Across ? 1f : 0f, dt * (_state == State.Across ? 0.5f : 0.3f));
            Show(false);
        }

        protected override void Follow(float dt) => Show(false);

        private void Show(bool snap)
        {
            if (_plank == null) return;
            // countdown cue: the parked section creeps toward the gap and rattles as the wait runs out
            float creep = _waitFrac * (1f - _open) * Config.AutoCreep, rattle = _waitFrac > 0f ? Mathf.Sin(Time.time * 45f) * 0.03f * _waitFrac : 0f;
            Vector3 p = _plankHome + _baseRot * new Vector3(Smooth(_open) * -_parkX + creep, rattle, 0f);
            if (_plankBody != null && !snap) _plankBody.MovePosition(p); else _plank.position = p;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        public override SlapState Capture() => new SlapState { Pos = Vector3.zero, Rot = Quaternion.identity, A = _open, B = _waitFrac, Flags = (byte)_state };
        public override void Apply(in SlapState s) { _state = (State)s.Flags; _open = s.A; _waitFrac = s.B; Show(false); }

        private void OnDrawGizmosSelected() { DrawBox(_spanCentre, _spanHalf, Color.cyan); DrawBox(_waitCentre, _waitHalf, Color.yellow); }
    }
}
