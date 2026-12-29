using FragileCargo.Core.Level;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class PyramidCrashRulesTests
    {
        private static readonly PyramidCrashTuning T = PyramidCrashTuning.Default;

        [Test, Category("Critical")]
        public void SevenTenMetreDropsCostAboutHalfAndNeverOneShot()
        {
            float v = PyramidCrashRules.FallSpeed(10f);
            float one = PyramidCrashRules.LandingLoss(10f, v, 3f, T);
            Assert.Greater(one, 0f);
            Assert.LessOrEqual(one, T.MaxLossPerLanding);
            float total = 7f * one;
            Assert.That(total, Is.InRange(45f, 60f), "total for seven drops");
        }

        [Test, Category("Critical")]
        public void KerbsAndSlowLandingsAreFreeAndHugeOnesAreCapped()
        {
            Assert.AreEqual(0f, PyramidCrashRules.LandingLoss(1f, 20f, 0f, T));
            Assert.AreEqual(0f, PyramidCrashRules.LandingLoss(10f, 4f, 0f, T));
            Assert.AreEqual(T.MaxLossPerLanding, PyramidCrashRules.LandingLoss(40f, 50f, 20f, T), 1e-4f);
            Assert.AreEqual(0f, PyramidCrashRules.LandingLoss(10f, float.NaN, 0f, T));
        }

        [Test, Category("Critical")]
        public void CooldownMakesABounceOneLanding()
        {
            var g = new PyramidLandingGate();
            float v = PyramidCrashRules.FallSpeed(10f);
            Assert.Greater(g.Land(10f, 10f, v, 0f, T), 0f);
            Assert.AreEqual(0f, g.Land(10.5f, 10f, v, 0f, T));
            Assert.Greater(g.Land(10f + T.CooldownSeconds + 0.01f, 10f, v, 0f, T), 0f);
        }

        [Test, Category("Critical")]
        public void RagdollAndParapetThresholds()
        {
            Assert.IsFalse(PyramidCrashRules.ShouldRagdoll(PyramidCrashRules.FallSpeed(3f), T));
            Assert.IsTrue(PyramidCrashRules.ShouldRagdoll(PyramidCrashRules.FallSpeed(10f), T));
            Assert.IsFalse(PyramidCrashRules.ParapetBursts(3f, T));
            Assert.IsTrue(PyramidCrashRules.ParapetBursts(9f, T));
        }
    }
}
