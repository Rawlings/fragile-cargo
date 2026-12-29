using System.IO;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Terrain workstream (T): bakes AmazonHeight into a Unity Terrain + TerrainCollider with real texture layers; deletes the old greybox ground slabs (Track/Ground*, GroundNorth/South/East/West, spike Bump*/Wall). Runs FIRST. See Docs/design/LEVEL_AMAZON.md and Core/Level/AmazonLayout.cs.</summary>
    public static class AmazonTerrain
    {
        private const string Dir = "Assets/_Project/Art/Terrain";
        private const string TexDir = Dir + "/Textures";
        private const string LayerDir = Dir + "/Layers";
        private const int Res = 2049;          // heightmap samples per side (~0.73 m x 0.94 m cells); a single terrain
        private const int AlphaRes = 1024;     // splat resolution (~1.5 m x 1.9 m)
        private const float MinY = AmazonHeight.MinHeight;                       // terrain object's y: lowest representable height
        private const float SizeY = AmazonHeight.MaxHeight - AmazonHeight.MinHeight;

        private static readonly string[] OldGround = { "Ground", "GroundNorth", "GroundSouth", "GroundEast", "GroundWest", "Bump0", "Bump1", "Bump2", "Wall" };

        public static void Build(Transform root)
        {
            RemoveOldGround();
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory(LayerDir);

            float sizeX = AmazonLayout.MaxX - AmazonLayout.MinX, sizeZ = AmazonLayout.MaxZ - AmazonLayout.MinZ;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            AmazonHeight.Prepare();
            var heights = new float[Res, Res];
            var world = new float[Res, Res];
            System.Threading.Tasks.Parallel.For(0, Res, zi =>
            {
                float z = AmazonLayout.MinZ + sizeZ * zi / (Res - 1);
                for (int xi = 0; xi < Res; xi++)
                {
                    float x = AmazonLayout.MinX + sizeX * xi / (Res - 1);
                    float h = AmazonHeight.Height(x, z);
                    world[zi, xi] = h;
                    heights[zi, xi] = Mathf.Clamp01((h - MinY) / SizeY);
                }
            });
            Debug.Log("[AmazonTerrain] heights " + sw.ElapsedMilliseconds + " ms");

            string dataPath = Dir + "/AmazonTerrainData.asset";
            AssetDatabase.DeleteAsset(dataPath);
            var data = new TerrainData();
            data.heightmapResolution = Res;
            data.size = new Vector3(sizeX, SizeY, sizeZ);
            data.SetHeights(0, 0, heights);
            AssetDatabase.CreateAsset(data, dataPath);

            data.terrainLayers = MakeLayers();
            data.alphamapResolution = AlphaRes;
            PaintSplat(data, world, sizeX, sizeZ);
            EditorUtility.SetDirty(data);

            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = "AmazonTerrain";
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(AmazonLayout.MinX, MinY, AmazonLayout.MinZ);
            var terrain = go.GetComponent<Terrain>();
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 1f;      // the DRAWN mesh is LOD-simplified up to this many screen pixels: at 4 px it sat up to ~0.3 m off the (full-resolution) collider 40 m from the camera, so props/people/wheels looked sunk
            terrain.basemapDistance = 400f;
            terrain.groupingID = 0;
            terrain.allowAutoConnect = false;
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            Shader lit = Shader.Find("FragileCargo/TerrainPBR") ?? Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (lit != null)
            {
                string matPath = Dir + "/AmazonTerrain.mat";
                AssetDatabase.DeleteAsset(matPath);
                var mat = new Material(lit) { name = "AmazonTerrain" };
                var cliffD = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Textures/PBR_aerial_rocks_02_D.jpg");
                var cliffN = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Textures/PBR_aerial_rocks_02_N.jpg");
                if (mat.HasProperty("_CliffD") && cliffD != null && cliffN != null) { mat.SetTexture("_CliffD", cliffD); mat.SetTexture("_CliffN", cliffN); mat.SetFloat("_CliffOn", 1f); }
                AssetDatabase.CreateAsset(mat, matPath);
                terrain.materialTemplate = mat;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[AmazonTerrain] built " + Res + "x" + Res + " terrain, " + data.terrainLayers.Length + " layers");
        }

        private static void RemoveOldGround()
        {
            GameObject track = GameObject.Find("Track");
            foreach (string n in OldGround)
            {
                Transform t = track != null ? track.transform.Find(n) : null;
                if (t == null)
                {
                    GameObject g = GameObject.Find(n);
                    t = g != null && g.GetComponent<Terrain>() == null ? g.transform : null;
                }
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
        }

        // ---- layers ----

        private const string Raw = "Assets/_RawDownloads/polyhaven";

        private static TerrainLayer[] MakeLayers()
        {
            // id = Poly Haven set (CC0) fetched with Tools/fetch_cc0_assets.py (2k diffuse / nor_gl / AO / Rough / Displacement); a mask map (R metal, G AO, B height, A smoothness) is composed from them
            return new[]
            {
                Layer("Mud", "brown_mud_rocks_01", 5f, new Vector4(1.55f, 1.0f, 0.72f, 1f), 0.15f, 0.55f, 1.4f),          // red-brown track
                Layer("Forest", "brown_mud_leaves_01", 6f, new Vector4(0.50f, 0.60f, 0.34f, 1f), 0.05f, 0.30f, 1.3f),     // jungle leaf litter
                Layer("Grass", "forrest_ground_03", 8f, new Vector4(0.50f, 0.68f, 0.32f, 1f), 0.04f, 0.30f, 1.3f),        // mossy forest floor
                Layer("Rock", "rock_face_03", 7f, new Vector4(0.80f, 0.76f, 0.70f, 1f), 0.08f, 0.55f, 1.6f),             // cliffs / steep slopes
                Layer("WetMud", "aerial_mud_1", 7f, new Vector4(0.86f, 0.7f, 0.52f, 1f), 0.08f, 0.32f, 1.3f),            // river-bank sludge: matte wet mud (was glossy: read as a black plastic band)
                Layer("ForestB", "brown_mud_leaves_01", 17f, new Vector4(0.38f, 0.48f, 0.27f, 1f), 0.05f, 0.30f, 1.2f),  // coprime scale + darker tint: breaks tiling
                Layer("Dust", "red_laterite_soil_stones", 9f, new Vector4(1.5f, 1.2f, 0.8f, 1f), 0.02f, 0.2f, 1.2f),    // dry ochre ground (ridge, sawmill, cliffs)
                Layer("Moss", "forrest_ground_03", 11f, new Vector4(0.24f, 0.62f, 0.2f, 1f), 0.05f, 0.3f, 1.2f),        // deep saturated jungle floor
            };
        }

        private static TerrainLayer Layer(string name, string id, float tile, Vector4 tintMax, float smoothBias, float smoothMax, float normalScale)
        {
            string stem = TexDir + "/PBR_" + id;
            string src = Raw + "/" + id + "/";
            if (!File.Exists(stem + "_D.jpg")) { File.Copy(src + "Diffuse_2k.jpg", stem + "_D.jpg", true); File.Copy(src + "nor_gl_2k.jpg", stem + "_N.jpg", true); }
            if (!File.Exists(stem + "_M.png")) File.WriteAllBytes(stem + "_M.png", BuildMask(src).EncodeToPNG());
            AssetDatabase.Refresh();
            Texture2D d = ImportTexture(stem + "_D.jpg", false);
            Texture2D n = ImportTexture(stem + "_N.jpg", true);
            AssetDatabase.ImportAsset(stem + "_M.png", ImportAssetOptions.ForceSynchronousImport);
            var mi = AssetImporter.GetAtPath(stem + "_M.png") as TextureImporter;
            if (mi != null && (mi.sRGBTexture || mi.textureCompression != TextureImporterCompression.Compressed)) { mi.sRGBTexture = false; mi.wrapMode = TextureWrapMode.Repeat; mi.anisoLevel = 8; mi.SaveAndReimport(); }
            Texture2D m = AssetDatabase.LoadAssetAtPath<Texture2D>(stem + "_M.png");
            string path = LayerDir + "/Layer_" + name + ".terrainlayer";
            AssetDatabase.DeleteAsset(path);
            var layer = new TerrainLayer
            {
                diffuseTexture = d,
                normalMapTexture = n,
                maskMapTexture = m,
                tileSize = new Vector2(tile, tile),
                smoothness = smoothBias,
                metallic = 0f,
                normalScale = normalScale,
                diffuseRemapMin = Vector4.zero,
                diffuseRemapMax = tintMax,
                maskMapRemapMin = new Vector4(0f, 0.15f, 0f, smoothBias * 0.5f),   // metal, AO floor, height, smoothness floor
                maskMapRemapMax = new Vector4(0f, 1f, 1f, smoothMax),              // smoothness ceiling: wet layers glossy, dry ones satin
            };
            AssetDatabase.CreateAsset(layer, path);
            return layer;
        }

        /// <summary>Composes a URP mask map (R metallic=0, G AO, B height, A smoothness=1-roughness) at 1024 px from the Poly Haven AO / Displacement / Rough jpgs.</summary>
        private static Texture2D BuildMask(string src)
        {
            Texture2D ao = Load(src + "AO_2k.jpg"), disp = Load(src + "Displacement_2k.jpg"), rough = Load(src + "Rough_2k.jpg");
            const int S = 1024;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false, true);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S, v = (y + 0.5f) / S;
                    px[y * S + x] = new Color(0f, ao.GetPixelBilinear(u, v).r, disp.GetPixelBilinear(u, v).r, 1f - rough.GetPixelBilinear(u, v).r);
                }
            }
            t.SetPixels32(px);
            t.Apply();
            Object.DestroyImmediate(ao); Object.DestroyImmediate(disp); Object.DestroyImmediate(rough);
            return t;
        }

        private static Texture2D Load(string file)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(file));
            return t;
        }

        private static Texture2D ImportTexture(string path, bool normal)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool changed = false;
                TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != type) { imp.textureType = type; changed = true; }
                if (!normal && !imp.sRGBTexture) { imp.sRGBTexture = true; changed = true; }
                if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; changed = true; }
                if (imp.anisoLevel != 8) { imp.anisoLevel = 8; changed = true; }
                if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; changed = true; }
                if (changed) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---- splat ----

        private static void PaintSplat(TerrainData data, float[,] world, float sizeX, float sizeZ)
        {
            var a = new float[AlphaRes, AlphaRes, 8];
            var sinkList = new System.Collections.Generic.List<Vector2>();
            for (float sa = FragileCargo.Core.Level.RouteBeats.SinkArcA; sa <= FragileCargo.Core.Level.RouteBeats.SinkArcB; sa += 1f) sinkList.Add(FragileCargo.Game.Art.TrackPath.At(sa));
            Vector2[] sinkPts = sinkList.ToArray();
            float sinkMinX = 1e9f, sinkMaxX = -1e9f, sinkMinZ = 1e9f, sinkMaxZ = -1e9f;
            foreach (Vector2 sp in sinkPts) { sinkMinX = Mathf.Min(sinkMinX, sp.x - 9f); sinkMaxX = Mathf.Max(sinkMaxX, sp.x + 9f); sinkMinZ = Mathf.Min(sinkMinZ, sp.y - 9f); sinkMaxZ = Mathf.Max(sinkMaxZ, sp.y + 9f); }
            float cellX = sizeX / (Res - 1), cellZ = sizeZ / (Res - 1);
            System.Threading.Tasks.Parallel.For(0, AlphaRes, zi =>
            {
                float z = AmazonLayout.MinZ + sizeZ * zi / (AlphaRes - 1);
                int hz = Mathf.Clamp(Mathf.RoundToInt((float)zi / (AlphaRes - 1) * (Res - 1)), 1, Res - 2);
                for (int xi = 0; xi < AlphaRes; xi++)
                {
                    float x = AmazonLayout.MinX + sizeX * xi / (AlphaRes - 1);
                    int hx = Mathf.Clamp(Mathf.RoundToInt((float)xi / (AlphaRes - 1) * (Res - 1)), 1, Res - 2);
                    float h = world[hz, hx];
                    float gx = (world[hz, hx + 1] - world[hz, hx - 1]) / (2f * cellX);
                    float gz = (world[hz + 1, hx] - world[hz - 1, hx]) / (2f * cellZ);
                    float slope = Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;

                    AmazonHeight.Near(x, z, out float trackD, out float trackE);
                    if (trackD > 300f) trackD = 300f;
                    float padD = AmazonHeight.PadDistance(x, z);
                    float noiseA = N(x, z, 0.045f, 100f);
                    float noiseB = N(x, z, 0.012f, 300f);
                    float edgeNoise = N(x, z, 0.35f, 0f) - 0.5f;

                    float mud = 1f - Smoothstep(3.6f + edgeNoise * 2.5f, 6.8f + edgeNoise * 2.5f, trackD);
                    mud = Mathf.Max(mud, 0.9f * (1f - Smoothstep(AmazonLayout.PadRadius * 0.45f + edgeNoise * 3f, AmazonLayout.PadRadius * 0.9f, padD + AmazonLayout.PadRadius)));
                    // camps (village / sawmill / river camp): a ragged patch of packed earth under the huts, so the ground reads clean instead of murky litter
                    float cpD = 1e9f;
                    for (int k = 0; k < AmazonLayout.Checkpoints.Length; k++)
                    {
                        float ex = x - AmazonLayout.Checkpoints[k].x, ez = z - AmazonLayout.Checkpoints[k].z;
                        cpD = Mathf.Min(cpD, Mathf.Sqrt(ex * ex + ez * ez));
                    }
                    mud = Mathf.Max(mud, 0.95f * (1f - Smoothstep(10f + edgeNoise * 8f, 26f + edgeNoise * 8f, cpD)));
                    mud *= 1f - Smoothstep(1.2f, 3.5f, Mathf.Abs(h - trackE));
                    mud *= 1f - Smoothstep(18f, 30f, slope);                       // banks and ravine walls are rock/leaf, never road mud   // no road paint on ravine walls
                    // wet mud at sea-level water, and on the floor of every crossing ravine
                    float wet = 0f;
                    float bankMoist = 0f;   // creek banks: damp ground above the waterline
                    if (h < AmazonLayout.WaterY + 1.5f && h > -6f) wet = 1f - Smoothstep(AmazonLayout.WaterY - 0.7f + (edgeNoise + (N(x, z, 0.13f, 55f) - 0.5f)) * 0.9f, AmazonLayout.WaterY + 0.9f + noiseA * 0.8f + (N(x, z, 0.09f, 20f) - 0.5f) * 1.6f, h);
                    for (int c = 0; c < AmazonLayout.Crossings.Length; c++)
                    {
                        Vector2 cc = AmazonLayout.Crossings[c].Center;
                        float dx = x - cc.x, dzc = z - cc.y;
                        if (dx * dx + dzc * dzc > 160f * 160f) continue;
                        float wy = AmazonHeight.CrossingWaterY(c);
                        if (h < wy + 2f && h > wy - 3f) wet = Mathf.Max(wet, 1f - Smoothstep(wy - 0.5f, wy + 1.2f + noiseA * 0.8f, h));
                        if (h < wy + 24f && h > wy - 3f) bankMoist = Mathf.Max(bankMoist, 1f - Smoothstep(wy + 3f, wy + 24f, h));
                    }
                    float rock = Smoothstep(25f, 35f, slope + noiseA * 6f);
                    float rockBank = rock * bankMoist * 0.9f * (1f - Smoothstep(46f, 64f, slope)); rock -= rockBank;   // damp creek banks lose the bare rock look: mossy soil instead
                    // harbour quay: the approach dirt dissolves into ragged mud/gravel patches before the water instead of ending in a hard slab
                    float gravel = 0f;
                    if (Mathf.Abs(x) < 70f && z > AmazonLayout.HarborDockZ - 6f && z < AmazonLayout.HarborDockZ + 22f)
                    {
                        float tq = z - AmazonLayout.HarborDockZ + (N(x, z, 0.21f, 310f) - 0.5f) * 9f + edgeNoise * 4f;
                        float fade = Smoothstep(1f, 13f, tq);
                        mud *= Mathf.Lerp(0.25f, 1f, fade);
                        gravel = (1f - fade) * Smoothstep(0.42f, 0.62f, N(x, z, 0.33f, 520f));
                        rock = Mathf.Max(rock, gravel * 0.7f);
                        wet = Mathf.Max(wet, (1f - fade) * 0.55f * Smoothstep(0.5f, 0.7f, N(x, z, 0.17f, 640f)));
                    }
                    var zone = FragileCargo.Core.Level.AmazonZones.At(x, z);
                    float offRoad = Smoothstep(7f, 20f, trackD);
                    rock = Mathf.Max(rock, zone.Rock * offRoad * Smoothstep(0.38f, 0.62f, N(x, z, 0.03f, 410f) + (noiseA - 0.5f) * 0.3f));
                    wet = Mathf.Max(wet, zone.Wet * offRoad * Smoothstep(0.42f, 0.62f, N(x, z, 0.05f, 150f)) * 0.9f);
                    float open = Mathf.Max(Smoothstep(0.35f, 0.65f, noiseB), zone.Grass * offRoad);              // clearings vs forest floor
                    float nearTrack = 1f - Smoothstep(8f, 40f, trackD);          // verges are a bit lighter
                    float grass = Mathf.Clamp01(open * (0.35f + 0.6f * zone.Grass) + nearTrack * 0.15f);
                    float forest = 1f - grass;

                    // flat-ground variety: dark leaf-litter / wet-mud patches by noise, and moss creeping up from the water
                    float offR = Smoothstep(7f, 20f, trackD);
                    wet = Mathf.Max(wet, 0.55f * offR * (1f - rock) * Smoothstep(0.64f, 0.76f, N(x, z, 0.16f, 1400f)));
                    float nearWater = 1f - Smoothstep(AmazonLayout.WaterY + 0.8f, AmazonLayout.WaterY + 6f, h);
                    float mossBoost = Mathf.Clamp01(nearWater * 0.7f + rockBank * 1.2f);
                    float free = 1f - Mathf.Max(mud, Mathf.Max(wet, rock));
                    free = Mathf.Max(0f, free);
                    // tow pull-out sink (RouteBeats): the whole road width under it is dark WetMud
                    float sinkW = 0f;
                    if (x > sinkMinX && x < sinkMaxX && z > sinkMinZ && z < sinkMaxZ)
                        for (int q = 0; q < sinkPts.Length; q++) { float ex = x - sinkPts[q].x, ez = z - sinkPts[q].y; sinkW = Mathf.Max(sinkW, 1f - Smoothstep(5.5f, 8f, Mathf.Sqrt(ex * ex + ez * ez))); }
                    if (sinkW > 0f) { mud *= 1f - sinkW; wet = Mathf.Max(wet, sinkW); }
                    float w0 = mud;
                    float w3 = rock * (1f - mud * 0.6f);                      // steep ground is always rock, even at the water line (ravine walls were wet-mud smears)
                    float w4 = wet * (1f - mud) * (1f - rock);
                    float mix = Smoothstep(0.35f, 0.65f, N(x, z, 0.021f, 700f) * 0.7f + N(x, z, 0.09f, 40f) * 0.3f);
                    float gn = N(x, z, 0.05f, 900f);
                    float w1 = free * forest * mix, w2 = free * grass * (1f - 0.35f * gn), w5 = free * forest * (1f - mix) + free * grass * 0.35f * gn;
                    // zone ground character: dry ochre dust vs saturated moss replace the generic forest/grass floor
                    float dn = Smoothstep(0.3f, 0.5f, N(x, z, 0.02f, 820f) + (noiseA - 0.5f) * 0.3f);
                    float w6 = free * zone.Dust * offRoad * Mathf.Lerp(0.7f, 1f, dn) * Mathf.Lerp(0.2f, 1f, Smoothstep(0.35f, 0.65f, N(x, z, 0.06f, 1700f))), w7 = free * zone.Moss * offRoad * Mathf.Lerp(0.6f, 1f, 1f - dn * 0.4f);
                    w7 += free * mossBoost * offR * 0.8f + rockBank * 0.6f;
                    float keep = 1f - Mathf.Min(1f, w6 + w7);
                    w1 *= keep; w2 *= keep; w5 *= keep;
                    float sum = w0 + w1 + w2 + w3 + w4 + w5 + w6 + w7;
                    if (sum < 1e-4f) { w1 = 1f; sum = 1f; }
                    a[zi, xi, 0] = w0 / sum; a[zi, xi, 1] = w1 / sum; a[zi, xi, 2] = w2 / sum; a[zi, xi, 3] = w3 / sum; a[zi, xi, 4] = w4 / sum; a[zi, xi, 5] = w5 / sum; a[zi, xi, 6] = w6 / sum; a[zi, xi, 7] = w7 / sum;
                }
            });
            data.SetAlphamaps(0, 0, a);
        }

        private static float N(float x, float z, float freq, float offset) => AmazonHeight.ValueNoise(x * freq + offset, z * freq + offset, 3);

        private static float Smoothstep(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
