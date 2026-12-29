using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Pure geometry of the canyon stretch's authored set pieces (lane CANYON, 2026-12-15): the chasm (a pit across the road, jumped or planked), the rockfall squeeze (a narrow neck,
    /// a loose-boulder plug and a side slot whose bench holds the cascade boulders), the cliff-edge switchback drop and the crumbling ledge break with its pier. Every number here is
    /// read by <see cref="DesertHeight"/> (so the terrain has the pit / slot / drop) and by the Editor builder (so the props sit on the same frames). Frames are placed by arc along the route.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure canyon set-piece table built once from DesertLayout.")]
    public static class CanyonSetPieces
    {
        public struct Frame { public Vector2 P, D, R; public float Y, Arc; }

        // ---- authored arcs (m along the route from the named control point)
        public const float ChasmGapHalf = 2.5f;      // 5.0 m between the lip anchors (was 4.6: with the 2026-12 rig collider changes a crawling Junker bridged 4.6 m, DECISIONS 2026-12-19 drivetests); a 6.0 m plank still takes it (0.5 m bearing each end, max span 5.2 m)
        public const float ChasmEdge = 6.5f;         // the pit extends to this half-length along the road
        public const float ChasmDepth = 6.0f;
        public const float ChasmHalfWidth = 15.5f;   // across the canyon floor (the pit runs wall to wall)
        public const float EscapeLength = 34f;       // the return ramp that lets a fallen rig drive back out
        public const float SqueezeFloorHalf = 9.5f;  // narrow neck: 7 m clear beside the 12 m road (it is only the 12 m road that is drivable)
        public const float SlotLength = 62f, SlotBench = 8f, SlotRamp = 34f, SlotHalf = 5.2f;
        public const float ArchLift = 4.0f;         // natural arches stand this much higher than their base placement (road - 6 m): underside 7 m over the road, the rig's roof + a standing rider fit
        public const float DropDepth = 17f;
        public const float BridgeGapHalf = 5.9f;     // 11.8 m break with a central pier (1.5 m): two 5.15 m plank spans (the Junker bridges anything under ~4.5 m on its wheels)

        public static readonly float ChasmArc, SqueezeArc, DropArc0, DropArc1, BridgeArc;
        public static readonly int DropSide;         // +1 right of travel, -1 left: the OUTSIDE of the switchback bend
        /// <summary>Decorative side slot canyons: (arc, side). The first entry is the rockfall pocket (its bench holds the cascade boulders).</summary>
        public static readonly float[] SlotArc;
        public static readonly int[] SlotSide;

        static CanyonSetPieces()
        {
            float A(int c, float off) { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k); return DesertLayout.TrackArc[Mathf.Max(k, 0)] + off; }
            ChasmArc = A(14, 95f);
            SqueezeArc = A(15, 15f);
            DropArc0 = A(16, 55f); DropArc1 = A(16, 122f);
            BridgeArc = A(17, 90f);
            SlotArc = new[] { SqueezeArc, A(14, 30f), A(16, 12f), A(18, 25f), A(18, 100f) };
            SlotSide = new[] { -1, 1, -1, 1, -1 };
            Frame a = At(DropArc0), b = At(DropArc1);
            DropSide = Vector2.Dot(a.R, b.D - a.D) > 0f ? -1 : 1;   // route turns toward its right -> bend centre on the right -> outside is the left
        }

        /// <summary>Road elevation at route arc <paramref name="arc"/>, linearly interpolated between track samples (<see cref="At"/>.Y is a step function: up to 0.3 m off on the steep ledge, which hung the plank ends in the air).</summary>
        public static float YAt(float arc)
        {
            float[] ta = DesertLayout.TrackArc; int n = ta.Length;
            int i = 0;
            while (i < n - 2 && ta[i + 1] < arc) i++;
            float span = Mathf.Max(ta[i + 1] - ta[i], 1e-3f);
            return Mathf.Lerp(DesertLayout.TrackElev[i], DesertLayout.TrackElev[i + 1], Mathf.Clamp01((arc - ta[i]) / span));
        }

        public static Frame At(float arc)
        {
            int i = 0;
            while (i < DesertLayout.TrackArc.Length - 2 && DesertLayout.TrackArc[i] < arc) i++;
            int a = Mathf.Max(i - 3, 0), b = Mathf.Min(i + 3, DesertLayout.Track.Length - 1);
            Vector2 d = (DesertLayout.Track[b] - DesertLayout.Track[a]).normalized;
            return new Frame { P = DesertLayout.Track[i], D = d, R = new Vector2(d.y, -d.x), Y = DesertLayout.TrackElev[i], Arc = DesertLayout.TrackArc[i] };
        }

        /// <summary>Local road coordinates of (x, z) in <paramref name="f"/>: s along the route, l to the right.</summary>
        public static void Local(in Frame f, float x, float z, out float s, out float l)
        {
            float dx = x - f.P.x, dz = z - f.P.y;
            s = dx * f.D.x + dz * f.D.y; l = dx * f.R.x + dz * f.R.y;
        }

        private static Frame _chasm, _drop0, _drop1, _bridge, _squeeze; private static bool _frames;
        private static void EnsureFrames()
        {
            if (_frames) return;
            _chasm = At(ChasmArc); _drop0 = At(DropArc0); _drop1 = At(DropArc1); _bridge = At(BridgeArc); _squeeze = At(SqueezeArc);
            _frames = true;
        }

        public static Frame ChasmFrame { get { EnsureFrames(); return _chasm; } }
        public static Frame SqueezeFrame { get { EnsureFrames(); return _squeeze; } }
        public static Frame BridgeFrame { get { EnsureFrames(); return _bridge; } }

        private static float Bump(float d, float full, float fade) => 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(d) - full) / fade);

        /// <summary>0..1 how much the floor narrows at route arc <paramref name="arc"/> (the rockfall neck).</summary>
        public static float Squeeze(float arc) => Bump(arc - SqueezeArc, 10f, 22f);

        /// <summary>Metres to subtract from the terrain at (x, z): the chasm pit with its return ramp, and the switchback's outside drop. Zero away from the set pieces.</summary>
        public static float Cut(float x, float z)
        {
            EnsureFrames();
            float cut = 0f;
            float s, l;
            Local(_chasm, x, z, out s, out l);
            if (Mathf.Abs(s) < ChasmEdge + EscapeLength + 6f && Mathf.Abs(l) < ChasmHalfWidth + 6f)
            {
                float across = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(l) - ChasmHalfWidth) / 4f);
                float along = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(s) - ChasmEdge) / 2.4f);
                cut = ChasmDepth * along * across;
                // the return ramp: a trench along the right-hand margin behind the near lip whose floor climbs back to road level
                float ramp = Mathf.Clamp01(1f - (-ChasmEdge - s) / EscapeLength);
                if (s < -ChasmEdge + 2f && s > -ChasmEdge - EscapeLength)
                {
                    float lat = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(l - 11.5f) - 3.3f) / 1.6f);
                    cut = Mathf.Max(cut, ChasmDepth * ramp * lat * (1f - Mathf.SmoothStep(0f, 1f, (s + ChasmEdge - 0f) / 2f)));
                }
            }

            // the switchback drop: the ground falls away on the bend's outside for a stretch, so the corner is a ledge with a view
            Local(_drop0, x, z, out s, out l);
            float arcHere = _drop0.Arc + s;
            if (arcHere > DropArc0 - 25f && arcHere < DropArc1 + 25f)
            {
                float outside = l * DropSide;                       // metres out toward the drop side
                float side = Mathf.SmoothStep(0f, 1f, (outside - 9f) / 5f) * (1f - Mathf.SmoothStep(0f, 1f, (outside - 52f) / 24f));   // a ledge, not the whole hillside
                float along = Mathf.SmoothStep(0f, 1f, (arcHere - (DropArc0 - 25f)) / 28f) * (1f - Mathf.SmoothStep(0f, 1f, (arcHere - (DropArc1 - 3f)) / 28f));
                cut = Mathf.Max(cut, DropDepth * side * along);
            }

            // the crumbling ledge break: a 7.2 m notch across the road (the pier stays), deeper than the chasm, no return ramp (a recovery is the rescue)
            Local(_bridge, x, z, out s, out l);
            if (Mathf.Abs(s) < BridgeGapHalf + 12f && Mathf.Abs(l) < 22f)
            {
                float across = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(l) - 17f) / 4f);
                float along = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(s) - (BridgeGapHalf + 3.2f)) / 2.4f);
                cut = Mathf.Max(cut, 13f * along * across);
            }

            return cut;
        }

        /// <summary>1 on the pit floor (soft sand: a fallen rig digs in a little but can always drive out), else 0.</summary>
        public static float PitSoftness(float x, float z)
        {
            EnsureFrames();
            Local(_chasm, x, z, out float s, out float l);
            return Mathf.Abs(s) < ChasmEdge + 1f && Mathf.Abs(l) < ChasmHalfWidth ? 1f : 0f;
        }

        /// <summary>0..1: how far (x, z) lies inside the drop zone's outside half (the wall must not rise there).</summary>
        public static float DropMask(float x, float z)
        {
            EnsureFrames();
            Local(_drop0, x, z, out float s, out float l);
            float arcHere = _drop0.Arc + s;
            if (arcHere < DropArc0 - 40f || arcHere > DropArc1 + 40f) return 0f;
            float outside = l * DropSide;
            float along = Mathf.SmoothStep(0f, 1f, (arcHere - (DropArc0 - 40f)) / 30f) * (1f - Mathf.SmoothStep(0f, 1f, (arcHere - (DropArc1 + 10f)) / 30f));
            return along * Mathf.SmoothStep(0f, 1f, (outside - 6f) / 6f) * (1f - Mathf.SmoothStep(0f, 1f, (outside - 52f) / 24f));
        }

        /// <summary>Slot-canyon mask at route arc <paramref name="arc"/> and signed lateral distance (right positive): 0 none .. 1 inside a slot; <paramref name="floor"/> is the slot's floor height above the road.</summary>
        public static float Slot(float arc, float lat, float distFromFloorEdge, float floorHalf, out float floor)
        {
            floor = 0f;
            float best = 0f;
            for (int i = 0; i < SlotArc.Length; i++)
            {
                if ((lat > 0f ? 1 : -1) != SlotSide[i]) continue;
                float along = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(arc - SlotArc[i]) - SlotHalf) / 4.5f);
                float depth = 1f - Mathf.SmoothStep(0f, 1f, (distFromFloorEdge - (SlotLength - 12f)) / 12f);
                float m = along * depth;
                if (m > best)
                {
                    best = m;
                    floor = i == 0 ? SlotBench * Mathf.SmoothStep(0f, 1f, distFromFloorEdge / SlotRamp) : 3f * Mathf.SmoothStep(0f, 1f, distFromFloorEdge / 40f);
                }
            }

            return best;
        }
    }
}
