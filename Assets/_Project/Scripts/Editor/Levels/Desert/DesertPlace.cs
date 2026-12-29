using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Shared placement helpers for the oasis and the camps (workstream B, 2026-12-13): ground height with the oasis basin carved in, prefab spawn with our own role materials
    /// (the oasis roles PalmLeaf/PalmTrunk/Water/MudBrick/... come from Tools/blender/props_oasis.py and are created here), ground snapping, optional static mesh collider.
    /// </summary>
    internal static class DesertPlace
    {
        private static readonly Dictionary<string, Color> Roles = new Dictionary<string, Color>
        {
            { "PalmLeaf", new Color(0.30f, 0.42f, 0.14f) }, { "PalmTrunk", new Color(0.47f, 0.36f, 0.25f) }, { "Date", new Color(0.40f, 0.20f, 0.10f) }, { "Reed", new Color(0.45f, 0.50f, 0.22f) },
            { "MudBrick", new Color(0.56f, 0.41f, 0.29f) }, { "Canvas", new Color(0.72f, 0.62f, 0.44f) }, { "CanvasDark", new Color(0.55f, 0.45f, 0.31f) }, { "Rug", new Color(0.50f, 0.17f, 0.12f) },
            { "Stripe", new Color(0.80f, 0.38f, 0.12f) }, { "Stone", new Color(0.47f, 0.38f, 0.29f) }, { "StoneDark", new Color(0.34f, 0.28f, 0.22f) }, { "Teal", new Color(0.16f, 0.38f, 0.34f) }, { "RustMetal", new Color(0.40f, 0.19f, 0.08f) },
        };
        internal const string WaterMatPath = OwnAssets.Root + "/Materials/OasisWater.mat";

        /// <summary>Terrain height with the oasis basin applied (identical to DesertHeight.Height elsewhere).</summary>
        internal static float Ground(float x, float z) => Mathf.Min(DesertOasis.CarvedHeight(x, z), DesertTerrain.Surface(x, z) + 0.02f);   // never above the baked terrain: props placed with this cannot float on steep deltas

        internal static Material RoleMat(string role)
        {
            if (role == "Water") return WaterMat();
            if (!Roles.TryGetValue(role, out Color c)) return OwnAssets.RoleMaterial(role);
            string path = OwnAssets.Root + "/Materials/" + role + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) { m.SetColor("_BaseColor", c); OwnAssets.ApplyRoleTexture(m, role, c); return m; }   // MATFIX: real textures, not flat colours
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = role };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.12f);
            OwnAssets.ApplyRoleTexture(m, role, c);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        internal static Material WaterMat()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(WaterMatPath);
            if (m != null) { m.SetColor("_BaseColor", new Color(0.05f, 0.27f, 0.31f)); return m; }
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "OasisWater" };
            m.SetColor("_BaseColor", new Color(0.05f, 0.27f, 0.31f)); m.SetFloat("_Smoothness", 0.93f); m.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(m, WaterMatPath);
            return m;
        }

        /// <summary>Instantiates an Own_* model (unpacked, colliders stripped, role materials applied).</summary>
        internal static GameObject Spawn(string name, Transform parent)
        {
            GameObject go = SpawnModel(name, parent);
            if (go == null || !name.StartsWith("Own_Desert_Palm") || name.EndsWith("_LOD1")) return go;
            // VEG: palms carry a second, ~6x cheaper model (Tools/blender/props_veg.py writes <name>_LOD1.fbx) behind a LODGroup (full model above ~10 % screen height, LOD1 to ~1 %, culled below)
            GameObject l1 = SpawnModel(name + "_LOD1", go.transform);
            if (l1 == null) return go;
            l1.name = "LOD1";
            var r1 = l1.GetComponentsInChildren<Renderer>(true);
            var r0 = new List<Renderer>();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(l1.transform)) r0.Add(r);
            var lg = go.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(0.10f, r0.ToArray()), new LOD(0.01f, r1) });
            lg.RecalculateBounds();
            return go;
        }

        private static GameObject SpawnModel(string name, Transform parent)
        {
            GameObject proto = OwnAssets.Load(name);
            if (proto == null) { Debug.LogWarning("[DesertPlace] missing model " + name); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(proto, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                if (name.StartsWith("Own_CanyonWall")) { Material wm = OwnAssets.CanyonWallMaterial(); for (int i = 0; i < mats.Length; i++) mats[i] = wm; r.sharedMaterials = mats; continue; }   // STRATA: world-Y strata shader in every slot
                if (name == "Own_Desert_RuinArch_01" || name == "Own_Desert_Pillar_01")   // COLFACE: the plaza ruins glowed cream against the light: warmer, darker, shaded sandstone
                {
                    for (int i = 0; i < mats.Length; i++) if (mats[i] != null) { string rn = mats[i].name.Split('.')[0]; if (rn == "Stone" || rn == "StoneDark") mats[i] = OwnAssets.StatueMaterial(rn, true); }
                    r.sharedMaterials = mats; continue;
                }
                if (name.StartsWith("Own_Desert_Colossus") && !name.Contains("Sand"))   // COLFACE: statue pieces use the AO-aware sandstone shader (roles Strata / Sandstone / Dark keep their palette)
                {
                    for (int i = 0; i < mats.Length; i++) if (mats[i] != null) { Material sm = OwnAssets.StatueMaterial(mats[i].name.Split('.')[0]); if (sm != null) mats[i] = sm; }
                    r.sharedMaterials = mats; continue;
                }
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null) { Material rm = RoleMat(mats[i].name.Split('.')[0]); if (rm != null) mats[i] = rm; }
                r.sharedMaterials = mats;
                if (name.Contains("Pool")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>
        /// Places a model on the ground at (x, z): origin = lowest of 5 footprint samples (so a slope never leaves a gap) minus <paramref name="sink"/>.
        /// <paramref name="footprint"/> is the half-extent sampled (m, before scale). Returns null when the model is missing.
        /// </summary>
        internal static GameObject Put(string name, Transform parent, float x, float z, float yawDeg, float scale = 1f, float footprint = 0.6f, float sink = 0f, bool collider = false, float tilt = 0f)
        {
            GameObject go = Spawn(name, parent);
            if (go == null) return null;
            float f = footprint * scale, y = Ground(x, z);
            y = Mathf.Min(y, Mathf.Min(Mathf.Min(Ground(x + f, z), Ground(x - f, z)), Mathf.Min(Ground(x, z + f), Ground(x, z - f))));
            go.transform.SetPositionAndRotation(new Vector3(x, y - sink * scale, z), Quaternion.Euler(tilt, yawDeg, 0f));
            go.transform.localScale = Vector3.one * scale;
            Settle(go, 0.9f, true);
            if (collider)
            {
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return go;
        }


        /// <summary>VEGIN: big pieces (facade, towers, spires, buttes) were grounded on 4 samples 0.3-8 m from the pivot, so the downhill side of a 25 m base hovered over the dune (aerial: floating shadows). Samples the ground on a ring around the real renderer bounds and sinks the piece until its lowest point is `extra` m under the lowest sample (capped at 6 m).</summary>
        internal static void Settle(GameObject go, float extra, bool bigOnly)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return;
            Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            if (bigOnly && Mathf.Max(b.size.x, b.size.z) < 9f && b.size.y < 14f) return;
            float lo = Ground(b.center.x, b.center.z), rad = Mathf.Min(0.9f * Mathf.Max(b.extents.x, b.extents.z), 40f);
            for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8f; lo = Mathf.Min(lo, Ground(b.center.x + Mathf.Cos(a) * rad * (i % 2 == 0 ? 1f : 0.55f), b.center.z + Mathf.Sin(a) * rad * (i % 2 == 0 ? 1f : 0.55f))); }
            float shift = Mathf.Clamp(b.min.y - lo + extra, 0f, 8f);
            if (shift > 0.01f) go.transform.position += Vector3.down * shift;
        }
        /// <summary>
        /// GATEFIX: settle a placed (tilted / rotated / scaled) piece on the ground. Samples the mesh vertices (stride so at most ~600) and measures the smallest clearance
        /// (vertex y - <see cref="Ground"/> under it); a piece that hovers is lowered until its lowest vertex touches, a piece that already penetrates is left alone. Returns the metres moved down.
        /// </summary>
        internal static float Settle(GameObject go, float maxDrop = 4f)
        {
            float best = float.MaxValue;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
            {
                Mesh m = mf.sharedMesh; if (m == null) continue;
                Vector3[] v = m.vertices; int step = Mathf.Max(1, v.Length / 600);
                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                for (int i = 0; i < v.Length; i += step)
                {
                    Vector3 w = l2w.MultiplyPoint3x4(v[i]);
                    best = Mathf.Min(best, w.y - Ground(w.x, w.z));
                }
            }

            if (best == float.MaxValue || best <= 0.03f) return 0f;
            float drop = Mathf.Min(best - 0.03f, maxDrop);
            go.transform.position += Vector3.down * drop;
            return drop;
        }

        internal static float YawToward(Vector2 from, Vector2 to) => Mathf.Atan2(to.x - from.x, to.y - from.y) * Mathf.Rad2Deg;

        /// <summary>Unit direction of travel at the track sample nearest to p (xz), plus that sample's position.</summary>
        internal static Vector2 TrackDir(Vector2 p, out Vector2 onTrack)
        {
            DesertLayout.NearestTrack(p, 80f, out _, out int i);
            i = Mathf.Max(i, 0);
            int a = Mathf.Max(i - 3, 0), b = Mathf.Min(i + 3, DesertLayout.Track.Length - 1);
            onTrack = DesertLayout.Track[i];
            return (DesertLayout.Track[b] - DesertLayout.Track[a]).normalized;
        }

        internal static bool OffRoad(Vector2 p, float margin) => !DesertLayout.NearestTrack(p, margin, out _, out _);
    }
}
