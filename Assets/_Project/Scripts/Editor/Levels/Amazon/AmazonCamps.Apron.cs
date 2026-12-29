using System.Collections.Generic;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Base-camp staging yard (apron pass): a parked-vehicle bay under a tarp canopy with tyre stops, a loading platform with ramp, pallets and stacked cargo along the
    /// edges, fire barrels, and grass/ferns/pebbles on the pad rim. Own Blender props (Tools/blender/props_basecamp.py -> Art/Own/BaseCamp), visual only, all under the
    /// "DecorCampProps" root (no colliders; merged per material by CombineVisuals). Everything sits at |lat| >= 8 or past the exit lane so the spawn, the rig and the driving line
    /// stay clear.
    /// </summary>
    public static partial class AmazonSettlements
    {
        private static void ApronYard(Frame f)
        {
            ApronReadable();
            float tr = YawOf(f.T);
            Transform y = new GameObject("ApronYard").transform;
            y.SetParent(_props, false);
            int made = 0, asked = 0;
            GameObject A(string id, float lat, float fwd, float yaw, float dy = 0f, float scale = 1f)
            {
                asked++;
                GameObject o = Prop(y, "Own_Prop_" + id, P(f, lat, fwd, dy), yaw, scale);
                if (o != null) made++; else Debug.LogWarning("[APRON] missing prop " + id);
                return o;
            }

            // ---- parked-vehicle bay (right rear): canopy, wheel stop at the nose end, tyre stacks at the corners, a lamp post, tarp bundle
            A("BayCanopy_01", 17.5f, -19f, tr + 3f);
            A("WheelStop_01", 21.6f, -19f, tr - 90f);
            A("WheelStop_01", 13.3f, -19f, tr - 90f); // not TyreStops: its half-sunk upright tyres read as three black balls under the tarp
            A("TyreStack_01", 14.2f, -22.8f, 20f);
            A("TyreStack_01", 15.0f, -23.4f, 70f);
            A("TyreStack_01", 21.8f, -23f, 0f);
            A("DockLamp_01", 13.4f, -15.4f, tr + 90f);
            A("TarpFold_01", 20.5f, -15.2f, tr + 25f);
            A("PalletLoad_01", 12.8f, -24.5f, tr + 12f);

            // ---- supply shelter (left rear, between the tents and the rim): a second smaller canopy over a cargo stack and pallet loads
            A("BayCanopy_01", -12.5f, -23f, tr + 90f + 4f, 0f, 0.8f);
            A("CargoStack_01", -12.2f, -23f, tr + 90f + 2f);
            A("PalletLoad_01", -10.4f, -20.2f, tr + 20f);
            A("PalletLoad_01", -14.5f, -25.6f, tr - 18f);
            A("TarpFold_01", -9.2f, -24.5f, tr - 30f);

            // ---- exit lane funnel (ahead, inside the gate): tyre stacks and wheel stops edge the lane, the lane itself (|lat| < 7.5) stays open
            A("TyreStack_01", 8.4f, 22.6f, 10f);
            A("TyreStack_01", 9.1f, 23.2f, 60f);
            A("TyreStack_01", -8.6f, 23.0f, 35f);
            A("WheelStop_01", 8.3f, 16.5f, tr - 90f + 3f);
            A("WheelStop_01", -8.3f, 17.5f, tr - 90f - 3f);
            A("Pallet_01", 10.4f, 21f, tr + 5f);

            // ---- loading platform with ramp (right, ahead of the rig): pallet loads on the deck, cargo stack and spare pallets beside it, a fire barrel at the ramp foot
            A("LoadingRamp_01", 17.6f, 9f, FaceTrack(f, 17.6f));
            A("PalletLoad_01", 19.6f, 9.6f, tr + 5f, 0.85f);
            A("PalletLoad_01", 19.4f, 8.1f, tr - 8f, 0.85f);
            A("CargoStack_01", 21.2f, 1.2f, tr - 90f + 4f);
            A("Pallet_01", 21.4f, 4.6f, tr + 10f);
            A("Pallet_01", 21.1f, 14.5f, tr - 14f);
            A("PalletLoad_01", 20.2f, 15.8f, tr + 100f);
            A("FireBarrel_01", 13.4f, 5.2f, 0f);
            FireLight(y, P(f, 13.4f, 5.2f, 1.5f));
            A("YardBoard_01", 9.2f, 19.2f, tr + 180f);

            // ---- left side: pallets and stacked cargo along the dirt edge (clear of the |lat| < 10 lane), tyres, tarp, a fire barrel at the trailhead board
            A("CargoStack_01", -12.4f, 12.5f, tr + 90f - 6f);
            A("PalletLoad_01", -12.0f, 8.6f, tr - 10f);
            A("PalletLoad_01", -12.6f, 16.6f, tr + 20f);
            A("Pallet_01", -13.2f, 20.2f, tr + 6f);
            A("Pallet_01", -14.0f, 21.1f, tr + 52f);
            A("PalletLoad_01", -17.6f, 10.2f, tr + 5f);
            A("TarpFold_01", -14.8f, 14.8f, tr + 70f);
            A("TyreStack_01", -11.0f, 23.2f, 40f);
            A("TyreStack_01", -11.8f, 23.9f, 0f);
            A("FireBarrel_01", -9.4f, 5.6f, 0f);
            FireLight(y, P(f, -9.4f, 5.6f, 1.5f));
            A("DockLamp_01", -10.6f, 11.0f, tr - 90f);

            // ---- right of the lane before the ramp: more loads waiting to go on the platform
            A("PalletLoad_01", 11.6f, 12.4f, tr + 8f);
            A("PalletLoad_01", 11.9f, 14.0f, tr - 6f);
            A("CargoStack_01", 12.6f, 18.4f, tr - 90f + 3f);

            // ---- rear rim: pallet loads and cargo stacks behind the rig, clear of the lane
            A("CargoStack_01", -9.5f, -26.5f, tr + 8f);
            A("PalletLoad_01", -3.6f, -27.4f, tr - 12f);
            A("PalletLoad_01", 5.5f, -27.6f, tr + 15f);
            A("CargoStack_01", 9.5f, -26.6f, tr - 6f);
            A("Pallet_01", -6.2f, -25.2f, tr + 33f);

            PadRimCover(f);
            Debug.Log("[APRON] yard props " + made + "/" + asked);
            MergeApron(y, _props.Find("ApronRimCover"));
        }

        private static void FireLight(Transform parent, Vector3 pos)
        {
            var go = new GameObject("ApronFireLight");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, G(pos.x, pos.z) + pos.y, pos.z);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.26f); l.range = 9f; l.intensity = 1.6f; l.shadows = LightShadows.None;
            var flick = go.AddComponent<FireFlicker>();
            var so = new SerializedObject(flick);
            so.FindProperty("_light").objectReferenceValue = l;
            so.FindProperty("_baseIntensity").floatValue = 1.6f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The ground-cover pass skips the pad, leaving a bare ring: scatter ferns, shrubs and pebbles on the pad EDGE only (r 24-28.5 m), never on the road corridor.</summary>
        private static void PadRimCover(Frame f)
        {
            Vector2 c = XZ(f, 0f, -4f);
            var rnd = new System.Random(20261214);
            float Rn(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            string[] kinds = { "Own_Env_Fern_Broad_01", "Own_Env_Fern_Broad_02", "Own_Env_Shrub_Low_01", "Own_Env_Fern_Broad_01", "Own_Env_Pebbles_01", "Own_Env_Reeds_01" };
            Transform g = new GameObject("ApronRimCover").transform;
            g.SetParent(_props, false);
            int placed = 0;
            for (int i = 0; i < 260 && placed < 140; i++)
            {
                float a = Rn(0f, Mathf.PI * 2f), r = Rn(22.5f, 29f);
                float x = c.x + Mathf.Cos(a) * r, z = c.y + Mathf.Sin(a) * r;
                if (TrackPath.DistanceTo(x, z) < 6.5f) continue;          // the road and its exit lane stay open
                if (Mathf.Abs(x - FragileCargo.Core.Level.RiverRide.LandX) < FragileCargo.Core.Level.RiverRide.PierHalfWidth + 1f && z > FragileCargo.Core.Level.RiverRide.EdgeZ - 25f && z < FragileCargo.Core.Level.RiverRide.PierNoseZ + 1f) continue;   // no plants through the pier boards
                float sc = Rn(0.8f, 1.5f);
                string k = kinds[rnd.Next(kinds.Length)];
                if (k.Contains("Pebbles")) sc *= 1.6f;
                if (Prop(g, k, new Vector3(x, 0f, z), Rn(0f, 360f), sc) != null) placed++;
            }
            Debug.Log("[APRON] rim cover placed: " + placed);
        }

        private static readonly string[] ApronModelRoots = { "Own_Prop_BayCanopy_01", "Own_Prop_CargoStack_01", "Own_Prop_FireBarrel_01", "Own_Prop_LoadingRamp_01", "Own_Prop_PalletLoad_01", "Own_Prop_Pallet_01",
            "Own_Prop_TarpFold_01", "Own_Prop_TyreStack_01", "Own_Prop_TyreStops_01", "Own_Prop_WheelStop_01", "Own_Prop_YardBoard_01", "Own_Prop_DockLamp_01",
            "Own_Env_Fern_Broad_01", "Own_Env_Fern_Broad_02", "Own_Env_Shrub_Low_01", "Own_Env_Pebbles_01", "Own_Env_Reeds_01" };

        /// <summary>Makes the apron models readable (so their meshes can be merged). Only touches the importer when the flag is off.</summary>
        private static void ApronReadable()
        {
            bool changed = false;
            foreach (string n in ApronModelRoots)
            {
                string path = OwnAssets.PathFor(n);
                if (path == null) continue;
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null || mi.isReadable) continue;
                mi.isReadable = true;
                mi.SaveAndReimport();
                changed = true;
            }
            if (changed) OwnAssets.Refresh();
        }

        /// <summary>Merges every MeshRenderer under the given roots into one mesh per material (the yard adds ~10 draws instead of ~250). Lights stay.</summary>
        private static void MergeApron(params Transform[] roots)
        {
            if (System.Environment.GetEnvironmentVariable("CAMP_NOCOMBINE") == "1") return;
            var byMat = new Dictionary<Material, List<CombineInstance>>();
            var shadow = new Dictionary<Material, UnityEngine.Rendering.ShadowCastingMode>();
            var kill = new List<GameObject>();
            int before = 0;
            Matrix4x4 toRoot = roots[0].worldToLocalMatrix;
            foreach (Transform root in roots)
            {
                if (root == null) continue;
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(false))
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    Mesh m = mf.sharedMesh;
                    Material[] mats = mr.sharedMaterials;
                    before += mats.Length;
                    for (int s = 0; s < mats.Length && s < m.subMeshCount; s++)
                    {
                        if (mats[s] == null || mats[s].renderQueue >= 2450) continue;
                        if (!byMat.TryGetValue(mats[s], out var l)) { byMat[mats[s]] = l = new List<CombineInstance>(); shadow[mats[s]] = mr.shadowCastingMode; }
                        l.Add(new CombineInstance { mesh = m, subMeshIndex = s, transform = toRoot * mr.transform.localToWorldMatrix });
                    }
                    kill.Add(mr.gameObject);
                }
            }
            foreach (var kv in byMat)
            {
                var mesh = new Mesh { name = "ApronCombined_" + kv.Key.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                var host = new GameObject("ApronCombined_" + kv.Key.name);
                host.transform.SetParent(roots[0], false);
                host.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = host.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key; r.shadowCastingMode = shadow[kv.Key];
            }
            foreach (var go in kill) if (go != null) Object.DestroyImmediate(go);
            Debug.Log("[APRON] merged " + before + " material draws into " + byMat.Count);
        }
    }
}
