using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Tunables of <see cref="AdaptiveRenderScale"/> (loaded from Resources/RenderScaleConfig; defaults here if the asset is missing).</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Render Scale Config", fileName = "RenderScaleConfig")]
    public sealed class RenderScaleConfig : ScriptableObject
    {
        [Tooltip("Scale used when the frame is slow (the base scale comes from the Graphics settings).")]
        public float dropScale = 0.67f;
        [Tooltip("Most pixels the 3D view is rendered at (Retina MacBooks are 4-6 MP); above this the scale comes down and FSR upscales. 0 = no cap.")]
        public float maxPixels = 2560f * 1440f;
        [Tooltip("Same cap while the frame is slow.")]
        public float dropMaxPixels = 1920f * 1080f;
        [Tooltip("Smoothed frame time above which the scale drops, ms.")]
        public float dropAboveMs = 18f;
        [Tooltip("Smoothed frame time below which the scale may recover, ms (at the base scale the frame would cost roughly this x base/drop squared).")]
        public float recoverBelowMs = 12.5f;
        [Tooltip("Consecutive frames over/under the threshold before switching.")]
        public int framesToDrop = 20;
        public int framesToRecover = 240;
        [Tooltip("Use FSR (EASU) upscaling whenever the scale is below 1.")]
        public bool useFsr = true;
        [Range(0f, 1f)] public float fsrSharpness = 0.92f;
    }
}
