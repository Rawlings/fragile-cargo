using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// See-saw plank bridge over a ravine. The device sits at the pivot (top surface of the plank, centre), local +Z = along the route. The plank tilts to balance the weight on it (<see cref="BalanceRules"/>):
    /// empty it rests with the near end down (a ramp up), the rig tips it as its centre passes the pivot, then the far end touches down. Riders on foot count as heavy counterweights, so a team can level or
    /// pre-tip it; a rider on the end that rises while it flips is bucked off. Solo: the bare rig simply rides the flip over (a lurch, never a soft-lock). Host-only effect; the tilt is the replicated state.
    /// </summary>
    public sealed class SeeSawBridge : SlapstickDevice
    {
        [SerializeField] private Transform _plank;
        [SerializeField] private Rigidbody _plankBody;
        [SerializeField] private Vector3 _half = new Vector3(2.7f, 0.9f, 9f);

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<Transform> _riders = new List<Transform>();
        private readonly Dictionary<int, float> _until = new Dictionary<int, float>();
        private float _angle, _target, _rate;

        public float Angle => _angle;
        public float Torque { get; private set; }
        public int Bucks { get; private set; }
        public void Setup(Transform plank, Rigidbody body) { _plank = plank; _plankBody = body; _half = new Vector3(2.7f, 0.9f, 9f); }

        protected override void OnEnable() { base.OnEnable(); _angle = _target = -Config.SeeSawMaxTilt; Place(); }

        protected override Quaternion FrameRotation => transform.rotation * Quaternion.Euler(_angle, 0f, 0f);

        protected override void HostStep(float dt)
        {
            Quaternion q = FrameRotation;
            Vector3 centre = transform.position + q * new Vector3(0f, _half.y - 0.1f, 0f);
            Bodies(centre, _half, q, Config.SeeSawMinMass, _bodies);
            Riders(new Vector3(0f, _half.y - 0.1f, 0f), _half, _riders);
            float tq = 0f;
            Quaternion inv = Quaternion.Inverse(q);
            for (int i = 0; i < _bodies.Count; i++) tq += BalanceRules.Torque(_bodies[i].mass, (inv * (_bodies[i].worldCenterOfMass - transform.position)).z);
            for (int i = 0; i < _riders.Count; i++) tq += BalanceRules.Torque(Config.SeeSawRiderWeight, (inv * (_riders[i].position - transform.position)).z);
            Torque = tq;
            _target = BalanceRules.SeeSawTarget(tq, Config);
            float before = _angle;
            _angle = BalanceRules.SeeSawStep(_angle, _target, dt, Config);
            _rate = (_angle - before) / Mathf.Max(dt, 1e-4f);
            Buck();
            Place();
        }

        /// <summary>The end that is rising throws whoever stands on it (the see-saw gag).</summary>
        private void Buck()
        {
            if (Mathf.Abs(_rate) < Config.SeeSawBuckRate) return;
            Quaternion inv = Quaternion.Inverse(FrameRotation);
            for (int i = 0; i < _riders.Count; i++)
            {
                float z = (inv * (_riders[i].position - transform.position)).z;
                bool rising = _rate > 0f ? z < -2f : z > 2f;   // positive rate lowers the far end, so the near end rises
                int key = _riders[i].GetInstanceID();
                if (!rising || (_until.TryGetValue(key, out float t) && Clock < t)) continue;
                Vector3 fwd = transform.forward * (z < 0f ? 1f : -1f);   // thrown toward the middle / the low end
                if (LaunchRider(_riders[i], fwd * 2.5f + Vector3.up * 6f)) { _until[key] = Clock + 2f; Bucks++; }
            }
        }

        private void Place()
        {
            if (_plank == null) return;
            Quaternion q = transform.rotation * Quaternion.Euler(_angle, 0f, 0f);
            if (_plankBody != null && Application.isPlaying) _plankBody.MoveRotation(q); else _plank.rotation = q;
        }

        protected override void Follow(float dt) { _angle = Mathf.MoveTowards(_angle, _target, 90f * dt); Place(); }
        public override SlapState Capture() => new SlapState { A = _angle, B = Mathf.Clamp(Torque / 20000f, -1f, 1f), Rot = Quaternion.identity };
        public override void Apply(in SlapState s) { _target = s.A; }

        private void OnDrawGizmosSelected() => DrawBox(new Vector3(0f, _half.y - 0.1f, 0f), _half, Color.yellow);
    }
}
