using System;
using UnityEngine;

namespace FragileCargo.VehiclePhysics
{
    /// <summary>
    /// Car simulated on a plain Rigidbody with raycast suspension and a friction-circle tyre model.
    /// Deliberately NOT built on WheelCollider (see Docs/DECISIONS.md D-011): every force here is a pure function of
    /// rigidbody state + input + config, so it can be re-simulated by client prediction.
    ///
    /// Network-agnostic: knows nothing about FishNet. Drive it with <see cref="SetInput"/>; step it with
    /// <see cref="Step"/> (called from FixedUpdate when <see cref="AutoStep"/> is true).
    /// Hidden state that prediction must capture later: Rigidbody state, steer angle, and each wheel's previous spring length.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RaycastVehicle : MonoBehaviour
    {
        [Serializable]
        public sealed class Wheel
        {
            public Transform Mount;
            public Transform Visual;
            public bool Steered;
            public bool Driven;
            public bool Handbrake;
            [Tooltip("Wheels sharing an axle index and opposite Left flags are linked by the anti-roll bar.")]
            public int Axle;
            public bool Left;
        }

        /// <summary>Visual-only shift of every wheel visual, in the mount's frame (x is mirrored for left wheels). Lets oversized body art sit on the physical wheels.</summary>
        public Vector3 WheelVisualOffset;

        [SerializeField] private VehicleConfig _config;
        [SerializeField] private Wheel[] _wheels = Array.Empty<Wheel>();
        [SerializeField] private LayerMask _groundMask = ~0;

        /// <summary>When true the vehicle steps itself in FixedUpdate. Tests and netcode turn this off and call <see cref="Step"/>.</summary>
        public bool AutoStep = true;

        /// <summary>Rigidbody interpolation for offline play. Networked vehicles turn this off: FishNet smooths the graphics instead.</summary>
        public bool InterpolateBody = true;

        /// <summary>Child colliders whose name starts with this are walkable surfaces only: left out of mass and inertia.</summary>
        public const string StandColliderPrefix = "Stand";

        private const int MaxHits = 8;

        private Rigidbody _rb;
        private WheelState[] _state = Array.Empty<WheelState>();
        private float[] _previousLength = Array.Empty<float>();
        private float[] _compression = Array.Empty<float>();
        private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];
        private VehicleInput _input;
        private float _steerAngle;
        private int _drivenCount;
        private int _handbrakeCount;
        private bool _ready;
        private float _wheelbase;

        public VehicleConfig Config => _config;
        public Rigidbody Body => _rb;
        public int WheelCount => _wheels.Length;
        public VehicleTelemetry Telemetry { get; private set; }
        public VehicleInput CurrentInput => _input;

        public WheelState GetWheelState(int index) => _state[index];

        /// <summary>The wheel's visual transform (dev measurements only).</summary>
        public Transform GetWheelVisual(int index) => _wheels[index].Visual;
        public Transform GetWheelMount(int index) => _wheels[index].Mount;

        /// <summary>Current (smoothed) steering angle in degrees. Part of the state client prediction must save/restore.</summary>
        public float SteerAngle
        {
            get => _steerAngle;
            set => _steerAngle = value;
        }

        /// <summary>Last step's spring length per wheel (the damper's velocity term depends on it). Prediction state.</summary>
        public float GetPreviousSpringLength(int index) => _previousLength[index];

        public void SetPreviousSpringLength(int index, float value) => _previousLength[index] = value;

        private void Awake()
        {
            if (FragileCargo.Core.Level.LevelContext.IsDesert) SoftnessAt = FragileCargo.Core.Level.DesertSoftness.At;
            Initialize();
        }

        // Live tuning (dev only): the per-step physics already reads _config each FixedUpdate; body settings are re-applied on change.
        private void OnEnable() => Core.ConfigEvents.Changed += OnConfigChanged;
        private void OnDisable() => Core.ConfigEvents.Changed -= OnConfigChanged;
        private void OnConfigChanged() { if (_ready && _config != null && _rb != null) ApplyBodySettings(); }

        /// <summary>
        /// Assigns config and wheel layout, then (re)applies rigidbody settings. Call on an ACTIVE object that already has its
        /// colliders: inertia and centre of mass are derived from them. (Awake does not run for new objects in EditMode tests.)
        /// </summary>
        public void Configure(VehicleConfig config, Wheel[] wheels, LayerMask groundMask)
        {
            _config = config;
            _wheels = wheels ?? Array.Empty<Wheel>();
            _groundMask = groundMask;
            Initialize();
        }

        /// <summary>Re-reads the serialized config/wheels and re-applies body settings (for instances whose Awake has not run, e.g. EditMode tests).</summary>
        public void Reinitialize() => Initialize();

        /// <summary>Clears the simulation's hidden state (steer angle, spring history, last input) after the body has been teleported. Leaves body settings alone.</summary>
        public void ResetHiddenState()
        {
            if (!_ready) return;
            _steerAngle = 0f;
            _input = default;
            for (int i = 0; i < _wheels.Length; i++)
            {
                _previousLength[i] = _config.SuspensionRestLength;
                _compression[i] = 0f;
                _state[i] = default;
            }
        }

        private void Initialize()
        {
            if (_config == null || _wheels.Length == 0) return;
            _rb = GetComponent<Rigidbody>();
            _state = new WheelState[_wheels.Length];
            _previousLength = new float[_wheels.Length];
            _compression = new float[_wheels.Length];
            _drivenCount = 0;
            _handbrakeCount = 0;
            for (int i = 0; i < _wheels.Length; i++)
            {
                _previousLength[i] = _config.SuspensionRestLength;
                if (IsDriven(_wheels[i])) _drivenCount++;
                if (_wheels[i].Handbrake) _handbrakeCount++;
            }

            float zMin = float.MaxValue, zMax = float.MinValue;
            for (int i = 0; i < _wheels.Length; i++)
            {
                if (_wheels[i].Mount == null) continue;
                float z = transform.InverseTransformPoint(_wheels[i].Mount.position).z;
                zMin = Mathf.Min(zMin, z);
                zMax = Mathf.Max(zMax, z);
            }

            _wheelbase = zMax > zMin ? zMax - zMin : 0f;
            _flippedTime = _stuckTime = _unstickCooldown = 0f;
            ApplyBodySettings();
            BuildSkidPlates();
            RegisterStepGhosts();
            _ready = true;
        }

        private bool IsDriven(Wheel w) => w.Driven || (_config.AllWheelDrive && _config.MaxDriveForce > 0f);

        private static bool IsStepName(string n) => n.StartsWith("StandStep", StringComparison.Ordinal) || n.StartsWith("StandBoard", StringComparison.Ordinal) || n.StartsWith("StandRearStep", StringComparison.Ordinal) || n.StartsWith("StandDeckTail", StringComparison.Ordinal) || n.StartsWith("StandCage", StringComparison.Ordinal); // + the trailer's tail overhang: they stop a walking player where the model is solid but never catch static scenery (RampClimbTests, PyramidCascadeTests)

        private const string SkidFrontName = "StandSkidFront", SkidRearName = "StandSkidRear";

        /// <summary>Adds the sloped bumper wedges (idempotent) and makes the chassis slab and wedges frictionless, so the body rides up over lips instead of snagging.</summary>
        private void BuildSkidPlates()
        {
            if (_config.SkidPlateHeight <= 0f) return;
            float mountY = 0f; int n = 0;
            for (int i = 0; i < _wheels.Length; i++)
            {
                if (_wheels[i].Mount == null) continue;
                mountY += transform.InverseTransformPoint(_wheels[i].Mount.position).y; n++;
            }

            if (n == 0) return;
            float groundY = mountY / n - (_config.SuspensionRestLength + _config.WheelRadius);
            _groundLocalY = groundY;
            // The settled body sits lower than at rest length by the static spring sag, so the real ground is that much higher in car space; measure the tip from the REAL ground.
            float sag = Mathf.Min(_config.SuspensionTravel, _config.Mass * VehicleMath.Gravity * (1f + _config.GroundStick) / _wheels.Length / Mathf.Max(1f, _config.SpringStiffness));
            float tip = Mathf.Min(_config.SkidTipClearance, _config.SkidPlateHeight - 0.1f);
            float lowY = groundY + sag + tip, rise = _config.SkidPlateHeight - tip - sag, run = Mathf.Max(0.3f, _config.SkidRun);
            float len = Mathf.Sqrt(run * run + rise * rise), angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            var slippery = new PhysicsMaterial("ArcadeSkid") { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
            EnsureWedge(SkidFrontName, new Vector3(0f, lowY + rise * 0.5f, _config.SkidFrontZ - run * 0.5f), Quaternion.Euler(angle, 0f, 0f), len, slippery);
            EnsureWedge(SkidRearName, new Vector3(0f, lowY + rise * 0.5f, _config.SkidRearZ + run * 0.5f), Quaternion.Euler(-angle, 0f, 0f), len, slippery);
            // Every collider on the rig (chassis, bumper wedges, walk-in shell) is frictionless against scenery: no body part can grab a trunk, rock or rail.
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.sharedMaterial = slippery;
        }

        /// <summary>Boarding steps, running boards and the trailer's tail overhang hang low or stick out: against static scenery they must not catch a lip, so their contacts with it are ignored (they still carry players and props). Independent of the skid plates (the trailer has none).</summary>
        private void RegisterStepGhosts()
        {
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                if (c.gameObject == gameObject) continue;
                if (IsStepName(c.name)) StepGhost.Register(c);
                else if (c.name.StartsWith("StandPlayer", StringComparison.Ordinal)) StepGhost.RegisterPlayerOnly(c);
            }
        }

        private void EnsureWedge(string wedgeName, Vector3 localCentre, Quaternion localRotation, float length, PhysicsMaterial material)
        {
            Transform t = transform.Find(wedgeName);
            if (t == null)
            {
                var go = new GameObject(wedgeName);
                t = go.transform;
                t.SetParent(transform, false);
                go.AddComponent<BoxCollider>();
            }

            t.localPosition = localCentre;
            t.localRotation = localRotation;
            var box = t.GetComponent<BoxCollider>();
            box.size = new Vector3(2.2f, 0.08f, length);
            box.center = new Vector3(0f, -0.04f, 0f);
            box.sharedMaterial = material;
        }

        // Hidden state of the assists (seconds). Prediction can restore these; if it does not, a reconcile only delays an assist by at most its timeout.
        private float _flippedTime, _stuckTime, _unstickCooldown, _groundLocalY;
        private readonly RaycastHit[] _stepHits = new RaycastHit[4];
        public float FlippedTime { get => _flippedTime; set => _flippedTime = value; }
        public float StuckTime { get => _stuckTime; set => _stuckTime = value; }
        public float UnstickCooldown { get => _unstickCooldown; set => _unstickCooldown = value; }

        private void ApplyBodySettings()
        {
            _rb.mass = _config.Mass;
            _rb.linearDamping = 0f;
            _rb.angularDamping = _config.AngularDamping;
            _rb.maxAngularVelocity = _config.MaxAngularVelocity;
            _rb.maxLinearVelocity = Mathf.Max(60f, _config.TopSpeed * 2.5f);
            _rb.interpolation = InterpolateBody ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _rb.maxDepenetrationVelocity = _config.MaxDepenetrationVelocity;
            // Colliders meant only for standing on (roof, deck rails) must not move the centre of mass or change the inertia the car was tuned with.
            Collider[] all = GetComponentsInChildren<Collider>();
            bool[] was = new bool[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                was[i] = all[i].enabled;
                if (all[i].gameObject != gameObject && all[i].name.StartsWith(StandColliderPrefix, StringComparison.Ordinal)) all[i].enabled = false;
            }

            _rb.ResetCenterOfMass();
            _rb.ResetInertiaTensor();
            _rb.centerOfMass += _config.CenterOfMassOffset;
            _rb.inertiaTensor = Vector3.Scale(_rb.inertiaTensor, _config.InertiaMultiplier);
            for (int i = 0; i < all.Length; i++) all[i].enabled = was[i];
        }

        /// <summary>Crew shoving on foot, applied inside <see cref="Step"/> (default = nobody). While shoved, parking/service brakes let go and tyres give sideways.</summary>
        public FragileCargo.Core.PushAssist Push;

        /// <summary>Latest driver input. Sanitised, so it is safe to feed from untrusted sources (clients).</summary>
        public void SetInput(VehicleInput input)
        {
            _input = input.Sanitized();
        }

        // Wall-like contact normals (pointing out of the obstacle) gathered this physics step; consumed and cleared in Step.
        private Vector3 _wallNormalSum;

        private void OnCollisionStay(Collision collision)
        {
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 n = collision.GetContact(i).normal;
                if (n.y < 0.5f) _wallNormalSum += n;
            }
        }

        // Tick-counted "blocked" state (deterministic, callback-free): throttle held for BlockedTicks with almost no progress while a probe at the bumper touches something
        // cuts the push and backs off briefly, so steering then carries the car away instead of welding it to the wall.
        private Vector3 _lastWall, _windowStart;
        private int _blockedTicks, _backoffTicks;
        private float _backoffSign;
        public int BackoffTicksLeft => _backoffTicks;

        private void UpdateBlocked(VehicleConfig cfg)
        {
            if (cfg.BlockedTicks <= 0) return;
            if (_backoffTicks > 0)
            {
                _backoffTicks--;
                _input.Throttle = _backoffSign;
                _input.Steer = Mathf.Abs(_input.Steer) > 0.1f ? -Mathf.Sign(_input.Steer) : 0f; // full opposite lock; K-turn: backing out with opposite lock swings the nose toward the way the player is steering
                _input.Brake = 0f;
                return;
            }

            bool pushing = Mathf.Abs(_input.Throttle) > 0.5f && _input.Brake < 0.1f && !_input.Handbrake;
            if (!pushing) { _blockedTicks = 0; return; }
            if (_blockedTicks == 0) _windowStart = _rb.position;
            if (++_blockedTicks < cfg.BlockedTicks) return;
            _blockedTicks = 0;
            if ((_rb.position - _windowStart).sqrMagnitude > cfg.BlockedProgress * cfg.BlockedProgress) return;
            if (!BumperTouches(cfg, _input.Throttle > 0f)) return;
            _backoffTicks = cfg.BackoffTicks;
            _backoffSign = -Mathf.Sign(_input.Throttle);
            _stuckTime = 0f;
        }

        private bool BumperTouches(VehicleConfig cfg, bool front)
        {
            Transform t = transform;
            Vector3 origin = t.TransformPoint(new Vector3(0f, _groundLocalY + 0.9f, front ? cfg.SkidFrontZ - 0.4f : cfg.SkidRearZ + 0.4f));
            Vector3 dir = t.forward * (front ? 1f : -1f);
            int n = Physics.SphereCastNonAlloc(origin, 0.5f, dir, _blockHits, 0.9f, _groundMask, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < n; h++)
            {
                Collider c = _blockHits[h].collider;
                if (c.attachedRigidbody == _rb || c is CharacterController || _blockHits[h].distance <= 0f && c.attachedRigidbody != null) continue;
                Rigidbody other = c.attachedRigidbody;
                if (other != null && other.mass < _rb.mass * 0.5f) continue; // a crate or prop gets shoved, not a wall
                _lastWall = -dir;
                return true;
            }

            return false;
        }

        private readonly RaycastHit[] _blockHits = new RaycastHit[6];

        private void FixedUpdate()
        {
            if (AutoStep) Step(Time.fixedDeltaTime);
        }

        /// <summary>Advances the vehicle's force model by one physics step. Does not advance the physics engine.</summary>
        public void Step(float dt)
        {
            if (!_ready || dt <= 0f) return;

            VehicleConfig cfg = _config;
            Vector3 wallSum = _wallNormalSum;
            _wallNormalSum = Vector3.zero;
            _lastWall = wallSum.sqrMagnitude > 0.01f ? wallSum : _lastWall;
            UpdateBlocked(cfg);
            Transform body = transform;
            Vector3 up = body.up;
            Vector3 comWorld = _rb.worldCenterOfMass;
            Vector3 velocity = _rb.linearVelocity;
            float bodyForwardSpeed = Vector3.Dot(velocity, body.forward);
            float massShare = _rb.mass / _wheels.Length;

            // Steering: target angle shrinks with speed; wheels move toward it at a fixed rate.
            float maxSteer = VehicleMath.SteerAngleDegrees(bodyForwardSpeed, cfg.SteerAngleLowSpeed,
                cfg.SteerAngleHighSpeed, cfg.SteerHighSpeedReference);
            if (cfg.MaxLateralAccel > 0f && _wheelbase > 0f && bodyForwardSpeed * bodyForwardSpeed > 1e-3f)
            {
                // Bicycle model: lateral acceleration = v^2 * tan(steer) / wheelbase.
                maxSteer = Mathf.Min(maxSteer, Mathf.Atan(cfg.MaxLateralAccel * _wheelbase / (bodyForwardSpeed * bodyForwardSpeed)) * Mathf.Rad2Deg);
            }

            _steerAngle = Mathf.MoveTowards(_steerAngle, _input.Steer * maxSteer, cfg.SteerRate * dt);

            // Slope assist: more drive force the steeper the road is in the direction we push (sin of the pitch of the body axis).
            float pushSign = Mathf.Sign(_input.Throttle);
            float slopeBoost = 1f + cfg.SlopeDriveBoost * Mathf.Clamp01(pushSign * Vector3.Dot(body.forward, Vector3.up));

            // Pass 1: raycast every wheel and compute suspension compression.
            float rayLength = cfg.SuspensionRestLength + cfg.SuspensionTravel + cfg.WheelRadius;
            for (int i = 0; i < _wheels.Length; i++)
            {
                Wheel wheel = _wheels[i];
                Vector3 origin = wheel.Mount.position;
                Vector3 down = -wheel.Mount.up;
                bool found = TryGround(i, origin, down, rayLength, out RaycastHit hit);

                WheelState s = _state[i];
                s.Grounded = found;
                if (found)
                {
                    s.SpringLength = Mathf.Max(0f, hit.distance - cfg.WheelRadius);
                    s.ContactPoint = hit.point;
                    s.ContactNormal = hit.normal;
                }
                else
                {
                    s.SpringLength = cfg.SuspensionRestLength + cfg.SuspensionTravel;
                    s.NormalForce = 0f;
                }

                _compression[i] = cfg.SuspensionRestLength - s.SpringLength;
                _state[i] = s;
            }

            WadePower = 1f;
            if (!float.IsNaN(WaterY) && WadeTuning != null)
            {
                float sum = 0f; int n = 0;
                for (int i = 0; i < _wheels.Length; i++) if (_state[i].Grounded) { sum += _state[i].ContactPoint.y; n++; }
                if (n > 0) WadePower = Core.Mounts.MountMath.WadePower(WaterY - sum / n, WadeLimit, WadeTuning);
            }

            // Pass 2: forces.
            _mudSoft = 0f;
            int grounded = 0;
            for (int i = 0; i < _wheels.Length; i++)
            {
                WheelState s = _state[i];
                Wheel wheel = _wheels[i];
                if (!s.Grounded)
                {
                    _previousLength[i] = s.SpringLength;
                    continue;
                }

                grounded++;
                Vector3 axis = wheel.Mount.up;

                // Suspension (+ bump stop + anti-roll).
                float normal = VehicleMath.SpringForce(cfg.SuspensionRestLength, s.SpringLength, _previousLength[i], dt,
                    cfg.SpringStiffness, cfg.SpringDamping);
                normal += VehicleMath.BumpStopForce(s.SpringLength, cfg.BumpStopLength, cfg.SpringStiffness,
                    cfg.BumpStopStiffnessMultiplier);
                normal += AntiRoll(i, cfg);
                normal = Mathf.Clamp(normal, 0f, cfg.MaxWheelLoadG * massShare * VehicleMath.Gravity);
                s.NormalForce = normal;
                _previousLength[i] = s.SpringLength;
                _groundLoads[i]?.AddSupportLoad(normal);

                // Wheel frame on the contact plane.
                Vector3 heading = wheel.Mount.forward;
                if (wheel.Steered) heading = Quaternion.AngleAxis(_steerAngle, axis) * heading;
                Vector3 fwd = Vector3.ProjectOnPlane(heading, s.ContactNormal).normalized;
                Vector3 right = Vector3.Cross(s.ContactNormal, fwd);

                Vector3 contactVelocity = _rb.GetPointVelocity(s.ContactPoint);
                Rigidbody ground = _groundBodies[i];
                if (ground != null) contactVelocity -= ground.GetPointVelocity(s.ContactPoint);
                float vF = Vector3.Dot(contactVelocity, fwd);
                float vL = Vector3.Dot(contactVelocity, right);

                // Longitudinal inputs.
                float drive = IsDriven(wheel) && _drivenCount > 0
                    ? VehicleMath.DriveForce(_input.Throttle * WadePower, bodyForwardSpeed, cfg.MaxDriveForce / _drivenCount * slopeBoost,
                        cfg.TopSpeed, cfg.ReverseTopSpeed, cfg.TorquePlateau)
                    : 0f;
                bool shoved = Push.Active;
                float brake = VehicleMath.BrakeForce(shoved ? 0f : _input.Brake, vF, cfg.BrakeForce / _wheels.Length, massShare, dt);
                if (!shoved && _input.Handbrake && wheel.Handbrake && _handbrakeCount > 0)
                {
                    brake += VehicleMath.BrakeForce(1f, vF, cfg.HandbrakeForce / _handbrakeCount, massShare, dt);
                }

                float roll = VehicleMath.RollingResistance(vF, normal, cfg.RollingResistance, massShare, dt);
                FragileCargo.Core.SurfaceGripConfig surfaceGrip = i < _groundGrip.Length ? _groundGrip[i] : null;
                if (surfaceGrip != null) _mudSoft = Mathf.Max(_mudSoft, FragileCargo.Core.Slapstick.MudRules.BogSoftness(surfaceGrip.ExtraRollingResistance));
                if (surfaceGrip != null) roll += VehicleMath.RollingResistance(vF, normal, surfaceGrip.ExtraRollingResistance * (1f - FragileCargo.Core.Slapstick.MudRules.Relief(MudDragRelief, Push.SandRelief)), massShare, dt);
                float sand = 0f;
                if (SoftnessAt != null && surfaceGrip == null && _groundSoft[i])
                {
                    sand = FragileCargo.Core.Level.SandRules.EffectiveSoftness(SoftnessAt(s.ContactPoint.x, s.ContactPoint.z), SandBoardCover) * (1f - Push.SandRelief);
                    if (sand > 0f)
                    {
                        float dragRelief = 1f - MudDragRelief * FragileCargo.Core.Level.SandRules.MountReliefShare;
                        roll += VehicleMath.RollingResistance(vF, normal, FragileCargo.Core.Level.SandRules.RollingResistanceAt(sand, vF) * dragRelief, massShare, dt);
                    }
                }

                float longitudinal = drive + brake + roll;

                bool slidingRear = !shoved && _input.Handbrake && wheel.Handbrake;
                float mu = (wheel.Steered ? cfg.FrontGrip : cfg.RearGrip) * (slidingRear ? cfg.HandbrakeGripMultiplier : 1f);
                mu *= VehicleMath.SlideGrip(vF, vL, cfg.SlideGripFloor);
                if (surfaceGrip != null) mu *= Mathf.Lerp(surfaceGrip.GripMultiplier, 1f, FragileCargo.Core.Slapstick.MudRules.Relief(MudGripRelief, Push.SandRelief));
                else if (sand > 0f) mu *= Mathf.Lerp(1f, Mathf.Lerp(FragileCargo.Core.Level.SandRules.GripMultiplier(1f), 1f, MudGripRelief * FragileCargo.Core.Level.SandRules.MountReliefShare), sand);
                float stick = cfg.GroundStick > 0f ? cfg.GroundStick * _rb.mass * VehicleMath.Gravity / _wheels.Length : 0f;
                float lateral = VehicleMath.LateralForce(vL, massShare, dt, cfg.LateralResponse);
                VehicleMath.LimitToFrictionCircle(ref longitudinal, ref lateral, mu * (normal + stick));
                if (shoved)
                {
                    float scrub = mu * (normal + stick) * Push.LateralGrip;
                    lateral = Mathf.Clamp(lateral, -scrub, scrub);
                }

                // Apply: suspension along the strut axis at the mount, traction at a point lifted toward the CoM height.
                Vector3 suspensionForce = axis * normal;
                Vector3 tractionForce = fwd * longitudinal + right * lateral;
                Vector3 tractionPoint = s.ContactPoint;
                tractionPoint += up * (Vector3.Dot(comWorld - tractionPoint, up) * cfg.TractionPointBlend);

                _rb.AddForceAtPosition(suspensionForce, s.ContactPoint, ForceMode.Force);
                _rb.AddForceAtPosition(tractionForce, tractionPoint, ForceMode.Force);
                if (stick > 0f) _rb.AddForceAtPosition(-s.ContactNormal * stick, s.ContactPoint, ForceMode.Force);
                if (ground != null && !ground.isKinematic)
                {
                    ground.AddForceAtPosition(-(suspensionForce + tractionForce), s.ContactPoint, ForceMode.Force);
                }

                // Visual spin bookkeeping.
                s.RollDegrees = Mathf.Repeat(s.RollDegrees + vF / cfg.WheelRadius * Mathf.Rad2Deg * dt, 360f);
                _state[i] = s;
            }

            ApplyPush(velocity);
            _rb.AddForce(VehicleMath.AeroDrag(velocity, cfg.DragCoefficient), ForceMode.Force);
            ApplyStabilityAssists(cfg, grounded, bodyForwardSpeed, up);
            ApplyRecovery(cfg, grounded, dt);
            UpdateTelemetry(grounded);
        }

        // At the centre of mass: a crew leaning on the hull slides or rolls it, never tips it.
        private void ApplyPush(Vector3 velocity)
        {
            if (!Push.Active) return;
            float fade = FragileCargo.Core.PushRules.Taper(Vector3.Dot(velocity, Push.Force.normalized), Push.TargetSpeed);
            if (fade <= 0f) return;
            _rb.AddForce((Push.Force + Vector3.up * Push.Lift) * fade, ForceMode.Force);
        }

        // Arcade stability: downforce and roll/air leveling (formulas after adrenak/Tork's DownForceVsSpeed, AntiRoll and MidAirStabilization, MIT).
        private void ApplyStabilityAssists(VehicleConfig cfg, int grounded, float forwardSpeed, Vector3 up)
        {
            Transform t = transform;
            if (grounded > 0 && cfg.Downforce > 0f) _rb.AddForce(-up * (cfg.Downforce * forwardSpeed * forwardSpeed), ForceMode.Force);

            Vector3 fwd = t.forward;
            float rollSin = Vector3.Dot(t.right, Vector3.up); // < 0: right side is low (positive torque about forward raises the right side)
            if (grounded > 0 && cfg.RollAssistTorque > 0f && up.y > 0f)
            {
                float rollRate = Vector3.Dot(_rb.angularVelocity, fwd);
                _rb.AddTorque(fwd * (-cfg.RollAssistTorque * rollSin - cfg.RollAssistDamping * rollRate), ForceMode.Force);
            }
            else if (grounded == 0 && cfg.AirLevelTorque > 0f)
            {
                // In the air: lean the nose/sides back toward level (pitch about the right axis, roll about the forward axis).
                float pitchSin = Vector3.Dot(fwd, Vector3.up); // > 0: nose up
                _rb.AddTorque(fwd * (-cfg.AirLevelTorque * rollSin) + t.right * (cfg.AirLevelTorque * pitchSin), ForceMode.Force);
            }
        }

        /// <summary>Post-crash feel: damps pitch/roll tumbling, plants airborne landings, rights a flipped car and hops a stuck one free. All pure functions of body state, so prediction replays them.</summary>
        private void ApplyRecovery(VehicleConfig cfg, int grounded, float dt)
        {
            Transform t = transform;
            if (grounded == 0 && cfg.AirGravityExtra > 0f) _rb.AddForce(Physics.gravity * (cfg.AirGravityExtra * _rb.mass), ForceMode.Force);
            if (grounded == 0 && cfg.AirHorizontalDrag > 0f)
            {
                Vector3 v = _rb.linearVelocity;
                _rb.AddForce(new Vector3(-v.x, 0f, -v.z) * (cfg.AirHorizontalDrag * _rb.mass), ForceMode.Force);
            }
            if (grounded > 0 && cfg.TumbleDamping > 0f)
            {
                Vector3 w = _rb.angularVelocity;
                Vector3 yaw = Vector3.Project(w, t.up);
                _rb.angularVelocity = yaw + (w - yaw) / (1f + cfg.TumbleDamping * dt);
            }

            if (cfg.StepAssistHeight > 0f && cfg.SkidPlateHeight > 0f && grounded > 0 && t.up.y > 0.7f)
            {
                float push = Mathf.Abs(_input.Throttle) > 0.2f ? Mathf.Sign(_input.Throttle) : 0f;
                float along = Vector3.Dot(_rb.linearVelocity, t.forward);
                if (push != 0f && (push * along > -0.5f) && (cfg.StepAssistMaxSpeed <= 0f || (Mathf.Abs(along) < cfg.StepAssistMaxSpeed && _rb.linearVelocity.y < 1f))) StepAssist(cfg, push > 0f);
            }

            float upY = t.up.y;
            _unstickCooldown = Mathf.Max(0f, _unstickCooldown - dt);
            if (cfg.AutoRightSeconds > 0f)
            {
                _flippedTime = upY < 0.35f && _rb.linearVelocity.sqrMagnitude < 36f ? _flippedTime + dt : 0f;
                if (_flippedTime >= cfg.AutoRightSeconds) RightNow(false);
            }

            bool pushing = Mathf.Abs(_input.Throttle) > 0.5f && _input.Brake < 0.1f && !_input.Handbrake;
            if (cfg.AutoUnstickSeconds > 0f)
            {
                _stuckTime = pushing && _rb.linearVelocity.magnitude < cfg.StuckSpeed && upY > 0.35f ? _stuckTime + dt : 0f;
                if (_stuckTime >= cfg.AutoUnstickSeconds && _unstickCooldown <= 0f)
                {
                    // A hop up and in the pushed direction: clears lips, logs and plank ends the wheels cannot climb.
                    // Pinned on a wall: hop AWAY from the contact (the wall cannot be climbed); on a low lip hop up and onward.
                    Vector3 away = Vector3.ProjectOnPlane(_lastWall, Vector3.up);
                    Vector3 hop = away.sqrMagnitude > 0.01f
                        ? t.up * 4f + away.normalized * cfg.UnstickAwaySpeed
                        : t.up * cfg.UnstickHopUp + t.forward * (5f * Mathf.Sign(_input.Throttle));
                    _rb.AddForce(hop * _rb.mass, ForceMode.Impulse);
                    _stuckTime = 0f;
                    _unstickCooldown = 1.2f;
                }
            }
        }

        // Lifts the bumper end over a low step it is about to meet: probes just ahead of the bumper at foot height hit it, a probe at StepAssistHeight does not.
        private void StepAssist(VehicleConfig cfg, bool front)
        {
            Transform t = transform;
            float z = front ? cfg.SkidFrontZ - 0.3f : cfg.SkidRearZ + 0.3f;
            Vector3 dir = t.forward * (front ? 1f : -1f);
            int lifted = 0;
            Vector3 centre = Vector3.zero;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 low = t.TransformPoint(new Vector3(side * 0.8f, _groundLocalY + 0.12f, z));
                Vector3 high = t.TransformPoint(new Vector3(side * 0.8f, _groundLocalY + cfg.StepAssistHeight, z));
                if (!BlockedBy(low, dir) || BlockedBy(high, dir)) continue;
                lifted++;
                centre += low;
            }

            if (lifted == 0) return;
            float force = _rb.mass * cfg.StepAssistAccel * 0.5f * lifted * 0.5f;
            _rb.AddForceAtPosition(Vector3.up * force, t.TransformPoint(new Vector3(0f, _groundLocalY + 0.3f, z)), ForceMode.Force);
        }

        private bool BlockedBy(Vector3 origin, Vector3 dir)
        {
            int n = Physics.RaycastNonAlloc(origin, dir, _stepHits, 1.1f, _groundMask, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < n; h++)
            {
                Collider c = _stepHits[h].collider;
                if (c.attachedRigidbody == null && !(c is CharacterController)) return true; // static scenery only
            }

            return false;
        }

        /// <summary>
        /// Sets the car upright where it is (keeps heading, lifts it a little clear of the ground) and stops its spin. The Backspace
        /// "right me" command and the automatic flip recovery both end here. Returns the new position.
        /// </summary>
        public void RightNow(bool keepVelocity)
        {
            if (!_ready) return;
            Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (f.sqrMagnitude < 0.05f) f = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (f.sqrMagnitude < 0.05f) f = Vector3.forward;
            _rb.position += Vector3.up * 0.6f;
            _rb.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
            _rb.angularVelocity = Vector3.zero;
            if (!keepVelocity) _rb.linearVelocity = Vector3.ProjectOnPlane(_rb.linearVelocity, Vector3.up) * 0.5f;
            transform.SetPositionAndRotation(_rb.position, _rb.rotation);
            _flippedTime = 0f;
        }

        // Ground rigidbody per wheel (null for static scenery). Kept in a field array to avoid allocating.
        private Rigidbody[] _groundBodies = Array.Empty<Rigidbody>();

        // Per wheel: the surface under it if that surface wants to know how much it carries (cached per collider so the lookup is not repeated each step).
        private Collider[] _loadColliders = Array.Empty<Collider>();
        private FragileCargo.Core.ISupportLoad[] _groundLoads = Array.Empty<FragileCargo.Core.ISupportLoad>();
        /// <summary>Car mounts (tyre chains, mud kit): 0..1 share of the mud grip loss / mud drag that is given back. Set by the networking layer from the replicated mount mask; 0 = stock.</summary>
        public float MudGripRelief, MudDragRelief;
        private float _mudSoft;
        /// <summary>0..0.95: how deep a bog (a SurfaceGripZone with heavy drag) the wheels were in last step; 0 on road, firm mud and sand. The host's bog hint reads it on levels with no sand field.</summary>
        public float MudSoftness => _mudSoft;

        /// <summary>Soft-sand field (x, z -> 0 firm .. 1 deep); null = no sand (Amazon). Set to <c>DesertSoftness.At</c> on the desert scene; a pure function of position, so host and prediction agree. Applies only to wheels on a Terrain (a laid plank/bridge is firm) unless <see cref="SoftnessOnAnyGround"/>.</summary>
        public System.Func<float, float, float> SoftnessAt;
        /// <summary>Tests: treat every ground collider as sand-capable, not only Terrain.</summary>
        public bool SoftnessOnAnyGround;
        /// <summary>0..1 board cover laid over the sand under the vehicle (see SandRules.EffectiveSoftness). 0 = bare sand.</summary>
        public float SandBoardCover;
        private bool[] _groundSoft = Array.Empty<bool>();

        /// <summary>Wading: world water surface height (NaN = no wading rules), the water depth over the wheel contacts the engine copes with, and the power share left past it. Set by the networking layer (snorkel mount).</summary>
        public float WaterY = float.NaN, WadeLimit = float.MaxValue;
        public Core.Mounts.MountTuning WadeTuning;

        /// <summary>Engine power share from the water depth of the last step (1 = dry / shallow).</summary>
        public float WadePower { get; private set; } = 1f;

        private FragileCargo.Core.SurfaceGripConfig[] _groundGrip = Array.Empty<FragileCargo.Core.SurfaceGripConfig>();

        private bool TryGround(int wheelIndex, Vector3 origin, Vector3 direction, float length, out RaycastHit best)
        {
            if (_groundBodies.Length != _wheels.Length)
            {
                _groundBodies = new Rigidbody[_wheels.Length];
                _loadColliders = new Collider[_wheels.Length];
                _groundLoads = new FragileCargo.Core.ISupportLoad[_wheels.Length];
            }

            if (_groundGrip.Length != _wheels.Length) _groundGrip = new FragileCargo.Core.SurfaceGripConfig[_wheels.Length];
            if (_groundSoft.Length != _wheels.Length) _groundSoft = new bool[_wheels.Length];

            int count = Physics.RaycastNonAlloc(origin, direction, _hits, length, _groundMask, QueryTriggerInteraction.Ignore);
            best = default;
            float nearest = float.MaxValue;
            bool found = false;
            for (int h = 0; h < count; h++)
            {
                RaycastHit hit = _hits[h];
                if (hit.collider.attachedRigidbody == _rb || hit.distance <= 0f) continue; // own body / started inside
                if (hit.collider is CharacterController) continue; // a player standing or walking by is not road
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    best = hit;
                    found = true;
                }
            }

            _groundBodies[wheelIndex] = found ? best.collider.attachedRigidbody : null;
            Collider surface = found ? best.collider : null;
            if (_loadColliders[wheelIndex] != surface)
            {
                _loadColliders[wheelIndex] = surface;
                _groundLoads[wheelIndex] = surface != null ? surface.GetComponentInParent<FragileCargo.Core.ISupportLoad>() : null;
                FragileCargo.Core.SurfaceGripZone zone = surface != null ? surface.GetComponentInParent<FragileCargo.Core.SurfaceGripZone>() : null;
                _groundGrip[wheelIndex] = zone != null ? zone.Config : null;
                _groundSoft[wheelIndex] = surface != null && (SoftnessOnAnyGround || surface is TerrainCollider);
            }

            return found;
        }

        private float AntiRoll(int index, VehicleConfig cfg)
        {
            if (cfg.AntiRollStiffness <= 0f) return 0f;
            Wheel wheel = _wheels[index];
            for (int j = 0; j < _wheels.Length; j++)
            {
                if (j == index || _wheels[j].Axle != wheel.Axle || _wheels[j].Left == wheel.Left) continue;
                if (!_state[j].Grounded) return 0f;
                float left = wheel.Left ? _compression[index] : _compression[j];
                float right = wheel.Left ? _compression[j] : _compression[index];
                float force = VehicleMath.AntiRollForceLeft(left, right, cfg.AntiRollStiffness);
                return wheel.Left ? force : -force;
            }

            return 0f;
        }

        private void UpdateTelemetry(int groundedWheels)
        {
            Vector3 v = _rb.linearVelocity;
            Transform t = transform;
            Telemetry = new VehicleTelemetry
            {
                Position = _rb.position,
                Speed = v.magnitude,
                ForwardSpeed = Vector3.Dot(v, t.forward),
                LateralSpeed = Vector3.Dot(v, t.right),
                AngularSpeed = _rb.angularVelocity.magnitude,
                UpDot = Vector3.Dot(t.up, Vector3.up),
                GroundedWheels = groundedWheels,
                SteerAngle = _steerAngle,
            };
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            for (int i = 0; i < _wheels.Length; i++)
            {
                Transform visual = _wheels[i].Visual;
                if (visual == null) continue;
                Transform mount = _wheels[i].Mount;
                Vector3 shift = WheelVisualOffset;
                if (_wheels[i].Left) shift.x = -shift.x;
                visual.localPosition = mount.localPosition + mount.localRotation * (Vector3.down * _state[i].SpringLength + shift);
                Quaternion steer = _wheels[i].Steered ? Quaternion.Euler(0f, _steerAngle, 0f) : Quaternion.identity;
                visual.localRotation = mount.localRotation * steer * Quaternion.Euler(_state[i].RollDegrees, 0f, 0f);
            }
        }
    }
}
