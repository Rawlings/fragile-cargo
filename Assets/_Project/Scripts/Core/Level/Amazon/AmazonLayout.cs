using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Single source of truth for the Amazon level's coordinates (see Docs/design/LEVEL_AMAZON.md). Pure data + math, no engine objects. Only the lead edits this file.
    /// V2 (2026-12-12): a ~3.6 km winding route (about 10 minutes of play) from Base Camp in the north-east, over a ridge, down to the harbour at the origin.
    /// Metres, +y up. The harbour basin/quay/barge stays where it always was (networking depends on it).
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Immutable track tables and spatial index built once in the static constructor from constants.")]
    public static class AmazonLayout
    {
        public const float MinX = -500f, MaxX = 1000f, MinZ = -420f, MaxZ = 1500f;

        /// <summary>Height of the harbour region (quay, basin lip, delivery side).</summary>
        public const float BaseY = 0f;
        public const float WaterY = -0.45f;

        /// <summary>Design control points (x, elevation y, z): Base Camp first, the harbour dock last. The drivable track is a Catmull-Rom curve through them.</summary>
        public static readonly Vector3[] Control =
        {
            new Vector3(900f, 30f, 1400f),  // 0  Base Camp
            new Vector3(780f, 26f, 1330f),  // gentle downhill out of camp, down to a low mud-flat basin (z ~1260) before the long climb to the gorge
            new Vector3(640f, 21f, 1340f),
            new Vector3(520f, 17f, 1260f),
            new Vector3(470f, 30f, 1120f),
            new Vector3(560f, 66f, 1000f),
            new Vector3(700f, 100f, 940f),   // 6  gorge crossing (high ridge, long intact bridge)
            new Vector3(760f, 94f, 800f),
            new Vector3(650f, 70f, 680f),
            new Vector3(500f, 55f, 640f),   // 9  P1 Village
            new Vector3(360f, 42f, 700f),
            new Vector3(230f, 30f, 640f),
            new Vector3(180f, 20f, 500f),   // 12 creek crossing (intact bridge)
            new Vector3(260f, 28f, 380f),
            new Vector3(380f, 40f, 320f),
            new Vector3(400f, 52f, 180f),   // 15 P2 Sawmill (hilltop)
            new Vector3(280f, 42f, 80f),
            new Vector3(120f, 30f, 120f),
            new Vector3(-40f, 22f, 200f),
            new Vector3(-200f, 28f, 260f),
            new Vector3(-330f, 36f, 180f),
            new Vector3(-380f, 26f, 40f),   // 21 P3 River Camp
            new Vector3(-290f, 10f, 10f),   // 22 broken bridge (riders place a plank)
            new Vector3(-150f, 4f, 30f),
            new Vector3(-40f, 0f, 5f),
            new Vector3(0f, 0f, -22f),
            new Vector3(0f, 0f, -48f),      // 26 harbour dock
        };

        public const int BaseCampIndex = 0;
        public static readonly int[] CheckpointIndex = { 9, 15, 21 };
        public static readonly string[] CheckpointNames = { "Village", "Sawmill", "River Camp" };
        public const float PadRadius = 15f;       // flat, buildable pad around Base Camp / each checkpoint
        public const float PickupRadius = 7f;     // the driver must be inside this and slow to load a package

        public static readonly Vector3 BaseCamp = Control[BaseCampIndex];
        public static readonly Vector3[] Checkpoints = { Control[9], Control[15], Control[21] };

        public const float TrackWidth = 10f;

        /// <summary>Half the missing deck at the gorge (m): 7 m clear, inside the plank bridge's 8 m reach and the log bridge's 30 m. Tunable.</summary>
        public const float GorgeGapHalf = 3.0f;

        /// <summary>Dense track polyline (x = X, y = Z) every ~6 m, with parallel elevation and cumulative arc length. Index 0 = Base Camp, last = harbour dock.</summary>
        public static readonly Vector2[] Track;
        public static readonly float[] TrackElev;
        public static readonly float[] TrackArc;
        public static float TrackLength => TrackArc[TrackArc.Length - 1];

        public struct CreekCrossing
        {
            public Vector2 Center;   // x, z
            public float DeckY;      // track elevation at the crossing (deck height)
            public Vector2 Dir;      // unit tangent along the track (x, z)
            public float Width;      // water width across the track direction
            public float Depth;      // valley depth below the deck (m)
            public bool Broken;      // true: the deck has a gap in the middle; the players must bridge it (build mode, looted planks/logs)
            public float GapHalf;    // half the missing deck length (m); the clear gap is 2 x GapHalf
        }

        /// <summary>0 = high gorge (BROKEN at start: missing deck, players bridge it), 1 = creek (intact), 2 = broken bridge near the river camp.</summary>
        public static readonly CreekCrossing[] Crossings;

        /// <summary>The final river: the existing harbour basin, widened east/west along z in [FarDockZ, HarborDockZ]. Do not move the basin.</summary>
        public const float HarborDockZ = -52f;        // north quay edge
        public const float FarDockZ = -92f;           // south quay edge / delivery side
        public const float BasinHalfWidth = 10f;
        /// <summary>Side (m) of the square delivery footprint: the zone box and the painted quay pad share it.</summary>
        public const float DeliveryPadSize = 10f;
        /// <summary>The delivery zone: the landing dock at the end of the river ride (see <see cref="RiverRide"/>).</summary>
        public static Vector3 DeliveryZone => new Vector3(RiverRide.PadCentre.x, 1.5f, RiverRide.PadCentre.z);

        // ---- spatial index for nearest-track queries (built once) ----
        private const float CellSize = 40f;
        private static readonly Dictionary<long, List<int>> Grid = new Dictionary<long, List<int>>();

        static AmazonLayout()
        {
            var pts = new List<Vector2>(); var elev = new List<float>();
            int n = Control.Length;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = Control[Mathf.Max(i - 1, 0)], p1 = Control[i], p2 = Control[i + 1], p3 = Control[Mathf.Min(i + 2, n - 1)];
                float seg = Vector2.Distance(new Vector2(p1.x, p1.z), new Vector2(p2.x, p2.z));
                int steps = Mathf.Max(4, Mathf.CeilToInt(seg / 6f));
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    pts.Add(new Vector2(CR(p0.x, p1.x, p2.x, p3.x, t), CR(p0.z, p1.z, p2.z, p3.z, t)));
                    elev.Add(CR(p0.y, p1.y, p2.y, p3.y, t));
                }
            }
            pts.Add(new Vector2(Control[n - 1].x, Control[n - 1].z)); elev.Add(Control[n - 1].y);
            StraightenAt(pts, 6, 24f, 80f);
            // Bridge decks are flat: level the road profile under and beside each one (blending back to the spline) so both ends meet the ground instead of one needing a wedge ramp and the other being buried.
            LevelElevationAt(pts, elev, 6, 22f, 70f);
            LevelElevationAt(pts, elev, 12, 16f, 50f);
            LevelElevationAt(pts, elev, 22, 16f, 50f);
            Track = pts.ToArray(); TrackElev = elev.ToArray();
            TrackArc = new float[Track.Length];
            for (int i = 1; i < Track.Length; i++) TrackArc[i] = TrackArc[i - 1] + Vector2.Distance(Track[i - 1], Track[i]);
            for (int i = 0; i < Track.Length; i++)
            {
                long key = Key(Mathf.FloorToInt(Track[i].x / CellSize), Mathf.FloorToInt(Track[i].y / CellSize));
                if (!Grid.TryGetValue(key, out List<int> list)) Grid[key] = list = new List<int>();
                list.Add(i);
            }

            Crossings = new[] { MakeCrossing(6, 14f, 14f, true, GorgeGapHalf), MakeCrossing(12, 9f, 3f, false, 0f), MakeCrossing(22, 9f, 2.5f, true, 1.5f) };
        }

        /// <summary>Makes the road dead straight on the bridge axis for <paramref name="flat"/> m either side of control point <paramref name="controlIndex"/> and blends back to the spline by <paramref name="blend"/> m, so the road meets a bridge head-on (the spline bends here, which put the road ~2.5 m off the bridge axis at the stub).</summary>
        private static void StraightenAt(List<Vector2> pts, int controlIndex, float flat, float blend)
        {
            Vector2 c0 = new Vector2(Control[controlIndex].x, Control[controlIndex].z);
            int ci = 0; float best = float.MaxValue;
            for (int i = 0; i < pts.Count; i++) { float d = (pts[i] - c0).sqrMagnitude; if (d < best) { best = d; ci = i; } }
            Vector2 axis = (pts[Mathf.Min(ci + 2, pts.Count - 1)] - pts[Mathf.Max(ci - 2, 0)]).normalized, centre = pts[ci];
            var arc = new float[pts.Count];
            for (int i = ci + 1; i < pts.Count; i++) arc[i] = arc[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            for (int i = ci - 1; i >= 0; i--) arc[i] = arc[i + 1] - Vector2.Distance(pts[i + 1], pts[i]);
            var src = pts.ToArray();
            for (int i = 0; i < src.Length; i++)
            {
                float a = Mathf.Abs(arc[i]);
                if (a >= blend) continue;
                float w = a <= flat ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (a - flat) / (blend - flat));
                pts[i] = Vector2.Lerp(src[i], centre + axis * arc[i], w);
            }
        }

        /// <summary>Holds the track elevation constant (the value at the point nearest control <paramref name="controlIndex"/>) for <paramref name="flat"/> m of arc either side and eases back to the original profile by <paramref name="blend"/> m.</summary>
        private static void LevelElevationAt(List<Vector2> pts, List<float> elev, int controlIndex, float flat, float blend)
        {
            Vector2 c0 = new Vector2(Control[controlIndex].x, Control[controlIndex].z);
            int ci = 0; float best = float.MaxValue;
            for (int i = 0; i < pts.Count; i++) { float d = (pts[i] - c0).sqrMagnitude; if (d < best) { best = d; ci = i; } }
            var arc = new float[pts.Count];
            for (int i = ci + 1; i < pts.Count; i++) arc[i] = arc[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            for (int i = ci - 1; i >= 0; i--) arc[i] = arc[i + 1] - Vector2.Distance(pts[i + 1], pts[i]);
            float y0 = elev[ci];
            for (int i = 0; i < pts.Count; i++)
            {
                float a = Mathf.Abs(arc[i]);
                if (a >= blend) continue;
                float w = a <= flat ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (a - flat) / (blend - flat));
                elev[i] = Mathf.Lerp(elev[i], y0, w);
            }
        }

        private static CreekCrossing MakeCrossing(int controlIndex, float width, float depth, bool broken, float gapHalf)
        {
            Vector2 c = new Vector2(Control[controlIndex].x, Control[controlIndex].z);
            NearestTrack(c, 30f, out _, out int idx);
            Vector2 d = (Track[Mathf.Min(idx + 2, Track.Length - 1)] - Track[Mathf.Max(idx - 2, 0)]).normalized;
            return new CreekCrossing { Center = Track[idx], DeckY = TrackElev[idx], Dir = d, Width = width, Depth = depth, Broken = broken, GapHalf = gapHalf };
        }

        private static float CR(float a, float b, float c, float d, float t)
        {
            return 0.5f * ((2f * b) + (-a + c) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (-a + 3f * b - 3f * c + d) * t * t * t);
        }

        private static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        /// <summary>Nearest point on the track within <paramref name="maxDist"/> metres: returns the distance (or float.MaxValue if none) and the polyline index.</summary>
        public static bool NearestTrack(Vector2 p, float maxDist, out float dist, out int index)
        {
            int cx = Mathf.FloorToInt(p.x / CellSize), cz = Mathf.FloorToInt(p.y / CellSize);
            int reach = Mathf.CeilToInt(maxDist / CellSize);
            float best = float.MaxValue; int bi = -1;
            for (int ox = -reach; ox <= reach; ox++)
                for (int oz = -reach; oz <= reach; oz++)
                    if (Grid.TryGetValue(Key(cx + ox, cz + oz), out List<int> list))
                        for (int k = 0; k < list.Count; k++)
                        {
                            float d = (Track[list[k]] - p).sqrMagnitude;
                            if (d < best) { best = d; bi = list[k]; }
                        }
            dist = bi < 0 ? float.MaxValue : Mathf.Sqrt(best);
            index = bi;
            return bi >= 0 && dist <= maxDist;
        }

        /// <summary>
        /// Elevation-aware nearest track sample: where the route doubles back over itself (ridge switchbacks) the legs sit at different heights, so a 2D pick can land on
        /// the wrong leg. Each sample is scored by horizontal distance plus <paramref name="yWeight"/> x its height difference to <paramref name="y"/>; the returned
        /// distance is still horizontal and must be within <paramref name="maxDist"/>.
        /// </summary>
        public static bool NearestTrack(Vector2 p, float y, float maxDist, out float dist, out int index, float yWeight = 2f)
        {
            int cx = Mathf.FloorToInt(p.x / CellSize), cz = Mathf.FloorToInt(p.y / CellSize);
            int reach = Mathf.CeilToInt(maxDist / CellSize);
            float best = float.MaxValue; int bi = -1;
            for (int ox = -reach; ox <= reach; ox++)
                for (int oz = -reach; oz <= reach; oz++)
                    if (Grid.TryGetValue(Key(cx + ox, cz + oz), out List<int> list))
                        for (int k = 0; k < list.Count; k++)
                        {
                            Vector2 q = Track[list[k]];
                            float h = (q - p).sqrMagnitude;
                            if (h > maxDist * maxDist) continue;
                            float dy = (TrackElev[list[k]] - y) * yWeight;
                            float score = h + dy * dy;
                            if (score < best) { best = score; bi = list[k]; }
                        }
            index = bi;
            dist = bi < 0 ? float.MaxValue : (Track[bi] - p).magnitude;
            return bi >= 0;
        }

        /// <summary>Elevation the track surface has at the polyline index closest to p (use with NearestTrack).</summary>
        public static float ElevationAt(int trackIndex) => TrackElev[trackIndex];
    }
}
