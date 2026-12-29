using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// The desert's open-ground build-to-cross beats (owner 2026-12-14: the desert is open sand, so there are no bridge crossings; the build kit solves terrain, not gaps):
    /// drift zones where the road itself dissolves into deep soft sand (boards, chains, a long firm detour), a steep dune wall across the route (run-up, boards or winch)
    /// and a rock ledge in the canyon (a ramp of planks/logs). Pure shape functions of the arc along the track; the arcs themselves are placed by
    /// <see cref="DesertLayout"/> from control points. Baked into the route elevation (<see cref="DesertLayout.TrackElev"/>) and read by <see cref="DesertSoftness"/>.
    /// </summary>
    public static class DesertBeats
    {
        public const float DriftSoft = 0.95f;        // softness on the road inside a drift zone
        public const float DriftFade = 30f;          // metres along the route over which a drift zone fades in and out
        public const float DriftHalfWidth = 24f;     // the drift spans the road and this far to each side, then eases out over DriftSide
        public const float DriftSide = 22f;

        // WallHeight 0 = no dune-hill beat (measured: a loaded rig on a 6 m soft hill stalls, grade + sand beat the drive force)
        public const float WallHeight = 0f, WallRun = 40f, WallTop = 18f, WallBack = 60f;
        public const float LedgeHeight = 2.4f, LedgeRun = 3f, LedgeTop = 70f, LedgeBack = 40f;  // canyon ledge: a 2.6 m step the bus cannot climb without a ramp

        /// <summary>Height (m) the dune wall adds to the route at arc s, wall face ending (crest start) at <paramref name="wallArc"/>.</summary>
        public static float Wall(float s, float wallArc) => Bump(s - wallArc, WallHeight, WallRun, WallTop, WallBack);

        /// <summary>Height (m) the canyon ledge adds to the route at arc s, the step ending at <paramref name="ledgeArc"/>.</summary>
        public static float Ledge(float s, float ledgeArc) => Bump(s - ledgeArc, LedgeHeight, LedgeRun, LedgeTop, LedgeBack);

        /// <summary>GATEFIX: the sunken-city temple steps are a drivable ramp (a smoothstep over <see cref="TempleLedgeRun"/> m peaks at 1.5 * height / run = 0.2 m of rise per metre, under <see cref="MaxStep"/>; the 3 m canyon ledge cost 20 % crate at 10 m/s).</summary>
        public const float TempleLedgeRun = 18f;
        public const float MaxStep = 0.25f;   // largest rise (m) within any 1 m of road a rig may meet off the intended build-to-cross beats
        public static float TempleLedge(float s, float ledgeArc) => Bump(s - ledgeArc, LedgeHeight, TempleLedgeRun, LedgeTop, LedgeBack);

        private static float Bump(float u, float h, float rise, float top, float back)
        {
            if (u <= -rise) return 0f;
            if (u < 0f) return h * Mathf.SmoothStep(0f, 1f, (u + rise) / rise);
            if (u <= top) return h;
            if (u < top + back) return h * (1f - Mathf.SmoothStep(0f, 1f, (u - top) / back));
            return 0f;
        }

        public const float RippleAmp = 0.45f, RippleWave = 11f;

        /// <summary>Drift weight (0..1) on the road/near it at track sample <paramref name="idx"/>, lateral distance <paramref name="dist"/>: the strongest of all drift zones (incl. the wall face).</summary>
        public static float DriftWeight(int idx, float dist)
        {
            if (idx < 0 || dist >= DriftHalfWidth + DriftSide) return 0f;
            float w = 0f, s = DesertLayout.TrackArc[idx];
            for (int d = 0; d < DesertLayout.DriftStart.Length; d++) w = Mathf.Max(w, Drift(s, dist, DesertLayout.DriftStart[d], DesertLayout.DriftEnd[d]));
            for (int d = 0; d < DesertLayout.SaltDriftStart.Length; d++) w = Mathf.Max(w, Drift(s, dist, DesertLayout.SaltDriftStart[d], DesertLayout.SaltDriftEnd[d]));
            return w;
        }

        /// <summary>Peak softness of drift zone d: the three drift zones are deep (0.95); the dune hill (zone 3) is only 0.5 so a loaded rig keeps crawling UP its slope instead of dead-stopping (measured: at 0.95 the rig stalled at arc 2288).</summary>
        public static float ZoneSoft(int d) => d == 3 ? HillSoft : DriftSoft;
        public const float HillSoft = 0.5f;

        // D-solo-2 (2026-12-18): a lone driver has no rider to lay traction boards, so drift zone 0 (the hairpin climb that stalled solo rigs at arcs ~8550/8602) comes with a PRE-LAID board strip along its right edge.
        // The centre line stays deep sand (DesertSoftnessTests: zones 0-2 > 0.8): the strip is a lane the player has to steer onto, not a firm road. Data only: lateral band, zone, firmness.
        // D-solo-3 (2026-12-18): EVERY deep-sand zone (the 3 drift zones + the 2 Salt Pan dust drifts) carries the strip; the walk stalled at 9336, 9924, 12936 and 13304 in zones that had none.
        public const int StripZone = 0;
        public static int StripZoneCount => DesertLayout.DriftStart.Length + DesertLayout.SaltDriftStart.Length;
        public static float StripZoneStart(int z) => z < DesertLayout.DriftStart.Length ? DesertLayout.DriftStart[z] : DesertLayout.SaltDriftStart[z - DesertLayout.DriftStart.Length];
        public static float StripZoneEnd(int z) => z < DesertLayout.DriftEnd.Length ? DesertLayout.DriftEnd[z] : DesertLayout.SaltDriftEnd[z - DesertLayout.DriftEnd.Length];
        public static bool InStripZone(float s) { for (int z = 0; z < StripZoneCount; z++) if (s >= StripZoneStart(z) - StripPad && s <= StripZoneEnd(z) + StripPad) return true; return false; }
        public const float StripCentre = 4.6f, StripHalf = 1.7f, StripEdge = 0.6f, StripFirm = 0.12f, StripPad = 8f;

        /// <summary>0..1 how fully the pre-laid board strip covers world point p (track sample idx): lateral band [centre - half, centre + half] right of the road centre line, along the whole of every deep-sand zone (+ pad each end).</summary>
        public static float StripCover(Vector2 p, int idx)
        {
            if (idx <= 0 || idx >= DesertLayout.Track.Length - 1) return 0f;
            float s = DesertLayout.TrackArc[idx];
            if (!InStripZone(s)) return 0f;
            Vector2 d = (DesertLayout.Track[idx + 1] - DesertLayout.Track[idx - 1]).normalized;
            float lat = Vector2.Dot(p - DesertLayout.Track[idx], new Vector2(d.y, -d.x));
            return 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(lat - StripCentre) - StripHalf) / StripEdge);
        }

        /// <summary>Softness the drift zones give the road at track sample idx, lateral distance dist.</summary>
        public static float DriftSoftnessAt(int idx, float dist)
        {
            if (idx < 0 || dist >= DriftHalfWidth + DriftSide) return 0f;
            float soft = 0f, s = DesertLayout.TrackArc[idx];
            for (int d = 0; d < DesertLayout.DriftStart.Length; d++) soft = Mathf.Max(soft, Drift(s, dist, DesertLayout.DriftStart[d], DesertLayout.DriftEnd[d]) * ZoneSoft(d));
            for (int d = 0; d < DesertLayout.SaltDriftStart.Length; d++) soft = Mathf.Max(soft, Drift(s, dist, DesertLayout.SaltDriftStart[d], DesertLayout.SaltDriftEnd[d]) * DriftSoft);
            return soft;
        }

        /// <summary>Sand waves across the drift: long ridges (about 0.45 m high every 11 m) running across the road, so the drift reads as loose, bumpy sand.</summary>
        public static float Ripple(float x, float z)
        {
            // natural pass: phase wobbles with low-frequency waves so crests bend, split and vary in spacing and strength instead of tiling as ruler stripes (amplitude never exceeds RippleAmp)
            float warp = 2.4f * Mathf.Sin(x * 0.0137f + z * 0.0091f) + 1.5f * Mathf.Sin(z * 0.0213f - x * 0.0071f + 1.3f) + 0.7f * Mathf.Sin(x * 0.047f - z * 0.039f);
            float amp = 0.62f + 0.38f * Mathf.Sin(x * 0.0113f - z * 0.0171f + 0.4f);
            return RippleAmp * amp * Mathf.Sin((x * 0.6f + z * 0.8f) * (2f * Mathf.PI / RippleWave) + warp);
        }

        /// <summary>0..1 how strongly a drift interval [start, end] (arc metres) covers arc s at lateral distance <paramref name="dist"/> from the road centre.</summary>
        public static float Drift(float s, float dist, float start, float end)
        {
            float fade = Mathf.Min(DriftFade, (end - start) * 0.3f); // short zones (the wall face) fade over a shorter distance so they still reach full softness
            float along = Mathf.SmoothStep(0f, 1f, (s - start) / fade) * (1f - Mathf.SmoothStep(0f, 1f, (s - (end - fade)) / fade));
            float across = 1f - Mathf.SmoothStep(0f, 1f, (dist - DriftHalfWidth) / DriftSide);
            return along * across;
        }
    }
}
