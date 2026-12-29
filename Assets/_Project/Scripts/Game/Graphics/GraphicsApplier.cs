using System.Collections.Generic;
using System.Reflection;
using FragileCargo.Core.Settings;
using UnityEngine;
using UnityEngine.Rendering;
using ShadowQuality = FragileCargo.Core.Settings.ShadowQuality;
using GraphicsSettings = FragileCargo.Core.Settings.GraphicsSettings;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.Game
{
    /// <summary>
    /// Turns <see cref="GraphicsSettings"/> into engine state (URP asset, cameras, SSAO feature, fog, Screen, frame rate, water mirror, vegetation) whenever
    /// <see cref="GraphicsSettingsStore.Changed"/> fires, and once at start. Installs itself in any player with a GPU. The defaults ("High") leave the authored
    /// look untouched; the URP asset is restored on destroy so the Editor does not dirty it.
    /// </summary>
    public sealed class GraphicsApplier : MonoBehaviour
    {
        private static readonly Camera[] CameraBuffer = new Camera[16];
        private readonly Dictionary<Camera, float> _farClip = new Dictionary<Camera, float>();
        private GraphicsSettings _s, _screenApplied;
        private UniversalRenderPipelineAsset _urp;
        private float _origScale, _origShadowDistance, _origFog;
        private int _origMsaa, _origShadowRes, _origCascades;
        private float _nextCameraSweep;
        private ScriptableRendererFeature _ssao;
        private bool _ssaoSearched;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || FindFirstObjectByType<GraphicsApplier>() != null) return;
            DontDestroyOnLoad(new GameObject("GraphicsApplier", typeof(GraphicsApplier), typeof(AdaptiveRenderScale)));
        }

        private void Awake()
        {
            _urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_urp != null)
            {
                _origScale = _urp.renderScale;
                _origShadowDistance = _urp.shadowDistance;
                _origMsaa = _urp.msaaSampleCount;
                _origShadowRes = _urp.mainLightShadowmapResolution;
                _origCascades = _urp.shadowCascadeCount;
            }

            _origFog = RenderSettings.fogDensity;
            GraphicsSettings s = GraphicsSettingsStore.Current;
            if (!PlayerPrefs.HasKey(GraphicsSettingsStore.Key) && !Application.isBatchMode)
            {
                // nothing saved: the menu should start from what the game is really doing now
                FullScreenMode m = Screen.fullScreenMode;
                s.Window = m == FullScreenMode.ExclusiveFullScreen ? (int)WindowMode.Fullscreen : m == FullScreenMode.Windowed ? (int)WindowMode.Windowed : (int)WindowMode.Borderless;
                s.VSync = QualitySettings.vSyncCount > 0;
                s.FpsCap = GraphicsSettings.NearestCap(Application.targetFrameRate);
                GraphicsSettingsStore.Set(s, false);
                _screenApplied = s.Clone();
            }

            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                // -gfxpreset low|medium|high|ultra: a session-only override for stills and smoke runs (not saved)
                if (args[i].ToLowerInvariant() == "-gfxpreset" && System.Enum.TryParse(args[i + 1], true, out QualityPreset p) && p != QualityPreset.Custom)
                {
                    s.ApplyPreset(p);
                    GraphicsSettingsStore.Set(s, false);
                }
            }

            Apply(s);
        }

        private void OnEnable() => GraphicsSettingsStore.Changed.Subscribe(Apply);

        private void OnDisable() => GraphicsSettingsStore.Changed.Unsubscribe(Apply);

        private void OnDestroy()
        {
            if (_urp == null) return;
            _urp.renderScale = _origScale;
            _urp.shadowDistance = _origShadowDistance;
            _urp.msaaSampleCount = _origMsaa;
            _urp.mainLightShadowmapResolution = _origShadowRes;
            _urp.shadowCascadeCount = _origCascades;
            SetSoft(true);
            SetSsao(true);
        }

        private void Update()
        {
            if (_s == null || Time.unscaledTime < _nextCameraSweep) return;
            _nextCameraSweep = Time.unscaledTime + 1f; // cameras come and go (player rig, spawned rigs): catch up cheaply
            ApplyCameras();
        }

        private void Apply(GraphicsSettings s)
        {
            _s = s;
            WaterReflection.Detail = s.Water;
            VegInstancer.DistanceScale = s.VegDistance;
            VegInstancer.Density = s.VegDensity;

            if (_urp != null)
            {
                AdaptiveRenderScale.SetBase(_urp, s.RenderScale);
                _urp.msaaSampleCount = s.Msaa == (int)MsaaLevel.X4 ? 4 : s.Msaa == (int)MsaaLevel.X2 ? 2 : 1;
                bool shadowsOff = s.Shadows == (int)ShadowQuality.Off;
                _urp.shadowDistance = shadowsOff ? 0f : s.ShadowDistance;
                switch ((ShadowQuality)s.Shadows)
                {
                    case ShadowQuality.Low: ShadowTier(1024, 2, false); break;
                    case ShadowQuality.Medium: ShadowTier(2048, 3, true); break;
                    case ShadowQuality.High: _urp.mainLightShadowmapResolution = _origShadowRes; _urp.shadowCascadeCount = Mathf.Min(3, _origCascades); SetSoft(true); break; // 3 cascades over <= 100 m (perf pass)
                }
            }

            SetSsao(s.Ssao);
            RenderSettings.fogDensity = s.ViewDistance >= GraphicsSettings.MaxViewDistance ? _origFog : Mathf.Max(_origFog, 1.4f / s.ViewDistance); // thicker haze hides the nearer cut
            ApplyCameras();
            ApplyScreen(s);
        }

        private void ShadowTier(int resolution, int cascades, bool soft)
        {
            _urp.mainLightShadowmapResolution = Mathf.Min(resolution, _origShadowRes);
            _urp.shadowCascadeCount = Mathf.Min(cascades, _origCascades);
            SetSoft(soft);
        }

        private static void SetSoft(bool soft)
        {
            Light sun = RenderSettings.sun;
            if (sun != null && sun.shadows != LightShadows.None) sun.shadows = soft ? LightShadows.Soft : LightShadows.Hard;
        }

        private void ApplyCameras()
        {
            int count = Camera.GetAllCameras(CameraBuffer);
            for (int i = 0; i < count; i++)
            {
                Camera c = CameraBuffer[i];
                if (c == null || c.cameraType != CameraType.Game || c.targetTexture != null) continue;
                if (!_farClip.TryGetValue(c, out float far)) _farClip[c] = far = c.farClipPlane;
                float want = Mathf.Min(far, _s.ViewDistance);
                if (!Mathf.Approximately(c.farClipPlane, want)) c.farClipPlane = want;
                UniversalAdditionalCameraData data = c.GetUniversalAdditionalCameraData();
                if (data.renderPostProcessing != _s.PostProcessing) data.renderPostProcessing = _s.PostProcessing;
                AntialiasingMode aa = _s.Aa == (int)AntiAliasing.Smaa ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : _s.Aa == (int)AntiAliasing.Fxaa ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                if (data.antialiasing != aa) data.antialiasing = aa;
            }

            if (_farClip.Count > 64) _farClip.Clear();
        }

        private void SetSsao(bool on)
        {
            if (!_ssaoSearched && _urp != null)
            {
                _ssaoSearched = true;
                // ScriptableRenderer.rendererFeatures is protected: read it by reflection (the only way to reach a feature at runtime)
                ScriptableRenderer renderer = _urp.scriptableRenderer;
                PropertyInfo list = typeof(ScriptableRenderer).GetProperty("rendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic);
                if (renderer != null && list?.GetValue(renderer) is List<ScriptableRendererFeature> features) _ssao = features.Find(f => f is ScreenSpaceAmbientOcclusion);
            }

            if (_ssao != null) _ssao.SetActive(on);
        }

        private void ApplyScreen(GraphicsSettings s)
        {
            if (Application.isBatchMode) return; // headless / smoke players: leave display and frame pacing alone
            QualitySettings.vSyncCount = s.VSync ? 1 : 0;
            Application.targetFrameRate = s.FpsCap == 0 ? -1 : s.FpsCap;
            if (_screenApplied != null && _screenApplied.Window == s.Window && _screenApplied.ResolutionWidth == s.ResolutionWidth && _screenApplied.ResolutionHeight == s.ResolutionHeight) return;
            _screenApplied = s.Clone();
            FullScreenMode mode = s.Window == (int)WindowMode.Fullscreen ? FullScreenMode.ExclusiveFullScreen : s.Window == (int)WindowMode.Borderless ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            int w = s.ResolutionWidth > 0 ? s.ResolutionWidth : Screen.width;
            int h = s.ResolutionHeight > 0 ? s.ResolutionHeight : Screen.height;
            Screen.SetResolution(w, h, mode);
        }
    }
}
