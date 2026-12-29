using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// Tunables for making crate damage readable: camera shake, red vignette, floating "-$N", and the pre-warning pulse of the cargo-value card
    /// (ScriptableObjects/Resources/DamageFeedbackConfig.asset). <see cref="Active"/> falls back to these defaults when the asset is missing.
    /// </summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Damage Feedback Config", fileName = "DamageFeedbackConfig")]
    public sealed class DamageFeedbackConfig : ScriptableObject
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _active = default;
        }

        [Header("Hit feedback")]
        [Tooltip("Integrity lost in one hit that gives full-strength shake and vignette.")]
        [Min(0.1f)] public float DamageForMaxEffect = 12f;
        [Tooltip("Shake strength (0..1) of the smallest hit; scales up to 1 at DamageForMaxEffect.")]
        [Range(0f, 1f)] public float MinShake = 0.25f;
        public float ShakeMaxOffset = 0.35f;
        public float ShakeMaxRollDegrees = 3.5f;
        public float ShakeDecayPerSecond = 4.5f;
        [Range(0f, 1f)] public float VignetteMaxAlpha = 0.55f;
        public float VignetteSeconds = 0.7f;
        public float FloatTextSeconds = 1.1f;
        [Tooltip("Pixels the floating -$N rises.")]
        public float FloatTextRise = 60f;

        [Header("Hit sound")]
        [Tooltip("Loudness (0..1) of the crate-hit thump at full damage.")]
        [Range(0f, 1f)] public float ThumpVolume = 0.9f;
        [Tooltip("Integrity lost in one hit that plays the thump at full volume.")]
        [Min(0.1f)] public float ThumpFullDamage = 12f;
        [Tooltip("Quietest thump (fraction of full) for the smallest hit.")]
        [Range(0f, 1f)] public float ThumpMinFraction = 0.4f;

        [Header("Pre-warning (about to take a hit)")]
        [Tooltip("Crate tilt from upright (degrees) at which the card starts pulsing.")]
        public float TiltWarnDegrees = 22f;
        [Tooltip("Crate vertical acceleration (m/s^2) at which the card starts pulsing.")]
        public float VerticalAccelWarn = 14f;
        [Tooltip("Tilt / accel multiples (of the warn value) that count as the maximum warning level of 1.")]
        public float FullWarnMultiple = 2f;
        public float PulseHz = 4f;

        /// <summary>Warning level 0..1: 0 below either threshold, rising to 1 at FullWarnMultiple x the threshold.</summary>
        public static float Strain(float tiltDegrees, float verticalAccel, DamageFeedbackConfig c)
        {
            float r = Mathf.Max(tiltDegrees / Mathf.Max(0.01f, c.TiltWarnDegrees), verticalAccel / Mathf.Max(0.01f, c.VerticalAccelWarn));
            if (r < 1f) return 0f;
            return Mathf.Clamp01(0.3f + 0.7f * (r - 1f) / Mathf.Max(0.01f, c.FullWarnMultiple - 1f));
        }

        private static DamageFeedbackConfig _active;

        public static DamageFeedbackConfig Active
        {
            get
            {
                if (_active == null)
                {
                    _active = Resources.Load<DamageFeedbackConfig>("DamageFeedbackConfig");
                    if (_active == null) _active = CreateInstance<DamageFeedbackConfig>();
                }
                return _active;
            }
        }
    }
}
