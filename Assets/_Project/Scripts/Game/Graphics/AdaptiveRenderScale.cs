using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.Game
{
    /// <summary>
    /// Owns the URP render scale at runtime: the base scale (Graphics settings) with FSR upscaling, dropping to <see cref="RenderScaleConfig.dropScale"/> while the
    /// smoothed frame time stays above the budget, and back when it is comfortably under. Two steps only (a scale change reallocates render targets).
    /// No allocations per frame. The dynamic part is off in batch mode (tours/screenshots render by hand) and when a low fps cap makes slow frames intentional.
    /// </summary>
    public sealed class AdaptiveRenderScale : MonoBehaviour
    {
        private static float _base = 1f;
        private static UniversalRenderPipelineAsset _asset;
        private static RenderScaleConfig _config;
        private static bool _dropped;
        private float _smoothed;
        private int _over, _under, _width, _height;

        private static RenderScaleConfig Config => _config != null ? _config : _config = Resources.Load<RenderScaleConfig>("RenderScaleConfig") ?? ScriptableObject.CreateInstance<RenderScaleConfig>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _base = 1f; _asset = null; _config = null; _dropped = false; }

        /// <summary>Called by <see cref="GraphicsApplier"/> whenever the settings change.</summary>
        public static void SetBase(UniversalRenderPipelineAsset asset, float scale)
        {
            _asset = asset;
            _base = scale;
            _dropped = false;
            Push();
        }

        private static void Push()
        {
            if (_asset == null) return;
            RenderScaleConfig c = Config;
            float s = _dropped ? Mathf.Min(_base, c.dropScale) : _base;
            float cap = _dropped ? c.dropMaxPixels : c.maxPixels, pixels = (float)Screen.width * Screen.height;
            if (cap > 0f && !Application.isBatchMode && pixels > cap) s = Mathf.Min(s, Mathf.Sqrt(cap / pixels)); // Retina: never shade the full native grid
            if (!Mathf.Approximately(_asset.renderScale, s)) _asset.renderScale = s;
            _asset.upscalingFilter = s < 0.999f && c.useFsr ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
            _asset.fsrSharpness = c.fsrSharpness;
        }

        private void OnDestroy()
        {
            if (_asset != null) _asset.upscalingFilter = UpscalingFilterSelection.Auto;
            _asset = null;
        }

        private void Update()
        {
            if (_asset == null || Application.isBatchMode) return;
            if (Screen.width != _width || Screen.height != _height) { _width = Screen.width; _height = Screen.height; Push(); } // the pixel cap follows the window
            if (_base <= Config.dropScale + 0.01f) return;
            int cap = Application.targetFrameRate;
            if (cap > 0 && cap < 50) return;
            RenderScaleConfig c = Config;
            float ms = Time.unscaledDeltaTime * 1000f;
            if (ms > 250f) return; // load hitch, not steady state
            _smoothed = _smoothed <= 0f ? ms : Mathf.Lerp(_smoothed, ms, 0.1f);
            if (!_dropped)
            {
                _over = _smoothed > c.dropAboveMs ? _over + 1 : 0;
                if (_over >= c.framesToDrop) { _dropped = true; _over = 0; _under = 0; Push(); }
            }
            else
            {
                _under = _smoothed < c.recoverBelowMs ? _under + 1 : 0;
                if (_under >= c.framesToRecover) { _dropped = false; _under = 0; _smoothed = 0f; Push(); }
            }
        }
    }
}
 
