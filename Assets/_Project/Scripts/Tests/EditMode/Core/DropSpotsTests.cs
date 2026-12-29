using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class DropSpotsTests
    {
        [Test]
        public void OpenGround_UsesTheDrawnCarryPoint()
        {
            Assert.AreEqual(0, DropSpots.Choose(Vector3.zero, 0f, p => false));
        }

        [Test]
        public void CarryPointBlocked_FallsBackBehindTheCarrier()
        {
            Vector3 carry = DropSpots.Candidate(0, Vector3.zero, 0f);
            int i = DropSpots.Choose(Vector3.zero, 0f, p => (p - carry).sqrMagnitude < 0.01f);
            Assert.AreEqual(1, i);
            Assert.Less(DropSpots.Candidate(1, Vector3.zero, 0f).z, 0f, "behind = opposite the facing");
        }

        [Test]
        public void EverySpotBlocked_RefusesTheDrop()
        {
            Assert.AreEqual(-1, DropSpots.Choose(Vector3.zero, 90f, p => true));
        }

        [Test]
        public void ForcedDrop_NeverRefuses()
        {
            int i = DropSpots.Choose(Vector3.zero, 90f, p => true, true);
            Assert.AreEqual(DropSpots.AboveHeadIndex, i);
            Assert.Greater(DropSpots.Candidate(i, Vector3.zero, 90f).y, 1.7f, "above the carrier, not in the wall");
        }

        [Test]
        public void NoCandidateIsAboveTheHead()
        {
            for (int i = 0; i < DropSpots.Count; i++)
                Assert.Less(DropSpots.Candidate(i, Vector3.zero, 37f).y + PickupTuning.BoxSize.y * 0.5f, 1.75f);
        }

        [Test]
        public void CarryPointStaysInFrontOfTheChest()
        {
            Assert.Greater(PickupTuning.CarryOffset.z - PickupTuning.BoxSize.z * 0.5f, 0.1f, "back face clears the body");
        }
    }
}
