using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Tunables for pyramid shortcut crashes (data, not magic numbers). Seven 10 m drops land near 55 % total; one drop never exceeds the cap.</summary>
    public sealed class PyramidCrashTuning
    {
        /// <summary>Vertical landing speed (m/s) below which a drop is free (a 10 m fall is ~14 m/s, a 5 m fall ~10 m/s).</summary>
        public float SafeSpeed = 6f;
        /// <summary>Landing speed (m/s) that costs <see cref="LossAtRef"/>.</summary>
        public float RefSpeed = 14f;
        /// <summary>Integrity points (percent) lost at the reference landing speed.</summary>
        public float LossAtRef = 8f;
        /// <summary>Extra share of the loss per m/s of sideways speed at touchdown (a flat belly flop hurts a bit more than a clean wheels-first drop).</summary>
        public float LateralBonusPerMps = 0.01f;
        /// <summary>One landing never costs more than this (percent): the crate can never be one-shot.</summary>
        public float MaxLossPerLanding = 15f;
        /// <summary>After a landing is charged, further landings for this long (s) are ignored: a bounce is one landing.</summary>
        public float CooldownSeconds = 1.5f;
        /// <summary>Minimum fall (m) that counts as a drop at all (steps and kerbs never qualify).</summary>
        public float MinDropHeight = 2.5f;
        /// <summary>Landing speed (m/s) at which unseated riders/players ragdoll.</summary>
        public float RagdollSpeed = 9f;
        /// <summary>Impact speed (m/s) at which the parapet blocks burst instead of holding.</summary>
        public float ParapetBurstSpeed = 5f;

        public static readonly PyramidCrashTuning Default = new PyramidCrashTuning();
    }

    /// <summary>Pure rules for crashing off a pyramid terrace. Host decides; clients mirror.</summary>
    public static class PyramidCrashRules
    {
        /// <summary>Speed (m/s) after falling <paramref name="drop"/> metres from rest.</summary>
        public static float FallSpeed(float drop) => Mathf.Sqrt(2f * 9.81f * Mathf.Max(0f, drop));

        /// <summary>Integrity points lost for one landing.</summary>
        public static float LandingLoss(float dropHeight, float verticalSpeed, float lateralSpeed, PyramidCrashTuning t)
        {
            if (!(dropHeight >= t.MinDropHeight)) return 0f;
            float vn = Mathf.Abs(verticalSpeed);
            if (float.IsNaN(vn) || float.IsNaN(lateralSpeed)) return 0f;
            float over = vn - t.SafeSpeed;
            if (!(over > 0f)) return 0f;
            float loss = t.LossAtRef * over / Mathf.Max(0.01f, t.RefSpeed - t.SafeSpeed);
            loss *= 1f + t.LateralBonusPerMps * Mathf.Abs(lateralSpeed);
            return Mathf.Min(loss, t.MaxLossPerLanding);
        }

        public static bool ShouldRagdoll(float verticalSpeed, PyramidCrashTuning t) => Mathf.Abs(verticalSpeed) >= t.RagdollSpeed;

        public static bool ParapetBursts(float impactSpeed, PyramidCrashTuning t) => impactSpeed >= t.ParapetBurstSpeed;
    }

    /// <summary>Pure per-rig landing tracker: remembers the last charged landing so bounces and rolling do not double-charge.</summary>
    public sealed class PyramidLandingGate
    {
        private float _blockedUntil = -1f;

        /// <summary>Returns the loss to charge now (0 when cooling down or harmless).</summary>
        public float Land(float now, float dropHeight, float vy, float vLateral, PyramidCrashTuning t)
        {
            if (now < _blockedUntil) return 0f;
            float loss = PyramidCrashRules.LandingLoss(dropHeight, vy, vLateral, t);
            if (loss > 0f) _blockedUntil = now + t.CooldownSeconds;
            return loss;
        }
    }
}
