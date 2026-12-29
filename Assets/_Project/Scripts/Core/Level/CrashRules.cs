using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Tunables for bus-crash damage to the crate ledger (data, not magic numbers in the adapter). Defaults are the tuned values.</summary>
    public sealed class CrashTuning
    {
        // Calibrated on route_seg hit logs: the bus + trailer is ~2800 kg, so a 1 m/s touch is ~2800 N s, a 6 m/s ram ~13000, a flat-out 14 m/s wall 25000-50000.
        /// <summary>Bus collision impulse (N s) below which nothing happens: kerbs, small bumps, scrapes.</summary>
        public float Threshold = 2500f;
        /// <summary>Impulse span (N s) above the threshold where loss ramps in quadratically (no cliff at the threshold).</summary>
        public float SoftRamp = 3000f;
        /// <summary>Integrity lost per N s once past the soft ramp.</summary>
        public float LossPerImpulse = 0.0025f;
        /// <summary>One hit never costs more than this much integrity (percent of a full crate): the cargo survives three of the worst.</summary>
        public float MaxLossPerHit = 30f;
        /// <summary>Gentle clips (scenery stubs, kerbs, walls brushed at low speed): at or below <see cref="LowImpactSpeed"/> one hit costs at most this much integrity (percent).</summary>
        public float LowSpeedMaxLoss = 4f;
        /// <summary>Relative speed (m/s) at or below which a contact costs nothing (a nudge: parking against a gate or a kerb). The cap ramps from 0 here to <see cref="LowSpeedMaxLoss"/> at <see cref="LowImpactSpeed"/>.</summary>
        public float FreeImpactSpeed = 2.5f;
        /// <summary>Relative speed (m/s) at which the cap equals <see cref="LowSpeedMaxLoss"/>.</summary>
        public float LowImpactSpeed = 4f;
        /// <summary>Relative speed (m/s) from which the cap is the full <see cref="MaxLossPerHit"/> again (the cap ramps linearly between the two speeds).</summary>
        public float HighImpactSpeed = 9f;

        /// <summary>Impacts within this window (s) of the first one are summed into one crash (several colliders, a pushed wall).</summary>
        public float WindowSeconds = 0.25f;
        /// <summary>After a crash is applied, further impacts for this long (s) are ignored: one crash = one hit.</summary>
        public float RefractorySeconds = 1.0f;

        public static readonly CrashTuning Default = new CrashTuning();
    }

    /// <summary>Pure rule: which contacts can hurt cargo at all. Slow touches (riders leaning on the rig, pushing a parked bus, boxes settling) never cost integrity.</summary>
    public static class ContactRules
    {
        /// <summary>Relative speed (m/s) below which a contact is a touch, not an impact.</summary>
        public const float MinImpactSpeed = 1.2f;

        public static bool CanDamage(float relativeSpeed, float impulse) => relativeSpeed >= MinImpactSpeed && impulse > 0f;
    }

    /// <summary>Pure rule: one bus collision impulse (N s) to integrity points lost.</summary>
    public static class CrashRules
    {
        /// <summary>Contacts with a kinematic (infinite-mass) hazard read far above a dynamic one of the same speed; the hazard declares a scale (data) so the ledger bills it fairly. Scale is clamped to 0..1.</summary>
        public static float Soften(float impulse, float scale) => impulse * Mathf.Clamp01(scale);

        public static float IntegrityLoss(float impulse, CrashTuning t)
        {
            float over = impulse - t.Threshold;
            if (!(over > 0f)) return 0f;
            float ramp = Mathf.Max(1f, t.SoftRamp);
            float loss = over < ramp
                ? t.LossPerImpulse * over * over / (2f * ramp)
                : t.LossPerImpulse * (ramp * 0.5f + over - ramp);
            return Mathf.Min(loss, t.MaxLossPerHit);
        }

        /// <summary>Per-hit cap (percent) for a given relative impact speed: 0 up to FreeImpactSpeed, ramping to LowSpeedMaxLoss at LowImpactSpeed, then linearly to MaxLossPerHit at HighImpactSpeed.</summary>
        public static float SpeedCap(float relativeSpeed, CrashTuning t)
        {
            if (relativeSpeed <= t.FreeImpactSpeed) return 0f;
            if (relativeSpeed < t.LowImpactSpeed)
                return Mathf.Lerp(0f, t.LowSpeedMaxLoss, (relativeSpeed - t.FreeImpactSpeed) / Mathf.Max(0.01f, t.LowImpactSpeed - t.FreeImpactSpeed));
            float span = Mathf.Max(0.01f, t.HighImpactSpeed - t.LowImpactSpeed);
            float k = Mathf.Clamp01((relativeSpeed - t.LowImpactSpeed) / span);
            return Mathf.Lerp(t.LowSpeedMaxLoss, t.MaxLossPerHit, k);
        }

        /// <summary>Walk-harness fairness check: a crate loss (percent) at a low rig speed is unfair only if it exceeds what <see cref="SpeedCap"/> allows for that speed plus rounding slack. Rig speeds at or above <paramref name="fairSpeed"/> are never flagged here.</summary>
        public static bool IsUnfairLowSpeedLoss(float loss, float rigSpeed, float fairSpeed, CrashTuning t, float slack = 1.5f) => rigSpeed < fairSpeed && loss > SpeedCap(rigSpeed, t) + slack;

        /// <summary>Impulse-based loss, capped by how fast the impact was: a low-speed clip of scenery can never cost more than LowSpeedMaxLoss; hard hits keep the full curve.</summary>
        public static float IntegrityLoss(float impulse, float relativeSpeed, CrashTuning t) => Mathf.Min(IntegrityLoss(impulse, t), SpeedCap(relativeSpeed, t));
    }

    /// <summary>Pure aggregator: sums impacts in a window, then yields one hit and goes refractory.</summary>
    public sealed class CrashWindow
    {
        private float _sum, _maxRelSpeed, _closeAt = -1f, _refractoryUntil = -1f;

        public void Add(float impulse, float now, CrashTuning t, float relativeSpeed = 0f)
        {
            if (now < _refractoryUntil) return;
            if (_closeAt < 0f) _closeAt = now + t.WindowSeconds;
            _sum += impulse;
            if (relativeSpeed > _maxRelSpeed) _maxRelSpeed = relativeSpeed;
        }

        /// <summary>Like TryClose, also returning the fastest relative impact speed (m/s) seen in the window.</summary>
        public bool TryClose(float now, CrashTuning t, out float impulse, out float relativeSpeed)
        {
            relativeSpeed = _maxRelSpeed;
            bool closed = TryClose(now, t, out impulse);
            if (closed) _maxRelSpeed = 0f;
            return closed;
        }

        /// <summary>True once the window has closed; <paramref name="impulse"/> is the summed impulse. Starts the refractory period.</summary>
        public bool TryClose(float now, CrashTuning t, out float impulse)
        {
            impulse = 0f;
            if (_closeAt < 0f || now < _closeAt) return false;
            impulse = _sum; _sum = 0f; _closeAt = -1f; _refractoryUntil = now + t.RefractorySeconds;
            return true;
        }
    }
}
