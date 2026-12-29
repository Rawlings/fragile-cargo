using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class RouteClearanceTests
    {
        [Test]
        public void EnvelopeCoversWorstCaseAndMargins()
        {
            Assert.GreaterOrEqual(RouteClearance.EnvelopeWidthAt(0.5f), 2.6f);
            Assert.GreaterOrEqual(RouteClearance.EnvelopeHeightAt(0.5f), 3.9f);
            Assert.AreEqual(RouteClearance.EnvelopeWidthAt(1.65f) + 2.4f, RouteClearance.MinClearWidthAt(1.65f), 0.001f);
            Assert.AreEqual(RouteClearance.EnvelopeHeightAt(1.65f) + 0.6f, RouteClearance.MinClearHeightAt(1.65f), 0.001f);
        }

        [Test]
        public void BiggerBusNeedsMoreRoom()
        {
            Assert.Greater(RouteClearance.MinClearWidthAt(1.65f), RouteClearance.MinClearWidthAt(1.0f));
            Assert.Greater(RouteClearance.MinClearHeightAt(1.65f), RouteClearance.MinClearHeightAt(1.0f));
        }

        [Test]
        public void DeckWidthLeavesMinClearBetweenRails()
        {
            Assert.GreaterOrEqual(RouteClearance.DeckWidthAt(1.65f) - 2f * RouteClearance.RailThickness, RouteClearance.MinClearWidthAt(1.65f) - 0.001f);
        }
    }
}
