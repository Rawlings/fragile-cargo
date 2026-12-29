using FragileCargo.Core.Level;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    /// <summary>Big Jump: the solo girder top meets the kicker and the far deck within 0.15 m at both ends (a 1.2 m step wedged the rig, 2026-12-18).</summary>
    public class BigJumpGeometryTests
    {
        [Test]
        public void GirderMeetsKickerAndFarDeck()
        {
            Assert.AreEqual(BigJumpGeometry.KickerLipTop, BigJumpGeometry.GirderTopAt(BigJumpGeometry.KickerEndS), BigJumpGeometry.GirderMaxStep);
            Assert.AreEqual(BigJumpGeometry.FarDeckTop, BigJumpGeometry.GirderTopAt(BigJumpGeometry.FarDeckNearS), BigJumpGeometry.GirderMaxStep);
        }

        [Test]
        public void GirderFollowsTheMeasuredKickerLip()
        {
            foreach (float lip in new[] { 1.5f, 1.83f, 2.0f })
            {
                Assert.AreEqual(lip, BigJumpGeometry.GirderTopAtFor(lip, BigJumpGeometry.KickerEndS), 0.001f);
                Assert.AreEqual(BigJumpGeometry.FarDeckTop, BigJumpGeometry.GirderTopAtFor(lip, BigJumpGeometry.FarDeckNearS), 0.001f);
                Assert.Less(BigJumpGeometry.GirderSlopeFor(lip), 0.3f);
            }

            Assert.AreEqual(BigJumpGeometry.GirderSlope, BigJumpGeometry.GirderSlopeFor(BigJumpGeometry.KickerLipTop), 1e-5f);
        }

        [Test]
        public void GapIsShorterThanTheJunkerBridges()
        {
            Assert.Less(BigJumpGeometry.Gap, BigJumpGeometry.MaxGap);
            Assert.Less(BigJumpGeometry.Gap, 4.0f);
            Assert.AreEqual(0.1f, BigJumpGeometry.KickerLipTop - BigJumpGeometry.FarDeckTop, 0.01f, "landing drop off the lip (lip 1.5, far deck 1.4)");
            Assert.AreEqual(BigJumpGeometry.FarDeckNearS, BigJumpGeometry.FarDeckCentreS - 3.5f, 0.001f);
        }

        [Test]
        public void GirderIsAWalkPaceRampNotACliff()
        {
            Assert.Less(BigJumpGeometry.GirderSlope, 0.3f, "tan(17 deg)");
            Assert.Greater(BigJumpGeometry.GirderLength, BigJumpGeometry.GirderRun);
        }
    
        [Test]
        public void DeckIsAWalkPaceRampForAnyPlausibleToeHeight()
        {
            foreach (float toe in new[] { -0.4f, 0f, 0.3f }) Assert.IsTrue(BigJumpGeometry.DeckFits(toe, BigJumpGeometry.KickerLipTop), "toe " + toe);
            Assert.AreEqual(BigJumpGeometry.KickerLipTop, BigJumpGeometry.DeckTopAt(0f, BigJumpGeometry.KickerLipTop, BigJumpGeometry.KickerEndS), 0.001f, "the deck meets the lip");
            Assert.AreEqual(BigJumpGeometry.DeckToeS + BigJumpGeometry.DeckLength, BigJumpGeometry.KickerEndS, 0.001f);
            Assert.Less(BigJumpGeometry.DeckGrade(0f, BigJumpGeometry.KickerLipTop), 0.17f, "nominal 9 degrees");
        }

        [Test]
        public void PitIsWideEnoughToTurnARigRoundAndTheDeckHasHeadroomOverIt()
        {
            float pitLen = BigJumpGeometry.FarDeckNearS - BigJumpGeometry.PitNearS;
            Assert.GreaterOrEqual(pitLen, 8f, "a pit floor 8 m long (5 m under the cantilever + the 3 m gap)");
            Assert.Greater(BigJumpGeometry.DeckTopAt(0f, BigJumpGeometry.KickerLipTop, BigJumpGeometry.PitNearS) + FragileCargo.Core.Level.SlapstickTerrain.TrenchDepth - 0.5f, 3f, "headroom under the deck at the pit edge");
        }
    }
}
