using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Lane BADLANDS / REGION-D (2026-12-16): the wash stretch between the P1 camp and the wadi (Control 6 .. 8). Pure, deterministic height features hooked into
    /// <see cref="DesertHeight.Height"/> with ONE line (RegionD.Apply):
    ///  - LEFT of the road: a layered badlands escarpment (8 strata ledges, gullies, gaps that reveal the far country) with free-standing banded mesas on its plateau;
    ///  - RIGHT of the road: a dune sea of wind-sculpted barchans (crescent horns trailing downwind, windward ramps, steep slip faces);
    ///  - a DRY RIVERBED crossing the road at the Control 7 dip: meandering sand bed with cut banks; the road dips in, a sand kicker rises in the bed and a washed-out trench
    ///    follows (jump it at speed, or crawl through: the far wall is a ramp).
    /// Nothing touches the road corridor except the riverbed crossing (|t| &lt; ~16 m of the crossing line).
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure feature tables built once from the immutable DesertLayout.")]
    public static class DesertRegionD
    {
        public struct Mesa { public float X, Z, R, H; public int Seed; }
        public struct Dune { public float X, Z, H, Wd, Ld; }

        public const float EscarpStart = 78f, EscarpRun = 62f, EscarpHeight = 34f;
        public const float RiverD = 3.2f, RiverHalfBed = 10f, KickerH = 1.5f, TrenchDepth = 2.4f, RiverReach = 520f, MeanderAmp = 24f, MeanderLen = 95f;
        public static readonly Vector2 Wind = new Vector2(0.94f, -0.34f).normalized;

        /// <summary>Test/shot switch (-regiondoff): false = the region adds nothing (before/after comparisons).</summary>
        public static bool Enabled = true;
        public static float ArcLo, ArcHi, JumpArc;
        public static Vector2 JumpC, JumpDir, RiverDir, RiverQ;   // crossing point, road direction, river axis (unit, towards the right of travel), across-river axis (= travel side)
        public static float JumpY;
        public static Mesa[] Mesas; public static Dune[] Dunes;
        private static bool _init; private static readonly object Lock = new object();

        public static void Prepare() { if (!_init) lock (Lock) { if (!_init) Init(); } }

        private static float ArcOf(int c) { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k); return DesertLayout.TrackArc[Mathf.Max(k, 0)]; }

        public static Vector2 At(float s, out Vector2 dir) => DesertRegionB.At(s, out dir);

        private static void Init()
        {
            float a6 = ArcOf(6), a7 = ArcOf(7), a8 = ArcOf(8);
            ArcLo = a6 + 90f; ArcHi = a8 - 70f; JumpArc = a7 + 4f;
            JumpC = At(JumpArc, out JumpDir);
            DesertLayout.NearestTrack(JumpC, 40f, out _, out int ji); JumpY = DesertLayout.TerrainElev[Mathf.Max(ji, 0)];
            Vector2 r = new Vector2(JumpDir.y, -JumpDir.x); float sk = 17f * Mathf.Deg2Rad;
            RiverDir = new Vector2(r.x * Mathf.Cos(sk) - r.y * Mathf.Sin(sk), r.x * Mathf.Sin(sk) + r.y * Mathf.Cos(sk)).normalized;
            RiverQ = new Vector2(-RiverDir.y, RiverDir.x);
            // mesas: standing on the escarpment plateau, left of the road
            var ms = new List<Mesa>();
            for (int i = 0; i < 9; i++)
            {
                float s = Mathf.Lerp(ArcLo - 40f, ArcHi + 80f, (i + 0.15f + 0.7f * Hash(i, 3, 5)) / 9f), lat = 175f + 110f * Hash(i, 7, 9);
                Vector2 p = At(s, out Vector2 d); p += new Vector2(-d.y, d.x) * lat;   // left of travel
                ms.Add(new Mesa { X = p.x, Z = p.y, R = 30f + 26f * Hash(i, 11, 13), H = 20f + 26f * Hash(i, 13, 17), Seed = i * 13 + 3 });
            }
            Mesas = ms.ToArray();
            // barchans: hashed world grid, kept where the cell centre is right of the road, 85..340 m out, inside the window
            var ds = new List<Dune>(); const float cell = 78f;
            for (int cx = -4; cx < 10; cx++)
                for (int cz = -4; cz < 12; cz++)
                {
                    float r1 = Hash(cx, cz, 21), r2 = Hash(cx, cz, 23), r3 = Hash(cx, cz, 25), r4 = Hash(cx, cz, 27);
                    Vector2 c = new Vector2((cx + 0.2f + 0.6f * r1) * cell, (cz + 0.2f + 0.6f * r2) * cell);
                    if (!DesertLayout.NearestTrack(c, 380f, out float dist, out int idx) || dist < 70f || dist > 360f) continue;
                    float arc = DesertLayout.TrackArc[idx];
                    if (arc < ArcLo - 20f || arc > ArcHi + 120f) continue;
                    Vector2 tp = DesertLayout.Track[idx], dir = (DesertLayout.Track[Mathf.Min(idx + 3, DesertLayout.Track.Length - 1)] - DesertLayout.Track[Mathf.Max(idx - 3, 0)]).normalized;
                    if (dir.x * (c.y - tp.y) - dir.y * (c.x - tp.x) > 0f) continue;   // left of travel: not a dune side
                    if (r3 > 0.82f) continue;
                    float H = 6f + 8f * r4;
                    ds.Add(new Dune { X = c.x, Z = c.y, H = H, Wd = 24f + 3.2f * H, Ld = 30f + 4.5f * H });
                }
            Dunes = ds.ToArray();
            _init = true;
        }

        /// <summary>Height (m) the dune sea has at (x, z) from one barchan: windward ramp up to the crest line, steep slip face, crescent horns trailing downwind.</summary>
        private static float BarchanH(Dune d, float x, float z)
        {
            float dx = x - d.X, dz = z - d.Z;
            float a = dx * Wind.x + dz * Wind.y, b = -dx * Wind.y + dz * Wind.x;   // downwind / across
            if (Mathf.Abs(b) > d.Wd * 1.05f || a < -d.Ld * 1.1f || a > d.Ld * 1.2f) return 0f;
            float bn = b / d.Wd, taper = Mathf.Pow(Mathf.Clamp01(1f - bn * bn), 0.75f);
            float u = a - bn * bn * d.Ld * 0.95f;   // distance past the crest line (horns sweep downwind)
            float h;
            if (u < 0f) { float t = Mathf.Clamp01(1f + u / d.Ld); h = Mathf.Pow(t, 1.5f); }
            else h = 1f - Mathf.SmoothStep(0f, 1f, u / (d.H * 1.35f));
            h *= taper * d.H;
            h *= 1f + 0.05f * Mathf.Sin(a * 0.9f + b * 0.17f);   // wind ripples
            return h;
        }

        private static float MesaH(Mesa m, float x, float z)
        {
            float dx = x - m.X, dz = z - m.Z, d2 = dx * dx + dz * dz, lim = m.R * 1.9f;
            if (d2 > lim * lim) return 0f;
            float ang = Mathf.Atan2(dz, dx);
            float R = m.R * (1f + 0.22f * Mathf.Sin(ang * 3f + m.Seed) + 0.12f * Mathf.Sin(ang * 5f + m.Seed * 2f) + 0.12f * (N(x / 19f, z / 19f, 61) - 0.5f));
            float d = Mathf.Sqrt(d2) / R;
            if (d >= 1.9f) return 0f;
            float top = 1f - Mathf.SmoothStep(0.55f, 0.72f, d);
            float q = top * 7f, fl = Mathf.Floor(q);
            float cliff = (fl + Mathf.SmoothStep(0.45f, 0.9f, q - fl)) / 7f;
            float h = d < 0.72f ? 0.35f + 0.65f * cliff : 0.35f * Mathf.Pow(Mathf.Clamp01(1f - (d - 0.72f) / 1.18f), 1.8f);
            return m.H * h * (1f + 0.03f * (N(x / 8f, z / 8f, 63) - 0.5f));
        }

        private static float Window(float arc) => Mathf.SmoothStep(0f, 1f, (arc - ArcLo) / 70f) * (1f - Mathf.SmoothStep(0f, 1f, (arc - ArcHi) / 70f));

        /// <summary>Region D contribution to the terrain: returns the new height (<paramref name="res"/> plus escarpment / mesas / dunes, minus the riverbed).</summary>
        public static float Apply(float x, float z, float res, float dist, int nearIdx, bool near)
        {
            if (!Enabled || x < -330f || x > 640f || z < -260f || z > 760f) return res;
            Prepare();
            float far = Mathf.SmoothStep(0f, 1f, (dist - DesertHeight.CorridorHalf - 22f) / 40f);
            if (far > 0f)
            {
                for (int i = 0; i < Mesas.Length; i++) res += MesaH(Mesas[i], x, z) * far;
                float dn = 0f; for (int i = 0; i < Dunes.Length; i++) dn = Mathf.Max(dn, BarchanH(Dunes[i], x, z));
                if (dn > 0f) res += dn * far;
                if (near)
                {
                    float arc = DesertLayout.TrackArc[nearIdx], w = Window(arc);
                    if (w > 0f)
                    {
                        Vector2 p = new Vector2(x, z), tp = DesertLayout.Track[nearIdx];
                        Vector2 dir = (DesertLayout.Track[Mathf.Min(nearIdx + 3, DesertLayout.Track.Length - 1)] - DesertLayout.Track[Mathf.Max(nearIdx - 3, 0)]).normalized;
                        float lat = -(dir.x * (p.y - tp.y) - dir.y * (p.x - tp.x));   // positive to the LEFT of travel
                        if (lat > EscarpStart - 25f) res += Escarpment(x, z, arc, lat) * w * far;
                    }
                }
            }
            return River(x, z, res);
        }

        private static float Escarpment(float x, float z, float arc, float lat)
        {
            float wx = x + (N(x / 21f, z / 21f, 71) - 0.5f) * 14f, wz = z + (N(x / 21f + 5f, z / 21f, 73) - 0.5f) * 14f;
            float gate = 0.35f + 0.65f * Mathf.SmoothStep(0.22f, 0.5f, N(arc / 58f, 3.7f, 75));        // gaps in the wall: reveals
            float Hs = EscarpHeight * (0.65f + 0.45f * N(arc / 80f, 9.1f, 77)) * gate;
            float t = Mathf.SmoothStep(0f, 1f, (lat - EscarpStart + (N(wx / 33f, wz / 33f, 79) - 0.5f) * 16f) / EscarpRun);
            float q = t * 8f, fl = Mathf.Floor(q);
            float prof = Mathf.Lerp(t, (fl + Mathf.SmoothStep(0.5f, 0.93f, q - fl)) / 8f, 0.72f);
            float gully = 1f - 0.5f * Mathf.Pow(Ridge(wx / 31f, wz / 31f, 81), 3f) * Mathf.SmoothStep(0.15f, 0.7f, t);   // eroded drainage channels
            float plateau = 1f + 0.35f * (N(x / 70f, z / 70f, 83) - 0.5f) * t;
            return Hs * prof * gully * plateau;
        }

        // ---- dry riverbed ----
        private static bool RiverCoords(float x, float z, out float t, out float q, out float cosPh)
        {
            float px = x - JumpC.x, pz = z - JumpC.y;
            t = px * RiverDir.x + pz * RiverDir.y;
            cosPh = Mathf.Cos(t / MeanderLen);
            float env = Mathf.SmoothStep(0f, 1f, Mathf.Abs(t) / 60f);
            q = px * RiverQ.x + pz * RiverQ.y - MeanderAmp * Mathf.Sin(t / MeanderLen) * env;
            return Mathf.Abs(t) < RiverReach && Mathf.Abs(q) < RiverHalfBed + 40f;
        }

        private static float BedHalf(float t) => RiverHalfBed + 3.5f * (N(t / 41f, 2.3f, 85) - 0.5f) * 2f;

        private static float River(float x, float z, float res)
        {
            if (!RiverCoords(x, z, out float t, out float q, out float cosPh)) return res;
            float wb = BedHalf(t), aq = Mathf.Abs(q);
            float floor = JumpY - RiverD - 0.028f * t + 0.18f * (N(x / 9f, z / 9f, 87) - 0.5f) + 0.25f * Mathf.Pow(Ridge(x / 17f, z / 17f, 89), 4f);
            float cut = Mathf.SmoothStep(0.15f, 0.55f, Mathf.Sign(q) * cosPh);   // outer side of the bend: steep cut bank
            float slope = 0.5f + 0.3f * cut;
            float bank = floor + (aq > wb ? slope * (aq - wb) : 0f);
            bank += 14f * Mathf.SmoothStep(380f, RiverReach, Mathf.Abs(t));   // the bed fades into the land at both ends
            // road crossing: sand kicker and washed-out trench (road is across q, within |t| of the crossing line)
            float m = 1f - Mathf.SmoothStep(8f, 17f, Mathf.Abs(t));
            if (m > 0f)
            {
                float kick = KickerH * Mathf.SmoothStep(0f, 1f, (q + 9f) / 7f) * (1f - Mathf.SmoothStep(0f, 1f, (q + 2.2f) / 1.6f));   // ramp up q -9..-2, sharp lip at -2
                float trench = TrenchDepth * (1f - Mathf.SmoothStep(0f, 1f, (q - 4.8f) / 5.5f)) * Mathf.SmoothStep(0f, 1f, (q + 2.4f) / 1.2f);   // wall at the lip, gentle ramp-out on the far side
                bank += (kick - trench) * m * (1f - Mathf.SmoothStep(wb - 3f, wb, aq));
            }
            float k = 2.2f, hmix = Mathf.Clamp01(0.5f + 0.5f * (bank - res) / k);
            return Mathf.Lerp(bank, res, hmix) - k * hmix * (1f - hmix);
        }

        /// <summary>0..1 paint weight of the dry riverbed (pale cracked sand) at (x, z).</summary>
        public static float BedWeight(float x, float z)
        {
            if (x < -330f || x > 640f || z < -260f || z > 760f) return 0f;
            Prepare();
            if (!RiverCoords(x, z, out float t, out float q, out _)) return 0f;
            return 1f - Mathf.SmoothStep(BedHalf(t) - 1f, BedHalf(t) + 9f, Mathf.Abs(q));
        }

        /// <summary>Terrain-paint weight of the strata banding on the escarpment and mesas (0 elsewhere).</summary>
        public static float PaintWeight(float x, float z)
        {
            if (x < -330f || x > 640f || z < -260f || z > 760f) return 0f;
            Prepare();
            if (!DesertLayout.NearestTrack(new Vector2(x, z), 330f, out _, out int i)) return 0f;
            float arc = DesertLayout.TrackArc[i];
            float w = Window(arc) * 0.4f + 0.6f * Mathf.SmoothStep(0f, 1f, (arc - (ArcLo - 80f)) / 80f) * (1f - Mathf.SmoothStep(0f, 1f, (arc - (ArcHi + 120f)) / 80f));
            return Mathf.Clamp01(w);
        }

        // ---- value noise (self-contained) ----
        private static float Hash(int x, int z, int seed)
        {
            unchecked { uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000; }
        }
        private static float N(float x, float z, int seed)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z); float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, zi, seed), Hash(xi + 1, zi, seed), fx), Mathf.Lerp(Hash(xi, zi + 1, seed), Hash(xi + 1, zi + 1, seed), fx), fz);
        }
        private static float Ridge(float x, float z, int seed) => 1f - Mathf.Abs(2f * N(x, z, seed) - 1f);
    }
}
