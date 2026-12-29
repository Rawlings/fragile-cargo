using FragileCargo.Core.Level;
using NUnit.Framework;

namespace FragileCargo.Tests.Core
{
    public sealed class DesertZoneGradeTests
    {
        [Test]
        public void EveryZoneHasARowAndEdgesBlendContinuously()
        {
            Assert.AreEqual(System.Enum.GetValues(typeof(DesertBiomes.Zone)).Length, DesertBiomes.EdgeControl.Length + 1);
            for (int e = 0; e < DesertBiomes.EdgeControl.Length; e++)
            {
                float edge = DesertBiomes.Edge(e);
                var lo = DesertZoneGradeTable.At(edge - 131f); var mid = DesertZoneGradeTable.At(edge); var hi = DesertZoneGradeTable.At(edge + 131f);
                var a = DesertZoneGradeTable.Row((DesertBiomes.Zone)e); var b = DesertZoneGradeTable.Row((DesertBiomes.Zone)(e + 1));
                Assert.AreEqual(a.Exposure, lo.Exposure, 1e-4f); Assert.AreEqual(b.Exposure, hi.Exposure, 1e-4f);
                Assert.AreEqual((a.Saturation + b.Saturation) * 0.5f, mid.Saturation, 1e-3f);
                // no jump bigger than the whole row difference over 10 m
                var p = DesertZoneGradeTable.At(edge - 5f); var q = DesertZoneGradeTable.At(edge + 5f);
                Assert.Less(System.Math.Abs(p.Saturation - q.Saturation), System.Math.Abs(a.Saturation - b.Saturation) * 0.1f + 1e-3f);
            }
        }

        [Test]
        public void GradeStaysInSaneRanges()
        {
            for (float s = 0f; s < DesertLayout.TrackLength; s += 50f)
            {
                var g = DesertZoneGradeTable.At(s);
                Assert.That(g.Exposure, Is.InRange(-0.6f, 0.4f)); Assert.That(g.Saturation, Is.InRange(-40f, 5f)); Assert.That(g.SunScale, Is.InRange(0.6f, 1.2f)); Assert.That(g.Bloom, Is.InRange(0.15f, 1.2f));
            }
        }

        [Test]
        public void OasisKeepsTheSunDiscCrispWithoutDarkeningTheGround()
        {
            var o = DesertZoneGradeTable.Row(DesertBiomes.Zone.Oasis);
            Assert.LessOrEqual(o.Bloom, 0.45f, "the oasis frame had a large white bloom round the sun disc");
            Assert.GreaterOrEqual(o.SunScale, 0.93f, "ground luma must not drop more than ~3 % from the base light");
            Assert.GreaterOrEqual(o.Exposure, -0.06f);
        }
    }
}
