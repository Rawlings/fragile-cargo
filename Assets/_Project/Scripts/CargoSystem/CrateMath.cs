using UnityEngine;

namespace FragileCargo.CargoSystem
{
    /// <summary>Pure damage math so it can be unit-tested without physics.</summary>
    public static class CrateMath
    {
        /// <summary>Integrity lost for an impact; zero at or below the threshold, linear above it. Non-finite impulses count as zero.</summary>
        public static float Damage(float impulse, float threshold, float damagePerImpulse)
        {
            if (float.IsNaN(impulse) || float.IsInfinity(impulse)) return 0f;
            return Mathf.Max(0f, impulse - threshold) * damagePerImpulse;
        }
    }
}
