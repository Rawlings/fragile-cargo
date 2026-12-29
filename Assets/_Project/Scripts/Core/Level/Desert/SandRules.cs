using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Soft-sand maths (pure, deterministic). Owner decision 2026-12-13: deep sand SEVERELY slows the bus; it never sinks or fails the run.
    /// softness 0 = firm (crest, crust, packed track), 1 = deep sand. Output feeds the same two numbers as <c>SurfaceGripConfig</c>
    /// (tyre grip multiplier, extra rolling resistance). All values are DRAFT and unverified in a drive; tune in play, not here.
    /// </summary>
    public static class SandRules
    {
        /// <summary>Grip multiplier on deep sand (1 = road).</summary>
        public const float DeepGrip = 0.35f;
        /// <summary>Constant extra rolling resistance on deep sand (x wheel load; 0.18 is mud). Below the bus's drive force per weight, so a stopped bus can always pull away (no soft-lock).</summary>
        public const float DeepRollingResistance = 0.14f;
        /// <summary>Speed-proportional extra resistance on deep sand (x wheel load per m/s). The bus has constant drive force, so a constant drag alone is a knife edge (creep or stop); this makes a loaded bus + trailer settle at a walking pace (see the measured table in Docs/design/LEVEL_DESERT.md).</summary>
        public const float DeepViscousDrag = 0.09f;
        /// <summary>Share of the mud relief of tyre chains / mud kit that also applies on sand (chains help on sand a bit less than on mud).</summary>
        public const float MountReliefShare = 1f;
        /// <summary>Board cover (0..1) that fully cancels softness.</summary>
        public const float BoardFullCover = 1f;

        /// <summary>Softness left after boards/mats cover part of the patch.</summary>
        public static float EffectiveSoftness(float softness, float boardCover)
        {
            return Mathf.Clamp01(softness) * (1f - Mathf.Clamp01(boardCover / BoardFullCover));
        }

        public static float GripMultiplier(float effectiveSoftness)
        {
            return Mathf.Lerp(1f, DeepGrip, Mathf.Clamp01(effectiveSoftness));
        }

        public static float ExtraRollingResistance(float effectiveSoftness)
        {
            return Mathf.Lerp(0f, DeepRollingResistance, Mathf.Clamp01(effectiveSoftness));
        }

        /// <summary>Total extra resistance coefficient (x wheel load) at wheel speed <paramref name="speed"/> m/s: constant part + viscous part.</summary>
        public static float RollingResistanceAt(float effectiveSoftness, float speed)
        {
            float soft = Mathf.Clamp01(effectiveSoftness);
            return soft * (DeepRollingResistance + DeepViscousDrag * Mathf.Abs(speed));
        }
    }
}
