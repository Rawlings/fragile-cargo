using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class PushRulesTests
    {
        private static Pusher At(float dist, Vector3 dir) => new Pusher(dir, dist, Vector3.forward);

        [Test]
        public void ForcesFromNearbyPushersAddUp()
        {
            var ps = new[] { At(0.5f, Vector3.forward), At(0.8f, Vector3.forward), At(1f, Vector3.forward) };
            Vector3 f = PushRules.Sum(ps, 3, 1000f, 10000f, 1.4f, 0.5f);
            Assert.AreEqual(3000f, f.z, 0.01f);
            Assert.AreEqual(0f, f.y, 0.001f);
        }

        [Test]
        public void FarOrWrongWayPushersAddNothingAndTheCrowdIsCapped()
        {
            var ps = new[] { At(3f, Vector3.forward), At(0.5f, Vector3.back), At(0.5f, Vector3.forward), At(0.5f, Vector3.forward), At(0.5f, Vector3.forward) };
            Assert.AreEqual(2500f, PushRules.Sum(ps, 5, 1000f, 2500f, 1.4f, 0.5f).magnitude, 0.01f);
            Assert.AreEqual(0f, PushRules.Sum(ps, 2, 1000f, 2500f, 1.4f, 0.5f).magnitude, 0.01f);
        }

        [Test]
        public void SandReliefGrowsPerPusherAndIsCapped()
        {
            Assert.AreEqual(0f, PushRules.SandRelief(0, 0.3f, 0.75f), 1e-4f);
            Assert.AreEqual(0.3f, PushRules.SandRelief(1, 0.3f, 0.75f), 1e-4f);
            Assert.AreEqual(0.6f, PushRules.SandRelief(2, 0.3f, 0.75f), 1e-4f);
            Assert.AreEqual(0.75f, PushRules.SandRelief(3, 0.3f, 0.75f), 1e-4f);
        }

        [Test]
        public void BogTimerFillsOnlyWhenStuckInDeepSandUnderPowerAndDrainsFast()
        {
            float t = 0f;
            for (int i = 0; i < 100; i++) t = PushRules.BogTimer(t, 0.9f, 0.4f, 1f, 0.02f, 0.55f, 1.2f);
            Assert.AreEqual(2f, t, 1e-3f);
            Assert.AreEqual(2f, PushRules.BogTimer(2f, 0.2f, 0.4f, 1f, 0f, 0.55f, 1.2f), 1e-4f); // dt 0: unchanged
            Assert.AreEqual(1.98f, PushRules.BogTimer(2f, 0.2f, 0.4f, 1f, 0.01f, 0.55f, 1.2f), 1e-4f); // firm ground drains at 2x
            Assert.AreEqual(0f, PushRules.BogTimer(0.01f, 0.9f, 5f, 1f, 0.5f, 0.55f, 1.2f), 1e-4f);   // moving freely: never bogged
            Assert.AreEqual(0f, PushRules.BogTimer(0f, 0.9f, 0.1f, 0f, 0.5f, 0.55f, 1.2f), 1e-4f);    // no throttle: parked, not bogged
        }

        [Test]
        public void ParkedBusInSandNeverGetsBogged()
        {
            float t = 0f;
            for (int i = 0; i < 1000; i++) t = PushRules.BogTimer(t, 1f, 0f, 0f, 0.02f, 0.55f, 1.2f); // deep sand, stopped, no throttle, 20 s
            Assert.AreEqual(0f, t, 1e-5f);
        }
    }
}
