using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.VehiclePhysics.Tests
{
    public class FallRuleTests
    {
        [Test]
        public void RecoversBelowTheKillHeightOnly()
        {
            Assert.IsFalse(FallRule.ShouldRecover(new Vector3(0f, -14.9f, 0f), -15f));
            Assert.IsFalse(FallRule.ShouldRecover(new Vector3(0f, -15f, 0f), -15f));
            Assert.IsTrue(FallRule.ShouldRecover(new Vector3(0f, -15.1f, 0f), -15f));
            Assert.IsFalse(FallRule.ShouldRecover(new Vector3(500f, 30f, -500f), -15f), "height is all that matters");
        }

        [Test]
        public void RecoversNonFinitePositions()
        {
            Assert.IsTrue(FallRule.ShouldRecover(new Vector3(float.NaN, 0f, 0f), -15f));
            Assert.IsTrue(FallRule.ShouldRecover(new Vector3(0f, float.PositiveInfinity, 0f), -15f));
            Assert.IsTrue(FallRule.ShouldRecover(new Vector3(0f, 0f, float.NegativeInfinity), -15f));
        }
    }
}
