using FragileCargo.Core;
using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// A floating, drifting platform. A dynamic Rigidbody held up by a grid of spring points under the hull and pulled along by the current.
    /// Vehicles read it like any moving ground (their wheels measure velocity relative to the body they stand on and push back on it),
    /// so it needs no special-casing in the car. Network-agnostic: the networking layer decides who steps it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Barge : MonoBehaviour, ISupportLoad
    {
        [Tooltip("When true the barge steps itself in FixedUpdate; the networking layer turns this off and calls Step from its tick.")]
        public bool AutoStep = true;

        /// <summary>While moored the barge is held at its spawn point instead of drifting.</summary>
        public bool Moored;

        /// <summary>The crew's push on the sweep oars, -1 (south) .. 1 (north). Set by the host, reconciled to clients.</summary>
        public float Steer;

        /// <summary>River ride finished: the raft is held at the landing dock so the rig can drive off.</summary>
        public bool Docked;

        /// <summary>Weight carried by the deck during the most recent step (N), as reported by wheels standing on it.</summary>
        public float LastLoad { get; private set; }

        private float _accumulatedLoad;
        private Vector3 _moorPoint;
        private Quaternion _moorRotation = Quaternion.identity;
        private BargeConfig _config;
        private Rigidbody _body;
        private Vector3[] _points = new Vector3[0];
        private float _stiffness;
        private float _damping;
        private Collider _gateNear, _gateFar;

        /// <summary>
        /// D-raft-4: end gates (solid timber bulwarks across the two open ends) so a bus carrying speed cannot roll off. The quay end stays open while moored (boarding),
        /// both close once the raft is under way, both open again when it docks (the rig leaves over whichever end faces the pier).
        /// </summary>
        private void BuildGates(BargeConfig config)
        {
            Collider Make(string name, float z)
            {
                var go = new GameObject(name);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, config.Size.y * 0.5f + config.GateHeight * 0.5f, z);
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(config.Size.x, config.GateHeight, 0.5f);
                return box;
            }

            float end = config.Size.z * 0.5f - 0.25f;
            _gateNear = Make("GateNear", end);
            _gateFar = Make("GateFar", -end);
            ApplyGates();
        }

        private void ApplyGates()
        {
            if (_gateNear == null) return;
            bool near = !Moored && !Docked, far = !Docked;
            if (_gateNear.enabled != near) _gateNear.enabled = near;
            if (_gateFar.enabled != far) _gateFar.enabled = far;
        }

        /// <summary>Puts the barge back at its mooring, at rest and moored (the level restarts the crossing after a recovery).</summary>
        public void ReturnToMooring()
        {
            _body.position = _moorPoint;
            _body.rotation = _moorRotation;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            Moored = true;
            Docked = false;
            Steer = 0f;
            LastLoad = 0f;
            _accumulatedLoad = 0f;
        }

        /// <summary>Raised (where the barge steps) when the hull hits a static obstacle hard enough to count as a bump.</summary>
        public event System.Action<RaftBump> Bumped;
        private float _nextBump;

        private void OnCollisionEnter(Collision collision)
        {
            if (_config == null || Moored || Docked || collision.rigidbody != null || Time.time < _nextBump) return;
            float speed = collision.relativeVelocity.magnitude;
            if (speed < _config.BumpMinSpeed) return;
            _nextBump = Time.time + _config.BumpCooldown;
            Bumped?.Invoke(new RaftBump(collision.contactCount > 0 ? collision.GetContact(0).point : transform.position, speed));
        }

        public Rigidbody Body => _body;
        public BargeConfig Config => _config;

        /// <summary>Builds the collider-free physical setup from the config. The deck collider is the caller's (a box child or component).</summary>
        public void Configure(BargeConfig config)
        {
            _config = config;
            _body = GetComponent<Rigidbody>();
            _moorPoint = transform.position;
            _moorRotation = transform.rotation;
            _body.mass = config.Mass;
            _body.linearDamping = 0f;
            _body.angularDamping = config.AngularDamping;
            _body.interpolation = RigidbodyInterpolation.None;
            _body.maxDepenetrationVelocity = 1.5f; // a hull that touches the bank at spawn must ease out, not be fired 10 m/s into the air

            int n = config.PointsPerSide;
            _points = new Vector3[n * 2];
            float halfX = config.Size.x * 0.5f - 0.3f, halfZ = config.Size.z * 0.5f - 0.3f;
            float bottom = -config.Size.y * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float z = Mathf.Lerp(-halfZ, halfZ, n == 1 ? 0.5f : i / (float)(n - 1));
                _points[i * 2] = new Vector3(-halfX, bottom, z);
                _points[i * 2 + 1] = new Vector3(halfX, bottom, z);
            }

            _stiffness = BargeMath.StiffnessForDraft(config.Mass, _points.Length, config.RestDraft, Physics.gravity.magnitude);
            _damping = BargeMath.CriticalDamping(config.Mass, _points.Length, _stiffness, config.BuoyancyDamping);
            if (_gateNear == null && config.GateHeight > 0f) BuildGates(config);
        }

        private void FixedUpdate()
        {
            if (AutoStep && _config != null) Step(Time.fixedDeltaTime);
        }

        public void AddSupportLoad(float newtons)
        {
            if (newtons > 0f) _accumulatedLoad += newtons;
        }

        public void Step(float dt)
        {
            if (_config == null) return;
            LastLoad = _accumulatedLoad;
            _accumulatedLoad = 0f;
            ApplyGates();
            float maxDepth = _config.Size.y;
            bool ride = _config.RideEnabled && !Moored;
            for (int i = 0; i < _points.Length; i++)
            {
                Vector3 world = _body.transform.TransformPoint(_points[i]);
                float level = _config.WaterLevel + (ride ? RiverRide.Chop(world.x, world.z, _config.RapidChop) : 0f);
                float depth = level - world.y;
                float vy = _body.GetPointVelocity(world).y;
                float force = BargeMath.SpringForce(depth, vy, _stiffness, _damping, maxDepth);
                if (force > 0f) _body.AddForceAtPosition(Vector3.up * force, world, ForceMode.Force);
            }

            Vector3 v = _body.linearVelocity;
            if (Moored)
            {
                HoldAt(_moorPoint, _config.MooringFrequency, v);
            }
            else if (Docked)
            {
                Vector3 dock = RiverRide.DockPoint;
                HoldAt(new Vector3(dock.x, _body.position.y, dock.z), _config.DockFrequency, v);
                YawToward(0f, _config.DockFrequency);
            }
            else if (ride)
            {
                Vector3 pos = _body.position;
                Vector3 flow = RiverRide.Flow(pos, _config.RideSpeed, _config.RideCentring, _config.RapidBoost, _config.WhirlSwirl);
                Vector3 horizontal = new Vector3(flow.x - v.x, 0f, flow.z - v.z);
                _body.AddForce(horizontal * (_config.FlowFollowRate * _body.mass), ForceMode.Force);
                _body.AddForce(RaftHazards.SteerAccel(pos, Steer, _config.SteerAccel, _config.SteerReach) * _body.mass, ForceMode.Force);
                float whirl = RiverRide.WhirlAt(pos);
                if (whirl > 0f) _body.AddTorque(Vector3.up * (_config.WhirlSpin * whirl * _body.inertiaTensor.y), ForceMode.Force);
                else YawToward(0f, _config.YawRestore);
                Vector3 dock = RiverRide.DockPoint;
                float dx = dock.x - pos.x, dz = dock.z - pos.z;
                if (pos.x > RiverRide.LandX - 20f && dx * dx + dz * dz < RiverRide.CaptureRadius * RiverRide.CaptureRadius) Docked = true;
            }
            else
            {
                // The current: horizontal velocity relaxes toward the flow.
                Vector3 horizontal = new Vector3(_config.Flow.x - v.x, 0f, _config.Flow.z - v.z);
                _body.AddForce(horizontal * (_config.FlowFollowRate * _body.mass), ForceMode.Force);
            }
        }

        /// <summary>Critically damped spring to a point (horizontal only).</summary>
        private void HoldAt(Vector3 point, float w, Vector3 v)
        {
            Vector3 offset = point - _body.position;
            Vector3 accel = new Vector3(offset.x * w * w - 2f * w * v.x, 0f, offset.z * w * w - 2f * w * v.z);
            _body.AddForce(accel * _body.mass, ForceMode.Force);
        }

        /// <summary>Yaw spring toward a heading (degrees, 0 = nose +z); the hull is symmetric so the nearer of the two ends is used.</summary>
        private void YawToward(float targetDeg, float w)
        {
            float err = Mathf.DeltaAngle(_body.rotation.eulerAngles.y, targetDeg);
            if (Mathf.Abs(err) > 90f) err = Mathf.DeltaAngle(_body.rotation.eulerAngles.y, targetDeg + 180f);
            float accel = err * Mathf.Deg2Rad * w * w - 2f * w * _body.angularVelocity.y;
            _body.AddTorque(Vector3.up * (accel * _body.inertiaTensor.y), ForceMode.Force);
        }
    }
}
