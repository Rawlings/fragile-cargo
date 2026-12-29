using FragileCargo.Core.Audio;
using FragileCargo.Core.Slapstick;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    /// <summary>Event/state mapping of the desert audio (lane AUDIO). Audible quality is NOT human-verified; these only pin the mapping.</summary>
    public class DesertAudioMathTests
    {
        private static readonly GustRules.Tune C = GustRules.Tune.Default;   // period 11, calm 3, warn 2.5, blow 4

        [Test]
        public void Gust_WarnRisesThenBlowFollowsStrength()
        {
            Assert.AreEqual(0f, DesertAudioMath.WarnGain(1f, C));
            float a = DesertAudioMath.WarnGain(C.Calm + 0.5f, C), b = DesertAudioMath.WarnGain(C.Calm + 2.4f, C);
            Assert.Less(a, b); Assert.Greater(b, 0.8f);
            Assert.AreEqual(0f, DesertAudioMath.WarnGain(C.Calm + C.Warn + 0.1f, C));
            Assert.AreEqual(1f, DesertAudioMath.BlowGain(C.Calm + C.Warn + 0.5f * C.Blow, C), 1e-4f);
            Assert.AreEqual(0f, DesertAudioMath.BlowGain(1f, C));
        }

        [Test]
        public void Gust_BedNeverSilentAndPeaksInGust()
        {
            for (float t = 0f; t < 22f; t += 0.1f) Assert.That(DesertAudioMath.BedGain(t, C), Is.InRange(0.4f, 1f));
            Assert.AreEqual(1f, DesertAudioMath.BedGain(C.Calm + C.Warn + 0.5f * C.Blow, C), 1e-4f);
        }

        [Test]
        public void Gust_WarnStartedOncePerCycleAndNotOnJumps()
        {
            int n = 0; float prev = 0f;
            for (float t = 0.02f; t < 44f; t += 0.02f) { if (DesertAudioMath.WarnStarted(prev, t, C)) n++; prev = t; }
            Assert.AreEqual(4, n);
            Assert.IsFalse(DesertAudioMath.WarnStarted(0f, 3.5f, C), "a big jump (network snap) is not a start");
        }

        [Test]
        public void Axis_ClampsToZone()
        {
            Assert.AreEqual(0f, DesertAudioMath.AxisZ(-30f, 108f)); Assert.AreEqual(40f, DesertAudioMath.AxisZ(40f, 108f)); Assert.AreEqual(108f, DesertAudioMath.AxisZ(300f, 108f));
        }

        [Test]
        public void Slab_GrindAndSettleCues()
        {
            Assert.AreEqual(0f, DesertAudioMath.GrindGain(1f, 1f, 0.07f));
            Assert.Greater(DesertAudioMath.GrindGain(1f, 0.95f, 0.07f), 0.9f);   // levelling at 0.7/s
            Assert.IsTrue(DesertAudioMath.SlabSettled(0.89f, 0.91f));
            Assert.IsTrue(DesertAudioMath.SlabSettled(0.11f, 0.09f));
            Assert.IsFalse(DesertAudioMath.SlabSettled(0.5f, 0.52f));
        }

        [Test]
        public void Wheel_PhaseCuesAndRoll()
        {
            var P = WheelChaseRules.Phase.Armed;
            Assert.AreEqual(DesertAudioMath.WheelCue.Start, DesertAudioMath.Cue(P, WheelChaseRules.Phase.Rolling));
            Assert.AreEqual(DesertAudioMath.WheelCue.Hit, DesertAudioMath.Cue(WheelChaseRules.Phase.Rolling, WheelChaseRules.Phase.Diverting));
            Assert.AreEqual(DesertAudioMath.WheelCue.Crumble, DesertAudioMath.Cue(WheelChaseRules.Phase.Diverting, WheelChaseRules.Phase.Crumbling));
            Assert.AreEqual(DesertAudioMath.WheelCue.None, DesertAudioMath.Cue(WheelChaseRules.Phase.Crumbling, WheelChaseRules.Phase.Cooldown));
            Assert.AreEqual(0f, DesertAudioMath.RollGain(WheelChaseRules.Phase.Armed, 10f, 14f));
            Assert.AreEqual(1f, DesertAudioMath.RollGain(WheelChaseRules.Phase.Rolling, 20f, 14f));
            Assert.Less(DesertAudioMath.RollPitch(2f, 14f), DesertAudioMath.RollPitch(14f, 14f));
        }

        [Test]
        public void DuckAndLanding()
        {
            Assert.AreEqual(1f, DesertAudioMath.Duck(0f)); Assert.AreEqual(0.55f, DesertAudioMath.Duck(1f), 1e-5f);
            DesertAudioMath.Landing(0.1f, out float t0, out float p0); Assert.AreEqual(0f, t0); Assert.AreEqual(0f, p0);
            DesertAudioMath.Landing(3f, out float t1, out float p1); Assert.Greater(t1, 0.5f); Assert.Greater(p1, 0f);
        }
    }
}
