using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// The Desert terrain height function (pure, deterministic). Contract: along the track (+/- <see cref="CorridorHalf"/>) Height equals the blended route
    /// elevation (flat across the track); pads of DesertLayout.PadRadius at Base Camp, each camp and the oasis are flat at their own control elevation; away
    /// from the road the ground fades into big asymmetric dunes (stretch-dependent height), rolling hills and mountains, and a mountain ring rises toward the
    /// map edge so the horizon is never a void. Slopes stay under ~0.8 m per metre everywhere (tested), under ~0.5 beside the road. NOT YET: wadi ravine,
    /// canyon walls, firm dune crests, softness field (see Docs/design/LEVEL_DESERT.md).
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure height field; no state beyond constants.")]
    public static class DesertHeight
    {
        public const float CorridorHalf = 8f;      // flat half-width of the track corridor (road is DesertLayout.TrackWidth = 12)
        public const float BlendWidth = 90f;       // distance over which the corridor eases into the dunes and hills
        public const float PadBlend = 25f;         // pad edge to road: the pad ramps into the route elevation over this distance
        public const float SideSlope = 0.5f;       // max rise/fall per metre beside the corridor
        public const float MinHeight = -20f, MaxHeight = 300f; // terrain object range for the builder
        public const float DuneWavelength = 130f;  // metres between dune crests (varied by noise)
        public const float FarRange = 400f;        // beyond this from the track the ground ignores the route elevation
        public const float EdgeRing = 650f;        // width of the mountain ring at the map edge
        public const float EdgeHeight = 55f;       // height the ring reaches at the very edge

        /// <summary>Terrain height (m) at world (x, z).</summary>
        public static float Height(float x, float z)
        {
            var p = new Vector2(x, z);
            bool near = DesertLayout.NearestTrack(p, FarRange, out float dist, out int nearIdx);
            if (!near) dist = FarRange;
            float far = Mathf.SmoothStep(0f, 1f, (dist - CorridorHalf) / FarRange);

            float routeY = 0f, duneAmp = 3.5f, hillAmp = 16f;
            if (near)
            {
                DesertLayout.SmoothElevation(p, FarRange, out routeY);
                DesertLayout.SmoothValue(p, FarRange, DesertLayout.TrackDune, out float d);
                DesertLayout.SmoothValue(p, FarRange, DesertLayout.TrackHill, out float h);
                duneAmp = Mathf.Lerp(d, 3.5f, far);
                hillAmp = Mathf.Lerp(h, 16f, far);
                routeY = Mathf.Lerp(routeY, 8f, far);
            }
            else routeY = 8f;

            float pad = PadInfo(p, out float padY);
            float roadY = near ? Mathf.Lerp(padY, routeY, Mathf.SmoothStep(0f, 1f, (pad - DesertLayout.PadRadius) / PadBlend)) : routeY;

            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - CorridorHalf) / BlendWidth));
            float land = routeY + Dunes(x, z) * duneAmp + Hills(x, z) * hillAmp;

            // mountain ring: rises toward the map edge, but never near the road
            float edge = Mathf.Min(Mathf.Min(x - DesertLayout.MinX, DesertLayout.MaxX - x), Mathf.Min(z - DesertLayout.MinZ, DesertLayout.MaxZ - z));
            float ring = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / EdgeRing));
            land += EdgeHeight * ring * ring * (0.7f + 0.6f * Noise(x / 260f, z / 260f, 31)) * Mathf.SmoothStep(0f, 1f, (dist - 40f) / 120f);

            float res = Mathf.Lerp(roadY, land, k);
            res = DesertRoadFit.Apply(x, z, res);   // lane ROADFIT: the hairpin/dune-face stretch is one smooth massif with a cut-and-fill bench road
            // Features that must survive the road blend are added after it, faded out only inside the flat corridor (road stays on the route elevation).
            float off = Mathf.SmoothStep(0f, 1f, (dist - CorridorHalf) / 20f);
            res = Mathf.Lerp(res, DesertWadi.Apply(x, z, res, dist, CorridorHalf), DesertBiomes.Mask(DesertBiomes.Zone.Wadi, DesertBiomes.Zone.Wadi, near ? nearIdx : -1, dist));   // lane WADI: green valley + blue stream; its crossings cut the road (ford dip, pond, broken-bridge gap)
            res += CanyonWall(x, z, dist) * off * DesertBiomes.LeftEase(near ? nearIdx : -1, x, z) * DesertBiomes.Mask(DesertBiomes.Zone.Canyon, DesertBiomes.Zone.Canyon, near ? nearIdx : -1, dist);
            res += CityRim(x, z) * Mathf.SmoothStep(0f, 1f, (dist - CorridorHalf) / 110f) * DesertBiomes.Mask(DesertBiomes.Zone.SunkenCity, DesertBiomes.Zone.SunkenCity, near ? nearIdx : -1, dist);   // rim eases in far from the road: the gate through it is a gentle cut, not a wall
            res += DesertRegionB.Delta(x, z, dist, near ? nearIdx : -1, res) * DesertBiomes.Mask(DesertBiomes.Zone.Badlands, DesertBiomes.Zone.Badlands, near ? nearIdx : -1, dist);   // lane REGION-B: roadside walls/cuttings, buttes, gullied badlands, sinkhole, rail embankment (Control 10..14)
            res = DesertRegionC.Apply(x, z, res, dist, nearIdx, near);   // lane REGION-C: cut walls, crater, salt pan basin, gorge + river, oasis amphitheatre
            res = Mathf.Lerp(res, DesertRegionD.Apply(x, z, res, dist, nearIdx, near), DesertBiomes.Mask(DesertBiomes.Zone.DuneSea, DesertBiomes.Zone.DuneSea, near ? nearIdx : -1, dist));   // lane BADLANDS: layered escarpment + mesas (left), barchan dune sea (right), dry riverbed with a drivable jump (Control 7)
            res = DesertRegionE.Apply(x, z, res, dist, nearIdx, near);   // lane DUNESEA: Singing Dunes (megadunes, entry wall, dry lake pan) in the first stretch of the dune sea (Control 4..6)
            res -= CanyonSetPieces.Cut(x, z);   // chasm pit, switchback drop, ledge break (canyon set pieces)
            res += ErodedSlapstick(x, z, dist);   // lane FORCE: ravines and gate walls of the five slapstick sites, weathered by the natural pass
            res += DesertRegionA.Delta(x, z, near ? nearIdx : -1) * Mathf.SmoothStep(0f, 1f, (dist - CorridorHalf) / 8f) * DesertBiomes.Mask(DesertBiomes.Zone.SaltFlat, DesertBiomes.Zone.DuneSea, near ? nearIdx : -1, dist);   // lane REGION-A: inselbergs, cinder cone, sand walls, knife crest, fins (road corridor untouched)
            res += DesertReveals.Delta(x, z, near ? nearIdx : -1) * Mathf.SmoothStep(0f, 1f, (dist - CorridorHalf) / 8f) * Mathf.Max(DesertBiomes.Mask(DesertBiomes.Zone.DuneSea, DesertBiomes.Zone.DuneSea, near ? nearIdx : -1, dist), DesertBiomes.Mask(DesertBiomes.Zone.Badlands, DesertBiomes.Zone.Badlands, near ? nearIdx : -1, dist));   // lane REVEAL3: slot-canyon passage + canyon vista (road corridor untouched)
            res += DesertBiomes.Ridge(x, z, near ? dist : 1e4f);   // lane BIOMES: transition occluders (rock fin cut, gate walls, rim spur); the cleft follows the road
            if (near) res += DesertBeats.Ripple(x, z) * DesertBeats.DriftWeight(nearIdx, dist); // sand waves inside drift zones

            // natural pass: far from the road and pads the ground gets mid-scale relief (breaks the dune ripples' regularity) and sparse flat-topped buttes
            float wild = Mathf.SmoothStep(0f, 1f, (dist - 45f) / 60f) * Mathf.SmoothStep(0f, 1f, (pad - DesertLayout.PadRadius - 25f) / 50f);
            if (wild > 0f) res += ((Fbm(x / 23f, z / 23f, 95) - 0.5f) * 0.4f + (Fbm(x / 61f, z / 61f, 97) - 0.5f) * 1.0f + Butte(x, z)) * wild;

            // The start pyramid is its own mesh (real vertical risers; terrain cannot do those): under it the terrain is sunk 1 m below ground, and just outside
            // its spiral boundary it is exactly ground level, easing into the natural land over 70 m.
            if (PyramidLayout.Terrace(x, z, out int pk, out float pu) || pu < PyramidLayout.Laps + 4f)
            {
                if (pk < PyramidLayout.Laps) res = PyramidLayout.GroundY - 1f;
                else res = Mathf.Lerp(PyramidLayout.GroundY, res, Mathf.SmoothStep(0f, 1f, (pu - PyramidLayout.Laps) * PyramidLayout.Step / 70f));
            }

            return Mathf.Clamp(res, MinHeight, MaxHeight);
        }

        /// <summary>Flat-topped, terraced buttes (m, 0..~10) from a coarse noise field: sparse, never on the road (callers fade by distance).</summary>
        public static float Butte(float x, float z)
        {
            float m = Noise(x / 330f + 7f, z / 330f - 3f, 101);
            float b = Mathf.SmoothStep(0.73f, 0.84f, m);
            if (b <= 0f) return 0f;
            float t = b * 3f, fl = Mathf.Floor(t), terr = (fl + Mathf.SmoothStep(0.55f, 0.95f, t - fl)) / 3f;
            return 7f * Mathf.Lerp(b, terr, 0.15f);
        }

        /// <summary>The slapstick barriers, eroded: rim lines wander (domain warp), lips are rounded (4-tap blur) and ridge tops / pit floors get rubble roughness. Same footprint within ~2 m.</summary>
        private static float ErodedSlapstick(float x, float z, float roadDist)
        {
            float e = Mathf.SmoothStep(0f, 1f, (roadDist - 26f) / 34f);   // the gameplay footprint (bay, lane, gap lips near the road) keeps its exact shape; only the far reaches weather
            float raw = SlapstickTerrain.Delta(x, z);
            if (e <= 0f) return raw;
            float wx = x + (Noise(x / 23f, z / 23f, 81) - 0.5f) * 2.4f, wz = z + (Noise(x / 23f + 9f, z / 23f, 83) - 0.5f) * 2.4f;
            const float r = 1.0f;
            float d = SlapstickTerrain.Delta(wx, wz);
            if (d == 0f && raw == 0f && SlapstickTerrain.Delta(wx + r, wz) == 0f && SlapstickTerrain.Delta(wx - r, wz) == 0f) return 0f;
            d = d * 0.4f + 0.15f * (SlapstickTerrain.Delta(wx + r, wz) + SlapstickTerrain.Delta(wx - r, wz) + SlapstickTerrain.Delta(wx, wz + r) + SlapstickTerrain.Delta(wx, wz - r));
            d *= 1f + 0.12f * (Noise(x / 7f, z / 7f, 85) - 0.5f) + 0.1f * (Noise(x / 17f, z / 17f, 87) - 0.5f);
            return Mathf.Lerp(raw, d, e);
        }

        /// <summary>What you can stand on: the pyramid surface on the pyramid, otherwise the terrain. Use this (not <see cref="Height"/>) to place things.</summary>
        public static float SurfaceHeight(float x, float z) => PyramidLayout.IsOn(x, z) ? PyramidLayout.Height(x, z) : Height(x, z);


        /// <summary>Metres the wadi stream (channel, pond, gap) cuts below the valley floor at (x, z): 0 away from the water. See <see cref="DesertWadi"/>.</summary>
        public static float WadiDepth(float x, float z) => DesertWadi.Cut(x, z);

        // ---- Sunken City (EXTEND): the plaza of the colossus (Control[CityIndex]) sits in a crater; the road cuts through its rim. ----
        public const float CityBowl = 115f, CityRimPeak = 215f, CityRimEnd = 400f, CityRimHeight = 18f;
        private static readonly Vector2 CityOrigin = new Vector2(DesertLayout.Control[DesertLayout.CityIndex].x, DesertLayout.Control[DesertLayout.CityIndex].z);

        /// <summary>Metres the crater rim adds at (x, z): 0 inside the plaza bowl, up to <see cref="CityRimHeight"/> on the rim, back to 0 outside.</summary>
        public static float CityRim(float x, float z)
        {
            float d = Vector2.Distance(new Vector2(x, z), CityOrigin);
            if (d >= CityRimEnd) return 0f;
            float up = Mathf.SmoothStep(0f, 1f, (d - CityBowl) / (CityRimPeak - CityBowl)), down = 1f - Mathf.SmoothStep(0f, 1f, (d - CityRimPeak - 20f) / (CityRimEnd - CityRimPeak - 20f));
            return CityRimHeight * up * down * (0.8f + 0.4f * Noise(x / 120f, z / 120f, 71));
        }

        // ---- Canyon: tall layered red-rock walls either side of the road for the Canyon beat (Control 14..19): sedimentary terraces (steep risers, flat ledges), gullies, a narrow neck at the
        // rockfall squeeze, side slot canyons and, on the switchback, a drop on the bend's outside (see CanyonSetPieces). Lane CANYON, 2026-12-15. ----
        public const float CanyonWallHeight = 54f, CanyonFloorHalf = 18f, CanyonWallRun = 64f;
        private const int CanyonBands = 6;
        private static Vector2[] _canyonLine, _canyonDir; private static float[] _canyonArc;

        /// <summary>The canyon stretch of the route (Control 14..19) subsampled every ~12 m, with route arc and direction per sample.</summary>
        private static Vector2[] CanyonLine()
        {
            if (_canyonLine != null) return _canyonLine;
            int a = NearestSample(DesertLayout.Control[14]), b = NearestSample(DesertLayout.Control[19]);
            var l = new System.Collections.Generic.List<Vector2>(); var d = new System.Collections.Generic.List<Vector2>(); var arc = new System.Collections.Generic.List<float>();
            for (int i = a; i <= b; i += 2)
            {
                l.Add(DesertLayout.Track[i]); arc.Add(DesertLayout.TrackArc[i]);
                d.Add((DesertLayout.Track[Mathf.Min(i + 3, DesertLayout.Track.Length - 1)] - DesertLayout.Track[Mathf.Max(i - 3, 0)]).normalized);
            }

            _canyonDir = d.ToArray(); _canyonArc = arc.ToArray(); _canyonLine = l.ToArray();
            return _canyonLine;
        }

        private static int NearestSample(Vector3 c)
        {
            DesertLayout.NearestTrack(new Vector2(c.x, c.z), 50f, out _, out int i);
            return i;
        }

        /// <summary>Extra height (m) from the canyon walls at distance <paramref name="dist"/> from the road; 0 outside the canyon stretch.</summary>
        public static float CanyonWall(float x, float z, float dist)
        {
            Vector2[] line = CanyonLine();
            var q = new Vector2(x, z);
            float cd2 = float.MaxValue; int ci = 0;
            for (int i = 0; i < line.Length; i++) { float d2 = (q - line[i]).sqrMagnitude; if (d2 < cd2) { cd2 = d2; ci = i; } }
            float cd = Mathf.Sqrt(cd2);
            if (cd > 260f) return 0f;
            float w = 1f - Mathf.SmoothStep(0f, 1f, (cd - 40f) / 220f);   // walls taper away from the canyon stretch (and at both ends), continuously
            Vector2 dir = _canyonDir[ci], rel = q - line[ci];
            float lat = rel.x * dir.y - rel.y * dir.x, arc = _canyonArc[ci] + Vector2.Dot(rel, dir);   // lat > 0 = right of travel
            float fh = Mathf.Lerp(CanyonFloorHalf, CanyonSetPieces.SqueezeFloorHalf, CanyonSetPieces.Squeeze(arc));
            // CANYONWALL: a near-sheer rise (the Blender wall segments clad it) from fh+9 to fh+18, then a gently tilted mesa top: no terraced stair-steps in the heightmap
            float t = Mathf.Clamp01((dist - fh - 3f) / 8f);
            float prof = t * t * (3f - 2f * t);
            float strata = 0.95f + 0.1f * Noise(x / 45f, z / 45f, 53);
            float wall = CanyonWallHeight * (0.82f + 0.36f * Noise(x / 210f, z / 210f, 57)) * prof * strata;
            wall += (Mathf.Clamp(dist - fh - 11f, 0f, 60f) * 0.10f + (Fbm(x / 40f, z / 40f, 93) - 0.5f) * 2.4f) * prof;   // tilted, softly rolling top
            wall *= 1f - CanyonSetPieces.DropMask(x, z);                                        // the switchback's outside falls away instead
            float slot = CanyonSetPieces.Slot(arc, lat, Mathf.Max(dist - fh, 0f), fh, out float slotFloor);
            wall = Mathf.Lerp(wall, slotFloor, slot);                                           // side slot canyons: a walkable floor between sheer sides
            return wall * w;
        }

        /// <summary>Asymmetric dunes in -0.55..+0.45: long gentle windward faces, short steep slip faces, crest lines that bend and vary in spacing and strength.</summary>
        public static float Dunes(float x, float z)
        {
            float theta = 0.45f + 0.9f * Noise(x / 900f, z / 900f, 3);
            float warp = 0.9f * Fbm(x / 260f, z / 260f, 5);
            float u = (x * Mathf.Cos(theta) + z * Mathf.Sin(theta)) / (DuneWavelength * (0.75f + 0.5f * Noise(x / 700f, z / 700f, 9))) + warp;
            float f = u - Mathf.Floor(u);
            const float split = 0.68f;
            float wt = f / split;
            float prof = f < split ? Mathf.Lerp(Mathf.SmoothStep(0f, 1f, wt), wt * wt, 0.45f) : 1f - Mathf.SmoothStep(0f, 1f, (f - split) / (1f - split)); // firm, crisp crest line
            float strength = 0.55f + 0.9f * Noise(x / 170f, z / 170f, 13);
            return (prof - 0.5f) * strength;
        }

        /// <summary>Broad rolling hills and ridges in about -1..+1.</summary>
        public static float Hills(float x, float z)
        {
            float broad = Fbm(x / 520f, z / 520f, 21) * 2f - 1f;
            float ridge = 1f - Mathf.Abs(Fbm(x / 340f + 40f, z / 340f - 17f, 27) * 2f - 1f); // ridged: mesa-like crest lines
            return broad * 0.65f + (ridge - 0.6f) * 0.8f;
        }

        private static float Fbm(float x, float z, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < 4; i++) { sum += Noise(x, z, seed + i * 7) * amp; norm += amp; x = x * 2.03f + 13.7f; z = z * 2.03f - 5.1f; amp *= 0.5f; }
            return sum / norm;
        }

        /// <summary>Smooth value noise in 0..1 (quintic-interpolated lattice hash): deterministic, allocation-free.</summary>
        private static float Noise(float x, float z, int seed)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fz = z - zi;
            fx = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            fz = fz * fz * fz * (fz * (fz * 6f - 15f) + 10f);
            float a = Hash(xi, zi, seed), b = Hash(xi + 1, zi, seed), c = Hash(xi, zi + 1, seed), d = Hash(xi + 1, zi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
        }

        private static float Hash(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Distance (m) to the nearest pad centre (Base Camp, camps, oasis); <paramref name="padY"/> is that pad's elevation.</summary>
        public static float PadInfo(Vector2 p, out float padY)
        {
            float best = float.MaxValue, y = 0f;
            Consider(p, DesertLayout.Delivery, ref best, ref y);
            foreach (int i in DesertLayout.CheckpointIndex) Consider(p, DesertLayout.Control[i], ref best, ref y);
            padY = y;
            return best;
        }

        private static void Consider(Vector2 p, Vector3 c, ref float best, ref float y)
        {
            float d = Vector2.Distance(p, new Vector2(c.x, c.z));
            if (d >= best) return;
            best = d;
            y = c.y;
        }
    }
}
