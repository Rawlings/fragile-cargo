using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// The dirt track as a smooth polyline (Catmull-Rom through <see cref="AmazonLayout.Track"/>, ~1 m samples) with arc-length lookup and
    /// distance queries. Pure maths on the layout data, shared by the runtime ribbon (<see cref="TrackArt"/>) and the scene builders.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Deterministic polyline built lazily from AmazonLayout constants.")]
    public static class TrackPath
    {
        private static Vector2[] points;
        private static float[] arc;

        public static int Count { get { Ensure(); return points.Length; } }
        public static float Length { get { Ensure(); return arc[arc.Length - 1]; } }
        public static Vector2 Point(int i) { Ensure(); return points[i]; }
        public static float Arc(int i) { Ensure(); return arc[i]; }

        /// <summary>Position at arc length <paramref name="s"/> metres from Base Camp (clamped).</summary>
        public static Vector2 At(float s)
        {
            Ensure();
            s = Mathf.Clamp(s, 0f, Length);
            int i = Index(s);
            float t = (s - arc[i]) / Mathf.Max(1e-4f, arc[i + 1] - arc[i]);
            return Vector2.Lerp(points[i], points[i + 1], t);
        }

        /// <summary>Unit direction of travel (towards the harbour) at arc length <paramref name="s"/>.</summary>
        public static Vector2 Tangent(float s)
        {
            Ensure();
            int i = Index(Mathf.Clamp(s, 0f, Length));
            int a = Mathf.Max(0, i - 2), b = Mathf.Min(points.Length - 1, i + 3);
            return (points[b] - points[a]).normalized;
        }

        /// <summary>Arc length of the sample closest to (x, z).</summary>
        public static float ArcOf(float x, float z, out float distance)
        {
            Ensure();
            float best = float.MaxValue, bestS = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                float dx = points[i].x - x, dz = points[i].y - z, d = dx * dx + dz * dz;
                if (d < best) { best = d; bestS = arc[i]; }
            }

            distance = Mathf.Sqrt(best);
            return bestS;
        }

        public static float DistanceTo(float x, float z) { ArcOf(x, z, out float d); return d; }

        private static int Index(float s)
        {
            int lo = 0, hi = arc.Length - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (arc[mid] <= s) lo = mid; else hi = mid - 1;
            }

            return lo;
        }

        private static void Ensure()
        {
            if (points != null) return;
            Vector2[] c = AmazonLayout.Track;
            var list = new List<Vector2>(512);
            for (int i = 0; i < c.Length - 1; i++)
            {
                Vector2 p0 = c[Mathf.Max(0, i - 1)], p1 = c[i], p2 = c[i + 1], p3 = c[Mathf.Min(c.Length - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt((p2 - p1).magnitude));
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    list.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
                }
            }

            list.Add(c[c.Length - 1]);
            points = list.ToArray();
            arc = new float[points.Length];
            for (int i = 1; i < points.Length; i++) arc[i] = arc[i - 1] + Vector2.Distance(points[i - 1], points[i]);
        }
    }
}
