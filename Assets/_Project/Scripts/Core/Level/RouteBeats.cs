using FragileCargo.Core.Build;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Pure layout and rules for the two tool-driven route beats: the TOW PULL-OUT (a bus-sized mud sink with sturdy trees on the far side: a Tow Line or the winch hauls you out)
    /// and the ZIP DROP (a bonus cache on a stilt platform, reachable by a zipline from the roof of the bus parked on a log-and-earth mound). All metres are
    /// zone-local (fwd along the track, lat across it, + is right, <see cref="ZipSide"/> flips the zip beat to the left verge). Both beats are optional: the sink has a firm lane beside it,
    /// the cache is a bonus. No fail state. The editor builders and the loot placer both read these numbers, and RouteBeatsTests proves the ropes are legal.
    /// </summary>
    public static class RouteBeats
    {
        public const string TowName = "Tow pull-out", ZipName = "Zip drop";

        // ---- tow pull-out
        public const float SinkStart = 16f, SinkLength = 11f, SinkLatA = -5.6f, SinkLatB = 3.0f;
        /// <summary>Grip multiplier and extra rolling resistance in the sink (mud is 0.7 / 0.18): a bus at crawl speed stalls, a run-up skims it.</summary>
        public const float SinkGrip = 0.35f, SinkRoll = 0.45f;
        /// <summary>The trees stand this far beyond the sink end, at +-<see cref="TreeLat"/>.</summary>
        public const float TreeFwd = 5f, TreeLat = 6.2f, TreeHeight = 4.4f, TreeRadius = 0.55f;
        /// <summary>Rope laid by the mouth of the beat so the Tow Line is always affordable.</summary>
        public const int TowRopeCount = 3;

        // ---- zip drop
        public const float ZipSide = -1f, MoundLat = 8.6f, MoundWidth = 5.4f, RampStart = 8f, RampEnd = 26f, MoundTop = 3.2f, PlateauEnd = 32f;
        public const float PlatformFwd = 51f, PlatformSize = 5.6f, DeckHeight = 2.0f, PostHeight = 1.8f, BusRoof = 2.5f;
        public const int ZipRopeCount = 6;

        /// <summary>Distance along the beat from which its one-line prompt shows, and the radius around the hint point (m).</summary>
        public const float HintRadius = 26f, HintHysteresis = 4f;

        /// <summary>World-independent (x = fwd, y = height above local ground, z = lat) of the rope ends: the bus roof on the mound top, and the platform post top.</summary>
        public static Vector3 ZipHighEnd => new Vector3(PlateauEnd - 1f, MoundTop + BusRoof, MoundLat);

        public static Vector3 ZipLowEnd => new Vector3(PlatformFwd, DeckHeight + PostHeight, MoundLat);

        public static float ZipSpan => (ZipHighEnd - ZipLowEnd).magnitude;

        /// <summary>Verdict for the zipline the prompt tells you to build (None = legal).</summary>
        public static RopeVerdict ZipVerdict => RopeMath.CheckSpan(RopeKind.Zipline, ZipHighEnd, ZipLowEnd);

        /// <summary>Rope needed for that zipline.</summary>
        public static int ZipCost => RopeMath.Cost(RopeKind.Zipline, ZipSpan);

        /// <summary>Worst case tow: a bus stalled at the start of the sink to the nearest tree beyond the far end.</summary>
        public static float TowSpanWorst => new Vector2(SinkLength + TreeFwd, TreeLat - Mathf.Min(0f, SinkLatA + 2f)).magnitude;

        public static RopeVerdict TowVerdict => RopeMath.CheckSpan(RopeKind.TowLine, new Vector3(0f, 1f, 0f), new Vector3(TowSpanWorst, 1.5f, 0f));

        /// <summary>Track arc range (m from base camp) of the sink; TrackArt paints it dark and the terrain splat turns WetMud.</summary>
        public static float SinkArcA => ChallengeZones.Get(TowName).S + SinkStart;

        public static float SinkArcB => SinkArcA + SinkLength;

        /// <summary>0..1 sink mask along the track: 1 inside the sink, 1.5 m soft ends.</summary>
        public static float SinkMask(float arc)
        {
            float a = SinkArcA, b = SinkArcB;
            return Mathf.Clamp01(Mathf.Min(arc - a + 1.5f, b + 1.5f - arc) / 1.5f);
        }

        /// <summary>Prompt latch: on inside <see cref="HintRadius"/>, off only beyond radius + <see cref="HintHysteresis"/> (no flicker at the edge).</summary>
        public static bool HintActive(float distance, bool wasActive) => distance < (wasActive ? HintRadius + HintHysteresis : HintRadius);

        /// <summary>True when a point (fwd, lat) lies inside the soft sink; the firm lane is everything with lat above <see cref="SinkLatB"/>.</summary>
        public static bool InSink(float fwd, float lat) => fwd >= SinkStart && fwd <= SinkStart + SinkLength && lat >= SinkLatA && lat <= SinkLatB;
    }
}
