using FragileCargo.Core;
using FragileCargo.Core.Slapstick;
using NUnit.Framework;

namespace FragileCargo.Tests.Core
{
    public sealed class RoadJobRulesTests
    {
        private const float One = 3.5f, Bonus = 0.7f;

        [Test]
        public void NobodyWorkingMeansNoProgress()
        {
            Assert.AreEqual(0f, BranchRules.Rate(0, One, Bonus));
            Assert.AreEqual(0.4f, BranchRules.Advance(0.4f, 0, 1f, One, Bonus), 1e-5f);
        }

        [Test]
        public void OneRiderClearsInTheConfiguredTime_MoreHandsAreFasterWithDiminishingReturns()
        {
            Assert.AreEqual(One, BranchRules.SecondsLeft(0f, 1, One, Bonus), 1e-4f);
            float two = BranchRules.SecondsLeft(0f, 2, One, Bonus), three = BranchRules.SecondsLeft(0f, 3, One, Bonus);
            Assert.Less(two, One);
            Assert.Less(three, two);
            Assert.Greater(two, One / 2f, "two riders are not twice as fast");
            Assert.AreEqual(BranchRules.SecondsLeft(0f, 4, One, Bonus), BranchRules.SecondsLeft(0f, 9, One, Bonus), 1e-4f, "hands are capped at four");
        }

        [Test]
        public void AdvanceReachesExactlyOneAndStaysThere()
        {
            float p = 0f;
            for (int i = 0; i < 400; i++) p = BranchRules.Advance(p, 1, 0.02f, One, Bonus);
            Assert.AreEqual(1f, p);
            Assert.AreEqual(1f, BranchRules.Advance(p, 3, 5f, One, Bonus));
        }

        [Test]
        public void PileShrinksWhileWorkedAndVanishesWhenDone()
        {
            Assert.AreEqual(1f, BranchRules.PileScale(0f), 1e-5f);
            Assert.Less(BranchRules.PileScale(0.5f), BranchRules.PileScale(0.1f));
            Assert.Greater(BranchRules.PileScale(0.99f), 0f);
            Assert.AreEqual(0f, BranchRules.PileScale(1f));
        }

        [Test]
        public void ShippedPileLeavesALaneAHitchedRigFits_SoNoDriverIsLockedOut()
        {
            // road 10 m wide (AmazonLayout.TrackWidth), pile 5.2 m wide hugging one verge; the rig (bus 3.3 + trailer 3.1 -> widest 3.3) plus 1 m margin
            Assert.IsTrue(BranchRules.SoloPassable(10f, 5.2f, 3.3f, 1f));
            Assert.AreEqual(4.8f, BranchRules.FreeLane(10f, 5.2f), 1e-4f);
            Assert.IsFalse(BranchRules.SoloPassable(10f, 8f, 3.3f, 1f), "a pile this wide would be a lock");
            Assert.AreEqual(2.4f, BranchRules.PileCentreLat(5f, 5.2f, 1f), 1e-4f);
            Assert.AreEqual(-2.4f, BranchRules.PileCentreLat(5f, 5.2f, -1f), 1e-4f);
        }

        [Test]
        public void OnlyDeepMudCountsAsABog_AndTheCrewShoveDigsItOut()
        {
            Assert.AreEqual(0f, MudRules.BogSoftness(0.1f, 0.22f, 0.95f), "ordinary road mud is not a bog");
            Assert.AreEqual(0.95f, MudRules.BogSoftness(0.23f, 0.22f, 0.95f), 1e-5f);
            Assert.AreEqual(0.6f, MudRules.Relief(0.2f, 0.6f), 1e-5f);
            Assert.AreEqual(0.5f, MudRules.Relief(0.5f, 0f), 1e-5f, "mount relief still works without a crew");
            Assert.AreEqual(1f, MudRules.Relief(2f, 0f));
            // two pushers (shipped 0.3 each, cap 0.75) take 60 % of a wallow's drag away; the bog timer still fires for a powered, crawling bus in it
            float relief = MudRules.Relief(0f, PushRules.SandRelief(2, 0.3f, 0.75f));
            Assert.AreEqual(0.6f, relief, 1e-5f);
            float held = 0f;
            for (int i = 0; i < 100; i++) held = PushRules.BogTimer(held, MudRules.BogSoftness(0.23f, 0.22f, 0.95f), 0.4f, 1f, 0.02f, 0.55f, 1.2f);
            Assert.GreaterOrEqual(held, 1.5f);
        }
    }
}
