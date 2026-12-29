using System.Collections.Generic;
using System.IO;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane REGION-C (2026-12-15): builds the finale landscape on the baked terrain (heights: <see cref="DesertRegionC"/>): crater dressing (ruin walls, descending stairs, terrace walls, toppled head, flooded cellar pool),
    /// the salt pan (crust overlay with cracks, mirror sheets, colourful algae ponds, wind-sculpted salt towers, dust-storm wall), the gorge (green carpet, stepping river + falls, wall cascades, palms) and the
    /// oasis amphitheatre (rock-cut facade, ruined lighthouse tower, spires). Props: Tools/blender/props_regionc.py. Seeded; every prop is ground-snapped (DesertPlace).
    /// </summary>
    internal static class DesertRegionCBuild
    {
        private const string Dir = "Assets/_Project/Art/Water", TexDir = "Assets/_Project/Art/Desert/Textures";
        private static Transform _root;
        private static System.Random _rng;
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
        private static float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        public static void Build(Transform parent)
        {
            _root = new GameObject("DesertRegionC").transform; _root.SetParent(parent, false);
            _rng = new System.Random(20261217);
            Directory.CreateDirectory(Dir); Directory.CreateDirectory(TexDir);
            ClearScatter(parent);
            Crater(); Pan(); Gorge(); Oasis();
            Debug.Log("[DesertRegionC] built");
        }

        // ------------------------------------------------------------------------------------------------ materials

        private static Material Lit(string name, Color c, Texture2D d, Texture2D n, float smooth, float tile = 0f)
        {
            if (Mats.TryGetValue(name, out Material have)) return have;
            string path = Dir + "/Rc_" + name + ".mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Rc_" + name };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
            if (d != null) m.SetTexture("_BaseMap", d);
            if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            AssetDatabase.CreateAsset(m, path);
            Mats[name] = m;
            return m;
        }

        private static Material RoleFor(string role)
        {
            switch (role)
            {
                case "Salt": return Lit("Salt", new Color(0.86f, 0.76f, 0.63f), SaltTex(false), SaltTex(true), 0.04f);
                case "SaltRose": return Lit("SaltRose", new Color(0.98f, 0.66f, 0.62f), SaltTex(false), SaltTex(true), 0.2f);
                case "RockRose": return Lit("RockRose", new Color(0.80f, 0.47f, 0.33f), DesertHeroTextures.Albedo(), DesertHeroTextures.Normal(), 0.08f);
                case "RockPale": return Lit("RockPale", new Color(0.88f, 0.68f, 0.50f), DesertHeroTextures.Albedo(), DesertHeroTextures.Normal(), 0.08f);
                case "Sandstone": return Lit("Sand", new Color(0.84f, 0.64f, 0.46f), DesertHeroTextures.Albedo(), DesertHeroTextures.Normal(), 0.08f);
                case "Strata": return Lit("Strat", new Color(0.66f, 0.43f, 0.31f), DesertHeroTextures.Albedo(), DesertHeroTextures.Normal(), 0.08f);
                case "Cream": return Lit("Cream", new Color(0.86f, 0.72f, 0.55f), DesertHeroTextures.Albedo(), DesertHeroTextures.Normal(), 0.08f);
                case "Shade": return Lit("Shade", new Color(0.05f, 0.035f, 0.03f), null, null, 0f);
            }

            return null;
        }

        private static GameObject Prop(string name, float x, float z, float yaw, float scale, float foot, float sink, bool collider, float tilt = 0f, float? y = null)
        {
            GameObject go = DesertPlace.Put(name, _root, x, z, yaw, scale, foot, sink, collider, tilt);
            if (go == null) return null;
            if (y.HasValue) go.transform.position = new Vector3(x, y.Value, z);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) if (ms[i] != null) { string rn = ms[i].name.Split('.')[0]; bool ruin = name.Contains("RuinWall") || name.Contains("Stairs") || name.Contains("TerraceWall"); Material rm = ruin && (rn == "Sandstone" || rn == "Strata") ? OwnAssets.StatueMaterial(rn, true) : RoleFor(rn); if (rm != null) ms[i] = rm; }
                r.sharedMaterials = ms;
            }

            return go;
        }

        private static float G(float x, float z) => DesertPlace.Ground(x, z);

        private static Vector2 AtArc(float arc, out Vector2 dir)
        {
            var t = DesertLayout.Track; int i = 1;
            while (i < t.Length - 1 && DesertLayout.TrackArc[i] < arc) i++;
            dir = (t[Mathf.Min(i + 3, t.Length - 1)] - t[Mathf.Max(i - 3, 0)]).normalized;
            return t[i];
        }

        private static float RoadDist(Vector2 p) => DesertLayout.NearestTrack(p, 300f, out float d, out _) ? d : 300f;

        private static void ClearScatter(Transform root)
        {
            Transform sc = root.Find("DesertScatter"); if (sc == null) return;
            var kill = new List<GameObject>();
            foreach (Transform kind in sc) foreach (Transform t in kind)
            {
                Vector2 p = new Vector2(t.position.x, t.position.z);
                bool pan = Vector2.Distance(p, DesertRegionC.PanCentre) < DesertRegionC.PanWallR + 10f;
                bool gorge = false, cellar = Vector2.Distance(p, DesertRegionC.CellarCentre) < 44f;
                if (DesertLayout.NearestTrack(p, 70f, out float d, out int idx)) { float s = DesertLayout.TrackArc[idx]; gorge = s > DesertRegionC.GorgeStart - 20f && s < DesertRegionC.GorgeEnd + 40f; }
                if (pan || gorge || cellar) kill.Add(t.gameObject);
            }

            foreach (GameObject g in kill) Object.DestroyImmediate(g);
            Debug.Log("[DesertRegionC] cleared " + kill.Count + " scatter instances");
        }

        // ------------------------------------------------------------------------------------------------ textures

        /// <summary>GROUND3: real salt crust. Big irregular polygon plates (4 per 20 m tile, jittered Voronoi) with raised, crumbly rims and sunken seams, albedo ~0.65 with per-plate tint,
        /// a wind-blown dust layer, damp grey-brown seams and sparse crystal glints. Tiles seamlessly.</summary>
        private static Texture2D SaltTex(bool normal)
        {
            string dp = TexDir + "/Salt_Crust6_D.png", np = TexDir + "/Salt_Crust6_N.png";
            if (!File.Exists(dp) || !File.Exists(np))
            {
                Directory.CreateDirectory(TexDir);
                const int S = 2048, Cells = 6;
                var pts = new Vector2[Cells, Cells]; var rnd = new System.Random(311);
                for (int j = 0; j < Cells; j++) for (int i = 0; i < Cells; i++) pts[i, j] = new Vector2(i + 0.1f + 0.8f * (float)rnd.NextDouble(), j + 0.1f + 0.8f * (float)rnd.NextDouble());
                float Wrap(float v, int p) => ((v % p) + p) % p;
                float Hash(int x, int y, int s) { int h = x * 374761393 + y * 668265263 + s * 144665; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
                float VNoise(float x, float y, int period, int seed)   // tileable value noise, `period` lattice cells per tile
                {
                    float fx = x * period, fy = y * period; int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy); float tx = fx - ix, ty = fy - iy;
                    tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
                    float a = Hash(((ix % period) + period) % period, ((iy % period) + period) % period, seed), b = Hash((((ix + 1) % period) + period) % period, ((iy % period) + period) % period, seed);
                    float c = Hash(((ix % period) + period) % period, (((iy + 1) % period) + period) % period, seed), d = Hash((((ix + 1) % period) + period) % period, (((iy + 1) % period) + period) % period, seed);
                    return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
                }
                var hgt = new float[S * S]; var col = new Color[S * S];
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    // domain-warped position so the seams meander instead of running straight
                    float wu = u + 0.035f * (VNoise(u, v, 6, 1) - 0.5f) + 0.012f * (VNoise(u, v, 18, 2) - 0.5f), wv = v + 0.035f * (VNoise(u, v, 6, 3) - 0.5f) + 0.012f * (VNoise(u, v, 18, 4) - 0.5f);
                    Vector2 q = new Vector2(wu, wv) * Cells; int cx = Mathf.FloorToInt(q.x), cy = Mathf.FloorToInt(q.y);
                    float f1 = 9f, f2 = 9f; int id1 = 0;
                    for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
                    {
                        int ni = cx + di, nj = cy + dj; int wi = (int)Wrap(ni, Cells), wj = (int)Wrap(nj, Cells);
                        Vector2 pt = pts[wi, wj] + new Vector2(ni - wi, nj - wj);
                        float d = Vector2.Distance(q, pt);
                        if (d < f1) { f2 = f1; f1 = d; id1 = wi * 31 + wj; } else if (d < f2) f2 = d;
                    }
                    float edge = f2 - f1;                                            // 0 on the seam
                    float rim = Mathf.SmoothStep(0f, 1f, edge / 0.05f) * (1f - Mathf.SmoothStep(0f, 1f, (edge - 0.05f) / 0.14f));   // raised lip just inside the seam
                    float seam = 1f - Mathf.SmoothStep(0f, 1f, edge / 0.03f);       // the crack itself
                    float plateDome = Mathf.SmoothStep(0f, 1f, edge / 0.45f);        // plates dome slightly: they curl up at the rim and sag in the middle
                    float grain = VNoise(u, v, 96, 5), grain2 = VNoise(u, v, 40, 6), mid = VNoise(u, v, 10, 7), big = VNoise(u, v, 3, 8);
                    float crumble = (grain - 0.5f) * 0.55f * (0.4f + rim);
                    hgt[y * S + x] = 0.34f * rim + 0.20f * plateDome + crumble * 0.45f + 0.12f * (mid - 0.5f) - 0.7f * seam;
                    float plate = 0.67f + 0.10f * (((id1 * 7919) % 100) / 100f - 0.5f) * 2f;   // per-plate brightness
                    float l = plate * (0.90f + 0.10f * grain2) + 0.07f * rim - 0.22f * seam;
                    // wind-blown dust: sandy film pooled in the low middles and seams
                    float dust = Mathf.SmoothStep(0.35f, 0.8f, big * 0.55f + mid * 0.45f) * (0.35f + 0.65f * (1f - rim));
                    Color salt = new Color(l, l * 0.985f, l * 0.95f, 1f);
                    Color sand = new Color(0.58f, 0.47f, 0.34f, 1f) * (0.85f + 0.3f * grain);
                    Color c3 = Color.Lerp(salt, sand, dust * 0.38f + seam * 0.35f);
                    // crystal glints: a sparse scatter of near-white grains on the rims
                    float glint = Hash(x, y, 99) > 0.9965f - 0.004f * rim ? 1f : 0f;
                    c3 = Color.Lerp(c3, new Color(0.97f, 0.97f, 0.95f), glint * 0.85f);
                    c3.a = 1f; col[y * S + x] = c3;
                }
                var dt = new Texture2D(S, S, TextureFormat.RGBA32, false); dt.SetPixels(col); File.WriteAllBytes(dp, dt.EncodeToPNG());
                var nm = new Color[S * S];
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float hx = hgt[y * S + (x + 1) % S] - hgt[y * S + (x + S - 1) % S], hy = hgt[((y + 1) % S) * S + x] - hgt[((y + S - 1) % S) * S + x];
                    Vector3 n = new Vector3(-hx * 3.2f, -hy * 3.2f, 1f).normalized; nm[y * S + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }

                var nt = new Texture2D(S, S, TextureFormat.RGBA32, false, true); nt.SetPixels(nm); File.WriteAllBytes(np, nt.EncodeToPNG());
                Object.DestroyImmediate(dt); Object.DestroyImmediate(nt);
                AssetDatabase.ImportAsset(dp); AssetDatabase.ImportAsset(np);
                var imp = (TextureImporter)AssetImporter.GetAtPath(np); imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(normal ? np : dp);
        }


        /// <summary>GROUND3: a soft alpha-faded dark film hugging the ground around a water body (damp salt: darker, slightly bluish-grey). Vertex alpha falls off with distance from the rectangle.</summary>
        private static void WetPatch(Transform parent, Vector2 c, float hx, float hz, float reach)
        {
            const float cell = 3f;
            float ex = hx + reach, ez = hz + reach;
            int nx = Mathf.CeilToInt(ex * 2f / cell) + 1, nz = Mathf.CeilToInt(ez * 2f / cell) + 1;
            var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>();
            for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++)
            {
                float x = c.x - ex + ix * cell, z = c.y - ez + iz * cell;
                float dx = Mathf.Max(Mathf.Abs(x - c.x) - hx, 0f), dz = Mathf.Max(Mathf.Abs(z - c.y) - hz, 0f), d = Mathf.Sqrt(dx * dx + dz * dz);
                float n = Mathf.PerlinNoise(x * 0.07f + 3f, z * 0.07f - 8f);
                float a = Mathf.Clamp01(1f - d / (reach * (0.55f + 0.6f * n)));
                a = a * a * (3f - 2f * a) * 0.55f;
                float h = G(x, z); a *= 1f - Mathf.SmoothStep(0f, 1f, (h - (DesertRegionC.PanBaseY + 0.5f)) / 1.5f);   // stays on the flat pan floor, never climbs the walls
                verts.Add(new Vector3(x, h + 0.16f, z)); cols.Add(new Color(1f, 1f, 1f, a));
            }

            for (int iz = 0; iz < nz - 1; iz++) for (int ix = 0; ix < nx - 1; ix++)
            {
                int a = iz * nx + ix, b = a + 1, cc = a + nx, d2 = cc + 1;
                tris.Add(a); tris.Add(cc); tris.Add(b); tris.Add(b); tris.Add(cc); tris.Add(d2);
            }

            var mesh = new Mesh { name = "WetPatch", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            var nrm = new Vector3[verts.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up; mesh.SetNormals(nrm);
            Save(mesh, "WetPatch" + Mathf.RoundToInt(c.x) + "_" + Mathf.RoundToInt(c.y));
            var go = new GameObject("WetPatch"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = WetMat(); mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        private static Material WetMat()
        {
            if (Mats.TryGetValue("WetFilm", out Material have)) return have;
            string path = Dir + "/Rc_WetFilm.mat"; AssetDatabase.DeleteAsset(path);
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Rc_WetFilm" };
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f);
            m.SetColor("_BaseColor", new Color(0.30f, 0.29f, 0.28f, 1f)); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
            AssetDatabase.CreateAsset(m, path); Mats["WetFilm"] = m; return m;
        }

        // ------------------------------------------------------------------------------------------------ meshes

        private static Mesh Save(Mesh mesh, string name)
        {
            string p = Dir + "/Rc_" + name + ".asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(mesh, p); return mesh;
        }

        /// <summary>Depth-shaded water over a rectangle (cells of <paramref name="cell"/>): alpha and foam from the water depth over the real ground, like the oasis pond.</summary>
        private static void DepthWater(string name, Vector2 c, float hx, float hz, float y, Material m, float cell)
        {
            int nx = Mathf.CeilToInt(hx * 2f / cell) + 1, nz = Mathf.CeilToInt(hz * 2f / cell) + 1;
            var depth = new float[nx, nz];
            for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++) depth[ix, iz] = y - G(c.x - hx + ix * cell, c.y - hz + iz * cell);
            var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>();
            for (int iz = 0; iz < nz - 1; iz++) for (int ix = 0; ix < nx - 1; ix++)
            {
                bool any = false; for (int k = 0; k < 4; k++) if (depth[ix + (k & 1), iz + (k >> 1)] > -0.05f) any = true;
                if (!any) continue;
                var ci = new int[4];
                for (int k = 0; k < 4; k++)
                {
                    int cx = ix + (k & 1), cz = iz + (k >> 1); float dd = depth[cx, cz];
                    float foam = (1f - Mathf.SmoothStep(0f, 1f, dd / 0.22f)) * 0.9f, alpha = Mathf.SmoothStep(0f, 1f, (dd + 0.04f) / 0.45f);
                    ci[k] = verts.Count; verts.Add(new Vector3(c.x - hx + cx * cell, y, c.y - hz + cz * cell)); cols.Add(new Color(1f - foam, 1f, 1f, alpha));
                }

                tris.Add(ci[0]); tris.Add(ci[2]); tris.Add(ci[1]); tris.Add(ci[1]); tris.Add(ci[2]); tris.Add(ci[3]);
            }

            if (verts.Count == 0) return;
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            var nrm = new Vector3[verts.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up;
            mesh.SetNormals(nrm); mesh.RecalculateBounds(); Save(mesh, name);
            var go = new GameObject(name); go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        /// <summary>REALISM3: salt-pan mirror lakes: clear shallow water over bright salt, reflecting the real sky (was a flat grey-green Lit).</summary>
        private static Material MirrorWater()
        {
            string path = Dir + "/Rc_MirrorLake.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("FragileCargo/Water")) { name = "Rc_MirrorLake" }; AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Desert", 1f); m.SetFloat("_Mirror", 0f);   // the cube shows the skybox reflection; the live sheet (WaterReflection) copies the colours and adds the planar mirror
            m.SetColor("_Deep", new Color(0.06f, 0.20f, 0.24f)); m.SetColor("_Shallow", new Color(0.45f, 0.66f, 0.62f)); m.SetColor("_Silt", new Color(0.62f, 0.68f, 0.60f)); m.SetFloat("_Opacity", 0.78f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Water(string name, Color deep, Color shallow, Color silt, Vector2 flow, float opacity)
        {
            string path = Dir + "/Rc_W_" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("FragileCargo/Water")) { name = "Rc_W_" + name }; AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Mirror", 0f); m.SetFloat("_VertexColor", 1f); m.SetFloat("_FoamOnly", 0f); m.SetVector("_Flow", new Vector4(flow.x, flow.y, 0f, 0f));
            m.SetFloat("_Desert", 1f); m.SetColor("_Deep", deep); m.SetColor("_Shallow", shallow); m.SetColor("_Silt", silt); m.SetFloat("_Opacity", opacity);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------------------------------------ crater

        private static void Crater()
        {
            var g = new GameObject("Crater").transform; g.SetParent(_root, false);
            float plaza = DesertRegionCShots.ArcOf(DesertLayout.CityIndex);
            // flooded temple cellar: turquoise pool at the bottom of the pit, ruined walls round its rim, a stair flight and the breach ramp
            Vector2 cc = DesertRegionC.CellarCentre, u = DesertRegionC.CellarAxisU, lf = DesertRegionC.CellarLeft;
            float floorY = G(cc.x + lf.x * 4f, cc.y + lf.y * 4f);
            DepthWater("CellarPool", cc, 26f, 26f, floorY + 1.6f, Water("Cellar", new Color(0.02f, 0.30f, 0.36f), new Color(0.20f, 0.78f, 0.68f), new Color(0.25f, 0.62f, 0.48f), new Vector2(0.05f, 0.03f), 0.92f), 1.1f);
            float rimY = G(cc.x - lf.x * 20f, cc.y - lf.y * 20f);
            for (int k = -1; k <= 1; k++)   // three ruined walls round the cellar (the side toward the road is the open breach)
            {
                Vector2 p = cc + lf * 16f + u * (k * 17f);
                Prop("Own_RegionC_RuinWall_01", p.x, p.y, Mathf.Atan2(lf.x, lf.y) * Mathf.Rad2Deg + 90f, R(0.9f, 1.05f), 8f, 0.5f, true);
            }

            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 p = cc + u * (s * 22f) - lf * 2f;
                Prop("Own_RegionC_RuinWall_01", p.x, p.y, Mathf.Atan2(lf.x, lf.y) * Mathf.Rad2Deg, 0.8f, 8f, 0.5f, true);
            }

            Vector2 st = cc - lf * 18f;   // stairs from the plaza level into the breach
            Prop("Own_RegionC_Stairs_01", st.x, st.y, Mathf.Atan2(lf.x, lf.y) * Mathf.Rad2Deg + 180f, 1f, 9f, 0.3f, true);
            // tall ruined walls and fallen head along the plaza edges and the avenue
            for (int i = 0; i < 9; i++)
            {
                float s = plaza + R(-160f, 120f); Vector2 p = AtArc(s, out Vector2 d); float side = (i % 2 == 0 ? 1f : -1f) * R(32f, 78f);
                p += new Vector2(d.y, -d.x) * side;
                if (Vector2.Distance(p, DesertRegionC.CellarCentre) < 34f || DesertExtendBuild.Blocks(p) && Vector2.Distance(p, new Vector2(DesertLayout.Control[23].x - 40f, DesertLayout.Control[23].z + 48f)) < 36f) continue;
                Prop("Own_RegionC_RuinWall_01", p.x, p.y, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + R(-30f, 30f), R(1.0f, 1.5f), 8f, 0.6f, true);
            }

            Vector2 hp = AtArc(plaza - 70f, out Vector2 hd) + new Vector2(hd.y, -hd.x) * -34f;
            Prop("Own_RegionC_Head_01", hp.x, hp.y, R(0f, 360f), 1.3f, 6f, 1.5f, true);
            // terrace walls climbing the inner slope on both sides of the gate: ring the crater, lying along the contours
            for (int i = 0; i < 26; i++)
            {
                float ang = R(0f, Mathf.PI * 2f), rad = R(135f, 235f);
                Vector2 p = DesertRegionC.CityC + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                if (RoadDist(p) < 24f) continue;
                Prop("Own_RegionC_TerraceWall_01", p.x, p.y, -ang * Mathf.Rad2Deg + 0f, R(1.1f, 1.7f), 10f, 0.4f, false);
            }
        }

        // ------------------------------------------------------------------------------------------------ salt pan

        /// <summary>SALTGLOSS: the white plaster was this crust overlay (base colour pure white, smoothness 0.04 plus URP specular/env reflection, normal bump 1 on a 3.2x height map), not the terrain Salt layer under it (which it hides). Matte warm off-white below the sand's brightness, soft cracks.</summary>
        private static Material SaltFloorMat()
        {
            Material m = Lit("SaltFloor", new Color(0.72f, 0.66f, 0.56f), SaltTex(false), SaltTex(true), 0f);
            m.SetColor("_BaseColor", new Color(0.72f, 0.66f, 0.56f)); m.SetFloat("_Smoothness", 0f); m.SetFloat("_BumpScale", 0.3f);
            m.SetFloat("_SpecularHighlights", 0f); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(m); return m;
        }

        private static void Pan()
        {
            var g = new GameObject("SaltPan").transform; g.SetParent(_root, false);
            Vector2 B = DesertRegionC.PanCentre;
            // 1. crust overlay: geometric crusted plates over the pan floor and the wall slopes (not in the bowls: those are water)
            const float Cell = 1.5f, Reach = 196f;
            int n = Mathf.CeilToInt(Reach * 2f / Cell) + 1;
            var mk = new float[n, n]; var yy = new float[n, n];
            for (int iz = 0; iz < n; iz++) for (int ix = 0; ix < n; ix++)
            {
                float x = B.x - Reach + ix * Cell, z = B.y - Reach + iz * Cell, h = G(x, z), d = Vector2.Distance(new Vector2(x, z), B);
                bool bowl = DesertRegionC.PondDepression(new Vector2(x, z)) < -0.05f && h < DesertRegionC.PanBaseY - 0.04f;
                float edge = DesertRegionC.PanWallR - 6f + 10f * (Mathf.PerlinNoise(x * 0.03f, z * 0.03f) - 0.5f);
                float sl = Mathf.Abs(G(x + 1.5f, z) - G(x - 1.5f, z)) / 3f + Mathf.Abs(G(x, z + 1.5f) - G(x, z - 1.5f)) / 3f;
                // BUILD2: continuous coverage field instead of an on/off mask: the crust sinks under the ground as the field falls below 0, so the rim follows the terrain (no grid stair-steps)
                float m = Mathf.Min(Mathf.Min((edge - d) / 22f, (0.42f - sl) / 0.3f), Mathf.Min((RoadDist(new Vector2(x, z)) - 9f) / 14f, bowl ? -1f : 9f));   // GROUND3: wide feather
                mk[ix, iz] = m; yy[ix, iz] = h + Mathf.Lerp(-0.12f, 0.1f + Mathf.Min(sl, 0.42f) * 1.3f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m / 0.8f))) - 0.5f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-m));   // crust thins to nothing across the feather band
            }

            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>(); var map = new Dictionary<int, int>();
            int V(int ix, int iz)
            {
                int key = iz * n + ix; if (map.TryGetValue(key, out int v)) return v;
                v = verts.Count; map[key] = v; float x = B.x - Reach + ix * Cell, z = B.y - Reach + iz * Cell;
                verts.Add(new Vector3(x, yy[ix, iz], z)); uvs.Add(new Vector2(x / 40f, z / 40f)); return v;
            }

            for (int iz = 0; iz < n - 1; iz++) for (int ix = 0; ix < n - 1; ix++)
            {
                if (Mathf.Max(Mathf.Max(mk[ix, iz], mk[ix + 1, iz]), Mathf.Max(mk[ix, iz + 1], mk[ix + 1, iz + 1])) <= -1f) continue;   // fully sunk: nothing
                int a = V(ix, iz), b = V(ix + 1, iz), c = V(ix, iz + 1), d = V(ix + 1, iz + 1);
                tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
            }

            var crust = new Mesh { name = "SaltCrust", indexFormat = IndexFormat.UInt32 };
            crust.SetVertices(verts); crust.SetUVs(0, uvs); crust.SetTriangles(tris, 0); crust.RecalculateNormals(); crust.RecalculateBounds(); Save(crust, "SaltCrust");
            var cg = new GameObject("SaltCrust"); cg.transform.SetParent(g, false);
            cg.AddComponent<MeshFilter>().sharedMesh = crust;
            var cr = cg.AddComponent<MeshRenderer>(); cr.sharedMaterial = SaltFloorMat(); cr.shadowCastingMode = ShadowCastingMode.Off;
            // 2. mirror sheets (planar reflection of sky, mesas, towers) in the big shallow bowls
            Material baseMat = MirrorWater();
            foreach (Vector4 r in DesertRegionC.MirrorRects)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = "SaltMirror";
                Object.DestroyImmediate(cube.GetComponent<Collider>()); cube.transform.SetParent(g, false);
                cube.transform.position = new Vector3(r.x, DesertRegionC.MirrorY - 0.1f, r.y); cube.transform.localScale = new Vector3(r.z * 2f, 0.2f, r.w * 2f);
                cube.GetComponent<Renderer>().sharedMaterial = baseMat; cube.AddComponent<FragileCargo.Game.WaterReflection>().MaxDistance = 220f;   // PERFMIRROR: a salt lake 300 m away re-rendered the whole scene (1.2 M tris) for a few pixels
            }

            foreach (Vector4 r in DesertRegionC.MirrorRects) WetPatch(g, new Vector2(r.x, r.y), r.z, r.w, 22f);   // GROUND3: damp, darker crust around the mirror lakes
            for (int i = 0; i < 4; i++) { Vector4 pp = DesertRegionC.Ponds[i]; WetPatch(g, new Vector2(pp.x, pp.y), pp.z * 1.5f, pp.z * 1.5f, 12f); }
            // 3. algae ponds: pink, orange, turquoise, rose
            Color[][] pal =
            {
                new[] { new Color(0.55f, 0.10f, 0.22f), new Color(0.95f, 0.45f, 0.55f), new Color(0.85f, 0.38f, 0.45f) },
                new[] { new Color(0.65f, 0.22f, 0.04f), new Color(1.00f, 0.62f, 0.15f), new Color(0.92f, 0.50f, 0.12f) },
                new[] { new Color(0.02f, 0.28f, 0.34f), new Color(0.25f, 0.85f, 0.75f), new Color(0.30f, 0.70f, 0.55f) },
                new[] { new Color(0.40f, 0.08f, 0.30f), new Color(0.90f, 0.40f, 0.65f), new Color(0.80f, 0.35f, 0.50f) },
            };
            for (int i = 0; i < 4; i++)
            {
                Vector4 p = DesertRegionC.Ponds[i];
                DepthWater("AlgaePond" + i, new Vector2(p.x, p.y), p.z * 1.5f, p.z * 1.5f, DesertRegionC.PondWaterY, Water("Algae" + i, pal[i][0], pal[i][1], pal[i][2], new Vector2(0.02f, 0.01f), 0.97f), 1.4f);
            }

            // 4. wind-sculpted salt towers on the platforms, grouped; a few big ones beside the road's ledge
            string[] tw = { "Own_RegionC_SaltTower_01", "Own_RegionC_SaltTower_02", "Own_RegionC_SaltTower_03" };
            int placed = 0;
            for (int grp = 0; grp < 9; grp++)
            {
                float ang = R(0f, Mathf.PI * 2f), rad = R(25f, 135f); Vector2 c = B + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                int cnt = _rng.Next(3, 7);
                for (int k = 0; k < cnt; k++)
                {
                    Vector2 p = c + new Vector2(R(-14f, 14f), R(-14f, 14f));
                    if (G(p.x, p.y) < DesertRegionC.PanBaseY - 0.05f || RoadDist(p) < 22f || Vector2.Distance(p, B) > DesertRegionC.PanFloorR) continue;
                    bool inMirror = false; foreach (Vector4 r in DesertRegionC.MirrorRects) if (Mathf.Abs(p.x - r.x) < r.z + 2f && Mathf.Abs(p.y - r.y) < r.w + 2f && G(p.x, p.y) < DesertRegionC.MirrorY + 0.1f) inMirror = true;
                    if (inMirror) continue;
                    Prop(tw[k % 3 == 0 ? 0 : _rng.Next(3)], p.x, p.y, R(0f, 360f), R(0.9f, 1.9f), 3f, 1.0f, false, 0f);
                    placed++;
                }
            }

            for (int i = 0; i < 6; i++)   // gate towers flanking the road where it meets the pan
            {
                float s = DesertRegionCShots.ArcOf(27.4f + i * 0.2f); Vector2 p = AtArc(s, out Vector2 d) + new Vector2(d.y, -d.x) * ((i % 2 == 0 ? 1f : -1f) * R(18f, 30f));
                if (G(p.x, p.y) < 0f) continue;
                Prop(tw[i % 2], p.x, p.y, R(0f, 360f), R(1.2f, 1.9f), 3f, 1.0f, true); placed++;
            }

            // 5. wreck field: extra stranded wagons/bones are placed by DesertExtendBuild; add toppled obelisks half sunk in the crust and a dust-storm wall on the horizon
            DustWall(g);
            Debug.Log("[DesertRegionC] salt towers " + placed);
        }

        private static void DustWall(Transform parent)
        {
            // an open cylinder segment far to the west/south-west, textured with soft billows (alpha), unlit-ish: the storm that never arrives
            const int Seg = 48, Rows = 6;
            Vector2 c = DesertRegionC.PanCentre; float r = 620f, a0 = 200f * Mathf.Deg2Rad, a1 = 330f * Mathf.Deg2Rad;
            var verts = new List<Vector3>(); var cols = new List<Color>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int j = 0; j <= Rows; j++) for (int i = 0; i <= Seg; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)Seg), t = j / (float)Rows;
                float rad = r + 18f * Mathf.Sin(i * 0.7f) + 25f * Mathf.PerlinNoise(i * 0.3f, j * 0.4f);
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
                float h = 20f + 165f * t * (0.75f + 0.5f * Mathf.PerlinNoise(i * 0.22f, 4f));
                verts.Add(new Vector3(p.x, 6f + h, p.y)); uv.Add(new Vector2(i * 0.25f, t));
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(i, Seg - i) / 8f);
                cols.Add(new Color(0.86f, 0.62f, 0.40f, (1f - t * t) * 0.7f * edge * (j == 0 ? 0.5f : 1f)));
            }

            for (int j = 0; j < Rows; j++) for (int i = 0; i < Seg; i++)
            {
                int a = j * (Seg + 1) + i, b = a + 1, c2 = a + Seg + 1, d = c2 + 1;
                tris.Add(a); tris.Add(c2); tris.Add(b); tris.Add(b); tris.Add(c2); tris.Add(d);
            }

            var mesh = new Mesh { name = "DustWall", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); Save(mesh, "DustWall");
            string mp = Dir + "/Rc_DustWall.mat"; AssetDatabase.DeleteAsset(mp);
            var m = new Material(Shader.Find("Sprites/Default")) { name = "Rc_DustWall" }; AssetDatabase.CreateAsset(m, mp);
            // HORIZON2: the wall is no longer placed: a 165 m Sprites/Default (default-shader) translucent slab read as a grey card on the horizon (found by HorizonProbeTests). Mesh/material assets are still written.
        }

        // ------------------------------------------------------------------------------------------------ gorge

        private static void Gorge()
        {
            var g = new GameObject("Gorge").transform; g.SetParent(_root, false);
            float a0 = DesertRegionC.GorgeStart - 30f, a1 = DesertRegionC.GorgeEnd + 40f;
            // river strips: reaches and falls
            var pieces = new List<(float a, float b, float speed, bool fall)>();
            float prev = a0;
            for (int k = 0; k < 3; k++)
            {
                float f = DesertRegionC.FallArc(k);
                pieces.Add((prev, f - 4f, 1.6f, false)); pieces.Add((f - 4f, f + 4f, 4.5f, true)); prev = f + 4f;
            }

            pieces.Add((prev, a1, 1.6f, false));
            int pi = 0;
            foreach (var pc in pieces)
            {
                var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>(); Vector2 flow = Vector2.zero; int rows = 0;
                for (float s = pc.a; s <= pc.b + 0.01f; s += 2.2f)
                {
                    if (!DesertRegionC.River(s, out Vector2 pos, out float wy, out _)) continue;
                    AtArc(s, out Vector2 d); Vector2 right = new Vector2(d.y, -d.x); flow += d;
                    float slope = Mathf.Abs(DesertRegionC.FallAt(s + 1.2f) - DesertRegionC.FallAt(s - 1.2f)) / 2.4f, foam = Mathf.Clamp01(slope * 2.2f);
                    for (int w = 0; w < 5; w++)
                    {
                        float off = (w - 2) * 1.8f; float a = w == 0 || w == 4 ? 0f : 1f;
                        verts.Add(new Vector3(pos.x + right.x * off, wy + 0.0f, pos.y + right.y * off)); cols.Add(new Color(1f - Mathf.Max(foam, w == 0 || w == 4 ? 0.75f : 0f), 1f, 1f, a));
                    }

                    rows++;
                }

                for (int r = 0; r < rows - 1; r++) for (int w = 0; w < 4; w++)
                {
                    int a = r * 5 + w, b = a + 1, c = a + 5, d = c + 1; tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
                }

                if (rows < 2) continue;
                var mesh = new Mesh { name = "RiverPiece" + pi, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
                var nrm = new Vector3[verts.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up; mesh.SetNormals(nrm); mesh.RecalculateBounds(); Save(mesh, "River" + pi);
                flow = (flow / rows).normalized * pc.speed;
                var go = new GameObject("River" + pi); go.transform.SetParent(g, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Water("River" + pi, new Color(0.01f, 0.24f, 0.30f), new Color(0.12f, 0.62f, 0.58f), new Color(0.15f, 0.50f, 0.36f), flow, 0.9f);
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; pi++;
            }

            // lower lake where the river ends: a turquoise pool beside the oasis road
            DesertRegionC.River(a1, out Vector2 endPos, out float endY, out _);
            DepthWater("GorgeLake", endPos, 52f, 52f, endY + 0.6f, Water("Lake", new Color(0.01f, 0.22f, 0.30f), new Color(0.16f, 0.66f, 0.62f), new Color(0.2f, 0.5f, 0.35f), new Vector2(0.06f, 0.04f), 0.93f), 1.6f);
            // grass carpet: lush green on the gorge floor and along the river, the packed road stays bare
            Carpet(g, a0 - 20f, a1 + 60f);
            // palms and reeds along the banks
            string[] palms = { "Own_Desert_Palm_01", "Own_Desert_Palm_02", "Own_Desert_PalmCluster_01" };
            int np = 0;
            for (float s = a0; s < a1 + 40f && np < 220; s += 4.5f)
            {
                if (!DesertRegionC.River(s, out Vector2 rp, out float wy, out _)) continue;
                AtArc(s, out Vector2 d); Vector2 right = new Vector2(d.y, -d.x);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_rng.NextDouble() < 0.35) continue;
                    Vector2 p = rp + right * (side * R(5.5f, 12f)) + d * R(-2f, 2f);
                    if (RoadDist(p) < 10.5f || G(p.x, p.y) < wy - 0.2f) continue;
                    string nm = palms[_rng.Next(palms.Length)];
                    Prop(nm, p.x, p.y, R(0f, 360f), R(1.2f, 2.0f), 0.8f, 0.55f, false, 2f); np++;
                }

                if (_rng.NextDouble() < 0.5)
                {
                    Vector2 p = rp + right * R(-8f, 8f);
                    Prop(_rng.NextDouble() < 0.5 ? "Own_Desert_GrassClump_01" : "Own_Desert_Shrub_01", p.x, p.y, R(0f, 360f), R(1.4f, 2.4f), 0.5f, 0.05f, false);
                }
            }

            // spires on the gorge rims and wall cascades
            for (int i = 0; i < 12; i++)
            {
                float s = R(a0, a1); AtArc(s, out Vector2 d); Vector2 p = AtArc(s, out _) + new Vector2(d.y, -d.x) * ((i % 2 == 0 ? 1f : -1f) * R(26f, 46f));
                if (Vector2.Distance(p, new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z)) > 95f) Prop("Own_RegionC_Spire_01", p.x, p.y, R(0f, 360f), R(1.0f, 1.9f), 6f, 1.2f, false);
            }

            
            Debug.Log("[DesertRegionC] gorge palms " + np);
        }

        private static void Carpet(Transform g, float a0, float a1)
        {
            const float Cell = 2f;
            var pts = new List<Vector2>(); for (float s = a0; s <= a1; s += 6f) pts.Add(AtArc(s, out _));
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (Vector2 p in pts) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.y); maxZ = Mathf.Max(maxZ, p.y); }
            minX -= 70f; minZ -= 70f; maxX += 70f; maxZ += 70f;
            int nx = Mathf.CeilToInt((maxX - minX) / Cell) + 1, nz = Mathf.CeilToInt((maxZ - minZ) / Cell) + 1;
            var al = new float[nx, nz]; var col = new Color[nx, nz]; var yy = new float[nx, nz];
            Color lush = new Color(0.27f, 0.30f, 0.16f), dry = new Color(0.46f, 0.39f, 0.24f);   // OASISGROUND: darker olive / sage, no lime   // REALISM2 palette: muted olive/straw, not lime
            for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++)
            {
                float x = minX + ix * Cell, z = minZ + iz * Cell; var p = new Vector2(x, z);
                if (!DesertLayout.NearestTrack(p, 60f, out float rd, out int ri)) continue;
                float s = DesertLayout.TrackArc[ri]; if (s < a0 || s > a1) continue;
                float h = G(x, z), along = Mathf.SmoothStep(0f, 1f, (s - a0) / 40f) * (1f - Mathf.SmoothStep(0f, 1f, (s - a1) / 30f));
                float n = Mathf.PerlinNoise(x * 0.07f + 3f, z * 0.07f);
                float dr = 99f; bool under = false;
                if (DesertRegionC.River(s, out Vector2 rp, out float wy, out _)) { dr = Vector2.Distance(p, rp); under = h < wy - 0.15f; }
                float gcov = Mathf.Max(1f - Mathf.SmoothStep(0f, 1f, (rd - 20f) / 30f), 1f - Mathf.SmoothStep(0f, 1f, (dr - 10f) / 18f)) * along * Mathf.Lerp(0.65f, 1.15f, n);
                gcov *= Mathf.SmoothStep(0f, 1f, (rd - 5.4f) / 3.4f);
                gcov *= Mathf.Lerp(0.40f, 1f, SS(0.30f, 0.55f, Mathf.PerlinNoise(x * 0.035f + 11f, z * 0.035f + 5f)));   // patchy, not a solid carpet
                gcov *= Mathf.Lerp(0.55f, 1f, SS(0.3f, 0.6f, Mathf.PerlinNoise(x * 0.16f + 31f, z * 0.16f + 2f)));   // OASISGROUND: clump-scale density so sand shows between tufts
                if (under) gcov = 0f;
                float sl = Mathf.Abs(G(x + 2f, z) - G(x - 2f, z)) / 4f + Mathf.Abs(G(x, z + 2f) - G(x, z - 2f)) / 4f;
                gcov *= 1f - SS(0.45f, 0.9f, sl);
                al[ix, iz] = Mathf.Clamp01(gcov); col[ix, iz] = Color.Lerp(lush, dry, Mathf.SmoothStep(0f, 1f, (rd - 24f) / 30f) * 0.7f + (n - 0.5f) * 0.3f); yy[ix, iz] = h + 0.05f;
            }

            var verts = new List<Vector3>(); var colors = new List<Color>(); var tris = new List<int>(); var map = new Dictionary<int, int>();
            int V(int ix, int iz)
            {
                int key = iz * nx + ix; if (map.TryGetValue(key, out int v)) return v;
                v = verts.Count; map[key] = v; float x = minX + ix * Cell, z = minZ + iz * Cell;
                verts.Add(new Vector3(x, yy[ix, iz] != 0f ? yy[ix, iz] : G(x, z) + 0.05f, z)); Color c = col[ix, iz]; c.a = al[ix, iz]; colors.Add(c); return v;
            }

            for (int iz = 0; iz < nz - 1; iz++) for (int ix = 0; ix < nx - 1; ix++)
            {
                if (al[ix, iz] <= 0.01f && al[ix + 1, iz] <= 0.01f && al[ix, iz + 1] <= 0.01f && al[ix + 1, iz + 1] <= 0.01f) continue;
                int a = V(ix, iz), b = V(ix + 1, iz), c = V(ix, iz + 1), d = V(ix + 1, iz + 1); tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
            }

            var mesh = new Mesh { name = "GorgeGrass", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(colors); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); Save(mesh, "GorgeGrass");
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Water/WadiGrass.mat");
            if (mat == null) { mat = new Material(Shader.Find("FragileCargo/Grass")); AssetDatabase.CreateAsset(mat, Dir + "/Rc_Grass.mat"); }
            var go = new GameObject("GorgeGrass"); go.transform.SetParent(g, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        /// <summary>A white-water cascade pouring down the gorge wall onto the river (follows the terrain slope).</summary>
        private static void Cascade(Transform g, float frac, float side)
        {
            float s = Mathf.Lerp(DesertRegionC.GorgeStart, DesertRegionC.GorgeEnd, frac);
            if (!DesertRegionC.River(s, out Vector2 rp, out float wy, out _)) return;
            AtArc(s, out Vector2 d); Vector2 right = new Vector2(d.y, -d.x), dir = right * side;
            // walk outward from the river until the wall top (height stops rising)
            Vector2 p = rp; float best = G(p.x, p.y); Vector2 top = p;
            for (float t = 4f; t < 60f; t += 1f) { Vector2 q = rp + dir * t; float h = G(q.x, q.y); if (h > best) { best = h; top = q; } }
            if (best - wy < 9f) return;
            Vector2 side2 = new Vector2(-(top - rp).normalized.y, (top - rp).normalized.x);
            int steps = 36; var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps; Vector2 q = Vector2.Lerp(top, rp, t); float wd = Mathf.Lerp(2.0f, 3.4f, t);
                for (int w = 0; w < 3; w++)
                {
                    Vector2 qq = q + side2 * ((w - 1) * wd); float y = G(qq.x, qq.y) + 0.3f;
                    verts.Add(new Vector3(qq.x, y, qq.y)); cols.Add(new Color(0.12f, 1f, 1f, w == 1 ? Mathf.Clamp01(t * 8f) : 0f));
                }
            }

            for (int i = 0; i < steps; i++) for (int w = 0; w < 2; w++) { int a = i * 3 + w, b = a + 1, c = a + 3, d2 = c + 1; tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d2); }
            var mesh = new Mesh { name = "Cascade", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            var nrm = new Vector3[verts.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up; mesh.SetNormals(nrm); mesh.RecalculateBounds(); Save(mesh, "Cascade" + (int)(frac * 100));
            var go = new GameObject("Cascade"); go.transform.SetParent(g, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Water("Cascade", new Color(0.4f, 0.6f, 0.65f), new Color(0.8f, 0.95f, 0.95f), new Color(0.7f, 0.9f, 0.9f), (rp - top).normalized * 5f, 0.85f);
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        // ------------------------------------------------------------------------------------------------ oasis finale

        private static void Oasis()
        {
            var g = new GameObject("OasisFinale").transform; g.SetParent(_root, false);
            Vector2 fs = DesertRegionC.FacadeSpot(), o = new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z);
            float yaw = DesertPlace.YawToward(fs, o);
            // the facade stands on its bench; the model includes its cliff block, the terrain ring rises behind it
            GameObject f = Prop("Own_RegionC_Facade_01", fs.x, fs.y, yaw, 1.5f, 0f, 0.3f, true, 0f, DesertRegionC.FacadeBenchY);
            if (f != null) f.name = "RockCutFacade";
            if (f != null) DesertPlace.Settle(f, 1.5f, false);   // VEGIN: no gap under the downhill side of the bench
            Vector2 e = DesertRegionC.EndDir(), side = new Vector2(e.y, -e.x);
            Vector2 tp = o + e * 100f - side * 92f;
            Prop("Own_RegionC_Tower_01", tp.x, tp.y, DesertPlace.YawToward(tp, o), 1.0f, 8f, 1.0f, true);
            for (int i = 0; i < 9; i++)
            {
                float ang = R(-1.3f, 1.3f) + Mathf.Atan2(e.y, e.x), rad = R(95f, 170f); Vector2 p = o + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                if (Vector2.Distance(p, fs) < 40f || Vector2.Distance(p, tp) < 24f) continue;
                if (Vector2.Distance(p, new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z)) > 95f) Prop("Own_RegionC_Spire_01", p.x, p.y, R(0f, 360f), R(1.2f, 2.1f), 6f, 1.5f, false);
            }
        }
    }
}
