using UnityEngine;

namespace FragileCargo.Core.Build
{
    /// <summary>The pure rules of build strength: damage from load and impacts, how far a deck sags, which way a seesaw leans.</summary>
    public static class BuildMath
    {
        /// <summary>Damage this step from standing weight. Zero up to the limit, then ramps with how far over it is (capped at double the limit).</summary>
        public static float OverloadDamage(float loadNewtons, BuildPieceDef def, float dt)
        {
            if (def.LoadLimit <= 0f || loadNewtons <= def.LoadLimit) return 0f;
            float excess = Mathf.Min(loadNewtons / def.LoadLimit - 1f, 2f);
            return def.OverloadDamagePerSecond * excess * dt;
        }

        /// <summary>
        /// The weight (N) a piece of this length carries before it takes damage. Bridges lose strength with span: full strength up to 1.6 times the
        /// reference length, down to 45 % of it (a 28 m log bridge is a creaky thing). Everything else: the plain limit.
        /// </summary>
        public static float LimitFor(BuildPieceDef def, float length)
        {
            if (!BuildConfig.IsBridge(def.Kind) || def.Kind == BuildKind.GorgeBridge || length <= 0f) return def.LoadLimit;
            return def.LoadLimit * Mathf.Clamp(def.CostReferenceLength * 1.6f / length, 0.45f, 1f);
        }

        /// <summary>Same as <see cref="OverloadDamage(float, BuildPieceDef, float)"/> for a piece of a given length (span-weakened limit).</summary>
        public static float OverloadDamage(float loadNewtons, BuildPieceDef def, float dt, float length)
        {
            float limit = LimitFor(def, length);
            if (limit <= 0f || loadNewtons <= limit) return 0f;
            float excess = Mathf.Min(loadNewtons / limit - 1f, 2f);
            return def.OverloadDamagePerSecond * excess * dt;
        }

        /// <summary>Small up and down shake (m) of a loaded bridge: grows with how much of its limit is used, nothing below 30 %.</summary>
        public static float Wobble(float loadFraction, float timeSeconds, float phase)
        {
            float k = Mathf.Clamp01((loadFraction - 0.3f) / 0.7f);
            return k * (0.045f * Mathf.Sin(timeSeconds * 7.3f + phase) + 0.03f * Mathf.Sin(timeSeconds * 11.9f + phase * 2.1f));
        }

        /// <summary>Damage from one impact (impulse in newton-seconds): small bumps are free.</summary>
        public static float ImpactDamage(float impulse, BuildPieceDef def) => Mathf.Max(0f, impulse - def.ImpactFreeNs) * def.ImpactDamagePerNs;

        /// <summary>How far (m) the middle of a bridge dips, from the weight on it and how battered it is.</summary>
        public static float Sag(float length, float loadFraction, float hpFraction)
        {
            float load = Mathf.Clamp01(loadFraction), hurt = 1f - Mathf.Clamp01(hpFraction);
            return length * (0.012f * load + 0.035f * hurt * Mathf.Sqrt(hurt));
        }

        /// <summary>Seesaw angle (degrees, + = the +z end down) for the weight on each half. Empty = rests with the -z end down.</summary>
        public static float SeesawTarget(float loadBack, float loadFront, float maxTilt, float minLoad)
        {
            float total = loadBack + loadFront;
            if (total < minLoad) return -maxTilt;
            float front = loadFront / total;
            return Mathf.Lerp(-maxTilt, maxTilt, Mathf.Clamp01((front - 0.25f) * 2f));
        }

        public static byte QuantiseFraction(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255);

        public static float FractionOf(byte b) => b / 255f;
    }
}
