using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Lane BIOMES (2026-12-16): the Desert is a chain of geotopes (pyramid, salt flat, dune sea + slot, wadi, badlands + rail ruins, canyon, sunken city, salt pan, oasis gorge).
    /// This is the one place that says where each begins and ends (route arc), how hard each zone's terrain features are allowed to bleed past its edge (<see cref="Keep"/> / <see cref="Gate"/>),
    /// and the authored TRANSITION set pieces that sit on the zone edges so the next zone is hidden until the player is inside it (see Docs/design/BIOMES.md).
    ///  - Edges are route arcs derived from control indices (never from world coordinates), so re-routing moves them with the road.
    ///  - A zone's features are multiplied by <see cref="Keep"/>: 1 inside [edge(i-1), edge(i)], eased to 0 over <see cref="GateRun"/> m outside. Two neighbours therefore overlap only inside the
    ///    +-GateRun window around their shared edge, which is exactly where the transition occluder stands (its half length is larger than GateRun).
    ///  - <see cref="Ridge"/> adds the occluding terrain (a rock fin / gate walls / a rim spur) with a cleft that follows the road; <see cref="RoadBump"/> adds the road crest where a transition hides its far side behind a rise.
    /// Pure and deterministic; DesertLayout stores the edge arcs (<see cref="DesertLayout.BiomeEdge"/>) because it owns the track.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure zone/transition tables; lazily built once from DesertLayout.")]
    public static class DesertBiomes
    {
        public enum Zone { Pyramid, SaltFlat, DuneSea, Wadi, Badlands, Canyon, SunkenCity, SaltPan, Oasis }
        public enum Kind { FinCut, ArchGate, DustBank, RimCrest }

        /// <summary>Control index + metres along the route of the edge between zone i and zone i+1 (8 edges, 9 zones).</summary>
        public static readonly int[] EdgeControl = { 1, 4, 8, 10, 14, 21, 26, 28 };
        public static readonly float[] EdgeOffset = { 26f, -10f, -29f, -58f, -79f, 57f, -31f, 134f };
        /// <summary>Metres over which a zone's terrain features fade out past its edge.</summary>
        public const float GateRun = 45f;
        /// <summary>Before/after switch for screenshots: FC_BIOMES_OFF=1 disables masks, ridges and crests (never set in the game).</summary>
        public static readonly bool Off = System.Environment.GetEnvironmentVariable("FC_BIOMES_OFF") == "1";

        public struct Transition
        {
            public string Name; public Kind Kind; public int Edge; public float Arc;
            public float Half, Height, Core, Reach, Gap, GapRun, EndRun;   // along half length, ridge height, full-height lateral half width, lateral reach, cleft half width and ramp, end ramp
            public float Crest, CrestSigma;                                  // road crest (m) and its sigma along the route
            public Vector2 P, D, R;                                          // world frame at the edge: centre, travel direction, right
        }

        private static Transition[] _t;

        /// <summary>The transition set pieces, in route order. Built on first use (needs the track).</summary>
        public static Transition[] Transitions
        {
            get
            {
                if (_t != null) return _t;
                var l = new System.Collections.Generic.List<Transition>
                {
                    Make("fincut", Kind.FinCut, 0, 62f, 24f, 60f, 230f, 8.5f, 10f, 30f, 7f, 24f),         // pyramid -> salt flat: the road is cut through a rock fin
                    Make("archgate", Kind.ArchGate, 4, 55f, 30f, 75f, 230f, 9.5f, 10f, 30f, 6f, 28f),      // badlands -> canyon: a gate in the canyon wall under a collapsed arch
                    Make("dustbank", Kind.DustBank, 5, 60f, 16f, 50f, 230f, 9.5f, 10f, 30f, 7f, 28f),               // canyon -> sunken city: crest, then the descent disappears into a dust bank
                    Make("rimcrest", Kind.RimCrest, 6, 72f, 30f, 70f, 240f, 8.5f, 10f, 30f, 6f, 26f),      // city -> salt pan: the rim spur; the road tops it and the pan opens below
                };
                _t = l.ToArray();
                return _t;
            }
        }

        private static Transition Make(string name, Kind kind, int edge, float half, float h, float core, float reach, float gap, float gapRun, float endRun, float crest, float crestSigma)
        {
            float arc = DesertLayout.BiomeEdge[edge];
            var f = CanyonSetPieces.At(arc);
            return new Transition { Name = name, Kind = kind, Edge = edge, Arc = arc, Half = half, Height = h, Core = core, Reach = reach, Gap = gap, GapRun = gapRun, EndRun = endRun, Crest = crest, CrestSigma = crestSigma, P = f.P, D = f.D, R = f.R };
        }

        private static float Sm(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        public static float Edge(int i) => DesertLayout.BiomeEdge[i];

        /// <summary>Route arc range [from, to] of a zone (core, before the gate fades).</summary>
        public static void Range(Zone z, out float from, out float to)
        {
            from = (int)z == 0 ? 0f : Edge((int)z - 1);
            to = (int)z >= EdgeControl.Length ? DesertLayout.TrackLength : Edge((int)z);
        }

        /// <summary>1 inside zones a..b, eased to 0 over <see cref="GateRun"/> m outside them (s = route arc).</summary>
        public static float KeepRange(Zone a, Zone b, float s)
        {
            float lo = (int)a == 0 ? -1e9f : Edge((int)a - 1), hi = (int)b >= EdgeControl.Length ? 1e9f : Edge((int)b);
            return Sm((s - (lo - GateRun)) / GateRun) * (1f - Sm((s - hi) / GateRun));
        }

        public static float Keep(Zone z, float s) => KeepRange(z, z, s);

        /// <summary>
        /// Terrain feature mask for the point whose nearest track sample is <paramref name="nearIdx"/> (-1 = none: no mask): <see cref="KeepRange"/> by that sample's arc, but never touching
        /// the road corridor itself (dist &lt; 14 m: the road's own crossings stay exactly as their lane built them).
        /// </summary>
        public static float Mask(Zone a, Zone b, int nearIdx, float dist)
        {
            if (nearIdx < 0 || Off) return 1f;
            float k = KeepRange(a, b, DesertLayout.TrackArc[nearIdx]);
            return Mathf.Lerp(1f, k, Sm((dist - 14f) / 10f));
        }

        /// <summary>Road crest (m) at route arc <paramref name="arc"/>; <paramref name="edges"/> = DesertLayout.BiomeEdge. Static-init safe: needs nothing but its arguments.</summary>
        public static float RoadBump(float arc, float[] edges)
        {
            float b = 0f;
            if (Off) return 0f;
            foreach (var c in CrestTable) { float d = (arc - edges[c.Edge]) / c.Sigma; if (d > -4f && d < 4f) b += c.Height * Mathf.Exp(-d * d * 0.5f); }
            return b;
        }

        /// <summary>
        /// BIOMES3: the canyon's LEFT wall eases down over the last ~170 m before the dust bank (0.35 of its height at the edge), so its low-sun cast shadow no longer lays a hard diagonal band across the road.
        /// Multiplier for <c>CanyonWall</c> at (x,z) whose nearest track sample is <paramref name="nearIdx"/> (-1 = 1).
        /// </summary>
        public static float LeftEase(int nearIdx, float x, float z)
        {
            if (nearIdx < 0 || Off) return 1f;
            float arc = DesertLayout.TrackArc[nearIdx], e = Edge(5);
            float r = Sm((arc - (e - 190f)) / 60f) * (1f - Sm((arc - (e + 5f)) / 40f));
            if (r <= 0f) return 1f;
            var a = DesertLayout.Track[nearIdx]; var b = DesertLayout.Track[Mathf.Min(nearIdx + 1, DesertLayout.Track.Length - 1)];
            Vector2 d = (b - a).normalized; float lat = (x - a.x) * d.y - (z - a.y) * d.x;   // > 0 = right of travel
            return 1f - 0.88f * r * Sm(-lat / 14f);
        }

        /// <summary>True when the left canyon wall segments are skipped here (route arc), since the terrain face is eased down (see <see cref="LeftEase"/>).</summary>
        public static bool LeftWallEased(float arc) => !Off && arc > Edge(5) - 190f + 20f && arc < Edge(5) + 60f;

        private struct CrestRow { public int Edge; public float Height, Sigma; }
        private static readonly CrestRow[] CrestTable =
        {
            new CrestRow { Edge = 0, Height = 4.5f, Sigma = 28f }, new CrestRow { Edge = 4, Height = 6f, Sigma = 28f }, new CrestRow { Edge = 5, Height = 5f, Sigma = 32f }, new CrestRow { Edge = 6, Height = 7.5f, Sigma = 44f },
        };

        /// <summary>
        /// Metres the transition occluders add to the terrain at (x, z); <paramref name="dist"/> = distance to the road. A spur across the route with a cleft that follows the road (never touches the
        /// road corridor: 0 within <c>Gap</c>, rising to full height over <c>GapRun</c>). The caller adds this after every other height feature.
        /// </summary>
        /// <summary>
        /// BIOMES3: the pan-side dune that showed over the rim gap: a wide soft sink in the straight sight line beyond the rim (edge+PanSinkS0..S1, +-PanSinkW), never within 30 m of the road.
        /// </summary>
        public const float PanSinkDepth = 28f, PanSinkS0 = 150f, PanSinkS1 = 700f, PanSinkW = 90f;
        private static float PanSink(float x, float z, float dist, in Transition t)
        {
            float qx = x - t.P.x, qz = z - t.P.y, s = qx * t.D.x + qz * t.D.y, l = qx * t.R.x + qz * t.R.y;
            float a = Sm((s - PanSinkS0) / 70f) * (1f - Sm((s - (PanSinkS1 - 70f)) / 70f)), b = 1f - Sm((Mathf.Abs(l) - PanSinkW * 0.5f) / (PanSinkW * 0.5f));
            return PanSinkDepth * a * b * Sm((dist - 30f) / 80f);
        }

        public static float Ridge(float x, float z, float dist)
        {
            if (Off || DesertLayout.BiomeEdge == null) return 0f;
            float sum = 0f;
            var ts = Transitions;
            for (int i = 0; i < ts.Length; i++)
            {
                ref Transition t = ref ts[i];
                if (t.Height <= 0f) continue;
                if (t.Kind == Kind.RimCrest) sum -= PanSink(x, z, dist, in t);
                float qx = x - t.P.x, qz = z - t.P.y, s = qx * t.D.x + qz * t.D.y, l = qx * t.R.x + qz * t.R.y, al = Mathf.Abs(l);
                if (Mathf.Abs(s) > t.Half + 2f || al > t.Reach) continue;
                float along = Sm((t.Half - Mathf.Abs(s)) / t.EndRun);
                float lat = 1f - Sm((al - t.Core) / (t.Reach - t.Core));
                float wall = Sm((dist - t.Gap) / t.GapRun);
                float h = t.Height * along * lat * wall;
                if (t.Kind == Kind.DustBank && l < 0f) h *= Mathf.Lerp(1f, 0.12f, Sm(-l / 12f));   // BIOMES3: no wall on the left (sun side): the dust hides the descent, and a low-sun cast shadow no longer lays a hard band across the road
                if (h <= 0f) continue;
                // sandstone ledges: flat shelves between steeper steps, plus a slow undulation of the crest line
                float u = Mathf.Clamp01(h / t.Height) * 4f, fl = Mathf.Floor(u);
                float step = (fl + Sm((u - fl) / 0.55f)) / 4f;
                float crest = 0.9f + 0.2f * Mathf.Sin(s * 0.11f + l * 0.07f + i);
                sum += t.Height * Mathf.Lerp(h / t.Height, step, 0.4f) * crest;
            }

            return sum;
        }
    }
}
