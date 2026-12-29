using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Lane DUNESEA (2026-12-16): Region E "Singing Dunes" - the megadune sea around the hairpin massif (route arc <see cref="ArcLo"/> .. <see cref="ArcHi"/>, the DuneSea zone's first stretch, Control 4 .. 6).
    /// Pure, deterministic height features hooked into <see cref="DesertHeight.Height"/> with ONE line (<see cref="Apply"/>); zone masks come from <see cref="DesertBiomes"/> edges, never world coordinates.
    ///  - MEGADUNES: crescent dunes 18..62 m tall (taller on the north, lower on the south so the crest of the road looks out over the sea) with a long gentle windward ramp, a knife-sharp crest and a steep slip face.
    ///    Wind blows from the north-north-west; horns trail downwind. A dune is only kept when its whole body stays clear of the road (the road keeps its own massif bench, grade and corridor).
    ///  - ENTRY WALL: a smooth sand wall across the road at the zone edge with a cleft the road runs through (its sides hide the sea until the cleft is passed; never touches the road corridor).
    ///  - INTERDUNE: a flat clay pan with a DRY LAKE (cracked clay centre, salt crust rim) in the lee of the sea south of the descent, a lone grove of dead trees on sand mounds on its lee shore, and a HERO
    ///    rock island (wind-eroded sandstone) on the pan's windward shore.
    /// Nothing here edits the road corridor: |dist| &lt; <see cref="RoadClear"/> keeps the exact heights it had before.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure feature tables built once from the immutable DesertLayout.")]
    public static class DesertRegionE
    {
        public struct Mega { public float X, Z, H, Wd, Ld, Lee, Curl; public int Seed; public bool North; }
        public struct Tree { public float X, Z, Scale, Yaw, Mound; }

        /// <summary>Test/shot switch (-regioneoff or FC_DUNESEA_OFF=1): false = the region adds nothing (before/after comparisons).</summary>
        public static bool Enabled = System.Environment.GetEnvironmentVariable("FC_DUNESEA_OFF") != "1";
        public static readonly Vector2 Wind = new Vector2(0.2f, -0.98f).normalized;   // blows from the NNW towards the SSE; crest lines run roughly east-west
        public const float RoadClear = 14f;
        public const float CellSize = 100f, MaxRoadDist = 385f;
        public const float LakeRadius = 60f, PanRadius = 105f, SaltRim = 14f;
        public const float EntryHalf = 58f, EntryHeight = 14f, EntryCore = 34f, EntryReach = 120f, EntryGap = 9f, EntryGapRun = 56f, EntryEnd = 56f;

        public static float ArcLo, ArcHi;
        public static Mega[] Megas = new Mega[0];
        public static Tree[] Grove = new Tree[0];
        public static Vector2 LakeC, IslandC; public static float IslandYaw;
        public static Vector2 EntryP, EntryD, EntryR; public static float EntryArc;
        public static Vector2 CrestA, CrestD, CrestN; public static float CrestLen;
        private static Vector2 _lo, _hi;
        private static Vector2[] _win = new Vector2[0], _oth = new Vector2[0];   // road samples inside the zone window / outside it (for the dune-row envelope)
        private static bool _init; private static readonly object Lock = new object();
        [System.ThreadStatic] private static bool _inFloor;
        private static float _floorY; private static bool _floorKnown;

        public static void Prepare() { if (!_init) lock (Lock) { if (!_init) Init(); } }

        private static float ArcOf(int c) { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k); return DesertLayout.TrackArc[Mathf.Max(k, 0)]; }
        private static float Sm(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        public static Vector2 At(float s, out Vector2 dir) => DesertRegionB.At(s, out dir);

        private static void Init()
        {
            ArcLo = DesertBiomes.Edge(1); ArcHi = ArcOf(6) + 50f;   // DUNESEA2: widened to Region D's start (D.ArcLo = Control 6 + 90; D's own window fades in over 70 m)
            var f = CanyonSetPieces.At(ArcLo); EntryP = f.P; EntryD = f.D; EntryR = f.R; EntryArc = ArcLo;
            Vector2 c5 = new Vector2(DesertLayout.Control[5].x, DesertLayout.Control[5].z);
            // knife crest: the massif's spine (same line DesertRoadFit's ridge follows: apex nose c5 + (28, -8) to c5 + (230, -10))
            CrestA = c5 + new Vector2(28f, -8f); Vector2 cb = c5 + new Vector2(230f, -10f); CrestLen = Vector2.Distance(CrestA, cb); CrestD = (cb - CrestA) / CrestLen; CrestN = -Wind;
            // interdune pan + dry lake: south of the descent, 230 m to the right of the road at the foot of the slip face
            Vector2 pd; Vector2 pp = At(ArcHi - 95f, out pd); LakeC = pp + new Vector2(pd.y, -pd.x) * 235f;
            // hero rock island: on the pan's windward (north-west) shore, in sight from the descent
            IslandC = LakeC - Wind * (PanRadius * 0.95f) + new Vector2(-Wind.y, Wind.x) * 34f; IslandYaw = Mathf.Atan2(Wind.x, Wind.y) * Mathf.Rad2Deg + 14f;
            // track samples of the window (for clearance)
            var road = new List<Vector2>();
            for (int i = 0; i < DesertLayout.Track.Length; i++) { float a = DesertLayout.TrackArc[i]; if (a > ArcLo - 140f && a < ArcHi + 140f) road.Add(DesertLayout.Track[i]); }
            _lo = new Vector2(float.MaxValue, float.MaxValue); _hi = -_lo;
            foreach (Vector2 q in road) { _lo = Vector2.Min(_lo, q); _hi = Vector2.Max(_hi, q); }
            _lo -= Vector2.one * (MaxRoadDist + 160f); _hi += Vector2.one * (MaxRoadDist + 160f);
            var wl = new List<Vector2>(); var ol = new List<Vector2>();
            for (int i = 0; i < DesertLayout.Track.Length; i += 2)
            {
                Vector2 q = DesertLayout.Track[i]; float a = DesertLayout.TrackArc[i];
                if (q.x < _lo.x - 100f || q.x > _hi.x + 100f || q.y < _lo.y - 100f || q.y > _hi.y + 100f) continue;
                if (a >= ArcLo && a <= ArcHi) wl.Add(q); else ol.Add(q);
            }

            _win = wl.ToArray(); _oth = ol.ToArray();
            var ms = new List<Mega>();
            for (int cx = Mathf.FloorToInt(_lo.x / CellSize); cx <= Mathf.FloorToInt(_hi.x / CellSize); cx++)
                for (int cz = Mathf.FloorToInt(_lo.y / CellSize); cz <= Mathf.FloorToInt(_hi.y / CellSize); cz++)
                {
                    float r1 = Hash(cx, cz, 21), r2 = Hash(cx, cz, 23), r3 = Hash(cx, cz, 25), r4 = Hash(cx, cz, 27), r5 = Hash(cx, cz, 29);
                    Vector2 c = new Vector2((cx + 0.15f + 0.7f * r1) * CellSize, (cz + 0.15f + 0.7f * r2) * CellSize);
                    if (!DesertLayout.NearestTrack(c, MaxRoadDist + 40f, out float dist, out _) || dist < 45f) continue;
                    if (!InZone(c.x, c.y)) continue;
                    if (r3 > 0.93f) continue;
                    if (Vector2.Distance(c, LakeC) < PanRadius + 40f || Vector2.Distance(c, IslandC) < 70f) continue;
                    bool north = c.y > c5.y - 30f || c.x < c5.x - 140f;
                    float H0 = north ? 56f + 24f * r4 : 40f + 20f * r4;   // DUNESEA2: 40..80 m
                    bool ok = false; Mega m = default;
                    for (int tries = 0; tries < 6 && !ok; tries++)
                    {
                        float H = H0 * Mathf.Pow(0.82f, tries);
                        if (H < 13f) break;
                        m = new Mega { X = c.x, Z = c.y, H = H, Wd = 70f + 1.1f * H + 30f * r5, Ld = 60f + 3.4f * H, Lee = 2.0f * H, Seed = cx * 131 + cz * 17, North = north };
                        m.Curl = 0.5f * m.Wd;
                        ok = BodyInZone(m) && ClearOfRoad(m, road, 0.6f, 32f);   // the dune may not rise anywhere near a road sample (else a smaller one is tried)
                    }

                    if (ok) ms.Add(m);
                }

            // satellite barchans (7..16 m): the small dunes that make a sea of it, only where no megadune already stands
            const float cell2 = 64f;
            for (int cx = Mathf.FloorToInt(_lo.x / cell2); cx <= Mathf.FloorToInt(_hi.x / cell2); cx++)
                for (int cz = Mathf.FloorToInt(_lo.y / cell2); cz <= Mathf.FloorToInt(_hi.y / cell2); cz++)
                {
                    float r1 = Hash(cx, cz, 41), r2 = Hash(cx, cz, 43), r3 = Hash(cx, cz, 45), r4 = Hash(cx, cz, 47);
                    if (r3 > 0.62f) continue;
                    Vector2 c = new Vector2((cx + 0.15f + 0.7f * r1) * cell2, (cz + 0.15f + 0.7f * r2) * cell2);
                    if (!DesertLayout.NearestTrack(c, MaxRoadDist, out float dist, out _) || dist < 75f || !InZone(c.x, c.y)) continue;
                    if (Vector2.Distance(c, LakeC) < PanRadius + 30f || Vector2.Distance(c, IslandC) < 60f) continue;
                    float H = 12f + 14f * r4;
                    var m = new Mega { X = c.x, Z = c.y, H = H, Wd = 30f + 1.8f * H, Ld = 30f + 4.6f * H, Lee = 2.0f * H, Seed = cx * 71 + cz * 13, North = false };
                    m.Curl = 0.5f * m.Wd;
                    if (!BodyInZone(m)) continue;
                    bool clear = true;
                    clear = ClearOfRoad(m, road, 0.4f, 40f);
                    for (int i = 0; i < ms.Count && clear; i++) if (MegaH(ms[i], c.x, c.y) > 1.5f || MegaH(ms[i], c.x + Wind.x * m.Ld * 0.5f, c.y + Wind.y * m.Ld * 0.5f) > 1.5f) clear = false;
                    if (clear) ms.Add(m);
                }

            Megas = ms.ToArray();
            // dead grove on the lake's lee (south-south-east) shore, each tree on a wind-built mound (nebkha)
            var tr = new List<Tree>();
            Vector2 shore = LakeC + Wind * (LakeRadius + 26f), side = new Vector2(-Wind.y, Wind.x);
            for (int i = 0; i < 15; i++)
            {
                float u = (i + Hash(i, 3, 5)) / 15f, ang = u * 6.2832f * 2.7f, rad = 6f + 38f * Mathf.Sqrt(Hash(i, 7, 9));
                Vector2 p = shore + side * (Mathf.Cos(ang) * rad * 1.5f) + Wind * (Mathf.Sin(ang) * rad * 0.7f);
                tr.Add(new Tree { X = p.x, Z = p.y, Scale = 0.9f + 0.7f * Hash(i, 11, 13), Yaw = 360f * Hash(i, 13, 17), Mound = 1.2f + 1.3f * Hash(i, 15, 19) });
            }

            Grove = tr.ToArray();
            _init = true;
        }

        /// <summary>True when the point's nearest road sample lies in the zone (route arc between the entry edge and the hand-over to region D, with the gate margin).</summary>
        public static bool InZone(float x, float z)
        {
            if (!DesertLayout.NearestTrack(new Vector2(x, z), MaxRoadDist + 120f, out _, out int i)) return false;
            float a = DesertLayout.TrackArc[i];
            return a > ArcLo - DesertBiomes.GateRun - 20f && a < ArcHi + DesertBiomes.GateRun + 20f;
        }

        private static bool ClearOfRoad(in Mega m, List<Vector2> road, float maxH, float lateral)
        {
            Vector2 c = new Vector2(m.X, m.Z);
            for (int i = 0; i + 2 < road.Count; i += 2)
            {
                Vector2 p = road[i];
                if ((p - c).sqrMagnitude > 700f * 700f) continue;
                Vector2 d = (road[i + 2] - p).normalized, n = new Vector2(-d.y, d.x) * lateral;
                if (MegaH(m, p.x, p.y) > maxH || MegaH(m, p.x + n.x, p.y + n.y) > maxH || MegaH(m, p.x - n.x, p.y - n.y) > maxH) return false;
            }

            return true;
        }

        /// <summary>A megadune is kept only when its centre, crest ends, windward foot and slip-face toe all lie in the zone (it must not spill into a neighbour's land).</summary>
        public static bool BodyInZone(in Mega m)
        {
            Vector2 side = new Vector2(-Wind.y, Wind.x);
            Vector2 c = new Vector2(m.X, m.Z);
            Vector2[] pts = { c, c + side * (m.Wd * 0.9f) + Wind * (0.81f * m.Curl), c - side * (m.Wd * 0.9f) + Wind * (0.81f * m.Curl), c - Wind * (m.Ld * 0.8f), c + Wind * (m.Lee * 0.9f) };
            foreach (Vector2 q in pts) if (!InZone(q.x, q.y)) return false;
            // the whole footprint must stay inside the ground that still has a 'near' road (400 m): beyond it the terrain is not given the dune and the edge would be a cliff
            for (int ia = 0; ia <= 5; ia++)
                for (int ib = -2; ib <= 2; ib++)
                {
                    Vector2 q = c + Wind * Mathf.Lerp(-m.Ld * 1.0f, m.Lee * 1.0f + m.Curl, ia / 5f) + side * (ib * 0.5f * m.Wd);
                    if (MegaH(m, q.x, q.y) > 0.6f && !DesertLayout.NearestTrack(q, DesertHeight.FarRange - 15f, out _, out _)) return false;   // DUNESEA2: only where the dune actually has height
                }

            return true;
        }

        /// <summary>
        /// Replaces the road profile across the zone entry with one cubic Hermite between its two ends (same height and slope at both): the raw profile had a 34 % kink (~20 m at Control 4, the
        /// Catmull-Rom through the hairpin turn) between two 10 % stretches. Run on both elevation tables from <see cref="DesertLayout"/>'s static init (arguments only). Grade after: under <see cref="GradeCap"/>.
        /// </summary>
        public const float GradeCap = 0.2f;
        public static void EaseRoad(float[] arc, float[] elev, float[] terr, int from, float entryEdge)
        {
            if (System.Environment.GetEnvironmentVariable("FC_DUNESEA_OFF") == "1") return;
            float a0 = entryEdge - 120f, a1 = entryEdge + 170f;
            int i0 = from; while (i0 < arc.Length - 1 && arc[i0] < a0) i0++;
            int i1 = i0; while (i1 < arc.Length - 1 && arc[i1] < a1) i1++;
            if (i1 - i0 < 10) return;
            foreach (float[] y in new[] { elev, terr })
            {
                float s0 = arc[i0], s1 = arc[i1], L = s1 - s0, y0 = y[i0], y1 = y[i1];
                float m0 = Slope(arc, y, i0, from), m1 = Slope(arc, y, i1, from);
                for (int i = i0; i <= i1; i++)
                {
                    float t = (arc[i] - s0) / L, t2 = t * t, t3 = t2 * t;
                    float h = (2f * t3 - 3f * t2 + 1f) * y0 + (t3 - 2f * t2 + t) * L * m0 + (-2f * t3 + 3f * t2) * y1 + (t3 - t2) * L * m1;
                    float w = Sm((arc[i] - s0) / 40f) * (1f - Sm((arc[i] - s1) / 40f)) * 0f + 1f;   // the Hermite meets the raw profile with equal height and slope at both ends
                    y[i] = Mathf.Lerp(y[i], h, w);
                }
            }
        }

        private static float Slope(float[] arc, float[] y, int i, int from)
        {
            int a = i, b = i; while (a > from && arc[i] - arc[a] < 24f) a--; while (b < arc.Length - 1 && arc[b] - arc[i] < 24f) b++;
            return (y[b] - y[a]) / Mathf.Max(arc[b] - arc[a], 1f);
        }

        // ---- megadune ----

        /// <summary>Height (m) of one crescent megadune at (x, z): windward ramp, knife crest, steep slip face, horns trailing downwind, small ripples on the windward side.</summary>
        public static float MegaH(in Mega d, float x, float z) => MegaProfile(d, x, z, out _, out _);

        /// <summary>Same, also returns u (m past the crest line, negative = windward) and the 0..1 height fraction.</summary>
        public static float MegaProfile(in Mega d, float x, float z, out float u, out float frac)
        {
            u = 0f; frac = 0f;
            float dx = x - d.X, dz = z - d.Z;
            float a = dx * Wind.x + dz * Wind.y, b = -dx * Wind.y + dz * Wind.x;
            if (Mathf.Abs(b) > d.Wd * 1.05f || a < -d.Ld * 1.15f - d.Curl || a > d.Lee * 1.3f + d.Curl) return 0f;
            a += Mathf.Sin(b * 0.021f + d.Seed) * 7f + Mathf.Sin(b * 0.057f + d.Seed * 0.3f) * 2.5f;   // the crest line wanders: no ruler-straight arcs
            float bn = b / d.Wd, taper = Mathf.Pow(Mathf.Clamp01(1f - bn * bn), 1.35f);
            u = a - bn * bn * d.Curl;   // horns trail downwind
            float h;
            if (u < 0f) { float t = Mathf.Clamp01(1f + u / d.Ld); h = Mathf.Pow(t, 1.35f); }
            else { float v = Mathf.Clamp01(u / d.Lee); h = 1f - (0.5f * v + 0.5f * Sm(v)); }
            frac = h * taper;
            float res = frac * d.H;
            if (u < 0f && res > 0.5f) res += 0.2f * Mathf.Sin(a * 0.55f + b * 0.11f + Mathf.Sin(b * 0.05f) * 2f) * Mathf.Min(1f, res / 6f);   // windward wind ripples
            return res;
        }

        /// <summary>Region E contribution to the terrain: returns the new height at (x, z). <paramref name="res"/> is everything below it (route land, massif, other regions).</summary>
        public static float Apply(float x, float z, float res, float dist, int nearIdx, bool near)
        {
            if (!Enabled) return res;
            Prepare();
            if (x < _lo.x || x > _hi.x || z < _lo.y || z > _hi.y) return res;
            if (!near) nearIdx = 0;   // DUNESEA2: past the 400 m 'near' range the dunes still add their (tapering) tails: cutting them there made a circular cliff
            // position-based (never keyed on the nearest sample's arc: that cuts ruler-straight edges where two legs of the hairpin meet): each dune was admitted by InZone / BodyInZone at build time
            float add = (near ? EntryWall(x, z, dist, DesertLayout.TrackArc[nearIdx]) : 0f) + CrestK(x, z, dist) + RowsH(x, z, res, dist);
            float far = Sm((dist - RoadClear - 8f) / 90f);
            if (far > 0f)
            {
                float dn = 0f; for (int i = 0; i < Megas.Length; i++) { float h = MegaH(Megas[i], x, z); if (h > dn) dn = h; }
                add += dn * far;
                for (int i = 0; i < Grove.Length; i++) { float dx = x - Grove[i].X, dz = z - Grove[i].Z, r2 = dx * dx + dz * dz, rr = Grove[i].Mound * 3.2f; if (r2 < rr * rr * 4f) add += Grove[i].Mound * Mathf.Exp(-r2 / (rr * rr)) * far; }
            }

            res += add;
            return PanBasin(x, z, res, dist);
        }

        /// <summary>The entry wall: a smooth sand ridge across the road at the zone edge, a cleft that follows the road (zero inside the road corridor), gentle wandering crest line.</summary>
        public static float EntryWall(float x, float z, float dist, float nearArc)
        {
            if (DesertBiomes.Off) return 0f;
            float qx = x - EntryP.x, qz = z - EntryP.y, s = qx * EntryD.x + qz * EntryD.y, l = qx * EntryR.x + qz * EntryR.y, al = Mathf.Abs(l);
            if (Mathf.Abs(s) > EntryHalf + 2f || al > EntryReach) return 0f;
            float along = Sm((EntryHalf - Mathf.Abs(s)) / EntryEnd), lat = 1f - Sm((al - EntryCore) / (EntryReach - EntryCore)), wall = Sm((dist - EntryGap) / EntryGapRun);
            float crest = 0.94f + 0.1f * Mathf.Sin(s * 0.05f + l * 0.03f + 1.3f);
            return EntryHeight * along * lat * wall * crest;
        }

        // ---- dune rows: the sea itself ----
        // Transverse crest lines (perpendicular to the wind), 175 m apart, meandering and bifurcating (phase noise), each with a long gentle windward ramp and a short sharp slip face. Their
        // strength is an envelope of the distance to the zone's road samples (smooth and position-based: no Voronoi edges), zero wherever another stretch of road is nearer than the zone's.
        public const float RowWave = 270f, RowLeeShare = 0.36f, RowEnvNear = 230f, RowEnvFar = 385f;

        /// <summary>0..1 envelope of the dune rows at (x, z): 1 within <see cref="RowEnvNear"/> of the zone's road, 0 beyond <see cref="RowEnvFar"/> and wherever other road is as near.</summary>
        public static float RowEnvelope(float x, float z)
        {
            float dw = float.MaxValue;
            for (int i = 0; i < _win.Length; i++) { float dx = x - _win[i].x, dz = z - _win[i].y, d = dx * dx + dz * dz; if (d < dw) dw = d; }
            dw = Mathf.Sqrt(dw);
            if (dw >= RowEnvFar) return 0f;
            float dO = float.MaxValue;
            for (int i = 0; i < _oth.Length; i++) { float dx = x - _oth[i].x, dz = z - _oth[i].y, d = dx * dx + dz * dz; if (d < dO) dO = d; }
            dO = Mathf.Sqrt(dO);
            return (1f - Sm((dw - RowEnvNear) / (RowEnvFar - RowEnvNear))) * Sm((dO - dw) / 60f);
        }

        /// <summary>Row phase 0..1 (windward foot .. lee toe) and strength (m) at (x, z), before the envelope.</summary>
        public static void RowAt(float x, float z, out float phase, out float amp)
        {
            float s = x * Wind.x + z * Wind.y, b = -x * Wind.y + z * Wind.x;
            float phi = s / RowWave + 0.55f * (N2(b / 230f, s / 330f, 61) - 0.5f) + 0.12f * Mathf.Sin(b / 41f + 1.3f);
            phase = phi - Mathf.Floor(phi);
            amp = 24f + 26f * N2(x / 200f, z / 200f, 63);   // DUNESEA2: 24..50 m
        }

        public static float RowProfile(float phase)
        {
            const float split = 1f - RowLeeShare;
            if (phase < split) return Mathf.Pow(phase / split, 1.25f);
            float v = (phase - split) / RowLeeShare;
            return 1f - (0.5f * v + 0.5f * Sm(v));
        }

        private static float N2(float x, float z, int seed)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z); float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, zi, seed), Hash(xi + 1, zi, seed), fx), Mathf.Lerp(Hash(xi, zi + 1, seed), Hash(xi + 1, zi + 1, seed), fx), fz);
        }

        /// <summary>Dune-row height (m) at (x, z) given the terrain height <paramref name="baseH"/> below it (rows fade out on the already-high massif) and the road distance.</summary>
        public static float RowsH(float x, float z, float baseH, float dist)
        {
            float far = Sm((dist - RoadClear - 8f) / 150f);
            if (far <= 0f) return 0f;
            float env = RowEnvelope(x, z);
            if (env <= 0f) return 0f;
            RowAt(x, z, out float ph, out float amp);
            float hiGround = 1f - Sm((baseH - 42f) / 26f);
            float ripple = ph < 1f - RowLeeShare ? 0.18f * Mathf.Sin(x * 0.6f - z * 0.2f + Mathf.Sin(z * 0.05f) * 2f) * Mathf.Min(1f, ph * 4f) : 0f;
            return (amp * RowProfile(ph) + ripple) * env * far * hiGround;
        }

        // ---- knife crest on the hairpin massif ----
        // The massif the road climbs (DesertRoadFit) is a smooth Gaussian bulk. Its spine, from the apex nose east between the two legs, gets a knife-edge crest line: a gentle windward (north)
        // flank and a short, steep slip face (south), so the road rides a real crest. Never within the road corridor (faded in from RoadClear + 8 m).
        public const float CrestHeight = 32f, CrestWind = 80f, CrestLee = 48f;
        private static float CrestK(float x, float z, float dist)
        {
            float far = Sm((dist - RoadClear - 8f) / 90f);
            if (far <= 0f) return 0f;
            float ux = x - CrestA.x, uz = z - CrestA.y, u = ux * CrestD.x + uz * CrestD.y;
            if (u < -50f || u > CrestLen + 70f) return 0f;
            float v = ux * CrestN.x + uz * CrestN.y;   // + = windward (north) side
            v += 6f * Mathf.Sin(u * 0.045f + 0.7f) + 2f * Mathf.Sin(u * 0.13f);   // the crest line meanders
            float prof = v >= 0f ? Mathf.Exp(-v / CrestWind) : Mathf.Exp(v / CrestLee);
            float g = Sm((u + 50f) / 80f) * (1f - Sm((u - CrestLen + 10f) / 80f));
            return CrestHeight * (1f - 0.45f * Mathf.Clamp01(u / CrestLen)) * prof * g * far;
        }

        // ---- interdune pan + dry lake ----
        private static float PanR(float x, float z)
        {
            float dx = x - LakeC.x, dz = z - LakeC.y;
            float a = dx * Wind.x + dz * Wind.y, b = -dx * Wind.y + dz * Wind.x;   // elongated across the wind
            float r = Mathf.Sqrt(a * a + (b * 0.8f) * (b * 0.8f));
            return r * (1f + 0.07f * Mathf.Sin(Mathf.Atan2(dz, dx) * 3f + 1f) + 0.04f * Mathf.Sin(Mathf.Atan2(dz, dx) * 7f));
        }

        private static float PanBasin(float x, float z, float res, float dist)
        {
            if (_inFloor) return res;
            float r = PanR(x, z);
            if (r > PanRadius + 70f) return res;
            float floor = FloorY();
            float k = 1f - Sm((r - PanRadius) / 70f);
            if (k <= 0f) return res;
            float bed = floor - 1.4f * (1f - Sm(r / (LakeRadius + 6f)));   // the lake bed sits 1.4 m below the pan
            return Mathf.Lerp(res, Mathf.Min(res, bed), k * Sm((dist - 40f) / 30f));   // the pan only digs: it never raises the ground
        }

        private static float FloorY()
        {
            if (_floorKnown) return _floorY;
            if (_inFloor) return 0f;
            lock (Lock)
            {
                if (_floorKnown) return _floorY;
                _inFloor = true;
                // the pan sits at the height the land has there (everything except the pan itself): sampled once, deterministic
                float lo = float.MaxValue;
                for (int ring = 0; ring < 2; ring++)
                    for (int k = 0; k < 12; k++) { float ang = k * 0.5236f; float rr = PanRadius * (1.0f + 0.3f * ring); lo = Mathf.Min(lo, DesertHeight.Height(LakeC.x + Mathf.Cos(ang) * rr, LakeC.y + Mathf.Sin(ang) * rr)); }
                _floorY = Mathf.Min(lo, DesertHeight.Height(LakeC.x, LakeC.y)) - 0.5f; _floorKnown = true; _inFloor = false;
                return _floorY;
            }
        }

        /// <summary>Height of the island's footing / pan floor (m): where the hero rock island and the grove stand.</summary>
        public static float PanFloor() { Prepare(); return FloorY(); }

        // ---- paint ----

        /// <summary>
        /// Terrain-paint weights (0..1) at (x, z): windward ripple field, leeward shadow sand, knife crest edge, cracked clay of the dry lake, salt crust rim. All 0 outside the region.
        /// </summary>
        public static void Paint(float x, float z, out float ripple, out float lee, out float crest, out float clay, out float salt)
        {
            ripple = lee = crest = clay = salt = 0f;
            if (!Enabled) return;
            Prepare();
            if (x < _lo.x || x > _hi.x || z < _lo.y || z > _hi.y) return;
            float best = 0.5f, bu = 0f, bf = 0f; int bi = -1;
            for (int i = 0; i < Megas.Length; i++) { float h = MegaProfile(Megas[i], x, z, out float u, out float fr); if (h > best) { best = h; bu = u; bf = fr; bi = i; } }
            if (bi >= 0)
            {
                float hh = best / Megas[bi].H;
                if (bu < 0f) ripple = Sm((hh - 0.04f) / 0.2f) * (1f - Sm((-bu - 0f) / 22f) * 0f) * (1f - Sm((hh - 0.9f) / 0.1f));
                else lee = Sm(bu / 6f) * Sm((hh - 0.05f) / 0.15f) * (1f - Sm((bu - Megas[bi].Lee * 0.8f) / (Megas[bi].Lee * 0.25f)));
                crest = (1f - Sm(Mathf.Abs(bu) / 5.5f)) * Sm((hh - 0.25f) / 0.25f);
            }

            // dune rows: ripples on the windward ramp, a pale knife edge on the crest, shadow sand on the slip face
            float renv = RowEnvelope(x, z);
            if (renv > 0f)
            {
                RowAt(x, z, out float rph, out _);
                float split = 1f - RowLeeShare, dcrest = Mathf.Abs(rph - split) * RowWave;
                float rrip = rph < split ? Sm(rph * 3f) * (1f - Sm((rph - 0.62f) / 0.08f)) : 0f;
                float rlee = rph > split ? Sm((rph - split) / 0.04f) * (1f - Sm((rph - 0.97f) / 0.03f)) : 0f;
                ripple = Mathf.Max(ripple, rrip * renv); lee = Mathf.Max(lee, rlee * renv); crest = Mathf.Max(crest, (1f - Sm(dcrest / 5f)) * renv);
            }

            // the massif's knife crest: sharp pale edge on the line, shadow sand on the steep (south) side, ripples on the long windward flank
            float cux = x - CrestA.x, cuz = z - CrestA.y, cu = cux * CrestD.x + cuz * CrestD.y;
            if (cu > -40f && cu < CrestLen + 60f)
            {
                float cv = cux * CrestN.x + cuz * CrestN.y + 6f * Mathf.Sin(cu * 0.045f + 0.7f) + 2f * Mathf.Sin(cu * 0.13f);
                float cg = Sm((cu + 40f) / 70f) * (1f - Sm((cu - CrestLen + 10f) / 70f));
                crest = Mathf.Max(crest, (1f - Sm(Mathf.Abs(cv) / 5f)) * cg);
                if (cv < 0f) lee = Mathf.Max(lee, Sm(-cv / 6f) * (1f - Sm((-cv - 40f) / 25f)) * cg);
                else ripple = Mathf.Max(ripple, Sm(cv / 8f) * (1f - Sm((cv - 90f) / 40f)) * cg);
            }

            float r = PanR(x, z);
            if (r < PanRadius + 30f)
            {
                float n = 0.5f + 0.5f * Mathf.Sin(x * 0.11f + Mathf.Sin(z * 0.07f) * 2f) * Mathf.Sin(z * 0.13f + 0.5f);
                clay = (1f - Sm((r - LakeRadius * 0.9f) / 12f)) * (0.85f + 0.15f * n);
                salt = Sm((r - (LakeRadius - SaltRim)) / SaltRim) * (1f - Sm((r - (LakeRadius + 10f)) / 16f)) * (0.6f + 0.4f * n);
                float pan = 1f - Sm((r - PanRadius) / 30f);
                lee *= 1f - pan; ripple *= 1f - pan;
            }
        }

        /// <summary>Distance (m) from (x, z) to the hero rock island's footing (for scatter exclusion), or a big number.</summary>
        public static float DistToIsland(float x, float z) => Vector2.Distance(new Vector2(x, z), IslandC);

        private static float Hash(int x, int z, int seed)
        {
            unchecked { uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000; }
        }
    }
}
