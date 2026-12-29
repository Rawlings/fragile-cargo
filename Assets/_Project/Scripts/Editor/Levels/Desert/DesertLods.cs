using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Blender LOD chains for the desert's own models (Tools/blender/lod_chain.py via lod_desert.sh writes &lt;name&gt;_LOD1/2/3.fbx next to each heavy model: same axes, slot order, UVs, materials).
    /// Two consumers: <see cref="Apply"/> gives every individually placed instance a Unity LODGroup (CrossFade dither fade), and DesertScatter.Combine feeds the same meshes to the instanced scatter batches
    /// (per-instance distance LOD). A model without the three files, or whose LOD meshes do not match (submesh count / bounds), silently keeps its single mesh. FC_NO_DESERT_LOD=1 turns the whole thing off (A/B builds).
    /// </summary>
    internal static class DesertLods
    {
        /// <summary>Screen-height fractions at which LOD1, LOD2, LOD3 take over (LODGroup semantics: bounds size / (distance x 2 tan(fov/2))).</summary>
        internal static readonly float[] Screen = { 0.14f, 0.055f, 0.02f };
        private const float TanHalfFov = 0.577f;   // 60 degrees
        private static readonly Dictionary<Mesh, Mesh[]> Cache = new Dictionary<Mesh, Mesh[]>();

        internal static bool Disabled => System.Environment.GetEnvironmentVariable("FC_NO_DESERT_LOD") == "1";

        /// <summary>The three Blender LOD meshes of an FBX-sourced mesh, or null.</summary>
        internal static Mesh[] Load(Mesh lod0)
        {
            if (lod0 == null || Disabled) return null;
            if (Cache.TryGetValue(lod0, out Mesh[] hit)) return hit;
            Mesh[] res = Build(lod0);
            Cache[lod0] = res;
            return res;
        }

        private static Mesh[] Build(Mesh lod0)
        {
            string path = AssetDatabase.GetAssetPath(lod0);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".fbx") || path.Contains("_LOD") || !path.Contains("/Art/Own/")) return null;
            string stem = path.Substring(0, path.Length - 4);
            var res = new Mesh[3];
            for (int i = 0; i < 3; i++)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(stem + "_LOD" + (i + 1) + ".fbx");
                if (go == null) return null;
                Mesh m = null;
                foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && (m == null || f.sharedMesh.vertexCount > m.vertexCount)) m = f.sharedMesh;   // the biggest part, never a leftover fragment
                if (m == null || m.subMeshCount != lod0.subMeshCount) { Debug.LogWarning("[DesertLods] " + path + ": LOD" + (i + 1) + " submesh mismatch, no LODs"); return null; }
                float d0 = lod0.bounds.size.magnitude;
                if ((m.bounds.center - lod0.bounds.center).magnitude > d0 * 0.12f || m.bounds.size.magnitude > d0 * 1.2f || m.bounds.size.magnitude < d0 * 0.8f)
                { Debug.LogWarning("[DesertLods] " + path + ": LOD" + (i + 1) + " bounds " + m.bounds + " vs " + lod0.bounds + ", no LODs"); return null; }
                res[i] = m;   // read-only FBX sub-asset reused directly (shared by every instance and the scatter batches)
            }

            return res;
        }

        /// <summary>Distance (m) at which a LOD switch with screen-height fraction <paramref name="h"/> happens for an object of world size <paramref name="size"/>.</summary>
        internal static float SwitchDistance(float size, float h) => size / (h * 2f * TanHalfFov);

        private const int MinSavedTris = 1200;
        private static int TrisOf(Mesh m) { int t = 0; for (int i = 0; i < m.subMeshCount; i++) t += (int)(m.GetIndexCount(i) / 3); return t; }

        private static float LastCull(float size) => size < 4f ? 0.01f : size < 10f ? 0.004f : 0f;   // small props vanish when sub-pixel-ish; landmarks never do

        /// <summary>LODGroup (CrossFade) for every placed renderer that has Blender LODs. Run after the scatter was combined (so only individual instances remain) and after every material swap.</summary>
        internal static void Apply(Transform root)
        {
            if (Disabled) { Debug.Log("[DesertLods] disabled (FC_NO_DESERT_LOD=1)"); return; }
            int groups = 0, trisBefore = 0, skipped = 0, noSaving = 0;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null || !mr.enabled) continue;
                Mesh[] lods = Load(mf.sharedMesh);
                if (lods == null) continue;
                if (TrisOf(mf.sharedMesh) - TrisOf(lods[0]) < MinSavedTris || AssetDatabase.GetAssetPath(mf.sharedMesh).Contains("/Own/Pyramid/")) { noSaving++; continue; }   // a LODGroup (3 extra renderers, fade) costs more than it saves: small meshes and the always-near pyramid precinct keep their single mesh
                if (mf.GetComponentInParent<LODGroup>(true) != null || mf.GetComponentInChildren<LODGroup>(true) != null) { skipped++; continue; }   // palms etc. already carry one
                Transform node = mf.transform;
                var lodRenderers = new Renderer[4]; lodRenderers[0] = mr;
                for (int i = 0; i < 3; i++)
                {
                    var g = new GameObject(mf.name + "_LOD" + (i + 1)) { layer = node.gameObject.layer };
                    g.transform.SetParent(node, false);
                    GameObjectUtility.SetStaticEditorFlags(g, GameObjectUtility.GetStaticEditorFlags(node.gameObject));
                    g.AddComponent<MeshFilter>().sharedMesh = lods[i];
                    var r = g.AddComponent<MeshRenderer>();
                    r.sharedMaterials = mr.sharedMaterials; r.shadowCastingMode = mr.shadowCastingMode; r.receiveShadows = mr.receiveShadows;
                    r.lightProbeUsage = mr.lightProbeUsage; r.reflectionProbeUsage = mr.reflectionProbeUsage; r.motionVectorGenerationMode = mr.motionVectorGenerationMode;
                    lodRenderers[i + 1] = r;
                }

                float size = Mathf.Max(mr.bounds.size.x, Mathf.Max(mr.bounds.size.y, mr.bounds.size.z));
                var lg = node.gameObject.AddComponent<LODGroup>();
                lg.fadeMode = LODFadeMode.CrossFade; lg.animateCrossFading = false;
                lg.SetLODs(new[]
                {
                    new LOD(Screen[0], new[] { lodRenderers[0] }) { fadeTransitionWidth = 0.35f },
                    new LOD(Screen[1], new[] { lodRenderers[1] }) { fadeTransitionWidth = 0.35f },
                    new LOD(Screen[2], new[] { lodRenderers[2] }) { fadeTransitionWidth = 0.35f },
                    new LOD(LastCull(size), new[] { lodRenderers[3] }) { fadeTransitionWidth = 0.35f },
                });
                lg.RecalculateBounds();
                trisBefore += mf.sharedMesh.triangles.Length / 3;
                groups++;
            }

            Debug.Log("[DesertLods] LODGroup (CrossFade) on " + groups + " placed instances (" + skipped + " already had one, " + noSaving + " skipped: LOD1 saves < " + MinSavedTris + " tris or pyramid piece); LOD0 tris of those: " + trisBefore);
        }
    }
}
