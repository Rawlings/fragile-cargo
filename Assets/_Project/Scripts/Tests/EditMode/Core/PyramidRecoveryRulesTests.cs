using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>Pure rules for the railing-less pyramid: falls inside the footprint are the descent, cut-off players on foot are carried to the rig.</summary>
    public class PyramidRecoveryRulesTests
    {
        private static Vector3 OnSurface(float r, float th, float lift = 0.5f)
        {
            Vector2 q = PyramidLayout.PointAt(r, th);
            return new Vector3(q.x, PyramidLayout.Height(q.x, q.y) + lift, q.y);
        }

        [Test]
        public void ChainedDropsNeverTripTheFallRule()
        {
            // a rig tumbling from the summit lap to the last terrace: the baseline follows it down, so HasFallen never fires on any terrace
            float safeY = PyramidLayout.SummitY;
            for (int lap = 0; lap < PyramidLayout.Laps; lap++)
            {
                Vector3 p = OnSurface(PyramidLayout.RTop + PyramidLayout.Step * (lap + 0.7f) + PyramidLayout.Step * 0.25f, 1.0f);
                Assert.IsTrue(PyramidRecoveryRules.InDescent(p), "lap " + lap);
                safeY = PyramidRecoveryRules.SafeY(p, safeY);
                Assert.IsFalse(RecoveryRules.HasFallen(p, -15f, safeY, PyramidLayout.Height(p.x, p.z)), "lap " + lap);
            }

            // without the rule the old baseline would have fired well before the bottom
            Vector3 bottom = OnSurface(PyramidLayout.RTop + PyramidLayout.Step * 9.5f, 1.0f);
            Assert.IsTrue(RecoveryRules.HasFallen(bottom, -15f, PyramidLayout.SummitY, float.NaN));
        }

        [Test]
        public void ARigFallingThroughTheSurfaceOrOutsideTheFootprintIsStillAFall()
        {
            Vector3 under = OnSurface(30f, 1f, -6f);
            Assert.IsFalse(PyramidRecoveryRules.InDescent(under));
            Vector3 far = new Vector3(PyramidLayout.Center.x + 400f, 0f, PyramidLayout.Center.y);
            Assert.IsFalse(PyramidRecoveryRules.InDescent(far));
            Assert.AreEqual(77f, PyramidRecoveryRules.SafeY(far, 77f));
            Assert.IsFalse(PyramidRecoveryRules.InDescent(new Vector3(float.NaN, 0f, 0f)));
        }

        [Test]
        public void PlayerWhoWalksOffTheSummitIsCutOffAndRescuedAfterTheDelay()
        {
            Vector3 rig = OnSurface(0f, 0f, 1f);
            Vector3 player = OnSurface(PyramidLayout.RTop + PyramidLayout.Step * 3.5f, 2f);   // three terraces down
            Assert.IsTrue(PyramidRecoveryRules.IsCutOffOnFoot(player, rig));
            Assert.IsFalse(PyramidRecoveryRules.IsCutOffOnFoot(rig + new Vector3(3f, 0f, 2f), rig), "standing next to the rig is fine");

            float t = 0f; bool fired = false; float at = -1f;
            for (float s = 0f; s < 6f && !fired; s += 0.1f) { fired = PyramidRecoveryRules.Tick(ref t, 0.1f, true, false); at = s; }
            Assert.IsTrue(fired);
            Assert.AreEqual(PyramidRecoveryTuning.FootCutOffSeconds, at, 0.25f);
        }

        [Test]
        public void TheRagdollPlaysOutFirstAndAGetUpResetsNothing()
        {
            float t = 0f;
            for (int i = 0; i < 100; i++) Assert.IsFalse(PyramidRecoveryRules.Tick(ref t, 0.1f, true, true), "limp: no carry yet");
            Assert.IsFalse(PyramidRecoveryRules.Tick(ref t, 0.1f, true, false));
            Assert.IsFalse(PyramidRecoveryRules.Tick(ref t, 0.1f, false, false), "back near the rig resets");
            Assert.AreEqual(0f, t);
        }

        [Test]
        public void PlayerOnOtherTerraceOfTheRigOnTheGroundIsNotCutOff()
        {
            Vector3 rig = new Vector3(PyramidLayout.Center.x + 400f, PyramidLayout.GroundY, PyramidLayout.Center.y);
            Vector3 player = rig + new Vector3(10f, 0f, 0f);
            Assert.IsFalse(PyramidRecoveryRules.IsCutOffOnFoot(player, rig), "neither on the pyramid: rule is dormant");
        }
    }
}
