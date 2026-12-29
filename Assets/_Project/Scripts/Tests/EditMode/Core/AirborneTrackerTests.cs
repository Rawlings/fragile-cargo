using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class AirborneTrackerTests
    {
        [Test]
        public void StandingStillNeverAirborne()
        {
            var t = new AirborneTracker();
            for (int i = 0; i < 300; i++) Assert.IsFalse(t.Step(false, Vector3.zero, 0.016f));
        }

        [Test]
        public void OneFrameGroundLossIsIgnored()
        {
            var t = new AirborneTracker();
            t.Step(false, Vector3.zero, 0.016f);
            Assert.IsFalse(t.Step(true, Vector3.zero, 0.016f));
            Assert.IsFalse(t.Step(false, Vector3.zero, 0.016f));
        }

        [Test]
        public void SustainedAirIsAirborneThenLandsImmediately()
        {
            var t = new AirborneTracker();
            bool air = false;
            for (int i = 0; i < 10; i++) air = t.Step(true, new Vector3(0, i * 0.1f, 0), 0.016f);
            Assert.IsTrue(air);
            Assert.IsFalse(t.Step(false, Vector3.zero, 0.016f));
        }

        [Test]
        public void TeleportResetsEvenWhileSignalIsHigh()
        {
            var t = new AirborneTracker();
            for (int i = 0; i < 10; i++) t.Step(true, Vector3.zero, 0.016f);
            Assert.IsFalse(t.Step(true, new Vector3(0, 50f, 0), 0.016f)); // respawn / platform snap
        }
    }
}
