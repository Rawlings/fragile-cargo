using FragileCargo.Core.Build;
using FragileCargo.Core.Level;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public sealed class RouteBeatsTests
    {
        [Test] public void ZipRopeIsLegalAndAffordable()
        {
            Assert.AreEqual(RopeVerdict.None, RouteBeats.ZipVerdict);
            Assert.LessOrEqual(RouteBeats.ZipCost, RouteBeats.ZipRopeCount);
            Assert.Greater(RouteBeats.ZipHighEnd.y, RouteBeats.ZipLowEnd.y);
        }

        [Test] public void TowRopeIsLegalAndInReach()
        {
            Assert.AreEqual(RopeVerdict.None, RouteBeats.TowVerdict);
            Assert.LessOrEqual(RouteBeats.TowSpanWorst, RopeMath.MaxSpan);
            Assert.LessOrEqual(RopeMath.Cost(RopeKind.TowLine, RouteBeats.TowSpanWorst), RouteBeats.TowRopeCount);
        }

        [Test] public void SinkLeavesAFirmLane()
        {
            Assert.IsTrue(RouteBeats.InSink(RouteBeats.SinkStart + 2f, 0f));
            Assert.IsFalse(RouteBeats.InSink(RouteBeats.SinkStart + 2f, RouteBeats.SinkLatB + 0.5f));
            Assert.Less(RouteBeats.SinkLatB, 5.3f);
        }

        [Test] public void HintLatchesWithHysteresis()
        {
            Assert.IsTrue(RouteBeats.HintActive(RouteBeats.HintRadius - 1f, false));
            Assert.IsFalse(RouteBeats.HintActive(RouteBeats.HintRadius + 1f, false));
            Assert.IsTrue(RouteBeats.HintActive(RouteBeats.HintRadius + 1f, true));
            Assert.IsFalse(RouteBeats.HintActive(RouteBeats.HintRadius + 10f, true));
        }

        [Test] public void NewBeatsDoNotOverlapExistingZones()
        {
            foreach (var a in new[] { RouteBeats.TowName, RouteBeats.ZipName })
            {
                var p = ChallengeZones.Get(a);
                foreach (var q in ChallengeZones.Challenges)
                    if (q.Name != a) Assert.IsTrue(p.S + p.Length + 20f < q.S || q.S + q.Length + 20f < p.S, a + " overlaps " + q.Name);
            }
        }
    }
}
