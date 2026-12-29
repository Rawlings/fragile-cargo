using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.VehiclePhysics.Tests
{
    public class VehicleMathTests
    {
        [Test]
        public void SpringForce_IsZeroAtRestAndNeverNegative()
        {
            Assert.AreEqual(0f, VehicleMath.SpringForce(0.35f, 0.35f, 0.35f, 0.02f, 30000f, 3500f), 1e-4f);
            // Fully extended and extending fast: damper would pull, but a wheel cannot pull the body down.
            Assert.AreEqual(0f, VehicleMath.SpringForce(0.35f, 0.50f, 0.30f, 0.02f, 30000f, 3500f));
        }

        [Test]
        public void SpringForce_GrowsWithCompressionAndCompressionSpeed()
        {
            float still = VehicleMath.SpringForce(0.35f, 0.25f, 0.25f, 0.02f, 30000f, 3500f);
            float closing = VehicleMath.SpringForce(0.35f, 0.25f, 0.27f, 0.02f, 30000f, 3500f);
            Assert.AreEqual(3000f, still, 1e-2f);
            Assert.Greater(closing, still);
        }

        [Test]
        public void BumpStop_OnlyActsBelowItsLength()
        {
            Assert.AreEqual(0f, VehicleMath.BumpStopForce(0.1f, 0.06f, 30000f, 4f));
            Assert.AreEqual(0.02f * 30000f * 4f, VehicleMath.BumpStopForce(0.04f, 0.06f, 30000f, 4f), 1e-2f);
        }

        [Test]
        public void SteerAngle_ShrinksWithSpeed()
        {
            Assert.AreEqual(32f, VehicleMath.SteerAngleDegrees(0f, 32f, 7f, 24f), 1e-4f);
            Assert.AreEqual(7f, VehicleMath.SteerAngleDegrees(100f, 32f, 7f, 24f), 1e-4f);
            Assert.AreEqual(7f, VehicleMath.SteerAngleDegrees(-24f, 32f, 7f, 24f), 1e-4f, "reverse speed counts the same");
        }

        [Test]
        public void DriveForce_FadesToZeroAtTopSpeed()
        {
            Assert.AreEqual(4500f, VehicleMath.DriveForce(1f, 0f, 4500f, 28f, 8f), 1e-3f);
            Assert.AreEqual(0f, VehicleMath.DriveForce(1f, 28f, 4500f, 28f, 8f), 1e-3f);
            Assert.AreEqual(0f, VehicleMath.DriveForce(1f, 40f, 4500f, 28f, 8f), 1e-3f, "above top speed never pushes harder");
        }

        [Test]
        public void DriveForce_ReverseUsesReverseTopSpeedAndOpposingMotionGetsFullForce()
        {
            Assert.AreEqual(-4500f, VehicleMath.DriveForce(-1f, 0f, 4500f, 28f, 8f), 1e-3f);
            Assert.AreEqual(0f, VehicleMath.DriveForce(-1f, -8f, 4500f, 28f, 8f), 1e-3f);
            Assert.AreEqual(4500f, VehicleMath.DriveForce(1f, -20f, 4500f, 28f, 8f), 1e-3f, "throttle against backward roll is not faded");
            Assert.AreEqual(0f, VehicleMath.DriveForce(0f, 5f, 4500f, 28f, 8f));
        }

        [Test]
        public void BrakeForce_OpposesMotionAndCannotReverseVelocityInOneStep()
        {
            Assert.Less(VehicleMath.BrakeForce(1f, 10f, 3000f, 300f, 0.02f), 0f);
            Assert.Greater(VehicleMath.BrakeForce(1f, -10f, 3000f, 300f, 0.02f), 0f);
            // 0.01 m/s * 300 kg / 0.02 s = 150 N is all that is needed to stop; brake must not apply 3000 N.
            Assert.AreEqual(-150f, VehicleMath.BrakeForce(1f, 0.01f, 3000f, 300f, 0.02f), 1e-3f);
            Assert.AreEqual(0f, VehicleMath.BrakeForce(1f, 0f, 3000f, 300f, 0.02f));
        }

        [Test]
        public void FrictionCircle_ScalesCombinedForceButKeepsDirection()
        {
            float lon = 3000f, lat = 4000f;
            VehicleMath.LimitToFrictionCircle(ref lon, ref lat, 2500f);
            Assert.AreEqual(2500f, Mathf.Sqrt(lon * lon + lat * lat), 1e-2f);
            Assert.AreEqual(3f / 4f, lon / lat, 1e-4f);

            lon = 100f; lat = 100f;
            VehicleMath.LimitToFrictionCircle(ref lon, ref lat, 2500f);
            Assert.AreEqual(100f, lon);
            Assert.AreEqual(100f, lat);
        }

        [Test]
        public void LateralForce_OpposesSlideAndScalesWithResponse()
        {
            float full = VehicleMath.LateralForce(1f, 300f, 0.02f, 1f);
            float half = VehicleMath.LateralForce(1f, 300f, 0.02f, 0.5f);
            Assert.AreEqual(-15000f, full, 1e-2f);
            Assert.AreEqual(full * 0.5f, half, 1e-2f);
            Assert.AreEqual(0f, VehicleMath.LateralForce(0f, 300f, 0.02f, 1f));
        }

        [Test]
        public void AntiRoll_IsAntisymmetric()
        {
            float left = VehicleMath.AntiRollForceLeft(0.1f, 0.02f, 9000f);
            Assert.AreEqual(0.08f * 9000f, left, 1e-3f);
            Assert.AreEqual(-VehicleMath.AntiRollForceLeft(0.02f, 0.1f, 9000f), left, 1e-3f);
        }

        [Test]
        public void StaticCompressionAndDampingRatio_MatchHandCalculation()
        {
            Assert.AreEqual(1200f * 9.81f / (4f * 30000f), VehicleMath.StaticCompression(1200f, 4, 30000f), 1e-5f);
            // c / (2 sqrt(k m)) = 3500 / (2 * sqrt(30000 * 300)) = 0.583
            Assert.AreEqual(0.583f, VehicleMath.DampingRatio(1200f, 4, 30000f, 3500f), 1e-3f);
        }

        [Test]
        public void IsFinite_RejectsNaNAndInfinity()
        {
            Assert.IsFalse(VehicleMath.IsFinite(float.NaN));
            Assert.IsFalse(VehicleMath.IsFinite(new Vector3(0f, float.PositiveInfinity, 0f)));
            Assert.IsTrue(VehicleMath.IsFinite(new Vector3(1f, -2f, 3f)));
        }
    }
}
