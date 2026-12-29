using System.Collections.Generic;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class PackageRulesTests
    {
        [Test, Category("Critical")]
        public void DeliveryIsGatedOnAllTenPackages()
        {
            int sum = 0;
            foreach (int n in PickupTuning.PerCamp) sum += n;
            Assert.AreEqual(PickupTuning.Total, sum);
            Assert.AreEqual(10, PickupTuning.Total);

            var counter = new PackageCounter();
            Assert.IsFalse(counter.CanDeliver);
            for (int i = 0; i < 9; i++) Assert.IsTrue(counter.Set(i, true));
            Assert.IsFalse(counter.CanDeliver, "nine of ten is not enough");
            Assert.AreEqual(1, counter.Missing);
            Assert.IsTrue(counter.Set(9, true));
            Assert.IsTrue(counter.CanDeliver);
            Assert.IsTrue(counter.Set(4, false), "one tumbles off");
            Assert.IsFalse(counter.CanDeliver);
            counter.Reset();
            Assert.AreEqual(0, counter.Count);
        }

        [Test]
        public void SetIsIdempotentAndRangeChecked()
        {
            var counter = new PackageCounter();
            Assert.IsTrue(counter.Set(1, true));
            Assert.IsFalse(counter.Set(1, true));
            Assert.IsFalse(counter.Set(-1, true));
            Assert.IsFalse(counter.Set(PickupTuning.Total, true));
            Assert.AreEqual(1, counter.Count);
        }

        [Test]
        public void CampsOwnTheirPackages()
        {
            Assert.AreEqual(0, PickupTuning.CampOf(0));
            Assert.AreEqual(0, PickupTuning.CampOf(2));
            Assert.AreEqual(1, PickupTuning.CampOf(3));
            Assert.AreEqual(1, PickupTuning.CampOf(6));
            Assert.AreEqual(2, PickupTuning.CampOf(7));
            Assert.AreEqual(2, PickupTuning.CampOf(9));
            Assert.AreEqual(3, PickupTuning.FirstOfCamp(1));
            Assert.AreEqual(7, PickupTuning.FirstOfCamp(2));
        }

        [Test]
        public void ObjectiveSkipsCampsWhosePackagesAreAllOnTheDeck()
        {
            Vector3 nearP1 = AmazonLayout.Checkpoints[0];
            Assert.AreEqual(0, ObjectiveMath.NearestMissing(0, nearP1));
            Assert.AreEqual(1, ObjectiveMath.NearestMissing(0b111, nearP1), "Village done: next is the closest of the rest");
            Assert.AreEqual(0, ObjectiveMath.NearestMissing(0b110, nearP1), "one Village package still missing");
            Assert.AreEqual(-1, ObjectiveMath.NearestMissing((1 << PickupTuning.Total) - 1, nearP1));
        }

        [Test]
        public void DeckSlotsAreOnTheDeckAndFillInOrder()
        {
            float h = PickupTuning.BoxSize.y;
            var taken = new List<Vector3>();
            for (int i = 0; i < DeckMath.Slots.Length; i++)
            {
                Vector3 c = DeckMath.SlotCentre(i, h);
                Assert.IsTrue(DeckMath.OnDeck(c, 0f), "slot " + i);
                int slot = DeckMath.FreeSlot(taken, h);
                Assert.AreEqual(i, slot);
                taken.Add(DeckMath.SlotCentre(slot, h));
            }

            Assert.IsFalse(DeckMath.OnDeck(new Vector3(2f, 0.4f, 0f), 0.1f));
            Assert.IsFalse(DeckMath.OnDeck(new Vector3(0f, -1f, 0f), 0.1f), "below the deck is not on it");
        }

        [Test]
        public void PilesStandBesideTheTrackAndGorgeIsLost()
        {
            for (int p = 0; p < PickupTuning.Total; p++)
            {
                Vector3 s = PilePlacement.SlotPosition(p);
                Assert.IsTrue(AmazonLayout.NearestTrack(new Vector2(s.x, s.z), 12f, out float d, out _), "pile " + p + " near the track");
                Assert.Greater(d, 4f, "pile " + p + " off the road surface");
            }

            Vector3 cp = AmazonLayout.Checkpoints[0];
            Assert.IsFalse(PilePlacement.IsLost(cp));
            Assert.IsTrue(PilePlacement.IsLost(cp + Vector3.down * 40f));
        }

        [Test]
        public void PileSlotsDoNotOverlapAtTheMaximumTurn()
        {
            // a box turned 25 degrees has a footprint half-width of w/2 (cos+sin); two boxes need their centres further apart than that sum, plus 5 cm
            float half = PickupTuning.BoxSize.x * 0.5f * (Mathf.Cos(25f * Mathf.Deg2Rad) + Mathf.Sin(25f * Mathf.Deg2Rad));
            for (int camp = 0; camp < PickupTuning.PerCamp.Length; camp++)
            {
                int first = PickupTuning.FirstOfCamp(camp);
                for (int a = 0; a < PickupTuning.PerCamp[camp]; a++)
                for (int b = a + 1; b < PickupTuning.PerCamp[camp]; b++)
                {
                    if (first + a == PilePlacement.StarterPackage || first + b == PilePlacement.StarterPackage) continue;
                    Vector3 d = PilePlacement.SlotPosition(first + a) - PilePlacement.SlotPosition(first + b);
                    Assert.Greater(d.magnitude, 2f * half + 0.05f, "camp " + camp + " slots " + a + "/" + b + " too close");
                }
            }
        }

        [Test]
        public void DwellHookNeedsASlowCar()
        {
            var dwell = new PickupDwell();
            bool done = false;
            for (int i = 0; i < 200 && !done; i++) done = dwell.Step(true, 5f, 0.02f);
            Assert.IsFalse(done);
            for (int i = 0; i < 100 && !done; i++) done = dwell.Step(true, 0.5f, 0.02f);
            Assert.IsTrue(done);
        }
    }
}
