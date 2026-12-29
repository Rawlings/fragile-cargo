using UnityEngine;

namespace FragileCargo.Core.Slapstick
{
    /// <summary>
    /// Pure rules of the CRUMBLING CAUSEWAY (lane BEAT3, D-beat3): the road up the crater rim is paved with three huge stone slabs that have come off their footings. Each rests SAGGED to one side (alternating left / right),
    /// and a sagged slab slides everything on it toward its low edge. A slab is held LEVEL by weight on its high side: a support rider standing on its ballast plate (one rider is nearly enough), or a rig that hugs the high edge
    /// (about 40 % of the way). The effect is a slope-slide: speed change toward the low side, capped, eased out 4.2 m from the road centre line so a rig is never pushed off the road, and it costs no time. Nothing waits or blocks,
    /// nothing is a clock: the slabs sag back by themselves a few seconds after the ballast leaves (heavy stone), so a rider on foot must be in place when the rig arrives. Tested in Tools/fast.py.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure maths, no state.")]
    public static class CausewayRules
    {
        public const int Slabs = 3;

        /// <summary>Plain-data tunables (so the rules run in the engine-free fast loop). <see cref="SlapstickConfig"/> exposes the same numbers for the designer.</summary>
        public struct Tune
        {
            public float Length, Slab0, Slab1, Slab2, SlabLen, SlabHalf, MaxTiltDeg, SagRate, LevelRate, BallastFull, RigLeanMax, RigLeanRef;
            public float Accel, LatCap, MaxLow, LowFade, EdgeFade, PlateLat, RiderMin, RiderDv, RiderUp, SlipCooldown, MinMass;

            public static Tune Default => new Tune
            {
                Length = 94f, Slab0 = 8f, Slab1 = 36f, Slab2 = 64f, SlabLen = 22f, SlabHalf = 4.5f, MaxTiltDeg = 4f, SagRate = 0.22f, LevelRate = 0.7f, BallastFull = 90f, RigLeanMax = 0.4f, RigLeanRef = 3.5f,
                Accel = 2f, LatCap = 3.2f, MaxLow = 4.2f, LowFade = 2.2f, EdgeFade = 2f, PlateLat = 3.4f, RiderMin = 0.5f, RiderDv = 3.2f, RiderUp = 2.6f, SlipCooldown = 5f, MinMass = 400f,
            };

            public float SlabStart(int i) => i == 0 ? Slab0 : i == 1 ? Slab1 : Slab2;
            public float SlabCentre(int i) => SlabStart(i) + 0.5f * SlabLen;

            public static Tune From(SlapstickConfig c) => new Tune
            {
                Length = c.CwLength, Slab0 = c.CwSlab0, Slab1 = c.CwSlab1, Slab2 = c.CwSlab2, SlabLen = c.CwSlabLen, SlabHalf = c.CwSlabHalf, MaxTiltDeg = c.CwMaxTiltDeg, SagRate = c.CwSagRate, LevelRate = c.CwLevelRate,
                BallastFull = c.CwBallastFull, RigLeanMax = c.CwRigLeanMax, RigLeanRef = c.CwRigLeanRef, Accel = c.CwAccel, LatCap = c.CwLatCap, MaxLow = c.CwMaxLow, LowFade = c.CwLowFade, EdgeFade = c.CwEdgeFade,
                PlateLat = c.CwPlateLat, RiderMin = c.CwRiderMin, RiderDv = c.CwRiderDv, RiderUp = c.CwRiderUp, SlipCooldown = c.CwSlipCooldown, MinMass = c.WaitMinMass,
            };
        }

        public static float Sm(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

        /// <summary>Which side slab i sags to: -1 = the left (toward the crater edge), +1 = the right. Alternates, so the road weaves.</summary>
        public static int Bias(int i) => (i & 1) == 0 ? -1 : 1;

        /// <summary>Slab index whose span contains route position s, or -1.</summary>
        public static int SlabAt(float s, Tune c)
        {
            for (int i = 0; i < Slabs; i++) if (s >= c.SlabStart(i) && s <= c.SlabStart(i) + c.SlabLen) return i;
            return -1;
        }

        /// <summary>0 off the slab, 1 inside it, fading over EdgeFade at both ends.</summary>
        public static float SlabWeight(float s, int i, Tune c)
        {
            float a = c.SlabStart(i), b = a + c.SlabLen, f = Mathf.Max(0.01f, c.EdgeFade);
            return Sm((s - a + 0.5f * f) / f) * Sm((b + 0.5f * f - s) / f);
        }

        /// <summary>Counterweight 0..1 on slab i: ballast mass on its plate over BallastFull, plus the rig's lean toward the high side (<paramref name="rigLean"/> 0..1 from <see cref="RigLean"/>). 1 = fully level.</summary>
        public static float Level(float plateMass, float rigLean, Tune c) => Mathf.Clamp01(Mathf.Max(0f, plateMass) / Mathf.Max(1f, c.BallastFull) + Mathf.Clamp01(rigLean) * c.RigLeanMax);

        /// <summary>How much a body at lateral offset l (m, + = right of the road centre) counterweights slab with sag side <paramref name="bias"/>: 0 on the low half, 1 once it is RigLeanRef toward the high edge.</summary>
        public static float RigLean(float lateral, int bias, Tune c) => Sm(-lateral * bias / Mathf.Max(0.01f, c.RigLeanRef));

        /// <summary>Move a slab's sag (1 = fully sagged, 0 = level) toward 1 - level: it sags slowly (heavy stone) and rights itself faster.</summary>
        public static void StepSag(ref float sag, float level, float dt, Tune c)
        {
            float target = 1f - Mathf.Clamp01(level);
            sag = Mathf.MoveTowards(sag, target, (target > sag ? c.SagRate : c.LevelRate) * dt);
        }

        /// <summary>Roll (degrees about the route axis, Unity Z) of a slab with this sag; the slab rolls about its centre line (visual only; kept small so wheels never visibly sink more than ~0.35 m at the high edge).</summary>
        public static float RollDeg(float sag, int bias, Tune c) => -bias * Mathf.Clamp01(sag) * c.MaxTiltDeg;

        /// <summary>Room left toward the low side: 1 until the body is MaxLow - LowFade m from the road centre toward the low edge, 0 at MaxLow. A rig is never pushed off the road.</summary>
        public static float LowRoom(float lateral, int bias, Tune c)
        {
            float d = lateral * bias;
            return d <= 0f ? 1f : 1f - Sm((d - (c.MaxLow - c.LowFade)) / Mathf.Max(0.01f, c.LowFade));
        }

        /// <summary>Speed change (m/s) toward the low side this tick: Accel x sag x dt, never past LatCap x sag. <paramref name="vAlongLow"/> = current speed toward the low edge. Zero on a level slab.</summary>
        public static float PushDv(float vAlongLow, float sag, float weight, float room, float dt, Tune c)
        {
            float w = Mathf.Clamp01(sag) * Mathf.Clamp01(weight) * Mathf.Clamp01(room);
            if (w <= 0.001f) return 0f;
            return Mathf.Clamp(c.LatCap * w - vAlongLow, 0f, c.Accel * w * dt);
        }

        /// <summary>True when a rider on foot standing on a slab with this sag slips toward the low edge (a rider on the ballast plate never does).</summary>
        public static bool RiderSlips(float sag, Tune c) => sag >= c.RiderMin;

        /// <summary>Worst distance (m) toward the low edge a rig that never steers is carried crossing the whole zone at <paramref name="speed"/> with every slab fully sagged. The solo bound.</summary>
        public static float WorstSoloLateral(float speed, Tune c, float dt = 0.02f)
        {
            float worst = 0f, s = -4f, v = 0f, lat = 0f; int guard = 0;
            while (s < c.Length + 4f && guard++ < 200000)
            {
                int i = SlabAt(s, c); float push = 0f;
                if (i >= 0)
                {
                    int b = Bias(i);
                    float room = LowRoom(lat, b, c);
                    float vLow = v * b;   // v is signed along +right
                    push = PushDv(vLow, 1f, SlabWeight(s, i, c), room, dt, c); v += push * b;
                }

                if (push <= 0f) v = Mathf.MoveTowards(v, 0f, 3f * dt);   // tyre grip drains lateral speed (3 m/s^2) once the slide stops
                lat += v * dt; s += Mathf.Max(speed, 0.5f) * dt;
                worst = Mathf.Max(worst, Mathf.Abs(lat));
            }

            return worst;
        }
    }
}
