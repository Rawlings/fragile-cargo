using System;
using System.Collections.Generic;
using System.Linq;
using FragileCargo.Core.Level;
using UnityEngine;
using UnityEditor;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Level-2 scatter (2026-12-13): our own Blender props (Tools/blender/props_desert.py, Art/Own/Desert) placed with a SEEDED random on the real
    /// <see cref="DesertHeight"/>. Candidates are drawn per route sample (every ~6 m) with per-beat densities; everything stays >= <see cref="RoadClear"/> m off the road,
    /// off slopes steeper than <see cref="MaxSlope"/>, off pads/checkpoints and off each other. No per-prop colliders except a few big outcrops/mesas near the route
    /// (non-convex mesh colliders, never within the road clearance). Instances are grouped per kind under one root and marked batching-static (combined at build).
    /// </summary>
    public static class DesertScatter
    {
        public const float RoadClear = 14f;
        public const float MaxSlope = 0.6f;
        private const int Seed = 20261213;
        private const int Cap = 22000;
        private const float DensityMul = 5.0f;      // x2-3 the first pass near the road (the owner found it sparse)
        private const float ColliderRange = 110f;   // simple colliders only where a bus can plausibly reach

        private enum K { Boulder, Outcrop, Mesa, Arch, Saguaro, Barrel, Agave, Shrub, Tumble, DeadTree, Skull, Ribs, BonePile, Tuft, Clump }
        private static readonly string[][] Names =
        {
            new[] { "Own_Desert_Boulder_01", "Own_Desert_Boulder_02", "Own_Desert_Boulder_03", "Own_Desert_Boulder_04", "Own_Desert_Boulder_05", "Own_Desert_Boulder_06" },
            new[] { "Own_Desert_Outcrop_01" }, new[] { "Own_Desert_Mesa_01", "Own_Desert_Mesa_02" }, new[] { "Own_Desert_Arch_01" },
            new[] { "Own_Desert_Saguaro_01", "Own_Desert_Saguaro_02", "Own_Desert_Saguaro_03" }, new[] { "Own_Desert_BarrelCactus_01", "Own_Desert_BarrelCactus_02" }, new[] { "Own_Desert_Agave_01", "Own_Desert_PricklyPear_01" },
            new[] { "Own_Desert_Shrub_01" }, new[] { "Own_Desert_Tumbleweed_01" }, new[] { "Own_Desert_DeadTree_01" },
            new[] { "Own_Desert_Skull_01" }, new[] { "Own_Desert_Ribs_01" }, new[] { "Own_Desert_BonePile_01" },
            new[] { "Own_Desert_GrassTuft_01" }, new[] { "Own_Desert_GrassClump_01" },
        };
        // Expected PROPS per route sample (~6 m), per beat (SaltFlat, DuneSea, Wadi, RailRuins, Canyon, Oasis); they are placed in clusters (see Group).
        private static readonly float[][] Density =
        {
            new[] { 0.03f, 0.30f, 0.80f, 0.60f, 1.20f, 0.30f }, // Boulder (boulder fields)
            new[] { 0.00f, 0.05f, 0.15f, 0.12f, 0.35f, 0.05f }, // Outcrop
            new[] { 0.00f, 0.02f, 0.06f, 0.06f, 0.20f, 0.03f }, // Mesa
            new[] { 0.00f, 0.01f, 0.03f, 0.02f, 0.08f, 0.01f }, // Arch
            new[] { 0.00f, 0.45f, 0.20f, 0.25f, 0.10f, 0.20f }, // Saguaro (groves)
            new[] { 0.00f, 0.40f, 0.25f, 0.25f, 0.15f, 0.25f }, // Barrel
            new[] { 0.00f, 0.30f, 0.25f, 0.25f, 0.20f, 0.30f }, // Agave
            new[] { 0.15f, 0.90f, 0.55f, 0.45f, 0.25f, 0.90f }, // Shrub
            new[] { 0.10f, 0.25f, 0.20f, 0.25f, 0.05f, 0.25f }, // Tumble
            new[] { 0.02f, 0.08f, 0.25f, 0.18f, 0.08f, 0.25f }, // DeadTree
            new[] { 0.01f, 0.04f, 0.05f, 0.08f, 0.03f, 0.15f }, // Skull
            new[] { 0.01f, 0.03f, 0.04f, 0.06f, 0.02f, 0.10f }, // Ribs
            new[] { 0.00f, 0.03f, 0.04f, 0.06f, 0.02f, 0.06f }, // BonePile
            new[] { 0.40f, 1.60f, 1.00f, 0.90f, 0.50f, 1.50f }, // Tuft (dry grass: dune feet, wadi lines)
            new[] { 0.10f, 0.50f, 0.50f, 0.40f, 0.20f, 0.60f }, // Clump
        };
        // radius (collision between instances), lateral band min/max from the road, scale range, cluster size (min,max) and cluster radius
        private static readonly (float r, float lo, float hi, float s0, float s1, int g0, int g1, float gr)[] Spec =
        {
            (1.8f, RoadClear, 220f, 1.2f, 2.8f, 3, 8, 16f), (3.0f, RoadClear + 4f, 240f, 1.2f, 2.4f, 1, 2, 10f), (9f, 50f, 340f, 1.1f, 2.4f, 1, 1, 0f), (6f, 30f, 300f, 1.0f, 1.5f, 1, 1, 0f),
            (1.0f, RoadClear, 180f, 1.0f, 1.7f, 2, 6, 18f), (0.8f, RoadClear, 160f, 1.2f, 2.0f, 2, 5, 9f), (0.8f, RoadClear, 150f, 1.3f, 2.2f, 2, 4, 7f),
            (1.2f, RoadClear, 140f, 1.3f, 2.4f, 2, 6, 10f), (0.9f, RoadClear, 140f, 1.3f, 2.2f, 1, 3, 12f), (1.2f, RoadClear, 190f, 1.2f, 2.0f, 1, 3, 12f),
            (0.9f, RoadClear, 120f, 2.6f, 3.6f, 1, 2, 5f), (1.2f, RoadClear, 120f, 2.6f, 3.4f, 1, 2, 5f), (1.6f, RoadClear, 120f, 1.5f, 2.1f, 1, 1, 0f),
            (0.5f, RoadClear, 120f, 1.5f, 2.4f, 6, 14, 9f), (0.9f, RoadClear, 120f, 1.4f, 2.2f, 2, 5, 7f),
        };

        public static void Build(Transform root)
        {
            var rootGo = new GameObject("DesertScatter"); rootGo.transform.SetParent(root, false);
            var rng = new System.Random(Seed);
            var kindRoots = new Transform[Names.Length]; var protos = new GameObject[Names.Length][]; var counts = new int[Names.Length];
            for (int k = 0; k < Names.Length; k++)
            {
                kindRoots[k] = new GameObject(((K)k).ToString()).transform; kindRoots[k].SetParent(rootGo.transform, false);
                protos[k] = new GameObject[Names[k].Length];
                for (int v = 0; v < Names[k].Length; v++)
                {
                    protos[k][v] = OwnAssets.Load(Names[k][v]);
                    if (protos[k][v] == null) Debug.LogWarning("[DesertScatter] missing model " + Names[k][v] + " (run Tools/blender/props_desert.py)");
                }
            }

            var placed = new Dictionary<long, List<Vector3>>(); // 12 m hash grid of (x, z, radius)
            int total = 0, rejected = 0, colliders = 0;
            Vector2[] keep = KeepOut();
            var track = DesertLayout.Track;
            for (int i = 0; i < track.Length && total < Cap; i += 1)
            {
                int beat = BeatAt(i);
                Vector2 t0 = track[Mathf.Max(i - 1, 0)], t1 = track[Mathf.Min(i + 1, track.Length - 1)];
                Vector2 dir = (t1 - t0).normalized, nrm = new Vector2(-dir.y, dir.x);
                for (int k = 0; k < Names.Length; k++)
                {
                    var sp = Spec[k];
                    float avgGroup = (sp.g0 + sp.g1) * 0.5f;
                    float expect = Density[k][beat] * DensityMul * OasisBoost((K)k, track[i]) / avgGroup;   // expected cluster seeds at this sample
                    expect *= ClumpField(track[i], k);   // natural pass: barren stretches and rich pockets (washes, outcrop feet) instead of an even sprinkle
                    int seeds = (int)expect + (rng.NextDouble() < expect - (int)expect ? 1 : 0);
                    for (int c = 0; c < seeds && total < Cap; c++)
                    {
                        float lat = Mathf.Lerp(sp.lo, sp.hi, (float)Math.Pow(rng.NextDouble(), 1.4)) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                        Vector2 centre = track[i] + nrm * lat + dir * ((float)rng.NextDouble() - 0.5f) * 6f;
                        int size = rng.Next(sp.g0, sp.g1 + 1);
                        for (int m = 0; m < size && total < Cap; m++)
                        {
                            Vector2 p = m == 0 || sp.gr <= 0f ? centre : centre + Gauss(rng) * sp.gr * 0.55f;
                            if (!Valid(p, sp.r, keep, placed)) { rejected++; continue; }
                            float scale = Mathf.Lerp(sp.s0, sp.s1, (float)rng.NextDouble());
                            bool big = k == (int)K.Mesa || k == (int)K.Arch;
                            if (Slope(p, big ? 5f : 1.5f) > (k == (int)K.Mesa ? 0.5f : MaxSlope)) { rejected++; continue; }
                            int variant = rng.Next(protos[k].Length);
                            if (protos[k][variant] == null) continue;
                            // sit on the LOWEST ground under the footprint so nothing floats, then sink a little
                            float foot = sp.r * scale * (big ? 0.5f : 0.6f), y = GroundMin(p, foot);
                            GameObject go = Instantiate(protos[k][variant], kindRoots[k]);
                            float sink = k == (int)K.Mesa ? 0.5f : (k == (int)K.Arch ? 0.5f : (k == (int)K.Boulder || k == (int)K.Outcrop ? 0.15f : 0.03f));
                            bool rocky = k <= (int)K.Outcrop;
                            float buried = rocky && rng.NextDouble() < 0.4 ? (0.15f + 0.3f * (float)rng.NextDouble()) * scale : 0f;   // half-buried in drift
                            float tilt = k == (int)K.Boulder ? 6f : k == (int)K.Outcrop ? 2f : (k == (int)K.Mesa || k == (int)K.Arch || k == (int)K.BonePile || k == (int)K.Skull || k == (int)K.Ribs) ? 0f : 1.5f;
                            go.transform.SetPositionAndRotation(new Vector3(p.x, y - (sink + (rocky || big ? 0.12f : 0.25f)) * scale - buried, p.y), Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 2f * tilt, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 2f * tilt));
                            go.transform.localScale = new Vector3(scale * (0.85f + 0.3f * (float)rng.NextDouble()), scale * (0.85f + 0.3f * (float)rng.NextDouble()), scale * (0.85f + 0.3f * (float)rng.NextDouble()));
                            if (k <= (int)K.Outcrop || big) ReseatOnFootprint(go, y - (sink + (rocky || big ? 0.12f : 0.25f)) * scale - buried, y);
                            float road = Distance(p);
                            if (road < ColliderRange && road > RoadClear + sp.r * scale * 0.5f && AddCollider(go, (K)k)) colliders++;
                            Add(placed, p, sp.r * scale); counts[k]++; total++;
                        }
                    }
                }
            }

            foreach (Transform kr in kindRoots) foreach (Transform c in kr) SetStatic(c.gameObject);
            var sb = new System.Text.StringBuilder();
            for (int k = 0; k < counts.Length; k++) sb.Append((K)k).Append('=').Append(counts[k]).Append(' ');
            Debug.Log("[DesertScatter] placed " + total + " instances (" + sb + ") colliders=" + colliders + " rejected=" + rejected);
        }

        private const float ChunkCell = 64f;

        /// <summary>
        /// Final pass (after every builder that prunes scatter by position): converts all collider-free scatter instances into <see cref="FragileCargo.Game.ScatterInstancer"/> batches
        /// (one transform list per kind x 64 m cell x mesh x materials, drawn GPU-instanced with shadows). GameObjects + MeshFilters + renderers were 78 % of the scene's objects and most
        /// of its size; merged-mesh copies were tried first and bloated the player by 0.7 GB. Instances with a collider stay individual.
        /// </summary>
        public static void Combine(Transform root)
        {
            Transform sc = root.Find("DesertScatter"); if (sc == null) return;
            var batches = new List<FragileCargo.Game.ScatterInstancer.Batch>(); var matsDone = new HashSet<Material>();
            int merged = 0;
            foreach (Transform kind in sc.Cast<Transform>().ToList())
            {
                var groups = new Dictionary<string, List<(Matrix4x4 m, Mesh mesh, Material[] mats, Bounds b)>>();
                var victims = new List<GameObject>();
                foreach (Transform t in kind)
                {
                    if (t.GetComponentInChildren<Collider>(true) != null || t.GetComponentInChildren<MeshRenderer>(true) == null) continue;
                    string cell = Mathf.FloorToInt(t.position.x / ChunkCell) + "_" + Mathf.FloorToInt(t.position.z / ChunkCell);
                    foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var mr = mf.GetComponent<MeshRenderer>(); if (mr == null || mf.sharedMesh == null) continue;
                        Material[] mats = mr.sharedMaterials; int subs = Mathf.Min(mf.sharedMesh.subMeshCount, mats.Length);
                        if (subs == 0) continue;
                        var sb = new System.Text.StringBuilder(cell).Append('|').Append(mf.sharedMesh.GetInstanceID());
                        for (int j = 0; j < subs; j++) sb.Append('|').Append(mats[j] == null ? 0 : mats[j].GetInstanceID());
                        string key = sb.ToString();
                        if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<(Matrix4x4, Mesh, Material[], Bounds)>();
                        l.Add((mf.transform.localToWorldMatrix, mf.sharedMesh, mats, mf.sharedMesh.bounds));
                    }

                    victims.Add(t.gameObject);
                }

                foreach (var kv in groups)
                    for (int from = 0; from < kv.Value.Count; from += 900)
                    {
                        int n = Mathf.Min(900, kv.Value.Count - from);
                        var b = new FragileCargo.Game.ScatterInstancer.Batch { Mesh = kv.Value[from].mesh, Materials = kv.Value[from].mats, Matrices = new Matrix4x4[n] };
                        Bounds wb = default; bool first = true;
                        for (int i = 0; i < n; i++)
                        {
                            var e = kv.Value[from + i]; b.Matrices[i] = e.m;
                            Vector3 c = e.b.center, ex = e.b.extents;
                            for (int cx = -1; cx <= 1; cx += 2) for (int cy = -1; cy <= 1; cy += 2) for (int cz = -1; cz <= 1; cz += 2)
                            {
                                Vector3 w = e.m.MultiplyPoint3x4(c + new Vector3(ex.x * cx, ex.y * cy, ex.z * cz));
                                if (first) { wb = new Bounds(w, Vector3.zero); first = false; } else wb.Encapsulate(w);
                            }
                        }

                        Mesh[] lods = DesertLods.Load(b.Mesh);
                        if (lods != null)   // Blender LOD1..3: per-instance switch distance from the mesh size x this instance's scale
                        {
                            b.Lods = lods; b.LodSwitch = new float[n * 3];
                            float msz = Mathf.Max(b.Mesh.bounds.size.x, Mathf.Max(b.Mesh.bounds.size.y, b.Mesh.bounds.size.z));
                            for (int i = 0; i < n; i++)
                            {
                                float isc = Mathf.Max(b.Matrices[i].GetColumn(0).magnitude, Mathf.Max(b.Matrices[i].GetColumn(1).magnitude, b.Matrices[i].GetColumn(2).magnitude));
                                for (int l = 0; l < 3; l++) b.LodSwitch[i * 3 + l] = DesertLods.SwitchDistance(msz * isc, DesertLods.Screen[l]);
                            }
                        }

                        b.Bounds = wb; batches.Add(b);
                        foreach (Material m in b.Materials) if (m != null && matsDone.Add(m)) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
                    }

                foreach (GameObject g in victims) { UnityEngine.Object.DestroyImmediate(g); merged++; }
            }

            // the individual (collider-bearing) instances left over: no build-time static batching, it would store a combined mesh copy of every one of them (~280 MB in the player)
            foreach (Transform kind in sc) foreach (Transform t in kind)
                foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.OccluderStatic);

            var host = new GameObject("DesertScatterInstanced");
            host.transform.SetParent(sc, false);
            host.AddComponent<FragileCargo.Game.ScatterInstancer>().Batches = batches.ToArray();
            Debug.Log("[DesertScatter] instanced " + merged + " instances in " + batches.Count + " batches");
        }

        /// <summary>Position-keyed multiplier (0..~2.2) for how crowded a spot is for kind k: smooth blobs ~150 m across, different per kind so groves, boulder fields and bare hardpan do not coincide.</summary>
        private static float ClumpField(Vector2 p, int k)
        {
            float n = VNoise(p.x / 150f, p.y / 150f, 200 + k * 3), m = VNoise(p.x / 55f, p.y / 55f, 300 + k);
            float v = Mathf.SmoothStep(0.25f, 0.75f, n);
            return Mathf.Lerp(0.05f, 2.2f, v) * (0.6f + 0.8f * m);
        }

        private static float VNoise(float x, float z, int seed)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z); float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            float H(int a, int b) { unchecked { uint h = (uint)(a * 374761393 + b * 668265263 + seed * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000; } }
            return Mathf.Lerp(Mathf.Lerp(H(xi, zi), H(xi + 1, zi), fx), Mathf.Lerp(H(xi, zi + 1), H(xi + 1, zi + 1), fx), fz);
        }

        private static Vector2 Gauss(System.Random r)
        {
            double u = 1.0 - r.NextDouble(), v = r.NextDouble();
            double m = Math.Sqrt(-2.0 * Math.Log(u));
            return new Vector2((float)(m * Math.Cos(Math.PI * 2 * v)), (float)(m * Math.Sin(Math.PI * 2 * v)));
        }

        /// <summary>FLOATFIX 2026-12-19: the ring sample in GroundMin uses the nominal footprint radius, but a non-uniformly scaled, randomly yawed arch/boulder is longer than that, so its low side floated up to 0.45 m whenever the random draw changed. After scaling, sample a grid over the real renderer bounds and push the model down so its seat is the lowest ground under it (never up).</summary>
        private static void ReseatOnFootprint(GameObject go, float seatY, float sampledGround)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            float low = float.MaxValue;
            for (int ix = -2; ix <= 2; ix++) for (int iz = -2; iz <= 2; iz++)
                low = Mathf.Min(low, DesertTerrain.Surface(b.center.x + ix * b.extents.x * 0.4f, b.center.z + iz * b.extents.z * 0.4f));
            if (low < sampledGround - 0.02f) { Vector3 q = go.transform.position; q.y -= sampledGround - low; go.transform.position = q; }
        }

        private static float GroundMin(Vector2 p, float r)
        {
            float y = DesertTerrain.Surface(p.x, p.y);
            y = Mathf.Min(y, DesertTerrain.Surface(p.x + r, p.y)); y = Mathf.Min(y, DesertTerrain.Surface(p.x - r, p.y));
            y = Mathf.Min(y, DesertTerrain.Surface(p.x, p.y + r)); y = Mathf.Min(y, DesertTerrain.Surface(p.x, p.y - r));
            return Mathf.Min(y, Mathf.Min(Mathf.Min(DesertTerrain.Surface(p.x + r, p.y + r), DesertTerrain.Surface(p.x - r, p.y - r)), Mathf.Min(DesertTerrain.Surface(p.x + r, p.y - r), DesertTerrain.Surface(p.x - r, p.y + r))));
        }

        /// <summary>Simple (primitive) colliders so a 4 m cactus 14 m off the road is not drive-through: boxes on rocks, capsules on trunks, mesh only for outcrops/mesas/arches (static). Skipped for ground cover.</summary>
        private static bool AddCollider(GameObject go, K k)
        {
            var mf = go.GetComponentInChildren<MeshFilter>();
            if (mf == null) return false;
            Bounds b = mf.sharedMesh.bounds;   // local to the mesh node; the model root carries the scale
            GameObject host = mf.gameObject;
            switch (k)
            {
                case K.Outcrop: case K.Mesa: case K.Arch:
                    host.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; return true;
                case K.Boulder:
                {
                    var bc = host.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = new Vector3(b.size.x * 0.8f, b.size.y * 0.85f, b.size.z * 0.8f); return true;
                }
                case K.Saguaro: case K.DeadTree: case K.Barrel: case K.Agave:
                {
                    var cc = host.AddComponent<CapsuleCollider>();
                    bool zUp = b.size.z > b.size.y;   // some FBX nodes keep Blender's Z-up local mesh with a rotated node
                    float h = zUp ? b.size.z : b.size.y, w = Mathf.Min(zUp ? b.size.y : b.size.z, b.size.x);
                    cc.direction = zUp ? 2 : 1; cc.center = b.center;
                    cc.radius = k == K.Saguaro ? 0.45f : (k == K.DeadTree ? 0.25f : Mathf.Clamp(w * 0.3f, 0.2f, 0.4f));
                    cc.height = Mathf.Max(h, cc.radius * 2f); return true;
                }
            }

            return false;
        }

        private static GameObject Instantiate(GameObject proto, Transform parent)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(proto, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            OwnAssets.ApplyRoleMaterials(go);
            return go;
        }

        private static void SetStatic(GameObject go)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
        }

        /// <summary>Control index nearest to a track sample, mapped to its beat.</summary>
        private static int BeatAt(int trackIndex)
        {
            Vector2 p = DesertLayout.Track[trackIndex]; int best = 0; float bd = float.MaxValue;
            for (int c = 0; c < DesertLayout.Control.Length; c++)
            {
                float d = (p - new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z)).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            // density columns exist for the first five beats + oasis: the crater city reuses the ruin-strewn rail-ruins column, the salt pan the bare salt-flat one
            DesertLayout.Beat b = DesertLayout.BeatOf(best);
            if (b == DesertLayout.Beat.SunkenCity) return (int)DesertLayout.Beat.RailRuins;
            if (b == DesertLayout.Beat.SaltPan) return (int)DesertLayout.Beat.SaltFlat;
            return b == DesertLayout.Beat.Oasis ? 5 : (int)b;
        }

        private static float OasisBoost(K k, Vector2 p)
        {
            float d = Vector2.Distance(p, new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z));
            return (k == K.Shrub || k == K.Skull || k == K.Ribs || k == K.DeadTree || k == K.Tuft || k == K.Clump) && d < 160f ? 2f : 1f;
        }

        private static Vector2[] KeepOut()
        {
            var l = new List<Vector2> { new Vector2(DesertLayout.BaseCamp.x, DesertLayout.BaseCamp.z), new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z) };
            foreach (int c in DesertLayout.CheckpointIndex) l.Add(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z));
            return l.ToArray();
        }

        private static float Distance(Vector2 p) { DesertLayout.NearestTrack(p, 400f, out float d, out _); return d; }

        private static bool Valid(Vector2 p, float radius, Vector2[] keep, Dictionary<long, List<Vector3>> placed)
        {
            if (p.x < DesertLayout.MinX + 60f || p.x > DesertLayout.MaxX - 60f || p.y < DesertLayout.MinZ + 60f || p.y > DesertLayout.MaxZ - 60f) return false;
            if (PyramidLayout.Metric(p.x, p.y) < PyramidLayout.OuterR + radius + 12f) return false;   // nothing scattered on or under the start pyramid
            if (DesertLayout.NearestTrack(p, (radius < 1.3f ? 8f : RoadClear) + radius, out _, out _)) return false;   // keeps the whole footprint off the corridor
            foreach (Vector2 k in keep) if ((p - k).sqrMagnitude < 45f * 45f) return false;
            if (DesertExtendBuild.Blocks(p)) return false;
            if (DesertSlapstick.GustBlocks(p, radius)) return false;   // BEAT2: keep the salt-gust road corridor, sails and plates clear
            if (DesertSlapstick.CausewayBlocks(p, radius)) return false;   // BEAT3: keep the causeway slabs, plates and gauges clear
            if (DesertSlapstick.AvenueBlocks(p, radius)) return false;   // WHEELART: keep the runaway-wheel alcove, run, channels and plates clear
            int cx = Mathf.FloorToInt(p.x / 12f), cz = Mathf.FloorToInt(p.y / 12f);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int z = cz - 1; z <= cz + 1; z++)
                    if (placed.TryGetValue(Key(x, z), out var list))
                        foreach (Vector3 q in list) if ((p - new Vector2(q.x, q.y)).sqrMagnitude < (radius + q.z) * (radius + q.z)) return false;
            return true;
        }

        private static void Add(Dictionary<long, List<Vector3>> placed, Vector2 p, float r)
        {
            long key = Key(Mathf.FloorToInt(p.x / 12f), Mathf.FloorToInt(p.y / 12f));
            if (!placed.TryGetValue(key, out var l)) placed[key] = l = new List<Vector3>();
            l.Add(new Vector3(p.x, p.y, r));
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        private static float Slope(Vector2 p, float d)
        {
            float hx = DesertTerrain.Surface(p.x + d, p.y) - DesertTerrain.Surface(p.x - d, p.y), hz = DesertTerrain.Surface(p.x, p.y + d) - DesertTerrain.Surface(p.x, p.y - d);
            return Mathf.Sqrt(hx * hx + hz * hz) / (2f * d);
        }
    }
}
