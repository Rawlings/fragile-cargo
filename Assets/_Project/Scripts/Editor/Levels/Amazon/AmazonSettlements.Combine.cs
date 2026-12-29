using FragileCargo.Game.Art;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Perf pass 3: merges the purely visual, static, single-material renderers of each settlement into one mesh per (camp, material, shadow mode,
    /// layer, 40 m cell). Colliders, scripted/moving objects (CampSway), transparent materials, lights, particles and anything with extra components
    /// are left alone. When the source object also carries a collider or children only its MeshFilter/MeshRenderer are removed.
    /// </summary>
    public static partial class AmazonSettlements
    {
        private const float CombineCell = 40f;

        private static void CombineVisuals()
        {
            if (System.Environment.GetEnvironmentVariable("CAMP_NOCOMBINE") == "1") return;
            int before = 0, merged = 0, made = 0;
            var groups = new Dictionary<string, List<MeshRenderer>>();
            var owner = new Dictionary<string, Transform>();
            foreach (Transform camp in _root)
            {
                string cn = camp.name;
                if (cn == "TrackRibbon" || cn == "Pad" || cn == "Challenges" || cn == "Decor") continue;
                foreach (var mr in camp.GetComponentsInChildren<MeshRenderer>(false))
                {
                    before++;
                    if (!Eligible(mr)) continue;
                    var m = mr.sharedMaterial;
                    Vector3 p = mr.bounds.center;
                    string key = cn + "|" + m.GetInstanceID() + "|" + (int)mr.shadowCastingMode + "|" + (mr.receiveShadows ? 1 : 0) + "|" + mr.gameObject.layer + "|" + Mathf.FloorToInt(p.x / CombineCell) + "_" + Mathf.FloorToInt(p.z / CombineCell);
                    if (!groups.TryGetValue(key, out var l)) { groups[key] = l = new List<MeshRenderer>(); owner[key] = camp; }
                    l.Add(mr);
                }
            }
            foreach (var kv in groups)
            {
                var list = kv.Value;
                if (list.Count < 2) continue;
                var first = list[0];
                var ci = new CombineInstance[list.Count];
                var host = new GameObject("Combined_" + first.sharedMaterial.name);
                host.transform.SetParent(owner[kv.Key], false);
                host.layer = first.gameObject.layer;
                Matrix4x4 toHost = host.transform.worldToLocalMatrix;
                for (int i = 0; i < list.Count; i++)
                {
                    var mf = list[i].GetComponent<MeshFilter>();
                    ci[i] = new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = 0, transform = toHost * list[i].transform.localToWorldMatrix };
                }
                var mesh = new Mesh { name = host.name + "_" + made, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(ci, true, true);
                mesh.RecalculateBounds();
                host.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = host.AddComponent<MeshRenderer>();
                r.sharedMaterial = first.sharedMaterial; r.shadowCastingMode = first.shadowCastingMode; r.receiveShadows = first.receiveShadows;
                made++;
                foreach (var src in list)
                {
                    merged++;
                    var go = src.gameObject;
                    bool keep = go.GetComponent<Collider>() != null || go.transform.childCount > 0;
                    if (keep) { Object.DestroyImmediate(src); Object.DestroyImmediate(go.GetComponent<MeshFilter>()); }
                    else Object.DestroyImmediate(go);
                }
            }
            Debug.Log("[COMBINE] settlement renderers " + before + " -> merged " + merged + " into " + made + " combined meshes");
        }


        private static bool Eligible(MeshRenderer mr)
        {
            if (mr == null || !mr.enabled) return false;
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.sharedMesh.subMeshCount != 1) return false;
            if (mr.transform.parent != null && mr.transform.parent.name == "GateTop") return false; // merged with the posts, ColliderFill would box the whole gateway shut
            var mats = mr.sharedMaterials;
            if (mats.Length != 1 || mats[0] == null || mats[0].renderQueue >= 2450) return false;
            if (mats[0].IsKeywordEnabled("_EMISSION") || mr.GetComponentInParent<CampSway>() != null) return false;
            foreach (var c in mr.GetComponents<Component>())
                if (!(c is Transform || c is MeshFilter || c is MeshRenderer || c is Collider)) return false;
            // anything under an animated / scripted parent stays as it is
            for (var t = mr.transform.parent; t != null && t != _root; t = t.parent)
                foreach (var c in t.GetComponents<Component>())
                    if (!(c is Transform || c is MeshFilter || c is MeshRenderer || c is Collider)) return false;
            return true;
        }
    }
}
