using System;
using System.Collections.Generic;
using System.IO;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Camp dressing pass (owner: "no low-poly shit, more textured, more realistic"): sagging canvas tents (ridge pole, guy ropes, pegs, door flap, stitched weave, ground dirt),
    /// a real campfire (charred logs, ring stones, flame/ember/smoke particles, flickering light, tripod pot), burlap sacks, Poly Haven crates and barrels, plank huts with
    /// thatch, hanging lanterns, laundry lines and tarps. Visual only: colliders are still the simple Boxify boxes the old shapes had. Meshes are generated into Art/Camps/Meshes.
    /// </summary>
    public static partial class AmazonSettlements
    {
        private const string MeshDir = CampDir + "Meshes/";

        private static Material _rope, _burlap, _charred, _endGrain, _endGrainBurnt, _interior, _groundsheet, _lanternMetal, _lanternGlow;
        private static Material _flameMat, _glowMat, _emberMat, _smokeMat, _haloMat;
        private static Texture2D _seamTex;
        private static readonly Dictionary<string, Material> CanvasMats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        // ---------------------------------------------------------------- materials and textures

        private static void MakeDressingMaterials()
        {
            CanvasMats.Clear();
            MeshCache.Clear();
            Directory.CreateDirectory(MeshDir);
            string seam = TexDir + "canvas_seams.png", soft = TexDir + "fx_soft.png", tongue = TexDir + "fx_flame.png";
            if (!File.Exists(seam)) BakeCanvasTexture(seam);
            if (!File.Exists(soft)) BakeFxTexture(soft, false);
            if (!File.Exists(tongue)) BakeFxTexture(tongue, true);
            AssetDatabase.Refresh();
            Import(seam, false); Import(soft, false); Import(tongue, false);
            _seamTex = AssetDatabase.LoadAssetAtPath<Texture2D>(seam);

            string hd = TexDir + "hessian_380_diff.jpg", hn = TexDir + "hessian_380_nor.jpg";
            _rope = Mat("CampRope", hd, hn, new Color(0.62f, 0.5f, 0.34f), new Vector2(1f, 1f), 0.05f, false);
            _burlap = Mat("CampBurlap", hd, hn, new Color(0.86f, 0.7f, 0.48f), new Vector2(3f, 3f), 0.04f, false);
            _charred = Mat("CampCharred", TexDir + "bark_brown_01_diff.jpg", TexDir + "bark_brown_01_nor.jpg", new Color(0.2f, 0.17f, 0.15f), new Vector2(1f, 3f), 0.06f, false);
            _endGrain = Mat("CampEndGrain", TexDir + "raw_plank_wall_diff.jpg", TexDir + "raw_plank_wall_nor.jpg", new Color(0.82f, 0.68f, 0.5f), Vector2.one, 0.1f, false);
            _endGrainBurnt = Mat("CampEndGrainBurnt", TexDir + "raw_plank_wall_diff.jpg", TexDir + "raw_plank_wall_nor.jpg", new Color(0.14f, 0.11f, 0.09f), Vector2.one, 0.05f, false);
            _interior = Colour("CampInterior", new Color(0.035f, 0.03f, 0.026f), false);
            _groundsheet = CanvasMat("CampGroundsheet", new Color(0.32f, 0.33f, 0.22f));
            _lanternMetal = Colour("LanternMetal", new Color(0.1f, 0.095f, 0.09f), false);
            _lanternMetal.SetFloat("_Metallic", 0.7f); _lanternMetal.SetFloat("_Smoothness", 0.45f);
            _lanternGlow = Colour("LanternGlow", new Color(1f, 0.72f, 0.32f), true);
            _lanternGlow.SetColor("_EmissionColor", new Color(2.6f, 1.5f, 0.55f));
            _flameMat = FxParticleMat("FireFlame", tongue, new Color(2f, 1.6f, 1f, 1f), true);
            _glowMat = FxParticleMat("FireGlow", soft, new Color(1f, 0.6f, 0.25f, 0.5f), true);
            _emberMat = FxParticleMat("FireEmber", soft, new Color(3f, 1.6f, 0.6f, 1f), true);
            _smokeMat = FxParticleMat("FireSmoke", soft, new Color(0.5f, 0.48f, 0.45f, 1f), false);
            _haloMat = FxParticleMat("LanternHalo", soft, new Color(1f, 0.68f, 0.3f, 0.55f), true);
            AssetDatabase.SaveAssets();
        }

        private static Material CanvasMat(string name, Color tint)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", _seamTex);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", 0.1f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Cull", 0f);
            var hd = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "hessian_380_diff.jpg");
            var hn = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "hessian_380_nor.jpg");
            m.SetTexture("_DetailAlbedoMap", hd);
            m.SetTexture("_DetailNormalMap", hn);
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(7f, 7f));
            m.SetTextureScale("_DetailNormalMap", new Vector2(7f, 7f));
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.SetFloat("_DetailNormalMapScale", 1.4f);
            m.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(m);
            CanvasMats[name] = m;
            return m;
        }

        /// <summary>Canvas material for a legacy tarp material (colour family kept, desaturated to the art baseline).</summary>
        private static Material CanvasFor(Material tarp)
        {
            string n = tarp != null ? tarp.name : "";
            string key = n == "TarpOrange" ? "CampCanvasOchre" : n == "TarpBlue" ? "CampCanvasTeal" : n == "TarpRed" ? "CampCanvasRust" : n == "TarpOlive" ? "CampCanvasOlive" : "CampCanvasSand";
            if (CanvasMats.TryGetValue(key, out Material have)) return have;
            Color c = key == "CampCanvasOchre" ? new Color(0.86f, 0.52f, 0.2f) : key == "CampCanvasTeal" ? new Color(0.28f, 0.52f, 0.56f) : key == "CampCanvasRust" ? new Color(0.68f, 0.26f, 0.18f)
                : key == "CampCanvasOlive" ? new Color(0.58f, 0.6f, 0.38f) : new Color(0.82f, 0.74f, 0.55f);
            return CanvasMat(key, c);
        }

        private static Material FxParticleMat(string name, string texPath, Color tint, bool additive)
        {
            string path = MatDir + name + ".mat";
            Shader sh = Shader.Find("FragileCargo/FirePart");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_Tint", tint);
            m.SetFloat("_SrcB", 1f);
            m.SetFloat("_DstB", additive ? 1f : 10f);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Tileable (in u) light canvas: panel seam with a hem fold and two rows of dashed stitching at u = 0, soft cloud mottling, and ground dirt + splatter + rain streaks. v = 0 is the ground, v = 1 the ridge.</summary>
        private static void BakeCanvasTexture(string path)
        {
            const int W = 512, H = 512;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = y / (H - 1f);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float cloud = Mathf.Lerp(Mathf.PerlinNoise(u * 5f + 3f, v * 6f + 7f), Mathf.PerlinNoise(u * 5f - 2f, v * 6f + 7f), u);
                    float c = 0.86f + (cloud - 0.5f) * 0.14f;
                    float d = Mathf.Min(u, 1f - u);
                    float side = (x < W / 2 ? x : W - x);
                    if (d < 0.05f) c *= 0.94f;
                    if (Mathf.Abs(d - 0.05f) < 0.0022f) c *= 0.74f;
                    if (d < 0.0035f) c *= 0.8f;
                    bool dash = (y / 6) % 2 == 0;
                    if (dash && (Mathf.Abs(d - 0.02f) < 0.0016f || Mathf.Abs(d - 0.034f) < 0.0016f)) c = 0.3f;
                    float streak = Mathf.PerlinNoise(u * 60f, v * 1.5f);
                    c *= 1f - Mathf.Clamp01(streak - 0.55f) * 0.25f * Mathf.Clamp01(v * 1.3f);
                    float dn = Mathf.PerlinNoise(u * 16f + 11f, v * 12f + 4f);
                    float k = Mathf.Clamp01((0.2f - v + (dn - 0.5f) * 0.22f) / 0.14f);
                    float grain = Mathf.PerlinNoise(u * 140f, v * 140f);
                    float splat = (grain > 0.74f && v < 0.45f) ? 0.78f : 1f;
                    Color dirt = new Color(0.36f, 0.26f, 0.18f);
                    Color col = new Color(c, c * 0.975f, c * 0.93f);
                    col = Color.Lerp(col, dirt * (0.8f + grain * 0.3f), k * 0.88f) * splat;
                    px[y * W + x] = new Color32((byte)(Mathf.Clamp01(col.r) * 255f), (byte)(Mathf.Clamp01(col.g) * 255f), (byte)(Mathf.Clamp01(col.b) * 255f), 255);
                }
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        /// <summary>Particle textures: a soft round blob, or a flame tongue (narrow base, bulge, pointed licking tip).</summary>
        private static void BakeFxTexture(string path, bool tongue)
        {
            int W = tongue ? 128 : 128, H = tongue ? 256 : 128;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float nx = (x + 0.5f) / W * 2f - 1f, ny = (y + 0.5f) / H, a;
                    if (tongue)
                    {
                        float wob = Mathf.Sin(ny * 9f) * 0.06f * ny;
                        float half = 0.52f * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(ny * 0.92f + 0.04f) * Mathf.PI), 0.7f) * (1f - ny * 0.55f);
                        float d = Mathf.Abs(nx - wob) / Mathf.Max(0.001f, half);
                        a = Mathf.Clamp01(1f - d);
                        a = a * a * (3f - 2f * a);
                        a *= Mathf.Clamp01(ny * 8f) * Mathf.Clamp01((1f - ny) * 3f);
                    }
                    else
                    {
                        float r = Mathf.Sqrt(nx * nx + (ny * 2f - 1f) * (ny * 2f - 1f));
                        a = Mathf.Clamp01(1f - r);
                        a = a * a * (3f - 2f * a);
                    }

                    px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        // ---------------------------------------------------------------- procedural mesh helper

        private sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            public readonly List<int> T2 = new List<int>();

            /// <summary>(nu+1) x (nv+1) grid; the winding is chosen so the geometric normals agree with the supplied ones (so it renders right whatever the parametrisation).</summary>
            public void Grid(int nu, int nv, Func<int, int, Vector3> pos, Func<int, int, Vector3> nor, Func<int, int, Vector2> uv, List<int> into = null)
            {
                into = into ?? T;
                int b = V.Count;
                for (int i = 0; i <= nu; i++)
                {
                    for (int j = 0; j <= nv; j++) { V.Add(pos(i, j)); N.Add(nor(i, j).normalized); UV.Add(uv(i, j)); }
                }

                float agree = 0f;
                for (int i = 0; i < nu; i++)
                {
                    for (int j = 0; j < nv; j++)
                    {
                        int a = b + i * (nv + 1) + j;
                        agree += Vector3.Dot(Vector3.Cross(V[a + 1] - V[a], V[a + nv + 1] - V[a]), N[a]);
                    }
                }

                bool flip = agree < 0f;
                for (int i = 0; i < nu; i++)
                {
                    for (int j = 0; j < nv; j++)
                    {
                        int a = b + i * (nv + 1) + j, bb = a + 1, c = a + nv + 1, d = c + 1;
                        if (!flip) { into.Add(a); into.Add(bb); into.Add(c); into.Add(bb); into.Add(d); into.Add(c); }
                        else { into.Add(a); into.Add(c); into.Add(bb); into.Add(bb); into.Add(c); into.Add(d); }
                    }
                }
            }

            /// <summary>Flat disc fan from <paramref name="centre"/> over <paramref name="ring"/>, facing <paramref name="normal"/>.</summary>
            public void Fan(Vector3 centre, List<Vector3> ring, Vector3 normal, Func<Vector3, Vector2> uv, List<int> into)
            {
                int c = V.Count;
                V.Add(centre); N.Add(normal); UV.Add(uv(centre));
                foreach (Vector3 q in ring) { V.Add(q); N.Add(normal); UV.Add(uv(q)); }
                for (int i = 0; i < ring.Count - 1; i++)
                {
                    int a = c + 1 + i, bb = a + 1;
                    Vector3 g = Vector3.Cross(V[a] - centre, V[bb] - centre);
                    if (Vector3.Dot(g, normal) >= 0f) { into.Add(c); into.Add(a); into.Add(bb); } else { into.Add(c); into.Add(bb); into.Add(a); }
                }
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, UV);
                if (T2.Count > 0) { m.subMeshCount = 2; m.SetTriangles(T, 0); m.SetTriangles(T2, 1); } else m.SetTriangles(T, 0);
                m.RecalculateBounds(); m.RecalculateTangents();
                return m;
            }
        }

        private static Mesh SaveMesh(Mesh m)
        {
            string path = MeshDir + m.name + ".asset";
            var have = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (have != null) { EditorUtility.CopySerialized(m, have); Object.DestroyImmediate(m); return have; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static GameObject MeshGo(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // ---------------------------------------------------------------- logs, ropes, pegs

        private static Mesh LogMesh(float radius, float len, int seed)
        {
            string key = "Log_r" + Mathf.RoundToInt(radius * 100f) + "_l" + Mathf.RoundToInt(len * 10f) + "_s" + (seed % 5);
            if (MeshCache.TryGetValue(key, out Mesh cached)) return cached;
            const int seg = 12, rings = 7;
            float ph1 = (seed * 1.7f) % 6.28f, ph2 = (seed * 2.9f) % 6.28f;
            var mb = new MB();
            var ringBottom = new List<Vector3>(); var ringTop = new List<Vector3>();
            Func<int, int, Vector3> pos = (r, s) =>
            {
                float t = r / (float)rings, a = s / (float)seg * Mathf.PI * 2f;
                float wob = 1f + 0.055f * Mathf.Sin(a * 2f + t * 3f + ph1) + 0.04f * Mathf.Sin(a * 3f - t * 5f + ph2) + 0.022f * Mathf.Sin(a * 7f + t * 2f);
                float rad = radius * Mathf.Lerp(1.04f, 0.95f, t) * wob;
                return new Vector3(Mathf.Cos(a) * rad, (t - 0.5f) * len, Mathf.Sin(a) * rad);
            };
            mb.Grid(rings, seg, pos, (r, s) => { Vector3 q = pos(r, s); return new Vector3(q.x, 0f, q.z); }, (r, s) => new Vector2(s / (float)seg, (r / (float)rings) * len / (radius * 6.28f)));
            for (int s = 0; s <= seg; s++) { ringBottom.Add(pos(0, s)); ringTop.Add(pos(rings, s)); }
            mb.Fan(new Vector3(0f, -len * 0.5f, 0f), ringBottom, Vector3.down, q => new Vector2(0.5f + q.x / (radius * 2.2f), 0.5f + q.z / (radius * 2.2f)), mb.T2);
            mb.Fan(new Vector3(0f, len * 0.5f, 0f), ringTop, Vector3.up, q => new Vector2(0.5f + q.x / (radius * 2.2f), 0.5f + q.z / (radius * 2.2f)), mb.T2);
            Mesh m = SaveMesh(mb.Build(key));
            MeshCache[key] = m;
            return m;
        }

        /// <summary>A real log (bark side + cut ends) from <paramref name="a"/> to <paramref name="b"/> (parent-local).</summary>
        private static GameObject Log(Transform p, string name, Vector3 a, Vector3 b, float radius, int seed, Material bark = null, Material end = null)
        {
            Vector3 d = b - a;
            Mesh m = LogMesh(radius, d.magnitude, seed);
            var go = new GameObject(name);
            go.transform.SetParent(p, false);
            go.transform.localPosition = (a + b) * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized) * Quaternion.Euler(0f, seed * 47f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { bark ?? _bark, end ?? _endGrain };
            return go;
        }

        private static GameObject Rope(Transform p, Vector3 a, Vector3 b, float radius = 0.014f, string name = "Rope")
        {
            var go = Prim(PrimitiveType.Cylinder, p, name, (a + b) * 0.5f, new Vector3(radius * 2f, (b - a).magnitude * 0.5f, radius * 2f), Quaternion.FromToRotation(Vector3.up, b - a), _rope);
            return go;
        }

        private static void Peg(Transform p, Vector3 at, Vector3 leanTowards)
        {
            Vector3 dir = (Vector3.up * 1f + (leanTowards - at).normalized * 0.45f).normalized;
            Prim(PrimitiveType.Cylinder, p, "Peg", at + dir * 0.09f, new Vector3(0.04f, 0.12f, 0.04f), Quaternion.FromToRotation(Vector3.up, dir), _dark);
        }

        // ---------------------------------------------------------------- Poly Haven kit placement

        /// <summary>World bounds from mesh bounds and transforms (Renderer.bounds is stale for freshly instantiated FBX hierarchies).</summary>
        private static Bounds WorldBounds(GameObject go)
        {
            Bounds b = new Bounds();
            bool any = false;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds lb = mf.sharedMesh.bounds;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 q = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }

            return b;
        }

        /// <summary>Spawns a Poly Haven kit prop scaled to <paramref name="height"/> metres with its base centre at world <paramref name="foot"/> (null if the kit is absent).</summary>
        private static GameObject Kit(Transform parent, string id, Vector3 foot, float yaw, float height)
        {
            // Perf pass 2: the Poly Haven crates/barrels/pots are 1.5-11k tris with one material per part; our own Blender props are 300-1500 tris on shared role materials.
            string own = id == "wooden_crate_01" ? "SM_Gen_Prop_Crate_01" : id == "old_military_crate" ? "SM_Gen_Prop_Crate_03" : id == "barrel_01" ? "SM_Gen_Prop_Barrel_Metal_01"
                : id == "barrel_03" ? "SM_Gen_Prop_Barrel_Wood_01" : id == "pot_enamel_01" ? "SM_Gen_Prop_Barrel_Metal_02" : null;
            GameObject go = own != null && VendorProps.Available ? VendorProps.Spawn(own) : null;
            if (go == null) go = AmazonPropKit.Spawn("PH_" + id);
            if (go == null) return null;
            go.name = id;
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            Bounds b = WorldBounds(go);
            // fc-camp2: some Poly Haven FBX (barrel_03) import lying on their side; stand them up on their longest axis before sizing
            if (id.StartsWith("barrel") && Mathf.Max(b.size.x, b.size.z) > b.size.y * 1.15f)
                go.transform.rotation = Quaternion.Euler(b.size.x > b.size.z ? 0f : 90f, 0f, b.size.x > b.size.z ? 90f : 0f);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            b = WorldBounds(go);
            go.transform.localScale = Vector3.one * (height / Mathf.Max(0.001f, b.size.y));
            b = WorldBounds(go);
            go.transform.position += foot - new Vector3(b.center.x, b.min.y, b.center.z);
            return go;
        }

        private static Vector3 Ground(Vector3 xz, float dy = 0f) => new Vector3(xz.x, G(xz.x, xz.z) + dy, xz.z);

        private static void CrateAt(Transform p, Vector3 foot, float yaw, bool military, float height = 1.05f)
        {
            GameObject g = Kit(p, military ? "old_military_crate" : "wooden_crate_01", foot, yaw, military ? height * 0.6f : height);
            if (g == null) VendorProps.PlaceOnGround("SM_Gen_Prop_Crate_01", p, foot, yaw, height);
        }

        private static void BarrelAt(Transform p, Vector3 xz, float yaw, int k)
        {
            bool red = k % 4 == 3;
            GameObject g = Kit(p, red ? "barrel_01" : "barrel_03", Ground(xz), yaw, 0.95f);
            if (g == null) Prop(p, "SM_Gen_Prop_Barrel_Wood_01", xz, yaw);
        }

        // ---------------------------------------------------------------- sacks and pallets

        private static Mesh SackMesh(int seed)
        {
            string key = "Sack_" + (seed % 3);
            if (MeshCache.TryGetValue(key, out Mesh cached)) return cached;
            const int seg = 18, rings = 16;
            float ph = seed * 2.1f;
            var mb = new MB();
            Func<int, int, Vector3> pos = (r, s) =>
            {
                float t = r / (float)rings, a = s / (float)seg * Mathf.PI * 2f;
                float body = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(0.06f + t * 0.8f) * Mathf.PI), 0.5f);
                float neck = t > 0.82f ? Mathf.Lerp(1f, 0.24f, Mathf.SmoothStep(0f, 1f, (t - 0.82f) / 0.1f)) : 1f;
                float flare = t > 0.93f ? 1f + (t - 0.93f) * 6f : 1f;
                float rad = 0.27f * body * neck * flare * (1f + 0.07f * Mathf.Sin(a * 5f + t * 6f + ph) + 0.05f * Mathf.Sin(a * 9f - t * 3f));
                float sag = t > 0.78f ? (t - 0.78f) * (t - 0.78f) * 1.6f : 0f;
                return new Vector3(Mathf.Cos(a) * rad * 1.15f + sag * 0.9f, t * 0.74f, Mathf.Sin(a) * rad * 0.82f);
            };
            mb.Grid(rings, seg, pos, (r, s) => { Vector3 q = pos(r, s); return new Vector3(q.x, (r > rings - 2 ? 0.8f : 0.1f), q.z); }, (r, s) => new Vector2(s / (float)seg * 2f, r / (float)rings * 1.6f));
            Mesh m = SaveMesh(mb.Build(key));
            MeshCache[key] = m;
            return m;
        }

        private static void SackAt(Transform p, Vector3 foot, float yaw, int seed, float scale = 1f)
        {
            var go = MeshGo(p, "Sack", SackMesh(seed), _burlap, foot, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
        }

        private static void SackHeap(Transform p, Vector3 foot, float yaw, int seed)
        {
            var rnd = new System.Random(seed);
            Vector3[] o = { new Vector3(-0.3f, 0f, 0f), new Vector3(0.32f, 0f, 0.02f), new Vector3(0f, 0f, -0.45f), new Vector3(0.02f, 0.4f, -0.2f) };
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < o.Length; i++)
            {
                Vector3 at = foot + q * o[i];
                SackAt(p, at, yaw + rnd.Next(-35, 35) + i * 60f, seed + i, 0.95f + (float)rnd.NextDouble() * 0.15f);
            }
        }

        private static GameObject Pallet(Transform parent, Vector3 localPos, float w, float d)
        {
            var root = new GameObject("Pallet");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            for (int i = 0; i < 3; i++) Cube(root.transform, "Stringer", new Vector3(0f, 0.06f, -d * 0.5f + 0.1f + i * (d - 0.2f) * 0.5f), new Vector3(w, 0.1f, 0.14f), _dark);
            int slats = 9;
            for (int i = 0; i < slats; i++)
                Cube(root.transform, "Slat", new Vector3(-w * 0.5f + 0.15f + i * (w - 0.3f) / (slats - 1), 0.125f, 0f), new Vector3(0.28f, 0.035f, d), _wood, 0f);
            return root;
        }

        // ---------------------------------------------------------------- tent

        /// <summary>audit3: nudge a footprint (half extents hx,hz rotated by yaw) to the flattest ground within +-r metres (1 m steps) without moving closer to the track than it already was (min 6 m).</summary>
        private static Vector3 Flattest(Vector3 pos, float yaw, float hx, float hz, float r)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float d0 = Mathf.Min(6f, FragileCargo.Game.Art.TrackPath.DistanceTo(pos.x, pos.z));
            Vector3 best = pos; float bestScore = float.MaxValue;
            int n = Mathf.RoundToInt(r);
            for (int ox = -n; ox <= n; ox++) for (int oz = -n; oz <= n; oz++)
            {
                Vector3 c = pos + new Vector3(ox, 0f, oz);
                if (FragileCargo.Game.Art.TrackPath.DistanceTo(c.x, c.z) < d0 + hz * 0.3f && (ox != 0 || oz != 0)) continue;
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (Vector3 k in new[] { new Vector3(-hx, 0f, -hz), new Vector3(hx, 0f, -hz), new Vector3(-hx, 0f, hz), new Vector3(hx, 0f, hz), Vector3.zero })
                {
                    Vector3 w = q * k; float gh = G(c.x + w.x, c.z + w.z);
                    lo = Mathf.Min(lo, gh); hi = Mathf.Max(hi, gh);
                }
                float score = (hi - lo) + (ox * ox + oz * oz) * 0.06f;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        // ---------------------------------------------------------------- audit5: footings that follow the ground

        private static Material _footStone;
        private static Material FootStone() => _footStone != null ? _footStone : (_footStone = Colour("CampFootingStone", new Color(0.31f, 0.24f, 0.17f), false));

        /// <summary>Terrain height under a parent-local point, relative to the pivot's own height.</summary>
        private static float GroundLocal(Transform p, Vector3 local)
        {
            Vector3 w = p.TransformPoint(new Vector3(local.x, 0f, local.z));
            return G(w.x, w.z) - p.position.y;
        }

        /// <summary>Lowest / highest local ground over a footprint (hx, hz half extents, 5 x 5 samples).</summary>
        private static void GroundRange(Transform p, float hx, float hz, out float lo, out float hi)
        {
            lo = float.MaxValue; hi = float.MinValue;
            for (int i = 0; i < 5; i++) for (int j = 0; j < 5; j++)
            {
                float gy = GroundLocal(p, new Vector3((i / 2f - 1f) * hx, 0f, (j / 2f - 1f) * hz));
                lo = Mathf.Min(lo, gy); hi = Mathf.Max(hi, gy);
            }
        }

        private static Transform FootingRoot(Transform p)
        {
            Transform t = p.Find("Footing");
            if (t == null) { var go = new GameObject("Footing"); go.transform.SetParent(p, false); t = go.transform; }
            return t;
        }

        /// <summary>Stack of rough stones from the real ground at local (x, z) up to local height <paramref name="topY"/>. Marks the object as hand-footed (the ground-snap pass leaves it alone).</summary>
        private static void StonePier(Transform p, float x, float z, float topY, float width, int seed)
        {
            Transform f = FootingRoot(p);
            float gy = GroundLocal(p, new Vector3(x, 0f, z)) - 0.15f, h = topY - gy;
            if (h < 0.1f) return;
            int n = Mathf.Max(1, Mathf.CeilToInt(h / 0.34f));
            float step = h / n;
            var rnd = new System.Random(seed * 31 + 7);
            for (int k = 0; k < n; k++)
            {
                float w = width * (1.2f - 0.3f * (k + 0.5f) / n) * (0.9f + (float)rnd.NextDouble() * 0.2f);
                Cube(f, "Stone", new Vector3(x + ((float)rnd.NextDouble() - 0.5f) * 0.12f, gy + step * (k + 0.5f), z + ((float)rnd.NextDouble() - 0.5f) * 0.12f), new Vector3(w, step * 1.1f, w * (0.85f + (float)rnd.NextDouble() * 0.25f)), FootStone(), (float)rnd.NextDouble() * 90f);
            }
        }

        private static void Tent(Transform parent, Vector3 pos, float yaw, float w, float len, Material cloth)
        {
            pos = Flattest(pos, yaw, w * 0.5f, len * 0.5f, 1.5f);
            Transform p = Pivot(parent, "Tent", pos, yaw);
            // the tent stands on a timber deck level with the highest ground under it; thin posts carry the downhill side
            GroundRange(p, w * 0.5f + 0.45f, len * 0.5f + 0.45f, out float glo, out float ghi);
            p.position += Vector3.up * (ghi + 0.06f);
            TentDeck(p, w + 0.9f, len + 0.9f);
            float H = Mathf.Min(2.15f, w * 0.46f), wallH = 0.5f;
            int seed = (int)(Mathf.Abs(pos.x * 13f + pos.z * 7f) % 997f) + 1;
            Mesh canvas = TentMesh(w, len, H, wallH, seed, out Mesh dark);
            Material cm = CanvasFor(cloth);
            MeshGo(p, "Canvas", canvas, cm, Vector3.zero, Quaternion.identity);
            MeshGo(p, "DoorInterior", dark, _interior, Vector3.zero, Quaternion.identity);
            Cube(p, "Groundsheet", new Vector3(0f, 0.03f, 0f), new Vector3(w * 0.9f, 0.04f, len * 0.94f), _groundsheet);
            float zf = len * 0.5f, zb = -len * 0.5f;
            // ridge pole + the two upright poles that carry it (the front one frames the door)
            Log(p, "RidgePole", new Vector3(0f, H + 0.03f, zb - 0.22f), new Vector3(0f, H + 0.03f, zf + 0.22f), 0.035f, seed, _bark);
            Log(p, "PoleFront", new Vector3(0f, -0.15f, zf + 0.05f), new Vector3(0f, H + 0.07f, zf + 0.05f), 0.04f, seed + 1, _bark);
            Log(p, "PoleBack", new Vector3(0f, -0.15f, zb - 0.05f), new Vector3(0f, H + 0.07f, zb - 0.05f), 0.04f, seed + 2, _bark);
            Boxify(p);
            // guy ropes to pegs: front and back along the ridge, and two per side from the eaves
            Vector3 topF = new Vector3(0f, H + 0.02f, zf + 0.05f), topB = new Vector3(0f, H + 0.02f, zb - 0.05f);
            Vector3 pegF = new Vector3(0f, 0f, zf + 1.9f), pegB = new Vector3(0f, 0f, zb - 1.9f);
            GuyTo(p, topF, pegF); GuyTo(p, topB, pegB);
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float fz in new[] { 0.62f, -0.62f })
                {
                    Vector3 eave = new Vector3(sx * (w * 0.5f + 0.03f), wallH + 0.12f, zf * fz);
                    GuyTo(p, eave, new Vector3(sx * (w * 0.5f + 1.35f), 0f, zf * fz * 1.25f));
                }
            }

            // door tie-back cord and a small lantern on the front pole
            Rope(p, new Vector3(w * 0.14f, wallH + 0.55f, zf + 0.03f), new Vector3(w * 0.3f, 0.7f, zf + 0.12f), 0.01f, "DoorTie");
            HangingLantern(p, new Vector3(-0.36f, H * 0.58f, zf + 0.22f), 0.7f, false);
            Debug.Log("[CampDressing] tent at " + p.position.ToString("F1") + " yaw " + yaw.ToString("F0"));
        }

        /// <summary>Plank deck (top at local y 0) on timber posts that reach the real ground, braced where tall, with steps up to the door (+z). Marked "Footing" so the ground snap leaves it.</summary>
        private static void TentDeck(Transform p, float w, float len)
        {
            Transform f = FootingRoot(p);
            int n = Mathf.CeilToInt(w / 0.42f);
            float pw = w / n;
            for (int k = 0; k < n; k++) Cube(f, "Plank", new Vector3((k + 0.5f) * pw - w * 0.5f, -0.05f, (k % 3 - 1) * 0.03f), new Vector3(pw - 0.025f, 0.09f, len), k % 3 == 1 ? _dark : _wood);
            float hx = w * 0.5f - 0.14f, hz = len * 0.5f - 0.14f;
            foreach (float s in new[] { -1f, 1f })
            {
                Cube(f, "Joist", new Vector3(s * hx, -0.17f, 0f), new Vector3(0.14f, 0.16f, len - 0.1f), _bark);
                Cube(f, "Joist", new Vector3(0f, -0.17f, s * hz), new Vector3(w - 0.1f, 0.16f, 0.14f), _bark);
            }

            var foot = new Vector3[3, 3];
            for (int ix = 0; ix < 3; ix++) for (int iz = 0; iz < 3; iz++)
            {
                Vector3 at = new Vector3((ix - 1) * hx, 0f, (iz - 1) * hz);
                float gy = GroundLocal(p, at);
                foot[ix, iz] = new Vector3(at.x, gy, at.z);
                if (gy < -0.2f) Cube(f, "Post", new Vector3(at.x, (gy - 0.25f - 0.1f) * 0.5f, at.z), new Vector3(0.17f, -0.1f - (gy - 0.25f), 0.17f), _bark);
            }

            // cross braces on the two long sides and the ends, only where there is daylight under the deck
            for (int k = 0; k < 2; k++)
                foreach (int side in new[] { 0, 2 })
                {
                    Brace(f, foot[side, k], foot[side, k + 1], k);
                    Brace(f, foot[k, side], foot[k + 1, side], k);
                }

            // steps run out from the door until they reach the ground, on two stringers
            Vector3 top = new Vector3(0f, -0.1f, len * 0.5f), last = top;
            for (int k = 1; k <= 16; k++)
            {
                var at = new Vector3(0f, -0.24f * k, len * 0.5f + 0.3f * k - 0.12f);
                if (at.y < GroundLocal(p, at) + 0.04f) break;
                Cube(f, "Step", at, new Vector3(1.1f, 0.09f, 0.34f), _wood);
                last = at;
            }

            if (last == top) return;
            Vector3 end = last + new Vector3(0f, -0.24f, 0.2f);
            foreach (float s in new[] { -0.52f, 0.52f })
                Cube(f, "Stringer", (top + end) * 0.5f + Vector3.right * s, new Vector3(0.08f, 0.16f, (end - top).magnitude), _bark).transform.localRotation = Quaternion.LookRotation(end - top);
        }

        private static void Brace(Transform f, Vector3 a, Vector3 b, int flip)
        {
            if (Mathf.Min(-a.y, -b.y) < 0.6f) return;
            Vector3 from = flip == 0 ? a : new Vector3(a.x, -0.2f, a.z), to = flip == 0 ? new Vector3(b.x, -0.2f, b.z) : b;
            Cube(f, "Brace", (from + to) * 0.5f, new Vector3(0.09f, 0.09f, (to - from).magnitude), _dark).transform.localRotation = Quaternion.LookRotation(to - from);
        }

        private static void GuyTo(Transform p, Vector3 from, Vector3 peg)
        {
            peg.y = GroundLocal(p, peg); // audit5: stakes are driven into the real ground, not a flat plane
            Rope(p, from, peg + Vector3.up * 0.08f, 0.012f, "Guy");
            Peg(p, peg, from);
        }

        private static Mesh TentMesh(float w, float len, float H, float wallH, int seed, out Mesh interior)
        {
            const float baseY = -0.2f;
            float hw = w * 0.5f;
            var pts = new List<Vector2>(); var nrm = new List<Vector2>(); var slopeT = new List<float>();
            for (int i = 0; i <= 2; i++) { pts.Add(new Vector2(-hw, baseY + (wallH - baseY) * i / 2f)); nrm.Add(new Vector2(-1f, 0f)); slopeT.Add(0f); }
            Vector2 eaveL = new Vector2(-hw, wallH), eaveR = new Vector2(hw, wallH), ridge = new Vector2(0f, H);
            Vector2 outL = new Vector2(-(H - wallH), hw).normalized, outR = new Vector2(H - wallH, hw).normalized;
            float slopeLen = (ridge - eaveL).magnitude, sag = slopeLen * 0.05f;
            for (int k = 1; k <= 10; k++) { float t = k / 10f; pts.Add(Vector2.Lerp(eaveL, ridge, t) - outL * sag * Mathf.Sin(Mathf.PI * t)); nrm.Add(outL); slopeT.Add(t); }
            int ridgeIdx = pts.Count - 1;
            for (int k = 9; k >= 0; k--) { float t = k / 10f; pts.Add(Vector2.Lerp(eaveR, ridge, t) - outR * sag * Mathf.Sin(Mathf.PI * t)); nrm.Add(outR); slopeT.Add(t); }
            for (int i = 1; i <= 2; i++) { pts.Add(new Vector2(hw, wallH + (baseY - wallH) * i / 2f)); nrm.Add(new Vector2(1f, 0f)); slopeT.Add(0f); }
            var arc = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) arc[i] = arc[i - 1] + (pts[i] - pts[i - 1]).magnitude;
            float half = arc[ridgeIdx], total = arc[pts.Count - 1];
            const int M = 16;
            float sd = seed * 0.37f;
            var mb = new MB();
            mb.Grid(pts.Count - 1, M,
                (i, j) =>
                {
                    float jj = j / (float)M, z = Mathf.Lerp(-len * 0.5f, len * 0.5f, jj), env = Mathf.Sin(Mathf.PI * jj);
                    float st = slopeT[i];
                    float off = 0.05f * env * Mathf.Sin(Mathf.PI * st) * Mathf.Sin(jj * Mathf.PI * 3f + sd)
                              + 0.07f * env * (st > 0f ? (1f - st) * (1f - st) : 0f) * Mathf.Sin(jj * Mathf.PI * 5f + sd * 1.3f);
                    return new Vector3(pts[i].x + nrm[i].x * off, pts[i].y + nrm[i].y * off, z);
                },
                (i, j) => new Vector3(nrm[i].x, nrm[i].y, 0f),
                (i, j) => new Vector2(Mathf.Lerp(-len * 0.5f, len * 0.5f, j / (float)M) / 0.9f + sd % 1f, i <= ridgeIdx ? arc[i] / half : (total - arc[i]) / half));
            // end panels: the right-hand profile from the ground up to the ridge gives half-width at each row
            int n = pts.Count - ridgeIdx;
            var xs = new float[n]; var ys = new float[n];
            for (int i = 0; i < n; i++) { Vector2 q = pts[pts.Count - 1 - i]; xs[i] = q.x; ys[i] = q.y; }
            Action<float, float, float, float, MB> endPanel = (zEnd, sign, lo, hi, target) =>
            {
                const int C = 4;
                target.Grid(n - 1, C,
                    (i, j) => { float f = Mathf.Lerp(lo, hi, j / (float)C); return new Vector3(f * xs[i], ys[i], zEnd + sign * 0.07f * Mathf.Sin(Mathf.PI * j / (float)C) * (sign > 0f && lo > 0f ? 2f : 1f)); },
                    (i, j) => new Vector3(0f, 0f, sign),
                    (i, j) => new Vector2(Mathf.Lerp(lo, hi, j / (float)C) * xs[i] / 0.9f + 0.3f, Mathf.Clamp01((ys[i] - baseY) / (ridge.y - baseY) * 0.95f)));
            };
            endPanel(-len * 0.5f, -1f, -1f, 1f, mb);
            endPanel(len * 0.5f, 1f, -1f, -0.12f, mb);
            endPanel(len * 0.5f, 1f, 0.42f, 1f, mb);
            Mesh m = SaveMesh(mb.Build("Tent_" + seed));
            var dark = new MB();
            dark.Grid(n - 1, 2,
                (i, j) => new Vector3(Mathf.Lerp(-1f, 1f, j / 2f) * xs[i] * 0.97f, Mathf.Max(ys[i], 0f), len * 0.5f - 0.3f),
                (i, j) => Vector3.forward, (i, j) => new Vector2(j * 0.5f, i * 0.1f));
            interior = SaveMesh(dark.Build("TentDoor_" + seed));
            return m;
        }

        // ---------------------------------------------------------------- campfire

        private static void FirePit(Transform parent, Vector3 pos) => FirePit(parent, pos, true);

        private static void FirePit(Transform parent, Vector3 pos, bool pot)
        {
            Transform p = Pivot(parent, "FirePit", pos, 0f);
            // blackened earth + ash bed
            Prim(PrimitiveType.Cylinder, p, "BurntEarth", new Vector3(0f, 0.012f, 0f), new Vector3(3.2f, 0.012f, 3.2f), Quaternion.identity, _charred);
            Prim(PrimitiveType.Cylinder, p, "AshBed", new Vector3(0f, 0.03f, 0f), new Vector3(1.5f, 0.02f, 1.5f), Quaternion.identity, _interior);
            string[] rocks = { "SM_Gen_Env_Rock_02", "SM_Gen_Env_Rock_05", "SM_Gen_Env_Rock_07", "SM_Gen_Env_Rock_03" };
            for (int i = 0; i < 11; i++)
            {
                float a = i * (360f / 11f) * Mathf.Deg2Rad;
                // Rock() takes WORLD x/z: local offsets put every fire ring at the map origin
                Rock(p, rocks[i % rocks.Length], new Vector3(p.position.x + Mathf.Cos(a) * 0.9f, 0f, p.position.z + Mathf.Sin(a) * 0.9f), i * 37f, 0.42f + (i % 3) * 0.06f, false);
            }

            // charred logs: a teepee of five leaning on each other, three more laid radially
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad + 0.3f;
                Vector3 baseP = new Vector3(Mathf.Cos(a) * 0.55f, 0.1f, Mathf.Sin(a) * 0.55f);
                Vector3 top = new Vector3(Mathf.Cos(a) * 0.08f, 0.95f, Mathf.Sin(a) * 0.08f);
                Log(p, "FireLog", baseP, top, 0.065f + (i % 2) * 0.012f, i + 3, i % 2 == 0 ? _charred : _bark, _endGrainBurnt);
            }

            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 40f) * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Log(p, "FireLogLow", outward * 0.15f + Vector3.up * 0.1f, outward * 0.85f + Vector3.up * 0.14f, 0.075f, i + 9, _charred, _endGrainBurnt);
            }

            // seats: real logs with a flat sitting cut approximated by their radius
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 20f) * Mathf.Deg2Rad;
                Vector3 c = new Vector3(Mathf.Cos(a) * 2.4f, 0.21f, Mathf.Sin(a) * 2.4f), t = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.75f;
                Log(p, "Seat", c - t, c + t, 0.21f, i + 20, _bark, _endGrain);
            }

            if (pot)
            {
                Vector3[] feet = { new Vector3(1.15f, 0f, 0.2f), new Vector3(-0.7f, 0f, 1.0f), new Vector3(-0.6f, 0f, -1.0f) };
                Vector3 apex = new Vector3(0f, 1.85f, 0f);
                for (int i = 0; i < 3; i++) Log(p, "TripodLeg", feet[i], apex + new Vector3(feet[i].x * 0.04f, 0f, feet[i].z * 0.04f), 0.032f, i + 30, _bark, _endGrain);
                Rope(p, apex, new Vector3(0f, 1.2f, 0f), 0.012f, "PotChain");
                GameObject potGo = Kit(p, "pot_enamel_01", p.position + new Vector3(0f, 0.9f, 0f), 20f, 0.3f);
                if (potGo != null) potGo.name = "CookPot";
            }

            LanternPost(p, new Vector3(2.9f, 0f, -0.9f));
            var ring = p.gameObject.AddComponent<BoxCollider>();   // just the fire: the log seats and the clearing stay walkable
            ring.center = new Vector3(0f, 0.5f, 0f); ring.size = new Vector3(2f, 1f, 2f);

            // flames, core, glow, embers, smoke
            Transform fx = new GameObject("DecorFireFx").transform;
            fx.SetParent(p, false);
            BuildFireFx(fx);
            var lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(p, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.58f, 0.24f); l.range = 14f; l.intensity = 2.3f; l.shadows = LightShadows.None;
            var flick = lightGo.AddComponent<FireFlicker>();
            var so = new SerializedObject(flick);
            so.FindProperty("_light").objectReferenceValue = l;
            so.FindProperty("_baseIntensity").floatValue = 2.3f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // ground4: broad shadowless warm fill lifts the camp clearing (terrain-shader local lift via CampFillZone) without touching the jungle outside it
            var fillGo = new GameObject("CampFill");
            fillGo.transform.SetParent(p, false);
            fillGo.transform.localPosition = new Vector3(0f, 5.5f, 0f);
            Light f = fillGo.AddComponent<Light>();
            f.type = LightType.Point; f.color = new Color(1f, 0.88f, 0.66f); f.range = 40f; f.intensity = 4.5f; f.shadows = LightShadows.None;
            fillGo.AddComponent<FragileCargo.Game.Art.CampFillZone>().Radius = 34f;
        }

        private static ParticleSystem NewPs(Transform parent, string name, Vector3 localPos, Material mat, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = mode;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.prewarm = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            return ps;
        }

        private static Gradient Grad(Color[] cols, float[] ctimes, float[] alphas, float[] atimes)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[cols.Length];
            for (int i = 0; i < cols.Length; i++) ck[i] = new GradientColorKey(cols[i], ctimes[i]);
            var ak = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i], atimes[i]);
            g.SetKeys(ck, ak);
            return g;
        }

        private static void BuildFireFx(Transform fx)
        {
            // Particle flames rendered as opaque screen-aligned slabs in the player (cause not found in the timebox): emissive flame bodies for now.
            // glowing coal bed under the particle flames (fc-camp2: particles use the Resources shader FragileCargo/FirePart)
            Prim(PrimitiveType.Sphere, fx, "Coals", new Vector3(0f, 0.1f, 0f), new Vector3(0.7f, 0.12f, 0.7f), Quaternion.identity, Colour("Flame", new Color(1f, 0.38f, 0.06f), true));
            // tall flame tongues
            ParticleSystem f = NewPs(fx, "Flames", new Vector3(0f, 0.22f, 0f), _flameMat, ParticleSystemRenderMode.Billboard);
            var m = f.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.95f); m.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f); m.maxParticles = 80;
            var em = f.emission; em.rateOverTime = 40f;
            var sh = f.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6f; sh.radius = 0.2f;
            var col = f.colorOverLifetime; col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Grad(new[] { new Color(1f, 0.95f, 0.6f), new Color(1f, 0.55f, 0.14f), new Color(0.85f, 0.18f, 0.04f) }, new[] { 0f, 0.5f, 1f }, new[] { 0f, 0.95f, 0.6f, 0f }, new[] { 0f, 0.1f, 0.6f, 1f }));
            var sz = f.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.2f)));
            var nz = f.noise; nz.enabled = true; nz.strength = 0.28f; nz.frequency = 1.3f; nz.scrollSpeed = 0.9f; nz.quality = ParticleSystemNoiseQuality.Low;

            // hot core
            ParticleSystem c = NewPs(fx, "Core", new Vector3(0f, 0.18f, 0f), _flameMat, ParticleSystemRenderMode.Billboard);
            m = c.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.6f); m.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.55f); m.maxParticles = 30;
            em = c.emission; em.rateOverTime = 14f;
            sh = c.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 3f; sh.radius = 0.1f;
            col = c.colorOverLifetime; col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Grad(new[] { new Color(1f, 1f, 0.85f), new Color(1f, 0.85f, 0.3f) }, new[] { 0f, 1f }, new[] { 0f, 1f, 0f }, new[] { 0f, 0.2f, 1f }));

            // warm glow cloud
            ParticleSystem g = NewPs(fx, "Glow", new Vector3(0f, 0.35f, 0f), _glowMat, ParticleSystemRenderMode.Billboard);
            m = g.main; m.startLifetime = 0.9f; m.startSpeed = 0.1f; m.startSize = new ParticleSystem.MinMaxCurve(1.3f, 1.9f); m.maxParticles = 10;
            em = g.emission; em.rateOverTime = 5f;
            col = g.colorOverLifetime; col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Grad(new[] { new Color(1f, 0.6f, 0.25f), new Color(1f, 0.4f, 0.1f) }, new[] { 0f, 1f }, new[] { 0f, 0.35f, 0f }, new[] { 0f, 0.4f, 1f }));

            // embers
            ParticleSystem e = NewPs(fx, "Embers", new Vector3(0f, 0.5f, 0f), _emberMat, ParticleSystemRenderMode.Billboard);
            m = e.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.4f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f); m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f); m.maxParticles = 40; m.gravityModifier = -0.02f;
            em = e.emission; em.rateOverTime = 9f;
            sh = e.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 0.25f;
            col = e.colorOverLifetime; col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Grad(new[] { new Color(1f, 0.8f, 0.4f), new Color(1f, 0.3f, 0.05f) }, new[] { 0f, 1f }, new[] { 1f, 0.8f, 0f }, new[] { 0f, 0.6f, 1f }));
            sz = e.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f)));
            nz = e.noise; nz.enabled = true; nz.strength = 0.9f; nz.frequency = 0.4f; nz.scrollSpeed = 0.6f; nz.quality = ParticleSystemNoiseQuality.Low;

            ParticleSystem sm = NewPs(fx, "Smoke", new Vector3(0f, 1.1f, 0f), _smokeMat, ParticleSystemRenderMode.Billboard);
            m = sm.main; m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.9f); m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f); m.maxParticles = 24; m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            em = sm.emission; em.rateOverTime = 5f;
            sh = sm.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10f; sh.radius = 0.15f;
            col = sm.colorOverLifetime; col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Grad(new[] { new Color(0.45f, 0.42f, 0.4f), new Color(0.3f, 0.3f, 0.3f) }, new[] { 0f, 1f }, new[] { 0f, 0.28f, 0f }, new[] { 0f, 0.25f, 1f }));
            sz = sm.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.6f)));
            nz = sm.noise; nz.enabled = true; nz.strength = 0.5f; nz.frequency = 0.3f; nz.scrollSpeed = 0.3f; nz.quality = ParticleSystemNoiseQuality.Low;
        }

        // ---------------------------------------------------------------- lanterns

        /// <summary>A caged storm lantern hanging from a chain (pivot at the top so it sways), emissive glass plus an always-facing glow sprite. Visual only.</summary>
        private static void HangingLantern(Transform parent, Vector3 localTop, float chain, bool sway = true)
        {
            var root = new GameObject("Lantern");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localTop;
            Rope(root.transform, Vector3.zero, new Vector3(0f, -chain, 0f), 0.008f, "Chain");
            float y = -chain;
            Prim(PrimitiveType.Cylinder, root.transform, "Cap", new Vector3(0f, y - 0.03f, 0f), new Vector3(0.17f, 0.03f, 0.17f), Quaternion.identity, _lanternMetal);
            Prim(PrimitiveType.Cylinder, root.transform, "Glass", new Vector3(0f, y - 0.17f, 0f), new Vector3(0.12f, 0.1f, 0.12f), Quaternion.identity, _lanternGlow);
            Prim(PrimitiveType.Cylinder, root.transform, "Base", new Vector3(0f, y - 0.31f, 0f), new Vector3(0.15f, 0.025f, 0.15f), Quaternion.identity, _lanternMetal);
            foreach (float a in new[] { 0f, 90f, 180f, 270f })
            {
                float r = 0.065f;
                Prim(PrimitiveType.Cylinder, root.transform, "Bar", new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * r, y - 0.17f, Mathf.Sin(a * Mathf.Deg2Rad) * r), new Vector3(0.012f, 0.1f, 0.012f), Quaternion.identity, _lanternMetal);
            }

            if (false) { ParticleSystem halo = NewPs(root.transform, "Halo", new Vector3(0f, y - 0.17f, 0f), _haloMat, ParticleSystemRenderMode.Billboard);
            var m = halo.main; m.loop = false; m.startLifetime = 3600f; m.startSpeed = 0f; m.startSize = 0.9f; m.maxParticles = 1; m.prewarm = false;
            var em = halo.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) }); }
            if (sway)
            {
                var s = root.AddComponent<CampSway>();
                var so = new SerializedObject(s);
                so.FindProperty("_degrees").floatValue = 2.2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void LanternPost(Transform p, Vector3 local)
        {
            Log(p, "LanternPost", local + Vector3.down * 0.1f, local + new Vector3(0f, 1.9f, 0f), 0.045f, 41, _bark, _endGrain);
            Log(p, "LanternArm", local + new Vector3(0f, 1.8f, 0f), local + new Vector3(-0.38f, 1.92f, 0f), 0.025f, 42, _bark, _endGrain);
            HangingLantern(p, local + new Vector3(-0.38f, 1.9f, 0f), 0.22f);
        }

        // ---------------------------------------------------------------- crate stacks, logs, planks

        private static void CrateStack(Transform parent, Vector3 pos, float yaw, int seed)
        {
            // audit4: a stack on a bank edge spanned a 5 m drop and floated. Shift to the flattest footprint within ~8 m (2 m steps).
            Vector3 best = pos; float bestRange = float.MaxValue;
            Quaternion fq = Quaternion.Euler(0f, yaw, 0f);
            for (int ox = -4; ox <= 4; ox++) for (int oz = -4; oz <= 4; oz++)
            {
                Vector3 c = pos + new Vector3(ox * 2f, 0f, oz * 2f);
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (Vector3 corner in new[] { new Vector3(-2.4f, 0f, -1.2f), new Vector3(2.4f, 0f, -1.2f), new Vector3(-2.4f, 0f, 1.2f), new Vector3(2.4f, 0f, 1.2f), new Vector3(3.2f, 0f, 0f) })
                {
                    Vector3 w = fq * corner; float gh = G(c.x + w.x, c.z + w.z);
                    lo = Mathf.Min(lo, gh); hi = Mathf.Max(hi, gh);
                }
                float score = (hi - lo) + (ox * ox + oz * oz) * 0.01f;
                if (FragileCargo.Game.Art.TrackPath.DistanceTo(c.x, c.z) < Mathf.Min(7f, FragileCargo.Game.Art.TrackPath.DistanceTo(pos.x, pos.z))) continue; // audit3: never into the corridor
                if (score < bestRange) { bestRange = score; best = c; }
            }

            pos = best;
            Transform p = Pivot(parent, "Crates", pos, yaw);
            var rnd = new System.Random(seed);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            const float h = 1.05f, step = 1.12f;
            Vector3 origin = p.position;
            Action<float, float, float, bool> put = (x, y, z, mil) =>
            {
                Vector3 foot = origin + q * new Vector3(x, y, z);
                if (y <= 0f) foot.y = G(foot.x, foot.z) - 0.04f; // audit4: seat each bottom crate on the terrain under it (a stack on a bank no longer floats)
                else foot.y = Mathf.Max(G(origin.x + (q * new Vector3(-step, 0f, 0f)).x, origin.z + (q * new Vector3(-step, 0f, 0f)).z), G(origin.x + (q * new Vector3(step, 0f, 0f)).x, origin.z + (q * new Vector3(step, 0f, 0f)).z), G(origin.x, origin.z)) + y - 0.04f;
                CrateAt(p, foot, yaw + rnd.Next(-7, 8), mil, h);
            };
            for (int i = -1; i <= 1; i++) put(i * step, 0f, (float)(rnd.NextDouble() - 0.5) * 0.08f, false);
            put(-step * 0.5f, h, 0f, false);
            put(step * 0.5f, h, 0.03f, false);
            put(0f, h * 2f, 0f, true);
            // SackAt takes LOCAL coordinates (the old world-space call doubled the offset and stretched Boxify's collider into a 29 x 44 m invisible wall)
            SackAt(p, new Vector3(2.1f, 0f, 0.25f), 20f, seed, 1f);
            SackAt(p, new Vector3(2.45f, 0f, -0.2f), -30f, seed + 1, 0.95f);
        }

        private static void LogPile(Transform parent, Vector3 pos, float yaw)
        {
            pos = Flattest(pos, yaw, 1.8f, 2.6f, 3f);
            Transform p = Pivot(parent, "LogPile", pos, yaw);
            const float r = 0.3f, len = 5.2f, sleeperR = 0.17f;
            // audit5: the pile sits on two cross sleepers; each sleeper end rests on a stone pier that reaches the real ground
            GroundRange(p, 1.8f, 2.4f, out float glo2, out float ghi);
            p.position += Vector3.up * (glo2 + (ghi - glo2) * 0.35f + 2f * sleeperR);
            foreach (float sz in new[] { -1.55f, 1.55f })
            {
                Log(p, "Sleeper", new Vector3(-1.9f, -sleeperR, sz), new Vector3(1.9f, -sleeperR, sz), sleeperR, (int)sz + 3, _bark, _endGrain);
                foreach (float sx in new[] { -1.55f, 0f, 1.55f }) StonePier(p, sx, sz, -2f * sleeperR, 0.5f, (int)(sx * 3f + sz * 5f));
            }
            int[] rows = { 5, 4, 3, 2 };
            int seed = 0;
            for (int row = 0; row < rows.Length; row++)
            {
                for (int k = 0; k < rows[row]; k++)
                {
                    float x = (k - (rows[row] - 1) * 0.5f) * r * 2.05f, y = r + row * r * 1.78f;
                    float l = len + (k % 2) * 0.3f - row * 0.2f;
                    Log(p, "Log", new Vector3(x, y, -l * 0.5f), new Vector3(x, y, l * 0.5f), r * (0.9f + (seed % 3) * 0.06f), seed, _bark, _endGrain);
                    seed++;
                }
            }
        }

        private static void PlankStack(Transform parent, Vector3 pos, float yaw)
        {
            pos = Flattest(pos, yaw, 1.9f, 0.5f, 3f);
            Transform p = Pivot(parent, "PlankStack", pos, yaw);
            var rnd = new System.Random((int)(pos.x * 7f));
            for (int k = 0; k < 9; k++)
            {
                float len = 3.7f + (float)rnd.NextDouble() * 0.5f;
                float x = (float)(rnd.NextDouble() - 0.5) * 0.22f;
                Cube(p, "Plank", new Vector3(x, 0.2f + k * 0.075f, 0f), new Vector3(len, 0.07f, 0.9f), k % 3 == 0 ? _dark : _wood, (float)(rnd.NextDouble() - 0.5) * 2.5f);
            }

            for (int k = 0; k < 3; k++) Cube(p, "Spacer", new Vector3(-1.4f + k * 1.4f, 0.1f, 0f), new Vector3(0.12f, 0.1f, 0.95f), _dark);
            Rope(p, new Vector3(-0.6f, 0.9f, -0.5f), new Vector3(-0.6f, 0.1f, 0.5f), 0.012f, "Strap");
        }

        // ---------------------------------------------------------------- huts

        private static void StiltHut(Transform parent, Vector3 pos, float yaw, float w, float d)
        {
            Transform p = Pivot(parent, "StiltHut", pos, yaw);
            const float legH = 1.9f, wallH = 2.3f, bh = 0.23f;
            int seed = (int)(Mathf.Abs(pos.x * 5f + pos.z * 3f)) % 100;
            var rnd = new System.Random(seed + 1);
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    float x = sx * (w * 0.5f - 0.3f), z = sz * (d * 0.5f - 0.3f);
                    // audit5: each stilt reaches its own ground (per-leg height sample) and stands in a small stone collar
                    float gl = GroundLocal(p, new Vector3(x, 0f, z));
                    Log(p, "Stilt", new Vector3(x, Mathf.Min(-0.3f, gl - 0.3f), z), new Vector3(x, legH + 0.05f, z), 0.15f, seed + (int)(sx * 3 + sz), _bark, _endGrain);
                    StonePier(p, x, z, gl + 0.35f, 0.55f, seed + (int)(sx * 3 + sz));
                }

                // diagonal braces between the stilts
                Log(p, "Brace", new Vector3(sx * (w * 0.5f - 0.3f), 0.2f, -(d * 0.5f - 0.3f)), new Vector3(sx * (w * 0.5f - 0.3f), legH - 0.2f, (d * 0.5f - 0.3f)), 0.05f, seed + 5, _bark, _endGrain);
            }

            // fc-camp2: X bracing on the front/back stilt pairs and a ledger tying the legs at knee height
            foreach (float sz in new[] { -1f, 1f })
            {
                float zz = sz * (d * 0.5f - 0.3f), xa = -(w * 0.5f - 0.3f), xb = w * 0.5f - 0.3f;
                Log(p, "XBraceA", new Vector3(xa, 0.15f, zz), new Vector3(xb, legH - 0.25f, zz), 0.04f, seed + 21, _bark, _endGrain);
                Log(p, "XBraceB", new Vector3(xb, 0.15f, zz), new Vector3(xa, legH - 0.25f, zz), 0.04f, seed + 22, _bark, _endGrain);
                Log(p, "Ledger", new Vector3(xa - 0.05f, 0.75f, zz), new Vector3(xb + 0.05f, 0.75f, zz), 0.055f, seed + 23, _bark, _endGrain);
            }

            // joists + deck boards
            for (int i = 0; i < 3; i++) Log(p, "Joist", new Vector3(-w * 0.5f - 0.1f, legH - 0.1f, -d * 0.5f + 0.35f + i * (d - 0.7f) * 0.5f), new Vector3(w * 0.5f + 0.1f, legH - 0.1f, -d * 0.5f + 0.35f + i * (d - 0.7f) * 0.5f), 0.07f, seed + i, _bark, _endGrain);
            int boards = Mathf.RoundToInt(w / 0.26f);
            for (int i = 0; i < boards; i++) Cube(p, "DeckBoard", new Vector3(-w * 0.5f + 0.13f + i * (w - 0.26f) / (boards - 1), legH, 0f), new Vector3(0.24f, 0.07f, d + (float)(rnd.NextDouble() - 0.5) * 0.12f), _wood);
            float y0 = legH + 0.035f;
            float doorW = 1.1f, doorH = 1.95f;
            // walls: staggered horizontal boards; door in the front, window with a propped shutter in the right wall
            Boards(p, new Vector3(-w * 0.5f, y0, -d * 0.5f + 0.06f), new Vector3(w * 0.5f, y0, -d * 0.5f + 0.06f), wallH, bh, 0.1f, rnd, 0f, 0f, 0f, 0f);
            Boards(p, new Vector3(-w * 0.5f + 0.06f, y0, -d * 0.5f), new Vector3(-w * 0.5f + 0.06f, y0, d * 0.5f), wallH, bh, 0.1f, rnd, 0f, 0f, 0f, 0f);
            Boards(p, new Vector3(w * 0.5f - 0.06f, y0, -d * 0.5f), new Vector3(w * 0.5f - 0.06f, y0, d * 0.5f), wallH, bh, 0.1f, rnd, d - 0.68f, d - 0.08f, 0.95f, 1.85f);
            Boards(p, new Vector3(-w * 0.5f, y0, d * 0.5f - 0.06f), new Vector3(w * 0.5f, y0, d * 0.5f - 0.06f), wallH, bh, 0.1f, rnd, w * 0.5f - doorW * 0.5f, w * 0.5f + doorW * 0.5f, 0f, doorH);
            // door frame, dark interior behind the opening, corner posts
            foreach (float sx in new[] { -1f, 1f }) Cube(p, "DoorPost", new Vector3(sx * (doorW * 0.5f + 0.05f), y0 + doorH * 0.5f, d * 0.5f - 0.02f), new Vector3(0.1f, doorH, 0.16f), _dark);
            Cube(p, "DoorLintel", new Vector3(0f, y0 + doorH + 0.05f, d * 0.5f - 0.02f), new Vector3(doorW + 0.3f, 0.12f, 0.16f), _dark);
            Cube(p, "Shade", new Vector3(0f, y0 + doorH * 0.5f, -d * 0.5f + 0.13f), new Vector3(w - 0.3f, doorH, 0.04f), _interior);
            Cube(p, "ShadeSide", new Vector3(w * 0.5f - 0.13f, y0 + 1.4f, d * 0.5f - 0.38f), new Vector3(0.04f, 0.9f, 0.6f), _interior);
            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
                    Cube(p, "CornerPost", new Vector3(sx * (w * 0.5f - 0.03f), y0 + wallH * 0.5f, sz * (d * 0.5f - 0.03f)), new Vector3(0.14f, wallH, 0.14f), _dark);
            Cube(p, "Shutter", new Vector3(w * 0.5f + 0.2f, y0 + 1.95f, d * 0.5f - 0.38f), new Vector3(0.05f, 0.9f, 0.5f), _dark).transform.localRotation = Quaternion.Euler(0f, 0f, -38f);

            // porch with rail, log ladder, lantern, water jar, firewood under the floor
            Cube(p, "Porch", new Vector3(0f, legH, d * 0.5f + 0.7f), new Vector3(w * 0.7f, 0.1f, 1.4f), _wood);
            foreach (float sx in new[] { -1f, 1f })
            {
                Log(p, "RailPost", new Vector3(sx * (w * 0.35f - 0.05f), legH, d * 0.5f + 1.3f), new Vector3(sx * (w * 0.35f - 0.05f), legH + 1.0f, d * 0.5f + 1.3f), 0.05f, seed + 8, _bark, _endGrain);
                Log(p, "Rail", new Vector3(sx * (w * 0.35f - 0.05f), legH + 0.95f, d * 0.5f + 1.3f), new Vector3(sx * (w * 0.35f - 0.05f), legH + 0.95f, d * 0.5f + 0.1f), 0.035f, seed + 9, _bark, _endGrain);
            }

            float lg = GroundLocal(p, new Vector3(0f, 0f, d * 0.5f + 2.3f));
            Log(p, "LadderRailL", new Vector3(-0.35f, lg - 0.05f, d * 0.5f + 2.3f), new Vector3(-0.35f, legH, d * 0.5f + 1.25f), 0.04f, seed + 11, _bark, _endGrain);
            Log(p, "LadderRailR", new Vector3(0.35f, lg - 0.05f, d * 0.5f + 2.3f), new Vector3(0.35f, legH, d * 0.5f + 1.25f), 0.04f, seed + 12, _bark, _endGrain);
            for (int i = 1; i <= 6; i++) { float t = i / 7f; float y = Mathf.Lerp(lg - 0.05f, legH, t), z = Mathf.Lerp(d * 0.5f + 2.3f, d * 0.5f + 1.25f, t); Log(p, "Rung", new Vector3(-0.35f, y, z), new Vector3(0.35f, y, z), 0.025f, seed + 13, _bark, _endGrain); }
            HangingLantern(p, new Vector3(w * 0.3f, legH + 2.0f, d * 0.5f + 1.1f), 0.35f);
            GameObject jar = Kit(p, "pot_enamel_01", p.position + p.TransformVector(new Vector3(-w * 0.3f, legH + 0.05f, d * 0.5f + 0.9f)), yaw, 0.32f);
            for (int i = 0; i < 6; i++) Log(p, "Firewood", new Vector3(-w * 0.35f + i * 0.13f, 0.2f, -d * 0.5f + 0.2f), new Vector3(-w * 0.35f + i * 0.13f, 0.2f, -d * 0.5f + 1.4f), 0.06f, seed + i, _bark, _endGrain);
            ThatchRoof(p, y0 + wallH - 0.1f, w + 1.3f, d + 1.5f, 34f, seed);
            Boxify(p);
        }

        /// <summary>Horizontal wall boards between two bottom-line points: staggered joints, slight depth jitter, an optional cut-out (<paramref name="gapA"/>..<paramref name="gapB"/> metres along, <paramref name="gapY0"/>..<paramref name="gapY1"/> above the floor).</summary>
        private static void Boards(Transform p, Vector3 a, Vector3 b, float height, float bh, float thick, System.Random rnd, float gapA, float gapB, float gapY0, float gapY1)
        {
            Vector3 dir = (b - a); float length = dir.magnitude; dir /= length;
            float yaw = Mathf.Abs(dir.x) > 0.5f ? 0f : 90f;
            int rows = Mathf.RoundToInt(height / bh);
            for (int r = 0; r < rows; r++)
            {
                float y0 = r * bh, y1 = y0 + bh;
                bool inGapY = gapB > gapA && y1 > gapY0 && y0 < gapY1;
                float x = 0f;
                float first = 0.4f + (float)rnd.NextDouble() * 1.4f;
                while (x < length - 0.01f)
                {
                    float seg = x == 0f ? first : 0.9f + (float)rnd.NextDouble() * 1.4f;
                    float x1 = Mathf.Min(length, x + seg);
                    float s0 = x, s1 = x1;
                    if (inGapY)
                    {
                        if (s0 < gapB && s1 > gapA)
                        {
                            if (s0 < gapA) { Board(p, a, dir, s0, gapA, y0 + bh * 0.5f, bh, thick, yaw, rnd); }
                            if (s1 > gapB) { Board(p, a, dir, gapB, s1, y0 + bh * 0.5f, bh, thick, yaw, rnd); }
                            x = x1;
                            continue;
                        }
                    }

                    Board(p, a, dir, s0, s1, y0 + bh * 0.5f, bh, thick, yaw, rnd);
                    x = x1;
                }
            }
        }

        private static void Board(Transform p, Vector3 a, Vector3 dir, float s0, float s1, float yMid, float bh, float thick, float yaw, System.Random rnd)
        {
            if (s1 - s0 < 0.05f) return;
            Vector3 mid = a + dir * ((s0 + s1) * 0.5f);
            float depth = (float)(rnd.NextDouble() - 0.5) * 0.025f;
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            Cube(p, "Board", new Vector3(mid.x, a.y + yMid, mid.z) + side * depth, new Vector3(s1 - s0 - 0.02f, bh - 0.04f, thick), (rnd.Next(5) == 0) ? _dark : _wood, yaw);
        }

        /// <summary>Thick thatch roof with a ragged eave fringe, a rounded ridge cap with crossed finials and plank gable ends.</summary>
        private static void ThatchRoof(Transform p, float baseY, float span, float length, float angle, int seed)
        {
            float half = span * 0.5f, rise = half * Mathf.Tan(angle * Mathf.Deg2Rad), slab = half / Mathf.Cos(angle * Mathf.Deg2Rad);
            var rnd = new System.Random(seed + 77);
            foreach (float s in new[] { -1f, 1f })
            {
                Quaternion tilt = Quaternion.Euler(0f, 0f, -s * angle);
                var main = Cube(p, "ThatchMain", new Vector3(s * half * 0.5f, baseY + rise * 0.5f + 0.1f, 0f), new Vector3(slab, 0.3f, length), _thatch);
                main.transform.localRotation = tilt;
                // underside shadow board + rafters
                var under = Cube(p, "ThatchUnder", new Vector3(s * half * 0.5f, baseY + rise * 0.5f - 0.05f, 0f), new Vector3(slab, 0.06f, length - 0.1f), _dark);
                under.transform.localRotation = tilt;
                // fc-camp2: overlapping thatch cards stacked in courses up the slope (read as layered straw bundles, not one slab)
                for (int course = 0; course < 4; course++)
                {
                    float u = -slab * 0.5f + slab * (0.2f + course * 0.22f);
                    int cn = Mathf.RoundToInt(length / 0.34f);
                    for (int i = 0; i < cn; i++)
                    {
                        float z = -length * 0.5f + 0.17f + i * (length - 0.34f) / (cn - 1) + (float)(rnd.NextDouble() - 0.5) * 0.05f;
                        var card = Cube(p, "ThatchCard", new Vector3(s * half * 0.5f, baseY + rise * 0.5f + 0.1f, 0f) + tilt * new Vector3(u, 0.19f + course * 0.012f, 0f) + new Vector3(0f, 0f, z), new Vector3(0.62f, 0.05f, 0.33f), _thatch);
                        card.transform.localRotation = tilt * Quaternion.Euler((float)(rnd.NextDouble() - 0.5) * 6f, (float)(rnd.NextDouble() - 0.5) * 8f, 4f);
                    }
                }

                // ragged eave fringe: overlapping bundles hanging below the lower edge
                int n = Mathf.RoundToInt(length / 0.32f);
                for (int i = 0; i < n; i++)
                {
                    float z = -length * 0.5f + 0.16f + i * (length - 0.32f) / (n - 1);
                    float drop = 0.12f + (float)rnd.NextDouble() * 0.16f;
                    Vector3 eave = new Vector3(s * (half - 0.04f), baseY - 0.02f, z);
                    var bundle = Cube(p, "Fringe", eave + new Vector3(s * 0.06f, -drop * 0.5f + 0.05f, 0f), new Vector3(0.1f, drop + 0.1f, 0.3f), _thatch);
                    bundle.transform.localRotation = Quaternion.Euler((float)(rnd.NextDouble() - 0.5) * 7f, 0f, -s * (angle - 18f + (float)rnd.NextDouble() * 6f));
                }

                // second shingle course part-way up for the layered look
                for (int i = 0; i < n / 2; i++)
                {
                    float z = -length * 0.5f + 0.3f + i * (length - 0.6f) / (n / 2 - 1);
                    var bundle = Cube(p, "Course", new Vector3(s * half * 0.55f, baseY + rise * 0.45f + 0.2f, z), new Vector3(slab * 0.42f, 0.09f, 0.55f), _thatch);
                    bundle.transform.localRotation = Quaternion.Euler(0f, (float)(rnd.NextDouble() - 0.5) * 6f, -s * angle);
                }
            }

            GameObject cap = Prim(PrimitiveType.Cylinder, p, "RidgeCap", new Vector3(0f, baseY + rise + 0.15f, 0f), new Vector3(0.42f, (length + 0.2f) * 0.5f, 0.42f), Quaternion.Euler(90f, 0f, 0f), _thatch);
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * (length * 0.5f + 0.05f);
                Log(p, "Finial", new Vector3(-0.38f, baseY + rise + 0.75f, z), new Vector3(0.38f, baseY + rise - 0.05f, z), 0.035f, 3, _bark, _endGrain);
                Log(p, "Finial", new Vector3(0.38f, baseY + rise + 0.75f, z), new Vector3(-0.38f, baseY + rise - 0.05f, z), 0.035f, 4, _bark, _endGrain);
                EndTriangle(p, "GableEnd", new Vector3(0f, baseY, s * (length * 0.5f - 0.3f)), half - 0.25f, rise - 0.12f, s, _wood);
            }
        }

        // ---------------------------------------------------------------- tarps and laundry lines

        private static void Tarp(Transform parent, Vector3 centre, float yaw, float width, float depth, float high, float low, Material cloth)
        {
            centre = Flattest(centre, yaw, width * 0.5f, depth * 0.5f, 3f);
            Transform p = Pivot(parent, "DecorTarp", centre, yaw);
            float hw = width * 0.5f, hd = depth * 0.5f;
            // audit5: pivot at mid footprint height; each pole stands in its own stone cairn reaching the real ground
            GroundRange(p, hw + 0.5f, hd + 0.5f, out float tlo, out float thi);
            p.position += Vector3.up * (0.5f * (tlo + thi));
            foreach (float sx0 in new[] { -1f, 1f }) StonePier(p, sx0 * hw, -hd, 0.3f, 0.6f, 40 + (int)sx0);
            Vector3 a = new Vector3(-hw, low, hd), b = new Vector3(hw, low, hd), c = new Vector3(hw, high, -hd), d = new Vector3(-hw, high, -hd);
            Vector3 nrm = Vector3.Cross(d - a, b - a).normalized;
            if (nrm.y < 0f) nrm = -nrm;
            int seed = (int)(Mathf.Abs(centre.x * 3f + centre.z));
            // sagging, folded cloth: catenary dip between the corners, diagonal folds and soft wrinkles
            Func<float, float, Vector3> surf = (u, v) =>
            {
                Vector3 pt = Vector3.Lerp(Vector3.Lerp(a, d, u), Vector3.Lerp(b, c, u), v);
                float env = Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v);
                float fold = Mathf.Abs(Mathf.Sin((u * 1.3f + v * 2.1f) * Mathf.PI * 2f + seed)) - 0.5f;
                pt.y -= 0.3f * env + 0.07f * env * fold + 0.03f * Mathf.Sin(u * 21f + seed) * env;
                return pt;
            };
            Func<float, float, Vector3> surfN = (u, v) =>
            {
                Vector3 du = surf(Mathf.Min(1f, u + 0.01f), v) - surf(Mathf.Max(0f, u - 0.01f), v), dv = surf(u, Mathf.Min(1f, v + 0.01f)) - surf(u, Mathf.Max(0f, v - 0.01f));
                Vector3 n = Vector3.Cross(du, dv).normalized;
                return n.y < 0f ? -n : n;
            };
            var mb = new MB();
            mb.Grid(20, 20, (i, j) => surf(i / 20f, j / 20f), (i, j) => surfN(i / 20f, j / 20f), (i, j) => new Vector2(j / 20f * width / 0.9f, i / 20f * 0.9f));
            // patched colour: two mismatched repair patches lying on the cloth
            Material[] patchMats = { CanvasFor(_tarpBlue), CanvasFor(_tarpOlive) };
            float[][] patches = { new[] { 0.3f, 0.35f, 0.22f, 0.3f }, new[] { 0.68f, 0.7f, 0.18f, 0.22f } };
            for (int q = 0; q < 2; q++)
            {
                var pb = new MB();
                float u0 = patches[q][0], v0 = patches[q][1], du0 = patches[q][2], dv0 = patches[q][3];
                pb.Grid(5, 5, (i, j) => surf(u0 + du0 * i / 5f, v0 + dv0 * j / 5f) + surfN(u0, v0) * 0.012f, (i, j) => surfN(u0 + du0 * i / 5f, v0 + dv0 * j / 5f), (i, j) => new Vector2(j / 5f, i / 5f));
                MeshGo(p, "TarpPatch", SaveMesh(pb.Build("TarpPatch_" + seed + "_" + q)), patchMats[q], Vector3.zero, Quaternion.identity);
            }
            MeshGo(p, "TarpCloth", SaveMesh(mb.Build("Tarp_" + seed)), CanvasFor(cloth), Vector3.zero, Quaternion.identity);
            foreach (float sx in new[] { -1f, 1f }) Log(p, "TarpPole", new Vector3(sx * hw, Mathf.Min(-0.2f, GroundLocal(p, new Vector3(sx * hw, 0f, -hd)) - 0.2f), -hd), new Vector3(sx * hw, high + 0.08f, -hd), 0.045f, 50 + (int)sx, _bark, _endGrain);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 c1 = new Vector3(sx * hw, low, hd);
                GuyTo(p, c1, new Vector3(sx * (hw + 0.5f), 0f, hd + 1.7f));
                GuyTo(p, new Vector3(sx * hw, high + 0.04f, -hd), new Vector3(sx * (hw + 0.4f), 0f, -hd - 1.8f));
            }
        }

        private static Mesh ClothMesh(int variant, float w, float h)
        {
            string key = "Cloth_" + variant;
            if (MeshCache.TryGetValue(key, out Mesh cached)) return cached;
            var mb = new MB();
            mb.Grid(8, 6,
                (i, j) =>
                {
                    float u = j / 6f - 0.5f, t = i / 8f;
                    float pleat = 0.035f * Mathf.Sin(u * 14f + variant * 1.7f) * (0.3f + t);
                    return new Vector3(u * w, -t * h, pleat);
                }, (i, j) => Vector3.forward, (i, j) => new Vector2(j / 6f * w / 0.9f, 0.3f + i / 8f * 0.7f));
            Mesh m = SaveMesh(mb.Build(key));
            MeshCache[key] = m;
            return m;
        }

        private static void LaundryLine(Transform parent, Vector3 a, Vector3 b, int seed)
        {
            var root = new GameObject("DecorLaundry");
            root.transform.SetParent(parent, false);
            Vector3 wa = Ground(a), wb = Ground(b);
            Vector3 ta = wa + Vector3.up * 2.3f, tb = wb + Vector3.up * 2.3f;
            Log(root.transform, "Pole", wa + Vector3.down * 0.2f, ta + Vector3.up * 0.1f, 0.05f, seed, _bark, _endGrain);
            Log(root.transform, "Pole", wb + Vector3.down * 0.2f, tb + Vector3.up * 0.1f, 0.05f, seed + 1, _bark, _endGrain);
            const int segs = 10;
            const float sagAmt = 0.32f;
            Func<float, Vector3> at = t => Vector3.Lerp(ta, tb, t) + Vector3.down * sagAmt * 4f * t * (1f - t);
            for (int i = 0; i < segs; i++) Rope(root.transform, at(i / (float)segs), at((i + 1) / (float)segs), 0.01f, "Line");
            Vector3 dir = (tb - ta); dir.y = 0f; dir.Normalize();
            Color[] tints = { new Color(0.82f, 0.8f, 0.72f), new Color(0.72f, 0.3f, 0.22f), new Color(0.3f, 0.5f, 0.58f), new Color(0.78f, 0.7f, 0.5f), new Color(0.6f, 0.62f, 0.4f) };
            var rnd = new System.Random(seed);
            for (int i = 0; i < 5; i++)
            {
                float t = 0.14f + i * 0.17f + (float)rnd.NextDouble() * 0.04f;
                float w = 0.5f + (float)rnd.NextDouble() * 0.25f, h = 0.55f + (float)rnd.NextDouble() * 0.5f;
                Vector3 top = at(t);
                string mn = "CampCloth" + i;
                Material cm = CanvasMat(mn, tints[i]);
                var piece = MeshGo(root.transform, "Cloth", ClothMesh(i + seed % 2 * 5, w, h), cm, top, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up));
                var sw = piece.AddComponent<CampSway>();
                var so = new SerializedObject(sw);
                so.FindProperty("_degrees").floatValue = 4f;
                so.FindProperty("_speed").floatValue = 1.2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildCampDecor()
        {
            Transform d = new GameObject("DecorCamps").transform;
            d.SetParent(_root, false);
            Frame bc = FrameAt(1f);
            LaundryLine(d, P(bc, -19.5f, 3.5f), P(bc, -19.5f, -1.8f), 5);
            Tarp(d, P(bc, 15.5f, -22f), YawOf(-bc.R), 4.8f, 3.4f, 2.5f, 1.35f, _tarpOlive);
            Frame vil = FrameAtPoint(AmazonLayout.Checkpoints[0]);
            LaundryLine(d, P(vil, -12.5f, 2.2f), P(vil, -12.5f, -2.6f), 11);
            Frame saw = FrameAtPoint(AmazonLayout.Checkpoints[1]);
            Tarp(d, P(saw, 8f, -10f), YawOf(saw.R), 4.6f, 3.2f, 2.5f, 1.3f, _tarpBlue);
            Frame riv = FrameAtPoint(AmazonLayout.Checkpoints[2]);
            LaundryLine(d, P(riv, -14.5f, -19.5f), P(riv, -14.5f, -25f), 17);
            Tarp(d, P(riv, -12f, -2f), YawOf(-riv.R), 4.6f, 3.2f, 2.4f, 1.25f, _tarpOrange);
        }
    }
}
