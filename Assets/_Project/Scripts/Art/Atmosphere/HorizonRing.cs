using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// HORIZON2: the desert's distant ranges as real geometry (Own_Desert_HorizonRing: three concentric walls with smooth ridge profiles, nominal radius 1000 m). The ring follows each camera in XZ
    /// (parallax-free like a skybox), is scaled so its outer wall sits at 0.94 x the camera's far clip (always inside it, any view-distance setting) and publishes <c>_FcRing</c> so Atmosphere.shader
    /// can haze ring pixels by layer and height. Visual only, no collider.
    /// </summary>
    [DisallowMultipleComponent, ExecuteAlways]
    public sealed class HorizonRing : MonoBehaviour
    {
        public const float NominalRadius = 1000f, FarFraction = 0.94f, BelowEye = 40f;
        private static readonly int RingId = Shader.PropertyToID("_FcRing");
        [SerializeField] private Mesh _mesh;
        [SerializeField] private Material _material;
        private Transform _ring;

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += OnCamera;

        /// <summary>Built lazily on the first camera: a component added by the scene builder gets OnEnable before its mesh/material are assigned.</summary>
        private bool EnsureRing()
        {
            if (_ring != null) return true;
            if (_mesh == null || _material == null) return false;
            var go = new GameObject("HorizonRingRuntime") { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _ring = go.transform;
            return true;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            Shader.SetGlobalVector(RingId, Vector4.zero);
            if (_ring != null) { if (Application.isPlaying) Destroy(_ring.gameObject); else DestroyImmediate(_ring.gameObject); _ring = null; }
        }

        private void OnCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == null || !EnsureRing() || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            float s = cam.farClipPlane * FarFraction / NominalRadius;
            Vector3 p = cam.transform.position;
            float y = p.y - BelowEye * s;   // ranges rise from below the eye whatever the camera height (a camera on the pyramid still looks up at the far mountains)
            _ring.SetPositionAndRotation(new Vector3(p.x, y, p.z), Quaternion.identity);
            _ring.localScale = new Vector3(s, s, s);
            Shader.SetGlobalVector(RingId, new Vector4(NominalRadius * s, s, 1f, y));
        }
    }
}
