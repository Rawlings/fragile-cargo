using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Plank flinger: a big pivoting board. Something heavy that lands (or drives) on the stomp end (-Z) slams it down and whatever stands on the cradle end (+Z) is flung along the device's forward at a
    /// raised angle: riders tumble over a wall, a crate hops, the bus is too heavy to fly (it only bounces the board). Host-only effect; the board angle is the replicated state.
    /// Local axes: length along Z, pivot at the origin; positive tilt = +Z (cradle) end down; rest = cradle down a little so the stomp end sits high.
    /// </summary>
    public sealed class PlankFlinger : SlapstickDevice
    {
        [SerializeField] private Transform _board;
        [SerializeField] private Rigidbody _boardBody;
        [SerializeField] private float _endOffset = 3.0f, _zoneHeight = 0.1f;
        [SerializeField] private Vector3 _zoneHalf = new Vector3(0.85f, 1.3f, 1.4f);
        [SerializeField] private float _restTilt = 9f;

        private readonly List<Rigidbody> _stomp = new List<Rigidbody>(), _cradle = new List<Rigidbody>();
        private readonly List<Transform> _cradleRiders = new List<Transform>(), _stompRiders = new List<Transform>();
        private readonly HashSet<int> _wasOn = new HashSet<int>();
        private readonly HashSet<int> _nowOn = new HashSet<int>();
        private readonly Dictionary<int, Vector3> _lastVel = new Dictionary<int, Vector3>();
        private float _angle, _cool, _snap, _targetAngle;

        protected override void OnEnable() { base.OnEnable(); _angle = _restTilt; _targetAngle = _restTilt; }   // the angles are runtime state; Setup only ran in the editor

        public int Flings { get; private set; }
        public float Angle => _angle;
        public float LastLaunchSpeed { get; private set; }
        public void Setup(Transform board, Rigidbody boardBody, float restTilt) { _board = board; _boardBody = boardBody; _restTilt = restTilt; _angle = restTilt; _targetAngle = restTilt; board.rotation = transform.rotation * Quaternion.Euler(restTilt, 0f, 0f); }

        protected override void HostStep(float dt)
        {
            _cool -= dt; _snap -= dt;
            Vector3 stompC = new Vector3(0f, _zoneHeight, -_endOffset), cradleC = new Vector3(0f, _zoneHeight, _endOffset);
            Bodies(transform.TransformPoint(stompC), _zoneHalf, transform.rotation, 1f, _stomp);
            Bodies(transform.TransformPoint(cradleC), _zoneHalf, transform.rotation, 1f, _cradle);
            Riders(stompC, _zoneHalf, _stompRiders); Riders(cradleC, _zoneHalf, _cradleRiders);

            // who is new on the stomp end this tick, and how hard did it arrive
            float arrivedMass = 0f, arrivedSpeed = 0f;
            _nowOn.Clear();
            for (int i = 0; i < _stomp.Count; i++)
            {
                Rigidbody rb = _stomp[i]; int k = rb.GetInstanceID(); _nowOn.Add(k);
                if (_wasOn.Contains(k)) continue;
                Vector3 v = _lastVel.TryGetValue(k, out Vector3 lv) ? lv : rb.linearVelocity;
                if (v == Vector3.zero) v = rb.linearVelocity;
                float s = Mathf.Max(-v.y, new Vector2(v.x, v.z).magnitude * 0.5f);
                if (SlapstickRules.IsSlam(rb.mass, s, Config) && rb.mass * s > arrivedMass * arrivedSpeed) { arrivedMass = rb.mass; arrivedSpeed = s; }
            }

            for (int i = 0; i < _stompRiders.Count; i++) _nowOn.Add(_stompRiders[i].GetInstanceID());   // a rider walking on is never a slam
            _wasOn.Clear(); foreach (int k in _nowOn) _wasOn.Add(k);
            for (int i = 0; i < _stomp.Count; i++) _lastVel[_stomp[i].GetInstanceID()] = _stomp[i].linearVelocity;
            for (int i = 0; i < _cradle.Count; i++) _lastVel[_cradle[i].GetInstanceID()] = _cradle[i].linearVelocity;
            // bodies approaching from above enter the zone at full speed, so also remember the last tick for anything near the stomp end
            if (arrivedMass > 0f && _cool <= 0f && (_cradle.Count + _cradleRiders.Count) > 0) Fire(arrivedMass, arrivedSpeed);
            else if (arrivedMass > 0f && _cool <= 0f) { _snap = 0.3f; _cool = 0.8f; }   // slammed with nobody aboard: just a loud thump

            _targetAngle = _snap > 0f ? -Config.FlingerMaxTilt : _restTilt;
            float rate = _snap > 0f ? 100f : Config.FlingerTiltSpeed;
            _angle = Mathf.MoveTowards(_angle, _targetAngle, rate * dt);
            ApplyAngle();
        }

        private void Fire(float slamMass, float slamSpeed)
        {
            Vector3 dir = SlapstickRules.FlingDirection(transform.forward, Config.FlingerAngle);
            float best = 0f;
            for (int i = 0; i < _cradle.Count; i++)
            {
                Rigidbody rb = _cradle[i];
                float v = SlapstickRules.FlingSpeed(slamMass, slamSpeed, rb.mass, Config);
                if (rb.mass > 900f) v = Mathf.Min(v, 3f);   // the bus only bounces the board
                rb.linearVelocity = dir * v; rb.angularVelocity += Random.insideUnitSphere * 0f + new Vector3(2f, 0f, 1f);
                best = Mathf.Max(best, v);
            }

            for (int i = 0; i < _cradleRiders.Count; i++)
            {
                float v = SlapstickRules.FlingSpeed(slamMass, slamSpeed, SlapstickWorld.RiderMass, Config);
                if (LaunchRider(_cradleRiders[i], dir * v)) best = Mathf.Max(best, v);
            }

            _snap = 0.35f; _cool = Config.FlingerCooldown; Flings++; LastLaunchSpeed = best;
        }

        private void ApplyAngle()
        {
            if (_board == null) return;
            Quaternion q = transform.rotation * Quaternion.Euler(_angle, 0f, 0f);
            if (_boardBody != null) _boardBody.MoveRotation(q); else _board.rotation = q;
        }

        protected override void Follow(float dt) { _angle = Mathf.MoveTowards(_angle, _targetAngle, 300f * dt); ApplyAngle(); }
        public override SlapState Capture() => new SlapState { A = _angle, Rot = Quaternion.identity };
        public override void Apply(in SlapState s) { _targetAngle = s.A; }

        private void OnDrawGizmosSelected() { DrawBox(new Vector3(0f, _zoneHeight, -_endOffset), _zoneHalf, Color.red); DrawBox(new Vector3(0f, _zoneHeight, _endOffset), _zoneHalf, Color.green); }
    }
}
