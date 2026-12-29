using System.Collections.Generic;
using System.IO;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Builds the Desert start pyramid (PyramidLayout) as one procedural mesh with REAL vertical risers and a MeshCollider that is solid exactly where it is drawn:
    /// the summit plateau, every terrace lap (with the landing bank at its inner foot) and the vertical walls between laps. Sandstone from the existing Desert terrain textures.
    /// Tops use the sand texture, walls the rock texture; UVs are metres/8 (arc along, radial or height across). Mesh + materials are generated assets (not committed).
    /// </summary>
    public static class DesertPyramid
    {
        private const string Dir = "Assets/_Project/Art/Desert";
        private const int Slices = 720;            // angular samples per lap (about 1 m per slice on the outer laps)
        private static readonly float[] RadialM = { 0f, 1f, 2f, 3.5f, 5f, 6f, 7.5f, 9f, 10f, 11f, 12f, 13f }; // metres from the inner foot; 0 and Step (13) are exact edges, 10 = parapet start

        private sealed class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> Top = new List<int>(), Wall = new List<int>(), Plat = new List<int>();
            public int Add(Vector3 p, Vector2 uv) { V.Add(p); UV.Add(uv); return V.Count - 1; }
            public void Quad(List<int> t, int a, int b, int c, int d, Vector3 hint)
            {
                Tri(t, a, b, c, hint); Tri(t, a, c, d, hint);
            }
            private void Tri(List<int> t, int a, int b, int c, Vector3 hint)
            {
                Vector3 n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (n.sqrMagnitude < 1e-10f) return;
                if (Vector3.Dot(n, hint) >= 0f) { t.Add(a); t.Add(b); t.Add(c); } else { t.Add(a); t.Add(c); t.Add(b); }
            }
        }

        private static Vector3 P(float r, float th, float y) { Vector2 p = PyramidLayout.PointAt(r, th); return new Vector3(p.x, y, p.y); }
        private static float Th(float t) => Mathf.Clamp(t, 0.0004f, PyramidLayout.TwoPi - 0.0004f);

        public static void Build(Transform root)
        {
            var b = new Builder();
            float TwoPi = PyramidLayout.TwoPi, Step = PyramidLayout.Step;

            var seamIdx = new List<int[,]>();
            // ---- terrace laps ----
            for (int k = 0; k < PyramidLayout.Laps; k++)
            {
                int cols = RadialM.Length;
                var idx = new int[Slices + 1, cols];
                float arc = 0f; Vector3 prev = Vector3.zero;
                for (int i = 0; i <= Slices; i++)
                {
                    float th = TwoPi * i / Slices;
                    for (int c = 0; c < cols; c++)
                    {
                        float f = RadialM[c] / Step;
                        float r = PyramidLayout.RTop + Step * (k + f + th / TwoPi);
                        Vector3 p = P(r, th, 0f);
                        float inner = c == 0 ? 0.02f : (c == cols - 1 ? -0.02f : 0f);   // sample just inside the lap at its exact edges
                        Vector2 q = PyramidLayout.PointAt(r + inner, Th(th));
                        p.y = PyramidLayout.Height(q.x, q.y);
                        if (c == 0) { if (i > 0) arc += Vector2.Distance(new Vector2(p.x, p.z), new Vector2(prev.x, prev.z)); prev = p; }
                        idx[i, c] = b.Add(p, new Vector2(arc / 8f + k * 0.37f, RadialM[c] / 8f));
                    }
                }

                seamIdx.Add(idx);
                for (int i = 0; i < Slices; i++)
                    for (int c = 0; c < cols - 1; c++)
                        b.Quad(b.Top, idx[i, c], idx[i + 1, c], idx[i + 1, c + 1], idx[i, c + 1], Vector3.up);

                // riser wall along this lap's inner foot (also the outer drop of the lap above, or the plateau edge for lap 0)
                AddWall(b, k, 0f, (th, rIn, rOut) => (PyramidLayout.Height(PyramidLayout.PointAt(rIn, Th(th)).x, PyramidLayout.PointAt(rIn, Th(th)).y),
                                                         PyramidLayout.Height(PyramidLayout.PointAt(rOut, Th(th)).x, PyramidLayout.PointAt(rOut, Th(th)).y)));
            }

            // outermost wall: the last lap's outer edge down to the ground
            AddWall(b, PyramidLayout.Laps, 0f, (th, rIn, rOut) => (PyramidLayout.Height(PyramidLayout.PointAt(rIn, Th(th)).x, PyramidLayout.PointAt(rIn, Th(th)).y), PyramidLayout.GroundY - 1.5f));

            // ---- summit plateau: polar fan out to the spiral edge ----
            int plateauStart = b.V.Count;
            const int PSlices = 180, Rings = 8;
            var pidx = new int[PSlices + 1, Rings + 1];
            for (int i = 0; i <= PSlices; i++)
            {
                float th = TwoPi * i / PSlices, edge = PyramidLayout.RTop + Step * th / TwoPi;
                for (int q = 0; q <= Rings; q++)
                {
                    float r = edge * q / Rings;
                    Vector3 p = P(r, th, PyramidLayout.SummitY);
                    pidx[i, q] = b.Add(p, new Vector2((p.x - PyramidLayout.Center.x) / 20f, (p.z - PyramidLayout.Center.y) / 20f));   // one 20 m tile
                }
            }

            for (int i = 0; i < PSlices; i++)
                for (int q = 0; q < Rings; q++)
                    b.Quad(b.Plat, pidx[i, q], pidx[i + 1, q], pidx[i + 1, q + 1], pidx[i, q + 1], Vector3.up);

            int plateauEnd = b.V.Count;
            Directory.CreateDirectory(Dir);
            var mesh = new Mesh { name = "DesertPyramid", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(b.V); mesh.SetUVs(0, b.UV);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(b.Top, 0); mesh.SetTriangles(b.Wall, 1); mesh.SetTriangles(b.Plat, 2);
            mesh.RecalculateNormals();
            // Seams: the plateau is exactly flat, and lap k's end (th = 2pi) coincides with lap k+1's start (th = 0): average their one-sided normals so no lighting line shows.
            var nrm = new List<Vector3>(); mesh.GetNormals(nrm);
            for (int v = plateauStart; v < plateauEnd; v++) nrm[v] = Vector3.up;
            for (int k = 0; k + 1 < seamIdx.Count; k++)
                for (int c = 0; c < seamIdx[k].GetLength(1); c++)
                {
                    int a = seamIdx[k][Slices, c], d = seamIdx[k + 1][0, c];
                    Vector3 n = (nrm[a] + nrm[d]).normalized; nrm[a] = n; nrm[d] = n;
                }
            mesh.SetNormals(nrm);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            string meshPath = Dir + "/DesertPyramid.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject("DesertPyramid");
            go.transform.SetParent(root, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { TerraceMaterial(), WallMaterial(), PlateauMaterial() };
            var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh;
            BuildTrim(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[DesertPyramid] built " + b.V.Count + " vertices, " + (b.Top.Count + b.Wall.Count) / 3 + " triangles");
        }

        /// <summary>
        /// PYRFIX: visual-only carved inlay (NO collider, 3 cm proud) that makes the spiral seam read as designed: a paving-stone border band just inside the whole plateau edge (it also frames the wedge where the first
        /// riser grows out of the flat) and a threshold course across the wrap line where the flagstone plateau meets the block-paved first lap. The mesh, collider and drivable path are untouched.
        /// </summary>
        private static void BuildTrim(Transform root)
        {
            var b = new Builder(); float TwoPi = PyramidLayout.TwoPi, y = PyramidLayout.SummitY + 0.03f;
            const int N = 360; const float W = 1.1f, Gap = 0.18f;
            int prevI = -1, prevO = -1; float arc = 0f; Vector3 pp = Vector3.zero;
            for (int i = 0; i <= N; i++)
            {
                float th = TwoPi * i / N, edge = PyramidLayout.RTop + PyramidLayout.Step * th / TwoPi;
                float tt = Th(th);
                Vector3 pi = P(edge - Gap - W, tt, y), po = P(edge - Gap, tt, y);
                if (i > 0) arc += Vector2.Distance(new Vector2(po.x, po.z), new Vector2(pp.x, pp.z));
                pp = po;
                int vi = b.Add(pi, new Vector2(arc / 6f, 0f)), vo = b.Add(po, new Vector2(arc / 6f, W / 6f));
                if (i > 0) b.Quad(b.Top, prevI, vi, vo, prevO, Vector3.up);
                prevI = vi; prevO = vo;
            }

            // threshold course across the wrap line (th = 0): from the first-lap start radius to the plateau's far edge, 1.6 m wide
            const float TW = 0.8f; const int RS = 26;
            float r0 = PyramidLayout.RTop, r1 = PyramidLayout.RTop + PyramidLayout.Step;
            int[] a0 = new int[RS + 1], a1 = new int[RS + 1];
            for (int i = 0; i <= RS; i++)
            {
                float r = Mathf.Lerp(r0 + 0.2f, r1 - 0.2f, i / (float)RS);
                Vector2 c = PyramidLayout.PointAt(r, 0.0004f); Vector2 d = (PyramidLayout.PointAt(r, 0.0004f + 0.02f) - PyramidLayout.PointAt(r, 0.0004f - 0.0f)).normalized;   // d = travel direction (toward -z)
                Vector2 q0 = c - d * TW, q1 = c + d * TW;
                a0[i] = b.Add(new Vector3(q0.x, y, q0.y), new Vector2(i * (r1 - r0) / RS / 6f, 0f));
                a1[i] = b.Add(new Vector3(q1.x, y, q1.y), new Vector2(i * (r1 - r0) / RS / 6f, 2f * TW / 6f));
            }

            for (int i = 0; i < RS; i++) b.Quad(b.Top, a0[i], a0[i + 1], a1[i + 1], a1[i], Vector3.up);
            var mesh = new Mesh { name = "DesertPyramidTrim", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(b.V); mesh.SetUVs(0, b.UV); mesh.SetTriangles(b.Top, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            string mp = Dir + "/DesertPyramidTrim.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
            var go = new GameObject("DesertPyramidTrim"); go.transform.SetParent(root, false); go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = TrimMaterial(); mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Material TrimMaterial()
        {
            string path = Dir + "/Pyramid_Trim.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", DesertSandstoneTextures.Blocks()); m.SetColor("_BaseColor", new Color(0.78f, 0.66f, 0.54f));
            m.SetTexture("_BumpMap", DesertSandstoneTextures.BlocksNormal()); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f);
            m.SetTextureScale("_BaseMap", new Vector2(6f / 6f, 1f)); m.SetTextureScale("_BumpMap", new Vector2(6f / 6f, 1f));
            m.SetFloat("_Smoothness", 0.04f); m.SetFloat("_Metallic", 0f); m.SetFloat("_SpecularHighlights", 0f); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A vertical wall along lap k's inner edge (u = k, th 0..2pi), from the outer-side surface up to the inner-side surface.</summary>
        private static void AddWall(Builder b, int k, float unused, System.Func<float, float, float, (float inner, float outer)> heights)
        {
            float Step = PyramidLayout.Step, TwoPi = PyramidLayout.TwoPi;
            int prevTop = -1, prevBot = -1; float arc = 0f; Vector3 prevP = Vector3.zero;
            for (int i = 0; i <= Slices; i++)
            {
                float th = TwoPi * i / Slices;
                float r = PyramidLayout.RTop + Step * (k + th / TwoPi);
                (float yTop, float yBot) = heights(th, r - 0.02f, r + 0.02f);
                Vector3 pt = P(r, th, yTop), pb = P(r, th, yBot);
                if (i > 0) arc += Vector2.Distance(new Vector2(pt.x, pt.z), new Vector2(prevP.x, prevP.z));
                prevP = pt;
                int t = b.Add(pt, new Vector2(arc / 11f, Mathf.Max(0.05f, (yTop - yBot) / PyramidLayout.TierH))), bo = b.Add(pb, new Vector2(arc / 11f, 0f));   // v = height / one riser, so courses keep their size on the short first-lap and ground-level risers   // one riser = one texture height (2:1 sandstone + glyph band)
                if (i > 0 && (yTop - yBot > 0.001f || prevTopY - prevBotY > 0.001f))
                {
                    Vector2 o = PyramidLayout.PointAt(r + 1f, Th(th)) - PyramidLayout.PointAt(r, Th(th));
                    b.Quad(b.Wall, prevBot, bo, t, prevTop, new Vector3(o.x, 0f, o.y));
                }

                prevTop = t; prevBot = bo; prevTopY = yTop; prevBotY = yBot;
            }
        }

        private static float prevTopY, prevBotY;

        /// <summary>Summit plateau: weathered sandstone flagstones with dirt in the joints and sand drift. The seamless 20 m tile is generated by Tools/blender/summit_textures.py and committed.</summary>
        private static Material PlateauMaterial()
        {
            string tp = Dir + "/Pyramid_Summit.png";
            AssetDatabase.ImportAsset(tp);
            var imp = AssetImporter.GetAtPath(tp) as TextureImporter;
            if (imp != null && (imp.wrapMode != TextureWrapMode.Repeat || imp.anisoLevel < 8)) { imp.wrapMode = TextureWrapMode.Repeat; imp.anisoLevel = 8; imp.SaveAndReimport(); }
            string path = Dir + "/Pyramid_Summit.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); m.SetColor("_BaseColor", new Color(0.9f, 0.88f, 0.85f));
            m.SetFloat("_Smoothness", 0.02f); m.SetFloat("_Metallic", 0f); m.SetFloat("_SpecularHighlights", 0f); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>PYRFIX: terrace tops are weathered sandstone block paving (world 1 m courses; UV = metres/8 and the 512 px block tile is 6 m, so scale 8/6) with a normal map and the weathering detail layer. The summit keeps its flagstones.</summary>
        private static Material TerraceMaterial()
        {
            string path = Dir + "/Pyramid_Terrace.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", DesertSandstoneTextures.Blocks()); m.SetColor("_BaseColor", new Color(0.84f, 0.78f, 0.7f));
            m.SetTexture("_BumpMap", DesertSandstoneTextures.BlocksNormal()); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f);
            m.SetTextureScale("_BaseMap", new Vector2(8f / 6f, 8f / 6f)); m.SetTextureScale("_BumpMap", new Vector2(8f / 6f, 8f / 6f));
            DesertSandstoneTextures.ApplyWeather(m, new Vector2(8f, 8f), new Vector2(90f, 70f), 0.55f);
            m.SetFloat("_Smoothness", 0.04f); m.SetFloat("_Metallic", 0f); m.SetFloat("_SpecularHighlights", 0f); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material WallMaterial()
        {
            string path = Dir + "/Pyramid_Wall.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", DesertSandstoneTextures.Wall());
            m.SetTexture("_BumpMap", DesertSandstoneTextures.WallNormal()); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f);
            m.SetColor("_BaseColor", new Color(0.88f, 0.83f, 0.77f));
            m.SetFloat("_Smoothness", 0.1f); m.SetFloat("_Metallic", 0f);
            m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureScale("_BumpMap", Vector2.one);
            DesertSandstoneTextures.ApplyWeather(m, new Vector2(11f, PyramidLayout.TierH), new Vector2(34f, 40f), 1f);   // wall UV: u = metres/11 along the lap, v = height / one riser: long vertical rain streaks
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Material(string name, string texture, Color tint, float tileM)
        {
            string path = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            string tex = "Assets/_Project/Art/Terrain/Textures/" + texture;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "_D.jpg"));
            m.SetColor("_BaseColor", tint);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "_N.jpg");
            if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.6f); }
            m.SetFloat("_Smoothness", 0.03f); m.SetFloat("_Metallic", 0f); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureScale("_BumpMap", Vector2.one);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
