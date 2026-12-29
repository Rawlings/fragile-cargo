using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.Game
{
    /// <summary>
    /// The performance knobs in one place (measured with <c>tour.py --ablate</c>, see Docs/DECISIONS.md). <see cref="ApplyQuality"/> sets every one of them from a
    /// 0..3 preset (Low, Medium, High, Ultra); a settings menu can also set the fields and call <see cref="Apply"/>. Runs once at load with the default preset.
    /// </summary>
    public static class GraphicsTuning
    {
        public const int Low = 0, Medium = 1, High = 2, Ultra = 3;
        public static int DefaultQuality = High;

        // URP asset (applied by Apply)
        public static float ShadowDistance = 80f;
        public static int ShadowCascades = 3;
        public static int ShadowMapResolution = 2048;
        public static int Msaa = 2;               // 1, 2, 4, 8
        public static float RenderScale = 1f;
        public static bool Ssao = true;           // forces a depth-normals pre-pass of the whole scene: the single priciest optional pass
        public static bool Atmosphere = true;     // full-screen fog/haze pass

        // Jungle and water (live values the renderers read every frame)
        public static float VegetationDistanceScale { get => VegInstancer.DistanceScale; set => VegInstancer.DistanceScale = value; }
        public static float VegetationDensity { get => VegInstancer.Density; set => VegInstancer.Density = value; }
        public static float WaterMirrorHeight { get => WaterReflection.PictureHeight; set => WaterReflection.PictureHeight = Mathf.RoundToInt(value); }
        public static float WaterMirrorFarClip { get => WaterReflection.MirrorFarClip; set => WaterReflection.MirrorFarClip = value; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot() => ApplyQuality(DefaultQuality);

        /// <summary>Sets every field from a preset and applies it.</summary>
        public static void ApplyQuality(int level)
        {
            level = Mathf.Clamp(level, Low, Ultra);
            ShadowDistance = new[] { 40f, 60f, 80f, 130f }[level];
            ShadowCascades = new[] { 1, 2, 3, 4 }[level];
            ShadowMapResolution = new[] { 1024, 1024, 2048, 4096 }[level];
            Msaa = new[] { 1, 2, 2, 4 }[level];
            RenderScale = new[] { 0.75f, 1f, 1f, 1f }[level];
            Ssao = level >= Medium;
            Atmosphere = true;
            VegetationDistanceScale = new[] { 0.5f, 0.7f, 0.85f, 1f }[level];
            VegetationDensity = new[] { 0.5f, 0.75f, 1f, 1f }[level];
            WaterMirrorHeight = new[] { 180f, 270f, 360f, 540f }[level];
            WaterMirrorFarClip = new[] { 150f, 250f, 350f, 600f }[level];
            Apply();
        }

        /// <summary>Pushes the URP fields above into the active pipeline asset.</summary>
        public static void Apply()
        {
            UniversalRenderPipelineAsset rp = UniversalRenderPipeline.asset;
            if (rp == null) return;
            rp.shadowDistance = ShadowDistance;
            rp.shadowCascadeCount = ShadowCascades;
            rp.mainLightShadowmapResolution = ShadowMapResolution;
            rp.msaaSampleCount = Msaa;
            rp.renderScale = RenderScale;
            SetRendererFeature("ScreenSpaceAmbient", Ssao);
            SetRendererFeature("Atmosphere", Atmosphere);
        }

        /// <summary>URP's soft-shadow filter quality (0 off/hard, 1 low, 2 medium, 3 high) is not public API on the asset: set its serialized field. Returns the old value.</summary>
        public static int SetSoftShadowQuality(int q)
        {
            UniversalRenderPipelineAsset rp = UniversalRenderPipeline.asset;
            System.Reflection.FieldInfo fi = rp != null ? typeof(UniversalRenderPipelineAsset).GetField("m_SoftShadowQuality", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) : null;
            if (fi == null) return -1;
            int old = (int)fi.GetValue(rp);
            fi.SetValue(rp, System.Enum.ToObject(fi.FieldType, q));
            return old;
        }

        /// <summary>Sets a field of the SSAO feature's (internal) settings by reflection, e.g. "Source" (enum name), "Samples" (enum name), "Downsample" (bool). Returns the old value as text.</summary>
        public static string SetSsaoField(string field, string value)
        {
            UniversalRenderPipelineAsset rp = UniversalRenderPipeline.asset;
            var prop = typeof(ScriptableRenderer).GetProperty("rendererFeatures", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var list = prop?.GetValue(rp.scriptableRenderer) as System.Collections.Generic.List<ScriptableRendererFeature>;
            if (list == null) return null;
            foreach (ScriptableRendererFeature f in list)
            {
                if (f == null || !f.name.Contains("ScreenSpaceAmbient")) continue;
                object st = f.GetType().GetField("m_Settings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(f);
                System.Reflection.FieldInfo fi = st?.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (fi == null) return null;
                string old = fi.GetValue(st).ToString();
                object v = fi.FieldType.IsEnum ? System.Enum.Parse(fi.FieldType, value) : fi.FieldType == typeof(bool) ? (object)(value == "True") : System.Convert.ChangeType(value, fi.FieldType);
                fi.SetValue(st, v);
                f.Create();
                return old;
            }
            return null;
        }

        /// <summary>Turns every active renderer feature off (screenshot UI pass: no fog or AO over panels) and returns them for <see cref="ResumeRendererFeatures"/>.</summary>
        public static System.Collections.Generic.List<ScriptableRendererFeature> SuspendRendererFeatures()
        {
            var off = new System.Collections.Generic.List<ScriptableRendererFeature>();
            UniversalRenderPipelineAsset rp = UniversalRenderPipeline.asset;
            var prop = typeof(ScriptableRenderer).GetProperty("rendererFeatures", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (rp == null || !(prop?.GetValue(rp.scriptableRenderer) is System.Collections.Generic.List<ScriptableRendererFeature> list)) return off;
            foreach (ScriptableRendererFeature f in list) if (f != null && f.isActive) { f.SetActive(false); off.Add(f); }
            return off;
        }

        public static void ResumeRendererFeatures(System.Collections.Generic.List<ScriptableRendererFeature> off)
        {
            foreach (ScriptableRendererFeature f in off) f.SetActive(true);
        }

        /// <summary>Switches a renderer feature on or off by (part of) its name; the renderer's feature list is not public API, hence reflection.</summary>
        public static void SetRendererFeature(string nameContains, bool on)
        {
            UniversalRenderPipelineAsset rp = UniversalRenderPipeline.asset;
            if (rp == null) return;
            var prop = typeof(ScriptableRenderer).GetProperty("rendererFeatures", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var list = prop?.GetValue(rp.scriptableRenderer) as System.Collections.Generic.List<ScriptableRendererFeature>;
            if (list == null) return;
            foreach (ScriptableRendererFeature f in list) if (f != null && f.name.Contains(nameContains)) f.SetActive(on);
        }
    }
}
