using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane SLAPART (2026-12-16): the dry-riverbed kicker and washed-out trench as a PLACED solid mesh. The heightmap cells (2.8 m) smear the 1.5 m ramp and its 2.4 m lip into a soft hump, so this adds
    /// a crisp earth berm (eased ramp, vertical lip wall down to the trench floor, tapered flanks, 1 m buried skirt, never below the terrain) with a MeshCollider, and the broken-plank lip model on top.
    /// Frame: t along the river (<see cref="DesertRegionD.RiverDir"/>), q across it = travel direction (<see cref="DesertRegionD.RiverQ"/>); the terrain's own kick spans q -9..-2, lip at -2.2.
    /// </summary>
    internal static class DesertRegionDKicker
    {
        private const float Toe = -9.5f, LipQ = -1.8f, Half = 10f, WallDepth = 2.8f, Step = 0.4f, ColStep = 0.5f;

        private static float Ss(float a) { a = Mathf.Clamp01(a); return a * a * (3f - 2f * a); }

        public static void Build(Transform parent)
        {
            DesertRegionD.Prepare();
            Vector2 c = DesertRegionD.JumpC, rv = DesertRegionD.RiverDir, qa = DesertRegionD.RiverQ;
            Vector2 P(float t, float q) => c + rv * t + qa * q;
            int nt = Mathf.RoundToInt(2f * Half / ColStep) + 1, nq = Mathf.RoundToInt((LipQ - Toe) / Step) + 1;
            var verts = new System.Collections.Generic.List<Vector3>(); var tris = new System.Collections.Generic.List<int>();
            var baseH = new float[nt];
            for (int i = 0; i < nt; i++) { Vector2 p = P(-Half + i * ColStep, Toe); baseH[i] = DesertHeight.Height(p.x, p.y); }
            float baseMid = baseH[nt / 2];
            // top surface grid (row-major q then t)
            for (int j = 0; j < nq; j++)
            {
                float q = Toe + j * Step;
                for (int i = 0; i < nt; i++)
                {
                    float t = -Half + i * ColStep, edge = 1f - Ss((Mathf.Abs(t) - 6.5f) / 3.5f);
                    Vector2 p = P(t, q);
                    float ramp = DesertRegionD.KickerH * Ss((q - Toe) / (LipQ - Toe)) * edge;
                    float lipKeep = Mathf.Clamp01((LipQ - q) / 1.2f) * Ss((Mathf.Abs(t) - 2.9f) / 1.2f);   // crisp lip and a smooth plank lane: no bumps there
                    float bump = (Mathf.PerlinNoise(p.x * 0.43f + 17f, p.y * 0.43f) - 0.5f) * 0.16f + (Mathf.PerlinNoise(p.x * 1.7f, p.y * 1.7f + 9f) - 0.5f) * 0.05f;
                    float h = Mathf.Max(baseH[i] + ramp + bump * lipKeep * edge, DesertHeight.Height(p.x, p.y) + 0.03f);
                    if (edge < 0.001f) h = DesertHeight.Height(p.x, p.y) - 0.35f;   // flank dissolves under the terrain
                    verts.Add(new Vector3(p.x, h, p.y));
                }
            }
            for (int j = 0; j < nq - 1; j++)
                for (int i = 0; i < nt - 1; i++)
                {
                    int a = j * nt + i, b = a + 1, d = a + nt, e = d + 1;
                    tris.AddRange(new[] { a, d, b, b, d, e });
                }
            // vertical lip wall down to the trench floor (+ skirt), from the top row
            int wallBase = verts.Count;
            for (int i = 0; i < nt; i++)
            {
                Vector3 top = verts[(nq - 1) * nt + i]; float t = -Half + i * ColStep, edge = 1f - Ss((Mathf.Abs(t) - 6.5f) / 3.5f);
                verts.Add(top);
                Vector2 p = new Vector2(top.x, top.z);
                float floorY = DesertHeight.Height(P(t, LipQ + 4f).x, P(t, LipQ + 4f).y) - 0.3f;   // the terrain's trench floor just beyond the wall
                verts.Add(new Vector3(top.x, Mathf.Min(top.y - 0.6f, Mathf.Lerp(top.y - 0.6f, floorY, edge)), top.z));
            }
            for (int i = 0; i < nt - 1; i++)
            {
                int a = wallBase + 2 * i, b = a + 2, d = a + 1, e = b + 1;
                tris.AddRange(new[] { a, b, d, b, e, d });
            }
            // skirt under both flanks and the toe so the berm never opens a gap against the slightly different terrain
            var m = new Mesh { name = "RiverKickerBerm", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            var uv = new Vector2[verts.Count]; for (int k = 0; k < uv.Length; k++) uv[k] = new Vector2(verts[k].x, verts[k].z) / 8f; m.uv = uv;

            var go = new GameObject("RiverKickerBerm"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = EarthMat();
            go.AddComponent<MeshCollider>().sharedMesh = m;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);

            BuildPlanksAndTrench(parent, P, baseMid, baseH, nt);

            // broken plank lip on top: lip edge of the model (Blender +Y = bbox centre + 0.397) sits 0.2 m past the wall, base sunk 0.26 m into the earth
            GameObject lip = DesertPlace.Spawn("Own_Desert_RiverKickerLip_01", parent);
            if (lip == null) return;
            float yaw = Mathf.Atan2(qa.x, qa.y) * Mathf.Rad2Deg + (Flip() ? 180f : 0f);
            Vector2 lp = P(0f, LipQ - 0.2f) - qa * 0.397f;
            float y = baseMid + DesertRegionD.KickerH - 0.26f;
            Vector2 mid = P(0f, LipQ - 0.9f); y = Mathf.Max(y, DesertHeight.Height(mid.x, mid.y) - 0.1f);
            lip.transform.SetPositionAndRotation(new Vector3(lp.x, y, lp.y), Quaternion.Euler(0f, yaw, 0f));
            foreach (Transform t in lip.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            Debug.Log("[Kicker] berm verts=" + verts.Count + " baseMid=" + baseMid.ToString("F2") + " lipY=" + y.ToString("F2") + " flip=" + Flip());
        }

        private static float RampH(float baseMid, float q) => baseMid + DesertRegionD.KickerH * Ss((q - Toe) / (LipQ - Toe));

        /// <summary>SLAPFIX: cross planks set flush into the ramp (a plank road up to the lip) and a dark washed-out trench floor beyond it, so both read from a driver's eye height.</summary>
        private static void BuildPlanksAndTrench(Transform parent, System.Func<float, float, Vector2> P, float baseMid, float[] baseH, int nt)
        {
            Material wood = SolidMat("RiverKickerPlank", new Color(0.30f, 0.19f, 0.11f), 0.12f), dark = DarkEarthMat();
            var root = new GameObject("KickerPlanks").transform; root.SetParent(parent, false);
            Vector2 qa = DesertRegionD.RiverQ, rv = DesertRegionD.RiverDir;
            float yaw = Mathf.Atan2(qa.x, qa.y) * Mathf.Rad2Deg;
            const float w = 0.46f, gap = 0.1f, halfT = 2.7f;
            for (float q0 = Toe + 1.2f; q0 + w < LipQ - 1.0f; q0 += w + gap)
            {
                float qm = q0 + 0.5f * w;
                float yA = RampH(baseMid, q0), yB = RampH(baseMid, q0 + w);
                float pitch = -Mathf.Atan2(yB - yA, w) * Mathf.Rad2Deg;
                Vector2 c = P(0f, qm);
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.name = "RampPlank";
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.transform.SetParent(root, false);
                b.transform.SetPositionAndRotation(new Vector3(c.x, 0.5f * (yA + yB) + 0.03f - 0.05f, c.y), Quaternion.Euler(pitch, yaw, 0f));
                b.transform.localScale = new Vector3(2f * halfT, 0.10f, w);
                b.GetComponent<MeshRenderer>().sharedMaterial = wood;
                GameObjectUtility.SetStaticEditorFlags(b, StaticEditorFlags.BatchingStatic);
            }

            // lip cues: a charcoal shadow band across the ramp's last metre and a hazard post at each lip corner (the trench itself hides behind the crest from low angles)
            {
                Material post = SolidMat("RiverKickerPost", new Color(0.72f, 0.16f, 0.10f), 0.1f), band = SolidMat("RiverKickerBand", new Color(0.07f, 0.045f, 0.035f), 0.02f);
                float yL = RampH(baseMid, LipQ - 0.9f);
                var bd = GameObject.CreatePrimitive(PrimitiveType.Cube); bd.name = "LipShadowBand"; Object.DestroyImmediate(bd.GetComponent<Collider>()); bd.transform.SetParent(root, false);
                Vector2 bc = P(0f, LipQ - 0.62f);
                bd.transform.SetPositionAndRotation(new Vector3(bc.x, yL - 0.01f, bc.y), Quaternion.Euler(-Mathf.Atan2(RampH(baseMid, LipQ) - RampH(baseMid, LipQ - 1.2f), 1.2f) * Mathf.Rad2Deg, yaw, 0f));
                bd.transform.localScale = new Vector3(2f * halfT + 1.2f, 0.04f, 0.5f); bd.GetComponent<MeshRenderer>().sharedMaterial = band;
                foreach (float st in new[] { -1f, 1f })
                {
                    Vector2 pp = P(st * (halfT + 0.9f), LipQ - 1.2f);
                    var pl = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pl.name = "LipPost"; Object.DestroyImmediate(pl.GetComponent<Collider>()); pl.transform.SetParent(root, false);
                    pl.transform.position = new Vector3(pp.x, RampH(baseMid, LipQ - 1.2f) + 1.0f, pp.y); pl.transform.localScale = new Vector3(0.22f, 1.0f, 0.22f);
                    pl.GetComponent<MeshRenderer>().sharedMaterial = post;
                    var fl = GameObject.CreatePrimitive(PrimitiveType.Cube); fl.name = "LipFlag"; Object.DestroyImmediate(fl.GetComponent<Collider>()); fl.transform.SetParent(root, false);
                    fl.transform.SetPositionAndRotation(new Vector3(pp.x, RampH(baseMid, LipQ - 1.2f) + 1.75f, pp.y), Quaternion.Euler(0f, yaw, 0f));
                    fl.transform.localScale = new Vector3(0.7f, 0.4f, 0.04f); fl.GetComponent<MeshRenderer>().sharedMaterial = post;
                }
            }

            // dark trench floor: a grid hugging the terrain just beyond the lip wall
            var verts = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var tris = new System.Collections.Generic.List<int>();
            float q1 = 10.5f; int ti = Mathf.RoundToInt(2f * 11f / 0.8f) + 1, qi = Mathf.RoundToInt((q1 - (LipQ + 0.3f)) / 0.8f) + 1;
            for (int j = 0; j < qi; j++)
                for (int i = 0; i < ti; i++)
                {
                    float t = -11f + i * 0.8f, q = LipQ + 0.3f + j * 0.8f; Vector2 p = P(t, q);
                    float edge = (1f - Ss((Mathf.Abs(t) - 7f) / 4f)) * (1f - Ss((q - 6f) / (q1 - 6f)));
                    verts.Add(new Vector3(p.x, DesertHeight.Height(p.x, p.y) + 0.04f - (1f - edge) * 0.6f, p.y)); uv.Add(new Vector2(p.x, p.y) / 6f);
                }
            for (int j = 0; j < qi - 1; j++) for (int i = 0; i < ti - 1; i++) { int a = j * ti + i, bb = a + 1, d = a + ti, e = d + 1; tris.AddRange(new[] { a, d, bb, bb, d, e }); }
            var m = new Mesh { name = "RiverTrenchFloor" }; m.SetVertices(verts); m.SetUVs(0, uv); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            var go = new GameObject("RiverTrenchFloor"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = dark;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static Material SolidMat(string name, Color c, float smooth)
        {
            string path = "Assets/_Project/Art/Own/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); EditorUtility.SetDirty(m);
            return m;
        }

        private static Material DarkEarthMat()
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Art/Terrain/Layers/Desert_SandBase.terrainlayer");
            Material m = SolidMat("RiverTrenchDark", new Color(0.30f, 0.19f, 0.14f), 0.03f);
            if (layer != null) m.SetTexture("_BaseMap", layer.diffuseTexture);
            return m;
        }

        /// <summary>Earth for the berm: the terrain's own red-sand layer textures on a URP Lit material, so the placed mesh matches the ground it grows out of.</summary>
        private static Material EarthMat()
        {
            const string path = "Assets/_Project/Art/Own/Materials/RiverKickerEarth.mat";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Art/Terrain/Layers/Desert_SandBase.terrainlayer");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "RiverKickerEarth" }; AssetDatabase.CreateAsset(m, path); }
            if (layer != null) { m.SetTexture("_BaseMap", layer.diffuseTexture); if (layer.normalMapTexture != null) { m.SetTexture("_BumpMap", layer.normalMapTexture); m.EnableKeyword("_NORMALMAP"); } }
            m.SetColor("_BaseColor", new Color(0.66f, 0.43f, 0.31f)); m.SetFloat("_Smoothness", 0.03f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static bool _flipKnown, _flip;
        /// <summary>The FBX maps Blender +Y onto Unity -Z or +Z; find out once from the kicker model (it climbs along Blender +Y).</summary>
        private static bool Flip()
        {
            if (_flipKnown) return _flip;
            GameObject g = DesertPlace.Spawn("Own_Desert_Slap_Kicker_01", null);
            float hiLow = float.MinValue, hiHigh = float.MinValue, zc = 0f; int n = 0;
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>()) foreach (Vector3 v in mf.sharedMesh.vertices) { zc += mf.transform.TransformPoint(v).z; n++; }
            zc /= Mathf.Max(n, 1);
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    Vector3 w = mf.transform.TransformPoint(v);
                    if (w.z < zc - 2f) hiLow = Mathf.Max(hiLow, w.y); else if (w.z > zc + 2f) hiHigh = Mathf.Max(hiHigh, w.y);
                }

            Object.DestroyImmediate(g); _flip = hiLow > hiHigh; _flipKnown = true; return _flip;
        }
    }
}
