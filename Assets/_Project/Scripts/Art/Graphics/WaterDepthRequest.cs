using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.Game
{
    /// <summary>
    /// The water shader reads the camera depth texture (shore softening, depth colour, foam round objects). While any water exists this makes every
    /// Game camera produce one, without touching the shared URP asset. Reference-counted; presentation only.
    /// </summary>
    public static class WaterDepthRequest
    {
        private static int _users;
        private static int _wantColorFrame = -1;

        /// <summary>A visible water sheet needs the opaque colour copy (refraction) this frame; without a call the copy is switched off.</summary>
        public static void WantColor() => _wantColorFrame = Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _users = 0; _wantColorFrame = -1;
        }

        public static void Acquire()
        {
            if (_users++ == 0) RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        public static void Release()
        {
            if (_users > 0 && --_users == 0) RenderPipelineManager.beginCameraRendering -= OnCamera;
        }

        private static void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            Ensure(camera);
        }

        /// <summary>Make this camera produce the depth texture (call early: before its render starts).</summary>
        public static void Ensure(Camera camera)
        {
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            if (data.requiresDepthOption != CameraOverrideOption.On) data.requiresDepthOption = CameraOverrideOption.On;
            // The opaque picture (for refraction) is requested per camera, not through the shared URP asset; the asset's 2x downsampling keeps it cheap.
            // Gated: the colour copy is a full-screen blit, so it only runs on frames where a water sheet is actually in view (WaterReflection calls WantColor).
            CameraOverrideOption color = _wantColorFrame == Time.frameCount ? CameraOverrideOption.On : CameraOverrideOption.Off;
            if (data.requiresColorOption != color) data.requiresColorOption = color;
        }
    }
}
