using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// The Desert START: a stepped helical ziggurat (pure maths, no engine objects). API summary (other lanes: use these, do not re-derive):
    /// <list type="bullet">
    /// <item><c>Center</c>, <c>RTop</c> (plateau radius), <c>Step</c> (terrace width), <c>TierH</c> (drop per lap), <c>Laps</c>, <c>GroundY</c>, <c>SummitY</c>, <c>OuterR</c>.</item>
    /// <item><see cref="Metric"/> / <see cref="Angle"/>: rounded-square radius r and travel angle th (0..2pi, travel direction = increasing th, clockwise seen from above, so the exit at th=0 heads -z toward Control[1]).</item>
    /// <item><see cref="IsOn"/>(x,z): inside the footprint. <see cref="Height"/>(x,z): walkable surface height (GroundY outside). <see cref="Terrace"/>(x,z,out k,out u): terrace index and u = (r-RTop)/Step - th/2pi.</item>
    /// <item><see cref="InParapet"/>(x,z): outer <c>ParapetWidth</c> m of a terrace (the breakable edge; beyond it you fall <c>TierH</c>). <see cref="InRoad"/>: the drivable centre band.</item>
    /// <item><see cref="Spiral"/>/<see cref="SpiralY"/>: road centreline every ~6 m, summit centre first, ground exit last. <see cref="ParapetSamples"/>: points along each lap's outer edge for placing breakables/props.</item>
    /// <item><see cref="LandingY"/>(x,z): height of the surface you drop onto when leaving a terrace edge outward at (x,z).</item>
    /// </list>
    /// Landing bank (requested by the crash lane): each terrace is raised by up to BankRise at its inner riser foot, easing out over BankRun m, part of the same solid mesh.
    /// Surface: H = SummitY - TierH * (k + th/2pi) for u >= 0 (continuous helix: vertical risers inside, vertical drops outside), SummitY for u &lt; 0, GroundY for u >= Laps.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure maths on constants plus a polyline built once.")]
    public static class PyramidLayout
    {
        public static readonly Vector2 Center = new Vector2(-900f, 700f);
        public const float GroundY = 5f;
        public const float RTop = 16f, Step = 13f, TierH = 5.5f;
        public const int Laps = 11;
        /// <summary>Tallest drop the rig is proven to survive (PyramidDropTests); a riser may never exceed it.</summary>
        public const float MaxSurvivableDrop = 6f;
        public const float P = 6f;                 // rounded-square exponent
        public const float ParapetWidth = 3f;      // metres of each terrace's outer edge (breakable strip)
        public const float BankRun = 6f, BankRise = 1.9f; // landing bank: the first 6 m outside each riser foot is raised up to 1.9 m (18 deg) and eases down to the terrace surface, so a falling rig lands tangentially
        public const float RoadHalf = 3.5f;          // drivable centre band half width (road is u = k + 0.5)
        public const float SummitY = GroundY + TierH * Laps;
        public const float OuterR = RTop + Step * (Laps + 1);   // bounding radius: the footprint boundary spirals out from RTop+Step*Laps (th=0) to this (th=2pi)
        public const float TwoPi = 6.2831853f;

        public static readonly Vector2[] Spiral;
        public static readonly float[] SpiralY;
        public static readonly float[] SpiralArc;

        /// <summary>Rounded-square radius of (x, z) from the centre.</summary>
        public static float Metric(float x, float z)
        {
            float dx = Mathf.Abs(x - Center.x), dz = Mathf.Abs(z - Center.y);
            return Mathf.Pow(Mathf.Pow(dx, P) + Mathf.Pow(dz, P), 1f / P);
        }

        /// <summary>Travel angle in [0, 2pi): 0 = +x (east), increasing toward -z (clockwise seen from above).</summary>
        public static float Angle(float x, float z)
        {
            float a = Mathf.Atan2(-(z - Center.y), x - Center.x);
            return a < 0f ? a + TwoPi : a;
        }

        /// <summary>World point at metric radius r and travel angle th.</summary>
        public static Vector2 PointAt(float r, float th)
        {
            float c = Mathf.Cos(th), s = Mathf.Sin(th);
            float n = Mathf.Pow(Mathf.Pow(Mathf.Abs(c), P) + Mathf.Pow(Mathf.Abs(s), P), 1f / P);
            return new Vector2(Center.x + r * c / n, Center.y - r * s / n);
        }

        public static bool IsOn(float x, float z) { Terrace(x, z, out int k, out _); return k < Laps; }

        /// <summary>u = (r - RTop)/Step - th/2pi; k = floor(u). False outside the footprint.</summary>
        public static bool Terrace(float x, float z, out int k, out float u)
        {
            float r = Metric(x, z), th = Angle(x, z);
            u = (r - RTop) / Step - th / TwoPi;
            k = Mathf.FloorToInt(u);
            return r < OuterR;
        }

        /// <summary>Walkable surface height; GroundY outside the footprint.</summary>
        public static float Height(float x, float z)
        {
            float r = Metric(x, z);
            if (r >= OuterR) return GroundY;
            float th = Angle(x, z);
            float u = (r - RTop) / Step - th / TwoPi;
            if (u < 0f) return SummitY;
            int k = Mathf.FloorToInt(u);
            if (k >= Laps) return GroundY;
            float drop = k == 0 ? TierH * th / TwoPi : TierH;   // height of the riser at this foot (the first lap meets the plateau with a shrinking riser)
            float bank = Mathf.Min(BankRise, 0.5f * drop) * (1f - Mathf.SmoothStep(0f, 1f, (u - k) * Step / BankRun));
            return Mathf.Max(GroundY, SummitY - TierH * (k + th / TwoPi)) + bank;
        }

        /// <summary>True in the outer ParapetWidth of a terrace (the edge you crash through).</summary>
        public static bool InParapet(float x, float z)
        {
            if (!Terrace(x, z, out int k, out float u) || u < 0f || k >= Laps) return false;
            return (u - k) > 1f - ParapetWidth / Step;
        }

        /// <summary>True in the centre driving band of a terrace.</summary>
        public static bool InRoad(float x, float z)
        {
            if (!Terrace(x, z, out int k, out float u) || u < 0f || k >= Laps) return false;
            return Mathf.Abs(u - k - 0.5f) * Step < RoadHalf;
        }

        /// <summary>Height of the surface you land on when you leave the terrace outward at (x, z): the ground/terrace 'Step' further out radially.</summary>
        public static float LandingY(float x, float z)
        {
            float r = Metric(x, z), th = Angle(x, z);
            Vector2 q = PointAt(r + 2f + ParapetWidth, th);
            return Height(q.x, q.y);
        }

        /// <summary>Surface point on the road centreline at s in [0, Laps] (s = k + th/2pi).</summary>
        public static Vector3 RoadPoint(float s)
        {
            float k = Mathf.Floor(s);
            float th = (s - k) * TwoPi;
            Vector2 p = PointAt(RTop + Step * (s + 0.5f), th);
            return new Vector3(p.x, Mathf.Max(GroundY, SummitY - TierH * s), p.y);
        }

        public struct EdgeSample { public Vector3 Pos; public Vector2 Outward; public Vector2 Tangent; public int Lap; }

        /// <summary>Points along every terrace's outer edge (centre of the parapet strip) about every <paramref name="spacing"/> m: for editor-time placement of breakables and dressing.</summary>
        public static List<EdgeSample> ParapetSamples(float spacing)
        {
            var list = new List<EdgeSample>();
            float off = 1f - ParapetWidth * 0.5f / Step;   // u fraction of the strip centre
            float acc = 0f; Vector2 prev = Vector2.zero; bool have = false;
            for (float s = 0f; s < Laps - 0.001f; s += 0.0005f)
            {
                float k = Mathf.Floor(s);
                float th = (s - k) * TwoPi;
                Vector2 p = PointAt(RTop + Step * (s + off), th);
                if (have) acc += Vector2.Distance(p, prev); else acc = spacing;
                prev = p; have = true;
                if (acc < spacing) continue;
                acc = 0f;
                Vector2 pn = PointAt(RTop + Step * (s + off) + 1f, th), pt = PointAt(RTop + Step * (s + 0.0005f + off), (s + 0.0005f - k) * TwoPi);
                list.Add(new EdgeSample { Pos = new Vector3(p.x, Mathf.Max(GroundY, SummitY - TierH * s), p.y), Outward = (pn - p).normalized, Tangent = (pt - p).normalized, Lap = (int)k });
            }

            return list;
        }

        static PyramidLayout()
        {
            // fine road polyline from the summit centre: lead-in to the first terrace, then the helix; resample every ~6 m
            var fine = new List<Vector3>();
            Vector3 start = RoadPoint(0f);
            for (int i = 0; i < 40; i++) { float t = i / 40f; fine.Add(new Vector3(Mathf.Lerp(Center.x, start.x, t), SummitY, Mathf.Lerp(Center.y, start.z, t))); }
            for (float s = 0f; s <= Laps; s += 0.0004f) fine.Add(RoadPoint(s));
            fine.Add(RoadPoint(Laps));
            var pts = new List<Vector2>(); var ys = new List<float>(); var arc = new List<float>();
            pts.Add(new Vector2(fine[0].x, fine[0].z)); ys.Add(fine[0].y); arc.Add(0f);
            float acc = 0f, total = 0f;
            for (int i = 1; i < fine.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(fine[i].x, fine[i].z), new Vector2(fine[i - 1].x, fine[i - 1].z));
                acc += d; total += d;
                if (acc >= 6f || i == fine.Count - 1) { acc = 0f; pts.Add(new Vector2(fine[i].x, fine[i].z)); ys.Add(fine[i].y); arc.Add(total); }
            }

            Spiral = pts.ToArray(); SpiralY = ys.ToArray(); SpiralArc = arc.ToArray();
        }
    }
}
