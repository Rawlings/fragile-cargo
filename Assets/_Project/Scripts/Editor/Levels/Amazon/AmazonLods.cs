using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Blender LOD1-3 (Tools/blender/lod_amazon_props.sh, lod_chain.py) on the Amazon level's individually placed heavy own props: raft, bridges, winch hill, log jam/wall, pier, crane, containers, depot, stalls, package, delivery pad...
    /// Mirrors <see cref="DesertLods.Apply"/> (same mesh loader and bounds/submesh validation, so a model whose LOD meshes do not match silently keeps its single mesh = the fallback), but with per-class screen thresholds:
    /// gameplay-touched objects keep LOD0 longer and are never culled. LODs are extra visual-only renderers on the same node: colliders stay on the original node / primitives, never on LOD meshes. FC_NO_AMAZON_LOD=1 turns it off (A/B builds).
    /// </summary>
    internal static class AmazonLods
    {
        internal static bool Disabled => System.Environment.GetEnvironmentVariable("FC_NO_AMAZON_LOD") == "1";

        // gameplay-adjacent (driven over, pushed, ridden, delivered onto): LOD0 until further, never culled
        private static readonly string[] Gameplay = { "Raft", "Bridge_C", "WinchHill", "LogJam", "LogWall", "SwingLog", "DeliveryPad", "Pier_01", "Package", "Containers" };
        private static readonly float[] ScreenGameplay = { 0.09f, 0.035f, 0.014f };
        private static readonly float[] ScreenProp = { 0.14f, 0.055f, 0.02f };
        private const int MinSavedTris = 900;   // Amazon props are lighter than desert set pieces: a smaller saving still pays for the 3 extra renderers

        private static int TrisOf(Mesh m) { int t = 0; for (int i = 0; i < m.subMeshCount; i++) t += (int)(m.GetIndexCount(i) / 3); return t; }

        private static bool IsGameplay(string name)
        {
            foreach (string g in Gameplay) if (name.Contains(g)) return true;
            return false;
        }

        internal static void Apply(Transform root)
        {
            if (Disabled) { Debug.Log("[AmazonLods] disabled (FC_NO_AMAZON_LOD=1)"); return; }
            int groups = 0, skipped = 0, noSaving = 0, trisBefore = 0, trisFar = 0;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null || !mr.enabled) continue;
                Mesh[] lods = DesertLods.Load(mf.sharedMesh);   // null: no files / mismatch -> fallback to the single mesh
                if (lods == null) continue;
                if (TrisOf(mf.sharedMesh) - TrisOf(lods[0]) < MinSavedTris) { noSaving++; continue; }
                if (mf.GetComponentInParent<LODGroup>(true) != null || mf.GetComponentInChildren<LODGroup>(true) != null) { skipped++; continue; }
                string path = AssetDatabase.GetAssetPath(mf.sharedMesh);
                bool gameplay = IsGameplay(path);
                float[] screen = gameplay ? ScreenGameplay : ScreenProp;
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
                float cull = gameplay ? 0f : size < 4f ? 0.01f : size < 10f ? 0.004f : 0f;
                var lg = node.gameObject.AddComponent<LODGroup>();
                lg.fadeMode = LODFadeMode.CrossFade; lg.animateCrossFading = false;
                lg.SetLODs(new[]
                {
                    new LOD(screen[0], new[] { lodRenderers[0] }) { fadeTransitionWidth = 0.35f },
                    new LOD(screen[1], new[] { lodRenderers[1] }) { fadeTransitionWidth = 0.35f },
                    new LOD(screen[2], new[] { lodRenderers[2] }) { fadeTransitionWidth = 0.35f },
                    new LOD(cull, new[] { lodRenderers[3] }) { fadeTransitionWidth = 0.35f },
                });
                lg.RecalculateBounds();
                trisBefore += TrisOf(mf.sharedMesh); trisFar += TrisOf(lods[2]);
                groups++;
            }

            Debug.Log("[AmazonLods] LODGroup (CrossFade) on " + groups + " placed instances (" + skipped + " already had one, " + noSaving + " skipped: LOD1 saves < " + MinSavedTris + " tris); LOD0 tris of those " + trisBefore + ", at LOD3 " + trisFar);
        }
    }
}
