using UnityEngine;

namespace FragileCargo.VehiclePhysics
{
    /// <summary>
    /// All tunables for a raycast-suspension vehicle. Data-driven: gameplay code never hard-codes these.
    /// Units: kg, m, N, N/m, N*s/m, degrees. Create via Assets > Create > Fragile Cargo > Vehicle Config.
    /// </summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Vehicle Config", fileName = "VehicleConfig")]
    public sealed class VehicleConfig : ScriptableObject
    {
        [Header("Body")]
        [Min(1f)] public float Mass = 1500f;
        [Tooltip("Centre of mass relative to the body origin. Lower = more stable.")]
        public Vector3 CenterOfMassOffset = new Vector3(0f, -0.42f, 0f);
        [Tooltip("Multiplies the auto-computed inertia tensor (pitch, yaw, roll). >1 makes the body less twitchy.")]
        public Vector3 InertiaMultiplier = new Vector3(1.5f, 1.2f, 2.5f);
        [Min(0f)] public float AngularDamping = 0.3f;
        [Min(0.1f)] public float MaxAngularVelocity = 10f;
        [Tooltip("Aero drag coefficient: force = -c * |v| * v.")]
        [Min(0f)] public float DragCoefficient = 0.45f;

        [Header("Wheels & suspension (per wheel)")]
        [Min(0.05f)] public float WheelRadius = 0.41f;
        [Tooltip("Natural spring length (m) from the mount point to the wheel centre.")]
        [Min(0.05f)] public float SuspensionRestLength = 0.4f;
        [Tooltip("How far past rest the wheel can droop to find the ground (m).")]
        [Min(0.01f)] public float SuspensionTravel = 0.3f;
        [Min(1f)] public float SpringStiffness = 36000f;
        [Min(0f)] public float SpringDamping = 4200f;
        [Min(0f)] public float BumpStopLength = 0.06f;
        [Min(0f)] public float BumpStopStiffnessMultiplier = 4f;
        [Tooltip("Anti-roll bar stiffness (N per metre of left/right compression difference), per axle.")]
        [Min(0f)] public float AntiRollStiffness = 14000f;

        [Header("Drive")]
        [Tooltip("Total forward force at the wheels with full throttle and zero speed.")]
        [Min(0f)] public float MaxDriveForce = 15000f;
        [Min(1f)] public float TopSpeed = 30f;
        [Min(1f)] public float ReverseTopSpeed = 8f;
        [Tooltip("Speed-curve torque (SergeyMakeev/ArcadeCarPhysics, MIT): fraction of TopSpeed up to which drive force stays at full strength before tapering to zero at TopSpeed. 0 = old quadratic fade from standstill.")]
        [Range(0f, 0.95f)] public float TorquePlateau = 0f;
        [Min(0f)] public float BrakeForce = 13500f;
        [Min(0f)] public float HandbrakeForce = 8500f;
        [Range(0f, 0.2f)] public float RollingResistance = 0.015f;

        [Header("Steering")]
        [Range(1f, 60f)] public float SteerAngleLowSpeed = 32f;
        [Range(1f, 60f)] public float SteerAngleHighSpeed = 4f;
        [Min(1f)] public float SteerHighSpeedReference = 24f;
        [Tooltip("Degrees per second the wheels turn toward the target angle.")]
        [Min(1f)] public float SteerRate = 180f;
        [Tooltip("Steering lock is capped so the turn never asks for more sideways acceleration (m/s^2) than the tyres hold: full lock at speed would otherwise spin or roll the rig, and a keyboard is always at full lock. 0 = no cap.")]
        [Min(0f)] public float MaxLateralAccel = 8f;

        [Header("Stability (arcade assists; ideas from adrenak/Tork, MIT, re-written)")]
        [Tooltip("Aerodynamic-style downforce: N per (m/s)^2 pressing the body onto the road. More grip and a lower tipping risk at speed.")]
        [Min(0f)] public float Downforce = 14f;
        [Tooltip("Restoring torque (N*m per unit of sin(roll angle)) that keeps the body from rolling over in hard turns. 0 = off. Only a big impact or a jump should flip the car.")]
        [Min(0f)] public float RollAssistTorque = 14000f;
        [Tooltip("Damping (N*m*s/rad) of the roll rate while the roll assist is on.")]
        [Min(0f)] public float RollAssistDamping = 3500f;
        [Tooltip("Torque (N*m per unit of tilt) that levels the body in the air so jumps land on the wheels. 0 = off.")]
        [Min(0f)] public float AirLevelTorque = 2500f;

        [Tooltip("Cap on one wheel's suspension force in multiples of its static share of the weight: hard landings and crashes cannot launch the car with a spring/damper spike.")]
        [Min(1f)] public float MaxWheelLoadG = 12f;

        [Header("Arcade handling (GTA-like preset; see ApplyArcadePreset)")]
        [Tooltip("Every wheel drives (the bus climbs like a 4x4). Overrides the per-wheel Driven flag when true and MaxDriveForce > 0.")]
        public bool AllWheelDrive = true;
        [Tooltip("Extra drive force fraction per unit of sin(slope) when driving uphill (1 = +100% at 90 deg). Speed-curve torque stays flat-ish; this is the 'slope assist'.")]
        [Min(0f)] public float SlopeDriveBoost = 1.2f;
        [Tooltip("Extra load (x weight) pressing each grounded wheel into the road along the surface normal: more grip, sticks to ramps and crests. 0 = off.")]
        [Min(0f)] public float GroundStick = 0.35f;
        [Tooltip("Extra gravity (x g) while fully airborne, so jumps are short and landings plant. 0 = off.")]
        [Min(0f)] public float AirGravityExtra = 0.8f;
        [Tooltip("While no wheel touches ground the horizontal speed bleeds off at this rate (1/s), so ramps and kickers cannot carry the car across a gap. 0 = off.")]
        [Min(0f)] public float AirHorizontalDrag = 0f;
        [Tooltip("Tyre grip fraction kept at a slip angle of 35 deg and beyond (1 = no fall-off). Grip builds to full at 10 deg then slides predictably.")]
        [Range(0.3f, 1f)] public float SlideGripFloor = 0.7f;
        [Tooltip("Pitch/roll angular velocity damping (1/s) while any wheel touches the road: stops post-crash tumbling and wobble. Yaw is left free for drifting.")]
        [Min(0f)] public float TumbleDamping = 3f;
        [Tooltip("Sloped bumper wedges (front and rear) and a frictionless chassis so lips, logs, plank ends and terrain edges lift the body instead of catching it. Height (m above ground) of the high end; 0 = off.")]
        [Min(0f)] public float SkidPlateHeight = 0.8f;
        [Tooltip("Height (m above the real, settled ground) of the wedge's low tip. Lips lower than this pass UNDER the bumper (the wheels climb them) instead of hitting a vertical face; taller ones meet the slope.")]
        [Range(0.05f, 0.6f)] public float SkidTipClearance = 0.42f;
        [Tooltip("Bumper wedge ends, metres ahead of / behind the body centre (low end), and horizontal run of the slope.")]
        public float SkidFrontZ = 3.75f, SkidRearZ = -4.15f, SkidRun = 1.15f;
        [Tooltip("Step assist: probes ahead of the bumper find a low step (kerb, log, plank end, terrain lip) up to this height (m) with clear air above it and lift that end of the car over it. 0 = off.")]
        [Min(0f)] public float StepAssistHeight = 0.65f;
        [Tooltip("Lift (m/s^2 of the car's weight share, applied at the bumper) while a climbable step is in front.")]
        [Min(0f)] public float StepAssistAccel = 30f;
        [Tooltip("Seconds upside-down or on its side (up.y below 0.35) before the car rights itself. 0 = never.")]
        [Min(0f)] public float AutoRightSeconds = 0.6f;
        [Tooltip("Seconds with throttle held yet below StuckSpeed before the car hops free (up and away from whatever holds it). 0 = never.")]
        [Min(0f)] public float AutoUnstickSeconds = 0f; // off: the bus hopping by itself read as broken physics
        [Min(0f)] public float StuckSpeed = 1f;
        [Tooltip("When pinned against a wall by the throttle, the recovery hop pushes this fast (m/s) away from the contact normal instead of into it.")]
        [Min(0f)] public float UnstickAwaySpeed = 4f;
        [Tooltip("Upward speed (m/s) of the stuck-hop on a low lip. About v^2/2g of lift: keep it below a tall step so walls still need a ramp.")]
        [Min(0f)] public float UnstickHopUp = 6.5f;
        [Tooltip("Step assist is skipped above this forward speed (m/s) or while already rising, so ramps and kickers do not get a free launch. 0 = always.")]
        [Min(0f)] public float StepAssistMaxSpeed = 0f;
        [Tooltip("Physics ticks of throttle held into a wall at near-zero speed before the car backs off (0 = off).")]
        [Min(0)] public int BlockedTicks = 0; // off: the bus reversing itself overrode the driver
        [Tooltip("Metres the car must travel within BlockedTicks (throttle held) to count as not blocked.")]
        [Min(0.05f)] public float BlockedProgress = 0.3f;
        [Tooltip("Ticks of gentle reverse (or forward) the blocked state applies so steering can carry the car away.")]
        [Min(1)] public int BackoffTicks = 75;
        [Tooltip("Rigidbody.maxDepenetrationVelocity: caps how violently overlapping colliders are pushed apart after an impact (m/s).")]
        [Min(0.5f)] public float MaxDepenetrationVelocity = 4f;

        [Header("Tyres")]
        [Tooltip("Friction coefficient (mu) of steered wheels.")]
        [Min(0.1f)] public float FrontGrip = 1.1f;
        [Tooltip("Friction coefficient (mu) of non-steered wheels.")]
        [Min(0.1f)] public float RearGrip = 1.0f;
        [Tooltip("Fraction of lateral slip cancelled per physics step. Too high chatters; too low feels like ice.")]
        [Range(0.05f, 1f)] public float LateralResponse = 0.6f;
        [Tooltip("Rear grip multiplier while the handbrake is held (drift).")]
        [Range(0.1f, 1f)] public float HandbrakeGripMultiplier = 0.45f;
        [Tooltip("0 = traction forces applied at the road (body squats/dives hard); 1 = at centre-of-mass height (stable, less lean).")]
        [Range(0f, 1f)] public float TractionPointBlend = 0.7f;

        /// <summary>The default GTA-like feel: strong all-wheel torque with slope assist, sticky, forgiving, hard to get stuck, drifty on the handbrake.</summary>
        public void ApplyArcadePreset()
        {
            Mass = 2200f; MaxDriveForce = 15000f; TopSpeed = 30f; ReverseTopSpeed = 12f; BrakeForce = 26000f;
            SuspensionTravel = 0.3f; AllWheelDrive = true; SlopeDriveBoost = 1.2f; GroundStick = 0.35f; AirGravityExtra = 0.8f;
            SlideGripFloor = 0.7f; TumbleDamping = 3f; SkidPlateHeight = 0.8f; StepAssistHeight = 0.65f; StepAssistAccel = 30f; AutoRightSeconds = 0.6f; AutoUnstickSeconds = 1.5f; StuckSpeed = 1f;
        }

        /// <summary>Sets this config to the shipped trailer (VehicleConfig_Trailer.asset): light, unpowered, unassisted, 0.375 m wheels (1.25x scale, see GreyboxVehicleBuilder.TrailerScale). For tests that build a trailer without the asset.</summary>
        public void ApplyTrailerPreset()
        {
            Mass = 577f; CenterOfMassOffset = new Vector3(0f, -0.4375f, 0f); DragCoefficient = 0.2f;
            WheelRadius = 0.375f; SuspensionRestLength = 0.4375f; SuspensionTravel = 0.1875f; SpringStiffness = 38340f; SpringDamping = 4473f; AntiRollStiffness = 11500f;
            MaxDriveForce = 0f; BrakeForce = 0f; HandbrakeForce = 0f; MaxLateralAccel = 0f; Downforce = 0f; RollAssistTorque = 0f; RollAssistDamping = 0f; AirLevelTorque = 0f;
            SteerAngleHighSpeed = 7f;
            AllWheelDrive = false; SlopeDriveBoost = 0f; GroundStick = 0f; AirGravityExtra = 0f; SlideGripFloor = 1f; TumbleDamping = 0f; SkidPlateHeight = 0f; StepAssistHeight = 0f; AutoRightSeconds = 0.6f; AutoUnstickSeconds = 0f;
        }

        /// <summary>Checks internal consistency. Used by tests and the editor bootstrap; returns false with a reason on the first problem.</summary>
        public bool Validate(int wheelCount, out string problem)
        {
            if (wheelCount < 1) { problem = "needs at least one wheel"; return false; }
            if (Mass <= 0f) { problem = "Mass must be > 0"; return false; }
            if (SuspensionRestLength <= BumpStopLength) { problem = "SuspensionRestLength must exceed BumpStopLength"; return false; }

            float sag = VehicleMath.StaticCompression(Mass, wheelCount, SpringStiffness);
            if (sag > SuspensionRestLength * 0.8f)
            {
                problem = string.Format("springs too soft: static sag {0:F3} m exceeds 80% of rest length {1:F3} m", sag, SuspensionRestLength);
                return false;
            }

            float ratio = VehicleMath.DampingRatio(Mass, wheelCount, SpringStiffness, SpringDamping);
            if (ratio < 0.2f || ratio > 1.5f)
            {
                problem = string.Format("damping ratio {0:F2} outside 0.2..1.5 (bouncy or dead)", ratio);
                return false;
            }

            if (SteerAngleHighSpeed > SteerAngleLowSpeed) { problem = "SteerAngleHighSpeed must not exceed SteerAngleLowSpeed"; return false; }
            if (TopSpeed <= 0f || MaxDriveForce < 0f) { problem = "invalid drive settings"; return false; }
            problem = null;
            return true;
        }
    }
}
