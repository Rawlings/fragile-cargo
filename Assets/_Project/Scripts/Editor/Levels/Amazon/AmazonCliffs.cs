using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Cliff dressing for the gorge and creek ravines. The terrain collider is untouched; on both banks of every crossing ravine this builds ONE merged,
    /// non-colliding visual mesh (RockLit, world-space triplanar so there is no UV stretch): a strata shell that hugs the terrain slope and bulges outward in
    /// ledges with vertical cracks, stacked lumpy boulders, and hanging root ribbons. Vertex colour drives the shader: r = AO, g = wet dark base, b = moss streak,
    /// a = root. Deterministic (seeded), one draw call.
    /// </summary>
    public static class AmazonCliffs
    {
        private const string Dir = "Assets/_Project/Art/Cliffs";

        private sealed class Mb
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<Vector3> N = new List<Vector3>();   // explicit normals: RecalculateNormals cancels on folded ledges and double-sided root ribbons (zero normal = black shards)
            public readonly List<int> T = new List<int>();
        }

        public static void Build(Transform root)
        {
            Shader sh = Shader.Find("FragileCargo/RockLit");
            // Poly Haven aerial_rocks_02 (CC0, copied as PBR_*; uncommitted binary): greyer and far more relief than the old orange CliffRock photo. Falls back to CliffRock when absent.
            const string tx = "Assets/_Project/Art/Terrain/Textures/";
            bool pbr = System.IO.File.Exists(tx + "PBR_aerial_rocks_02_D.jpg") && System.IO.File.Exists(tx + "PBR_aerial_rocks_02_N.jpg");
            if (pbr)
            {
                var ni = AssetImporter.GetAtPath(tx + "PBR_aerial_rocks_02_N.jpg") as TextureImporter;
                if (ni != null && ni.textureType != TextureImporterType.NormalMap) { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
            }
            var d = AssetDatabase.LoadAssetAtPath<Texture2D>(tx + (pbr ? "PBR_aerial_rocks_02_D.jpg" : "CliffRock_D.jpg"));
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(tx + (pbr ? "PBR_aerial_rocks_02_N.jpg" : "CliffRock_N.jpg"));
            if (sh == null || d == null || n == null || root == null) { Debug.Log("[AmazonCliffs] skipped (shader/textures/root missing)"); return; }

            var mb = new Mb();
            for (int i = 0; i < AmazonLayout.Crossings.Length; i++)
                for (int side = -1; side <= 1; side += 2)
                    BuildBank(mb, i, side);

            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Project/Art", "Cliffs");
            var mesh = new Mesh { name = "CliffWalls", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(mb.V); mesh.SetNormals(mb.N); mesh.SetColors(mb.C); mesh.SetTriangles(mb.T, 0);
            mesh.RecalculateBounds();
            mesh = AmazonVegetationMeshes.SaveInPlace(mesh, Dir + "/CliffWalls.asset");

            string matPath = Dir + "/Cliff_Rock.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = sh;
            mat.SetTexture("_RockMap", d); mat.SetTexture("_RockNormal", n);
            mat.SetColor("_BaseColor", pbr ? new Color(0.95f, 0.9f, 0.82f) : new Color(0.78f, 0.74f, 0.68f));
            mat.SetFloat("_Variation", 0.38f); mat.SetFloat("_Tile", pbr ? 0.3f : 0.22f); mat.SetFloat("_Round", 0f); mat.SetFloat("_Warp", 0.25f);
            mat.SetFloat("_Moss", 0.28f); mat.SetFloat("_UseVC", 1f); mat.SetFloat("_Cull", 2f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);

            var go = new GameObject("CliffWalls");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = System.Environment.GetEnvironmentVariable("FC_ABL") == "cliffshadow" ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true;
            go.isStatic = true;
            AssetDatabase.SaveAssets();
            Debug.Log($"[AmazonCliffs] {mb.V.Count} verts, {mb.T.Count / 3} tris");
        }

        private static float Slope(float x, float z)
        {
            float gx = (AmazonHeight.Height(x + 0.75f, z) - AmazonHeight.Height(x - 0.75f, z)) / 1.5f;
            float gz = (AmazonHeight.Height(x, z + 0.75f) - AmazonHeight.Height(x, z - 0.75f)) / 1.5f;
            return Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
        }

        private static Vector3 TerrainNormal(float x, float z)
        {
            float gx = (AmazonHeight.Height(x + 0.5f, z) - AmazonHeight.Height(x - 0.5f, z));
            float gz = (AmazonHeight.Height(x, z + 0.5f) - AmazonHeight.Height(x, z - 0.5f));
            return new Vector3(-gx, 1f, -gz).normalized;
        }

        private static float Pn(float a, float b) => Mathf.PerlinNoise(a + 100f, b + 100f);

        private static readonly string Abl = System.Environment.GetEnvironmentVariable("FC_ABL") ?? "";

        private static void BuildBank(Mb mb, int ci, int side)
        {
            AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[ci];
            Vector2 perp = AmazonHeight.CrossingFlow(ci);
            float fh = c.Width * 0.35f, lip = AmazonHeight.CrossingLipHalf(ci);
            float u0 = fh * 0.85f, u1 = lip * 1.04f;
            float vHalf = c.Depth > 8f ? 46f : 30f;
            float waterY = AmazonHeight.CrossingWaterY(ci);
            const float du = 0.55f, dv = 0.75f;
            int nu = Mathf.CeilToInt((u1 - u0) / du) + 1, nv = Mathf.CeilToInt(2f * vHalf / dv) + 1;
            var rng = new System.Random(1000 + ci * 17 + (side > 0 ? 1 : 0));
            float seed = ci * 13.7f + (side > 0 ? 5.1f : 0f);

            Vector3 Pos(float u, float v, out float slope)
            {
                Vector2 p = c.Center + c.Dir * (side * u) + perp * v;
                slope = Slope(p.x, p.y);
                return new Vector3(p.x, AmazonHeight.Height(p.x, p.y), p.y);
            }

            // ---- strata shell
            var idx = new int[nu * nv]; var ok = new bool[nu * nv];
            var surf = new Vector3[nu * nv]; var nrm = new Vector3[nu * nv];
            for (int j = 0; j < nv; j++)
            {
                float v = -vHalf + j * dv;
                for (int k = 0; k < nu; k++)
                {
                    float u = u0 + k * du;
                    Vector3 p = Pos(u, v, out float slope);
                    Vector3 nt = TerrainNormal(p.x, p.z);
                    float mask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 34f, slope));
                    float phase = p.y * 0.5f + (Pn(p.x * 0.09f + seed, p.z * 0.09f) - 0.5f) * 2.2f + (Pn(v * 0.35f + seed, 3f) - 0.5f) * 0.9f;
                    float phase2 = p.y * 1.3f + (Pn(p.x * 0.21f + seed, p.z * 0.21f) - 0.5f) * 3f;   // second, finer band set so strata are not one repeating ledge
                    phase += 0.35f * Mathf.Sin(phase2 * 3.1f) * Pn(v * 0.2f + seed, p.y * 0.1f);
                    float s = phase - Mathf.Floor(phase);
                    float bulge = s < 0.7f ? Mathf.SmoothStep(0f, 1f, s / 0.7f) : Mathf.SmoothStep(1f, 0f, (s - 0.7f) / 0.3f); // ledge grows, then cuts back sharply
                    float crack = Mathf.Abs(Pn(v * 0.8f + seed, p.y * 0.06f) - 0.5f) < 0.05f ? -0.35f : 0f;
                    float lump = (Pn(p.x * 0.5f, p.z * 0.5f + p.y * 0.4f) - 0.5f) * 0.7f;
                    float top = Mathf.SmoothStep(0f, 1f, (c.DeckY - p.y - 0.6f) / 2.6f); // no bulge near deck level: it would poke through the bridge/road
                    float off = Abl.Contains("noshell") ? 0f : top * mask * (0.15f + bulge * 0.7f + lump * 0.9f + crack * 0.6f) - (1f - top * mask) * 0.15f;
                    Vector3 o = nt;
                    o.y *= 0.35f; o.Normalize(); // push mostly sideways so ledges overhang rather than just lifting
                    Vector3 q = p + o * off + Vector3.up * 0.03f;
                    surf[j * nu + k] = q; nrm[j * nu + k] = nt;
                    ok[j * nu + k] = slope > 14f;
                    float wet = 1f - Mathf.SmoothStep(0f, 1f, (p.y - waterY - 0.3f) / 2.6f);
                    float streak = Mathf.Clamp01((Pn(v * 1.4f + seed, p.y * 0.09f) - 0.55f) * 4f) * Mathf.Clamp01((p.y - waterY) / (c.Depth * 0.5f));
                    // gentle bank slopes (14-34 deg) are mossy soil, not bare strata: heavy moss + earthy patches; only the steep faces stay grey rock
                    float gentle = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(40f, 64f, slope + (Pn(p.x * 0.18f + seed, p.z * 0.18f + 7f) - 0.5f) * 30f));
                    float mossN = 0.55f + 0.45f * Pn(p.x * 0.7f + seed, p.z * 0.7f);
                    streak = Mathf.Max(streak, gentle * mossN * 1.4f);
                    float soil = gentle * Mathf.Clamp01((Pn(p.x * 0.45f - seed, p.z * 0.45f) - 0.5f) * 3.5f) * 0.55f;
                    float ao = (0.55f + 0.38f * bulge) * (0.82f + 0.36f * Mathf.Abs(Mathf.Sin(phase2 * 2.2f)));
                    ao = Mathf.Lerp(ao, 0.85f, gentle * 0.6f);
                    idx[j * nu + k] = mb.V.Count;
                    mb.V.Add(q); mb.N.Add(nt); mb.C.Add(new Color(ao, wet, Mathf.Clamp01(streak), soil));
                }
            }

            for (int j = 0; j + 1 < nv; j++)
            {
                for (int k = 0; k + 1 < nu; k++)
                {
                    int a = j * nu + k, b = a + 1, cc = a + nu, dd = cc + 1;
                    if (!(ok[a] || ok[b] || ok[cc] || ok[dd])) continue;
                    // wind so the face looks toward the creek centre
                    bool flip = side > 0;
                    AddTri(mb, idx[a], idx[cc], idx[b], flip); AddTri(mb, idx[b], idx[cc], idx[dd], flip);
                }
            }

            // ---- stacked boulders
            int rocks = Abl.Contains("norocks") ? 0 : c.Depth > 8f ? 170 : 90;
            for (int r = 0; r < rocks; r++)
            {
                float u = Mathf.Lerp(u0 + 0.3f, u1 - 0.8f, (float)rng.NextDouble());
                float v = Mathf.Lerp(-vHalf, vHalf, (float)rng.NextDouble());
                Vector3 p = Pos(u, v, out float slope);
                if (slope < 28f) continue;
                Vector3 nt = TerrainNormal(p.x, p.z);
                float rad = 0.55f + (float)rng.NextDouble() * (c.Depth > 8f ? 1.4f : 0.9f);
                if (!AddRockModel(mb, p, nt, rad, waterY, rng)) AddRock(mb, p + nt * (rad * 0.12f), nt, rad, waterY, rng);
            }

            // ---- hanging roots
            int roots = Abl.Contains("noroots") ? 0 : c.Depth > 8f ? 60 : 36;
            for (int r = 0; r < roots; r++)
            {
                float u = Mathf.Lerp(u0 + (u1 - u0) * 0.45f, u1 - 0.4f, (float)rng.NextDouble());
                float v = Mathf.Lerp(-vHalf, vHalf, (float)rng.NextDouble());
                Pos(u, v, out float slope);
                if (slope < 28f) continue;
                int segs = 7 + rng.Next(9);
                float w0 = 0.028f + (float)rng.NextDouble() * 0.045f;
                int prevL = -1, prevR = -1;
                for (int s = 0; s <= segs; s++)
                {
                    float uu = u - s * 0.45f, vv = v + Mathf.Sin(s * 0.9f + r) * 0.12f;
                    Vector3 p = Pos(uu, vv, out _);
                    Vector3 nt = TerrainNormal(p.x, p.z);
                    Vector3 tan = Vector3.Cross(nt, Vector3.up); if (tan.sqrMagnitude < 1e-4f) tan = Vector3.right; tan.Normalize();
                    float w = w0 * (1f - s / (float)(segs + 1));
                    Vector3 cen = p + nt * 0.12f;
                    int l = mb.V.Count; mb.V.Add(cen - tan * w); mb.N.Add(nt); mb.C.Add(new Color(0.8f, 0f, 0f, 1f));
                    int rr = mb.V.Count; mb.V.Add(cen + tan * w); mb.N.Add(nt); mb.C.Add(new Color(0.8f, 0f, 0f, 1f));
                    if (prevL >= 0)
                    {
                        AddTri(mb, prevL, l, prevR, false); AddTri(mb, prevR, l, rr, false);
                        AddTri(mb, prevL, prevR, l, false); AddTri(mb, prevR, rr, l, false);
                    }
                    prevL = l; prevR = rr;
                }
            }
        }

        private static void AddTri(Mb mb, int a, int b, int c, bool flip)
        {
            mb.T.Add(a); if (flip) { mb.T.Add(c); mb.T.Add(b); } else { mb.T.Add(b); mb.T.Add(c); }
        }

        private static Mesh[] _gorgeRocks;

        /// <summary>Blender-built angular strata boulders (Own_Env_GorgeRock_01..06, Tools/blender/props_gorge.py) merged into the wall mesh: random model, yaw, tilt and
        /// non-uniform scale per rock; vertex colour = AO / wet base / moss on upward faces. False when the models are missing (caller falls back to the ellipsoid).</summary>
        private static bool AddRockModel(Mb mb, Vector3 p, Vector3 n, float rad, float waterY, System.Random rng)
        {
            if (_gorgeRocks == null)
            {
                var list = new System.Collections.Generic.List<Mesh>();
                for (int i = 1; i <= 6; i++)
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Own/Rocks/Own_Env_GorgeRock_0" + i + ".fbx");
                    var mf = go != null ? go.GetComponentInChildren<MeshFilter>() : null;
                    if (mf != null && mf.sharedMesh != null) list.Add(mf.sharedMesh);
                }
                _gorgeRocks = list.ToArray();
            }
            if (_gorgeRocks.Length == 0) return false;
            Mesh m = _gorgeRocks[rng.Next(_gorgeRocks.Length)];
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, n, 0.85f)) * Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 24f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 24f);
            float k = rad * (1.0f + (float)rng.NextDouble() * 0.5f);
            var sc = new Vector3(k * (0.8f + (float)rng.NextDouble() * 0.6f), k * (0.55f + (float)rng.NextDouble() * 0.9f), k * (0.8f + (float)rng.NextDouble() * 0.6f));
            Vector3 origin = p - n * (sc.y * 0.62f);   // sunk into the slope so it reads as part of the wall, not a pasted shard
            Vector3[] vs = m.vertices, ns = m.normals; int[] ts = m.triangles;
            float h = Mathf.Max(m.bounds.max.y, 0.1f), seed = (float)rng.NextDouble() * 40f;
            int baseIdx = mb.V.Count;
            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 pos = origin + rot * Vector3.Scale(vs[i], sc);
                Vector3 nn = (rot * Vector3.Scale(ns[i], new Vector3(1f / sc.x, 1f / sc.y, 1f / sc.z))).normalized;
                float hf = Mathf.Clamp01(vs[i].y / h);
                float wet = 1f - Mathf.SmoothStep(0f, 1f, (pos.y - waterY - 0.3f) / 2.6f);
                float moss = Mathf.Clamp01((nn.y - 0.35f) * 2f) * 0.55f * (0.35f + 0.65f * Pn(pos.x * 0.9f + seed, pos.z * 0.9f));
                mb.V.Add(pos); mb.N.Add(nn); mb.C.Add(new Color(0.8f + 0.2f * hf, wet, moss, 0f));
            }
            for (int i = 0; i < ts.Length; i += 3) AddTri(mb, baseIdx + ts[i], baseIdx + ts[i + 1], baseIdx + ts[i + 2], false);
            return true;
        }

        private static void AddRock(Mb mb, Vector3 centre, Vector3 n, float rad, float waterY, System.Random rng)
        {
            Vector3 t = Vector3.Cross(n, Vector3.up); if (t.sqrMagnitude < 1e-4f) t = Vector3.right; t.Normalize();
            Vector3 b = Vector3.Cross(t, n);
            float seed = (float)rng.NextDouble() * 50f;
            const int rings = 6, seg = 9;
            int baseIdx = mb.V.Count;
            for (int r = 1; r < rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                for (int s = 0; s < seg; s++)
                {
                    float th = Mathf.PI * 2f * s / seg;
                    Vector3 dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    float k = 1f + (Pn(dir.x * 1.7f + seed, dir.y * 1.7f + dir.z * 1.3f) - 0.5f) * 0.8f;
                    Vector3 pos = centre + t * (dir.x * rad * 1.35f * k) + b * (dir.y * rad * 0.8f * k) + n * (dir.z * rad * 0.8f * k);
                    float wet = 1f - Mathf.SmoothStep(0f, 1f, (pos.y - waterY - 0.3f) / 2.6f);
                    mb.V.Add(pos); mb.N.Add((pos - centre).normalized); mb.C.Add(new Color(0.7f + 0.3f * (dir.y * 0.5f + 0.5f), wet, 0f, 0f));
                }
            }

            int bot = mb.V.Count; mb.V.Add(centre - b * rad * 0.8f); mb.N.Add(-b); mb.C.Add(new Color(0.6f, 1f, 0f, 0f));
            int top = mb.V.Count; mb.V.Add(centre + b * rad * 0.8f); mb.N.Add(b); mb.C.Add(new Color(1f, 0f, 0f, 0f));
            for (int r = 0; r + 1 < rings - 1; r++)
            {
                for (int s = 0; s < seg; s++)
                {
                    int a = baseIdx + r * seg + s, a2 = baseIdx + r * seg + (s + 1) % seg, c = a + seg, c2 = a2 + seg;
                    AddTri(mb, a, a2, c, true); AddTri(mb, a2, c2, c, true);   // outward winding: the old order made every boulder inside-out (back-face culled front = black interior flaps)
                }
            }

            for (int s = 0; s < seg; s++)
            {
                int s2 = (s + 1) % seg;
                AddTri(mb, top, baseIdx + s2, baseIdx + s, true);
                int l = baseIdx + (rings - 2) * seg;
                AddTri(mb, bot, l + s, l + s2, true);
            }
        }
    }
}
