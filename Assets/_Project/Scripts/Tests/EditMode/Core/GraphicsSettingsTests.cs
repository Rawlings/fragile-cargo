using FragileCargo.Core.Settings;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class GraphicsSettingsTests
    {
        [Test]
        public void PresetsAreMonotonicAndHighIsTheAuthoredLook()
        {
            GraphicsSettings low = GraphicsSettings.ForPreset(QualityPreset.Low);
            GraphicsSettings med = GraphicsSettings.ForPreset(QualityPreset.Medium);
            GraphicsSettings high = GraphicsSettings.ForPreset(QualityPreset.High);
            GraphicsSettings ultra = GraphicsSettings.ForPreset(QualityPreset.Ultra);
            Assert.Less(low.RenderScale, med.RenderScale);
            Assert.LessOrEqual(med.ShadowDistance, high.ShadowDistance);
            Assert.LessOrEqual(high.ShadowDistance, ultra.ShadowDistance);
            Assert.AreEqual(100f, high.ShadowDistance);
            Assert.AreEqual(0.8f, high.RenderScale);
            Assert.AreEqual((int)WaterQuality.Off, low.Water);
            Assert.AreEqual(QualityPreset.High, GraphicsSettings.Default().Preset);
        }

        [Test]
        public void PresetLeavesWindowSettingsAlone()
        {
            var s = new GraphicsSettings { ResolutionWidth = 1920, ResolutionHeight = 1080, VSync = false, FpsCap = 60, FpsCounter = true };
            s.ApplyPreset(QualityPreset.Low);
            Assert.AreEqual(1920, s.ResolutionWidth);
            Assert.IsFalse(s.VSync);
            Assert.AreEqual(60, s.FpsCap);
            Assert.IsTrue(s.FpsCounter);
            Assert.AreEqual(QualityPreset.Low, s.Preset);
        }

        [Test]
        public void ClampKeepsEveryFieldLegal()
        {
            var s = new GraphicsSettings
            {
                PresetIndex = 99, RenderScale = 5f, ShadowDistance = -4f, VegDistance = 0f, VegDensity = 9f, ViewDistance = float.NaN,
                Aa = 42, Msaa = -3, Water = -1, Shadows = 17, Window = 8, FpsCap = 90, ResolutionWidth = 10, ResolutionHeight = 10,
            };
            s.Clamp();
            Assert.AreEqual(GraphicsSettings.MaxRenderScale, s.RenderScale);
            Assert.AreEqual(GraphicsSettings.MinShadowDistance, s.ShadowDistance);
            Assert.AreEqual(GraphicsSettings.MinVegDistance, s.VegDistance);
            Assert.AreEqual(GraphicsSettings.MaxVegDensity, s.VegDensity);
            Assert.AreEqual(GraphicsSettings.MaxViewDistance, s.ViewDistance);
            Assert.AreEqual((int)AntiAliasing.Smaa, s.Aa);
            Assert.AreEqual(0, s.Water);
            Assert.AreEqual(0, s.Msaa);
            Assert.AreEqual((int)ShadowQuality.High, s.Shadows);
            Assert.AreEqual((int)WindowMode.Windowed, s.Window);
            Assert.AreEqual((int)QualityPreset.Custom, s.PresetIndex);
            Assert.AreEqual(60, s.FpsCap); // 90 is nearer 60 than 120? equal-ish: must be one of the allowed caps
            Assert.AreEqual(0, s.ResolutionWidth);
        }

        [Test]
        public void DetectPresetFindsMatchesAndCustom()
        {
            Assert.AreEqual(QualityPreset.Medium, GraphicsSettings.ForPreset(QualityPreset.Medium).DetectPreset());
            GraphicsSettings s = GraphicsSettings.ForPreset(QualityPreset.Ultra);
            s.Ssao = false;
            Assert.AreEqual(QualityPreset.Custom, s.DetectPreset());
        }
    }
}
