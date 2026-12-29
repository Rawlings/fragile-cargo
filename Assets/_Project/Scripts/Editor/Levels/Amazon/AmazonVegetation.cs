using System.Collections.Generic;
using System.Linq;
using System.IO;
using FragileCargo.Core.Level;
using FragileCargo.Game;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Vegetation workstream (V), v2 for the 3.6 km route. Build scatters a believable, terrain-aware Amazon jungle as GPU-instanced draws
    /// (<see cref="VegInstancer"/>, chunk streamed): dense canopy in valleys and on slopes, emergent giants, palms and reeds in wet ground,
    /// scrub and rock on ridges and steep ground (nothing tall above 40 degrees), a thin verge along the track (+-8 m clear), open vistas on
    /// the downhill side of ridge sections, and clearings at Base Camp (30 m) and the checkpoints (18 m). Trees and boulders near the track
    /// also get cheap static colliders (the instancer builds them at runtime).
    /// </summary>
    public static class AmazonVegetation
    {
        private const float ChunkSize = 100f;
        private const float ColliderBand = 120f; // trees/boulders within this distance of the track polyline get colliders
        private const float BaseCampClear = 30f, CheckpointClear = 18f;

        private sealed class Species
        {
            public string Name;
            public readonly List<int> Protos = new List<int>();
            public float ColRadius, ColHeight; // collider at scale 1 (height 0 = sphere); radius 0 = none
        }

        private sealed class Context
        {
            public readonly List<VegInstancer.Proto> Protos = new List<VegInstancer.Proto>();
            public readonly Dictionary<string, Species> Species = new Dictionary<string, Species>();
            public readonly Dictionary<long, Dictionary<int, List<VegInstancer.Instance>>> Chunks = new Dictionary<long, Dictionary<int, List<VegInstancer.Instance>>>();
            public readonly List<Vector3> ColPos = new List<Vector3>();
            public readonly List<Vector2> ColSize = new List<Vector2>();
            public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
            public Field F;
            public int Count, Trunks, Boulders, RejTrack, RejOverlap;
            public Terrain Ground;                                   // the built terrain: instances stand on exactly what is drawn and collided (not on the 4 m planning grid)
            public readonly Dictionary<long, List<Bounds>> Structs = new Dictionary<long, List<Bounds>>(); // built structures (ramps, decks, huts...): plants never grow through them
            public int RejStruct;
            public readonly List<Vector3> LogKeep = new List<Vector3>();   // x, z, radius: shore logs / driftwood; ground cover is cleared round them (RIVERFIX: grass blades clipped through the bank logs)
            public readonly Dictionary<long, List<Vector3>> Solids = new Dictionary<long, List<Vector3>>(); // x, z, radius of placed trunks/boulders (spacing)
        }

        // ---------------------------------------------------------------- terrain field (4 m grid)

        private sealed class Field
        {
            public const float Cell = 4f;
            public readonly int Nx, Nz;
            public readonly float[] H, Slope, Curv, DTrack, TrackY, DPad, DWet;

            public Field()
            {
                Nx = (int)((AmazonLayout.MaxX - AmazonLayout.MinX) / Cell) + 1;
                Nz = (int)((AmazonLayout.MaxZ - AmazonLayout.MinZ) / Cell) + 1;
                int n = Nx * Nz;
                H = new float[n]; Slope = new float[n]; Curv = new float[n]; DTrack = new float[n]; TrackY = new float[n]; DPad = new float[n]; DWet = new float[n];
                for (int iz = 0; iz < Nz; iz++)
                    for (int ix = 0; ix < Nx; ix++)
                        H[iz * Nx + ix] = AmazonHeight.Height(AmazonLayout.MinX + ix * Cell, AmazonLayout.MinZ + iz * Cell);

                for (int iz = 0; iz < Nz; iz++)
                {
                    for (int ix = 0; ix < Nx; ix++)
                    {
                        int i = iz * Nx + ix;
                        float x = AmazonLayout.MinX + ix * Cell, z = AmazonLayout.MinZ + iz * Cell;
                        float gx = (H[iz * Nx + Mathf.Min(Nx - 1, ix + 1)] - H[iz * Nx + Mathf.Max(0, ix - 1)]) / (2f * Cell);
                        float gz = (H[Mathf.Min(Nz - 1, iz + 1) * Nx + ix] - H[Mathf.Max(0, iz - 1) * Nx + ix]) / (2f * Cell);
                        Slope[i] = Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
                        float ring = 0f;
                        for (int k = 0; k < 8; k++)
                        {
                            int sx = Mathf.Clamp(ix + Mathf.RoundToInt(Mathf.Cos(k * 0.785f) * 6f), 0, Nx - 1), sz = Mathf.Clamp(iz + Mathf.RoundToInt(Mathf.Sin(k * 0.785f) * 6f), 0, Nz - 1);
                            ring += H[sz * Nx + sx];
                        }

                        Curv[i] = H[i] - ring / 8f; // > 0 on ridges and knolls, < 0 in hollows

                        float pad = Vector2.Distance(new Vector2(x, z), new Vector2(AmazonLayout.BaseCamp.x, AmazonLayout.BaseCamp.z)) - BaseCampClear;
                        foreach (Vector3 c in AmazonLayout.Checkpoints) pad = Mathf.Min(pad, Vector2.Distance(new Vector2(x, z), new Vector2(c.x, c.z)) - CheckpointClear);
                        DPad[i] = pad;

                        float wet = Mathf.Abs((z - AmazonHeight.RiverCenterAt(x)) * AmazonHeight.RiverCos(x)) - AmazonHeight.RiverHalfAt(x, z - AmazonHeight.RiverCenterAt(x));
                        foreach (var cr in AmazonLayout.Crossings) wet = Mathf.Min(wet, Vector2.Distance(new Vector2(x, z), cr.Center) - cr.Width * 0.5f);
                        DWet[i] = wet;
                        DTrack[i] = 9999f;
                    }
                }

                // Distance to the track polyline (and the track elevation there), stamped segment by segment within 190 m.
                const float reach = 190f;
                Vector2[] t = AmazonLayout.Track;
                for (int s = 0; s + 1 < t.Length; s++)
                {
                    Vector2 a = t[s], b = t[s + 1], ab = b - a;
                    float len2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
                    int x0 = Mathf.Max(0, (int)((Mathf.Min(a.x, b.x) - reach - AmazonLayout.MinX) / Cell)), x1 = Mathf.Min(Nx - 1, (int)((Mathf.Max(a.x, b.x) + reach - AmazonLayout.MinX) / Cell) + 1);
                    int z0 = Mathf.Max(0, (int)((Mathf.Min(a.y, b.y) - reach - AmazonLayout.MinZ) / Cell)), z1 = Mathf.Min(Nz - 1, (int)((Mathf.Max(a.y, b.y) + reach - AmazonLayout.MinZ) / Cell) + 1);
                    for (int iz = z0; iz <= z1; iz++)
                    {
                        for (int ix = x0; ix <= x1; ix++)
                        {
                            var p = new Vector2(AmazonLayout.MinX + ix * Cell, AmazonLayout.MinZ + iz * Cell);
                            float u = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                            float d = (p - (a + ab * u)).magnitude;
                            int i = iz * Nx + ix;
                            if (d < DTrack[i]) { DTrack[i] = d; TrackY[i] = Mathf.Lerp(AmazonLayout.TrackElev[s], AmazonLayout.TrackElev[s + 1], u); }
                        }
                    }
                }
            }

            /// <summary>Bilinear distance to the track (the nearest-node lookup in <see cref="Idx"/> is off by up to ~2.8 m).</summary>
            public float SampleDTrack(float x, float z)
            {
                float fx = Mathf.Clamp((x - AmazonLayout.MinX) / Cell, 0f, Nx - 1.001f), fz = Mathf.Clamp((z - AmazonLayout.MinZ) / Cell, 0f, Nz - 1.001f);
                int ix = (int)fx, iz = (int)fz;
                float tx = fx - ix, tz = fz - iz;
                float a = Mathf.Lerp(DTrack[iz * Nx + ix], DTrack[iz * Nx + ix + 1], tx), b = Mathf.Lerp(DTrack[(iz + 1) * Nx + ix], DTrack[(iz + 1) * Nx + ix + 1], tx);
                return Mathf.Lerp(a, b, tz);
            }

            /// <summary>Bilinear height from the grid (cheap); exact AmazonHeight is used near the track where wheels and trunks must meet the ground precisely.</summary>
            public float Sample(float x, float z)
            {
                float fx = Mathf.Clamp((x - AmazonLayout.MinX) / Cell, 0f, Nx - 1.001f), fz = Mathf.Clamp((z - AmazonLayout.MinZ) / Cell, 0f, Nz - 1.001f);
                int ix = (int)fx, iz = (int)fz;
                float tx = fx - ix, tz = fz - iz;
                float a = Mathf.Lerp(H[iz * Nx + ix], H[iz * Nx + ix + 1], tx), b = Mathf.Lerp(H[(iz + 1) * Nx + ix], H[(iz + 1) * Nx + ix + 1], tx);
                return Mathf.Lerp(a, b, tz);
            }

            public int Idx(float x, float z) =>
                Mathf.Clamp(Mathf.RoundToInt((z - AmazonLayout.MinZ) / Cell), 0, Nz - 1) * Nx + Mathf.Clamp(Mathf.RoundToInt((x - AmazonLayout.MinX) / Cell), 0, Nx - 1);
        }

        // ---------------------------------------------------------------- build

        public static void Build(Transform root)
        {
            AmazonVegetationMeshes.EnsureFolders();
            var ctx = new Context();
            RegisterSpecies(ctx);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var field = new Field();
            ctx.F = field;
            ctx.Ground = root.GetComponentInChildren<Terrain>();
            IndexStructures(ctx, root);
            long tField = clock.ElapsedMilliseconds;
            Scatter(ctx, field);
            GroundCover(ctx, field);
            HarbourBankFringe(ctx);
            RiverEdges(ctx);
            ClearAroundLogs(ctx);
            VergeProps(ctx, field);
            Debug.Log($"[VEG] rejected near structures: {ctx.RejStruct}");
            Debug.Log($"[VEG] timing: field {tField} ms, scatter {clock.ElapsedMilliseconds - tField} ms");

            var go = new GameObject("Vegetation");
            go.transform.SetParent(root, false);
            var inst = go.AddComponent<VegInstancer>();
            inst.Protos = ctx.Protos.ToArray();
            var chunks = new List<VegInstancer.Chunk>();
            foreach (var kv in ctx.Chunks)
            {
                var chunk = new VegInstancer.Chunk();
                Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                var batches = new List<VegInstancer.Batch>();
                foreach (var b in kv.Value)
                {
                    batches.Add(new VegInstancer.Batch { Proto = b.Key, Packed = VegInstancer.Batch.Pack(b.Value) });
                    Bounds mb = ctx.Protos[b.Key].Mesh.bounds;
                    Vector3 ls = ctx.Protos[b.Key].Local.lossyScale;
                    float fit = Mathf.Max(ls.x, ls.y, ls.z);
                    float size = Mathf.Max(mb.size.x, mb.size.y, mb.size.z) * fit; // generous: covers any axis order the model was authored in
                    foreach (var i in b.Value)
                    {
                        float reach = size * i.Scale * 0.75f + 2f;
                        min = Vector3.Min(min, i.Position - new Vector3(reach, 3f, reach));
                        max = Vector3.Max(max, i.Position + new Vector3(reach, size * i.Scale + 3f, reach));
                    }
                }

                chunk.Center = (min + max) * 0.5f;
                chunk.Extents = (max - min) * 0.5f;
                chunk.Batches = batches.ToArray();
                chunks.Add(chunk);
            }

            inst.Chunks = chunks.ToArray();
            inst.ColliderData = VegInstancer.PackColliders(ctx.ColPos, ctx.ColSize);
            inst.enabled = false; inst.enabled = true; // data arrived after AddComponent: re-run OnEnable so edit-mode renders (look tool) draw the jungle
            AssetDatabase.SaveAssets();
            var sb = new System.Text.StringBuilder();
            foreach (var kv in ctx.Counts) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(' ');
            Debug.Log($"[VEG] rejected near track {ctx.RejTrack}, overlapping solids {ctx.RejOverlap}");
            Debug.Log($"[VEG] build: {ctx.Count} plants in {chunks.Count} chunks, {ctx.Protos.Count} prototypes, bakedColliders trunks={ctx.Trunks} boulders={ctx.Boulders} | {sb}");
        }

        // ---------------------------------------------------------------- species

        private static void RegisterSpecies(Context ctx)
        {
            Texture2D atlas = null;

            Material treeMat = AmazonVegetationMeshes.VegMaterial("Veg_Tree", AmazonVegetationMeshes.TreeAtlas(), new Color(0.92f, 0.96f, 0.86f), 0.85f, 0.35f);
            Material palmMat = AmazonVegetationMeshes.VegMaterial("Veg_Palm", AmazonVegetationMeshes.PalmAtlas(), new Color(0.92f, 0.96f, 0.86f), 0.7f, 0.4f);
            Material fernMat = AmazonVegetationMeshes.VegMaterial("Veg_Fern", AmazonVegetationMeshes.FrondTexture(), new Color(0.9f, 0.95f, 0.85f), 0.75f, 0.35f);
            Material bigLeafMat = AmazonVegetationMeshes.VegMaterial("Veg_BigLeaf", AmazonVegetationMeshes.BigLeafTexture(), new Color(0.9f, 0.95f, 0.85f), 0.7f, 0.35f);
            Material rockMat = AmazonVegetationMeshes.VegMaterial("Veg_Rock", RockPhoto("D"), new Color(0.80f, 0.74f, 0.66f), 0.1f, 0.25f, false, 0f);   // ROCKS1: real grey-brown stone photo + normal map (the Blender rocks carry world-scale UVs); was a flat tint on a null atlas
            rockMat.SetTexture("_BumpMap", RockPhoto("N")); rockMat.SetFloat("_BumpScale", 1.0f); rockMat.SetFloat("_Relief", 0.3f); rockMat.SetFloat("_Gloss", 0f);
            Material woodMat = AmazonVegetationMeshes.VegMaterial("Veg_Wood", atlas, new Color(0.30f, 0.22f, 0.15f), 0.1f, 0.25f, false, 0f);   // bark brown: the old tint was tuned to a colour atlas we no longer use
            Material grassMat = AmazonVegetationMeshes.VegMaterial("Veg_Reed", atlas, new Color(0.40f, 0.50f, 0.25f), 0.55f, 0.4f, true, 0f);
            grassMat.SetFloat("_Trans", 0.4f); grassMat.SetFloat("_Rim", 0.15f);   // thin blades backlit at 1.6 glowed lime like neon

            // Canopy trees (leaf-card crowns). Heights at scale 1: 10 to 24 m; instance scale 0.75-1.45.
            var specs = new[]
            {
                ("Tree0", 11, new AmazonVegetationMeshesSpec(8.5f, 0.55f, 0.32f, 0.02f, 0.8f, new Vector3(0f, 11.0f, 0f), new Vector3(7.0f, 4.6f, 7.0f), 14, 16, 1.79f)),
                ("Tree1", 21, new AmazonVegetationMeshesSpec(11f, 0.60f, 0.34f, 0.03f, 0.9f, new Vector3(0f, 15.5f, 0f), new Vector3(5.6f, 6.2f, 5.6f), 14, 16, 1.72f)),
                ("Tree2", 31, new AmazonVegetationMeshesSpec(7f, 0.60f, 0.38f, 0.05f, 0.7f, new Vector3(0f, 9.5f, 0f), new Vector3(9.0f, 3.5f, 9.0f), 16, 16, 1.95f)),
                ("Tree3", 41, new AmazonVegetationMeshesSpec(10f, 0.40f, 0.22f, 0.08f, 0.5f, new Vector3(0f, 13.0f, 0f), new Vector3(4.6f, 5.2f, 4.6f), 12, 16, 1.56f)),
                ("Tree4", 51, new AmazonVegetationMeshesSpec(4.5f, 0.30f, 0.20f, 0.06f, 0.4f, new Vector3(0f, 6.2f, 0f), new Vector3(3.6f, 2.8f, 3.6f), 9, 14, 1.25f)),
                ("Giant0", 61, new AmazonVegetationMeshesSpec(30f, 1.10f, 0.60f, 0.02f, 1.3f, new Vector3(0f, 35.0f, 0f), new Vector3(14f, 9f, 14f), 44, 16, 2.81f)),
                ("Giant1", 71, new AmazonVegetationMeshesSpec(27f, 0.95f, 0.55f, 0.03f, 1.1f, new Vector3(0f, 31.5f, 0f), new Vector3(11f, 8.5f, 11f), 36, 16, 2.50f)),
            };
            var (canopyAlbedo, canopyNormal) = AmazonVegetationMeshes.CanopyAtlas();
            Material canopyMat = null;
            if (canopyAlbedo != null)
            {
                // Real scanned leaf clusters + normal map; deep jungle tint (no lime), strong per-tree variation.
                canopyMat = AmazonVegetationMeshes.VegMaterial("Veg_Tree_Canopy", canopyAlbedo, new Color(0.90f, 0.95f, 0.88f), 0.9f, 0.35f);
                canopyMat.SetTexture("_BumpMap", canopyNormal);
                canopyMat.SetFloat("_BumpScale", 1.15f);
                canopyMat.SetFloat("_Gloss", 0.22f);
                canopyMat.SetFloat("_Trans", 1.1f);
                EditorUtility.SetDirty(canopyMat);
            }

            // Blender-built solid-crown trees replace the sparse leaf-card scatter trees (Tree0-4); the card versions remain as fallback and for the Giants.
            Material bLeaf = AmazonVegetationMeshes.VegMaterial("Veg_BLeaf", AmazonVegetationMeshes.LeafMassTexture(), new Color(0.72f, 0.80f, 0.66f), 0.3f, 0.25f, true, 0f);   // leaf-clump texture, darker olive: the flat 0.15/0.27/0.10 tint read lime in sun
            bLeaf.SetFloat("_Trans", 0.05f); bLeaf.SetFloat("_Rim", 0.02f); bLeaf.SetFloat("_GradHeight", 0f);   // darker, less see-through crowns with a dark underside gradient
            Material bBark = AmazonVegetationMeshes.VegMaterial("Veg_BBark", atlas, new Color(0.20f, 0.17f, 0.13f), 0.1f, 0.25f, false, 0f);
            var bRoles = new Dictionary<string, Material> { { "Leaf", bLeaf }, { "Moss", bLeaf }, { "Bark", bBark } };
            var blender = new Dictionary<string, (string, float)> { { "Tree0", ("Canopy_01", 14.5f) }, { "Tree1", ("Canopy_02", 17.8f) }, { "Tree2", ("Canopy_03", 11.7f) }, { "Tree3", ("VineTree_01", 17.4f) }, { "Tree4", ("VineTree_02", 12.2f) } };

            // Branching Blender trees (Tools/blender/props_trees3.py): space-colonisation skeleton, scanned leaf sprigs only at twig tips. Default; FC_CARD_TREES=1 keeps the old card trees.
            Material brLeaf = null, brBark = null; Dictionary<string, Material> brRoles = null;
            var branching = new Dictionary<string, (string asset, float size, float colR, float colH)>
            {
                { "Giant0", ("BrEmergent_01", 31.2f, 1.15f, 7f) }, { "Giant1", ("BrEmergent_02", 24.6f, 0.95f, 7f) },
                { "Tree0", ("BrMid_01", 14.5f, 0.42f, 5f) }, { "Tree1", ("BrMid_02", 16.9f, 0.48f, 6f) }, { "Tree2", ("BrVine_01", 14.3f, 0.40f, 5f) },
                { "Tree3", ("BrUmbrella_01", 17.0f, 0.30f, 6f) }, { "Tree4", ("BrSapling_01", 6.9f, 0.16f, 3f) },
            };
            if (System.Environment.GetEnvironmentVariable("FC_CARD_TREES") != "1" && OwnAssets.Load("Own_Env_BrMid_01") != null)
            {
                Texture2D brLeafTex = BranchTex("Assets/_Project/Art/Own/Trees/Tex_BrLeaf.png", true), brBarkTex = BranchTex("Assets/_Project/Art/Own/Trees/Tex_BrBark.png", false);
                if (brLeafTex != null)
                {
                    brLeaf = AmazonVegetationMeshes.VegMaterial("Veg_BrTreeLeaf", brLeafTex, new Color(0.74f, 0.88f, 0.62f), 0.55f, 0.35f, true, 0.5f);
                    brLeaf.SetFloat("_Palette", 1f);   // blue-green / mid / olive / dry-tip palette per tree + wider per-sprig hue (the old (0.80,0.98,0.50) tint made every crown lime)
                    brLeaf.SetFloat("_Trans", 0.6f); brLeaf.SetFloat("_Rim", 0.04f);
                    brBark = AmazonVegetationMeshes.VegMaterial("Veg_BrTreeBark", brBarkTex, new Color(1.0f, 0.95f, 0.88f), 0.25f, 0.25f, false, 0f);   // the tile (make_bark_tex.py) carries the colour; tint ~neutral
                    brBark.SetFloat("_Relief", 2.2f); brBark.SetFloat("_Trans", 0f); brBark.SetFloat("_Rim", 0f);
                    EditorUtility.SetDirty(brLeaf); EditorUtility.SetDirty(brBark);
                    brRoles = new Dictionary<string, Material> { { "Leaf", brLeaf }, { "Moss", brLeaf }, { "Bark", brBark } };
                }
            }

            foreach (var (name, seed, sp) in specs)
            {
                bool giant = name.StartsWith("Giant");
                if (brRoles != null && branching.TryGetValue(name, out var br) && OwnAssets.Load("Own_Env_" + br.asset) != null)
                {
                    AddPrefab(ctx, name, OwnAssets.PathFor("Own_Env_" + br.asset), br.size, false, brLeaf, giant ? 760f : 620f, giant ? 160f : 130f, false, brRoles, true);
                    if (ctx.Species.ContainsKey(name)) { ctx.Species[name].ColRadius = br.colR; ctx.Species[name].ColHeight = br.colH; }
                    continue;
                }
                if (System.Environment.GetEnvironmentVariable("FC_BLENDER_TREES") == "1" && blender.TryGetValue(name, out var bt) && OwnAssets.Load("Own_Env_" + bt.Item1) != null)
                {
                    AddPrefab(ctx, name, OwnAssets.PathFor("Own_Env_" + bt.Item1), bt.Item2, false, bLeaf, 520f, 130f, false, bRoles);
                    ctx.Species[name].ColRadius = sp.BaseRadius * (1f + 0.3f * sp.Buttress) * 0.9f;
                    ctx.Species[name].ColHeight = Mathf.Min(sp.TrunkHeight * 0.45f, 7f);
                    continue;
                }
                if (canopyMat != null)
                {
                    var ts = sp.ToSpec();
                    ts.LeafScale = 0.62f;
                    ts.CardsPerCluster = Mathf.RoundToInt(ts.CardsPerCluster * 1.7f);
                    ts.Fins = giant ? 6 : sp.BaseRadius >= 0.5f ? 5 : 4;
                    ts.Vines = giant ? 2 : 1;
                    ts.Epiphytes = giant ? 4 : 2;
                    float lodAt = giant ? 330f : 210f;
                    Add(ctx, name, AmazonVegetationMeshes.CanopyTree("Veg_" + name, seed, ts, false), new[] { canopyMat }, Matrix4x4.identity, lodAt, giant ? 220f : 130f);
                    ctx.Protos[ctx.Protos.Count - 1].FixedRange = true;
                    Add(ctx, name, AmazonVegetationMeshes.CanopyTree("Veg_" + name + "_Lod", seed + 1000, ts, true), new[] { canopyMat }, Matrix4x4.identity, giant ? 760f : 620f, 0f);
                    ctx.Protos[ctx.Protos.Count - 1].MinDistance = lodAt;
                    ctx.Protos[ctx.Protos.Count - 1].FixedRange = true;
                }
                else
                {
                    Mesh m = AmazonVegetationMeshes.Tree("Veg_" + name, seed, sp.ToSpec());
                    Add(ctx, name, m, new[] { treeMat }, Matrix4x4.identity, giant ? 720f : 540f, giant ? 220f : 130f);
                }

                ctx.Species[name].ColRadius = sp.BaseRadius * (1f + 0.3f * sp.Buttress) * 0.9f;
                ctx.Species[name].ColHeight = Mathf.Min(sp.TrunkHeight * 0.45f, 7f);
            }

            // Overhead canopy ceiling sheets (placed over the track in forest): leaf clusters at 13-21 m with gaps for dappled light.
            if (canopyMat != null && CeilingSheets)
            {
                float[] ch = { 13.5f, 16.5f, 20.5f }, cr = { 6.5f, 8.0f, 7.0f };
                int[] cn = { 9, 11, 10 };
                for (int i = 0; i < 3; i++)
                {
                    Add(ctx, "Ceil" + i, AmazonVegetationMeshes.CanopyCeiling("Veg_Ceil" + i, 500 + i, ch[i], cr[i], cn[i]), new[] { canopyMat }, Matrix4x4.identity, 170f, 55f);
                    ctx.Protos[ctx.Protos.Count - 1].FixedRange = true;
                }
            }

            // Shrubs: crowns without trunks.
            var shrubs = new[]
            {
                ("Shrub0", 81, new AmazonVegetationMeshesSpec(0f, 0f, 0f, 0f, 0f, new Vector3(0f, 0.75f, 0f), new Vector3(0.95f, 0.65f, 0.95f), 5, 11, 0.39f)),
                ("Shrub1", 91, new AmazonVegetationMeshesSpec(0f, 0f, 0f, 0f, 0f, new Vector3(0f, 1.1f, 0f), new Vector3(0.85f, 1.0f, 0.85f), 5, 11, 0.39f)),
                ("Shrub2", 101, new AmazonVegetationMeshesSpec(0f, 0f, 0f, 0f, 0f, new Vector3(0f, 0.55f, 0f), new Vector3(1.4f, 0.5f, 1.4f), 6, 11, 0.43f)),
            };
            foreach (var (name, seed, sp) in shrubs)
            {
                string bush = "Own_Env_BushDense_0" + (name[name.Length - 1] - '0' + 1);
                if (OwnAssets.Load(bush) != null)
                {
                    // Blender shrub (Tools/blender/props_shrubs.py): arching stems with scanned leaf cards (Foliage role), not the old dome-clump bushes.
                    Texture2D shrubTex = BranchTex("Assets/_Project/Art/Own/GroundCover/Tex_GcLeaf.png", true);
                    var shRoles = new Dictionary<string, Material>(bRoles);
                    if (shrubTex != null)
                    {
                        Material shLeaf = AmazonVegetationMeshes.VegMaterial("Veg_ShrubFoliage", shrubTex, new Color(0.92f, 1.05f, 0.58f), 0.45f, 0.4f, true, 0.5f);
                        shLeaf.SetFloat("_Trans", 0.7f); shLeaf.SetFloat("_Rim", 0.1f);
                        shRoles["Foliage"] = shLeaf;
                    }
                    AddPrefab(ctx, name, OwnAssets.PathFor(bush), sp.Radii.y * 2.2f, false, bBark, 170f, 35f, false, shRoles);
                }
                else if (canopyMat != null)
                {
                    var ts = sp.ToSpec();
                    ts.LeafScale = 1.0f;
                    ts.CardsPerCluster = Mathf.RoundToInt(ts.CardsPerCluster * 1.5f);
                    Add(ctx, name, AmazonVegetationMeshes.CanopyTree("Veg_" + name, seed, ts, false), new[] { canopyMat }, Matrix4x4.identity, 170f, 35f);
                }
                else Add(ctx, name, AmazonVegetationMeshes.Tree("Veg_" + name, seed, sp.ToSpec()), new[] { treeMat }, Matrix4x4.identity, 170f, 35f);
            }

            // Rainforest framing trees (Blender: buttress giants with limbs + dome crowns, cecropia umbrella, tall palms), placed beside the track so crowns arch over it.
            foreach (var (rn, rsz, rcol) in new[] { ("RfGiant_01", 27f, 0.95f), ("RfGiant_02", 22.5f, 0.8f), ("RfGiant_03", 30f, 1.1f), ("RfPalm_01", 14.5f, 0.28f), ("RfPalm_02", 10.8f, 0.24f) })
            {
                string sp = "Rf" + rn.Substring(2).Replace("_0", "");
                if (OwnAssets.Load("Own_Env_" + rn) == null) continue;
                AddPrefab(ctx, sp, OwnAssets.PathFor("Own_Env_" + rn), rsz, false, bLeaf, 520f, 150f, false, bRoles);
                if (ctx.Species.ContainsKey(sp)) { ctx.Species[sp].ColRadius = rcol; ctx.Species[sp].ColHeight = 7f; }
            }

            for (int i = 0; i < 4; i++)
            {
                Mesh palm = AmazonVegetationMeshes.Palm("Veg_Palm_" + i, 100 + i, 9f + i * 1.8f, 0.10f + 0.04f * i, 12 + i);
                Add(ctx, "Palm" + i, palm, new[] { palmMat }, Matrix4x4.identity, 420f, 100f);
                ctx.Species["Palm" + i].ColRadius = 0.22f;
                ctx.Species["Palm" + i].ColHeight = 4f;
            }

            for (int i = 0; i < 2; i++)
                Add(ctx, "Fern" + i, AmazonVegetationMeshes.Fern("Veg_Fern_" + i, 300 + i, 1.5f + 0.4f * i, 9 + 2 * i), new[] { fernMat }, Matrix4x4.identity, 120f, 25f);

            for (int i = 0; i < 3; i++)
                Add(ctx, "BigLeaf" + i, AmazonVegetationMeshes.BigLeaf("Veg_BigLeaf_" + i, 200 + i, 1.7f + 0.3f * i, 7 + i), new[] { bigLeafMat }, Matrix4x4.identity, 140f, 30f);

            foreach (string n in new[] { "Rock_01", "Rock_02", "Rock_03", "Rock_04", "Rock_05", "Rock_06", "Rock_07" })
                AddPrefab(ctx, n, OwnAssets.PathFor("Own_Env_" + n), 1.6f, false, rockMat, 280f, 70f, true);

            // Mossy, stratified, partly buried boulders (Blender): Rock + Moss roles, joined into the same rock pool as Rock_01-07.
            // Moss patches: opaque matte olive (the old Moss->Veg_BLeaf leaf-clump material read as dark cabbage domes sitting on the rock). Name contains "Rock" so it stays rigid (no wind sway).
            Material mossMat = AmazonVegetationMeshes.VegMaterial("Veg_RockMoss", RockPhoto("D"), new Color(0.34f, 0.40f, 0.20f), 0.1f, 0.2f, false, 0f);   // ROCKS1: dark damp olive over the stone grain, not lime
            mossMat.SetTexture("_BumpMap", RockPhoto("N")); mossMat.SetFloat("_BumpScale", 1.0f); mossMat.SetFloat("_Relief", 0.3f); mossMat.SetFloat("_Gloss", 0f);
            var mossRockRoles = new Dictionary<string, Material> { { "Rock", rockMat }, { "Moss", mossMat } };
            var logRoles = new Dictionary<string, Material> { { "Bark", woodMat }, { "Wood", AmazonVegetationMeshes.VegMaterial("Veg_LogWood", atlas, new Color(0.55f, 0.45f, 0.32f), 0.1f, 0.25f, false, 0f) }, { "WoodDark", woodMat }, { "Moss", mossMat } };
            foreach (var (mn, msz, mw) in new[] { ("MossRock_01", 1.8f, false), ("MossRock_02", 2.4f, true), ("MossRock_03", 2.1f, false), ("MossRock_04", 3.2f, true), ("MossRock_05", 1.4f, false), ("MossRock_06", 2.3f, false) })
                AddPrefab(ctx, mn, OwnAssets.PathFor("Own_Env_" + mn), msz, mw, rockMat, 300f, 80f, true, mossRockRoles);
            foreach (string n in new[] { "Log_01", "Log_02" })
                AddPrefab(ctx, n, OwnAssets.PathFor("Own_Env_" + n), 0.8f, false, woodMat, 160f, 30f, false, logRoles);
            foreach (string n in new[] { "Stump_01", "Stump_02" })
                AddPrefab(ctx, n, OwnAssets.PathFor("Own_Env_" + n), 0.9f, false, woodMat, 140f, 25f, false);
            foreach (string n in new[] { "Mushroom_01", "Mushroom_02" })
                AddPrefab(ctx, n, OwnAssets.PathFor("Own_Env_" + n), 0.35f, false, woodMat, 60f, 0f, false);

            // Ground cover (Blender): per-role materials so leaves, stems, flower heads and pebbles each get their own tint. Tiny, instanced, short draw distance, no shadows.
            Material gcLeaf = AmazonVegetationMeshes.VegMaterial("Veg_GcLeaf", atlas, new Color(0.20f, 0.30f, 0.13f), 0.55f, 0.3f, true, 0f);
            gcLeaf.SetFloat("_Trans", 0.45f); gcLeaf.SetFloat("_Rim", 0.15f);
            Material gcGrass = AmazonVegetationMeshes.VegMaterial("Veg_GcGrass", atlas, new Color(0.42f, 0.46f, 0.22f), 0.9f, 0.3f, true, 0f);
            gcGrass.SetFloat("_Trans", 0.3f); gcGrass.SetFloat("_Rim", 0.2f);
            Material gcFlower = AmazonVegetationMeshes.VegMaterial("Veg_GcFlower", atlas, new Color(1.0f, 0.5f, 0.32f), 1.0f, 0.3f, true, 0f);
            gcFlower.SetFloat("_Trans", 0.5f);
            var gcRoles = new Dictionary<string, Material> { { "Leaf", gcLeaf }, { "Grass", gcGrass }, { "Flower", gcFlower }, { "Moss", gcLeaf }, { "Bark", woodMat }, { "Rock", rockMat } };
            // Scanned-leaf understorey (Tools/blender/props_ground2.py): fern_02 fronds + anthurium leaves (CC0 Poly Haven) as alpha-cut cards on real stems, procedural grass-blade tuft texture.
            Texture2D gcFernTex = BranchTex("Assets/_Project/Art/Own/GroundCover/Tex_GcFern.png", true), gcLeafTex = BranchTex("Assets/_Project/Art/Own/GroundCover/Tex_GcLeaf.png", true), gcBladeTex = BranchTex("Assets/_Project/Art/Own/GroundCover/Tex_GcGrass.png", true);
            if (gcFernTex != null && gcLeafTex != null && gcBladeTex != null)
            {
                Material gcFrond = AmazonVegetationMeshes.VegMaterial("Veg_GcFrond", gcFernTex, new Color(1.15f, 1.25f, 0.78f), 0.45f, 0.4f, true, 0.5f);
                gcFrond.SetFloat("_Trans", 0.8f); gcFrond.SetFloat("_Rim", 0.1f);
                Material gcFoliage = AmazonVegetationMeshes.VegMaterial("Veg_GcFoliage", gcLeafTex, new Color(1.10f, 1.25f, 0.78f), 0.4f, 0.4f, true, 0.5f);
                gcFoliage.SetFloat("_Trans", 0.7f); gcFoliage.SetFloat("_Rim", 0.1f);
                Material gcBlade = AmazonVegetationMeshes.VegMaterial("Veg_GcBlade", gcBladeTex, new Color(1.20f, 1.20f, 0.85f), 0.6f, 0.4f, true, 0.5f);
                gcBlade.SetFloat("_Trans", 0.9f); gcBlade.SetFloat("_Rim", 0.15f);
                gcRoles["Frond"] = gcFrond; gcRoles["Foliage"] = gcFoliage; gcRoles["GrassCard"] = gcBlade;
                gcRoles["Bark"] = woodMat;
            }
            // RIVERFIX: Grass_Tall_* are alpha-cut blade CARDS (Tools/blender/props_ground2.py, role GrassCard). They were registered with the flat grassMat only, so every card drew as an opaque pale-lime PLATE
            // (the "lime blocks" on the river bank and all over the level); they now get the blade-texture material like GcGrass / GcTall.
            foreach (string n in new[] { "Grass_Tall_01", "Grass_Tall_02", "Grass_Tall_03" })
                AddPrefab(ctx, n, OwnAssets.PathFor("Own_Env_" + n), 1.6f, false, grassMat, 130f, 0f, false, gcRoles);
            foreach (string n in new[] { "Grass_01", "Grass_02" }) AddPrefab(ctx, "GcGrass", OwnAssets.PathFor("Own_Env_" + n), 0.42f, false, gcGrass, 70f, 0f, false, gcRoles);
            foreach (string n in new[] { "Grass_Tall_01", "Grass_Tall_02" }) AddPrefab(ctx, "GcTall", OwnAssets.PathFor("Own_Env_" + n), 1.1f, false, gcGrass, 90f, 0f, false, gcRoles);
            Material gcFlowerB = AmazonVegetationMeshes.VegMaterial("Veg_GcFlowerB", atlas, new Color(0.78f, 0.38f, 0.95f), 1.0f, 0.3f, true, 0f);
            gcFlowerB.SetFloat("_Trans", 0.5f);
            var gcRolesB = new Dictionary<string, Material>(gcRoles); gcRolesB["Flower"] = gcFlowerB;
            AddPrefab(ctx, "GcFlower", OwnAssets.PathFor("Own_Env_Flowers_01"), 0.36f, false, gcLeaf, 55f, 0f, false, gcRoles);
            AddPrefab(ctx, "GcFlower", OwnAssets.PathFor("Own_Env_Flowers_02"), 0.36f, false, gcLeaf, 55f, 0f, false, gcRolesB);
            foreach (string n in new[] { "Fern_Broad_01", "Fern_Broad_02" }) AddPrefab(ctx, "GcFern", OwnAssets.PathFor("Own_Env_" + n), 0.8f, false, gcLeaf, 90f, 0f, false, gcRoles);
                        // RIVERFIX: the understorey paddle leaves (heliconia, rosette, cane...) are broad flat blades: with the translucent gcLeaf (_Trans 0.45, bright rim) the sun-side ones glow pale LIME and read as green blocks. Darker, opaque, matt variant for them.
            Material gcPaddle = AmazonVegetationMeshes.VegMaterial("Veg_GcPaddle", atlas, new Color(0.13f, 0.21f, 0.08f), 0.4f, 0.25f, true, 0f);
            gcPaddle.SetFloat("_Trans", 0.08f); gcPaddle.SetFloat("_Rim", 0.03f);
            var gcRolesPaddle = new Dictionary<string, Material>(gcRoles) { ["Leaf"] = gcPaddle };
            foreach (string n in new[] { "Heliconia_01", "Heliconia_02", "PalmSapling_01", "Rosette_01", "CaneShrub_01", "FernArch_01", "Bush_Part_02" }) AddPrefab(ctx, "GcBush", OwnAssets.PathFor("Own_Env_" + n), 0.8f, false, gcPaddle, 110f, 20f, false, gcRolesPaddle);
            foreach (string n in new[] { "Bush_Large_01", "Bush_Large_02" }) AddPrefab(ctx, "GcBig", OwnAssets.PathFor("Own_Env_" + n), 1.9f, false, gcPaddle, 150f, 30f, false, gcRolesPaddle);
            AddPrefab(ctx, "GcReed", OwnAssets.PathFor("Own_Env_Reeds_01"), 1.5f, false, gcGrass, 110f, 0f, false, gcRoles);
            AddPrefab(ctx, "GcPebble", OwnAssets.PathFor("Own_Env_Pebbles_01"), 0.14f, false, rockMat, 45f, 0f, false, gcRoles);

            // River/creek edge props (Blender family Riverbank): cattails, lily pads, driftwood, half-sunk logs, leaning bank trees with vines, arching roots. Visual only (no colliders).
            Material driftMat = AmazonVegetationMeshes.VegMaterial("Veg_Driftwood", atlas, new Color(0.46f, 0.40f, 0.31f), 0.15f, 0.25f, false, 0f);
            Material bMoss = AmazonVegetationMeshes.VegMaterial("Veg_LogMoss", AmazonVegetationMeshes.LeafMassTexture(), new Color(0.30f, 0.36f, 0.20f), 0.3f, 0.2f, true, 0f);   // RIVERFIX: the lime patches on the shore logs
            bMoss.SetFloat("_Trans", 0.0f); bMoss.SetFloat("_Rim", 0.0f); bMoss.SetFloat("_GradHeight", 0f);
            // RIVERFIX: shore logs (Tools/blender/props_sunklog.py) carry real bark UVs + the end-grain cut texture instead of the flat colour atlas
            Material shoreBark = AmazonVegetationMeshes.VegMaterial("Veg_ShoreBark", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Camps/Textures/bark_brown_01_diff.jpg"), new Color(0.78f, 0.72f, 0.64f), 0.12f, 0.2f, false, 0f);
            Material shoreEnd = AmazonVegetationMeshes.VegMaterial("Veg_ShoreEnd", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Own/Hazard/Textures/EndGrain_D.png"), new Color(0.92f, 0.9f, 0.86f), 0.05f, 0.2f, false, 0f);
            var rbRoles = new Dictionary<string, Material>(gcRoles); rbRoles["Bark"] = woodMat; rbRoles["Wood"] = driftMat; rbRoles["Moss"] = bMoss; rbRoles["LogBark"] = shoreBark; rbRoles["WoodDark"] = shoreBark; rbRoles["EndGrain"] = shoreEnd;
            AddPrefab(ctx, "RbCattail1", OwnAssets.PathFor("Own_Env_Cattail_01"), 1.9f, false, gcGrass, 120f, 0f, false, rbRoles);
            AddPrefab(ctx, "RbCattail2", OwnAssets.PathFor("Own_Env_Cattail_02"), 1.9f, false, gcGrass, 120f, 0f, false, rbRoles);
            AddPrefab(ctx, "RbPad1", OwnAssets.PathFor("Own_Env_LilyPads_01"), 2.2f, true, gcLeaf, 150f, 0f, false, rbRoles);
            AddPrefab(ctx, "RbPad2", OwnAssets.PathFor("Own_Env_LilyPads_02"), 1.8f, true, gcLeaf, 150f, 0f, false, rbRoles);
            AddPrefab(ctx, "RbDrift1", OwnAssets.PathFor("Own_Env_Driftwood_01"), 2.4f, true, driftMat, 150f, 25f, false, rbRoles);
            AddPrefab(ctx, "RbDrift2", OwnAssets.PathFor("Own_Env_Driftwood_02"), 2.3f, true, driftMat, 150f, 25f, false, rbRoles);
            AddPrefab(ctx, "RbSunk1", OwnAssets.PathFor("Own_Env_SunkLog_01"), 3.8f, true, woodMat, 170f, 30f, false, rbRoles);
            AddPrefab(ctx, "RbSunk2", OwnAssets.PathFor("Own_Env_SunkLog_02"), 2.8f, true, woodMat, 170f, 30f, false, rbRoles);
            AddPrefab(ctx, "RbRoots1", OwnAssets.PathFor("Own_Env_BankRoots_01"), 2.2f, true, woodMat, 170f, 30f, false, rbRoles);
            AddPrefab(ctx, "RbLean1", OwnAssets.PathFor("Own_Env_BankLean_01"), 3.0f, false, bLeaf, 260f, 60f, false, rbRoles, true);
            AddPrefab(ctx, "RbLean2", OwnAssets.PathFor("Own_Env_BankLean_02"), 2.45f, false, bLeaf, 260f, 60f, false, rbRoles, true);

            // Track-verge props (Blender family Verge): fallen mossy logs with root plates / bracket fungi / bromeliads, vine-draped snags (hanging vines), termite mounds, ground bromeliads. No colliders; kept off the driving line.
            Material fungusMat = AmazonVegetationMeshes.VegMaterial("Veg_Fungus", atlas, new Color(0.80f, 0.70f, 0.52f), 0.1f, 0.25f, false, 0f);
            Material clayMat = AmazonVegetationMeshes.VegMaterial("Veg_Clay", UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Terrain/Textures/DT_cracked_red_ground_D.jpg"), new Color(0.52f, 0.41f, 0.33f), 0.12f, 0.25f, false, 0f);   // lod1: desaturated earthy clay (was a saturated orange wedge). ROCKS1: baked-clay photo on the Blender termite mound (was a flat tan tint)
            clayMat.SetTexture("_BumpMap", UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Terrain/Textures/DT_cracked_red_ground_N.jpg")); clayMat.SetFloat("_BumpScale", 1.0f); clayMat.SetFloat("_Relief", 0.3f); clayMat.SetFloat("_Gloss", 0f);
            var vgRoles = new Dictionary<string, Material>(gcRoles); vgRoles["Bark"] = bBark; vgRoles["Moss"] = bLeaf; vgRoles["Fungus"] = fungusMat; vgRoles["Clay"] = clayMat;
            AddPrefab(ctx, "VgLog1", OwnAssets.PathFor("Own_Env_FallenLog_01"), 5.6f, true, bBark, 200f, 40f, false, vgRoles);
            AddPrefab(ctx, "VgLog2", OwnAssets.PathFor("Own_Env_FallenLog_02"), 4.2f, true, bBark, 200f, 40f, false, vgRoles);
            AddPrefab(ctx, "VgSnag1", OwnAssets.PathFor("Own_Env_Snag_01"), 5.2f, false, woodMat, 260f, 50f, false, vgRoles, true);
            AddPrefab(ctx, "VgSnag2", OwnAssets.PathFor("Own_Env_Snag_02"), 4.3f, false, woodMat, 260f, 50f, false, vgRoles, true);
            AddPrefab(ctx, "VgTermite", OwnAssets.PathFor("Own_Env_Termite_01"), 1.4f, false, clayMat, 200f, 40f, false, vgRoles);
            AddPrefab(ctx, "VgBrom1", OwnAssets.PathFor("Own_Env_Bromeliad_01"), 0.75f, true, gcLeaf, 110f, 0f, false, vgRoles);
            AddPrefab(ctx, "VgBrom2", OwnAssets.PathFor("Own_Env_Bromeliad_02"), 0.55f, true, gcLeaf, 110f, 0f, false, vgRoles);

            // Poly Haven CC0 scans (textured leaf cards), copied in from Assets/_RawDownloads when fetched.
            AddPolyHaven(ctx, "fern_02", "PHFern", 2.0f, true, 120f);
            AddPolyHaven(ctx, "anthurium_botany_01", "PHAnthurium", 1.2f, false, 60f);
            AddHeroTree(ctx, "pachira_aquatica_01", "HeroPachira", 13f, 0.32f, 4.5f);
        }

        /// <summary>
        /// Real scanned tree (Poly Haven, CC0) for the verge within ~40 m of the track: bark + alpha-cut leaf material per submesh,
        /// drawn with the same instancer/LOD distances (shadows near only). Skipped when the model was not fetched.
        /// </summary>
        private const float HeroLeafScale = 0.42f;

        private static void AddHeroTree(Context ctx, string id, string species, float height, float colRadius, float colHeight)
        {
            string dest = AmazonVegetationMeshes.Dir + "/PolyHaven/" + id + ".fbx";
            string src = "Assets/_RawDownloads/polyhaven/" + id + "/" + id + "_1k.fbx";
            if (!File.Exists(dest))
            {
                if (!File.Exists(src)) return;
                File.Copy(src, dest);
                AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceUpdate);
            }

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(dest);
            Texture2D leaf = AmazonVegetationMeshes.CutoutFromPolyHaven(id, "leaves_diff_1k.png", "leaves_alpha_1k.png", "Tex_PH_" + id + "_leaves");
            Texture2D bark = AmazonVegetationMeshes.OpaqueFromPolyHaven(id, "bark_diff_1k.png", "Tex_PH_" + id + "_bark");
            if (asset == null || leaf == null || bark == null) return;
            Material leafMat = AmazonVegetationMeshes.VegMaterial("Veg_Tree_PH_" + id + "_Leaf", leaf, new Color(0.60f, 0.70f, 0.55f), 0.7f, 0.4f);
            Material barkMat = AmazonVegetationMeshes.VegMaterial("Veg_Tree_PH_" + id + "_Bark", bark, new Color(0.8f, 0.78f, 0.72f), 0.2f, 0.3f, false, 0f);
            barkMat.SetFloat("_WindAmp", 0f);
            // The scan holds 4 individual trees (a..d) 2 m apart, each a bark mesh + a leaf mesh: one species per tree, each standing on its own origin.
            var variants = new SortedDictionary<char, List<(Mesh mesh, Matrix4x4 local, Material[] mats)>>();
            Matrix4x4 rootInv = asset.transform.worldToLocalMatrix;
            foreach (MeshRenderer mr in asset.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                string n = mf.sharedMesh.name;
                char v = n[n.Length - 1];
                bool isBark = n.Contains("bark");
                if (!variants.TryGetValue(v, out var list)) variants[v] = list = new List<(Mesh, Matrix4x4, Material[])>();
                list.Add((mf.sharedMesh, rootInv * mf.transform.localToWorldMatrix, new[] { isBark ? barkMat : leafMat }));
            }

            int idx = 0;
            foreach (var kv in variants)
            {
                Bounds all = default;
                bool any = false;
                foreach (var (mesh, local, _) in kv.Value)
                {
                    Bounds mb = mesh.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        Vector3 p = local.MultiplyPoint3x4(corner);
                        if (!any) { all = new Bounds(p, Vector3.zero); any = true; }
                        else all.Encapsulate(p);
                    }
                }

                if (!any) continue;
                float fit = height / Mathf.Max(all.size.y, 1e-4f);
                string sp = species + idx++;
                Debug.Log($"[VEG] hero {sp}: size {all.size} fit {fit:F2} tris {kv.Value.Sum(t => t.mesh.triangles.Length / 3)}");
                Matrix4x4 fitM = Matrix4x4.TRS(new Vector3(-all.center.x * fit, -all.min.y * fit, -all.center.z * fit), Quaternion.identity, Vector3.one * fit);
                foreach (var (mesh, local, mats) in kv.Value)
                {
                    Mesh use = mesh;
                    if (mats[0] == leafMat && HeroLeafScale < 0.999f)
                    {
                        // The scan is a 2 m plant fitted to a 13 m tree: its leaves are 6x too big. Shrink each leaf toward the trunk side.
                        Vector3 axis = local.inverse.MultiplyPoint3x4(new Vector3(all.center.x, 0f, all.center.z));
                        use = AmazonVegetationMeshes.ShrinkLeaves(mesh, "Veg_Hero_" + sp + "_leaf", HeroLeafScale, axis);
                    }

                    Add(ctx, sp, use, mats, fitM * local, 110f, 35f);
                }
                ctx.Species[sp].ColRadius = colRadius;
                ctx.Species[sp].ColHeight = colHeight;
            }
        }

        /// <summary>Mutable mirror of the tree spec so the species table above stays one line per tree.</summary>
        private readonly struct AmazonVegetationMeshesSpec
        {
            public readonly float TrunkHeight, BaseRadius, TopRadius, Lean, Buttress, CardHalf;
            public readonly Vector3 Centre, Radii;
            public readonly int Clusters, Cards;

            public AmazonVegetationMeshesSpec(float trunkHeight, float baseRadius, float topRadius, float lean, float buttress, Vector3 centre, Vector3 radii, int clusters, int cards, float cardHalf)
            {
                TrunkHeight = trunkHeight; BaseRadius = baseRadius; TopRadius = topRadius; Lean = lean; Buttress = buttress; Centre = centre; Radii = radii; Clusters = clusters; Cards = cards; CardHalf = cardHalf;
            }

            public AmazonVegetationMeshes.TreeSpec ToSpec() => new AmazonVegetationMeshes.TreeSpec
            {
                TrunkHeight = TrunkHeight, BaseRadius = BaseRadius, TopRadius = TopRadius, Lean = Lean, Buttress = Buttress,
                CrownCentre = Centre, CrownRadii = Radii, Clusters = Clusters, CardsPerCluster = Cards, CardHalf = CardHalf, Limbs = TrunkHeight > 3f,
            };
        }

        private static void AddPolyHaven(Context ctx, string id, string species, float size, bool byWidth, float maxDist)
        {
            string dest = AmazonVegetationMeshes.Dir + "/PolyHaven/" + id + ".fbx";
            string src = "Assets/_RawDownloads/polyhaven/" + id + "/" + id + "_1k.fbx";
            if (!File.Exists(dest))
            {
                if (!File.Exists(src)) return;
                File.Copy(src, dest);
                AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceUpdate);
            }

            Texture2D tex = AmazonVegetationMeshes.CutoutFromPolyHaven(id);
            if (tex == null) return;
            Material mat = AmazonVegetationMeshes.VegMaterial("Veg_PH_" + id, tex, new Color(0.7f, 0.78f, 0.62f), 0.7f, 0.35f);
            AddPrefab(ctx, species, dest, size, byWidth, mat, maxDist, 20f, false);
        }

        /// <summary>Leaf/bark texture for the branching trees: leaf gets alpha-cut mips with coverage preserved (no shimmer as the crown LODs out).</summary>
        private static Texture2D BranchTex(string path, bool alpha)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            if (imp.alphaIsTransparency != alpha || imp.mipMapsPreserveCoverage != alpha || !imp.mipmapEnabled)
            {
                imp.sRGBTexture = true; imp.alphaIsTransparency = alpha; imp.mipmapEnabled = true; imp.mipMapsPreserveCoverage = alpha; imp.alphaTestReferenceValue = 0.5f;
                imp.wrapMode = TextureWrapMode.Repeat; imp.anisoLevel = 8; imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Registers every mesh in a prefab/model as prototypes of one species, fitted to <paramref name="size"/> (height or width) and standing on y=0.</summary>
        private static Texture2D RockPhoto(string kind) => UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Terrain/Textures/PBR_aerial_rocks_02_" + kind + ".jpg");

        private static void AddPrefab(Context ctx, string species, string path, float size, bool byWidth, Material material, float maxDist, float shadowDist, bool boulder, Dictionary<string, Material> byRole = null, bool keepXZ = false)
        {
            if (string.IsNullOrEmpty(path)) return;   // no model of that name (never built, or not yet rebuilt in Blender)
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) return;
            var parts = new List<(Mesh mesh, Matrix4x4 local, string[] roles)>();
            Mesh[] blenderLods = null;   // hand-authored LOD1..3 (Tools/blender/lod_chain.py) of a single-mesh model; null -> MeshSimplify chain
            Matrix4x4 rootInv = asset.transform.worldToLocalMatrix;
            Bounds all = default;
            bool any = false;
            foreach (MeshFilter mf in asset.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 local = rootInv * mf.transform.localToWorldMatrix;
                Mesh src = mf.sharedMesh;
                if (src.colors.Length == 0)
                {
                    // Our Blender meshes carry no vertex colours, but VegLit reads them (r = ambient occlusion, g = hue bias, b = moss amount): a missing channel read as full moss and turned
                    // logs lime. Give them neutral values: full AO, no hue bias, no moss.
                    src = Object.Instantiate(src);
                    src.name = mf.sharedMesh.name;
                    var neutral = new Color[src.vertexCount];
                    for (int v = 0; v < neutral.Length; v++) neutral[v] = new Color(1f, 0.5f, 0f, 1f);
                    src.colors = neutral;
                }
                var mr = mf.GetComponent<MeshRenderer>();
                var roleNames = new string[src.subMeshCount];
                for (int ri = 0; ri < roleNames.Length; ri++) roleNames[ri] = mr != null && ri < mr.sharedMaterials.Length && mr.sharedMaterials[ri] != null ? mr.sharedMaterials[ri].name : "";
                if (byRole != null && byRole.ContainsKey("Leaf")) src = SoftenCrownNormals(src, roleNames);
                parts.Add((src, local, roleNames));
                if (parts.Count == 1) blenderLods = LoadBlenderLods(path, mf.sharedMesh, roleNames, byRole != null && byRole.ContainsKey("Leaf"));
                Bounds mb = mf.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    Vector3 p = local.MultiplyPoint3x4(corner);
                    if (!any) { all = new Bounds(p, Vector3.zero); any = true; }
                    else all.Encapsulate(p);
                }
            }

            if (!any) return;
            float extent = byWidth ? Mathf.Max(all.size.x, all.size.z) : all.size.y;
            float fit = size / Mathf.Max(extent, 1e-4f);
            Matrix4x4 fitM = Matrix4x4.TRS(new Vector3(keepXZ ? 0f : -all.center.x * fit, -all.min.y * fit, keepXZ ? 0f : -all.center.z * fit), Quaternion.identity, Vector3.one * fit);
            foreach (var (mesh, local, roles) in parts)
            {
                var mats = new Material[mesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = byRole != null && byRole.TryGetValue(roles[i], out Material rm) ? rm : material;
                Add(ctx, species, mesh, mats, fitM * local, maxDist, shadowDist, parts.Count == 1 ? blenderLods : null);
            }

            if (boulder) ctx.Species[species].ColRadius = Mathf.Max(all.size.x, all.size.z) * 0.5f * fit * 0.8f;
        }

        /// <summary>Foliage best practice: a crown is lit as a soft volume, not as its faceted hull. Leaf vertices get normals pointing away from the crown centre (blended with up), so the hard low-poly facets vanish.</summary>
        private static Mesh SoftenCrownNormals(Mesh src, string[] roleNames)
        {
            var verts = src.vertices; var nrm = src.normals;
            if (nrm.Length != verts.Length) return src;
            var leaf = new bool[verts.Length]; Vector3 c = Vector3.zero; int n = 0;
            for (int m = 0; m < src.subMeshCount; m++)
            {
                if (!(roleNames[m] == "Leaf" || roleNames[m] == "Moss" || roleNames[m].Contains("Leaf"))) continue;
                foreach (int i in src.GetIndices(m)) { if (!leaf[i]) { leaf[i] = true; c += verts[i]; n++; } }
            }
            if (n == 0) return src;
            c /= n;
            Mesh o = Object.Instantiate(src); o.name = src.name;
            for (int i = 0; i < verts.Length; i++)
            {
                if (!leaf[i]) continue;
                Vector3 r = verts[i] - c; r.y *= 0.55f;
                Vector3 soft = (r.normalized * 0.8f + Vector3.up * 0.35f).normalized;
                nrm[i] = Vector3.Slerp(nrm[i], soft, 0.85f).normalized;
            }
            o.normals = nrm;
            return o;
        }

        /// <summary>Hand-authored LOD chain from Blender (<c>Name_LOD1..3.fbx</c> next to the model, Tools/blender/lod_chain.py): LOD1 ~40 %, LOD2 ~15 %, LOD3 far impostor (trunk + big sprig cards), all with the SAME slot order,
        /// UVs and vertex colours as LOD0, so the role materials and the object-space fit are shared. Returns null (-> MeshSimplify fallback) unless all three exist and match LOD0 (submesh count, bounds).</summary>
        private static Mesh[] LoadBlenderLods(string path, Mesh lod0, string[] roleNames, bool soften)
        {
            const int Levels = 3;
            if (System.Environment.GetEnvironmentVariable("FC_NO_BLENDER_LOD") == "1") return null;   // A/B against the MeshSimplify chain
            if (System.Environment.GetEnvironmentVariable("FC_NO_NEWLOD") == "1" && !path.Contains("_Br")) return null;   // A/B: only the 7 Br* trees keep their Blender LODs (before/after stills of the rest)
            var res = new Mesh[Levels];
            string stem = path.Substring(0, path.Length - System.IO.Path.GetExtension(path).Length);
            for (int i = 0; i < Levels; i++)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(stem + "_LOD" + (i + 1) + ".fbx");
                if (go == null) return null;
                Mesh m = null;
                foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && f.sharedMesh.vertexCount > 0) { m = f.sharedMesh; break; }
                if (m == null || m.subMeshCount != lod0.subMeshCount) return null;
                Vector3 d = m.bounds.center - lod0.bounds.center;
                if (d.magnitude > lod0.bounds.size.magnitude * 0.12f || m.bounds.size.magnitude > lod0.bounds.size.magnitude * 1.2f || m.bounds.size.magnitude < lod0.bounds.size.magnitude * 0.8f)
                {
                    UnityEngine.Debug.LogWarning($"[LOD] {path}: Blender LOD{i + 1} bounds {m.bounds} do not match LOD0 {lod0.bounds}; using MeshSimplify");
                    return null;
                }
                Mesh c = Object.Instantiate(m); c.name = lod0.name + "_LOD" + (i + 1);
                if (c.colors.Length == 0)
                {
                    var neutral = new Color[c.vertexCount];
                    for (int v = 0; v < neutral.Length; v++) neutral[v] = new Color(1f, 0.5f, 0f, 1f);
                    c.colors = neutral;
                }
                if (soften) c = SoftenCrownNormals(c, roleNames);
                res[i] = c;
            }
            int t0 = 0; for (int m = 0; m < lod0.subMeshCount; m++) t0 += (int)(lod0.GetIndexCount(m) / 3);
            UnityEngine.Debug.Log($"[LOD] {lod0.name}: {t0} -> Blender " + string.Join("/", System.Array.ConvertAll(res, l => { int t = 0; for (int m = 0; m < l.subMeshCount; m++) t += (int)(l.GetIndexCount(m) / 3); return t; })));
            return res;
        }

        private static Mesh[] BakeLods(Mesh mesh)
        {
            var list = new List<Mesh>();
            int tris = 0;
            for (int m = 0; m < mesh.subMeshCount; m++) tris += (int)(mesh.GetIndexCount(m) / 3);
            foreach (float keep in FragileCargo.Game.VegInstancer.LodKeep)
            {
                Mesh l = FragileCargo.Game.MeshSimplify.Build(mesh, keep, keepTrunk: true);   // collapsed trunks left crowns floating
                if (l == null) break;
                list.Add(l);
            }

            UnityEngine.Debug.Log($"[LOD] {mesh.name}: {tris} -> " + string.Join("/", list.ConvertAll(l => { int t = 0; for (int m = 0; m < l.subMeshCount; m++) t += (int)(l.GetIndexCount(m) / 3); return t; })));
            return list.Count > 0 ? list.ToArray() : null;
        }

        /// <summary>Perf pass 2: every instance draws ALL meshes of its species (6 anthurium + 4 fern scans = 40-60k tris per plant). Keep a few parts per species and cap LOD0 per part.</summary>
        private const int PhAnthuriumParts = 3, PhFernParts = 2, PhPartTris = 700;

        private static void Add(Context ctx, string species, Mesh mesh, Material[] mats, Matrix4x4 local, float maxDist, float shadowDist, Mesh[] lods = null)
        {
            bool phA = species == "PHAnthurium", phF = species == "PHFern";
            if (phA || phF)
            {
                if (ctx.Species.TryGetValue(species, out Species have) && have.Protos.Count >= (phA ? PhAnthuriumParts : PhFernParts)) return;
                int t = 0;
                for (int m = 0; m < mesh.subMeshCount; m++) t += (int)(mesh.GetIndexCount(m) / 3);
                Mesh capped = t > PhPartTris ? FragileCargo.Game.MeshSimplify.Build(mesh, PhPartTris / (float)t, 100) : null;
                if (capped != null) { capped.name = mesh.name + "_cap"; mesh = capped; }
            }

            ctx.Protos.Add(new VegInstancer.Proto { Name = species + ":" + mesh.name, Mesh = mesh, Materials = mats, Local = local, MaxDistance = maxDist, ShadowDistance = shadowDist, Lods = lods ?? BakeLods(mesh) });
            if (!ctx.Species.TryGetValue(species, out Species s)) ctx.Species[species] = s = new Species { Name = species };
            s.Protos.Add(ctx.Protos.Count - 1);
        }

        /// <summary>Visible base radius per species at scale 1 (ring the ground is sampled on): trunks/boulders use their collider, plants a small footprint.</summary>
        private static float FootRadius(Species s)
        {
            if (s.ColRadius > 0.01f) return s.ColRadius;
            string n = s.Name;
            return n.StartsWith("Grass") || n == "GcGrass" || n == "GcFlower" || n == "GcPebble" ? 0.2f : n == "GcTall" || n == "GcReed" ? 0.3f : n.StartsWith("Log") ? 0.35f : n.StartsWith("Stump") ? 0.45f : n.StartsWith("Mushroom") ? 0.15f : 0.4f;
        }

        /// <summary>FC_CLIP_LEGACY=1 rebuilds with the old 4 m-grid placement and no snapping, to reproduce the "before" screenshots/audit.</summary>
        /// <summary>Overhead leaf sheets have no trunk: they read as floating canopy (owner complaint 2026-12-13). Off; real tree crowns shade the track. FC_CEIL=1 re-enables.</summary>
        internal static readonly bool CeilingSheets = System.Environment.GetEnvironmentVariable("FC_CEIL") == "1";

        internal static readonly bool LegacyPlacement = System.Environment.GetEnvironmentVariable("FC_CLIP_LEGACY") == "1";

        private static float GroundY(Context ctx, float x, float z) =>
            ctx.Ground != null ? ctx.Ground.SampleHeight(new Vector3(x, 0f, z)) + ctx.Ground.transform.position.y : AmazonHeight.Height(x, z);

        /// <summary>Buckets every built, solid-looking renderer (not terrain/water/decals/huge merged meshes) into a 4 m grid so <see cref="Place"/> can keep plants out of ramps, decks and walls (a fern poked through the logjam pit edge).</summary>
        private static void IndexStructures(Context ctx, Transform root)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) || !r.enabled) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("water") || n.Contains("terrain") || n.Contains("ground") || n.Contains("road") || n.Contains("ring") || n.Contains("beam") || n.Contains("decal") || n.Contains("mud") || n.Contains("canopy") || n.Contains("rope") || n.Contains("cable")) continue;
                Bounds b = r.bounds;
                if (b.size.x > 14f || b.size.z > 14f || b.size.y < 0.15f || b.size.x < 0.05f) continue;
                if (b.size.x * b.size.z > 40f && b.size.y < 0.4f) continue;   // flat sheets
                for (int gx = Mathf.FloorToInt(b.min.x / 4f); gx <= Mathf.FloorToInt(b.max.x / 4f); gx++)
                    for (int gz = Mathf.FloorToInt(b.min.z / 4f); gz <= Mathf.FloorToInt(b.max.z / 4f); gz++)
                    {
                        long k = ((long)gx << 32) ^ (uint)gz;
                        if (!ctx.Structs.TryGetValue(k, out var l)) ctx.Structs[k] = l = new List<Bounds>();
                        l.Add(b);
                    }
            }
        }

        private static bool InsideStructure(Context ctx, float x, float z, float margin, float groundY)
        {
            if (!ctx.Structs.TryGetValue(((long)Mathf.FloorToInt(x / 4f) << 32) ^ (uint)Mathf.FloorToInt(z / 4f), out var l)) return false;
            foreach (Bounds b in l)
                if (x > b.min.x - margin && x < b.max.x + margin && z > b.min.z - margin && z < b.max.z + margin && b.max.y > groundY + 0.15f && b.min.y < groundY + 2.5f) return true;
            return false;
        }

        private static bool Place(Context ctx, string species, float x, float z, float scale, float yaw, float sink, float dTrack)
        {
            if (!species.StartsWith("Ceil") && OnLandingDeck(x, z)) return false;
            if (!species.StartsWith("Ceil") && ctx.Structs.Count > 0 && InsideStructure(ctx, x, z, 0.35f + 0.25f * scale, GroundY(ctx, x, z))) { ctx.RejStruct++; return false; }
            if (!ctx.Species.TryGetValue(species, out Species s) || s.Protos.Count == 0) return false;
            float y;
            bool ceil = species.StartsWith("Ceil");
            if (LegacyPlacement) y = (dTrack < 30f ? AmazonHeight.Height(x, z) : ctx.F.Sample(x, z)) - sink;   // before/after comparison only (FC_CLIP_LEGACY=1)
            else if (ceil) y = AmazonHeight.Height(x, z) - sink;   // overhead sheets: height is relative to the track elevation, not the ground
            else
            {
                bool trunk = s.ColHeight > 0f, boulder = s.ColRadius > 0.01f && s.ColHeight <= 0f;
                float ring = Mathf.Min(FootRadius(s) * scale * (boulder ? 0.6f : 1f), 2.4f);
                // Keep clear of the carriageway and of each other: exact distance (grid is bilinear), solid trunks/boulders never interpenetrate.
                if (!species.StartsWith("Grass") && ctx.F.SampleDTrack(x, z) < AmazonLayout.TrackWidth * 0.5f + 0.4f + ring) { ctx.RejTrack++; return false; }
                float solidR = s.ColRadius > 0.01f ? s.ColRadius * scale : 0f;
                long gk = ((long)Mathf.FloorToInt(x / 6f) << 32) ^ (uint)Mathf.FloorToInt(z / 6f);
                if (solidR > 0.3f)
                {
                    for (int gx = -1; gx <= 1; gx++)
                        for (int gz = -1; gz <= 1; gz++)
                        {
                            long k2 = ((long)(Mathf.FloorToInt(x / 6f) + gx) << 32) ^ (uint)(Mathf.FloorToInt(z / 6f) + gz);
                            if (!ctx.Solids.TryGetValue(k2, out var near)) continue;
                            foreach (Vector3 o in near)
                            {
                                float dx = o.x - x, dz = o.y - z, rs = (o.z + solidR) * 0.8f;
                                if (dx * dx + dz * dz < rs * rs) { ctx.RejOverlap++; return false; }
                            }
                        }
                    if (!ctx.Solids.TryGetValue(gk, out var own)) ctx.Solids[gk] = own = new List<Vector3>();
                    own.Add(new Vector3(x, z, solidR));
                }

                // Stand on the lowest ground under the footprint (no daylight under the downhill side; the uphill side embeds naturally), then embed by type.
                float hmin = GroundY(ctx, x, z);
                for (int k = 0; k < 8; k++) hmin = Mathf.Min(hmin, GroundY(ctx, x + Mathf.Cos(k * 0.7854f) * ring, z + Mathf.Sin(k * 0.7854f) * ring));
                // Cliff faces smear leaf cards and submerged bushes render as black blobs: reject both (slope measured on the real ground over 1.5 m, the grid smooths cliffs).
                if (!boulder)
                {
                    float sx = GroundY(ctx, x + 0.75f, z) - GroundY(ctx, x - 0.75f, z), sz = GroundY(ctx, x, z + 0.75f) - GroundY(ctx, x, z - 0.75f);
                    if (Mathf.Sqrt(sx * sx + sz * sz) / 1.5f > 1f || ctx.F.Slope[ctx.F.Idx(x, z)] > 45f) { ctx.RejTrack++; return false; }   // tan 45 = 1
                    float wy = AmazonLayout.WaterY;   // creek crossings hold their own (higher) water level
                    for (int ci = 0; ci < AmazonLayout.Crossings.Length; ci++)
                    {
                        Vector2 cc = AmazonLayout.Crossings[ci].Center;
                        if ((cc.x - x) * (cc.x - x) + (cc.y - z) * (cc.y - z) < 45f * 45f) wy = Mathf.Max(wy, AmazonHeight.CrossingWaterY(ci));
                    }
                    if (hmin < wy) { ctx.RejTrack++; return false; }
                }
                if (trunk) sink = 0.1f;   // the slope term of the old formula is now handled by the ring minimum
                y = hmin - sink;
            }
            int cx = Mathf.Clamp((int)((x - AmazonLayout.MinX) / ChunkSize), 0, 1000), cz = Mathf.Clamp((int)((z - AmazonLayout.MinZ) / ChunkSize), 0, 1000);
            long key = ((long)cx << 20) | (long)cz;
            if (!ctx.Chunks.TryGetValue(key, out var batches)) ctx.Chunks[key] = batches = new Dictionary<int, List<VegInstancer.Instance>>();
            var inst = new VegInstancer.Instance { Position = new Vector3(x, y, z), Yaw = yaw, Scale = scale };
            foreach (int p in s.Protos)
            {
                if (!batches.TryGetValue(p, out var list)) batches[p] = list = new List<VegInstancer.Instance>();
                list.Add(inst);
            }

            ctx.Count++;
            ctx.Counts.TryGetValue(species.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_'), out int n);
            ctx.Counts[species.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_')] = n + 1;

            bool bigEnough = s.ColHeight > 0f || s.ColRadius * scale >= 0.7f; // trees always; only real boulders (not pebbles)
            if (s.ColRadius > 0.01f && dTrack < ColliderBand && bigEnough)
            {
                bool boulder = s.ColHeight <= 0f;
                // Trunks stand at the ground; boulders are sunk, so the sphere centre is lifted by the sink.
                ctx.ColPos.Add(new Vector3(x, y + (boulder ? 0f : sink), z));
                ctx.ColSize.Add(new Vector2(s.ColRadius * scale, boulder ? 0f : s.ColHeight * scale));
                if (boulder) ctx.Boulders++; else ctx.Trunks++;
            }

            return true;
        }

        // ---------------------------------------------------------------- scatter

        private static float Smooth01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Hard keep-out shared by everything: the harbour quay/basin region and the river band (reeds and bank plants are placed separately).</summary>
        /// <summary>The harbour pier / landing deck (RiverRideArt draws planks over flat ground): nothing grows through the boards.</summary>
        private static bool OnLandingDeck(float x, float z) =>
            Mathf.Abs(x - RiverRide.LandX) < RiverRide.PierHalfWidth + 1f && z > RiverRide.EdgeZ - 25f && z < RiverRide.PierNoseZ + 1f;

        private static bool Keepout(float x, float z)
        {
            if (x > -34f && x < 34f && z > -112f && z < -36f) return true;
            float sz = (z - AmazonHeight.RiverCenterAt(x)) * AmazonHeight.RiverCos(x);
            return Mathf.Abs(sz) < AmazonHeight.RiverHalfAt(x, sz) + 7f;
        }

        private static void Scatter(Context ctx, Field f)
        {
            var rng = new System.Random(20261212);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float R01() => (float)rng.NextDouble();
            string[] rocks = { "Rock_01", "Rock_02", "Rock_03", "Rock_04", "Rock_05", "Rock_06", "Rock_07", "MossRock_01", "MossRock_02", "MossRock_03", "MossRock_04", "MossRock_05", "MossRock_06", "MossRock_01", "MossRock_03", "MossRock_04", "MossRock_06" };   // moss/strata variants weighted up: they are the bank and bend boulders
            float minX = AmazonLayout.MinX + 6f, maxX = AmazonLayout.MaxX - 6f, minZ = AmazonLayout.MinZ + 6f, maxZ = AmazonLayout.MaxZ - 6f;
            float water = AmazonLayout.WaterY;

            // 1. Canopy: jittered grid across the whole map, density from terrain (valleys dense, ridges open, steep ground bare), edge ramp from the track, vistas.
            const float cell = 7.2f;
            for (float cz = minZ; cz < maxZ; cz += cell)
            {
                for (float cx = minX; cx < maxX; cx += cell)
                {
                    float x = cx + R(0f, cell), z = cz + R(0f, cell);
                    if (x > maxX || z > maxZ || Keepout(x, z)) continue;
                    int i = f.Idx(x, z);
                    float h = f.H[i], slope = f.Slope[i], dT = f.DTrack[i], curv = f.Curv[i];
                    if (h < water + 0.3f || f.DPad[i] < 8f || dT < 8.5f || slope > 40f) continue;

                    float p = 0.9f;
                    p *= Mathf.Lerp(0.05f, 1f, Smooth01((dT - 9f) / 26f));                              // thin verge along the track
                    float vista = Smooth01((f.TrackY[i] - h - 4f) / 9f) * (1f - Smooth01((dT - 35f) / 55f)); // ground well below the track, near it: keep the view open
                    p *= 1f - 0.94f * vista;
                    // Ridge edge: around the high ridge (controls 5-8) keep only a thin fringe of trees on the downhill side so the drop, the valley and the sky read.
                    float ridgeD = Mathf.Sqrt((x - 665f) * (x - 665f) + (z - 860f) * (z - 860f));
                    float ridgeW = 1f - Smooth01((ridgeD - 200f) / 100f);
                    float drop = Smooth01((f.TrackY[i] - h + 1f) / 5f);
                    p *= 1f - 0.9f * ridgeW * drop * (1f - Smooth01((dT - 60f) / 90f)); // far hillsides keep scattered canopy, not bare tan
                    if (slope > 24f) p *= Mathf.Lerp(1f, 0.4f, (slope - 24f) / 16f);
                    if (curv < -1.5f) p *= 1.25f; else if (curv > 3f) p *= 0.6f;
                    if (h > 70f) p *= 0.8f;
                    if (Mathf.PerlinNoise(x * 0.011f + 11f, z * 0.011f + 3f) > 0.78f) p *= 0.2f;       // natural glades
                    p *= Mathf.Lerp(FragileCargo.Core.Level.AmazonZones.At(x, z).Canopy, 0.85f, Smooth01((dT - 70f) / 60f));   // far hillsides: wooded whatever the zone, so no bare tan slopes in the backdrop
                    // Natural stands: two-octave noise makes dense groves, thin scatter and open glades instead of an even orchard grid.
                    float stand = Mathf.PerlinNoise(x * 0.035f + 210f, z * 0.035f + 90f) * 0.65f + Mathf.PerlinNoise(x * 0.11f + 15f, z * 0.11f + 44f) * 0.35f;
                    p *= Mathf.Lerp(0.1f, 1.8f, Smooth01((stand - 0.3f) / 0.34f));
                    if (R01() > p) continue;

                    bool wet = f.DWet[i] < 30f || h < 3f;
                    float sink = 0.12f + Mathf.Tan(slope * Mathf.Deg2Rad) * 0.7f;
                    float yaw = R(0f, 360f);
                    float r = R01();
                    if (curv > 3f && r < 0.45f) // rocky knoll: scrub and boulders, not canopy
                    {
                        if (R01() < 0.5f) Place(ctx, "Shrub" + rng.Next(3), x, z, R(1.0f, 1.8f), yaw, 0.05f, dT);
                        else Place(ctx, rocks[rng.Next(rocks.Length)], x, z, R(1.2f, 3.0f), yaw, 0.3f, dT);
                        continue;
                    }

                    if (wet)
                    {
                        if (r < 0.5f) Place(ctx, "Palm" + rng.Next(4), x, z, R(0.8f, 1.3f), yaw, sink, dT);
                        else if (r < 0.8f) Place(ctx, "Tree4", x, z, R(0.9f, 1.5f), yaw, sink, dT);
                        else Place(ctx, dT < 40f ? "Tree0" : "Tree2", x, z, R(0.8f, 1.35f), yaw, sink, dT);
                    }
                    else if (r < 0.07f) Place(ctx, "Palm" + rng.Next(4), x, z, R(0.8f, 1.25f), yaw, sink, dT);
                    else
                    {
                        float patch = Mathf.PerlinNoise(x * 0.025f + 70f, z * 0.025f + 20f); // forest stands: broad-crowned vs tall-narrow patches
                        float k = R01();
                        string tree = patch > 0.58f ? (k < 0.5f ? "Tree2" : k < 0.8f ? "Tree0" : "Tree4") : patch < 0.4f ? (k < 0.45f ? "Tree1" : k < 0.8f ? "Tree3" : "Tree0") : (k < 0.28f ? "Tree0" : k < 0.50f ? "Tree1" : k < 0.68f ? "Tree2" : k < 0.84f ? "Tree3" : "Tree4");
                        float sc = R(0.7f, 1.55f) * (dT < 26f ? 0.82f : 1f);
                        // Hero scanned trees within ~40 m of the track (hash, so the rng stream of the rest of the jungle is unchanged).
                        float hh = Mathf.Abs(Mathf.Sin(x * 12.9898f + z * 78.233f) * 43758.5453f) % 1f;
                        if (dT < 40f && hh < 0.65f && ctx.Species.ContainsKey("HeroPachira0")) { tree = "HeroPachira" + (int)(hh * 100f) % 4; sc = 0.75f + hh * 0.9f; }
                        if (Place(ctx, tree, x, z, sc, yaw, sink, dT) && R01() < 0.75f)
                        {
                            // Understorey crowds the trunk: shrubs, ferns and big-leaf plants within a few metres, so each tree has a living base.
                            int nu = 1 + rng.Next(3);
                            for (int u = 0; u < nu; u++)
                            {
                                float ua = R(0f, 6.2832f), ud = R(1.3f, 4.8f);
                                float ux = x + Mathf.Cos(ua) * ud, uz = z + Mathf.Sin(ua) * ud;
                                if (ux < minX || ux > maxX || uz < minZ || uz > maxZ || Keepout(ux, uz)) continue;
                                int ui = f.Idx(ux, uz);
                                if (f.H[ui] < water + 0.3f || f.DPad[ui] < 8f || f.DTrack[ui] < 8f || f.Slope[ui] > 38f) continue;
                                float uk = R01();
                                string us = uk < 0.34f ? "Shrub" + rng.Next(3) : uk < 0.6f ? "Fern" + rng.Next(2) : uk < 0.75f ? "PHFern" : uk < 0.9f ? "BigLeaf" + rng.Next(3) : "PHAnthurium";
                                Place(ctx, us, ux, uz, R(0.7f, 1.35f), R(0f, 360f), 0.04f, f.DTrack[ui]);
                            }
                        }
                    }
                }
            }

            // 2. Emergent giants: tall landmark trees. The first ones stand where the track sees them; the rest fill the far distance.
            var giants = new List<Vector2>();
            for (int tries = 0; tries < 12000 && giants.Count < 70; tries++)
            {
                float x = R(minX, maxX), z = R(minZ, maxZ);
                int i = f.Idx(x, z);
                float dT = f.DTrack[i];
                bool near = giants.Count < 42;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(665f, 860f)) < 190f && f.TrackY[i] - f.H[i] > 1.5f) continue;
                if (dT < 22f || dT > (near ? 120f : 600f) || Keepout(x, z) || f.H[i] < water + 1f || f.DPad[i] < 18f || f.Slope[i] > 28f || f.DWet[i] < 14f) continue;
                bool far = true;
                foreach (Vector2 g in giants) if ((g - new Vector2(x, z)).sqrMagnitude < 55f * 55f) { far = false; break; }
                if (!far) continue;
                giants.Add(new Vector2(x, z));
                Place(ctx, rng.Next(2) == 0 ? "Giant0" : "Giant1", x, z, R(0.9f, 1.25f), R(0f, 360f), 0.5f, dT);
            }

            // 2b. Overhead canopy ceiling: sheets of leaf clusters 13-21 m above the track through forest (skipping clearings, ridge views and gaps), so the track
            // runs under a broken leaf roof and the sun reaches it as dapples (the cards cast shadows). Alternating sides, random lateral offset.
            if (ctx.Species.ContainsKey("Ceil0"))
            {
                Vector2[] tr = AmazonLayout.Track;
                float carry = 0f; int side = 1, placed = 0, sBounds = 0, sPad = 0, sVista = 0, sGap = 0, sRnd = 0, tested = 0;
                for (int sIdx = 0; sIdx + 1 < tr.Length; sIdx++)
                {
                    Vector2 a = tr[sIdx], b2 = tr[sIdx + 1];
                    float segLen = Vector2.Distance(a, b2);
                    if (segLen < 0.01f) continue;
                    carry += segLen;
                    if (carry < 9.5f) continue;
                    carry = 0f;
                    Vector2 dir = (b2 - a) / segLen, nrm = new Vector2(-dir.y, dir.x);
                    Vector2 p = b2;
                    float lat = side * R(0f, 6.5f);
                    side = -side;
                    Vector2 q = p + nrm * lat;
                    tested++;
                    if (q.x < minX || q.x > maxX || q.y < minZ || q.y > maxZ || Keepout(q.x, q.y) || Keepout(p.x, p.y)) { sBounds++; continue; }
                    int ci = f.Idx(p.x, p.y);
                    float gh = AmazonHeight.Height(q.x, q.y);
                    float trackY = AmazonLayout.TrackElev[sIdx + 1];
                    if (f.DPad[ci] < 16f || f.H[ci] < water + 0.4f || f.DWet[ci] < 6f) { sPad++; continue; }
                    float vista = Smooth01((f.TrackY[ci] - f.H[ci] - 4f) / 9f);
                    float rd = Mathf.Sqrt((p.x - 665f) * (p.x - 665f) + (p.y - 860f) * (p.y - 860f));
                    if (vista > 0.3f || rd < 150f) { sVista++; continue; }
                    if (Mathf.PerlinNoise(p.x * 0.017f + 5f, p.y * 0.017f + 9f) > 0.74f) { sGap++; continue; } // natural gaps: sun shafts
                    if (R01() > 0.62f) continue;
                    Place(ctx, "Ceil" + rng.Next(3), q.x, q.y, R(0.9f, 1.3f), R(0f, 360f), gh - trackY, 0f);
                    placed++;
                }

                Debug.Log($"[VEG] canopy ceiling sheets placed: {placed} of {tested} (bounds/keepout {sBounds}, pad/wet {sPad}, vista/ridge {sVista}, gap {sGap}) track pts {tr.Length}");
            }

            // 1b. Framing trees: along the track every ~11 m, alternating sides, a tall trunk 5.5-9 m off the centreline whose wide crown arches over the road
            // (only in wooded zones, not on vistas/clearings/camps). Trunk colliders come from the species; crowns have none.
            if (ctx.Species.ContainsKey("Giant0"))
            {
                Vector2[] tr = AmazonLayout.Track;
                float carry = 0f; int side = 1, nPlaced = 0;
                string[] pool = { "Giant0", "Giant1", "Giant0", "RfPalm1", "RfPalm2", "Giant1", "Giant0" };
                for (int sIdx = 0; sIdx + 1 < tr.Length; sIdx++)
                {
                    Vector2 a = tr[sIdx], b2 = tr[sIdx + 1];
                    float segLen = Vector2.Distance(a, b2);
                    if (segLen < 0.01f) continue;
                    carry += segLen;
                    if (carry < 8f) continue;
                    carry = 0f;
                    Vector2 dir = (b2 - a) / segLen, nrm = new Vector2(-dir.y, dir.x);
                    float lat = side * R(5.5f, 9f); side = -side;
                    Vector2 q = b2 + nrm * lat;
                    if (q.x < minX || q.x > maxX || q.y < minZ || q.y > maxZ || Keepout(q.x, q.y)) continue;
                    int ci = f.Idx(q.x, q.y);
                    if (f.DPad[ci] < 14f || f.H[ci] < water + 0.8f || f.DWet[ci] < 8f || f.Slope[ci] > 32f) continue;
                    if (f.TrackY[ci] - f.H[ci] > 3f) continue;   // ground falls away below the road: view stays open
                    float rd = Mathf.Sqrt((q.x - 665f) * (q.x - 665f) + (q.y - 860f) * (q.y - 860f));
                    if (rd < 150f) continue;
                    float dens = FragileCargo.Core.Level.AmazonZones.At(q.x, q.y).Canopy;
                    if (R01() > 0.8f * Mathf.Clamp(dens, 0f, 1.3f)) continue;
                    if (Mathf.PerlinNoise(q.x * 0.017f + 5f, q.y * 0.017f + 9f) > 0.74f) continue;   // natural gaps: sun shafts
                    string sp = pool[rng.Next(pool.Length)];
                    if (Place(ctx, sp, q.x, q.y, sp.StartsWith("Giant") ? R(0.85f, 1.1f) : R(0.9f, 1.2f), R(0f, 360f), 0.1f, f.DTrack[ci])) nPlaced++;
                }
                Debug.Log($"[VEG] rainforest framing trees placed: {nPlaced}");
            }

            // 3. Understory and ground clutter wherever the camera can be close: within 110 m of the track, with bushes/ferns beyond the +-8 m clear verge.
            const float ucell = 3.5f;
            for (float cz = minZ; cz < maxZ; cz += ucell)
            {
                for (float cx = minX; cx < maxX; cx += ucell)
                {
                    float x = cx + R(0f, ucell), z = cz + R(0f, ucell);
                    int i = f.Idx(x, z);
                    float dT = f.DTrack[i];
                    if (dT > 110f && f.DWet[i] > 60f) continue;
                    float h = f.H[i];
                    if (h < water + 0.2f || f.DPad[i] < -1f || Keepout(x, z)) continue;
                    float ramp = Mathf.Clamp01((dT - AmazonLayout.TrackWidth * 0.5f - 0.5f) / 6f);
                    if (ramp <= 0f) continue;
                    float p = (0.22f + 0.78f * ramp) * (dT > 70f ? Mathf.Lerp(1f, 0.55f, (dT - 70f) / 40f) : 1f);
                    if (Mathf.PerlinNoise(x * 0.02f + 31f, z * 0.02f) > 0.82f) p *= 0.4f; // sunny clearings stay open
                    p *= Mathf.Clamp(FragileCargo.Core.Level.AmazonZones.At(x, z).Under, 0.3f, 1.2f);
                    if (R01() > p) continue;

                    float slope = f.Slope[i];
                    bool wet = f.DWet[i] < 30f || h < 3f;
                    bool rim = f.DPad[i] < 5f;
                    float yaw = R(0f, 360f);
                    float r = R01();
                    if (slope > 40f) { if (r < 0.35f) Place(ctx, rocks[rng.Next(rocks.Length)], x, z, R(1.0f, 2.8f), yaw, 0.35f, dT); else if (r < 0.5f) Place(ctx, "Shrub" + rng.Next(3), x, z, R(0.9f, 1.6f), yaw, 0.2f, dT); continue; }
                    if (rim) r *= 0.55f; // camp rims: ferns and low plants only
                    float fern = 0.20f, ph = 0.10f, bigLeaf = wet ? 0.26f : 0.12f, shrub = rim ? 0f : 0.20f, anth = 0.04f, rock = slope > 22f ? 0.18f : 0.06f, log = 0.03f, stump = 0.02f, mush = 0.03f;
                    float c = 0f;
                    if (r < (c += fern)) Place(ctx, "Fern" + rng.Next(2), x, z, R(0.7f, 1.4f), yaw, 0.02f, dT);
                    else if (r < (c += ph)) Place(ctx, "PHFern", x, z, R(0.7f, 1.3f), yaw, 0.02f, dT);
                    else if (r < (c += bigLeaf)) Place(ctx, "BigLeaf" + rng.Next(3), x, z, R(0.8f, 1.5f), yaw, 0.02f, dT);
                    else if (r < (c += shrub) && ramp > 0.5f) Place(ctx, "Shrub" + rng.Next(3), x, z, R(0.8f, 1.6f), yaw, 0.04f, dT);
                    else if (r < (c += anth)) Place(ctx, "PHAnthurium", x, z, R(0.8f, 1.4f), yaw, 0.02f, dT);
                    else if (r < (c += rock) && ramp > 0.5f) Place(ctx, rocks[rng.Next(rocks.Length)], x, z, R(0.5f, 1.5f), yaw, 0.2f, dT);
                    else if (r < (c += log) && ramp > 0.8f) Place(ctx, "Log_0" + (1 + rng.Next(2)), x, z, R(1.2f, 2.2f), yaw, 0.1f, dT);
                    else if (r < (c += stump) && ramp > 0.8f) Place(ctx, "Stump_0" + (1 + rng.Next(2)), x, z, R(0.8f, 1.5f), yaw, 0.1f, dT);
                    else if (r < c + mush) Place(ctx, "Mushroom_0" + (1 + rng.Next(2)), x, z, R(0.8f, 1.6f), yaw, 0.02f, dT);
                }
            }

            // 4. Steep ground: rock outcrops and scrub where trees cannot grow (30-60 degrees), within sight of the track.
            for (float cz = minZ; cz < maxZ; cz += 8f)
            {
                for (float cx = minX; cx < maxX; cx += 8f)
                {
                    float x = cx + R(0f, 8f), z = cz + R(0f, 8f);
                    int i = f.Idx(x, z);
                    if (f.Slope[i] < 32f || f.DTrack[i] > 150f || f.H[i] < water + 0.5f || Keepout(x, z) || f.DTrack[i] < 8f || f.DPad[i] < 4f) continue;
                    if (R01() > 0.4f) continue;
                    if (R01() < 0.6f) Place(ctx, rocks[rng.Next(rocks.Length)], x, z, R(1.5f, 4.2f), R(0f, 360f), 0.5f, f.DTrack[i]);
                    else Place(ctx, "Shrub" + rng.Next(3), x, z, R(1.0f, 2.0f), R(0f, 360f), 0.2f, f.DTrack[i]);
                }
            }

            // 5. Boulders beside the track (solid, colliders): not on the road, not on the camps.
            for (int tries = 0, placed = 0; tries < 20000 && placed < 160; tries++)
            {
                float x = R(minX, maxX), z = R(minZ, maxZ);
                int i = f.Idx(x, z);
                float dT = f.DTrack[i];
                if (dT < 9f || dT > 110f || f.DPad[i] < 6f || Keepout(x, z) || f.H[i] < water + 0.5f || f.DWet[i] < 6f) continue;
                Place(ctx, rocks[rng.Next(rocks.Length)], x, z, R(2.2f, 5.0f), R(0f, 360f), 0.6f, dT);
                placed++;
            }

            // 6. Reeds and bank rocks along the river and creek edges (low, wet ground only).
            for (float cz = minZ; cz < maxZ; cz += Field.Cell)
            {
                for (float cx = minX; cx < maxX; cx += Field.Cell)
                {
                    int i = f.Idx(cx, cz);
                    float h = f.H[i];
                    if (h < water - 0.7f || h > water + 1.5f || f.DWet[i] > 14f) continue;
                    if (cx > -34f && cx < 34f && cz > -112f && cz < -36f) continue;
                    if (f.DTrack[i] < 7f || f.DPad[i] < 2f) continue;
                    int n = 1 + rng.Next(3);
                    for (int k = 0; k < n; k++)
                    {
                        float x = cx + R(-Field.Cell * 0.5f, Field.Cell * 0.5f), z = cz + R(-Field.Cell * 0.5f, Field.Cell * 0.5f);
                        float hh = f.Sample(x, z);
                        if (hh < water - 0.5f || hh > water + 1.6f) continue;
                        if (R01() < 0.82f) Place(ctx, "Grass_Tall_0" + (1 + rng.Next(3)), x, z, R(0.9f, 1.7f), R(0f, 360f), 0.15f, f.DTrack[i]);
                        else Place(ctx, rocks[rng.Next(rocks.Length)], x, z, R(0.5f, 1.3f), R(0f, 360f), 0.25f, f.DTrack[i]);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- ground cover pass

        /// <summary>
        /// Clumpy low cover along the verge and round camp/village rims: patches from two noise octaves (so grass, flowers and shrubs come in drifts, with bare gaps),
        /// densest just off the carriageway and thinning to ~16 m; tall grass and reeds on wet ground; nothing on the driving line (Place rejects it).
        /// </summary>
        /// <summary>Harbour crossing only: the ground-cover keep-out leaves both banks bare, so plant clumps of reeds at the waterline and ferns / shrubs behind them (ragged, with gaps). Visual only.</summary>
        private static void HarbourBankFringe(Context ctx)
        {
            var rng = new System.Random(20261214);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float level = AmazonLayout.WaterY;
            int n = 0;
            for (float x = -90f; x <= 90f; x += 0.9f)
            {
                if (Mathf.Abs(x - RiverRide.RaftMoorX) < 9.5f || Mathf.Abs(x) < 3f) continue;
                for (int bank = 0; bank < 2; bank++)
                {
                    float sgn = bank == 0 ? 1f : -1f, zc = AmazonHeight.RiverCenterAt(x), zEdge = float.NaN;
                    for (float d = 2f; d < 56f; d += 0.5f)
                        if (AmazonHeight.Height(x, zc + sgn * d) >= level) { zEdge = zc + sgn * d; break; }
                    if (float.IsNaN(zEdge)) continue;
                    float clump = Mathf.PerlinNoise(x * 0.12f + bank * 7f, 3f);
                    if (clump < 0.26f) continue;   // bare gaps
                    float zOff = R(0.3f, 11f);
                    float z = zEdge + sgn * zOff;
                    string sp = zOff < 2.2f ? "GcReed" : zOff < 5f ? (rng.NextDouble() < 0.6 ? "GcFern" : "GcReed") : (rng.NextDouble() < 0.5 ? "GcBush" : "GcFern");
                    if (zOff > 2f && rng.NextDouble() < 0.2) continue;
                    float sc = R(0.9f, 1.7f) * (sp == "GcBush" ? 1.0f : 1f);
                    if (Place(ctx, sp, x, z, sc, R(0f, 360f), 0.04f, 99f)) n++;
                }
            }

            Debug.Log($"[VEG] harbour bank fringe placed: {n}");
        }


        // ---------------------------------------------------------------- river / creek edge props

        /// <summary>Instance with an explicit height (no ground logic): used for things that float or stand in the shallows. Rejected inside built structures.</summary>
        private static bool PlaceAt(Context ctx, string species, float x, float y, float z, float scale, float yaw)
        {
            if (OnLandingDeck(x, z)) return false;
            if (ctx.Structs.Count > 0 && InsideStructure(ctx, x, z, 0.4f + 0.3f * scale, y)) { ctx.RejStruct++; return false; }
            if (!ctx.Species.TryGetValue(species, out Species s) || s.Protos.Count == 0) return false;
            int cx = Mathf.Clamp((int)((x - AmazonLayout.MinX) / ChunkSize), 0, 1000), cz = Mathf.Clamp((int)((z - AmazonLayout.MinZ) / ChunkSize), 0, 1000);
            long key = ((long)cx << 20) | (long)cz;
            if (!ctx.Chunks.TryGetValue(key, out var batches)) ctx.Chunks[key] = batches = new Dictionary<int, List<VegInstancer.Instance>>();
            var inst = new VegInstancer.Instance { Position = new Vector3(x, y, z), Yaw = yaw, Scale = scale };
            foreach (int p in s.Protos)
            {
                if (!batches.TryGetValue(p, out var list)) batches[p] = list = new List<VegInstancer.Instance>();
                list.Add(inst);
            }

            if (species.StartsWith("RbSunk") || species.StartsWith("RbDrift") || species.StartsWith("RbRoots")) ctx.LogKeep.Add(new Vector3(x, z, (species.StartsWith("RbSunk") ? 0.55f : 0.45f) * scale * (species == "RbSunk1" ? 3.8f : species == "RbSunk2" ? 2.8f : species == "RbDrift1" ? 2.4f : species == "RbDrift2" ? 2.3f : 2.2f)));
            ctx.Count++;
            ctx.Counts.TryGetValue("Rb", out int n);
            ctx.Counts["Rb"] = n + 1;
            return true;
        }

        /// <summary>One edge point: reeds in the shallows, lily pads on calm water, driftwood on the shore, half-sunk logs, leaning bank trees and arching roots. zOff is metres inland (negative = over the water).
        /// Keeps clear of the raft moor, the landing dock and delivery pad, the track, and the rapids/whirl (no pads there); everything is visual only.</summary>
        private static void EdgeProps(Context ctx, System.Random rng, float x, float z0, Vector2 toWater, float level, float edgeZ, float edgeX, bool padsOk, float noiseA, float noiseB, float half)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float yawW = Mathf.Atan2(toWater.x, toWater.y) * Mathf.Rad2Deg;
            Vector2 inland = -toWater;
            float Ground(float px, float pz) => GroundY(ctx, px, pz);
            bool Clear(float px, float pz, float r) => ctx.F.SampleDTrack(px, pz) > half + 1.5f + r;
            double roll = rng.NextDouble();
            // cattails: shallow margin, in drifting clumps
            if (noiseA > 0.42f && roll < 0.8)
            {
                float off = R(-0.6f, 1.1f); float px = edgeX + inland.x * off + R(-0.4f, 0.4f), pz = edgeZ + inland.y * off + R(-0.4f, 0.4f);
                float gy = Ground(px, pz);
                if (gy > level - 0.4f && gy < level + 1.0f && Clear(px, pz, 0.5f)) PlaceAt(ctx, rng.NextDouble() < 0.55 ? "RbCattail1" : "RbCattail2", px, gy - 0.05f, pz, R(0.85f, 1.45f), R(0f, 360f));
            }
            // lily pads: calm shallows only, patches 1.5-6 m out
            if (padsOk && noiseB > 0.45f && rng.NextDouble() < 0.16)
            {
                float off = -R(1.6f, 6.5f); float px = edgeX + inland.x * off, pz = edgeZ + inland.y * off;
                bool deep = true;
                for (int k = 0; k < 6 && deep; k++) { float a = k * 1.047f; if (Ground(px + Mathf.Cos(a) * 1.1f, pz + Mathf.Sin(a) * 1.1f) > level - 0.25f) deep = false; }
                if (deep && Ground(px, pz) > level - 2.6f) PlaceAt(ctx, rng.NextDouble() < 0.6 ? "RbPad1" : "RbPad2", px, level + 0.02f, pz, R(0.8f, 1.5f), R(0f, 360f));
            }
            // driftwood piles on the shore line
            if (noiseA > 0.3f && rng.NextDouble() < 0.03)
            {
                float off = R(0.1f, 1.8f); float px = edgeX + inland.x * off, pz = edgeZ + inland.y * off; float gy = Ground(px, pz);
                if (gy >= level - 0.15f && gy < level + 1.2f && Clear(px, pz, 1.2f)) PlaceAt(ctx, rng.NextDouble() < 0.5 ? "RbDrift1" : "RbDrift2", px, Mathf.Max(gy, level) - 0.06f, pz, R(0.8f, 1.3f), R(0f, 360f));
            }
            // half-sunk logs, lying along the shore
            if (rng.NextDouble() < 0.026)
            {
                float off = R(-2.2f, 0.4f); float px = edgeX + inland.x * off, pz = edgeZ + inland.y * off; float gy = Ground(px, pz);
                if (gy < level + 0.5f && gy > level - 1.6f && Clear(px, pz, 2.0f)) PlaceAt(ctx, rng.NextDouble() < 0.55 ? "RbSunk1" : "RbSunk2", px, Mathf.Max(gy - 0.08f, level - 0.2f), pz, R(0.85f, 1.3f), yawW + 90f + R(-35f, 35f));
            }
            // leaning bank trees (crowns over the water) and arching roots
            if (noiseA > 0.35f && rng.NextDouble() < 0.045)
            {
                float off = R(0.2f, 1.2f); float px = edgeX + inland.x * off, pz = edgeZ + inland.y * off; float gy = Ground(px, pz);
                if (gy > level + 0.05f && gy < level + 1.6f && Clear(px, pz, 2.5f)) PlaceAt(ctx, rng.NextDouble() < 0.5 ? "RbLean1" : "RbLean2", px, gy - 0.25f, pz, R(0.9f, 1.4f), yawW + R(-30f, 30f));
            }
            else if (rng.NextDouble() < 0.04)
            {
                float off = R(0.0f, 1.0f); float px = edgeX + inland.x * off, pz = edgeZ + inland.y * off; float gy = Ground(px, pz);
                if (gy > level - 0.2f && gy < level + 1.4f && Clear(px, pz, 1.2f)) PlaceAt(ctx, "RbRoots1", px, Mathf.Max(gy, level) - 0.22f, pz, R(0.9f, 1.5f), R(0f, 360f));
            }
        }

        /// <summary>RIVERFIX: ground cover (grass, reeds, ferns, bushes, flowers, pebbles) is placed before the shore logs, so blades grew through them: drop every such instance inside a log's keep-out circle.</summary>
        private static void ClearAroundLogs(Context ctx)
        {
            if (ctx.LogKeep.Count == 0) return;
            var gc = new HashSet<int>();
            foreach (var kv in ctx.Species)
                if (kv.Key.StartsWith("Gc") || kv.Key.StartsWith("Grass") || kv.Key.StartsWith("RbCattail")) foreach (int p in kv.Value.Protos) gc.Add(p);
            int removed = 0;
            foreach (var chunk in ctx.Chunks.Values)
                foreach (var kv in chunk)
                {
                    if (!gc.Contains(kv.Key)) continue;
                    removed += kv.Value.RemoveAll(inst =>
                    {
                        foreach (Vector3 k in ctx.LogKeep)
                        {
                            float dx = inst.Position.x - k.x, dz = inst.Position.z - k.y;
                            if (dx * dx + dz * dz < k.z * k.z) return true;
                        }

                        return false;
                    });
                }

            Debug.Log($"[VEG] ground cover cleared round {ctx.LogKeep.Count} shore logs: {removed} instances");
        }

        private static void RiverEdges(Context ctx)
        {
            var rng = new System.Random(20261215);
            float level = AmazonLayout.WaterY, half = AmazonLayout.TrackWidth * 0.5f;
            Vector3 dock = RiverRide.DockPoint, pad = RiverRide.PadCentre;
            int before = ctx.Counts.TryGetValue("Rb", out int b0) ? b0 : 0;
            // the big river: walk both banks, find the waterline, decorate it (not at the moor, jetties (structure check), dock and delivery pad)
            for (float x = AmazonLayout.MinX + 20f; x <= RiverRide.LandX + 30f; x += 0.8f)
            {
                if (Mathf.Abs(x - RiverRide.RaftMoorX) < 11f || Mathf.Abs(x) < 4f) continue;
                for (int bank = 0; bank < 2; bank++)
                {
                    float sgn = bank == 0 ? 1f : -1f, zc = AmazonHeight.RiverCenterAt(x), zEdge = float.NaN;
                    for (float d = 2f; d < 90f; d += 0.5f)
                        if (AmazonHeight.Height(x, zc + sgn * d) >= level) { zEdge = zc + sgn * d; break; }
                    if (float.IsNaN(zEdge)) continue;
                    if ((new Vector2(x, zEdge) - new Vector2(dock.x, dock.z)).magnitude < 26f || (new Vector2(x, zEdge) - new Vector2(pad.x, pad.z)).magnitude < RiverRide.PadRadius + 12f) continue;
                    float s = (AmazonHeight.RiverCenterAt(x + 1f) - AmazonHeight.RiverCenterAt(x - 1f)) * 0.5f;
                    Vector2 toWater = new Vector2(sgn * s, -sgn).normalized;
                    bool calm = x < RiverRide.RapidX0 - 8f || (x > RiverRide.RapidX1 + 10f && x < RiverRide.PoolX0 - 6f);
                    float nA = Mathf.PerlinNoise(x * 0.09f + bank * 13f, 5f), nB = Mathf.PerlinNoise(x * 0.05f + bank * 31f, 9f);
                    EdgeProps(ctx, rng, x, zEdge, toWater, level, zEdge, x, calm, nA, nB, half);
                }
            }

            // creeks: grid scan round each crossing, edge = ground within a hand of the creek water level; water direction = steepest descent
            for (int ci = 1; ci < AmazonLayout.Crossings.Length; ci++)
            {
                Vector2 cc = AmazonLayout.Crossings[ci].Center; float wy = AmazonHeight.CrossingWaterY(ci);
                for (float z = cc.y - 70f; z <= cc.y + 70f; z += 1.1f)
                    for (float x = cc.x - 70f; x <= cc.x + 70f; x += 1.1f)
                    {
                        float gy = GroundY(ctx, x, z);
                        if (gy < wy - 0.1f || gy > wy + 0.6f) continue;
                        Vector2 best = Vector2.zero; float bh = gy;
                        for (int k = 0; k < 8; k++)
                        {
                            float a = k * 0.7854f; float hh = GroundY(ctx, x + Mathf.Cos(a) * 2.5f, z + Mathf.Sin(a) * 2.5f);
                            if (hh < bh) { bh = hh; best = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
                        }
                        if (best == Vector2.zero || bh > wy - 0.35f) continue;   // not on a waterline
                        float nA = Mathf.PerlinNoise(x * 0.11f + ci * 17f, z * 0.11f), nB = Mathf.PerlinNoise(x * 0.07f + 3f, z * 0.07f + ci * 9f);
                        EdgeProps(ctx, rng, x, z, best, wy, z, x, true, nA, nB, half);
                    }
            }

            Debug.Log($"[VEG] river/creek edge props placed: {(ctx.Counts.TryGetValue("Rb", out int b1) ? b1 : 0) - before}");
        }


        /// <summary>Track verge: fallen logs, vine-draped snags, termite mounds and bromeliads in drifts 4-26 m off the carriageway, on dry gentle ground, never on the driving line or in camps/river. Visual only.</summary>
        private static void VergeProps(Context ctx, Field f)
        {
            var rng = new System.Random(20261216);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float minX = AmazonLayout.MinX + 6f, maxX = AmazonLayout.MaxX - 6f, minZ = AmazonLayout.MinZ + 6f, maxZ = AmazonLayout.MaxZ - 6f;
            float water = AmazonLayout.WaterY, half = AmazonLayout.TrackWidth * 0.5f;
            const float cell = 8f;
            int logs = 0, snags = 0, mounds = 0, broms = 0;
            for (float cz = minZ; cz < maxZ; cz += cell)
                for (float cx = minX; cx < maxX; cx += cell)
                {
                    float x = cx + R(0f, cell), z = cz + R(0f, cell);
                    int i = f.Idx(x, z);
                    float dT = f.SampleDTrack(x, z);
                    if (dT < half + 3.8f || dT > 28f || f.DPad[i] < 9f || f.H[i] < water + 1.5f || f.Slope[i] > 22f || Keepout(x, z) || f.DWet[i] < 8f) continue;
                    float n1 = Mathf.PerlinNoise(x * 0.035f + 40f, z * 0.035f + 5f), n2 = Mathf.PerlinNoise(x * 0.05f + 7f, z * 0.05f + 61f);
                    double r = rng.NextDouble();
                    float yaw = R(0f, 360f);
                    if (r < 0.12 && n1 > 0.35f && dT > half + 4.8f)
                    {
                        float sc = R(0.85f, 1.15f), ring = 1.9f * sc; float lo = float.MaxValue, hi = float.MinValue;
                        for (int k = 0; k < 8; k++) { float g = GroundY(ctx, x + Mathf.Cos(k * 0.7854f) * ring, z + Mathf.Sin(k * 0.7854f) * ring); lo = Mathf.Min(lo, g); hi = Mathf.Max(hi, g); }
                        if (hi - lo < 0.9f && PlaceAt(ctx, rng.NextDouble() < 0.5 ? "VgLog1" : "VgLog2", x, lo - 0.08f, z, sc, yaw)) { logs++; }
                    }
                    else if (r < 0.17 && n2 > 0.4f)
                    {
                        if (PlaceAt(ctx, rng.NextDouble() < 0.5 ? "VgSnag1" : "VgSnag2", x, GroundY(ctx, x, z) - 0.1f, z, R(0.9f, 1.35f), yaw)) { snags++; }
                    }
                    else if (r < 0.205 && n1 < 0.55f)
                    {
                        if (PlaceAt(ctx, "VgTermite", x, GroundY(ctx, x, z) - 0.22f, z, R(0.8f, 1.5f), yaw)) { mounds++; }
                    }
                    else if (r < 0.35 && n2 > 0.35f)
                    {
                        for (int k = 0, nb = 1 + rng.Next(3); k < nb; k++)
                        {
                            float bx = x + R(-1.4f, 1.4f), bz = z + R(-1.4f, 1.4f);
                            if (f.SampleDTrack(bx, bz) < half + 2.5f) continue;
                            if (PlaceAt(ctx, rng.NextDouble() < 0.5 ? "VgBrom1" : "VgBrom2", bx, GroundY(ctx, bx, bz) - 0.03f, bz, R(0.9f, 1.6f), R(0f, 360f))) broms++;
                        }
                    }
                }

            Debug.Log($"[VEG] verge props: logs {logs}, snags {snags}, termite mounds {mounds}, bromeliads {broms}");
        }

        private static void GroundCover(Context ctx, Field f)
        {
            var rng = new System.Random(20261213);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float R01() => (float)rng.NextDouble();
            float minX = AmazonLayout.MinX + 6f, maxX = AmazonLayout.MaxX - 6f, minZ = AmazonLayout.MinZ + 6f, maxZ = AmazonLayout.MaxZ - 6f;
            float water = AmazonLayout.WaterY, half = AmazonLayout.TrackWidth * 0.5f;
            const float cell = 1.35f;
            int placed = 0;
            for (float cz = minZ; cz < maxZ; cz += cell)
            {
                for (float cx = minX; cx < maxX; cx += cell)
                {
                    float x = cx + R(0f, cell), z = cz + R(0f, cell);
                    int i = f.Idx(x, z);
                    float dT = f.DTrack[i], dPad = f.DPad[i];
                    float dEdge = Mathf.Min(dT - half, dPad + 3f);      // distance off the carriageway or off the camp apron, whichever is closer
                    if (dEdge > 95f || f.DPad[i] < -2f || dT < half + 0.5f) continue;
                    float h = f.H[i];
                    if (h < water + 0.15f || Keepout(x, z) || f.Slope[i] > 54f) continue;   // steep creek banks carry ferns too
                    bool campOpen = false;   // camps stay readable from the driver seat: no ground cover within 24 m of a checkpoint, thinning out to 34 m
                    foreach (Vector3 cp in AmazonLayout.Checkpoints) { float dc = Vector2.Distance(new Vector2(x, z), new Vector2(cp.x, cp.z)); if (dc < 24f || (dc < 34f && R01() < (34f - dc) / 10f)) { campOpen = true; break; } }
                    if (campOpen) continue;

                    float fall = 1f - Smooth01((dEdge - 2f) / 24f);          // 1 at the verge, 0 at 18 m
                    float n1 = Mathf.PerlinNoise(x * 0.09f + 5f, z * 0.09f + 17f), n2 = Mathf.PerlinNoise(x * 0.31f + 40f, z * 0.31f + 2f);
                    float clump = Mathf.Max(Mathf.Clamp01((n1 - 0.30f) * 2.2f) * (0.45f + 0.55f * n2), 0.42f * fall);   // drifts with gaps
                    float p = fall * clump * 1.5f + (dEdge < 3.5f ? 0.1f : 0f);
                    if (dEdge > 14f) p = Mathf.Max(p, 0.4f * (1f - Smooth01((dEdge - 14f) / 81f)) * Mathf.Clamp01((n1 - 0.30f) * 2.2f) * (0.45f + 0.55f * n2));   // far understorey in drifts: forest floor is not bare dirt out to 95 m
                    if (f.DWet[i] < 16f && f.Slope[i] > 24f) p = Mathf.Max(p, 0.85f);   // creek and river banks: lush fringe on the steep wet slope, not bare moss texture
                    if (R01() > p) continue;

                    bool wet = f.DWet[i] < 22f || h < 3f;
                    float yaw = R(0f, 360f), r = R01(), dens = n1;          // dens picks the kind of drift
                    float sc = R(0.75f, 1.55f) * (0.8f + 0.4f * n2);
                    if (f.Slope[i] > 26f) sc *= 0.75f;
                    if (f.Slope[i] > 36f && R01() < 0.5f) continue;
                    string sp;
                    if (f.DWet[i] < 16f && f.Slope[i] > 24f) sp = r < 0.35f ? "GcFern" : r < 0.6f ? "GcBig" : r < 0.8f ? "GcBush" : "GcTall";
                    else if (f.DWet[i] < 9f) sp = r < 0.6f ? "GcReed" : r < 0.9f ? "GcTall" : "GcFern";
                    else if (dEdge > 9f) sp = r < 0.28f ? "GcFern" : r < 0.5f ? "GcBush" : r < 0.55f ? "GcBig" : r < 0.67f ? "GcFlower" : r < 0.9f ? "GcGrass" : "GcTall";
                    else if (dens > 0.62f) sp = r < 0.38f ? "GcTall" : r < 0.78f ? "GcGrass" : r < 0.9f ? "GcFlower" : "GcFern";
                    else if (dens > 0.46f) sp = r < 0.5f ? "GcGrass" : r < 0.66f ? "GcFlower" : r < 0.8f ? "GcFern" : r < 0.93f ? "GcBush" : "GcPebble";
                    else sp = r < 0.3f ? "GcGrass" : r < 0.55f ? "GcFern" : r < 0.75f ? "GcBush" : r < 0.8f ? "GcBig" : "GcPebble";
                    if (wet && sp == "GcFlower" && R01() < 0.5f) sp = "GcFern";
                    if (sp == "GcBig" || sp == "GcBush") sc *= 1.1f;
                    if (sp == "GcPebble") sc *= R(0.8f, 2.2f);
                    if (sp == "GcFlower") sc = R(1.5f, 2.5f);
                    int count = sp == "GcGrass" || sp == "GcFlower" ? 2 + rng.Next(3) : 1;   // a few tufts together read as a clump
                    for (int k = 0; k < count; k++)
                    {
                        float ox = k == 0 ? 0f : R(-0.5f, 0.5f), oz = k == 0 ? 0f : R(-0.5f, 0.5f);
                        if (Place(ctx, sp, x + ox, z + oz, sc * R(0.85f, 1.15f), R(0f, 360f), sp == "GcPebble" ? 0.01f : 0.04f, dT)) placed++;
                    }
                }
            }

            // Overhead enclosure: in the dense jungle zones tall arching big-leaf plants stand just off the verge so their fronds reach over the carriageway (visual only, no colliders).
            int over = 0;
            for (float cz = minZ; cz < maxZ; cz += 4.5f)
            {
                for (float cx = minX; cx < maxX; cx += 4.5f)
                {
                    float x = cx + R(0f, 4.5f), z = cz + R(0f, 4.5f);
                    int i = f.Idx(x, z);
                    float dEdge = f.DTrack[i] - half;
                    if (dEdge < 2.2f || dEdge > 7f || f.DPad[i] < 6f) continue;
                    float h = f.H[i];
                    if (h < water + 0.3f || Keepout(x, z) || f.Slope[i] > 30f) continue;
                    if (FragileCargo.Core.Level.AmazonZones.At(x, z).Canopy < 1.05f) continue;
                    if (R01() > 0.55f) continue;
                    if (Place(ctx, "BigLeaf" + rng.Next(3), x, z, R(2.0f, 2.9f), R(0f, 360f), 0.05f, f.DTrack[i])) over++;
                }
            }
            Debug.Log($"[VEG] overhead big-leaf placed: {over}");

            // Mid-distance fill: the 26-90 m band was bare tan hillside from the driver's view; coarse scrub/fern clumps with gaps.
            int far = 0;
            const float fcell = 3.6f;
            for (float cz = minZ; cz < maxZ; cz += fcell)
            {
                for (float cx = minX; cx < maxX; cx += fcell)
                {
                    float x = cx + R(0f, fcell), z = cz + R(0f, fcell);
                    int i = f.Idx(x, z);
                    float dT = f.DTrack[i];
                    if (dT < half + 26f || dT > 230f || f.DPad[i] < 8f) continue;
                    float h = f.H[i];
                    if (h < water + 0.3f || Keepout(x, z) || f.Slope[i] > 34f) continue;
                    float n1 = Mathf.PerlinNoise(x * 0.05f + 90f, z * 0.05f + 33f);
                    float p = Mathf.Clamp01((n1 - 0.25f) * 1.6f) * (1f - 0.6f * Smooth01((dT - 60f) / 160f)) * 0.8f;
                    if (R01() > p) continue;
                    float r = R01();
                    string sp = r < 0.45f ? "Shrub" + rng.Next(3) : r < 0.75f ? "GcBig" : "GcFern";
                    if (Place(ctx, sp, x, z, R(1.0f, 2.0f), R(0f, 360f), 0.05f, dT)) far++;
                }
            }
            Debug.Log($"[VEG] mid-distance fill placed: {far}");

            Debug.Log($"[VEG] ground cover placed: {placed}");
        }

        // ---------------------------------------------------------------- atmosphere

        /// <summary>Hazy warm tropical morning for the big map: exponential-squared fog in the same colour as the sky's horizon (no green band), far clip to match.</summary>
        public static void Atmosphere(Camera camera)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = VisualSetup.HazeColour;
            RenderSettings.fogDensity = VisualSetup.FogDensity;
            if (camera != null)
            {
                camera.farClipPlane = Mathf.Max(camera.farClipPlane, 820f);
                camera.backgroundColor = RenderSettings.fogColor;
            }
        }
    }
}
