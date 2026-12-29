using System;
using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Core.Settings
{
    public enum QualityPreset { Low = 0, Medium = 1, High = 2, Ultra = 3, Custom = 4 }

    public enum WindowMode { Fullscreen = 0, Borderless = 1, Windowed = 2 }

    public enum AntiAliasing { Off = 0, Fxaa = 1, Smaa = 2 }

    public enum MsaaLevel { Off = 0, X2 = 1, X4 = 2 }

    public enum ShadowQuality { Off = 0, Low = 1, Medium = 2, High = 3 }

    public enum WaterQuality { Off = 0, Low = 1, High = 2 }

    /// <summary>
    /// Everything the Graphics screen edits: plain data, presets and clamping only (no engine calls except PlayerPrefs in <see cref="GraphicsSettingsStore"/>),
    /// so it is EditMode-testable. The applier in Game/ turns it into URP / Quality / Screen / component changes.
    /// "High" is the look the scenes were authored with: it must change nothing.
    /// </summary>
    [Serializable]
    public sealed class GraphicsSettings
    {
        public const float MinRenderScale = 0.6f, MaxRenderScale = 1f;
        public const float MinShadowDistance = 30f, MaxShadowDistance = 200f;
        public const float MinVegDistance = 0.3f, MaxVegDistance = 1f;
        public const float MinVegDensity = 0.25f, MaxVegDensity = 1f;
        public const float MinViewDistance = 300f, MaxViewDistance = 1500f;
        public static readonly int[] FpsCaps = { 0, 30, 60, 120 }; // 0 = unlimited

        public int PresetIndex = (int)QualityPreset.High;
        public int ResolutionWidth;   // 0 = leave the current window / desktop size alone
        public int ResolutionHeight;
        public int Window = (int)WindowMode.Fullscreen;
        public bool VSync = true;
        public int FpsCap;
        public float RenderScale = 1f;
        public int Shadows = (int)ShadowQuality.High;
        public float ShadowDistance = 100f;
        public bool Ssao = true;
        public int Water = (int)WaterQuality.High;
        public float VegDistance = 1f;  // multiplier on every vegetation draw distance
        public float VegDensity = 1f;   // fraction of each batch drawn
        public float ViewDistance = MaxViewDistance; // camera far clip (fog thickens to hide the cut)
        public int Aa = (int)AntiAliasing.Smaa;
        public int Msaa = (int)MsaaLevel.X4;
        public bool PostProcessing = true;
        public bool FpsCounter;

        public QualityPreset Preset { get => (QualityPreset)PresetIndex; set => PresetIndex = (int)value; }

        public static GraphicsSettings Default() => ForPreset(QualityPreset.High);

        /// <summary>A fresh settings object with the quality-tied fields of <paramref name="preset"/>; the window / vsync / fps cap / counter fields stay default.</summary>
        public static GraphicsSettings ForPreset(QualityPreset preset)
        {
            var s = new GraphicsSettings();
            s.ApplyPreset(preset);
            return s;
        }

        /// <summary>Overwrite the quality-tied fields (not resolution, window mode, vsync, fps cap or the counter). Custom changes nothing.</summary>
        public void ApplyPreset(QualityPreset preset)
        {
            switch (preset)
            {
                case QualityPreset.Low:
                    Set(0.6f, ShadowQuality.Low, 60f, false, WaterQuality.Off, 0.4f, 0.4f, 400f, AntiAliasing.Fxaa, MsaaLevel.Off, false);
                    break;
                case QualityPreset.Medium:
                    Set(0.7f, ShadowQuality.Medium, 70f, true, WaterQuality.Low, 0.7f, 0.7f, 700f, AntiAliasing.Smaa, MsaaLevel.Off, true);
                    break;
                case QualityPreset.High:
                    Set(0.8f, ShadowQuality.High, 100f, true, WaterQuality.High, 1f, 1f, MaxViewDistance, AntiAliasing.Smaa, MsaaLevel.X4, true); // 0.8 + FSR upscale: the M1 1080p budget (Docs/reference/PERF_AUDIT.md)
                    break;
                case QualityPreset.Ultra:
                    Set(1f, ShadowQuality.High, 200f, true, WaterQuality.High, 1f, 1f, MaxViewDistance, AntiAliasing.Smaa, MsaaLevel.X4, true);
                    break;
                default:
                    return;
            }

            Preset = preset;
        }

        private void Set(float scale, ShadowQuality sq, float shadowDist, bool ssao, WaterQuality water, float vegDist, float vegDensity, float view, AntiAliasing aa, MsaaLevel msaa, bool post)
        {
            RenderScale = scale;
            Shadows = (int)sq;
            ShadowDistance = shadowDist;
            Ssao = ssao;
            Water = (int)water;
            VegDistance = vegDist;
            VegDensity = vegDensity;
            ViewDistance = view;
            Aa = (int)aa;
            Msaa = (int)msaa;
            PostProcessing = post;
        }

        /// <summary>The preset whose quality-tied fields all equal this object's, else Custom.</summary>
        public QualityPreset DetectPreset()
        {
            for (int p = 0; p < (int)QualityPreset.Custom; p++)
            {
                GraphicsSettings r = ForPreset((QualityPreset)p);
                if (Mathf.Approximately(r.RenderScale, RenderScale) && r.Shadows == Shadows && Mathf.Approximately(r.ShadowDistance, ShadowDistance) && r.Ssao == Ssao
                    && r.Water == Water && Mathf.Approximately(r.VegDistance, VegDistance) && Mathf.Approximately(r.VegDensity, VegDensity)
                    && Mathf.Approximately(r.ViewDistance, ViewDistance) && r.Aa == Aa && r.Msaa == Msaa && r.PostProcessing == PostProcessing) return (QualityPreset)p;
            }

            return QualityPreset.Custom;
        }

        /// <summary>Force every field into its legal range (hand-edited or older saves can hold anything).</summary>
        public void Clamp()
        {
            PresetIndex = Mathf.Clamp(PresetIndex, 0, (int)QualityPreset.Custom);
            ResolutionWidth = ResolutionWidth < 640 || ResolutionHeight < 360 ? 0 : Mathf.Min(ResolutionWidth, 16384);
            ResolutionHeight = ResolutionWidth == 0 ? 0 : Mathf.Min(ResolutionHeight, 16384);
            Window = Mathf.Clamp(Window, 0, (int)WindowMode.Windowed);
            FpsCap = NearestCap(FpsCap);
            RenderScale = Mathf.Clamp(Finite(RenderScale, 1f), MinRenderScale, MaxRenderScale);
            Shadows = Mathf.Clamp(Shadows, 0, (int)ShadowQuality.High);
            ShadowDistance = Mathf.Clamp(Finite(ShadowDistance, 150f), MinShadowDistance, MaxShadowDistance);
            Water = Mathf.Clamp(Water, 0, (int)WaterQuality.High);
            VegDistance = Mathf.Clamp(Finite(VegDistance, 1f), MinVegDistance, MaxVegDistance);
            VegDensity = Mathf.Clamp(Finite(VegDensity, 1f), MinVegDensity, MaxVegDensity);
            ViewDistance = Mathf.Clamp(Finite(ViewDistance, MaxViewDistance), MinViewDistance, MaxViewDistance);
            Aa = Mathf.Clamp(Aa, 0, (int)AntiAliasing.Smaa);
            Msaa = Mathf.Clamp(Msaa, 0, (int)MsaaLevel.X4);
        }

        private static float Finite(float v, float fallback) => float.IsNaN(v) || float.IsInfinity(v) ? fallback : v;

        public static int NearestCap(int cap)
        {
            int best = FpsCaps[0];
            int bestDelta = int.MaxValue;
            foreach (int c in FpsCaps)
            {
                if (cap <= 0) return 0;
                int d = Mathf.Abs(c - cap);
                if (c != 0 && d < bestDelta) { best = c; bestDelta = d; }
            }

            return best;
        }

        public GraphicsSettings Clone() => (GraphicsSettings)MemberwiseClone();
    }

    /// <summary>The live settings: loaded from PlayerPrefs on first use, saved and announced on every change. The UI edits through <see cref="Set"/>; the applier listens to <see cref="Changed"/>.</summary>
    public static class GraphicsSettingsStore
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Changed.Clear();
            MenuRequested.Clear();
            _current = default;
        }

        public const string Key = "fc.graphics.v1";

        public static readonly EventChannel<GraphicsSettings> Changed = new EventChannel<GraphicsSettings>();
        public static readonly EventChannel<bool> MenuRequested = new EventChannel<bool>();
        private static GraphicsSettings _current;

        /// <summary>A copy to edit; hand it back through <see cref="Set"/>.</summary>
        public static GraphicsSettings Current => (_current ?? (_current = Load())).Clone();

        public static GraphicsSettings Load()
        {
            GraphicsSettings s = null;
            try
            {
                string json = PlayerPrefs.GetString(Key, "");
                if (json.Length > 0) s = JsonUtility.FromJson<GraphicsSettings>(json);
            }
            catch (Exception) { }

            // First run on a Mac player (laptops) starts on Medium; batch-mode tours/tests and every other platform keep the authored High look.
            if (s == null) s = Application.platform == RuntimePlatform.OSXPlayer && !Application.isBatchMode ? GraphicsSettings.ForPreset(QualityPreset.Medium) : GraphicsSettings.Default();
            s.Clamp();
            return s;
        }

        public static void Set(GraphicsSettings s, bool save = true)
        {
            s.Clamp();
            _current = s.Clone();
            if (save)
            {
                PlayerPrefs.SetString(Key, JsonUtility.ToJson(_current));
                PlayerPrefs.Save();
            }

            Changed.Raise(_current.Clone());
        }

        public static void ResetToDefault()
        {
            GraphicsSettings d = GraphicsSettings.Default();
            Set(d);
        }

        /// <summary>Forget the cached copy (tests).</summary>
        public static void ForgetCache() => _current = null;
    }
}
