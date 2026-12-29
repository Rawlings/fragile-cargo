using System.IO;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Bakes DesertHeight into a Unity Terrain + TerrainCollider (first playable, 2026-12-13). Re-uses the existing Dust and Mud terrain layers (no new art): dust everywhere, mud along the track corridor so the route is readable. No props, no vegetation, no sand drag yet (see Docs/design/LEVEL_DESERT.md).</summary>
    public static class DesertTerrain
    {
        private static int _badTexels;
        private const string Dir = "Assets/_Project/Art/Terrain";
        private const int Res = 1025;        // must be 2^n + 1 (Unity rounds anything else): ~2.4 m cells over the 2.5 km map
        private const int AlphaRes = 4096;   // GROUNDFIX: 0.7 m texels (was 1.4): crisp road edges and ruts
        private const float MinY = DesertHeight.MinHeight;
        private const float SizeY = DesertHeight.MaxHeight - DesertHeight.MinHeight;

        private static Terrain _built;

        /// <summary>Ground height exactly as the baked terrain (and its collider) renders it: DesertHeight sampled on the 2.8 m grid and triangulated, so props placed with this never float
        /// on steep region deltas that DesertHeight.Height resolves finer than the heightmap. Falls back to DesertHeight.Height when no terrain has been built.</summary>
        internal static float Surface(float x, float z)
        {
            if (_built == null) return DesertHeight.Height(x, z);
            return _built.SampleHeight(new Vector3(x, 0f, z)) + _built.transform.position.y;
        }

        public static void Build(Transform root)
        {
            float sizeX = DesertLayout.MaxX - DesertLayout.MinX, sizeZ = DesertLayout.MaxZ - DesertLayout.MinZ;
            var heights = new float[Res, Res];
            var world = new float[Res, Res];
            DesertReveals.Coarse = true;   // REVEAL4: the heightmap cannot hold the reveal ledges (they show as triangle facets); the overlay mesh carries them
            System.Threading.Tasks.Parallel.For(0, Res, zi =>
            {
                float z = DesertLayout.MinZ + sizeZ * zi / (Res - 1);
                for (int xi = 0; xi < Res; xi++)
                {
                    float x = DesertLayout.MinX + sizeX * xi / (Res - 1);
                    float h = DesertHeight.Height(x, z);
                    world[zi, xi] = h;
                    heights[zi, xi] = Mathf.Clamp01((h - MinY) / SizeY);
                }
            });

            DesertReveals.Coarse = false;
            string dataPath = Dir + "/DesertTerrainData.asset";
            AssetDatabase.DeleteAsset(dataPath);
            var data = new TerrainData { heightmapResolution = Res };
            data.size = new Vector3(sizeX, SizeY, sizeZ);
            data.SetHeights(0, 0, heights);
            AssetDatabase.CreateAsset(data, dataPath);

            TerrainLayer[] layers = Layers();
            data.terrainLayers = layers;
            for (int li = 0; li < layers.Length; li++) Debug.Log("[GROUNDFIX] layer " + li + " " + (layers[li] != null ? layers[li].name + " d=" + (layers[li].diffuseTexture != null) + " n=" + (layers[li].normalMapTexture != null) : "NULL"));
            data.alphamapResolution = AlphaRes;
            int nl = layers.Length;
            var alpha = new float[AlphaRes, AlphaRes, nl];
            float cell = sizeX / (Res - 1f);
            float half = DesertLayout.TrackWidth * 0.5f + 1f;
            var slopeGrid = new float[Res, Res];
            _badTexels = 0;
            System.Threading.Tasks.Parallel.For(1, Res - 1, zi =>
            {
                for (int xi = 1; xi < Res - 1; xi++)
                {
                    float gx = (world[zi, xi + 1] - world[zi, xi - 1]) / (2f * cell), gz = (world[zi + 1, xi] - world[zi - 1, xi]) / (2f * cell);
                    slopeGrid[zi, xi] = Mathf.Sqrt(gx * gx + gz * gz);
                }
            });
            for (int i = 0; i < Res; i++) { slopeGrid[0, i] = slopeGrid[1, i]; slopeGrid[Res - 1, i] = slopeGrid[Res - 2, i]; slopeGrid[i, 0] = slopeGrid[i, 1]; slopeGrid[i, Res - 1] = slopeGrid[i, Res - 2]; }
            System.Threading.Tasks.Parallel.For(0, AlphaRes, zi =>
            {
                var w = new float[nl];
                for (int xi = 0; xi < AlphaRes; xi++)
                {
                    float wx = DesertLayout.MinX + sizeX * xi / (AlphaRes - 1f), wz = DesertLayout.MinZ + sizeZ * zi / (AlphaRes - 1f);
                    var p = new Vector2(wx, wz);
                    DesertLayout.NearestTrack(p, half + 10f, out float d, out int idx);
                    // GROUND3: bilinear slope/height (the nearest-texel sample stair-stepped every slope-driven paint edge, e.g. the dark strata patch on the pan wall)
                    float fxh = Mathf.Clamp(xi / (AlphaRes - 1f) * (Res - 1), 0f, Res - 1.001f), fzh = Mathf.Clamp(zi / (AlphaRes - 1f) * (Res - 1), 0f, Res - 1.001f);
                    int hx = (int)fxh, hz = (int)fzh; float tx = fxh - hx, tz = fzh - hz;
                    float slope = Mathf.Lerp(Mathf.Lerp(slopeGrid[hz, hx], slopeGrid[hz, hx + 1], tx), Mathf.Lerp(slopeGrid[hz + 1, hx], slopeGrid[hz + 1, hx + 1], tx), tz);
                    float h = Mathf.Lerp(Mathf.Lerp(world[hz, hx], world[hz, hx + 1], tx), Mathf.Lerp(world[hz + 1, hx], world[hz + 1, hx + 1], tx), tz);
                    float n1 = VN(wx / 38f, wz / 38f, 3), n2 = VN(wx / 9f, wz / 9f, 7), n3 = VN(wx / 150f, wz / 150f, 11);
                    float wob = (VN(wx / 70f, wz / 70f, 31) - 0.5f) * 38f, wob2 = (VN(wx / 23f, wz / 23f, 33) - 0.5f) * 7f;
                    float streak = 0.6f * VN((wx * 0.94f - wz * 0.34f + wob) / 2.6f, (wx * 0.34f + wz * 0.94f + wob2 * 3f) / 33f, 19) + 0.4f * VN((wx * 0.83f - wz * 0.55f - wob) / 5.8f, (wx * 0.55f + wz * 0.83f) / 70f, 37);   // wind ripples: two scales, bent by a slow wind-direction field (no ruler stripes)   // wind-blown ripples: thin lines stretched along the wind
                    streak = Mathf.Lerp(streak, 0.5f, SS(0.10f, 0.38f, slope));   // CANYONWALL: ripple stripes fade out on slopes (they aliased into moire bands on every steep face)
                    // ARTIFACTS: a lattice value noise thresholded high leaves a rounded SQUARE round every high node (hard-edged dark rectangles on the pyramid apron, each with a dead tree in it). Domain-warp + rotate the lookup so the blotches are irregular blobs (same distribution, same scale).
                    float wpx = wx + (VN(wx / 29f, wz / 29f, 401) - 0.5f) * 26f, wpz = wz + (VN(wx / 29f + 13f, wz / 29f - 7f, 403) - 0.5f) * 26f;
                    float rotA = wpx * 0.82f + wpz * 0.57f, rotB = -wpx * 0.57f + wpz * 0.82f;
                    float patch = VN(rotA / 14f, rotB / 14f, 23);                                                          // cracked-salt / gravel patches

                    // packed-sand road: soft frayed edges, a little lighter in the middle where wheels polish it
                    float edge = DesertLayout.TrackWidth * 0.5f + 0.2f + (n2 - 0.5f) * 0.9f + (n1 - 0.5f) * 3.0f + (VN(wx / 85f, wz / 85f, 43) - 0.5f) * 2.4f;   // a worn track: width wanders // painted road = the firm corridor, hard-edged
                    float road = idx >= 0 ? 1f - Mathf.SmoothStep(0f, 1f, (d - (edge - 0.5f)) / 1.5f) : 0f; // crisp edges: the road reads as a road from far away
                    road *= 0.97f;
                    road *= 1f - 0.85f * SS(0.64f, 0.8f, VN((wx * 0.94f - wz * 0.34f) / 30f, (wx * 0.34f + wz * 0.94f) / 6f, 29));   // wind-blown sand crossing the road in drifting tongues
                    road *= 1f - 0.6f * SS(0.45f, 0.85f, VN(wx / 11f, wz / 11f, 47)) - 0.25f * SS(0.5f, 0.8f, VN(wx / 3.5f, wz / 3.5f, 61));
                    if (road > 0.01f) road *= 1f - Mathf.SmoothStep(0.15f, 0.75f, DesertSoftness.At(wx, wz)); // drift zones: the packed road dissolves into loose sand, a readable warning

                    // rock: only genuinely steep faces (dune slip faces stay sand), plus the canyon walls in sandstone bands
                    float wall = DesertHeight.CanyonWall(wx, wz, idx >= 0 ? d : 200f);
                    float rock = Mathf.SmoothStep(0f, 1f, (slope - 0.55f) / 0.25f) * SS(PyramidLayout.OuterR + 40f, PyramidLayout.OuterR + 120f, PyramidLayout.Metric(wx, wz));   // steeper than dune faces only; none around the start pyramid (the pink tiled rock patches the owner saw)
                    rock = Mathf.Max(rock, SS(3f, 9f, wall) * (0.55f + 0.45f * SS(0.25f, 0.7f, n1)));
                    float gravelV = SS(edge + 0.3f, edge + 1.6f, idx >= 0 ? d : 99f) * (1f - SS(edge + 3.5f, edge + 8f, idx >= 0 ? d : 99f)) * SS(0.36f, 0.66f, n2) * 0.85f;   // REALISM2: verge pebbles are now their own gravel layer   // gravel/pebble verge, ragged: edge stones the driver can read
                    // NATURAL2: exposed strata on every steep face (not just the canyon): colour bands from the height, scree/talus aprons where the slope eases at a foot, desert-varnish blotches
                    float steep = SS(0.30f, 0.62f, slope) * SS(PyramidLayout.OuterR + 20f, PyramidLayout.OuterR + 90f, PyramidLayout.Metric(wx, wz));
                    float strataBand = SS(0.35f, 0.65f, 0.5f + 0.5f * Mathf.Sin(h * 2.3f + n3 * 7f + n1 * 2.5f));
                    float scree = SS(0.14f, 0.28f, slope) * (1f - SS(0.45f, 0.62f, slope)) * SS(0.4f, 0.68f, n2 * 0.6f + n1 * 0.4f) * 0.6f * SS(PyramidLayout.OuterR + 20f, PyramidLayout.OuterR + 90f, PyramidLayout.Metric(wx, wz));
                    float gravelS = scree;
                    rock = Mathf.Max(rock, steep * (0.55f + 0.35f * strataBand));
                    rock *= 1f - road;

                    float rut = idx >= 0 ? Mathf.Exp(-Mathf.Pow((d - 1.7f) / 0.55f, 2f)) * road * (0.9f + 0.25f * n2) : 0f;   // two faint wheel ruts either side of the centreline
                    rock = Mathf.Min(rock + rut, 1f - road);
                    float m = 1f - road - rock;
                    float dune = DesertHeight.Dunes(wx, wz);
                    DesertLayout.NearestTrack(p, 110f, out float dFar, out _);
                    float duneOn = SS(20f, 90f, dFar);   // the road corridor is flattened, so dune phase means nothing beside it
                    float crest = SS(0.02f, 0.30f, dune + (n3 - 0.5f) * 0.1f) * duneOn * (0.35f + 0.65f * SS(0.2f, 0.7f, VN(wx / 80f + 9f, wz / 80f - 4f, 79)));
                    float duneVar = 0.30f + 0.70f * SS(0.25f, 0.75f, VN(wx / 55f, wz / 55f, 71) * 0.6f + VN(wx / 190f, wz / 190f, 73) * 0.4f);   // GROUNDFIX: trough/crest paint varies along each dune (no ruler stripes)
                    float trough = SS(-0.05f, -0.38f, dune + (n3 - 0.5f) * 0.1f) * duneVar;
                    float wadi = Mathf.Max(SS(1.5f, 4.5f, DesertHeight.WadiDepth(wx, wz)), DesertRegionD.BedWeight(wx, wz));   // BADLANDS: dry riverbed = pale cracked sand
                    DesertRegionE.Paint(wx, wz, out float eRip, out float eLee, out float eCrest, out float eClay, out float eSalt);   // lane DUNESEA: windward ripple field, leeward shadow sand, knife-crest edge, dry-lake clay + salt rim
                    wadi = Mathf.Max(wadi, eClay);
                    float banded = SS(0.3f, 0.7f, 0.5f + 0.5f * Mathf.Sin(h * 1.7f + n3 * 6f));   // sandstone strata on the walls: bands of rock and dark sand
                    float pale = Mathf.Clamp01((VN(wx / 430f, wz / 430f, 41) - 0.5f) * 0.7f + crest * 0.9f + wadi * 0.7f + (n3 - 0.5f) * 0.25f + (streak - 0.5f) * 0.9f * (1f - road));
                    float dark = Mathf.Clamp01(trough * 0.8f + (1f - pale) * SS(0.55f, 0.85f, n1) * 0.5f + SS(0.62f, 0.8f, patch) * 0.55f);
                    dark = Mathf.Max(dark, steep * strataBand * 0.9f, SS(0.66f, 0.8f, VN(rotA / 55f, rotB / 55f, 61)) * 0.5f * (1f - road));   // varnish / crust blotches
                    pale = Mathf.Max(pale, SS(0.1f, 0.5f, DesertLayout.TrackWidth * 0.5f + 3f - (idx >= 0 ? d : 99f)) * (1f - SS(0.5f, 3.5f, Mathf.Abs((idx >= 0 ? d : 99f) - (edge + 1.0f)))) * 0.7f * (1f - road));   // pale wind berm along the road edge
                    if (eRip + eLee + eCrest > 0.001f) { pale = Mathf.Clamp01(pale + eCrest * 0.85f + eRip * (streak - 0.5f) * 1.1f); dark = Mathf.Clamp01(Mathf.Max(dark, eLee * 0.9f)); pale *= 1f - eLee * 0.7f; }   // lane DUNESEA
                    if (wall > 3f) { dark = Mathf.Max(dark, banded * SS(3f, 9f, wall)); pale *= 1f - banded * 0.6f; rock *= 1f - 0.75f * banded * SS(3f, 9f, wall); m = 1f - road - rock; }
                    float rb = Mathf.Max(DesertRegionB.PaintWeight(wx, wz), DesertRegionD.PaintWeight(wx, wz)) * SS(edge + 1.5f, edge + 6f, idx >= 0 ? d : 99f);   // lane REGION-B: banded badlands strata (red / pale / ochre / dark by height)
                    if (rb > 0.01f)
                    {
                        float stp = SS(0.25f, 0.6f, slope), up = rb * (0.45f + 0.55f * stp);
                        DesertRegionB.Bands(h, n3 * 0.8f + n1 * 0.3f, out float bRed, out float bPale, out float bOch, out float bDark);
                        rock = Mathf.Lerp(rock, Mathf.Min(1f - road, bRed * 0.95f + stp * 0.12f), up);
                        pale = Mathf.Lerp(pale, Mathf.Clamp01(bPale * 1.15f), up); dark = Mathf.Lerp(dark, bDark * 0.9f, up);
                        m = 1f - road - rock;
                    }

                    float salt = DesertExtend.SaltWeight(wx, wz);
                    float saltTot = salt * 0.95f; dark *= 1f - salt; road *= 1f - 0.3f * salt;
                    if (eSalt > 0.001f) { saltTot = Mathf.Max(saltTot, eSalt * 0.9f); dark *= 1f - eSalt; }   // lane DUNESEA: dry-lake salt crust rim
                    bool rnear = DesertLayout.NearestTrack(p, 260f, out float rdist, out int ri); DesertRegionA.Paint(wx + (VN(wx / 85f + 7f, wz / 85f, 101) - 0.5f) * 110f, wz + (VN(wx / 85f, wz / 85f - 5f, 103) - 0.5f) * 110f, rnear ? ri : -1, rdist, out float rsalt, out float rred, out float rcin);   // lane REGION-A zone colours
                    // GROUND3: the Region-A salt flat had a ruler-straight edge (zone ramps along the track arc): cut it with coarse noise into irregular lobes and patches
                    { float tN = 0.12f + 0.6f * (0.6f * VN(wx / 38f + 5f, wz / 38f - 3f, 91) + 0.4f * VN(wx / 11f, wz / 11f, 93)); rsalt = SS(tN - 0.14f, tN + 0.14f, rsalt) * (0.82f + 0.18f * VN(wx / 6f, wz / 6f, 95)) * (0.35f + 0.65f * SS(0.3f, 0.65f, VN(wx / 23f, wz / 23f, 99))); }
                    // GROUND3: the pan wall (a dark glossy strata patch with stair edges at the west side): salt-dusted pale sandstone instead of dark road-layer paint
                    float rsaltZone = rsalt;   // POLISH6: the Region-A salt zone (before the pan-wall dusting) paints warm cracked earth, not the whitened grey salt plates
                    float panD = Vector2.Distance(p, DesertRegionC.PanCentre), panWall = SS(DesertRegionC.PanFloorR - 30f, DesertRegionC.PanFloorR + 10f, panD) * (1f - SS(DesertRegionC.PanWallR + 50f, DesertRegionC.PanWallR + 110f, panD));
                    dark *= 1f - 0.9f * panWall; rsalt = Mathf.Max(rsalt, 0.35f * panWall * (0.5f + 0.5f * VN(wx / 17f, wz / 17f, 97)));
                    saltTot = Mathf.Max(saltTot, rsalt); dark *= 1f - rsalt; rock *= 1f - 0.8f * saltTot;
                    rock = Mathf.Max(rock, rred * 0.8f * (1f - road)); pale *= 1f - Mathf.Max(rred, rcin) * 0.8f; dark = Mathf.Max(dark, rcin * 0.3f); m = Mathf.Max(0f, 1f - road - rock);
                    dark *= 1f - pale * 0.7f;
                    // SALTSURF: on the salt pan the track is two dark compacted ruts with a scuffed-crust crown, a frayed edge and sand spilled over the crust (not a uniform brown ribbon)
                    float sOn = idx >= 0 ? SS(0.15f, 0.6f, Mathf.Max(salt, saltTot)) : 0f, spill = 0f;
                    if (sOn > 0.01f)
                    {
                        float dj = d + (VN(wx / 1.7f, wz / 1.7f, 331) - 0.5f) * 1.5f + (VN(wx / 5f, wz / 5f, 333) - 0.5f) * 1.2f;   // frayed edge
                        float fray = 1f - SS(edge - 0.9f, edge + 0.5f, dj);
                        float ruts = Mathf.Exp(-Mathf.Pow((d - 1.75f) / 0.6f, 2f)) * (0.85f + 0.3f * n2);
                        float roadS = Mathf.Clamp01(fray * (0.18f + 0.8f * ruts) * (0.7f + 0.3f * SS(0.15f, 0.7f, VN(wx / 3f, wz / 3f, 337))));
                        pale = Mathf.Max(pale, sOn * fray * (1f - ruts) * 0.75f);   // pale dusty crown between and outside the dark ruts
                        road = Mathf.Lerp(road, roadS, sOn); m = Mathf.Max(0f, 1f - road - rock);
                        spill = sOn * SS(edge - 1.2f, edge + 0.2f, d) * (1f - SS(edge + 0.6f, edge + 5f, d)) * SS(0.3f, 0.65f, VN(wx / 4.5f, wz / 4.5f, 339)) * (0.5f + 0.5f * VN(wx / 1.4f, wz / 1.4f, 341));
                    }
                    float corridor = 1f - SS(edge - 0.5f, edge + 1.2f, idx >= 0 ? d : 99f);   // POLISH6: the packed-road corridor itself, independent of the wind-blown holes in `road`
                    float cinW = Mathf.Clamp01(rcin * 1.1f) * (1f - road) * (1f - 0.9f * corridor);   // POLISH6: no grey basalt cinder over the road (it read as asphalt in red-orange land)
                    float crackW = Mathf.Clamp01(wadi * 0.8f + trough * 0.35f * SS(0.4f, 0.7f, n1) + SS(0.7f, 0.85f, patch) * 0.3f) * (1f - road);
                    float gravW = Mathf.Max(gravelV, gravelS * 0.8f) * (1f - road) * (1f - saltTot);
                    float saltW = saltTot * (1f - road * 0.7f) * (1f - 0.85f * corridor) * (1f - 0.9f * spill); pale = Mathf.Max(pale, spill);   // POLISH6: grey salt/cracked plates never over the packed road corridor (des_dunes read as asphalt)
                    float extra = Mathf.Clamp01(saltW + cinW + crackW * m + gravW);
                    float keepW = 1f - extra;
                    w[0] = keepW * m * Mathf.Max(0.05f, 1f - pale - dark);   // SandBase
                    w[1] = keepW * m * pale;                                  // SandPale
                    w[2] = keepW * rock;                                      // Rock
                    float zoneMud = Mathf.Clamp01(rsaltZone / Mathf.Max(saltTot, 1e-3f)) * (1f - salt);   // POLISH6: share of the salt that is Region-A zone salt (the pan's own salt stays white)
                    w[4] = crackW * m + saltW * zoneMud; w[5] = cinW; w[6] = gravW; w[7] = saltW * (1f - zoneMud);   // GROUND3: layer 4 is the shader's river-sludge slot (x0.5 dark, olive, glossy: it turned the salt flats into a green-grey slab): salt moved to slot 7 (no damp/puddle terms)
                    //   // REALISM2: salt crust, cinder basalt, cracked mud, gravel (add pass, layers 5-8)
                    w[3] = keepW * (road + m * dark * 0.6f);                    // Road layer (packed gravel-sand); troughs/strata reuse it as the darker sand. Max 4 layers: URP's 2nd terrain pass over-brightens
                    // POLISH6: canyon floor = the Road layer alone is dark (layer scale 0.55/0.48/0.38) and flat; mix in sandstone-wash variation (pale silt, red sand, dried-mud plates) in streaks
                    {
                        float canyonAmt = SS(10f, 40f, DesertHeight.CanyonWall(wx, wz, 50f));
                        float cf = canyonAmt * (1f - SS(1.5f, 6f, wall));
                        if (cf > 0.01f && w[3] > 0f)
                        {
                            float washN = VN(wx / 7f, wz / 7f, 211) * 0.6f + VN(wx / 2.3f, wz / 2.3f, 213) * 0.4f;
                            float toSand = SS(0.30f, 0.70f, washN) * 0.85f;
                            float toPale = SS(0.55f, 0.85f, VN(wx / 19f + wz / 41f, wz / 17f - wx / 53f, 217)) * 0.75f;
                            float toMud = 0f;   // dried-mud plates read as dark olive blotches in the canyon shade: sand/pale silt only
                            float basal = 0.4f; toSand += basal;   // the shaded canyon floor only gets blue sky ambient, so the dark orange Road layer goes olive: at least 40% of it is the bright sand layer everywhere
                            float mv = w[3] * cf * Mathf.Clamp01(toSand + toPale + toMud), tot = Mathf.Max(toSand + toPale + toMud, 1e-3f);
                            w[3] -= mv; w[0] += mv * toSand / tot; w[1] += mv * toPale / tot; if (nl > 4) w[4] += mv * toMud / tot; else w[0] += mv * toMud / tot;
                        }
                    }
                    float sum = 0f;
                    for (int l = 0; l < nl; l++) sum += w[l];
                    // REVEAL3: a texel whose weights are NaN or all zero renders pure black (the black stair-edged patch on the pan's west hill): fall back to plain sand
                    { float b4 = w[0] + w[1] + w[2] + w[3]; if (sum > 0f && b4 < 0.04f) { w[0] += 0.04f - b4; sum += 0.04f - b4; } }   // keep the base splat pass non-zero everywhere (it renders pure black where only add-pass layers are painted)
                    bool bad = float.IsNaN(sum) || sum < 1e-3f;
                    if (bad) { for (int l = 0; l < nl; l++) w[l] = 0f; w[0] = 1f; sum = 1f; System.Threading.Interlocked.Increment(ref _badTexels); }
                    for (int l = 0; l < nl; l++) alpha[zi, xi, l] = w[l] / Mathf.Max(sum, 1e-4f);
                }
            });

            Debug.Log("[REVEAL3] bad paint texels fixed: " + _badTexels);
            data.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(data);

            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = "DesertTerrain";
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(DesertLayout.MinX, MinY, DesertLayout.MinZ);
            var terrain = go.GetComponent<Terrain>();
            _built = terrain;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 1f;
            terrain.allowAutoConnect = false;
            Shader lit = Shader.Find("FragileCargo/TerrainPBR");
            if (lit != null)
            {
                string matPath = Dir + "/DesertTerrain.mat";
                AssetDatabase.DeleteAsset(matPath);
                var mat = new Material(lit) { name = "DesertTerrain" };
                var cliffD = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/DT_sandstone_cracks_D.jpg");
                var cliffN = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/DT_sandstone_cracks_N.jpg");
                if (mat.HasProperty("_CliffD") && cliffD != null && cliffN != null) { mat.SetTexture("_CliffD", cliffD); mat.SetTexture("_CliffN", cliffN); mat.SetFloat("_CliffOn", 1f); }
                if (mat.HasProperty("_StrataOn")) mat.SetFloat("_StrataOn", 1f);   // canyon match: horizontal strata on steep terrain faces
                AssetDatabase.CreateAsset(mat, matPath);
                terrain.materialTemplate = mat;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[DesertTerrain] built " + Res + "x" + Res + " terrain");
        }

        // ---- layers: baked from existing CC0 Poly Haven downloads (sandy_gravel_02, aerial_sand, coast_sand_01) + the project's rock_face_03; all re-tinted to one desaturated warm sand family ----
        private const string TexDir = Dir + "/Textures";
        private const string Raw = "Assets/_RawDownloads/polyhaven/";

        private static TerrainLayer[] Layers()
        {
            return new[]
            {
                // REALISM2: real Poly Haven PBR sets (albedo + normal + composed mask: AO/height/smoothness) for the surfaces that matter
                // DESERTVIS: the lime-yellow dune patches were the GRAVEL layer (scree on sunlit slopes) at albedo 1.02/0.53/0.22 (dry_ground_rocks x 1.75/1.18/0.72): R clipped, G followed. Every sand-family layer now sits at lit albedo ~0.60-0.66 / 0.37-0.51 / 0.23-0.35 (SandBase x1.25/1.30/1.10, SandPale x1.12/1.02/0.90 [its old remapMin made the scale max-min], Gravel x1.00/0.84/0.76); grain normal 1.5 -> 1.8
                Pbr("Desert_SandBase", "red_sand", 8f, new Vector4(1.25f, 1.30f, 1.10f, 1f), 0.02f, 0.10f, 1.8f, 0f),
                Layer("Desert_SandPale", Bake("Desert_SandPale", Raw + "aerial_sand/Diffuse_1k.jpg", new Color(0.60f, 0.50f, 0.37f), 0.3f), Norm("Desert_SandPale", Raw + "aerial_sand/nor_gl_1k.jpg"), 19f, 0.45f, default, new Color(1.12f, 1.02f, 0.90f)),
                Pbr("Desert_Rock", "sandstone_cracks", 7f, new Vector4(1.05f, 0.64f, 0.42f, 1f), 0.03f, 0.14f, 1.5f, 0f),
                Layer("Desert_Road", Worn("Desert_RoadWorn", TexDir + "/Desert_Road_D.jpg", 2.5f), Norm("Desert_SandBase", null), 6f, 0.4f, new Color(0.45f,0.34f,0.24f), new Color(1.0f,0.82f,0.62f)),
                Pbr("Desert_CrackedMud", "cracked_red_ground", 6f, new Vector4(0.92f, 0.68f, 0.48f, 1f), 0f, 0.02f, 0.45f, 0f),     // dried wadi mud (SUMMIT2: matte, lower exposure: was glossy blown-out gold)
                Pbr("Desert_Cinder", "dark_rock_02", 5f, new Vector4(1.25f, 0.82f, 0.60f, 1f), 0.05f, 0.35f, 1.4f, 0f),              // basalt cinder
                Pbr("Desert_Gravel", "dry_ground_rocks", 4f, new Vector4(1.00f, 0.84f, 0.76f, 1f), 0.05f, 0.30f, 1.3f, 0f),           // verge pebbles, scree
                Pbr("Desert_Salt", "mud_cracked_dry_03", 22f, new Vector4(0.62f, 0.56f, 0.47f, 1f), 0f, 0.005f, 0.3f, 0.9f),       // salt crust: whitened and desaturated crack polygons
            };
        }

        /// <summary>A Poly Haven set as a terrain layer. whiten > 0 bakes a desaturated near-white albedo (salt crust) once.</summary>
        private static TerrainLayer Pbr(string name, string id, float tile, Vector4 tintMax, float smoothBias, float smoothMax, float normalScale, float whiten)
        {
            string stem = TexDir + "/DT_" + id, src = Raw + id + "/";
            if (!File.Exists(stem + "_D.jpg"))
            {
                if (whiten > 0f)
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                    t.LoadImage(File.ReadAllBytes(src + "Diffuse_1k.jpg"));
                    Color[] px = t.GetPixels();
                    float avg = 0f; foreach (Color c in px) avg += c.r * 0.3f + c.g * 0.59f + c.b * 0.11f; avg /= px.Length;
                    for (int i = 0; i < px.Length; i++)
                    {
                        float lum = px[i].r * 0.3f + px[i].g * 0.59f + px[i].b * 0.11f, rel = Mathf.Pow(Mathf.Max(lum, 0.001f) / avg, 1.3f) * whiten;
                        px[i] = new Color(Mathf.Min(rel * 1.0f, 1f), Mathf.Min(rel * 0.98f, 1f), Mathf.Min(rel * 0.92f, 1f), 1f);
                    }
                    t.SetPixels(px); File.WriteAllBytes(stem + "_D.jpg", t.EncodeToJPG(92)); Object.DestroyImmediate(t);
                }
                else File.Copy(src + "Diffuse_1k.jpg", stem + "_D.jpg", true);
                File.Copy(src + "nor_gl_1k.jpg", stem + "_N.jpg", true);
            }
            if (!File.Exists(stem + "_M.png")) File.WriteAllBytes(stem + "_M.png", BuildMask(src).EncodeToPNG());
            if (whiten > 0f && !File.Exists(stem + "_M.matte"))   // SALTSURF: the shader samples the mask smoothness RAW (layer remaps are ignored): bake the salt crust matte (alpha x0.12) once, or it glints like plastic
            {
                var mt = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); mt.LoadImage(File.ReadAllBytes(stem + "_M.png"));
                Color32[] mp = mt.GetPixels32(); for (int i = 0; i < mp.Length; i++) mp[i].a = (byte)(mp[i].a * 0.12f);
                mt.SetPixels32(mp); mt.Apply(); File.WriteAllBytes(stem + "_M.png", mt.EncodeToPNG()); Object.DestroyImmediate(mt); File.WriteAllText(stem + "_M.matte", "alpha x0.12");
            }
            AssetDatabase.Refresh();
            Texture2D d = ImportTex(stem + "_D.jpg", false), n = ImportTex(stem + "_N.jpg", true);
            AssetDatabase.ImportAsset(stem + "_M.png", ImportAssetOptions.ForceSynchronousImport);
            var mi = AssetImporter.GetAtPath(stem + "_M.png") as TextureImporter;
            if (mi != null && (mi.sRGBTexture || mi.textureCompression != TextureImporterCompression.Compressed)) { mi.sRGBTexture = false; mi.wrapMode = TextureWrapMode.Repeat; mi.anisoLevel = 8; mi.SaveAndReimport(); }
            string path = Dir + "/Layers/" + name + ".terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (l == null) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
            l.diffuseTexture = d; l.normalMapTexture = n; l.maskMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(stem + "_M.png");
            l.tileSize = new Vector2(tile, tile); l.smoothness = smoothBias; l.metallic = 0f; l.normalScale = normalScale;
            l.diffuseRemapMin = Vector4.zero; l.diffuseRemapMax = tintMax;
            l.maskMapRemapMin = new Vector4(0f, id.Contains("crack") ? 0.7f : 0.15f, 0f, smoothBias * 0.5f);   // GROUND4: the cracked-earth AO channel is deep in every crack (the wreck-field foreground is the SALT layer, not CrackedMud)
            l.maskMapRemapMax = new Vector4(0f, 1f, 1f, smoothMax);   // MAINCHECK6: GROUND4's trailing comment had swallowed this statement
            EditorUtility.SetDirty(l);
            return l;
        }

        private static Texture2D BuildMask(string src)
        {
            Texture2D ao = LoadLin(src + "AO_1k.jpg"), disp = LoadLin(src + "Displacement_1k.jpg"), rough = LoadLin(src + "Rough_1k.jpg");
            const int S = 1024;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false, true);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S, v = (y + 0.5f) / S;
                    px[y * S + x] = new Color(0f, ao.GetPixelBilinear(u, v).r, disp.GetPixelBilinear(u, v).r, 1f - rough.GetPixelBilinear(u, v).r);
                }
            t.SetPixels32(px); t.Apply();
            Object.DestroyImmediate(ao); Object.DestroyImmediate(disp); Object.DestroyImmediate(rough);
            return t;
        }

        private static Texture2D LoadLin(string file) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); t.LoadImage(File.ReadAllBytes(file)); return t; }

        private static Texture2D ImportTex(string path, bool normal)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool ch = false;
                TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != type) { imp.textureType = type; ch = true; }
                if (!normal && !imp.sRGBTexture) { imp.sRGBTexture = true; ch = true; }
                if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; ch = true; }
                if (imp.anisoLevel != 8) { imp.anisoLevel = 8; ch = true; }
                if (ch) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D Bake(string name, string src, Color tint, float keep)
        {
            string path = TexDir + "/" + name + "_D.jpg";
            if (!File.Exists(path))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                t.LoadImage(File.ReadAllBytes(src));
                Color[] px = t.GetPixels();
                float avg = 0f;
                foreach (Color c in px) avg += c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                avg /= px.Length;
                for (int i = 0; i < px.Length; i++)
                {
                    Color c = px[i];
                    float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f, rel = Mathf.Pow(Mathf.Max(lum, 0.001f) / avg, keep * 1.2f);
                    Color flat = new Color(tint.r * rel, tint.g * rel, tint.b * rel, 1f);
                    Color kept = new Color(c.r / avg * (tint.r * 0.3f + tint.g * 0.59f + tint.b * 0.11f), c.g / avg * (tint.r * 0.3f + tint.g * 0.59f + tint.b * 0.11f), c.b / avg * (tint.r * 0.3f + tint.g * 0.59f + tint.b * 0.11f), 1f);
                    px[i] = Color.Lerp(flat, kept, 0.2f);
                }

                t.SetPixels(px);
                File.WriteAllBytes(path, t.EncodeToJPG(92));
                Object.DestroyImmediate(t);
            }

            return LoadOrFail(path);
        }

        /// <summary>GROUNDFIX: a terrain layer whose albedo fails to load renders as Unity's grey checkerboard. Force a synchronous import and refuse to continue silently.</summary>
        private static Texture2D LoadOrFail(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) Debug.LogError("[DesertTerrain] terrain layer texture failed to load (would render as a grey checkerboard): " + path);
            return t;
        }

        /// <summary>Natural pass: the baked road texture was near-black (read as tarmac). Re-bakes it lighter and warmer once (gain on a copy), so the worn track reads as packed sand.</summary>
        private static Texture2D Worn(string name, string src, float gain)
        {
            string path = TexDir + "/" + name + "_D.jpg";
            if (!File.Exists(path))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                t.LoadImage(File.ReadAllBytes(src));
                Color[] px = t.GetPixels();
                for (int i = 0; i < px.Length; i++) { Color c = px[i]; px[i] = new Color(Mathf.Min(c.r * gain * 1.1f, 1f), Mathf.Min(c.g * gain, 1f), Mathf.Min(c.b * gain * 0.9f, 1f), 1f); }
                t.SetPixels(px);
                File.WriteAllBytes(path, t.EncodeToJPG(92));
                Object.DestroyImmediate(t);
            }

            return LoadOrFail(path);
        }

        private static Texture2D Norm(string name, string src)
        {
            string path = TexDir + "/" + name + "_N.jpg";
            if (!File.Exists(path) && src != null)
            {
                File.Copy(src, path);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.NormalMap;
                imp.SaveAndReimport();
            }

            return LoadOrFail(path);
        }

        private static TerrainLayer Layer(string name, Texture2D diffuse, Texture2D normal, float tile, float normalScale, Color remapMin = default, Color remapMax = default)
        {
            string path = Dir + "/Layers/" + name + ".terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (l == null) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
            l.diffuseTexture = diffuse; l.normalMapTexture = normal; l.tileSize = new Vector2(tile, tile);
            if (remapMax.a > 0.5f) { l.diffuseRemapMin = (Vector4)remapMin; l.diffuseRemapMax = (Vector4)remapMax; }
            l.smoothness = 0.04f; l.metallic = 0f; l.normalScale = normalScale;
            EditorUtility.SetDirty(l);
            return l;
        }

        private static float SS(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float VN(float x, float z, int seed)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            return Mathf.Lerp(Mathf.Lerp(H(xi, zi, seed), H(xi + 1, zi, seed), fx), Mathf.Lerp(H(xi, zi + 1, seed), H(xi + 1, zi + 1, seed), fx), fz);
        }

        private static float H(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
