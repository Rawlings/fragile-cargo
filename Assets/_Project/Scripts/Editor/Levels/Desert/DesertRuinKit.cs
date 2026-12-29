using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Registry of the sandstone pyramid ruin kit (Tools/blender/props_pyramid.py -> Art/Own/Pyramid). Other lanes call <c>DesertRuinKit.Make("Obelisk")</c> etc.
    /// Returns a fresh visual instance (role materials applied, pivot on the base centre, no colliders) or, with <c>solid</c>, a convex MeshCollider on the mesh
    /// (parapets are physics-ready: clean convex hulls; ParapetVariant(i) gives the 3 damage states 0 intact, 1 chipped, 2 broken).
    /// Names: Obelisk, ObeliskSmall, Jackal, Colossus, Gate, Parapet, Parapet1, Parapet2, Pillar, PillarBroken, Brazier, Banner, Stairs, WallBlock.
    /// Sizes (m, W x D x H, front faces -Y): Obelisk 3.5x3.5x14, ObeliskSmall 1.9x1.9x6.5, Jackal 2.6x4.2x4.6, Colossus 7.5x8.5x13 (symmetric; mirror not needed),
    /// Gate 23x5x18 (14 m clear opening along X, passage along Y), Parapet 3(X) x 1.2(Y) x 1.5(Z), Pillar 2x2x7, Brazier 1.4x1.4x2.2, Banner 1.7x0.9x6.7, Stairs 5.6x5x2.8 (rises toward +Y), WallBlock 6x1x3.2 (tile along X).
    /// </summary>
    internal static class DesertRuinKit
    {
        private static readonly Dictionary<string, string> Models = new Dictionary<string, string>
        {
            { "Obelisk", "Own_Pyramid_Obelisk_01" }, { "ObeliskSmall", "Own_Pyramid_Obelisk_02" }, { "Jackal", "Own_Pyramid_JackalHead_01" },
            { "Colossus", "Own_Pyramid_Colossus_01" }, { "Gate", "Own_Pyramid_Gate_01" }, { "Parapet", "Own_Pyramid_Parapet_01" },
            { "Parapet1", "Own_Pyramid_Parapet_02" }, { "Parapet2", "Own_Pyramid_Parapet_03" }, { "Pillar", "Own_Pyramid_Pillar_01" },
            { "PillarBroken", "Own_Pyramid_Pillar_02" }, { "Brazier", "Own_Pyramid_Brazier_01" }, { "Banner", "Own_Pyramid_Banner_01" },
            { "Stairs", "Own_Pyramid_Stairs_01" }, { "WallBlock", "Own_Pyramid_WallBlock_01" },
            { "Rubble", "Own_Pyramid_Rubble_01" }, { "Rubble1", "Own_Pyramid_Rubble_02" }, { "Rubble2", "Own_Pyramid_Rubble_03" },
            { "SummitObelisk", "Own_Pyramid_SummitObelisk_01" }, { "SummitObelisk2", "Own_Pyramid_SummitObelisk_02" }, { "SummitDisc", "Own_Pyramid_SummitDisc_01" }, { "SummitHead", "Own_Pyramid_SummitHead_01" },
            { "SummitTomb", "Own_Pyramid_SummitTomb_01" }, { "SummitFrieze", "Own_Pyramid_SummitFrieze_01" }, { "SummitPots", "Own_Pyramid_SummitPots_01" }, { "SummitPots2", "Own_Pyramid_SummitPots_02" },
            { "SummitDrift", "Own_Pyramid_SummitDrift_01" }, { "SummitDrift2", "Own_Pyramid_SummitDrift_02" },
            { "Capstone", "Own_Pyramid_Capstone_01" }, { "Sphinx", "Own_Pyramid_Sphinx_01" }, { "Bastion", "Own_Pyramid_Bastion_01" },
        };

        /// <summary>Hero pieces (Tools/blender/props_hero.py) carry real UVs (world metres / 6) and smooth/flat shading from Blender: they skip the box re-projection (which would flatten the sculpted sphinx/colossus faces) and only scale the UVs to the instance scale.</summary>
        private static readonly HashSet<string> Organic = new HashSet<string> { "Sphinx", "Colossus", "Gate", "Obelisk", "ObeliskSmall", "Rubble", "Rubble1", "Rubble2", "SummitObelisk", "SummitObelisk2", "SummitDisc", "SummitHead", "SummitTomb", "SummitFrieze", "SummitPots", "SummitPots2", "SummitDrift", "SummitDrift2" };

        internal static IEnumerable<string> Names => Models.Keys;

        /// <summary><paramref name="uvScale"/> = the world scale the caller will give the instance, so stone courses keep their real size (1 m) whatever the piece is scaled to.</summary>
        internal static GameObject Make(string name, bool solid = false, float uvScale = 1f)
        {
            if (!Models.TryGetValue(name, out string model)) { Debug.LogError("DesertRuinKit: unknown piece " + name); return null; }
            GameObject src = OwnAssets.Load(model);
            if (src == null) { Debug.LogError("DesertRuinKit: model missing " + model + " (run Tools/blender/props_pyramid.py)"); return null; }
            var go = (GameObject)Object.Instantiate(src);
            go.name = "Ruin_" + name;
            OwnAssets.ApplyRoleMaterials(go);
            TextureSandstone(go, uvScale, Organic.Contains(name), Carved.Contains(name));
            if (solid)
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = name.StartsWith("Parapet");   // parapets double as breakable rigidbody pieces
                }
            return go;
        }

        private static readonly Dictionary<(Mesh, int), Mesh> Projected = new Dictionary<(Mesh, int), Mesh>();
        private static Material _sand, _strata, _sandCarved, _strataCarved;
        private static readonly HashSet<string> Carved = new HashSet<string> { "Sphinx", "Colossus", "Obelisk", "ObeliskSmall", "SummitObelisk", "SummitObelisk2", "SummitDisc", "SummitHead" };   // monolithic statues/obelisks: grain texture, no masonry courses

        /// <summary>Gives the plain Sandstone/Strata role materials a block-course texture; the models carry no UVs, so a world-ish box projection (4 m per tile) is generated once per mesh.</summary>
        private static void TextureSandstone(GameObject go, float uvScale, bool keepUv, bool carved)
        {
            if (carved && _sandCarved == null) { _sandCarved = CarvedRole("Sandstone", new Color(1.0f, 0.93f, 0.84f)); _strataCarved = CarvedRole("Strata", new Color(0.82f, 0.70f, 0.58f)); }
            if (_sand == null) _sand = TexturedRole("Sandstone", new Color(0.90f, 0.85f, 0.80f));
            if (_strata == null) _strata = TexturedRole("Strata", new Color(0.74f, 0.66f, 0.58f));
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                Renderer r = mf.GetComponent<Renderer>();
                if (r == null || mf.sharedMesh == null) continue;
                Material[] mats = r.sharedMaterials; bool any = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (mats[i].name == "Sandstone") { mats[i] = carved ? _sandCarved : _sand; any = true; }
                    else if (mats[i].name == "Strata") { mats[i] = carved ? _strataCarved : _strata; any = true; }
                }

                if (!any) continue;
                r.sharedMaterials = mats;
                Mesh src = mf.sharedMesh;
                var key = (src, Mathf.RoundToInt(uvScale * 100f));
                if (!Projected.TryGetValue(key, out Mesh m) || m == null) { m = keepUv ? ScaleUv(src, uvScale) : BoxProject(src, mats, uvScale); Projected[key] = m; }
                mf.sharedMesh = m;
            }
        }

        private static Material CarvedRole(string role, Color tint)
        {
            string path = "Assets/_Project/Art/Desert/Ruin_" + role + "Carved.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", DesertHeroTextures.Albedo());
            m.SetTexture("_BumpMap", DesertHeroTextures.Normal()); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.4f);
            m.SetColor("_BaseColor", tint); m.SetFloat("_Smoothness", 0.1f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material TexturedRole(string role, Color tint)
        {
            string path = "Assets/_Project/Art/Desert/Ruin_" + role + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.name = role + "Tex";
            m.SetTexture("_BaseMap", DesertSandstoneTextures.Blocks());
            m.SetTexture("_BumpMap", DesertSandstoneTextures.BlocksNormal()); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", 0.08f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Per-FACE box projection (the old per-vertex one picked the axis from smoothed vertex normals and swapped u/v on side faces, which made the streaky 'wood grain'): sandstone/strata
        /// sub-meshes are unwelded, get flat face normals and world-metre UVs (u along the wall, v = height, so courses stay horizontal; tops use x,z); other roles keep their vertices.
        /// </summary>
        private static Mesh BoxProject(Mesh src, Material[] mats, float uvScale)
        {
            const float tile = 6f;   // metres per texture tile (6 courses of 1 m)
            var vs = new List<Vector3>(src.vertices); var ns = new List<Vector3>(src.normals); var uv = new List<Vector2>(src.vertexCount);
            Vector2[] old = src.uv; for (int i = 0; i < vs.Count; i++) uv.Add(old != null && i < old.Length ? old[i] : Vector2.zero);
            var m = new Mesh { name = src.name + "_uv", indexFormat = vs.Count > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            var subs = new List<List<int>>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] tr = src.GetTriangles(s); var list = new List<int>();
                bool stone = s < mats.Length && mats[s] != null && (mats[s].name == "SandstoneTex" || mats[s].name == "StrataTex");
                for (int t = 0; t < tr.Length; t += 3)
                {
                    if (!stone) { list.Add(tr[t]); list.Add(tr[t + 1]); list.Add(tr[t + 2]); continue; }
                    Vector3 a = src.vertices[tr[t]], b = src.vertices[tr[t + 1]], c = src.vertices[tr[t + 2]];
                    Vector3 n = Vector3.Cross(b - a, c - a).normalized, an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                    foreach (Vector3 p in new[] { a, b, c })
                    {
                        Vector2 q = an.y >= an.x && an.y >= an.z ? new Vector2(p.x, p.z) : an.x >= an.z ? new Vector2(p.z * Mathf.Sign(n.x) * -1f, p.y) : new Vector2(p.x * Mathf.Sign(n.z), p.y);
                        list.Add(vs.Count); vs.Add(p); ns.Add(n); uv.Add(q * uvScale / tile);
                    }
                }

                subs.Add(list);
            }

            m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, uv);
            m.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Copy of a hero mesh with UVs scaled by the instance scale (stone courses keep their real size); normals and tangents from the FBX are kept.</summary>
        private static Mesh ScaleUv(Mesh src, float uvScale)
        {
            Mesh m = Object.Instantiate(src); m.name = src.name + "_uv";
            var uv = new List<Vector2>(); src.GetUVs(0, uv);
            for (int i = 0; i < uv.Count; i++) uv[i] *= uvScale;
            m.SetUVs(0, uv); m.RecalculateTangents();
            return m;
        }

        /// <summary>Damage state 0..2 of the parapet block (clamped).</summary>
        internal static GameObject ParapetVariant(int i, bool solid = true) => Make(i <= 0 ? "Parapet" : i == 1 ? "Parapet1" : "Parapet2", solid);
    }
}
