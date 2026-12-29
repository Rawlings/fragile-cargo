using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Swaps the bus's procedural meshes for the Blender-polished versions (Resources/BusEnhanced.obj, made by Tools/blender/enhance_bus.py from the real
    /// runtime shape: smooth-by-angle shading, bevelled bodywork, rust patches dropped). Matching is by mesh name ("CarArt 7" = object CarArt_7) and each
    /// replacement is checked against the original's bounds, so after any edit to CarModels.Minibus the stale entries are skipped and the code-built mesh stays.
    /// Only meshes sitting at the art root with an identity transform are touched (the steering wheel and other moving parts are left alone). Visual only.
    /// </summary>
    internal static class BusEnhancedMeshes
    {
        private const string ResourceName = "BusEnhanced";
        private static Dictionary<string, Mesh> _cache;
        private static bool _logged;
        /// <summary>"CarArt_7_CarArt_7" (object + group) or "CarArt_7" -> "CarArt 7".</summary>
        private static string KeyOf(string n) { int i = n.IndexOf("_CarArt", 1); if (i > 0) n = n.Substring(0, i); return n.Replace('_', ' '); }
        private static string FirstKey(Dictionary<string, Mesh> d) { foreach (var k in d.Keys) return k; return ""; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _cache = null; _logged = false; }

        private static Dictionary<string, Mesh> Load()
        {
            if (_cache != null) return _cache;
            _cache = new Dictionary<string, Mesh>();
            if (System.Environment.GetEnvironmentVariable("FC_NO_ENHANCED") == "1") return _cache;   // Tools/blender/export_bus.sh exports the RAW procedural shape, never an already-enhanced one
            var prefab = Resources.Load<GameObject>(ResourceName);
            if (prefab == null) return _cache;
            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) _cache[KeyOf(mf.name)] = mf.sharedMesh;
            return _cache;
        }

        /// <summary>Replaces matching meshes under <paramref name="artRoot"/>; returns how many were swapped.</summary>
        public static int Apply(Transform artRoot)
        {
            var meshes = Load();
            if (meshes.Count == 0) return 0;
            int swapped = 0;
            foreach (MeshFilter mf in artRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                Transform t = mf.transform;
                if (t.parent != artRoot || mf.sharedMesh == null || !mf.sharedMesh.name.StartsWith("CarArt")) continue;
                if (t.localPosition != Vector3.zero || t.localRotation != Quaternion.identity || t.localScale != Vector3.one) continue;
                if (!meshes.TryGetValue(mf.sharedMesh.name, out Mesh better)) continue;
                Bounds a = mf.sharedMesh.bounds, b = better.bounds;
                if ((a.center - b.center).sqrMagnitude > 0.01f || (a.size - b.size).sqrMagnitude > 0.01f) continue;   // stale after a source edit: keep the original
                Mesh copy = Object.Instantiate(better);   // per-instance copy: CarBodyArt.OnDestroy frees meshes named CarArt*, never the shared asset
                copy.name = mf.sharedMesh.name;
                Object.Destroy(mf.sharedMesh);
                mf.sharedMesh = copy;
                swapped++;
            }
            if (!_logged) { _logged = true; Debug.Log("BusEnhancedMeshes: swapped " + swapped + " of " + meshes.Count + " enhanced meshes (first key '" + FirstKey(meshes) + "')"); }
            return swapped;
        }
    }
}
