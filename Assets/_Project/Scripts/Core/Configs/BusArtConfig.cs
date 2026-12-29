using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// Minibus look and chase-camera tunables (ScriptableObjects/Resources/BusArtConfig.asset). <see cref="Active"/> loads it once and falls back to the same defaults
    /// when the asset is missing (tests, headless tools). Changing <see cref="BusScale"/> also needs <c>HitchConfig.AnchorOnTow</c> moved to match (tow ball at 3.1 m * scale behind; HitchConfig.AnchorOnTrailer.z = 2.65 * GreyboxVehicleBuilder.TrailerScale).
    /// </summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Bus Art Config", fileName = "BusArtConfig")]
    public sealed class BusArtConfig : ScriptableObject
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _active = default;
        }

        [Tooltip("Uniform scale of the minibus art and its walk-in collider shell about the ground point under the car. Wheels stay physical size; their visuals are scaled and pushed out.")]
        public float BusScale = 1.18f;
        [Tooltip("Extra size of the wheel visuals on top of BusScale (the arches are cut for this). Visual only; the physical wheel is unchanged and the visual is lifted so it still touches the ground.")]
        public float WheelBoost = 1.28f;
        [Tooltip("Chase camera: metres behind the car, and above it.")]
        public float ChaseDistance = 11.8f;
        public float ChaseHeight = 3.65f;
        [Tooltip("Chase camera sits this far to the car's right so the crate on the trailer is not hidden behind the bus (metres, scaled with the zoom arm).")]
        public float ChaseSideOffset = 1.6f;
        [Tooltip("Extra look-ahead metres at ChaseLookAheadSpeed m/s: the camera leans toward the road ahead as you speed up.")]
        public float ChaseSpeedLookAhead = 3.5f;
        public float ChaseLookAheadSpeed = 14f;
        [Tooltip("Chase camera aims this far ahead of the car (negative = back towards the trailer so the whole rig fits).")]
        public float ChaseLookAhead = -1.3f;
        public float ChaseFov = 64f;
        [Tooltip("Extra metres the camera sits back and up at ChaseLookAheadSpeed m/s, so the road ahead opens up as you speed up.")]
        public float ChaseSpeedPullBack = 3f;
        [Tooltip("In a turn the camera aims this much less far ahead (metres) and sits this much further back, so the rig and trailer stay up in the frame.")]
        public float ChaseTurnAimCut = 5f;
        public float ChaseTurnPullBack = 2f;
        [Tooltip("Turn rate (degrees per second) at which the two turn corrections are fully applied.")]
        public float ChaseTurnFullRate = 20f;
        [Tooltip("Aim point height above the car (metres). Raising it pushes the bus and trailer down into the lower third of the frame.")]
        public float ChaseAimHeight = 2.6f;
        [Header("Camera feel (visual only)")]
        [Tooltip("FOV added at FovKickSpeed m/s and above (smoothed): speed reads as the world rushing at you.")]
        public float FovKick = 9f;
        public float FovKickSpeed = 20f;
        [Tooltip("Chase camera bump shake: vertical acceleration (m/s2) above DeadZone starts it, MaxAccel is full; MaxDegrees is the peak pitch/roll jitter.")]
        public float BumpShakeDeadZone = 14f;
        public float BumpShakeMaxAccel = 70f;
        public float BumpShakeMaxDegrees = 1.1f;
        public float BumpShakeMaxOffset = 0.12f;
        [Tooltip("Cockpit: head roll degrees per m/s2 of sideways acceleration, head shift metres at full lean, bump bob metres.")]
        public float CockpitLeanRollPerAccel = 0.45f;
        public float CockpitLeanMaxRoll = 4f;
        public float CockpitLeanShift = 0.07f;
        public float CockpitBobMetres = 0.035f;
        [Header("Transitions + intro")]
        [Tooltip("Seat entry/exit camera blend (s); cockpit <-> chase uses the shorter one.")]
        public float SeatBlendSeconds = 0.85f;
        public float ModeBlendSeconds = 0.45f;
        [Tooltip("Opening camera sweep from the bus along the track to the player (s). Any move/look/key skips it.")]
        public float IntroSweepSeconds = 2.8f;
        public float IntroSettleSeconds = 1.6f;
        [Header("Mouse-wheel zoom (driving): 0 = cockpit, 1 = full chase")]
        [Tooltip("Zoom fraction per wheel notch.")]
        public float ZoomPerNotch = 0.07f;
        [Tooltip("At or below this zoom the camera is the cockpit eye; above it the camera leaves the car.")]
        public float CockpitThreshold = 0.03f;
        [Tooltip("Camera arm just outside the cockpit threshold (metres behind / above the car): the camera is already outside the body here.")]
        public float ChaseMinDistance = 3.0f;
        public float ChaseMinHeight = 1.9f;
        public float ChaseMinLookAhead = 1.1f;

        private static BusArtConfig _active;

        public static BusArtConfig Active
        {
            get
            {
                if (_active == null)
                {
                    _active = Resources.Load<BusArtConfig>("BusArtConfig");
                    if (_active == null) _active = CreateInstance<BusArtConfig>();
                }
                return _active;
            }
        }
    }
}
