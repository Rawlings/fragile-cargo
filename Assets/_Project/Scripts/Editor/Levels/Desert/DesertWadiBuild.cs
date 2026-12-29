using System.Collections.Generic;
using FragileCargo.Core;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Builds the wadi oasis on the baked terrain (lane WADI, 2026-12-15; geometry is <see cref="DesertWadi"/>): flowing blue stream surfaces (FragileCargo/Water, one flow direction per ~70 m of
    /// stream), a green grass carpet that fades into the barren dunes, palm groves, reeds, grass clumps and rocks, and the three crossings: the muddy FORD with loose logs to lay a corduroy
    /// road, the stepping-stone POND with plank anchors over three short spans, and the broken-bridge GAP with a kicker lane and a two-span plank lane over a pillar. Visual meshes carry no colliders
    /// except the ford mud (a grip zone), rocks that block and the kicker ramps. Call after the terrain, scatter and oasis, before the pyramid beats.
    /// </summary>
    internal static class DesertWadiBuild
    {
        private const string WaterDir = "Assets/_Project/Art/Water";
        private const string GripPath = "Assets/_Project/ScriptableObjects/Physics/SurfaceGrip_Ford.asset";
        /// <summary>The thin ford logs (host-spawned NetworkedLogThin props; see GameSceneBuilder).</summary>
        public static readonly List<Transform> FordLogPoints = new List<Transform>();
        private const float Skirt = 1.0f;     // matches SKIRT in Tools/blender/props_challenges.py
        private static Transform _root;
        private static System.Random _rng;
        private static readonly List<Vector3> Taken = new List<Vector3>();   // x, z, radius

        public static void Build(Transform parent)
        {
            _root = new GameObject("DesertWadi").transform; _root.SetParent(parent, false);
            _rng = new System.Random(20261215); Taken.Clear();
            System.IO.Directory.CreateDirectory(WaterDir);
            ClearScatter(parent);
            BuildWater();
            BuildGrass();
            BuildFord();
            BuildPond();
            BuildGap();
            Vegetation();
            Shots();
            foreach (Transform t in _root.GetComponentsInChildren<Transform>(true)) { if (t.GetComponent<MeshFilter>() != null && t.GetComponent<MeshCollider>() == null && t.name.StartsWith("Wadi") == false) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic); }
            Debug.Log("[DesertWadi] stream " + DesertWadi.Count + " samples, ford arc " + DesertWadi.FordArc.ToString("0") + ", pond " + DesertWadi.PondArc.ToString("0") + ", gap " + DesertWadi.GapArc.ToString("0"));
        }

        /// <summary>Headless look run for this lane: <c>-executeMethod FragileCargo.EditorTools.DesertWadiBuild.RunLook -lookout DIR [-wadinobuild]</c>. Rebuilds the desert scene (fills the pose list) and shoots only the wadi poses.</summary>
        public static void RunLook()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string outDir = "Logs/look_wadi";
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-lookout") outDir = args[i + 1];
            System.IO.Directory.CreateDirectory(outDir);
            SceneKit.RunDesertScene();
            var shoot = System.Type.GetType("FragileCargo.EditorTools.LookShots, FragileCargo.EditorTools", true).GetMethod("Shoot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            foreach (var ch in DesertChallenges.Shots)
            {
                if (!ch.name.StartsWith("wadi_")) continue;
                float pitch = ch.name.EndsWith("overview") ? 24f : ch.name.EndsWith("grove") ? 7f : ch.name.EndsWith("spring") ? 9f : ch.name.EndsWith("side") ? 8f : 13f;
                shoot.Invoke(null, new object[] { outDir, ch.name, ch.pos.x, ch.pos.y, ch.pos.z, ch.yaw, pitch });
            }

            Debug.Log("[WADI-LOOK] done");
        }

        // ---- helpers --------------------------------------------------------------------------------------------------------------------------------------------------------------

        private static float RoadY(Vector2 p) { DesertLayout.NearestTrack(p, 60f, out _, out int i); return DesertLayout.TrackElev[Mathf.Max(i, 0)]; }
        private static float G(Vector2 p) => DesertPlace.Ground(p.x, p.y);
        private static float Rnd(float a, float b) => Mathf.Lerp(a, b, (float)_rng.NextDouble());
        private static Vector2 Right(Vector2 d) => new Vector2(d.y, -d.x);
        private static float YawOf(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        private static bool Free(Vector2 p, float r)
        {
            foreach (Vector3 q in Taken) if (Vector2.Distance(p, new Vector2(q.x, q.y)) < r + q.z) return false;
            return true;
        }

        private static void ClearScatter(Transform root)
        {
            Transform sc = root.Find("DesertScatter"); if (sc == null) return;
            var kill = new List<GameObject>();
            foreach (Transform kind in sc) foreach (Transform t in kind)
            {
                if (DesertWadi.Nearest(t.position.x, t.position.z, out float d, out _, out _, out _) && d < DesertWadi.ValleyFlat + 6f) kill.Add(t.gameObject);
            }

            foreach (GameObject g in kill) Object.DestroyImmediate(g);
            Debug.Log("[DesertWadi] removed " + kill.Count + " scatter instances inside the valley");
        }

        // ---- water ----------------------------------------------------------------------------------------------------------------------------------------------------------------

        private static void BuildWater()
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int k = 0; k < DesertWadi.Count; k++) { Vector2 p = DesertWadi.PointAt(k); minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.y); maxZ = Mathf.Max(maxZ, p.y); }
            const float Cell = 1.25f, Pad = 22f;
            minX -= Pad; minZ -= Pad; maxX += Pad; maxZ += Pad;
            int nx = Mathf.CeilToInt((maxX - minX) / Cell) + 1, nz = Mathf.CeilToInt((maxZ - minZ) / Cell) + 1;
            var depth = new float[nx, nz]; var wl = new float[nx, nz]; var arc = new float[nx, nz]; var tan = new Vector2[nx, nz];
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = minX + ix * Cell, z = minZ + iz * Cell;
                    depth[ix, iz] = -1f;
                    if (!DesertWadi.Nearest(x, z, out float d, out float a, out float v, out Vector2 t) || d > DesertWadi.WaterReach || DesertWadi.Dammed(x, z)) continue;   // SLAPFIX: dry ravine beds
                    arc[ix, iz] = a; tan[ix, iz] = t;
                    wl[ix, iz] = v + DesertWadi.Fall(a) - DesertWadi.WaterBelow;
                    depth[ix, iz] = wl[ix, iz] - DesertHeight.Height(x, z);
                }

            float arc0 = DesertWadi.ArcAt(0); const float Bucket = 70f;
            int buckets = Mathf.CeilToInt((DesertWadi.ArcAt(DesertWadi.Count - 1) - arc0) / Bucket) + 1;
            var verts = new List<Vector3>[buckets]; var cols = new List<Color>[buckets]; var tris = new List<int>[buckets]; var flow = new Vector2[buckets]; var flowN = new int[buckets];
            for (int b = 0; b < buckets; b++) { verts[b] = new List<Vector3>(); cols[b] = new List<Color>(); tris[b] = new List<int>(); }
            var index = new int[nx, nz]; var vb = new int[nx, nz];
            for (int iz = 0; iz < nz - 1; iz++)
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    float d00 = depth[ix, iz], d10 = depth[ix + 1, iz], d01 = depth[ix, iz + 1], d11 = depth[ix + 1, iz + 1];
                    if (d00 <= 0f && d10 <= 0f && d01 <= 0f && d11 <= 0f) continue;
                    if (d00 < -0.9f && d10 < -0.9f && d01 < -0.9f && d11 < -0.9f) continue;
                    int b = Mathf.Clamp(Mathf.FloorToInt((arc[ix, iz] - arc0) / Bucket), 0, buckets - 1);
                    if (arc[ix, iz] == 0f) b = Mathf.Clamp(Mathf.FloorToInt((arc[ix + 1, iz + 1] - arc0) / Bucket), 0, buckets - 1);
                    int[] corner = new int[4];
                    for (int c = 0; c < 4; c++)
                    {
                        int cx = ix + (c & 1), cz = iz + (c >> 1);
                        float dd = depth[cx, cz];
                        float foam = (1f - Mathf.SmoothStep(0f, 1f, dd / 0.3f)) * 0.95f;
                        float a = arc[cx, cz];
                        if (dd > 0f && Mathf.Abs(a - (DesertWadi.FallArc - DesertWadi.FallLength * 0.5f + 1f)) < DesertWadi.FallLength * 0.6f) foam = Mathf.Max(foam, 0.75f);   // the waterfall is white
                        float alpha = Mathf.SmoothStep(0f, 1f, (dd + 0.04f) / 0.4f);
                        float y = wl[cx, cz] != 0f ? wl[cx, cz] : wl[ix, iz] + wl[ix + 1, iz + 1] * 0f;
                        if (depth[cx, cz] < -0.9f) { y = float.NaN; }
                        corner[c] = verts[b].Count;
                        verts[b].Add(new Vector3(minX + cx * Cell, float.IsNaN(y) ? Fallback(wl, ix, iz) : y, minZ + cz * Cell));
                        cols[b].Add(new Color(1f - foam, 1f, 1f, alpha));
                    }

                    tris[b].Add(corner[0]); tris[b].Add(corner[2]); tris[b].Add(corner[1]);
                    tris[b].Add(corner[1]); tris[b].Add(corner[2]); tris[b].Add(corner[3]);
                    Vector2 tg = tan[ix, iz]; if (tg == Vector2.zero) tg = tan[ix + 1, iz + 1];
                    flow[b] += tg; flowN[b]++;
                }

            var group = new GameObject("StreamWater").transform; group.SetParent(_root, false);
            int made = 0;
            for (int b = 0; b < buckets; b++)
            {
                if (verts[b].Count == 0) continue;
                var mesh = new Mesh { name = "WadiStream_" + b, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(verts[b]); mesh.SetColors(cols[b]); mesh.SetTriangles(tris[b], 0);
                var normals = new Vector3[verts[b].Count]; for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                mesh.SetNormals(normals); mesh.RecalculateBounds();
                string mp = WaterDir + "/WadiStream_" + b + ".asset";
                AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
                float midArc = arc0 + (b + 0.5f) * Bucket;
                bool pond = Mathf.Abs(midArc - DesertWadi.PondArc) < Bucket * 0.5f;
                Vector2 f = flowN[b] > 0 ? (flow[b] / flowN[b]).normalized * (pond ? 0.25f : 1.5f) : Vector2.right;
                var go = new GameObject("WadiWater" + b); go.transform.SetParent(group, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = WaterMat("WadiWater_" + b, f);
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                made++;
            }

            Debug.Log("[DesertWadi] water: " + made + " surfaces");
        }

        private static float Fallback(float[,] wl, int ix, int iz)
        {
            float best = 0f;
            for (int c = 0; c < 4; c++) { float w = wl[ix + (c & 1), iz + (c >> 1)]; if (w != 0f) { best = w; break; } }
            return best;
        }

        private static Material WaterMat(string name, Vector2 flow)
        {
            string path = WaterDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("FragileCargo/Water")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Mirror", 0f); m.SetFloat("_VertexColor", 1f); m.SetFloat("_FoamOnly", 0f);
            m.SetVector("_Flow", new Vector4(flow.x, flow.y, 0f, 0f));
            m.SetColor("_Deep", new Color(0.02f, 0.17f, 0.24f)); m.SetColor("_Shallow", new Color(0.18f, 0.46f, 0.40f)); m.SetColor("_Silt", new Color(0.26f, 0.38f, 0.28f));   // DRESSING: was a saturated cyan ribbon; now the oasis pond palette (green-teal over sand)
            m.SetFloat("_Opacity", 0.88f); m.SetFloat("_Desert", 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- grass carpet ---------------------------------------------------------------------------------------------------------------------------------------------------------

        private static void BuildGrass()
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int k = 0; k < DesertWadi.Count; k++) { Vector2 p = DesertWadi.PointAt(k); minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.y); maxZ = Mathf.Max(maxZ, p.y); }
            const float Cell = 1.6f, Pad = 48f;
            minX -= Pad; minZ -= Pad; maxX += Pad; maxZ += Pad;
            int nx = Mathf.CeilToInt((maxX - minX) / Cell) + 1, nz = Mathf.CeilToInt((maxZ - minZ) / Cell) + 1;
            var alpha = new float[nx, nz]; var col = new Color[nx, nz]; var yy = new float[nx, nz];
            Vector2 fordC = DesertWadi.CrossingCentre(DesertWadi.FordArc, out _);
            Color lush = new Color(0.24f, 0.46f, 0.11f), dry = new Color(0.50f, 0.52f, 0.20f), mud = new Color(0.20f, 0.14f, 0.09f);
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = minX + ix * Cell, z = minZ + iz * Cell;
                    if (!DesertWadi.Nearest(x, z, out float d, out float a, out _, out Vector2 t) || d > 46f) continue;
                    float h = DesertHeight.Height(x, z);
                    float cut = DesertWadi.Cut(x, z);
                    float g = 1f - Mathf.SmoothStep(0f, 1f, (d - 13f) / 30f);
                    float n = Mathf.PerlinNoise(x * 0.07f + 11f, z * 0.07f);
                    g *= Mathf.Lerp(0.6f, 1.15f, n);
                    float pn2 = Mathf.PerlinNoise(x * 0.23f + 5f, z * 0.23f + 9f), pn3 = Mathf.PerlinNoise(x * 0.63f + 31f, z * 0.63f + 17f);   // NATURAL2: patchy, ragged grove edge with bare sand gaps instead of a smooth green ribbon
                    g = Mathf.SmoothStep(0.16f, 0.66f, g + (pn2 - 0.5f) * 0.75f + (pn3 - 0.5f) * 0.28f);
                    DesertLayout.NearestTrack(new Vector2(x, z), 30f, out float rd, out int ri);
                    if (ri >= 0) g *= Mathf.SmoothStep(0f, 1f, (rd - 5.6f) / 3.4f);   // the packed road stays bare
                    g *= 1f - Mathf.SmoothStep(0.25f, 1.0f, cut);                       // not on the underwater bed
                    float muddy = 1f - Mathf.SmoothStep(DesertWadi.HalfBed + 1f, DesertWadi.HalfBed + 4.5f, d);
                    alpha[ix, iz] = Mathf.Clamp01(Mathf.Max(g, muddy * 0.9f * (1f - Mathf.SmoothStep(0.25f, 1.0f, cut))));
                    Color c = Color.Lerp(lush, dry, Mathf.SmoothStep(0f, 1f, (d - 18f) / 24f) * 0.8f + (n - 0.5f) * 0.3f + (pn2 - 0.5f) * 0.55f);
                    float fm = 1f - Mathf.SmoothStep(8f, 15f, Vector2.Distance(new Vector2(x, z), fordC));   // the ford's banks are trampled mud
                    if (ri >= 0) fm *= Mathf.SmoothStep(0f, 1f, (rd - 3.5f) / 2f); else fm = 0f;
                    alpha[ix, iz] = Mathf.Max(alpha[ix, iz], fm * 0.95f * (1f - Mathf.SmoothStep(0.25f, 1.0f, cut)));
                    col[ix, iz] = Color.Lerp(Color.Lerp(c, mud, muddy), new Color(0.24f, 0.17f, 0.10f), fm);
                    yy[ix, iz] = h + 0.045f;
                }

            var verts = new List<Vector3>(); var colors = new List<Color>(); var tris = new List<int>(); var map = new Dictionary<int, int>();
            int Vtx(int ix, int iz)
            {
                int key = iz * nx + ix;
                if (map.TryGetValue(key, out int v)) return v;
                v = verts.Count; map[key] = v;
                verts.Add(new Vector3(minX + ix * Cell, yy[ix, iz] != 0f ? yy[ix, iz] : G(new Vector2(minX + ix * Cell, minZ + iz * Cell)) + 0.045f, minZ + iz * Cell));
                Color c = col[ix, iz]; c.a = alpha[ix, iz]; colors.Add(c);
                return v;
            }

            for (int iz = 0; iz < nz - 1; iz++)
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    if (alpha[ix, iz] <= 0.01f && alpha[ix + 1, iz] <= 0.01f && alpha[ix, iz + 1] <= 0.01f && alpha[ix + 1, iz + 1] <= 0.01f) continue;
                    int v0 = Vtx(ix, iz), v1 = Vtx(ix + 1, iz), v2 = Vtx(ix, iz + 1), v3 = Vtx(ix + 1, iz + 1);
                    tris.Add(v0); tris.Add(v2); tris.Add(v1); tris.Add(v1); tris.Add(v2); tris.Add(v3);
                }

            var mesh = new Mesh { name = "WadiGrass", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(colors); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string mp = WaterDir + "/WadiGrass.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
            string matPath = WaterDir + "/WadiGrass.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("FragileCargo/Grass")); AssetDatabase.CreateAsset(mat, matPath); }
            var go = new GameObject("WadiGrass"); go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            Debug.Log("[DesertWadi] grass carpet: " + verts.Count + " verts");
        }

        // ---- crossings ------------------------------------------------------------------------------------------------------------------------------------------------------------

        private static Material _mudMat;
        private static Material MudMat()
        {
            if (_mudMat != null) return _mudMat;
            string path = WaterDir + "/WadiMud.mat";
            _mudMat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (_mudMat == null) { _mudMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "WadiMud" }; AssetDatabase.CreateAsset(_mudMat, path); }
            _mudMat.SetColor("_BaseColor", new Color(0.17f, 0.12f, 0.08f)); _mudMat.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(_mudMat);
            return _mudMat;
        }

        private static void RoadFrame(float arc, out Vector2 c, out Vector2 d)
        {
            c = DesertWadi.CrossingCentre(arc, out _);
            d = DesertWadi.RoadDirAt(arc);
        }

        private static GameObject Post(string name, Vector2 p, float height, float yRef)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name; g.transform.SetParent(_root, false);
            g.transform.position = new Vector3(p.x, yRef + height * 0.5f - 0.2f, p.y); g.transform.localScale = new Vector3(0.28f, height + 0.4f, 0.28f);
            g.GetComponent<Renderer>().sharedMaterial = DesertPlace.RoleMat("WoodDark");
            return g;
        }

        // ford: a mud-bottomed shallow crossing, stones in the channel, loose logs on the banks that the crew rolls into the mud to make a corduroy road
        private static void BuildFord()
        {
            RoadFrame(DesertWadi.FordArc, out Vector2 c, out Vector2 d); Vector2 r = Right(d);
            // mud mesh over the dipped road bed: a thin shell with a grip zone, so the bus bogs down unless logs are laid on it
            float Half = DesertChallengeKit.FordHalf; const float HalfW = 6.5f, Step = 1f;
            int cols = Mathf.RoundToInt(2f * HalfW / Step) + 1, rows = Mathf.RoundToInt(2f * Half / Step) + 1;
            var v = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                {
                    Vector2 p = c + d * (-Half + i * Step) + r * (-HalfW + j * Step);
                    float edge = Mathf.Clamp01(Mathf.Min(i, rows - 1 - i, j, cols - 1 - j) / 2f);
                    v.Add(new Vector3(p.x, G(p) + 0.03f * edge - 0.06f * (1f - edge), p.y));
                }

            for (int i = 0; i < rows - 1; i++)
                for (int j = 0; j < cols - 1; j++)
                {
                    int a = i * cols + j, b = a + 1, e = a + cols, f = e + 1;
                    tri.Add(a); tri.Add(e); tri.Add(b); tri.Add(b); tri.Add(e); tri.Add(f);
                }

            var mesh = new Mesh { name = "WadiFordMud" }; mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string mp = WaterDir + "/WadiFordMud.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
            var go = new GameObject("WadiFordMud"); go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MudMat();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            var grip = AssetDatabase.LoadAssetAtPath<SurfaceGripConfig>(GripPath);
            if (grip == null) { grip = ScriptableObject.CreateInstance<SurfaceGripConfig>(); AssetDatabase.CreateAsset(grip, GripPath); }
            grip.GripMultiplier = DesertChallengeKit.FordGrip; grip.ExtraRollingResistance = DesertChallengeKit.FordRolling; EditorUtility.SetDirty(grip);
            go.AddComponent<SurfaceGripZone>().Config = grip;
            Taken.Add(new Vector3(c.x, c.y, 13f));

            // boulders in the channel and on the banks: a slalom you can read, never a wall (the lane through the middle stays 5 m wide)
            string[] rocks = { "Own_Desert_Boulder_01", "Own_Desert_Boulder_02", "Own_Desert_Boulder_03", "Own_Desert_Boulder_04", "Own_Desert_Boulder_05", "Own_Desert_Boulder_06" };
            int placed = 0;
            for (int i = 0; i < 40 && placed < 15; i++)
            {
                float along = Rnd(-13f, 13f), lat = (i % 2 == 0 ? -1f : 1f) * Rnd(3.4f, 9f);
                Vector2 p = c + d * along + r * lat;
                if (!Free(p, 1.4f)) continue;
                float sc = Rnd(0.9f, 2.0f);
                GameObject g = DesertPlace.Put(rocks[_rng.Next(rocks.Length)], _root, p.x, p.y, Rnd(0f, 360f), sc, 1.2f, 0.35f, true);
                if (g == null) continue;
                Taken.Add(new Vector3(p.x, p.y, 1.1f * sc)); placed++;
            }

            // logs: lie on the banks on both approaches, across the road line, ready to be shoved into the mud (loose NetworkedProp logs, same list as the pyramid drums)
            var logs = new GameObject("WadiFordLogs").transform; logs.SetParent(_root, false);
            int logN = 0;
            FordLogPoints.Clear();
            for (int i = 0; i < 900 && logN < DesertChallengeKit.FordLogCount; i++)
            {
                float sign = logN < 9 ? -1f : 1f;
                float along = sign * Rnd(Half + 5f, Half + 17f), lat = (_rng.NextDouble() < 0.5 ? -1f : 1f) * Rnd(4.6f, 8.5f);
                Vector2 p = c + d * along + r * lat;
                if (DesertWadi.Cut(p.x, p.y) > 0.02f || DesertWadi.Cut(p.x + d.x * 3f, p.y + d.y * 3f) > 0.02f || DesertWadi.Cut(p.x - d.x * 3f, p.y - d.y * 3f) > 0.02f || !Free(p, 0.9f)) continue;
                var t = new GameObject("FordLog" + logN).transform; t.SetParent(logs, false);
                float gy = Mathf.Max(G(p), G(p + r * 3f), G(p - r * 3f));
                t.SetPositionAndRotation(new Vector3(p.x, gy + 0.4f, p.y), Quaternion.Euler(0f, YawOf(d) + 90f + Rnd(-14f, 14f), 0f));
                FordLogPoints.Add(t);
                Proxy(t, FragileCargo.Game.Art.PropArt.PropKind.Log, new Vector3(DesertChallengeKit.FordLogRadius * 2f, DesertChallengeKit.FordLogRadius * 2f, DesertChallengeKit.FordLogLength), DesertChallengeKit.FordLogRadius);
                Taken.Add(new Vector3(p.x, p.y, 0.9f)); logN++;
            }

            Debug.Log("[DesertWadi] ford logs: " + logN);

            // hazard posts that mark the ford from far off
            foreach (float s in new[] { -1f, 1f }) foreach (float al in new[] { -Half - 1f, Half + 1f }) Post("FordPost", c + d * al + r * (s * 9.2f), 2.6f, G(c + d * al + r * (s * 9.2f)));
            DesertChallenges.Shots.Add(("wadi_ford", Pt(c - d * 22f, 6f), YawOf(d)));
            DesertChallenges.Shots.Add(("wadi_ford_side", Pt(c + r * -16f + d * -4f, 3.6f), YawOf(r)));
        }

        private static void Proxy(Transform at, FragileCargo.Game.Art.PropArt.PropKind kind, Vector3 size, float rest)
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-beatproxies") < 0) return;
            var g = new GameObject("BeatProxy") { hideFlags = HideFlags.HideAndDontSave };
            g.transform.SetPositionAndRotation(at.position + Vector3.down * (0.7f - rest), at.rotation);
            var gfx = new GameObject("Graphics") { hideFlags = HideFlags.HideAndDontSave }; gfx.transform.SetParent(g.transform, false);
            var art = g.AddComponent<FragileCargo.Game.Art.PropArt>(); art.Configure(kind, size);
            typeof(FragileCargo.Game.Art.PropArt).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(art, null);
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
        }

        private static Vector3 Pt(Vector2 p, float up) => new Vector3(p.x, G(p) + up, p.y);

        /// <summary>Plank anchors over every short gap found along the line through <paramref name="c"/> in direction <paramref name="d"/> at lateral <paramref name="lat"/>.</summary>
        private static int Anchors(Transform parent, Vector2 c, Vector2 d, float lat, float half, float widthScale = 1f)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<FragileCargo.FieldBuilding.PlankConfig>("Assets/_Project/ScriptableObjects/Cargo/PlankConfig.asset");
            float th = cfg != null ? cfg.Thickness : 0.15f;
            Vector2 r = Right(d); int n = 0;
            bool inGap = false; float g0 = 0f;
            for (float t = -half; t <= half + 0.05f; t += 0.05f)
            {
                Vector2 p = c + d * t + r * lat;
                bool solid = DesertHeight.Height(p.x, p.y) >= RoadY(p) - DesertChallengeKit.AnchorSolidTolerance;
                if (!solid && !inGap) { inGap = true; g0 = t; }
                if (solid && inGap)
                {
                    inGap = false;
                    float w = t - g0, mid = (g0 + t) * 0.5f;
                    if (w < 1.0f || w > 5.2f) { Debug.Log("[DesertWadi] gap of " + w.ToString("0.0") + " m at lat " + lat + " has no plank anchors (needs 1.0..5.2 m)"); continue; }
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 p2 = c + d * (mid + s * Mathf.Max(1.75f, w * 0.5f)) + r * lat;
                        var a = new GameObject("PlankAnchor"); a.transform.SetParent(parent, false);
                        a.transform.position = new Vector3(p2.x, RoadY(p2) + th, p2.y);
                        a.AddComponent<FragileCargo.FieldBuilding.PlankAnchorPoint>().LoadScale = DesertChallengeKit.SoundPlankScale; a.GetComponent<FragileCargo.FieldBuilding.PlankAnchorPoint>().WidthScale = widthScale; n++;
                    }
                }
            }

            return n;
        }

        // pond: two stepping islets, three plank spans; reeds and rocks round the rim
        private static void BuildPond()
        {
            RoadFrame(DesertWadi.PondArc, out Vector2 c, out Vector2 d); Vector2 r = Right(d);
            var anchors = new GameObject("PondPlankAnchors").transform; anchors.SetParent(_root, false);
            int n = Anchors(anchors, c, d, 0f, 13f, 4.8f / 3.8f);   // pond planks 4.8 m wide (data-only: PlankAnchorPoint.WidthScale), the rest of the game keeps 3.8
            Taken.Add(new Vector3(c.x, c.y, 11f));
            foreach (float s in new[] { -1f, 1f }) foreach (float al in new[] { -12.5f, 12.5f }) Post("PondPost", c + d * al + r * (s * 5.4f), 2.2f, G(c + d * al + r * (s * 5.4f)));   // 5.4 m off the line (was 3.2): a sloppy +-1.5 m line + the trailer swing hit the post (seg 94 HITSTAY StandRailR/PondPost, roll -15, stuck)
            // stone cairns on the islets: a bright marker per islet beside the plank line
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 p = c + d * (s * DesertWadi.IsletOffset) + r * 1.5f;
                DesertPlace.Put("Own_Desert_PadRock_02", _root, p.x, p.y, Rnd(0f, 360f), 0.8f, 0.4f, 0.1f, false);
                for (int k = 0; k < 3; k++) { Vector2 q = c + d * (s * DesertWadi.IsletOffset + Rnd(-1.5f, 1.5f)) - r * Rnd(1.2f, 2.4f); DesertPlace.Put("Own_Desert_Reeds_01", _root, q.x, q.y, Rnd(0f, 360f), Rnd(0.9f, 1.4f), 0.4f, 0.1f); }
            }

            DesertChallenges.Shots.Add(("wadi_pond", Pt(c - d * 24f, 7f), YawOf(d)));
            DesertChallenges.Shots.Add(("wadi_pond_side", Pt(c + r * -22f, 6f), YawOf(r)));
            Debug.Log("[DesertWadi] pond anchors: " + n);
        }

        /// <summary>A kicker with its lip end at along-road offset <paramref name="lipS"/> from c, rising toward the gap when <paramref name="nearSide"/>; tilted to the road grade (DesertChallengeKit).</summary>
        private static GameObject Kicker(string model, Vector2 c, Vector2 d, float lat, float lipS, bool nearSide)
        {
            Vector2 lip = c + Right(d) * lat + d * lipS, toe = lip + d * (nearSide ? -DesertChallengeKit.KickerLen : DesertChallengeKit.KickerLen);
            GameObject g = DesertPlace.Spawn(model, _root);
            if (g == null) return null;
            DesertChallengeKit.KickerPose(toe, lip, out Vector3 pos, out Quaternion rot);
            g.transform.SetPositionAndRotation(pos, rot);
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return g;
        }

        // gap: the broken bridge. left lane = kicker + landing ramp (jump it); right lane = a pillar and two plank spans (build it)
        private static void BuildGap()
        {
            RoadFrame(DesertWadi.GapArc, out Vector2 c, out Vector2 d); Vector2 r = Right(d);
            const float JumpLat = -3.4f;
            // find the gap along the jump lane
            float a = 0f, b = 0f; bool found = false; bool inGap = false;
            for (float t = -14f; t <= 14f; t += 0.05f)
            {
                Vector2 p = c + d * t + r * JumpLat;
                bool solid = DesertHeight.Height(p.x, p.y) >= RoadY(p) - DesertChallengeKit.AnchorSolidTolerance;
                if (!solid && !inGap) { inGap = true; a = t; }
                if (solid && inGap) { b = t; found = true; break; }
            }

            if (found)
            {
                // the lips sit just beyond the 3.2 m bed (on the bank shoulders), not at the far edge of the bank slopes: a 4.4 m jump, not a 9 m one
                float m = (a + b) * 0.5f, lipHalf = DesertWadi.GapHalfBed + 0.6f;
                Kicker("Own_Desert_Kicker_Plank_A", c, d, JumpLat, m - lipHalf, true);
                Kicker("Own_Desert_Kicker_Plank_A", c, d, JumpLat, m + lipHalf, false);
                Debug.Log("[DesertWadi] gap on the jump lane " + (b - a).ToString("0.0") + " m wide at the road line, " + (2f * lipHalf).ToString("0.0") + " m between the kicker lips");
            }
            else Debug.LogWarning("[DesertWadi] no gap found on the jump lane");

            var anchors = new GameObject("GapPlankAnchors").transform; anchors.SetParent(_root, false);
            int n = Anchors(anchors, c, d, DesertWadi.PillarLat, 10f);
            // the middle lane between the kicker and the pillar is a wall of hazard posts so nobody drives into the gap by accident by the pillar side
            foreach (float al in new[] { -5.5f, 5.5f }) foreach (float lat in new[] { -7.2f, 7.2f }) { Vector2 pp = c + d * al + r * lat; Post("GapPost", pp, 2.4f, Mathf.Min(G(pp), G(pp + r * 0.3f), G(pp - r * 0.3f))); }
            foreach (float al in new[] { -8.5f, 8.5f }) { Vector2 pp = c + d * al + r * 0.2f; Post("GapPost", pp, 2.4f, Mathf.Min(G(pp), G(pp + d * 0.3f), G(pp - d * 0.3f))); }
            Taken.Add(new Vector3(c.x, c.y, 14f));
            DesertChallenges.Shots.Add(("wadi_gap", Pt(c - d * 26f, 7f), YawOf(d)));
            DesertChallenges.Shots.Add(("wadi_gap_side", Pt(c + r * -20f, 5f), YawOf(r)));
            DesertChallenges.Shots.Add(("wadi_gap_planks", Pt(c - d * 15f + r * 7.5f, 4f), YawOf(d)));
            Debug.Log("[DesertWadi] gap plank anchors: " + n);
        }

        // ---- vegetation -------------------------------------------------------------------------------------------------------------------------------------------------------------

        private static bool CanPlant(Vector2 p, float roadClear, float minD)
        {
            if (!DesertWadi.Nearest(p.x, p.y, out float d, out _, out _, out _) || d < minD) return false;
            if (DesertWadi.Cut(p.x, p.y) > 0.02f) return false;
            if (DesertWadi.NearPit(p.x, p.y, 4f) && d < 12f) return false;
            if (DesertLayout.NearestTrack(p, roadClear, out _, out _)) return false;
            return true;
        }

        private static void Vegetation()
        {
            var palms = new GameObject("Palms").transform; palms.SetParent(_root, false);
            string[] palmNames = { "Own_Desert_Palm_01", "Own_Desert_Palm_02", "Own_Desert_PalmCluster_01", "Own_Desert_Palm_01", "Own_Desert_Palm_02" };
            int nPalms = 0;
            // groves: clusters along the banks, each a loose ring of 8-14 palms of mixed height
            int groves = 19;
            for (int g = 0; g < groves; g++)
            {
                int k = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(8f, DesertWadi.Count - 8f, (g + (float)_rng.NextDouble() * 0.6f) / groves)), 2, DesertWadi.Count - 3);
                Vector2 sp = DesertWadi.PointAt(k), nx = DesertWadi.PointAt(k + 1) - DesertWadi.PointAt(k - 1); nx.Normalize();
                Vector2 side = new Vector2(nx.y, -nx.x) * (g % 2 == 0 ? 1f : -1f);
                Vector2 centre = sp + side * Rnd(9f, 16f);
                int want = _rng.Next(9, 17);
                for (int i = 0; i < 90 && want > 0; i++)
                {
                    float ang = Rnd(0f, 6.283f), rad = Rnd(1.5f, 12f);
                    Vector2 p = centre + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                    if (!CanPlant(p, 11f, DesertWadi.HalfBed + 4.2f) || !Free(p, 2.6f)) continue;
                    if (Mathf.Max(G(p + Vector2.right * 3f), G(p - Vector2.right * 3f), G(p + Vector2.up * 3f), G(p - Vector2.up * 3f)) - Mathf.Min(G(p + Vector2.right * 3f), G(p - Vector2.right * 3f), G(p + Vector2.up * 3f), G(p - Vector2.up * 3f)) > 0.9f) continue;   // palms stand on level ground, never on a bank
                    string nm = palmNames[_rng.Next(palmNames.Length)];
                    float sc = Rnd(0.95f, 1.5f) * (nm.Contains("Cluster") ? 0.9f : 1f);
                    GameObject go = DesertPlace.Put(nm, palms, p.x, p.y, Rnd(0f, 360f), sc, 1.4f, 0.12f, false);
                    if (go == null) continue;
                    Taken.Add(new Vector3(p.x, p.y, nm.Contains("Cluster") ? 3.2f : 2.2f)); want--; nPalms++;
                }
            }

            // reeds and papyrus-like clumps along the waterline, grass clumps over the carpet, rocks along the banks
            var reeds = new GameObject("Reeds").transform; reeds.SetParent(_root, false);
            int nReeds = 0, nGrass = 0, nRocks = 0;
            for (int k = 1; k < DesertWadi.Count - 1; k++)
            {
                Vector2 sp = DesertWadi.PointAt(k), tg = (DesertWadi.PointAt(k + 1) - DesertWadi.PointAt(k - 1)).normalized, nrm = new Vector2(tg.y, -tg.x);
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int tries = 0; tries < 3; tries++)
                    {
                        if (_rng.NextDouble() > 0.62) continue;
                        Vector2 p = sp + nrm * (s * Rnd(DesertWadi.HalfBed + 0.2f, DesertWadi.HalfBed + 3.6f)) + tg * Rnd(-2.5f, 2.5f);
                        float cut = DesertWadi.Cut(p.x, p.y);
                        if (cut > 0.9f || cut < 0.0f || DesertLayout.NearestTrack(p, 8.5f, out _, out _)) continue;
                        if (DesertPlace.Put("Own_Desert_Reeds_01", reeds, p.x, p.y, Rnd(0f, 360f), Rnd(1.0f, 1.8f), 0.5f, 0.35f) != null) nReeds++;
                    }

                    // DRESSING: waterline stones in tight clusters (3-5 small boulders) now and then, so the bank has rubble instead of bare sand
                    if (_rng.NextDouble() < 0.12)
                    {
                        Vector2 cc = sp + nrm * (s * Rnd(DesertWadi.HalfBed + 0.4f, DesertWadi.HalfBed + 2.6f));
                        int cn = 3 + _rng.Next(3);
                        for (int q = 0; q < cn; q++)
                        {
                            Vector2 p = cc + new Vector2(Rnd(-1.4f, 1.4f), Rnd(-1.4f, 1.4f));
                            float cut2 = DesertWadi.Cut(p.x, p.y);
                            if (cut2 > 0.9f || cut2 < 0.0f || DesertLayout.NearestTrack(p, 8.5f, out _, out _) || !Free(p, 0.5f)) continue;
                            float sc = Rnd(0.22f, 0.55f);
                            if (DesertPlace.Put("Own_Desert_Boulder_0" + (1 + _rng.Next(6)), _root, p.x, p.y, Rnd(0f, 360f), sc, 1f, 0.3f) != null) nRocks++;
                        }
                    }

                    if (_rng.NextDouble() < 0.45)
                    {
                        Vector2 p = sp + nrm * (s * Rnd(DesertWadi.HalfBed + 4f, 24f)) + tg * Rnd(-3f, 3f);
                        if (CanPlant(p, 8f, DesertWadi.HalfBed + 3.5f) && Free(p, 0.9f) && DesertPlace.Put("Own_Desert_GrassClump_01", reeds, p.x, p.y, Rnd(0f, 360f), Rnd(1.0f, 2.0f), 0.6f, 0.05f) != null) { nGrass++; }
                    }

                    if (_rng.NextDouble() < 0.14)
                    {
                        Vector2 p = sp + nrm * (s * Rnd(DesertWadi.HalfBed + 2.5f, 20f));
                        if (CanPlant(p, 9f, DesertWadi.HalfBed + 2.5f) && Free(p, 1.3f))
                        {
                            float sc = Rnd(0.6f, 1.7f);
                            if (DesertPlace.Put("Own_Desert_Boulder_0" + (1 + _rng.Next(6)), _root, p.x, p.y, Rnd(0f, 360f), sc, 1f, 0.25f, sc > 1.1f) != null) { Taken.Add(new Vector3(p.x, p.y, sc)); nRocks++; }
                        }
                    }
                }
            }

            Debug.Log("[DesertWadi] vegetation: palms=" + nPalms + " reeds=" + nReeds + " grass=" + nGrass + " rocks=" + nRocks);
            // the shot of the grove: from the road looking along the stream
            int mid = DesertWadi.Count * 3 / 5;
            Vector2 m = DesertWadi.PointAt(mid), mt = (DesertWadi.PointAt(mid + 4) - DesertWadi.PointAt(mid - 4)).normalized;
            DesertChallenges.Shots.Add(("wadi_grove", Pt(m - mt * 26f + new Vector2(mt.y, -mt.x) * 9f, 5f), YawOf(mt)));
            int up = DesertWadi.Count / 6;
            Vector2 u = DesertWadi.PointAt(up), ut = (DesertWadi.PointAt(up + 4) - DesertWadi.PointAt(up - 4)).normalized;
            DesertChallenges.Shots.Add(("wadi_spring", Pt(u - ut * 24f, 6f), YawOf(ut)));
        }

        private static void Shots()
        {
            // overview: high, from beside the whole stretch looking at the pond
            RoadFrame(DesertWadi.PondArc, out Vector2 c, out Vector2 d);
            Vector2 r = Right(d);
            DesertChallenges.Shots.Add(("wadi_overview", new Vector3(c.x + (r.x * 70f) + (d.x * -90f), G(c) + 46f, c.y + (r.y * 70f) + (d.y * -90f)), YawOf(d * 90f - r * 70f)));
        }
    }
}
