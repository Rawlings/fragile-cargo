using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Lane REGION-C (2026-12-15): the finale landscape, Control[19..30]. Pure height features hooked into <see cref="DesertHeight.Height"/> with ONE line (RegionC.Apply):
    /// a red cut with walls hiding the crater (reveal), the crater amphitheatre (stepped terraced rim, flooded temple-cellar pit with a ramp breach), a sunk white SALT PAN basin
    /// seen from a cliff-edge road, buttes standing round the pan, a green GORGE (walls, stepping river with waterfalls) and the oasis amphitheatre with the rock-cut facade bench.
    /// Everything is zero inside the road corridor (callers' dist >= <see cref="DesertHeight.CorridorHalf"/> + a ~12 m fade) and deterministic.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure height field; lazily cached arc windows.")]
    public static class DesertRegionC
    {
        public static readonly Vector2 PanCentre = new Vector2(-1200f, -1130f);
        public const float PanFloorY = 2.0f, PanFloorR = 150f, PanWallR = 208f;
        public static readonly Vector2 CityC = new Vector2(-880f, -1370f);
        public const float CellarDepth = 11f;
        /// <summary>Gorge river: lateral offset from the road (m, +right of travel) grows with progress; falls drop this many metres each.</summary>
        public const float RiverFall = 3.6f;

        private static float[] _arc;
        private static float Arc(int c)
        {
            if (_arc == null)
            {
                var a = new float[DesertLayout.Control.Length];
                for (int i = 0; i < a.Length; i++) { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[i].x, DesertLayout.Control[i].z), 80f, out _, out int k); a[i] = DesertLayout.TrackArc[Mathf.Max(k, 0)]; }
                _arc = a;
            }
            return _arc[c];
        }

        /// <summary>Route arc (m) at a fractional control index.</summary>
        public static float ArcAt(float control)
        {
            int a = Mathf.Clamp(Mathf.FloorToInt(control), 0, DesertLayout.Control.Length - 1), b = Mathf.Min(a + 1, DesertLayout.Control.Length - 1);
            return Mathf.Lerp(Arc(a), Arc(b), control - a);
        }

        /// <summary>Road direction (unit, xz) at the sample, and lateral coordinate of p (m, + = right of travel).</summary>
        private static float Lat(Vector2 p, int idx, out Vector2 dir)
        {
            var t = DesertLayout.Track;
            dir = (t[Mathf.Min(idx + 3, t.Length - 1)] - t[Mathf.Max(idx - 3, 0)]).normalized;
            Vector2 rel = p - t[idx];
            return rel.x * dir.y - rel.y * dir.x;
        }

        private static float Win(float s, float a, float b, float fade) => Mathf.SmoothStep(0f, 1f, (s - a) / fade) * (1f - Mathf.SmoothStep(0f, 1f, (s - b) / fade));

        /// <summary>The oasis amphitheatre: road end direction and the facade bench centre (m ahead of the delivery pad).</summary>
        public const float FacadeAhead = 124f;
        public static Vector2 EndDir()
        {
            var t = DesertLayout.Track; int n = t.Length;
            return (t[n - 1] - t[Mathf.Max(n - 40, 0)]).normalized;
        }

        public static Vector2 FacadeSpot()
        {
            Vector3 d = DesertLayout.Delivery; Vector2 e = EndDir();
            return new Vector2(d.x, d.z) + e * FacadeAhead + new Vector2(e.y, -e.x) * 8f;
        }

        /// <summary>River centre line at route arc s (xz) and its water surface y, for the gorge window; false outside it.</summary>
        public static bool River(float s, out Vector2 pos, out float waterY, out float offset)
        {
            pos = default; waterY = 0f; offset = 0f;
            float a = GorgeStart, b = GorgeEnd;
            if (s < a - 30f || s > b + 40f) return false;
            var t = DesertLayout.Track; int i = 1;
            while (i < t.Length - 1 && DesertLayout.TrackArc[i] < s) i++;
            Vector2 dir = (t[Mathf.Min(i + 3, t.Length - 1)] - t[Mathf.Max(i - 3, 0)]).normalized, right = new Vector2(dir.y, -dir.x);
            float p = Mathf.Clamp01((s - a) / (b - a));
            offset = 21f + 40f * p * p + 2.5f * Mathf.Sin(s * 0.045f);
            pos = t[i] + right * offset;
            float roadY = DesertLayout.TrackElev[i];
            waterY = roadY - 2.1f - FallAt(s);
            return true;
        }

        public static float GorgeStart => ArcAt(28.7f);
        public static float GorgeEnd => ArcAt(30f) - 70f;
        public static float FallArc(int k) => Mathf.Lerp(GorgeStart, GorgeEnd, 0.2f + 0.27f * k);

        /// <summary>Total drop (m) of the river below its upstream surface at route arc s: each fall is a ~7 m steep ramp.</summary>
        public static float FallAt(float s)
        {
            float f = 0f;
            for (int k = 0; k < 3; k++) f += RiverFall * Mathf.SmoothStep(0f, 1f, (s - FallArc(k) + 3.5f) / 7f);
            return f;
        }

        private static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        private static float N(float x, float z, int seed)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z); float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            return Mathf.Lerp(Mathf.Lerp(H(xi, zi, seed), H(xi + 1, zi, seed), fx), Mathf.Lerp(H(xi, zi + 1, seed), H(xi + 1, zi + 1, seed), fx), fz);
        }

        private static float H(int x, int z, int seed)
        {
            unchecked { uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000; }
        }

        private static float Butte(Vector2 p, Vector2 c, float r, float h, int seed)
        {
            float d = Vector2.Distance(p, c) * (0.85f + 0.3f * N(p.x / 40f, p.y / 40f, seed));
            float body = 1f - SS(r * 0.7f, r * 0.7f + h * 1.25f + r * 0.5f, d);
            if (body <= 0f) return 0f;
            float terr = Mathf.Floor(body * 4f) / 4f + SS(0.55f, 0.95f, body * 4f - Mathf.Floor(body * 4f)) / 4f;   // banded strata ledges
            return h * Mathf.Lerp(body, terr, 0.35f) * (0.92f + 0.16f * N(p.x / 17f, p.y / 17f, seed + 3));
        }

        /// <summary>Region C's whole contribution; <paramref name="h"/> is the height so far, <paramref name="dist"/>/<paramref name="idx"/> the nearest track sample.</summary>
        public static float Apply(float x, float z, float h, float dist, int idx, bool near)
        {
            var p = new Vector2(x, z);
            float off = Mathf.SmoothStep(0f, 1f, (dist - DesertHeight.CorridorHalf - 4f) / 14f);   // never touches the road corridor
            float s = near ? DesertLayout.TrackArc[idx] : -1f;

            // ---- 1. the red cut: Control 19.6 .. 21.5, walls both sides with gaps, ends abruptly so the crater is a reveal ----
            if (near)
            {
                float a = ArcAt(19.5f), b = ArcAt(21.45f);
                float w = Win(s, a, b, 40f);
                if (w > 0f)
                {
                    float lat = Lat(p, idx, out _);
                    float sm = SS(-10f, 10f, lat); float gap = SS(0.30f, 0.6f, Mathf.Lerp(N(s / 85f, 9f, 17), N(s / 85f, 3f, 17), sm));
                    float rough = 0.65f + 0.7f * N(x / 11f, z / 11f, 5);
                    float run0 = Mathf.Clamp01((dist - 14f) / 46f); float strata = (Mathf.Floor(run0 * 4f) / 4f * 0.45f + run0 * 0.55f) * (1f - Mathf.SmoothStep(0f, 1f, (dist - 55f) / 40f));
                    float wall = 26f * strata * rough * Mathf.Lerp(0.35f, 1f, gap) + 3f * (N(x / 5f, z / 5f, 23) - 0.5f);
                    h += wall * w * off;
                }
            }

            // ---- 2. the crater: rim lifted +32 m, inside slope terraced (cultivation steps), plaza lowered; the road gate at Control 22 is eased by 'off' ----
            float dc = Vector2.Distance(p, CityC);
            if (dc < 430f)
            {
                float t = Mathf.Clamp01((dc - 110f) / 150f);
                float step = Mathf.Floor(t * 6f) / 6f + SS(0.62f, 0.95f, t * 6f - Mathf.Floor(t * 6f)) / 6f;
                float ter = Mathf.Lerp(t, step, 0.82f);
                float rimUp = 34f * ter * (1f - Mathf.SmoothStep(0f, 1f, (dc - 275f) / 150f)) * (0.85f + 0.3f * N(x / 90f, z / 90f, 71));
                h += rimUp * Mathf.SmoothStep(0f, 1f, (dist - 14f) / 100f);
            }

            // flooded temple cellar: a rectangular pit beside the plaza; its road-facing end is a ramp (the breach)
            h = Cellar(p, h);

            // ---- 3. the salt pan: a sunk basin inside the road's loop, the road rides its west rim on a ledge, then drops in at the wreck field ----
            float dp = Vector2.Distance(p, PanCentre);
            if (dp < PanWallR + 140f)
            {
                float inside = 1f - SS(PanFloorR, PanWallR, dp + 14f * (N(x / 60f, z / 60f, 41) - 0.5f));
                float gate = Mathf.SmoothStep(0f, 1f, (dist - 15f) / 26f);
                float floorY = PanBaseY + 0.16f * (N(x / 9f, z / 9f, 43) - 0.5f) + 0.12f * (N(x / 31f, z / 31f, 45) - 0.5f) + PondDepression(p);
                h = Mathf.Lerp(h, floorY, inside * gate);
                // buttes ringing the pan (mirror material)
                float bt = Butte(p, new Vector2(-1000f, -1060f), 58f, 56f, 61) + Butte(p, new Vector2(-1100f, -910f), 44f, 40f, 63) + Butte(p, new Vector2(-1270f, -1355f), 38f, 36f, 65) + Butte(p, new Vector2(-1010f, -1250f), 40f, 30f, 67);
                h += bt * Mathf.SmoothStep(0f, 1f, (dist - 40f) / 60f);
            }

            // ---- 4. the gorge: walls both sides from the pan's climb to the oasis, river channel stepping down with 3 falls ----
            if (near)
            {
                float a = GorgeStart - 40f, b = GorgeEnd + 40f;
                float w = Win(s, a, b, 60f);
                if (w > 0f)
                {
                    float lat = Lat(p, idx, out _);
                    float rough = 0.7f + 0.6f * N(x / 13f, z / 13f, 7);
                    float run = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 27f) / 45f)) * (1f - Mathf.SmoothStep(0f, 1f, (dist - 62f) / 38f)), tr = Mathf.Floor(run * 3f) / 3f + SS(0.6f, 0.95f, run * 3f - Mathf.Floor(run * 3f)) / 3f;
                    float wall = 30f * Mathf.Lerp(run, tr, 0.28f) * rough * (0.75f + 0.5f * Mathf.Lerp(N(s / 140f, 6f, 29), N(s / 140f, 2f, 29), SS(-10f, 10f, lat)));
                    h += wall * w * off;
                }

                if (River(s, out Vector2 rp, out float wy, out _))
                {
                    float dr = Vector2.Distance(p, rp);
                    float bed = wy - 1.15f, bank = bed + Mathf.Max(0f, dr - 4.2f) * 0.75f;
                    float ends = SS(GorgeStart - 30f, GorgeStart - 5f, s) * (1f - SS(GorgeEnd + 12f, GorgeEnd + 40f, s));
                    if (dr < 40f && bank < h) h = Mathf.Lerp(h, bank, Mathf.SmoothStep(0f, 1f, (dist - 12f) / 8f) * ends);
                }
            }

            // ---- 5. the oasis amphitheatre and the rock-cut facade's bench ----
            Vector3 dv = DesertLayout.Delivery; Vector2 o = new Vector2(dv.x, dv.z), e = EndDir(), rel = p - o;
            float rr = rel.magnitude;
            if (rr > 60f && rr < 380f)
            {
                float cosA = Vector2.Dot(rel / rr, e);
                float side = SS(-0.25f, 0.35f, cosA);
                float ring = SS(100f, 235f, rr) * (1f - SS(270f, 380f, rr));
                h += 42f * ring * side * (0.8f + 0.4f * N(x / 45f, z / 45f, 81)) * Mathf.SmoothStep(0f, 1f, (dist - 30f) / 40f);
                Vector2 fs = FacadeSpot();
                float bench = Mathf.SmoothStep(0f, 1f, 1f - (Vector2.Distance(p, fs) - 30f) / 24f);
                if (bench > 0f) h = Mathf.Lerp(h, FacadeBenchY, bench);
            }

            return h;
        }

        public static float FacadeBenchY => DesertLayout.Delivery.y + 4.5f;

        public const float PanBaseY = 2.4f, MirrorY = 2.2f, PondWaterY = 2.15f;

        /// <summary>Metres the pan's shallow bowls sink below the floor: flat-bottomed, wobbly-edged (see <see cref="Ponds"/>).</summary>
        public static float PondDepression(Vector2 p)
        {
            float d = 0f;
            foreach (Vector4 q in Ponds)
            {
                float wob = 1f + 0.22f * (N(p.x / 17f, p.y / 17f, 91) - 0.5f) * 2f;
                float k = Vector2.Distance(p, new Vector2(q.x, q.y)) / wob;
                if (k < q.z * 1.4f) d -= q.w * (1f - SS(q.z * 0.8f, q.z * 1.15f, k));
            }

            return d;
        }

        /// <summary>Bowls on the pan: x, z, radius, depth (m). The first four are the colourful algae ponds (pink, orange, turquoise, rose), the last two are mirror sheets (see <see cref="MirrorRects"/>).</summary>
        public static readonly Vector4[] Ponds =
        {
            new Vector4(-1230f, -1250f, 26f, 0.9f), new Vector4(-1150f, -1235f, 24f, 0.9f), new Vector4(-1070f, -1130f, 20f, 0.9f), new Vector4(-1325f, -1205f, 22f, 0.9f),
            new Vector4(-1225f, -1120f, 46f, 0.45f), new Vector4(-1120f, -1005f, 34f, 0.45f),
        };

        /// <summary>Mirror sheets: centre x, z, half size x, z (rectangles hugging the bowls; the bowl edges are the shore).</summary>
        public static readonly Vector4[] MirrorRects = { new Vector4(-1225f, -1120f, 56f, 56f), new Vector4(-1120f, -1005f, 42f, 42f) };

        public static Vector2 CellarCentre
        {
            get
            {
                Vector2 d = new Vector2(-0.77f, -0.64f), left = new Vector2(0.64f, -0.77f);
                return CityC + left * 62f + d * 18f;
            }
        }

        public static Vector2 CellarAxisU => new Vector2(-0.77f, -0.64f);
        public static Vector2 CellarLeft => new Vector2(0.64f, -0.77f);

        private static float Cellar(Vector2 p, float h)
        {
            Vector2 c = CellarCentre, rel = p - c;
            float u = Vector2.Dot(rel, CellarAxisU), v = Vector2.Dot(rel, CellarLeft);   // v > 0 away from the road
            if (Mathf.Abs(u) > 40f || v < -60f || v > 30f) return h;
            float eu = Mathf.SmoothStep(0f, 1f, (19f - Mathf.Abs(u)) / 3f);
            float ev = v >= -12f ? Mathf.SmoothStep(0f, 1f, (14f - v) / 3f) : 1f;
            float ramp = v < -12f ? Mathf.Clamp01(1f - (-12f - v) / 30f) : 1f;   // the breach: a long ramp from the road side
            float eramp = v < -12f ? Mathf.SmoothStep(0f, 1f, (19f - Mathf.Abs(u) * (1f + (-12f - v) / 16f)) / 3f) : eu;
            float depth = CellarDepth * eramp * ev * (v < -12f ? ramp : 1f);
            return h - depth;
        }
    }
}
