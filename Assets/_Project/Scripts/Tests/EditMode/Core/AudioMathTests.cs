using FragileCargo.Core.Audio;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class AudioMathTests
    {
        [Test]
        public void EngineCurve_RisesInGearAndDropsOnShift()
        {
            var sb = new System.Text.StringBuilder("engine curve (speed -> rpm, pitch): ");
            float prev = -1f; int shifts = 0;
            for (float v = 0f; v <= 18f; v += 0.5f)
            {
                float rpm = AudioMath.Rpm01(v, 18f, 1f);
                float pitch = EngineSoundMath.PitchFromRpm(rpm, 0.75f, 2.1f);
                sb.Append($"{v:0.0}->{rpm:0.00},{pitch:0.00} ");
                Assert.That(rpm, Is.InRange(0f, 1f));
                if (prev >= 0f && rpm < prev - 0.2f) shifts++;
                prev = rpm;
            }
            TestContext.WriteLine(sb.ToString());
            Assert.AreEqual(3, shifts, "4 gears = 3 shifts");
        }

        [Test] public void Skid_QuietWhenStraightOrSlow_LoudWhenSliding()
        {
            Assert.AreEqual(0f, AudioMath.Skid(0f, 15f, 0.18f, 0.55f));
            Assert.AreEqual(0f, AudioMath.Skid(1f, 0.5f, 0.18f, 0.55f));
            Assert.AreEqual(1f, AudioMath.Skid(9f, 9f, 0.18f, 0.55f), 1e-4f);
        }

        [Test] public void Surface_FromTerrainLayer()
        {
            Assert.AreEqual(SurfaceKind.Mud, AudioMath.SurfaceFromTerrainLayer("Layer_WetMud"));
            Assert.AreEqual(SurfaceKind.Gravel, AudioMath.SurfaceFromTerrainLayer("Layer_Dust"));
            Assert.AreEqual(SurfaceKind.Grass, AudioMath.SurfaceFromTerrainLayer("Layer_Forest"));
        }

        [Test] public void Surface_FromName() => Assert.AreEqual(SurfaceKind.Wood, AudioMath.SurfaceFromName("PlankBridge_01"));
        [Test] public void Impact_ScalesAndFloors() { Assert.AreEqual(0f, AudioMath.ImpactGain(0f, 12f)); Assert.AreEqual(0.25f, AudioMath.ImpactGain(1f, 12f)); Assert.AreEqual(1f, AudioMath.ImpactGain(50f, 12f)); }
        [Test] public void River_FadesWithDistance() { Assert.AreEqual(1f, AudioMath.RiverGain(5f, 12f, 90f)); Assert.AreEqual(0f, AudioMath.RiverGain(200f, 12f, 90f)); Assert.Less(AudioMath.RiverGain(60f, 12f, 90f), 0.5f); }
        [Test] public void Footstep_IntervalShrinksWithSpeed() { Assert.AreEqual(0f, AudioMath.StepInterval(0f)); Assert.Less(AudioMath.StepInterval(6f), AudioMath.StepInterval(2f)); }
    }
}
