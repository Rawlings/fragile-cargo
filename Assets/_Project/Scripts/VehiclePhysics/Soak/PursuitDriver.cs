using UnityEngine;

namespace FragileCargo.VehiclePhysics.Soak
{
    /// <summary>
    /// A deterministic bot that drives through a list of waypoints (ground-plane positions) and stops at the last one. Pure: it only
    /// needs the car's position, heading and speed, so it can drive tests and network smoke runs without a scene search.
    /// </summary>
    public sealed class PursuitDriver
    {
        private readonly Vector3[] _waypoints;
        private readonly float _cruise;
        private readonly float _arriveRadius;
        private readonly float _stopRadius;
        private readonly float[] _holdSeconds;
        private readonly float[] _limit; // speed (m/s) the car should have on reaching waypoint i: slow for corners, holds and the end
        private const float PlanDecel = 2.5f;
        private const int PlanAhead = 4;
        private int _index;
        private Vector3 _lastPosition;
        private bool _hasLast;
        private const float TeleportMetres = 15f; // further than this between two steps = the host recovered the car: pick the route up again from where it stands
        private float _holding = -1f; // seconds left on the current hold, or -1 when not holding

        public bool Arrived { get; private set; }
        public int WaypointIndex => _index;

        /// <param name="holdSeconds">Optional per-waypoint wait: on reaching waypoint i the car stops and brakes for holdSeconds[i] seconds before moving on (0 or missing = no wait).</param>
        public PursuitDriver(Vector3[] waypoints, float arriveRadius = 4f, float stopRadius = 1.5f, float[] holdSeconds = null, float cruiseSpeed = 6f)
        {
            _holdSeconds = holdSeconds;
            _waypoints = waypoints ?? new Vector3[0];
            _arriveRadius = arriveRadius;
            _stopRadius = stopRadius;
            _cruise = cruiseSpeed;
            Arrived = _waypoints.Length == 0;

            _limit = new float[_waypoints.Length];
            for (int k = 0; k < _limit.Length; k++)
            {
                float limit = _cruise;
                if (k > 0 && k < _limit.Length - 1)
                {
                    Vector3 a = Vector3.ProjectOnPlane(_waypoints[k] - _waypoints[k - 1], Vector3.up);
                    Vector3 b = Vector3.ProjectOnPlane(_waypoints[k + 1] - _waypoints[k], Vector3.up);
                    float turn = a.sqrMagnitude > 1e-4f && b.sqrMagnitude > 1e-4f ? Vector3.Angle(a, b) : 0f;
                    limit = Mathf.Lerp(_cruise, Mathf.Min(_cruise, CornerSpeed), Mathf.InverseLerp(CornerFromDegrees, CornerFullDegrees, turn));
                }

                // A negative 'hold' entry is a speed cap (m/s) for that waypoint (bridges, weaves): no waiting.
                if (_holdSeconds != null && k < _holdSeconds.Length && _holdSeconds[k] < 0f) limit = Mathf.Min(limit, -_holdSeconds[k]);
                bool hold = _holdSeconds != null && k < _holdSeconds.Length && _holdSeconds[k] > 0f;
                if (hold || k == _limit.Length - 1) limit = Mathf.Min(limit, StopApproachSpeed);
                _limit[k] = limit;
            }
        }

        private const float CornerSpeed = 4.5f;
        private const float CornerFromDegrees = 6f;
        private const float CornerFullDegrees = 40f;
        private const float StopApproachSpeed = 2.5f;

        private void Resync(Vector3 position, Vector3 forward)
        {
            if (_waypoints.Length == 0) return;
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < _waypoints.Length; i++)
            {
                Vector3 d = Vector3.ProjectOnPlane(_waypoints[i] - position, Vector3.up);
                if (d.sqrMagnitude < bestSq) { bestSq = d.sqrMagnitude; best = i; }
            }

            // The nearest point may be behind the car: the next one is the way on.
            Vector3 toBest = Vector3.ProjectOnPlane(_waypoints[best] - position, Vector3.up);
            if (best < _waypoints.Length - 1 && Vector3.Dot(Vector3.ProjectOnPlane(forward, Vector3.up), toBest) < 0f) best++;
            _index = Mathf.Max(best, 0);
            _holding = -1f;
            Arrived = false;
        }

        public VehicleInput Sample(Vector3 position, Vector3 forward, float forwardSpeed, float deltaTime = 0.02f)
        {
            if (_hasLast && (position - _lastPosition).sqrMagnitude > TeleportMetres * TeleportMetres) Resync(position, forward);
            _lastPosition = position;
            _hasLast = true;
            if (Arrived) return new VehicleInput { Brake = 1f };
            if (_holding >= 0f)
            {
                _holding -= deltaTime;
                if (_holding >= 0f) return new VehicleInput { Brake = 1f };
                _holding = -1f;
                _index++; // hold over: head for the next waypoint
            }

            Vector3 flatForward = Vector3.ProjectOnPlane(forward, Vector3.up);
            Vector3 toTarget = Vector3.ProjectOnPlane(_waypoints[_index] - position, Vector3.up);
            float distance = toTarget.magnitude;
            bool last = _index == _waypoints.Length - 1;

            if (distance < (last ? _stopRadius : _arriveRadius))
            {
                if (!last)
                {
                    float hold = _holdSeconds != null && _index < _holdSeconds.Length ? _holdSeconds[_index] : 0f;
                    if (hold > 0f)
                    {
                        _holding = hold;
                        return new VehicleInput { Brake = 1f };
                    }

                    _index++;
                    return Sample(position, forward, forwardSpeed, deltaTime);
                }

                Arrived = true;
                return new VehicleInput { Brake = 1f };
            }

            float error = Vector3.SignedAngle(flatForward, toTarget, Vector3.up);
            float steer = Mathf.Clamp(error / 20f, -1f, 1f);

            // Speed plan: the lowest speed from which every upcoming limit can still be met with a gentle brake.
            float desired = _cruise;
            float along = distance;
            for (int j = _index; j < _waypoints.Length && j <= _index + PlanAhead; j++)
            {
                if (j > _index) along += Vector3.ProjectOnPlane(_waypoints[j] - _waypoints[j - 1], Vector3.up).magnitude;
                float room = Mathf.Max(0f, along - _arriveRadius);
                desired = Mathf.Min(desired, Mathf.Sqrt(_limit[j] * _limit[j] + 2f * PlanDecel * room));
            }

            desired = Mathf.Max(desired, 2f);
            if (Mathf.Abs(error) > 50f) desired = Mathf.Min(desired, 3f);
            if (last && distance < 8f) desired = Mathf.Min(desired, 2.5f);
            float over = forwardSpeed - desired;
            return new VehicleInput
            {
                Steer = steer,
                Throttle = forwardSpeed < desired ? (desired - forwardSpeed > 3f ? 1f : 0.7f) : 0f,
                Brake = over > 1f ? Mathf.Clamp(0.3f + 0.15f * (over - 1f), 0f, 0.8f) : 0f,
            };
        }
    }
}
