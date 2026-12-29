using UnityEngine;

namespace FragileCargo.Core.Slapstick
{
    /// <summary>
    /// Engine-free maths for the two Amazon road jobs that give riders 2-4 something to do between the set pieces:
    /// CLEARING a fallen-branch pile that blocks most of the road (hold the key on foot beside it; more hands are faster, the driver can always swerve through the free lane), and
    /// reading a MUD WALLOW as deep enough to bog the bus (the crew's shove then digs it out, see <see cref="PushRules.SandRelief"/>). Feel/force NOT human-verified.
    /// </summary>
    public static class BranchRules
    {
        /// <summary>Progress per second (1 = cleared) with <paramref name="holders"/> riders working: the first does 1/secondsOne, each extra adds <paramref name="extraShare"/> of that (diminishing, capped at four hands).</summary>
        public static float Rate(int holders, float secondsOne, float extraShare)
        {
            if (holders <= 0 || secondsOne <= 0f) return 0f;
            return (1f + Mathf.Max(0f, extraShare) * (Mathf.Min(holders, 4) - 1)) / secondsOne;
        }

        public static float Advance(float progress, int holders, float dt, float secondsOne, float extraShare) =>
            Mathf.Clamp01(progress + Rate(holders, secondsOne, extraShare) * dt);

        /// <summary>Seconds still needed with this many hands (for tests and hints).</summary>
        public static float SecondsLeft(float progress, int holders, float secondsOne, float extraShare)
        {
            float r = Rate(holders, secondsOne, extraShare);
            return r <= 0f ? float.PositiveInfinity : (1f - Mathf.Clamp01(progress)) / r;
        }

        /// <summary>Visual scale of the pile while it is being cleared: shrinks to nothing, never below a stub until done.</summary>
        public static float PileScale(float progress) => progress >= 1f ? 0f : Mathf.Lerp(1f, 0.18f, Mathf.Clamp01(progress));

        /// <summary>Clear lane (m) left beside a pile of <paramref name="pileWidth"/> on a road <paramref name="roadWidth"/> wide.</summary>
        public static float FreeLane(float roadWidth, float pileWidth) => Mathf.Max(0f, roadWidth - pileWidth);

        /// <summary>True when a rig of <paramref name="rigWidth"/> plus <paramref name="margin"/> fits the lane: the pile is then never a lock for a lone driver.</summary>
        public static bool SoloPassable(float roadWidth, float pileWidth, float rigWidth, float margin) => FreeLane(roadWidth, pileWidth) >= rigWidth + margin;

        /// <summary>Pile geometry on the road (metres): lateral centre (+ right) of a pile that hugs one verge, so the free lane is the other side.</summary>
        public static float PileCentreLat(float roadHalfWidth, float pileWidth, float side) => Mathf.Sign(side == 0f ? 1f : side) * (roadHalfWidth - pileWidth * 0.5f);
    }

    public static class MudRules
    {
        /// <summary>A SurfaceGripZone with at least this much extra rolling resistance is a bog (road mud 0.1 and the slick hill 0.2 are not; the tow sink 0.23, the mud bog 0.3 and the ford 0.55 are).</summary>
        public const float BogRoll = 0.22f, DeepSoftness = 0.95f;

        /// <summary>Softness value (0..1) a mud wallow reports to the bog timer: deep when its extra rolling resistance reaches <paramref name="minRoll"/>, else 0 (road mud is not a bog).</summary>
        public static float BogSoftness(float extraRollingResistance, float minRoll, float deep) => extraRollingResistance >= minRoll ? Mathf.Clamp01(deep) : 0f;

        public static float BogSoftness(float extraRollingResistance) => BogSoftness(extraRollingResistance, BogRoll, DeepSoftness);

        /// <summary>Relief applied to a mud wallow's drag/grip: the better of a fitted mount (chains, mud kit) and the crew's shove.</summary>
        public static float Relief(float mount, float pushSandRelief) => Mathf.Clamp01(Mathf.Max(mount, pushSandRelief));
    }
}
