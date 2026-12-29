using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Level-2 delivery destination (workstream B, 2026-12-13): a real oasis instead of a flat pad. An elliptical basin is carved into the baked terrain beside the road
    /// end (never inside <see cref="DesertLayout.PadRadius"/> of the pad), water sits in it (Blender pool surface), palms and reeds ring it, the delivery pad is a soft-edged
    /// packed-earth patch painted into the terrain splat map (no rectangle) plus a loose ring of flagstones, a landmark sandstone gate straddles the last stretch of road,
    /// and a small market (tent, stalls, hut, crates, barrels) sits beside the pad. All placement is seeded and snapped to the carved ground; only the gate and the hut get static
    /// mesh colliders, all >= 7 m off the road axis. Models come from Tools/blender/props_oasis.py.
    /// </summary>
    public static class DesertOasis
    {
        private const int Seed = 20261214;
        private const float PoolForward = 50f, PoolSide = 8f, RadA = 16f, RadB = 11f, WaterDrop = 1.2f;   // pool centre = Delivery + dir*PoolForward + side*PoolSide; ellipse radii (m)
        private const float MeshScale = 1.3f;
        private static Vector2 _center, _major, _minor;
        private static float _waterY;
        private static bool _ready;
        private static int _nl = 5, _lG = 3, _lW = 4, _lG2 = 5;

        internal static Vector2 PondCenter { get { Init(); return _center; } }
        internal static float PondWaterY { get { Init(); return _waterY; } }

        private static void Init()
        {
            if (_ready) return;
            Vector2 d = new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z);
            Vector2 dir = PlaceDir();
            Vector2 side = new Vector2(-dir.y, dir.x);
            _center = d + dir * PoolForward + side * PoolSide;
            _major = side; _minor = dir;
            _waterY = DesertHeight.Height(_center.x, _center.y) - WaterDrop;
            _ready = true;
        }

        /// <summary>Direction of the last stretch of road (towards the pad).</summary>
        internal static Vector2 PlaceDir()
        {
            int n = DesertLayout.Track.Length;
            return (DesertLayout.Track[n - 1] - DesertLayout.Track[n - 9]).normalized;
        }

        private static float E(float x, float z)
        {
            Vector2 q = new Vector2(x, z) - _center;
            float u = Vector2.Dot(q, _major) / RadA, v = Vector2.Dot(q, _minor) / RadB;
            return Mathf.Sqrt(u * u + v * v);
        }

        /// <summary>DesertHeight with the basin applied: water-line at e = 1, bank rising to the dune over e 1..2.3.</summary>
        internal static float CarvedHeight(float x, float z)
        {
            float h = DesertHeight.Height(x, z);
            if (!_ready) Init();
            float e = E(x, z);
            if (e >= 2.3f) return h;
            float bank = Mathf.Lerp(Mathf.Max(h, _waterY + 0.35f), h, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - 1.2f) / 1.1f)));   // VEGIN: where the dune sits below the bank (the road side) the bank used to end in a hard 2 m step at e = 2.3, a sawtooth cliff in des_delivery / oasis_gate; it now melts into the dune
            float inner = _waterY - 1.5f * (1f - Mathf.Min(e, 1f) * Mathf.Min(e, 1f));
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - 0.9f) / 1.4f));
            return Mathf.Lerp(inner, e < 1f ? Mathf.Min(h, inner) : bank, k);
        }

        public static void Build(Transform root)
        {
            Init();
            Terrain terrain = root.GetComponentInChildren<Terrain>();
            if (terrain == null) { Debug.LogWarning("[DesertOasis] no terrain under root"); return; }
            CarveAndPaint(terrain);
            var oasis = new GameObject("DesertOasis").transform; oasis.SetParent(root, false);
            var rng = new System.Random(Seed);
            Vector2 pad = new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z);
            Vector2 dir = PlaceDir(), side = new Vector2(-dir.y, dir.x);
            var taken = new List<Vector3>();   // (x, z, radius)

            // water
            BuildWater(oasis);

            int palms = 0, reeds = 0, stones = 0, props = 0;
            // VEG: reserve the delivery-gate footprint BEFORE the random palms, so no crown is ever seen pasted over / through the lintel; the gate gets its own rooted palms below
            Vector2 gatePre = pad - dir * 22f; DesertPlace.TrackDir(gatePre, out Vector2 gateOn);
            taken.Add(new Vector3(gateOn.x, gateOn.y, 17f));
            // palms: ring around the pool, off the pad and the road
            string[] palmNames = { "Own_Desert_Palm_01", "Own_Desert_Palm_02", "Own_Desert_PalmCluster_01", "Own_Desert_Palm_01", "Own_Desert_Palm_02" };
            for (int i = 0; i < 220 && palms < 30; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, e = Mathf.Lerp(1.1f, 1.55f, (float)rng.NextDouble() * (float)rng.NextDouble() + 0f);
                Vector2 p = _center + _major * Mathf.Cos(a) * RadA * e + _minor * Mathf.Sin(a) * RadB * e;
                if (!Free(p, 2.6f, taken, pad, 22f)) continue;
                string n = palmNames[rng.Next(palmNames.Length)];
                float sc = Mathf.Lerp(0.8f, 1.2f, (float)rng.NextDouble());
                if (DesertPlace.Put(n, oasis, p.x, p.y, (float)rng.NextDouble() * 360f, sc, 0.9f, 0.12f, false, 0f) == null) continue;
                taken.Add(new Vector3(p.x, p.y, n.Contains("Cluster") ? 3.5f : 2.2f)); palms++;
            }

            // reeds: at the water line, where the bank first rises above the water
            for (int i = 0; i < 160 && reeds < 40; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f; Vector2 p = Vector2.zero; bool ok = false;
                for (int tries = 0; tries < 6 && !ok; tries++)
                {
                    float e = Mathf.Lerp(0.85f, 1.15f, (float)rng.NextDouble());
                    p = _center + _major * Mathf.Cos(a) * RadA * e + _minor * Mathf.Sin(a) * RadB * e;
                    float hh = CarvedHeight(p.x, p.y); ok = hh > _waterY - 0.55f && hh < _waterY + 0.3f;
                }
                if (!ok || !Free(p, 0.6f, taken, pad, 18f, 12f, 0.8f)) continue;
                if (DesertPlace.Put("Own_Desert_Reeds_01", oasis, p.x, p.y, (float)rng.NextDouble() * 360f, Mathf.Lerp(0.9f, 1.5f, (float)rng.NextDouble()), 0.5f, 0.35f) == null) continue;
                taken.Add(new Vector3(p.x, p.y, 0.9f)); reeds++;
            }

            // packed-earth pad: flagstones in a loose, feathered ring (smaller toward the edge), solid rocks (mesh colliders, sunk 0.12 m)
            for (int i = 0; i < 400 && stones < 24; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Lerp(2.5f, 12f, Mathf.Pow((float)rng.NextDouble(), 0.7f));
                Vector2 p = pad + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float feather = 1f - Mathf.SmoothStep(0f, 1f, (r - 5f) / 8f);
                if (rng.NextDouble() > 0.25 + 0.75 * feather) continue;
                if (!Free(p, 0.9f, taken, Vector2.positiveInfinity, 0f, 0f, 0f)) continue;
                float sc = Mathf.Lerp(0.55f, 2.6f, Mathf.Pow((float)rng.NextDouble(), 1.6f)) * Mathf.Lerp(0.7f, 1f, feather); float rockSink = Mathf.Lerp(0.05f, 0.45f, (float)rng.NextDouble()), rockTilt = ((float)rng.NextDouble() - 0.5f) * 16f;
                if (DesertPlace.Put("Own_Desert_PadRock_0" + (1 + rng.Next(3)), oasis, p.x, p.y, (float)rng.NextDouble() * 360f, sc, 0.6f, rockSink, true, rockTilt) == null) continue;
                taken.Add(new Vector3(p.x, p.y, 0.9f * sc)); stones++;
            }

            // shore dressing: stones at the waterline, a grass fringe on the bank
            int shoreStones = 0, fringe = 0;
            for (int i = 0; i < 160 && shoreStones < 26; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, e = Mathf.Lerp(0.98f, 1.3f, (float)rng.NextDouble());
                Vector2 p = _center + _major * Mathf.Cos(a) * RadA * e + _minor * Mathf.Sin(a) * RadB * e;
                if (!Free(p, 0.3f, taken, pad, 16f, 12f, 0.9f)) continue;
                float sc = Mathf.Lerp(0.18f, 0.5f, (float)rng.NextDouble());
                if (DesertPlace.Put("Own_Desert_Boulder_0" + (1 + rng.Next(6)), oasis, p.x, p.y, (float)rng.NextDouble() * 360f, sc, 0.8f, 0.3f, false, ((float)rng.NextDouble() - 0.5f) * 20f) == null) continue;
                taken.Add(new Vector3(p.x, p.y, 0.4f * sc * 2f)); shoreStones++;
            }
            for (int i = 0; i < 1400 && fringe < 230; i++)   // OASISGROUND: tufts follow the painted grass patches (dense in patch cores, none on bare sand), clump sizes vary
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, e = Mathf.Lerp(1.12f, 2.4f, (float)rng.NextDouble());
                Vector2 p = _center + _major * Mathf.Cos(a) * RadA * e + _minor * Mathf.Sin(a) * RadB * e;
                float pat = Patch(p.x, p.y), ringw = Mathf.SmoothStep(0f, 1f, (2.5f - e) / 1.5f);
                float dens = Mathf.SmoothStep(0.36f, 0.60f, pat + 0.30f * (ringw - 0.5f)) * ringw;
                if (rng.NextDouble() > dens * 1.1f) continue;
                if (!Free(p, 0.35f, taken, pad, 16f, 10f, 1.1f)) continue;
                string g = rng.NextDouble() < 0.5 ? "Own_Desert_GrassClump_01" : "Own_Desert_GrassTuft_01";
                if (DesertPlace.Put(g, oasis, p.x, p.y, (float)rng.NextDouble() * 360f, Mathf.Lerp(0.8f, 2.3f, (float)rng.NextDouble() * (float)rng.NextDouble() + 0.15f * dens), 0.3f, 0.03f) == null) continue;
                taken.Add(new Vector3(p.x, p.y, 0.25f)); fringe++;
            }
            Debug.Log("[DesertOasis] shore stones=" + shoreStones + " grass fringe=" + fringe);

            taken.Add(new Vector3(pad.x, pad.y, 13f));

            // landmark gate across the last stretch of road
            Vector2 gp = pad - dir * 22f;
            Vector2 onTrack; Vector2 gdir = DesertPlace.TrackDir(gp, out onTrack);
            GameObject gate = DesertPlace.Put("Own_Desert_Gate_02", oasis, onTrack.x, onTrack.y, Mathf.Atan2(gdir.x, gdir.y) * Mathf.Rad2Deg, 1.3f, 8.5f, 0.05f, true);
            if (gate != null) { gate.name = "OasisGate"; taken.Add(new Vector3(onTrack.x, onTrack.y, 12f)); props++; }
            // VEG: two palms either side of the gate, planted clear of the pillars (pillars at +-8.8 m, 1.95 m wide -> trunks 14-17 m from the road centre, a few metres apart along it),
            // each rooted on the ground under ITS OWN footprint (DesertPlace.Put drops it to the lowest ground within 0.9 x scale, sink 0.12)
            if (gate != null)
            {
                Vector2 gside = new Vector2(-gdir.y, gdir.x); int gp2 = 0;
                for (int k = 0; k < 4; k++)
                {
                    float sgn = k % 2 == 0 ? 1f : -1f, lat = 14.5f + 1.8f * (k / 2) + (float)rng.NextDouble() * 1.2f, along = (k / 2 == 0 ? -2.5f : 3.5f) + ((float)rng.NextDouble() - 0.5f) * 1.5f;
                    Vector2 pp = onTrack + gside * sgn * lat + gdir * along;
                    if (DesertLayout.NearestTrack(pp, 9f, out _, out _)) continue;
                    if (DesertPlace.Put(k % 2 == 0 ? "Own_Desert_Palm_01" : "Own_Desert_Palm_02", oasis, pp.x, pp.y, (float)rng.NextDouble() * 360f, Mathf.Lerp(0.95f, 1.15f, (float)rng.NextDouble()), 0.9f, 0.12f, false, 0f) == null) continue;
                    taken.Add(new Vector3(pp.x, pp.y, 2.2f)); gp2++;
                }
                Debug.Log("[DesertOasis] gate palms=" + gp2);
            }

            // market + nomad corner beside the pad, on the side away from the pool
            Vector2 away = -side * Mathf.Sign(Vector2.Dot(_center - pad, side) + 1e-4f);
            Vector2 mk = pad + away * 21f - dir * 4f;
            Item("Own_Desert_Stall_01", oasis, taken, mk + dir * 0f, mk - away * 100f, 1.35f, 2.6f, ref props);
            Item("Own_Desert_Stall_02", oasis, taken, mk + dir * 6.5f, mk + dir * 6.5f - away * 100f, 1.35f, 2.6f, ref props);
            Item("Own_Desert_Tent_01", oasis, taken, mk - dir * 8.5f + away * 3f, mk - dir * 8.5f - away * 100f, 1.2f, 3.4f, ref props);
            Vector2 hutP = _center + _major * RadA * 2.05f * -Mathf.Sign(Vector2.Dot(away, _major) + 1e-3f);
            Item("Own_Desert_MudHut_01", oasis, taken, hutP, _center, 1.4f, 4.6f, ref props, true);
            // crates, barrels, jerrycans round the stalls
            string[] smalls = { "Own_Prop_Crate_01", "Own_Prop_Barrel_Wood_01", "Own_Prop_Jerrycan_01", "Own_Prop_Crate_02", "Own_Prop_Barrel_Metal_01", "Own_Prop_Sack_Stack_01", "Own_Prop_Jerrycan_01", "Own_Prop_Crate_03" };
            for (int i = 0; i < smalls.Length; i++)
            {
                Vector2 p = mk + dir * Mathf.Lerp(-3f, 9f, (float)rng.NextDouble()) + away * Mathf.Lerp(2.5f, 5.5f, (float)rng.NextDouble());
                Item(smalls[i], oasis, taken, p, p + new Vector2((float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f) * 50f, 1.4f, 0.6f, ref props);
            }

            // jetty-less gags: rope-swing palm on the shore, well, laundry, braziers either side of the gate, saddles and sand boards near the market
            Item("Own_Desert_Well_01", oasis, taken, mk + dir * 14f + away * 4f, mk, 1.3f, 2.6f, ref props, true);
            Item("Own_Desert_Laundry_01", oasis, taken, mk - dir * 16f + away * 6f, mk - dir * 16f, 1.3f, 3.2f, ref props);
            Item("Own_Desert_Saddles_01", oasis, taken, mk + dir * 3f + away * 8f, mk, 1.3f, 2f, ref props);
            Item("Own_Desert_SandBoards_01", oasis, taken, mk + dir * 9f + away * 8f, mk + dir * 9f, 1.5f, 1.5f, ref props);
            Item("Own_Desert_Brazier_01", oasis, taken, onTrack + gdir * -3f + new Vector2(gdir.y, -gdir.x) * 9.5f, onTrack, 1.8f, 1.6f, ref props);
            Item("Own_Desert_Brazier_01", oasis, taken, onTrack + gdir * -3f - new Vector2(gdir.y, -gdir.x) * 9.5f, onTrack, 1.8f, 1.6f, ref props);
            for (int i = 0; i < 3; i++) Item("Own_Desert_Tent_01", oasis, taken, _center + _minor * RadB * (1.35f + i * 0.35f) * (i % 2 == 0 ? 1 : -1) + _major * RadA * (i - 1) * 0.6f, _center, 1.2f, 3.4f, ref props);

            foreach (Transform t in oasis) foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.BatchingStatic);
            ClearScatter(root, taken);
            CheckPad(pad);
            Debug.Log("[DesertOasis] waterY=" + _waterY.ToString("0.00") + " palms=" + palms + " reeds=" + reeds + " flagstones=" + stones + " props=" + props);
        }


        /// <summary>Water surface as a depth-shaded grid (FragileCargo/Water, vertex colour R = 1 - foam, A = opacity from depth over the carved bed): clear shallow rim, foam line at the shore, deep centre, slow ripples.</summary>
        private static void BuildWater(Transform parent)
        {
            const float Cell = 0.9f; float reach = 1.5f * Mathf.Max(RadA, RadB) * MeshScale * 0.0f + 1.45f * Mathf.Max(RadA, RadB);
            int n = Mathf.CeilToInt(reach * 2f / Cell) + 1;
            var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>();
            var depth = new float[n, n];
            for (int iz = 0; iz < n; iz++) for (int ix = 0; ix < n; ix++)
                depth[ix, iz] = _waterY - CarvedHeight(_center.x - reach + ix * Cell, _center.y - reach + iz * Cell);
            for (int iz = 0; iz < n - 1; iz++) for (int ix = 0; ix < n - 1; ix++)
            {
                bool any = false; for (int c = 0; c < 4; c++) if (depth[ix + (c & 1), iz + (c >> 1)] > -0.05f) any = true;
                if (!any || E(_center.x - reach + (ix + 0.5f) * Cell, _center.y - reach + (iz + 0.5f) * Cell) > 1.3f) continue;   // VEGIN: water only inside the pond (the lowered road-side bank put ground under the water level outside it = a blue diamond)
                int[] corner = new int[4];
                for (int c = 0; c < 4; c++)
                {
                    int cx = ix + (c & 1), cz = iz + (c >> 1); float dd = depth[cx, cz];
                    float foam = (1f - Mathf.SmoothStep(0f, 1f, dd / 0.25f)) * 0.9f;
                    float alpha = Mathf.SmoothStep(0f, 1f, (dd + 0.04f) / 0.5f);
                    corner[c] = verts.Count;
                    verts.Add(new Vector3(_center.x - reach + cx * Cell, _waterY, _center.y - reach + cz * Cell));
                    cols.Add(new Color(1f - foam, 1f, 1f, alpha));
                }
                tris.Add(corner[0]); tris.Add(corner[2]); tris.Add(corner[1]); tris.Add(corner[1]); tris.Add(corner[2]); tris.Add(corner[3]);
            }
            const string Dir = "Assets/_Project/Art/Water";
            System.IO.Directory.CreateDirectory(Dir);
            var mesh = new Mesh { name = "OasisPond", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count]; for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.SetNormals(normals); mesh.RecalculateBounds();
            AssetDatabase.DeleteAsset(Dir + "/OasisPond.asset"); AssetDatabase.CreateAsset(mesh, Dir + "/OasisPond.asset");
            string mp = Dir + "/OasisPond.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("FragileCargo/Water")) { name = "OasisPond" }; AssetDatabase.CreateAsset(m, mp); }
            m.SetFloat("_Desert", 1f); m.SetFloat("_Mirror", 0f); m.SetFloat("_VertexColor", 1f); m.SetFloat("_FoamOnly", 0f);
            m.SetVector("_Flow", new Vector4(0.12f, 0.07f, 0f, 0f));
            m.SetColor("_Deep", new Color(0.02f, 0.20f, 0.27f)); m.SetColor("_Shallow", new Color(0.20f, 0.52f, 0.46f)); m.SetColor("_Silt", new Color(0.30f, 0.45f, 0.30f));
            m.SetFloat("_Opacity", 0.9f);
            EditorUtility.SetDirty(m);
            var go = new GameObject("OasisWater"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        private static void Item(string name, Transform parent, List<Vector3> taken, Vector2 p, Vector2 faceTo, float scale, float radius, ref int count, bool collider = false)
        {
            if (!DesertPlace.OffRoad(p, 9.5f + radius) || E(p.x, p.y) < 1.5f) { return; }
            GameObject go = DesertPlace.Put(name, parent, p.x, p.y, DesertPlace.YawToward(p, faceTo), scale, radius * (collider ? 0.95f : 0.6f) / scale, collider ? 0.45f : 0.03f, collider);
            if (go != null) { taken.Add(new Vector3(p.x, p.y, radius * 0.6f)); count++; }
        }

        private static bool Free(Vector2 p, float r, List<Vector3> taken, Vector2 keepFrom, float keepDist, float roadClear = 12f, float minE = 1.08f)
        {
            if (roadClear > 0f && DesertLayout.NearestTrack(p, roadClear + r, out _, out _)) return false;
            if (!float.IsInfinity(keepFrom.x) && Vector2.Distance(p, keepFrom) < keepDist) return false;
            if (E(p.x, p.y) < minE) return false;
            foreach (Vector3 q in taken) if (Vector2.Distance(p, new Vector2(q.x, q.y)) < r + q.z) return false;
            return true;
        }

        /// <summary>Removes scatter instances (boulders, shrubs, cacti...) that landed inside the oasis footprint.</summary>
        private static void ClearScatter(Transform root, List<Vector3> taken)
        {
            Transform sc = root.Find("DesertScatter"); if (sc == null) return;
            Vector2 pad = new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z); int removed = 0;
            var kill = new List<GameObject>();
            foreach (Transform kind in sc) foreach (Transform t in kind)
            {
                Vector2 p = new Vector2(t.position.x, t.position.z);
                if (E(p.x, p.y) < 2.6f || Vector2.Distance(p, pad) < 38f) kill.Add(t.gameObject);
            }
            foreach (GameObject g in kill) { Object.DestroyImmediate(g); removed++; }
            Debug.Log("[DesertOasis] removed " + removed + " scatter instances inside the oasis");
        }

        private static void CheckPad(Vector2 pad)
        {
            float worst = 0f;
            for (float a = 0f; a < 360f; a += 20f)
                for (float r = 0f; r <= DesertLayout.PadRadius; r += 3f)
                {
                    Vector2 p = pad + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * r;
                    worst = Mathf.Max(worst, Mathf.Abs(CarvedHeight(p.x, p.y) - DesertHeight.Height(p.x, p.y)));
                }
            Debug.Log("[DesertOasis] pad flatness: max carve delta inside PadRadius = " + worst.ToString("0.000") + " m (must be 0)");
        }

        /// <summary>Carves the basin into the terrain heights and paints the pad patch, wet shore and grass ring into the splat map (adds Grass + WetMud layers).</summary>
        private static void CarveAndPaint(Terrain terrain)
        {
            TerrainData data = terrain.terrainData;
            int res = data.heightmapResolution;
            float sizeX = DesertLayout.MaxX - DesertLayout.MinX, sizeZ = DesertLayout.MaxZ - DesertLayout.MinZ;
            const float MinY = DesertHeight.MinHeight, SizeY = DesertHeight.MaxHeight - DesertHeight.MinHeight;
            float reach = 2.3f * Mathf.Max(RadA, RadB) + 6f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((_center.x - reach - DesertLayout.MinX) / sizeX * (res - 1))), x1 = Mathf.Min(res - 1, Mathf.CeilToInt((_center.x + reach - DesertLayout.MinX) / sizeX * (res - 1)));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((_center.y - reach - DesertLayout.MinZ) / sizeZ * (res - 1))), z1 = Mathf.Min(res - 1, Mathf.CeilToInt((_center.y + reach - DesertLayout.MinZ) / sizeZ * (res - 1)));
            float[,] h = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
            for (int zi = 0; zi <= z1 - z0; zi++)
                for (int xi = 0; xi <= x1 - x0; xi++)
                {
                    float wx = DesertLayout.MinX + sizeX * (x0 + xi) / (res - 1f), wz = DesertLayout.MinZ + sizeZ * (z0 + zi) / (res - 1f);
                    h[zi, xi] = Mathf.Clamp01((CarvedHeight(wx, wz) - MinY) / SizeY);
                }
            data.SetHeights(x0, z0, h);

            var grass = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Art/Terrain/Layers/Layer_Grass.terrainlayer");
            var wet = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Art/Terrain/Layers/Layer_WetMud.terrainlayer");
            TerrainLayer[] old = data.terrainLayers;
            if (old.Length < 3 || grass == null || wet == null) { Debug.LogWarning("[DesertOasis] splat layers not as expected; skipping paint"); return; }
            TerrainLayer grassA = GrassVariant(grass, "Desert_OasisGrassA", 11.3f, new Vector4(0.80f, 0.80f, 0.54f, 1f)), grassB = GrassVariant(grass, "Desert_OasisGrassB", 17.9f, new Vector4(0.90f, 0.84f, 0.58f, 1f));
            var all = new List<TerrainLayer>(old) { grassA, wet, grassB }; data.terrainLayers = all.ToArray(); _nl = all.Count; _lG = old.Length; _lW = old.Length + 1; _lG2 = old.Length + 2;
            int ar = data.alphamapResolution;
            float[,,] a3 = data.GetAlphamaps(0, 0, ar, ar), a5 = new float[ar, ar, old.Length + 3];
            for (int zi = 0; zi < ar; zi++) for (int xi = 0; xi < ar; xi++) for (int l = 0; l < old.Length; l++) a5[zi, xi, l] = a3[zi, xi, l];
            Vector2 pad = new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z);
            int ax0 = Mathf.Max(0, Mathf.FloorToInt((_center.x - reach - DesertLayout.MinX) / sizeX * (ar - 1))), ax1 = Mathf.Min(ar - 1, Mathf.CeilToInt((_center.x + reach - DesertLayout.MinX) / sizeX * (ar - 1)));
            int az0 = Mathf.Max(0, Mathf.FloorToInt((_center.y - reach - DesertLayout.MinZ) / sizeZ * (ar - 1))), az1 = Mathf.Min(ar - 1, Mathf.CeilToInt((_center.y + reach - DesertLayout.MinZ) / sizeZ * (ar - 1)));
            // pad region too (pad is ~46 m from the pool centre; reach already covers it when large enough, so also loop the pad box)
            PaintRegion(a5, ar, sizeX, sizeZ, ax0, ax1, az0, az1, pad);
            int px0 = Mathf.Max(0, Mathf.FloorToInt((pad.x - 22f - DesertLayout.MinX) / sizeX * (ar - 1))), px1 = Mathf.Min(ar - 1, Mathf.CeilToInt((pad.x + 22f - DesertLayout.MinX) / sizeX * (ar - 1)));
            int pz0 = Mathf.Max(0, Mathf.FloorToInt((pad.y - 22f - DesertLayout.MinZ) / sizeZ * (ar - 1))), pz1 = Mathf.Min(ar - 1, Mathf.CeilToInt((pad.y + 22f - DesertLayout.MinZ) / sizeZ * (ar - 1)));
            if (px0 < ax0 || px1 > ax1 || pz0 < az0 || pz1 > az1) PaintRegion(a5, ar, sizeX, sizeZ, px0, px1, pz0, pz1, pad, true);
            data.SetAlphamaps(0, 0, a5);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        // OASISGROUND: the ground cover was ONE lime Amazon grass layer (tint 0.5/0.68/0.32, 8 m tile) laid in a smooth ring = a flat tiled green carpet. Now: two olive/straw variants of the same photo at
        // coprime tile sizes (11.3 / 17.9 m: the repeat cannot line up), grass only in noise-shaped PATCHES (dry sand shows between them and gives the edge gradient), damp dark soil round the water.
        private static float Hash(int x, int z) { unchecked { int h = x * 374761393 + z * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        private static float VNoise(float x, float z)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z); float fx = x - xi, fz = z - zi; fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, zi), Hash(xi + 1, zi), fx), Mathf.Lerp(Hash(xi, zi + 1), Hash(xi + 1, zi + 1), fx), fz);
        }
        /// <summary>0..1 grass patchiness at a world position (3 octaves, 3 / 8 / 22 m).</summary>
        internal static float Patch(float x, float z) => 0.22f * VNoise(x / 3.1f + 40f, z / 3.1f) + 0.38f * VNoise(x / 8.3f, z / 8.3f + 17f) + 0.40f * VNoise(x / 22f + 9f, z / 22f);

        private static TerrainLayer GrassVariant(TerrainLayer src, string name, float tile, Vector4 tint)
        {
            string path = "Assets/_Project/Art/Terrain/Layers/" + name + ".terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (l == null) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
            l.diffuseTexture = src.diffuseTexture; l.normalMapTexture = src.normalMapTexture; l.maskMapTexture = src.maskMapTexture;
            l.tileSize = new Vector2(tile, tile); l.normalScale = 1.0f; l.smoothness = 0.03f; l.metallic = 0f;
            l.diffuseRemapMin = Vector4.zero; l.diffuseRemapMax = tint; l.maskMapRemapMin = src.maskMapRemapMin; l.maskMapRemapMax = src.maskMapRemapMax;
            EditorUtility.SetDirty(l); return l;
        }

        private static void Blend(float[,,] a, int zi, int xi, int target, float w)
        {
            if (w <= 0f) return;
            w = Mathf.Clamp01(w);
            for (int l = 0; l < _nl; l++) a[zi, xi, l] *= 1f - w;
            a[zi, xi, target] += w;
        }

        private static void PaintRegion(float[,,] a, int ar, float sizeX, float sizeZ, int x0, int x1, int z0, int z1, Vector2 pad, bool padOnly = false)
        {
            for (int zi = z0; zi <= z1; zi++)
                for (int xi = x0; xi <= x1; xi++)
                {
                    float wx = DesertLayout.MinX + sizeX * xi / (ar - 1f), wz = DesertLayout.MinZ + sizeZ * zi / (ar - 1f);
                    // packed-earth pad: wobbling radius ~12 m, ~7 m soft edge (noise breaks the circle)
                    Vector2 q = new Vector2(wx, wz) - pad;
                    float ang = Mathf.Atan2(q.y, q.x), wob = 1f + 0.12f * Mathf.Sin(ang * 3f + 1f) + 0.08f * Mathf.Sin(ang * 5f + 2f);
                    float pw = 1f - Mathf.SmoothStep(0f, 1f, (q.magnitude / wob - 7f) / 8f);
                    Blend(a, zi, xi, 1, pw * 0.9f);
                    if (padOnly) continue;
                    float e = E(wx, wz);
                    float ring = Mathf.SmoothStep(0f, 1f, (2.5f - e) / 1.5f), pat = Patch(wx, wz);                      // grass only in noise patches inside a wide ring; sand shows between them
                    float dens = Mathf.SmoothStep(0.36f, 0.60f, pat + 0.30f * (ring - 0.5f)) * ring * (1f - Mathf.Clamp01(a[zi, xi, 3] * 1.6f));   // never over the road splat
                    float toB = Mathf.SmoothStep(0.35f, 0.65f, VNoise(wx / 31f + 5f, wz / 31f + 3f));                    // straw / olive variant split at 31 m
                    Blend(a, zi, xi, _lG, dens * (1f - toB) * 0.82f * (1f - pw));
                    Blend(a, zi, xi, _lG2, dens * toB * 0.80f * (1f - pw));
                    float damp = Mathf.SmoothStep(0f, 1f, (1.95f - e) / 0.75f) * (0.55f + 0.45f * VNoise(wx / 4.5f, wz / 4.5f + 8f));   // dark damp soil on the bank, ragged edge
                    Blend(a, zi, xi, _lW, Mathf.Max(damp * 0.7f, Mathf.SmoothStep(0f, 1f, (1.55f - e) / 0.5f) * 0.9f));  // wet mud at the shore and under the water
                }
        }
    }
}
