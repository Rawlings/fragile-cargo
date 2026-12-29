using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// REGION B (Control 10..14, lane REGION-B 2026-12-15): the badlands and railway country. Pure, deterministic height features added on top of
    /// <see cref="DesertHeight"/> (one hook line) plus a small road bump (one hook in DesertLayout): roadside rock walls and cuttings that make the road enclosed
    /// (reveals at corners), a rock-cut under a rail viaduct, a long climb to a plateau, banded gullied badlands hills, huge flat-topped buttes on the horizon and a sinkhole.
    /// Nothing here touches the road corridor (the wall rise starts 10 m off the centreline) and the camp / BigJump arcs are skipped.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure derived tables computed once from the immutable DesertLayout.")]
    public static class DesertRegionB
    {
        public const float WallStart = 10f;          // lateral distance (m) where a roadside wall starts to rise
        public const float DeckLift = 19f;           // rail deck height above the road at the viaduct
        public const float ClimbHeight = 7f;         // plateau the road climbs onto between Control 12 and 13

        public struct Wall { public float A0, A1, HL, HR, Run; public int Seed; public bool Solid; }
        public struct Butte { public float X, Z, R, H; public int Seed; }

        private static bool _init;
        public static Wall[] Walls;
        public static Butte[] Buttes;
        public static float ViaductArc, PortalArc, ArcLo, ArcHi, CenotArc;
        public static Vector2 CenotePos; public const float CenoteR = 21f, CenoteDepth = 12f;

        private static float ArcOf(int c, float off) { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k); return DesertLayout.TrackArc[Mathf.Max(k, 0)] + off; }

        /// <summary>Road elevation bump (m) at route arc s: the climb to the plateau (called from the DesertLayout static constructor, so it takes its arcs).</summary>
        public static float RoadBump(float s, float arc12, float arc13)
        {
            float up = Mathf.SmoothStep(0f, 1f, (s - (arc12 + 30f)) / 85f), down = 1f - Mathf.SmoothStep(0f, 1f, (s - (arc13 - 100f)) / 90f);
            return ClimbHeight * up * down;
        }

        /// <summary>1 across the canyon-vista stretch (Control 10 +0..+300 m), smooth edges: the left-hand bluff is withdrawn so the canyon is the foreground.</summary>
        public static float VistaMask(float arc) { float a = ArcOf(10, 0f); return Mathf.SmoothStep(0f, 1f, (arc - (a - 90f)) / 60f) * (1f - Mathf.SmoothStep(0f, 1f, (arc - (a + 340f)) / 50f)); }

        public static float ArcOfControl(int c, float off) => ArcOf(c, off);

        private static readonly object Lock = new object();

        private static void Init()
        {
            if (_init) return;
            lock (Lock) { if (!_init) InitLocked(); }
        }

        private static void InitLocked()
        {
            float a10 = ArcOf(10, 0f), a11 = ArcOf(11, 0f), a12 = ArcOf(12, 0f), a13 = ArcOf(13, 0f), a14 = ArcOf(14, 0f);
            ViaductArc = a12 + (a13 - a12) * 0.5f + 5f; PortalArc = a14 - 78f; ArcLo = a10 - 130f; ArcHi = a14;
            Walls = new[]
            {
                new Wall { A0 = a10 - 40f, A1 = a11 - 105f, HL = 19f, HR = 12f, Run = 22f, Seed = 3 },                          // badlands gully: tall left bluff, lower gapped right
                new Wall { A0 = a12 + 20f, A1 = a13 - 15f, HL = DeckLift, HR = DeckLift, Run = 21f, Seed = 5, Solid = true },     // the gorge under the rail viaduct
                new Wall { A0 = a13 + 20f, A1 = a14 - 28f, HL = 20f, HR = 20f, Run = 19f, Seed = 7, Solid = true },               // rock cutting to the tunnel portal
            };
            // buttes on the horizon: coarse hashed grid, kept well off the road and inside the region
            var l = new List<Butte>();
            const float cell = 150f;
            for (int cx = Mathf.FloorToInt(120f / cell); cx <= Mathf.FloorToInt(1000f / cell); cx++)
                for (int cz = Mathf.FloorToInt(-950f / cell); cz <= Mathf.FloorToInt(120f / cell); cz++)
                {
                    float r1 = Hash(cx, cz, 11), r2 = Hash(cx, cz, 13), r3 = Hash(cx, cz, 17), r4 = Hash(cx, cz, 19);
                    if (r1 > 0.7f) continue;
                    var b = new Butte { X = (cx + 0.15f + 0.7f * r2) * cell, Z = (cz + 0.15f + 0.7f * r3) * cell, R = 42f + 42f * r4, H = 26f + 34f * Hash(cx, cz, 23), Seed = cx * 31 + cz };
                    if (!DesertLayout.NearestTrack(new Vector2(b.X, b.Z), 420f, out float d, out int idx)) continue;
                    float arc = DesertLayout.TrackArc[idx];
                    if (d < b.R * 1.1f + 45f || d > 400f || arc < ArcLo || arc > ArcHi + 40f) continue;
                    if (arc > a10 - 60f && arc < a10 + 520f) continue;   // REVEAL4: nothing faceted standing in the canyon-vista foreground
                    l.Add(b);
                }

            Buttes = l.ToArray();
            // sinkhole: right of the road in the badlands gully, a lip 24 m off the verge
            CenotArc = a10 + 55f;
            Vector2 p = At(CenotArc, out Vector2 dir);
            CenotePos = p + new Vector2(dir.y, -dir.x) * 52f;
            _init = true;
        }

        /// <summary>Track position at arc s plus its travel direction.</summary>
        public static Vector2 At(float s, out Vector2 dir)
        {
            int i = 0;
            while (i < DesertLayout.TrackArc.Length - 2 && DesertLayout.TrackArc[i] < s) i++;
            int a = Mathf.Max(i - 3, 0), b = Mathf.Min(i + 3, DesertLayout.Track.Length - 1);
            dir = (DesertLayout.Track[b] - DesertLayout.Track[a]).normalized;
            return DesertLayout.Track[i];
        }

        public static void Prepare() => Init();

        /// <summary>Height (m) the rail bed has at lateral distance d from the viaduct line's centre (the deck level above the road, easing to the ground far out). x = road-parallel offset.</summary>
        public static float BedY(float roadY, float lateral) => roadY + DeckLift * (1f - Mathf.SmoothStep(0f, 1f, (lateral - 120f) / 150f));

        /// <summary>Height added at (x, z); (dist, nearIdx) are the caller's nearest-track results (nearIdx < 0 when none).</summary>
        public static float Delta(float x, float z, float dist, int nearIdx, float baseY)
        {
            if (x < 90f || x > 1050f || z < -1000f || z > 160f) return 0f;
            Init();
            float res = 0f;
            for (int i = 0; i < Buttes.Length; i++) res += ButteH(Buttes[i], x, z);
            if (nearIdx < 0) return res;
            float arc = DesertLayout.TrackArc[nearIdx];
            if (arc < ArcLo || arc > ArcHi + 60f) return res;
            Vector2 p = new Vector2(x, z), tp = DesertLayout.Track[nearIdx];
            Vector2 dir = (DesertLayout.Track[Mathf.Min(nearIdx + 3, DesertLayout.Track.Length - 1)] - DesertLayout.Track[Mathf.Max(nearIdx - 3, 0)]).normalized;
            float side = (dir.x * (p.y - tp.y) - dir.y * (p.x - tp.x)) >= 0f ? -1f : 1f;   // +1 = right of travel
            float alongOff = Vector2.Dot(p - tp, dir);

            // roadside walls
            float wall = 0f;
            for (int w = 0; w < Walls.Length; w++)
            {
                Wall W = Walls[w];
                float env = Mathf.SmoothStep(0f, 1f, (arc - W.A0) / 30f) * (1f - Mathf.SmoothStep(0f, 1f, (arc - (W.A1 - 30f)) / 30f));
                if (env <= 0f) continue;
                float H = side > 0f ? W.HR : W.HL;
                if (side < 0f && w == 0) H *= 1f - VistaMask(arc);   // REVEAL4: no wedge wall on the vista side of the road
                if (H <= 0f) continue;
                float gate = W.Solid ? 1f : Mathf.SmoothStep(0.30f, 0.50f, N(arc / 46f + W.Seed * 7f, side * 3f + W.Seed, 41));
                float dd = dist + (N(x / 15f, z / 15f, 43 + W.Seed) - 0.5f) * 5f;
                float run = W.Run;
                if (w == 2) run = Mathf.Lerp(W.Run, 7f, 1f - Mathf.SmoothStep(8f, 46f, Mathf.Abs(arc - PortalArc)));   // steep cliff flanks around the tunnel portal
                float t = Mathf.SmoothStep(0f, 1f, (dd - WallStart) / run);
                float q = t * 5f, fl = Mathf.Floor(q);
                float prof = Mathf.Lerp(t, (fl + Mathf.SmoothStep(0.3f, 1.0f, q - fl)) / 5f, 0.22f);   // HORIZON2: 0.5 -> 0.22, the 5 risers aliased into zig-zag chevrons on the 2.8 m heightmap
                float fall = 1f - Mathf.SmoothStep(0f, 1f, (dd - 85f) / 80f);
                wall = Mathf.Max(wall, H * (0.22f + 0.78f * gate) * prof * fall * env * (0.93f + 0.14f * N(x / 9f, z / 9f, 47)));
            }

            res += wall;

            // gullied badlands hills with ridged noise, blended in away from the road; present across the whole region
            float zone = Mathf.SmoothStep(0f, 1f, (arc - ArcLo) / 120f) * (1f - Mathf.SmoothStep(0f, 1f, (arc - (ArcHi - 60f)) / 60f));
            float away = Mathf.SmoothStep(0f, 1f, (dist - 38f) / 80f);
            if (zone > 0f && away > 0f)
            {
                float n1 = Ridge(x / 58f, z / 58f, 51), n2 = Ridge(x / 23f + 4f, z / 23f, 53);
                res += (10f * n1 * n1 + 3.5f * n2) * zone * away;
            }

            // sinkhole
            float cd = Vector2.Distance(p, CenotePos);
            if (cd < CenoteR * 2.2f)
            {
                float t = Mathf.Clamp01(cd / CenoteR);
                res -= CenoteDepth * (1f - Mathf.SmoothStep(0.55f, 1f, t)) * (1f - 0.18f * N(x / 6f, z / 6f, 55));
                res += 3.2f * Mathf.Exp(-Mathf.Pow((cd - CenoteR * 1.12f) / 5.5f, 2f));   // a raised lip
            }

            // rail embankment across the gorge: bed at deck level on both arms (the truss deck spans the road between them)
            float vs = arc - ViaductArc;
            if (Mathf.Abs(vs) < 60f && dist > 8f)
            {
                float roadY = DesertLayout.TerrainElev[nearIdx];
                float lateral = dist;
                float bed = BedY(roadY, lateral);
                float s = Mathf.Abs(vs + alongOff);
                float edge = bed - Mathf.Max(0f, s - 5f) * 0.7f;
                float cur = baseY + res;
                float arm = Mathf.SmoothStep(0f, 1f, (lateral - 22f) / 8f) * (1f - Mathf.SmoothStep(0f, 1f, (lateral - 250f) / 30f));
                if (edge > cur && arm > 0f) res += (edge - cur) * arm;
            }

            return res;
        }

        private static float ButteH(Butte b, float x, float z)
        {
            float dx = x - b.X, dz = z - b.Z;
            float d2 = dx * dx + dz * dz, lim = b.R * 1.7f;
            if (d2 > lim * lim) return 0f;
            float ang = Mathf.Atan2(dz, dx);
            float R = b.R * (1f + 0.22f * Mathf.Sin(ang * 3f + b.Seed) + 0.12f * Mathf.Sin(ang * 5f + b.Seed * 2f) + 0.1f * (N(x / 17f, z / 17f, 61) - 0.5f));
            float d = Mathf.Sqrt(d2) / R;
            if (d >= 1.6f) return 0f;
            float top = 1f - Mathf.SmoothStep(0.5f, 0.62f, d);                    // cliff band 0.5..0.62 in 4 ledges
            float q = top * 4f, fl = Mathf.Floor(q);
            float cliff = Mathf.Lerp(top, (fl + Mathf.SmoothStep(0.5f, 0.92f, q - fl)) / 4f, 0.45f);   // HORIZON2: ledges eased (aliased into sawtooth ridges)
            float h = d < 0.62f ? 0.45f + 0.55f * cliff : 0.45f * Mathf.Pow(Mathf.Clamp01(1f - (d - 0.62f) / 0.98f), 1.7f);   // scree skirt below the cliffs
            float lumps = 1f + 0.03f * (N(x / 9f, z / 9f, 63) - 0.5f);
            return b.H * h * lumps;
        }

        // ---- value noise helpers (private to this file so the maths is self-contained) ----
        private static float Hash(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private static float N(float x, float z, int seed)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, zi, seed), Hash(xi + 1, zi, seed), fx), Mathf.Lerp(Hash(xi, zi + 1, seed), Hash(xi + 1, zi + 1, seed), fx), fz);
        }

        private static float Ridge(float x, float z, int seed) => 1f - Mathf.Abs(2f * N(x, z, seed) - 1f);

        /// <summary>Terrain-paint zone weight 0..1 for region B (cheap bounding-box reject first); used by DesertTerrain for strata banding.</summary>
        public static float PaintWeight(float x, float z)
        {
            if (x < 90f || x > 1050f || z < -1000f || z > 160f) return 0f;
            Init();
            if (!DesertLayout.NearestTrack(new Vector2(x, z), 260f, out _, out int i)) return 0f;
            float arc = DesertLayout.TrackArc[i];
            return Mathf.SmoothStep(0f, 1f, (arc - ArcLo) / 80f) * (1f - Mathf.SmoothStep(0f, 1f, (arc - (ArcHi - 20f)) / 60f));
        }

        /// <summary>Strata banding weights (red / pale / ochre / dark) for height h with noise offset.</summary>
        public static void Bands(float h, float n, out float red, out float pale, out float ochre, out float dark)
        {
            float f = Mathf.Repeat(h * 0.21f + n * 0.9f, 1f);
            float S(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3f - 2f * t); }
            red = S(0.02f, 0.1f, f) * (1f - S(0.26f, 0.34f, f));
            pale = S(0.30f, 0.38f, f) * (1f - S(0.50f, 0.58f, f));
            ochre = S(0.54f, 0.62f, f) * (1f - S(0.78f, 0.86f, f));
            dark = S(0.82f, 0.88f, f) + (1f - S(0.0f, 0.03f, f));
            dark = Mathf.Clamp01(dark) * 0.7f;
        }
    }
}
