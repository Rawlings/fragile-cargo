using System;
using System.Collections.Generic;
using System.IO;
using FishNet.Object;
using FragileCargo.Core.Level;
using FragileCargo.Core.Mounts;
using FragileCargo.Game.Art;
using FragileCargo.Networking;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Loot workstream: building materials EVERYWHERE along the 3.6 km route. <c>Build(root)</c> (call once from the scene builder, after terrain, camps, challenges and
    /// bridges exist) (1) bakes one networked pile prefab per item type (three size tiers of real props / textured shapes plus a small ground glow), registered with FishNet,
    /// (2) places 200-250 piles deterministically (camps, caches every 80-120 m, building supplies around every challenge and crossing, loose planks and logs, bonus
    /// crates, a gap-fill pass so something is always in view) and (3) adds the scene object "Loot" with the <see cref="LootPlan"/>, the host's <see cref="LootSpawner"/>
    /// and the client's <see cref="WorldItemUse"/>. Art is rebuilt only when <see cref="ArtVersion"/> changes or LOOT_REBUILD=1.
    /// </summary>
    public static partial class LevelLoot
    {
        private const int ArtVersion = 9;
        private const int Seed = 20261212;
        private const string ArtDir = "Assets/_Project/Art/Loot/";
        private const string PrefabDir = "Assets/_Project/Prefabs/Loot/";
        private const string CampTex = "Assets/_Project/Art/Camps/Textures/";
        private const string TerrTex = "Assets/_Project/Art/Terrain/Textures/";

        // [LOOT_COUNTS] base (cache) count range per item, camps use x2.5
        private static readonly int[,] BaseCount =
        {
            { 8, 16 }, { 4, 9 }, { 5, 10 }, { 6, 12 }, { 8, 18 }, { 20, 50 }, { 4, 8 }, { 3, 7 }, { 3, 6 }, { 8, 16 },
            { 3, 7 }, { 2, 5 }, { 4, 9 }, { 6, 12 }, { 10, 22 }, { 6, 12 }, { 3, 6 }, { 2, 4 }, { 2, 4 },
        };

        private static readonly int[] CacheBag = { LootCatalog.Barrel, LootCatalog.Tyre, LootCatalog.Tarp, LootCatalog.Sandbag, LootCatalog.GasCan, LootCatalog.Wheel, LootCatalog.Cable,
            LootCatalog.Pipe, LootCatalog.Bamboo, LootCatalog.VineRope, LootCatalog.Canvas, LootCatalog.Crate, LootCatalog.ToolKit, LootCatalog.ScrapMetal, LootCatalog.NailsBolts };

        private static ILevel _level;
        private static Func<Vector2, float, bool> _reject;   // level-specific rejection (x,z + ground height)
        private static float _maxRise = 1.8f, _maxSlope = 0.9f;
        private static int[] _campExtras; // optional per-level extras for the camp stockpiles (null = the jungle set)
        private static List<LootSpec> _specs;
        private static System.Random _rng;
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        // ================================================================ entry point

        /// <summary>Builds prefabs (if needed), places the piles and creates the "Loot" object under <paramref name="root"/>.</summary>
        public static void Build(Transform root, ILevel level)
        {
            _level = level;
            Directory.CreateDirectory(ArtDir + "Materials");
            Directory.CreateDirectory(ArtDir + "Meshes");
            Directory.CreateDirectory(PrefabDir);
            NetworkObject[] prefabs = BuildPrefabs();
            NetworkObject[] mountPrefabs = BuildMountPrefabs();

            _specs = new List<LootSpec>();
            _rng = new System.Random(Seed);
            Physics.SyncTransforms();
            PlaceAll();

            var go = new GameObject("Loot");
            go.transform.SetParent(root, false);
            var plan = go.AddComponent<LootPlan>();
            plan.Specs = _specs.ToArray();
            var spawner = go.AddComponent<LootSpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("_plan").objectReferenceValue = plan;
            SerializedProperty list = so.FindProperty("_prefabs");
            list.arraySize = prefabs.Length;
            for (int i = 0; i < prefabs.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
            SerializedProperty mlist = so.FindProperty("_mountPrefabs");
            mlist.arraySize = mountPrefabs.Length;
            for (int i = 0; i < mountPrefabs.Length; i++) mlist.GetArrayElementAtIndex(i).objectReferenceValue = mountPrefabs[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            go.AddComponent<WorldItemUse>();
            go.AddComponent<MountPickupUse>();
            Report();
            var planLines = new List<string>();
            for (int i = 0; i < _specs.Count; i++)
            {
                LootSpec q = _specs[i];
                planLines.Add(i + " " + q.Kind + " " + (q.Kind == LootKind.Mount ? MountMask.Name((MountId)q.Item) : LootCatalog.Describe(q.Item, q.Count)) + " s=" + q.S.ToString("F0") + " pos " + q.Position.x.ToString("F1") + " " + q.Position.y.ToString("F1") + " " + q.Position.z.ToString("F1") + " yaw " + q.Yaw.ToString("F0"));
            }
            File.WriteAllLines("Logs/loot_plan.txt", planLines);
            if (Environment.GetEnvironmentVariable("LOOT_PREVIEW") == "1") BuildPreview(go.transform, prefabs);
        }

        /// <summary>Look-tool only (LOOT_PREVIEW=1): static copies of every pile so editor stills show them (the real piles are spawned by the host at runtime).</summary>
        private static void BuildPreview(Transform parent, NetworkObject[] prefabs)
        {
            var group = new GameObject("LootPreview").transform;
            group.SetParent(parent, false);
            var lines = new List<string>();
            for (int i = 0; i < _specs.Count; i++)
            {
                LootSpec sp = _specs[i];
                if (sp.Kind == LootKind.Mount) continue; // mount pickups build their model at runtime
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[sp.Item].gameObject, group);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.transform.SetPositionAndRotation(sp.Position, Quaternion.Euler(0f, sp.Yaw, 0f));
                int tier = LootCatalog.Tier(sp.Count);
                for (int t = 0; t < LootArt.TierCount; t++) inst.transform.Find("Tier" + t).gameObject.SetActive(t == tier);
                Object.DestroyImmediate(inst.GetComponent<WorldItem>());
                Object.DestroyImmediate(inst.GetComponent<NetworkObject>());
                lines.Add(i + " " + sp.Kind + " " + LootCatalog.Describe(sp.Item, sp.Count) + " s=" + sp.S.ToString("F0") + " pos " + sp.Position.x.ToString("F1") + " " + sp.Position.y.ToString("F1") + " " + sp.Position.z.ToString("F1") + " yaw " + sp.Yaw.ToString("F0"));
            }

            File.WriteAllLines("Logs/loot_plan.txt", lines);
        }

        [MenuItem("Fragile Cargo/Level/Rebuild Loot Art")]
        private static void ForceArt()
        {
            Environment.SetEnvironmentVariable("LOOT_REBUILD", "1");
            BuildPrefabs();
            Environment.SetEnvironmentVariable("LOOT_REBUILD", null);
        }

        // ================================================================ placement

        private struct Frame { public Vector2 P, T, R; public float S; }

        private static Frame At(float s)
        {
            s = Mathf.Clamp(s, 1f, _level.TrackLength - 1f);
            float[] arc = _level.TrackArc;
            int lo = 0, hi = arc.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (arc[mid] <= s) lo = mid; else hi = mid; }
            Vector2 a = _level.Track[lo], b = _level.Track[hi];
            Vector2 p = Vector2.Lerp(a, b, Mathf.InverseLerp(arc[lo], arc[hi], s)), t = (b - a).normalized;
            return new Frame { P = p, T = t, R = new Vector2(t.y, -t.x), S = s };
        }

        private static float R(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

        private static int Count(int item, float mult, bool loose = false)
        {
            if (loose) return _rng.Next(2, 6);
            int lo = BaseCount[item, 0], hi = BaseCount[item, 1];
            return Mathf.Max(1, Mathf.RoundToInt(R(lo, hi) * mult));
        }

        /// <summary>Tries a few jittered spots around (s, lat); accepts the first on solid dry ground clear of colliders and other piles.</summary>
        private static bool TryAdd(float s, float lat, int item, int count, LootKind kind, float fwdJit = 6f, float minSpacing = 4f)
        {
            if (count <= 0) count = Count(item, 1.3f); // 0 = roll the count from the item's cache table
            int tier = LootCatalog.Tier(count);
            float clear = tier == 0 ? 0.9f : tier == 1 ? 1.4f : 1.9f;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                float ss = s + (attempt == 0 ? 0f : R(-fwdJit, fwdJit) * (1f + attempt * 0.25f));
                float side = Mathf.Sign(lat) * (attempt % 5 == 4 ? -1f : 1f);
                float l = Mathf.Abs(lat) + (attempt == 0 ? 0f : R(0f, 1.5f) * attempt * 0.4f);
                Frame f = At(ss);
                Vector2 q = f.P + f.R * (side * l);
                float h = _level.HeightAt(q.x, q.y);
                if (!_level.NearestTrack(q, 40f, out float trackDist, out int idx)) continue;
                if (trackDist < Mathf.Max(5.3f, _level.TrackWidth * 0.5f + 0.8f) + clear * 0.4f) continue; // keep the road corridor itself free
                if (Mathf.Abs(h - _level.TrackElev[idx]) > _maxRise) continue; // ravine, bank, water
                if (h < _level.WaterY + 0.6f) continue;
                if (_reject != null && _reject(q, h)) continue; // level-specific no-go areas (the Amazon river)
                if (Mathf.Abs(_level.HeightAt(q.x + 1.3f, q.y) - h) > _maxSlope || Mathf.Abs(_level.HeightAt(q.x, q.y + 1.3f) - h) > _maxSlope ||
                    Mathf.Abs(_level.HeightAt(q.x - 1.3f, q.y) - h) > _maxSlope || Mathf.Abs(_level.HeightAt(q.x, q.y - 1.3f) - h) > _maxSlope) continue;
                var pos = new Vector3(q.x, h + 0.03f, q.y);
                if (Blocked(pos, clear)) continue;
                bool crowded = false;
                for (int i = 0; i < _specs.Count && !crowded; i++)
                {
                    float dx = _specs[i].Position.x - pos.x, dz = _specs[i].Position.z - pos.z;
                    crowded = dx * dx + dz * dz < (minSpacing + clear) * (minSpacing + clear);
                }

                if (crowded) continue;
                float yaw = Mathf.Atan2(f.T.x, f.T.y) * Mathf.Rad2Deg + R(-35f, 35f);
                _specs.Add(new LootSpec { Position = pos, Yaw = yaw, Item = (byte)item, Count = (ushort)count, Kind = kind, S = ss });
                return true;
            }

            return false;
        }

        private static readonly Collider[] Hits = new Collider[16];

        private static bool Blocked(Vector3 pos, float radius)
        {
            int n = Physics.OverlapSphereNonAlloc(pos + Vector3.up * (0.25f + radius), radius * 0.85f, Hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Hits[i] is TerrainCollider) continue;
                return true;
            }

            return false;
        }

        /// <summary>Arc length (m) along the track of the point nearest world (x, z).</summary>
        private static float ArcOf(float x, float z)
        {
            _level.NearestTrack(new Vector2(x, z), 400f, out _, out int idx);
            return _level.TrackArc[idx];
        }

        /// <summary>Shared rules for every level: camps hold the big stockpiles, every crossing gets supplies at both approaches, then the level adds its own beats and mounts.</summary>
        private static void PlaceAll()
        {
            int[] must = { LootCatalog.Plank, LootCatalog.LongPlank, LootCatalog.Log, LootCatalog.Rope, LootCatalog.ScrapMetal, LootCatalog.NailsBolts };
            bool jungle = _level is AmazonLevel;
            _campExtras = jungle ? null : DesertExtras;           // camp extras per level flavour
            _maxRise = jungle ? 1.8f : 4.5f;                       // open dunes rise and fall beside the road; the wadi trench (6.5 m deep) is still refused
            _maxSlope = jungle ? 0.9f : 1.1f;
            if (!jungle) _reject = (q, h) => SummitClear.Contains(q.x, h, q.y);   // owner 2026-12-18: no loot on the start plateau; Base Camp's stock stands at the first roadside spot outside it
            PlaceCamps(must);
            PlaceCrossings();
            switch (_level)
            {
                case AmazonLevel _: PlaceAmazon(); break;
                default: PlaceDesert(); break;
            }

            _reject = null;
            _specs.Sort((a, b) => a.S.CompareTo(b.S));
        }


        private static void PlaceCamps(int[] must)
        {
            // ---- camps: the big stockpiles (Base Camp = the starting stock)
            var camps = new List<float> { 0f };
            foreach (Vector3 cp in _level.Checkpoints) camps.Add(ArcOf(cp.x, cp.z));
            for (int c = 0; c < camps.Count; c++)
            {
                int target = c == 0 ? 14 : 11, placed = 0;
                var items = new List<int>(must);
                int[] extras = _campExtras ?? new[] { LootCatalog.Barrel, LootCatalog.Tyre, LootCatalog.Tarp, LootCatalog.Sandbag, LootCatalog.GasCan, LootCatalog.Pipe, LootCatalog.Crate, LootCatalog.Wheel, LootCatalog.Bamboo, LootCatalog.Cable, LootCatalog.ToolKit, LootCatalog.VineRope, LootCatalog.Canvas };
                Shuffle(extras);
                for (int i = 0; items.Count < target && i < extras.Length; i++) items.Add(extras[i]);
                float baseS = Mathf.Max(camps[c], c == 0 ? 6f : 0f);
                if (c == 0 && !(_level is AmazonLevel)) baseS = Mathf.Max(baseS, _level.TrackArc[Mathf.Min(DesertLayout.SpiralCount + 8, _level.TrackArc.Length - 1)]);   // pyramid terraces are solid mesh (nothing passes Blocked there): the stock stands at the pyramid foot, outside the plaza
                foreach (int item in items)
                {
                    for (int tryN = 0; tryN < 30; tryN++)
                    {
                        float lat = (_rng.Next(2) == 0 ? -1f : 1f) * R(7.5f, 19f);
                        if (TryAdd(baseS + R(-26f, 26f), lat, item, Count(item, 2.5f), LootKind.Camp, 3f, 5f)) { placed++; break; }
                    }
                }

                Debug.Log("[LOOT] camp " + c + " (s=" + camps[c].ToString("F0") + "): " + placed + "/" + items.Count + " piles");
            }

        }

        private static void PlaceCrossings()
        {
            // ---- crossings: supplies at both approaches
            for (int i = 0; i < _level.Crossings.Length; i++)
            {
                float cs = ArcOf(_level.Crossings[i].Center.x, _level.Crossings[i].Center.y);
                float lip = _level.Crossings[i].LipHalf + 7f;
                foreach (float dir in new[] { -1f, 1f })
                {
                    TryAdd(cs + dir * lip, 6.2f * dir, LootCatalog.Plank, Count(LootCatalog.Plank, 1.6f * LootCatalog.GapLootMultiplier), LootKind.Bridge, 5f);
                    TryAdd(cs + dir * (lip + 9f), -6.4f * dir, LootCatalog.Log, Count(LootCatalog.Log, 1.5f * LootCatalog.GapLootMultiplier), LootKind.Bridge, 5f);
                    TryAdd(cs + dir * (lip + 3f), -6.8f * dir, LootCatalog.Rope, Count(LootCatalog.Rope, 1.5f * LootCatalog.GapLootMultiplier), LootKind.Bridge, 5f);
                    TryAdd(cs + dir * (lip + 15f), 6.6f * dir, LootCatalog.LongPlank, Count(LootCatalog.LongPlank, 1.5f * LootCatalog.GapLootMultiplier), LootKind.Bridge, 5f);
                }
            }

        }

        private static void PlaceMount(MountId id, float s, float[] lats)
        {
            foreach (float ds in new[] { 0f, -40f, 40f, -80f, 80f, -130f, 130f, -200f })
                foreach (float lat in lats)
                {
                    if (TryAdd(s + ds, lat, (int)id, 12, LootKind.Mount, 10f, 8f)) { Debug.Log("[LOOT] mount " + id + " at s=" + _specs[_specs.Count - 1].S.ToString("F0") + " lat " + lat); return; }
                }

            Debug.LogError("[LOOT] could not place mount " + id + " near s=" + s);
        }

        private static void Shuffle(int[] a)
        {
            for (int i = a.Length - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                int t = a[i]; a[i] = a[j]; a[j] = t;
            }
        }

        private static void Report()
        {
            var perKind = new int[Enum.GetValues(typeof(LootKind)).Length];
            var perItem = new int[LootCatalog.Count];
            float maxGap = 0f, prev = 0f;
            long total = 0;
            foreach (LootSpec sp in _specs)
            {
                perKind[(int)sp.Kind]++;
                if (sp.Kind == LootKind.Mount) continue;
                perItem[sp.Item]++;
                total += sp.Count;
                maxGap = Mathf.Max(maxGap, sp.S - prev);
                prev = sp.S;
            }

            maxGap = Mathf.Max(maxGap, _level.TrackLength - prev);
            string kinds = "";
            for (int i = 0; i < perKind.Length; i++) kinds += (LootKind)i + "=" + perKind[i] + " ";
            Debug.Log("[LOOT] piles=" + _specs.Count + " items=" + total + " maxGap=" + maxGap.ToString("F0") + "m " + kinds);
            string items = "";
            for (int i = 0; i < perItem.Length; i++) items += LootCatalog.Ids[i] + "=" + perItem[i] + " ";
            Debug.Log("[LOOT] per item: " + items);
        }

        // ================================================================ art + prefabs

        private static Material Mat(string key, string tex, Color tint, float smooth = 0.15f, float tiling = 1f)
        {
            string path = ArtDir + "Materials/Loot_" + key + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Loot_" + key };
                AssetDatabase.CreateAsset(m, path);
            }

            var texture = tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(tex) : null;
            m.SetTexture("_BaseMap", texture);
            m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            var normal = tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(tex.Replace("_diff.jpg", "_nor.jpg")) : null;
            if (normal != null && tex.EndsWith("_diff.jpg"))
            {
                var imp = AssetImporter.GetAtPath(tex.Replace("_diff.jpg", "_nor.jpg")) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", new Vector2(tiling, tiling));
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }

            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void MakeMaterials()
        {
            Mats.Clear();
            Mats["wood"] = Mat("wood", CampTex + "raw_plank_wall_diff.jpg", new Color(1f, 0.92f, 0.8f), 0.1f, 0.5f);
            Mats["bark"] = Mat("bark", CampTex + "bark_brown_01_diff.jpg", new Color(1f, 0.92f, 0.8f), 0.1f, 1.2f);
            Mats["iron"] = Mat("iron", CampTex + "corrugated_iron_diff.jpg", new Color(0.56f, 0.32f, 0.19f), 0.25f, 1.6f);   // was 0.85/0.55/0.38 on a pale galvanised photo: the scrap heap read as a white slab
            Mats["ironGrey"] = Mat("ironGrey", CampTex + "corrugated_iron_diff.jpg", new Color(0.38f, 0.39f, 0.38f), 0.35f, 1.6f);
            Mats["orange"] = Mat("orange", CampTex + "hessian_380_diff.jpg", new Color(1f, 0.5f, 0.12f), 0.1f, 2f);
            Mats["tan"] = Mat("tan", CampTex + "hessian_380_diff.jpg", new Color(0.95f, 0.8f, 0.55f), 0.1f, 2f);
            Mats["green"] = Mat("green", CampTex + "hessian_380_diff.jpg", new Color(0.42f, 0.58f, 0.26f), 0.1f, 2f);
            Mats["rubber"] = Mat("rubber", TerrTex + "Rock_D.jpg", new Color(0.2f, 0.2f, 0.2f), 0.12f);
            Mats["black"] = Mat("black", TerrTex + "Rock_D.jpg", new Color(0.14f, 0.13f, 0.12f), 0.2f);
            Mats["red"] = Mat("red", CampTex + "corrugated_iron_diff.jpg", new Color(0.85f, 0.16f, 0.1f), 0.4f, 1.6f);
            Mats["yellow"] = Mat("yellow", CampTex + "corrugated_iron_diff.jpg", new Color(1f, 0.74f, 0.14f), 0.3f, 1.6f);
            Mats["bamboo"] = Mat("bamboo", CampTex + "bark_brown_01_diff.jpg", new Color(1f, 0.95f, 0.5f), 0.3f, 1.5f);
            AssetDatabase.SaveAssets();
        }

        private static Material Persist(Material m)
        {
            if (m == null || AssetDatabase.Contains(m)) return m;
            string path = ArtDir + "Materials/Flat_" + ColorUtility.ToHtmlStringRGB(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.grey) + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var copy = new Material(m) { name = Path.GetFileNameWithoutExtension(path), hideFlags = HideFlags.None };
            AssetDatabase.CreateAsset(copy, path);
            return copy;
        }

        private static NetworkObject[] BuildPrefabs()
        {
            string marker = ArtDir + "version.txt";
            bool force = Environment.GetEnvironmentVariable("LOOT_REBUILD") == "1";
            bool current = File.Exists(marker) && File.ReadAllText(marker).Trim() == ArtVersion.ToString();
            var result = new NetworkObject[LootCatalog.Count];
            if (!force && current)
            {
                bool all = true;
                for (int i = 0; i < result.Length; i++)
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(i));
                    result[i] = go != null ? go.GetComponent<NetworkObject>() : null;
                    all &= result[i] != null;
                }

                if (all) return result;
            }

            MakeMaterials();
            Material ringMat = FxMaterial("loot_ring_fx", "FragileCargo/LootRing", new Color(1f, 0.78f, 0.32f, 1f), 0.55f);
            Material beamMat = FxMaterial("loot_beam_fx", "FragileCargo/LootBeam", new Color(1f, 0.82f, 0.40f, 1f), 0.9f);
            Mesh ringMesh = SaveMesh(RingMesh(), "Ring");
            Mesh beamMesh = SaveMesh(BeamMesh(), "Beam");
            Func<string, Material> mat = key => Mats.TryGetValue(key, out Material m) ? m : null;
            Func<string, GameObject> prop = n => AmazonPropKit.IsKit(n) ? AmazonPropKit.Spawn(n) : (VendorProps.Available ? VendorProps.Spawn(n) : null);

            for (int item = 0; item < LootCatalog.Count; item++)
            {
                var root = new GameObject("WorldItem_" + LootCatalog.Ids[item].Replace(" ", "").Replace("&", "And"));
                var tiers = new GameObject[LootArt.TierCount];
                for (int tier = 0; tier < LootArt.TierCount; tier++)
                {
                    var t = new GameObject("Tier" + tier);
                    t.transform.SetParent(root.transform, false);
                    try { LootArt.Build(item, tier, t.transform, mat, prop); }
                    catch (Exception e) { Debug.LogError("[LOOT] art " + LootCatalog.Ids[item] + " tier " + tier + ": " + e); }
                    Bake(t.transform, LootCatalog.Ids[item] + "_t" + tier);
                    tiers[tier] = t;
                }

                var ring = new GameObject("Ring");
                ring.transform.SetParent(root.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                ring.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                var rr = ring.AddComponent<MeshRenderer>();
                rr.sharedMaterial = ringMat;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rr.receiveShadows = false;

                var beam = new GameObject("Beam");
                beam.transform.SetParent(root.transform, false);
                beam.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                beam.transform.localScale = new Vector3(1.5f, 9f, 1f);   // width, height (the shader turns it to face the camera)
                beam.AddComponent<MeshFilter>().sharedMesh = beamMesh;
                var br = beam.AddComponent<MeshRenderer>();
                br.sharedMaterial = beamMat;
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                br.receiveShadows = false;

                root.AddComponent<NetworkObject>();
                var wi = root.AddComponent<WorldItem>();
                var so = new SerializedObject(wi);
                so.FindProperty("_itemIndex").intValue = item;
                so.FindProperty("_glow").objectReferenceValue = ring.transform;
                SerializedProperty list = so.FindProperty("_tiers");
                list.arraySize = tiers.Length;
                for (int i = 0; i < tiers.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = tiers[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(item));
                result[item] = prefab.GetComponent<NetworkObject>();
                Object.DestroyImmediate(root);
            }

            File.WriteAllText(marker, ArtVersion.ToString());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Utility/Refresh Default Prefabs");
            AssetDatabase.SaveAssets();
            var dpo = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            for (int item = 0; item < result.Length; item++)
            {
                bool registered = false;
                for (int i = 0; dpo != null && i < dpo.GetObjectCount(); i++) registered |= dpo.GetObject(true, i) == result[item];
                if (!registered) Debug.LogError("[LOOT] prefab " + LootCatalog.Ids[item] + " is not registered in DefaultPrefabObjects; clients could not spawn it.");
            }

            return result;
        }

        private static string MountPrefabPath(MountId id) => PrefabDir + "MountPickup_" + id + ".prefab";

        /// <summary>One small NetworkObject prefab per <see cref="MountId"/> (id + model script only: the model is built in code at runtime) plus the MountConfig asset if missing.</summary>
        private static NetworkObject[] BuildMountPrefabs()
        {
            const string cfgDir = "Assets/_Project/ScriptableObjects/Resources/Mounts";
            if (AssetDatabase.LoadAssetAtPath<MountConfig>(cfgDir + "/MountConfig.asset") == null)
            {
                Directory.CreateDirectory(cfgDir);
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MountConfig>(), cfgDir + "/MountConfig.asset");
            }

            var result = new NetworkObject[MountMask.Count];
            bool created = false;
            for (int i = 0; i < result.Length; i++)
            {
                var id = (MountId)i;
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(MountPrefabPath(id));
                if (existing != null && existing.GetComponent<NetworkObject>() != null) { result[i] = existing.GetComponent<NetworkObject>(); continue; }
                var root = new GameObject("MountPickup_" + id);
                root.AddComponent<NetworkObject>();
                var pickup = root.AddComponent<MountPickup>();
                var so = new SerializedObject(pickup);
                so.FindProperty("_mount").intValue = i;
                so.ApplyModifiedPropertiesWithoutUndo();
                var art = root.AddComponent<MountPickupArt>();
                var so2 = new SerializedObject(art);
                so2.FindProperty("_mount").intValue = i;
                so2.ApplyModifiedPropertiesWithoutUndo();
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, MountPrefabPath(id));
                result[i] = prefab.GetComponent<NetworkObject>();
                Object.DestroyImmediate(root);
                created = true;
            }

            if (created)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Utility/Refresh Default Prefabs");
                AssetDatabase.SaveAssets();
            }

            var dpo = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            for (int i = 0; i < result.Length; i++)
            {
                bool registered = false;
                for (int k = 0; dpo != null && k < dpo.GetObjectCount(); k++) registered |= dpo.GetObject(true, k) == result[i];
                if (!registered) Debug.LogError("[LOOT] mount prefab " + (MountId)i + " is not registered in DefaultPrefabObjects; clients could not spawn it.");
            }

            return result;
        }

        private static string PrefabPath(int item) => PrefabDir + "WorldItem_" + LootCatalog.Ids[item].Replace(" ", "").Replace("&", "And") + ".prefab";

        /// <summary>Merges every renderer under a tier into one mesh per material (saved as assets), deleting the parts.</summary>
        private static void Bake(Transform tier, string name)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var order = new List<Material>();
            Matrix4x4 toTier = tier.worldToLocalMatrix;
            foreach (MeshFilter mf in tier.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || mf.sharedMesh == null) continue;
                Material[] ms = r.sharedMaterials;
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                {
                    Material m = Persist(ms[Mathf.Min(s, ms.Length - 1)]);
                    if (m == null) continue;
                    if (!groups.TryGetValue(m, out List<CombineInstance> list)) { groups[m] = list = new List<CombineInstance>(); order.Add(m); }
                    list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = toTier * mf.transform.localToWorldMatrix });
                }
            }

            for (int i = tier.childCount - 1; i >= 0; i--) Object.DestroyImmediate(tier.GetChild(i).gameObject);
            int k = 0;
            foreach (Material m in order)
            {
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = "Loot_" + name + "_" + k };
                mesh.CombineMeshes(groups[m].ToArray(), true, true);
                mesh.RecalculateBounds();
                Mesh saved = SaveMesh(mesh, name + "_" + k);
                var part = new GameObject("Mesh" + k);
                part.transform.SetParent(tier, false);
                part.AddComponent<MeshFilter>().sharedMesh = saved;
                part.AddComponent<MeshRenderer>().sharedMaterial = m;
                k++;
            }
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = ArtDir + "Meshes/Loot_" + name.Replace(" ", "").Replace("&", "And") + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) { EditorUtility.CopySerialized(mesh, old); EditorUtility.SetDirty(old); return old; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh BeamMesh()
        {
            var mesh = new Mesh { name = "LootBeam" };
            mesh.vertices = new[] { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(0.5f, 1, 0), new Vector3(-0.5f, 1, 0) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1f, 1.2f));   // the shader swings the quad round: keep it from culling early
            return mesh;
        }

        private static Material FxMaterial(string name, string shader, Color colour, float intensity)
        {
            string path = ArtDir + "Materials/Loot_" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find(shader);
            if (m == null) { m = new Material(sh) { name = "Loot_" + name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_Color", colour);
            m.SetFloat("_Intensity", intensity);
            m.renderQueue = 3000;
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Mesh RingMesh()
        {
            var mesh = new Mesh { name = "LootRing" };
            const float h = 1.1f; // a small ground glow, not a landmark
            mesh.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(h, 0, h), new Vector3(-h, 0, h) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }; // both windings: visible from either side without relying on Cull Off
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Texture2D MakeGradient(string name, bool radial)
        {
            string path = ArtDir + "loot_" + name + ".png";
            int w = radial ? 64 : 32, h = radial ? 64 : 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h;
                    float g;
                    if (radial)
                    {
                        float d = Mathf.Sqrt(u * u + (v * 2f - 1f) * (v * 2f - 1f));
                        g = Mathf.Clamp01(1f - d);
                        g = g * g * 0.55f + Mathf.Exp(-Mathf.Pow((d - 0.78f) * 9f, 2f)) * 0.5f;
                    }
                    else g = Mathf.Pow(1f - v, 1.7f) * (1f - u * u) * 0.9f;
                    g = Mathf.Clamp01(g);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, g)); // plain alpha blend: white, the shape lives in alpha
                }

            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = false;
                imp.sRGBTexture = false;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material GlowMaterial(Texture2D tex, Color tint)
        {
            string path = ArtDir + "Materials/Loot_" + tex.name + "_fx.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Loot_" + tex.name + "_fx" };
                AssetDatabase.CreateAsset(m, path);
            }

            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_DstBlend", 10f);
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 2f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
