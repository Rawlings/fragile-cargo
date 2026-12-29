using FragileCargo.Core.Build;
using FragileCargo.VehiclePhysics.Greybox;
using NUnit.Framework;

namespace FragileCargo.VehiclePhysics.Tests
{
    public class BuildFitsBusTests
    {
        private const float Margin = 0.4f;

        [Test]
        public void PlankBridgeIsWiderThanTheBusByTheMargin()
        {
            float bus = BusBodyWidth();
            float plank = 0f;
            foreach (BuildPieceDef d in BuildConfig.Defaults()) if (d.Kind == BuildKind.PlankBridge) plank = d.Width;
            Assert.GreaterOrEqual(plank, bus + Margin - 0.001f,
                "Plank Bridge width " + plank + " m must be >= bus width " + bus + " m + " + Margin + " m margin (BuildConfig.Defaults, GreyboxVehicleBuilder.CarLayout); raise the width and DataVersion, regenerate and commit BuildConfig.asset.");
        }

        /// <summary>Drawn bus body: the wheel track plus the tyre/fender half-width each side (the 2.2 m minibus, see CarLayout).</summary>
        private static float BusBodyWidth()
        {
            GreyboxLayout l = GreyboxVehicleBuilder.CarLayout;
            return System.Math.Max(l.ChassisSize.x, 2f * l.TrackHalfWidth + 0.2f);
        }
    }
}
