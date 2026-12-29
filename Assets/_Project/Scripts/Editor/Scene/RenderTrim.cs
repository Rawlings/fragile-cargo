using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>Scene-builder post pass (rendering only, no look change): tiny renderers stop casting shadows (a sub-45 cm
    /// shadow is under one texel of the cascade) and static renderers drop per-object motion vectors (nothing uses them).</summary>
    public static class RenderTrim
    {
        public const float TinyExtent = 0.45f;

        public static void Apply(UnityEngine.SceneManagement.Scene scene)
        {
            int total = 0, trimmed = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    total++;
                    r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                    if (r.shadowCastingMode != ShadowCastingMode.On) continue;
                    Vector3 s = r.bounds.size;
                    if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) >= TinyExtent) continue;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    trimmed++;
                }
            }
            Debug.Log("[RenderTrim] renderers=" + total + " shadow casters removed (<" + TinyExtent + " m)=" + trimmed);
        }
    }
}
