using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public sealed class RiverRideTests
    {
        [Test]
        public void FallingInTheRiverRespawnsAndDockedFinishIsReachable()
        {
            Assert.IsTrue(RecoveryRules.IsInRiver(new Vector3(RiverRide.DockX, -1.5f, RiverRide.DockPoint.z), AmazonLayout.WaterY), "feet under the river surface");
            Assert.IsFalse(RecoveryRules.IsInRiver(new Vector3(RiverRide.DockX, 1f, RiverRide.DockPoint.z), AmazonLayout.WaterY), "standing on the deck");
            Assert.IsTrue(RiverRide.InFinishArea(new Vector3(RiverRide.DockX, 1f, RiverRide.DockPoint.z)), "crate on the docked deck");
            Assert.IsTrue(RiverRide.InFinishArea(new Vector3(RiverRide.DockX, 1f, RiverRide.PierNoseZ - 2f)), "crate on the pier");
            Assert.IsTrue(RiverRide.InFinishArea(new Vector3(RiverRide.PadCentre.x, 1f, RiverRide.PadCentre.z)), "the pad centre");
            Assert.IsFalse(RiverRide.InFinishArea(new Vector3(RiverRide.DockX, 1f, RiverRide.DockPoint.z + 40f)), "far upstream is not the finish");
        }

        [Test]
        public void CourseIsLongEnoughAndHeadsForTheDock()
        {
            Vector3 p = new Vector3(0f, 0f, -59f);
            float t = 0f, minDock = 1e9f;
            for (; t < 400f; t += 0.1f)
            {
                Vector3 f = RiverRide.Flow(p, 2f, 0.12f, 1.9f, 3f);
                p += f * 0.1f;
                float d = new Vector2(p.x - RiverRide.DockPoint.x, p.z - RiverRide.DockPoint.z).magnitude;
                minDock = Mathf.Min(minDock, d);
                if (d < RiverRide.CaptureRadius) break;
            }

            TestContext.WriteLine("ride time " + t + " s, edgeZ " + RiverRide.EdgeZ + " dock " + RiverRide.DockPoint + " pad " + RiverRide.PadCentre + " whirl " + RiverRide.WhirlCentre);
            Assert.Less(minDock, RiverRide.CaptureRadius, "the current never reaches the dock");
            Assert.Greater(t, 55f, "ride too short");
            Assert.Less(t, 110f, "ride too long");
        }

        [Test]
        public void RideStaysInTheWater()
        {
            Vector3 p = new Vector3(0f, 0f, -59f);
            for (int i = 0; i < 1500; i++)
            {
                p += RiverRide.Flow(p, 2f, 0.12f, 1.9f, 3f) * 0.1f;
                if (p.x < RiverRide.LandX - 40f)
                    Assert.Less(Mathf.Abs(p.z - AmazonHeight.RiverCenterAt(p.x)), AmazonHeight.RiverHalfAt(p.x, 1f) - 6f, "left the river at x=" + p.x);
            }
        }
    }
}
