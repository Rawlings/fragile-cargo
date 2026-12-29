using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>Tunables for a river barge: a box hull held up by springs at its underside and dragged along by the current. Units: metres, kg, seconds.</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Barge Config", fileName = "BargeConfig")]
    public sealed class BargeConfig : ScriptableObject
    {
        [Header("Hull")]
        public Vector3 Size = new Vector3(7f, 1f, 14f);
        [Min(100f)] public float Mass = 8000f;

        [Header("Buoyancy (spring points under the hull)")]
        [Tooltip("World height of the water surface.")]
        public float WaterLevel = 0f;
        [Tooltip("How far (m) the empty hull should sink at rest; sets the spring stiffness.")]
        [Min(0.05f)] public float RestDraft = 0.5f;
        [Tooltip("Fraction of critical damping on the heave/pitch/roll springs. ~1 settles without bobbing.")]
        [Min(0f)] public float BuoyancyDamping = 1.0f;
        [Tooltip("Spring points along each side (>=2). More points = more stable against pitch and roll.")]
        [Range(2, 6)] public int PointsPerSide = 3;

        [Header("Mooring and departure")]
        [Tooltip("While moored the barge is held at its spawn point by a critically damped spring with this natural frequency (rad/s).")]
        [Min(0.1f)] public float MooringFrequency = 2f;
        [Tooltip("Weight (N) on the deck, sustained, that counts as loaded and ready to cast off.")]
        [Min(0f)] public float CastOffLoad = 5000f;
        [Tooltip("Height (m) of the end gates above the deck; they stop the rig rolling off while the raft is afloat (0 = none).")]
        [Min(0f)] public float GateHeight = 1.3f;
        [Tooltip("The rig counts as aboard only when its car and trailer centres are within this margin (m) of the deck ends and it moves slower than CastOffMaxSpeed relative to the deck.")]
        [Min(0f)] public float AboardEndMargin = 1.5f;
        [Min(0f)] public float CastOffMaxSpeed = 2.5f;
        [Tooltip("Seconds the deck must stay loaded before the barge casts off by itself (greybox rule; a support player will do it later).")]
        [Min(0f)] public float CastOffDelay = 2f;

        [Header("Current")]
        [Tooltip("Velocity (m/s, world) of the water the barge drifts with.")]
        public Vector3 Flow = new Vector3(0f, 0f, 1.5f);
        [Tooltip("How quickly (1/s) the barge's horizontal velocity relaxes toward the flow.")]
        [Min(0f)] public float FlowFollowRate = 0.5f;
        [Tooltip("Extra angular damping so the hull does not spin forever.")]
        [Min(0f)] public float AngularDamping = 1.5f;

        [Header("River ride (follows the Amazon river centre line to the landing dock)")]
        [Tooltip("When true the current follows RiverRide (centre line, rapid, whirlpool, landing); Flow above is then unused.")]
        public bool RideEnabled = false;
        [Tooltip("Current speed (m/s) along the river centre line.")]
        [Min(0f)] public float RideSpeed = 2.5f;
        [Tooltip("How hard (1/s per metre off the centre line) the current pulls the raft back to the middle; low = drifts into the banks.")]
        [Min(0f)] public float RideCentring = 0.12f;
        [Tooltip("Current speed multiplier through the rapid.")]
        [Min(1f)] public float RapidBoost = 1.9f;
        [Tooltip("Swirl speed (m/s) at the rim of the whirlpool, rising toward its eye.")]
        [Min(0f)] public float WhirlSwirl = 3.0f;
        [Tooltip("Yaw torque (rad/s^2) the whirlpool applies at its eye.")]
        [Min(0f)] public float WhirlSpin = 0.7f;
        [Tooltip("Water-surface chop height (m) at full rapid; makes the deck pitch and the cargo slosh.")]
        [Min(0f)] public float RapidChop = 0.28f;
        [Tooltip("Natural frequency (rad/s) of the yaw spring that turns the nose back toward the south after a spin.")]
        [Min(0f)] public float YawRestore = 0.45f;
        [Header("Bumps (rocks, snags, bank)")]
        [Tooltip("Closing speed (m/s) at which hitting something solid counts as a bump (splash, shake, crate knock).")]
        [Min(0f)] public float BumpMinSpeed = 0.7f;
        [Tooltip("Crate impulse dealt per m/s of closing speed (gentle: a bump costs a few percent).")]
        [Min(0f)] public float BumpImpulsePerSpeed = 80f;
        [Tooltip("Seconds before the raft can bump again.")]
        [Min(0f)] public float BumpCooldown = 2f;
        [Tooltip("Splash intensity (0..1 scale) of a bump.")]
        [Range(0f, 1f)] public float BumpSplash = 0.8f;
        [Header("Sweep oars and jams (D-raft-7)")]
        [Tooltip("Sideways acceleration (m/s^2) one full push on an oar gives the raft.")]
        [Min(0f)] public float SteerAccel = 1.8f;
        [Tooltip("The oars stop pushing once the raft is this far (m) off the centre line.")]
        [Min(0.5f)] public float SteerReach = 3.5f;
        [Tooltip("Share of full strength a lone poler has (two or more: full).")]
        [Range(0f, 1f)] public float SteerSoloShare = 0.85f;
        [Tooltip("How fast (per second) the push builds up and dies away.")]
        [Min(0.1f)] public float SteerSlew = 4f;
        [Tooltip("A player must be within this many metres of an oar station to take it.")]
        [Min(0.5f)] public float OarReach = 1.8f;
        [Tooltip("Crate integrity lost when the raft hits a driftwood jam (braced: less).")]
        [Min(0f)] public float JamCrateLoss = 6f;

        [Tooltip("Natural frequency (rad/s) of the spring that holds the raft at the landing dock.")]
        [Min(0.1f)] public float DockFrequency = 1.6f;
    }
}
