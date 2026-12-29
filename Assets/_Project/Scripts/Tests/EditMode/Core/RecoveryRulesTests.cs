using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class RecoveryRulesTests
    {
        [Test]
        public void FallIsRelativeToTheLastSafeSpotNotAnAbsoluteHeight()
        {
            var high = new Vector3(0f, 80f, 0f);
            Assert.IsFalse(RecoveryRules.HasFallen(high, -15f, 90f, float.NaN), "10 m below a safe spot on a 90 m ridge is not a fall");
            Assert.IsTrue(RecoveryRules.HasFallen(high, -15f, 110f, float.NaN), "30 m below the safe spot is");
            Assert.IsTrue(RecoveryRules.HasFallen(new Vector3(0f, -16f, 0f), -15f, float.NaN, float.NaN), "the absolute floor still holds");
            Assert.IsTrue(RecoveryRules.HasFallen(new Vector3(0f, 10f, 0f), -15f, float.NaN, 40f), "30 m under the terrain");
            Assert.IsTrue(RecoveryRules.HasFallen(new Vector3(float.NaN, 0f, 0f), -15f, float.NaN, float.NaN));
        }

        [Test]
        public void RecoverPoseSitsOnTheTrackLookingAlongIt()
        {
            RecoveryRules.RecoverPose(100, out Vector3 position, out Quaternion rotation);
            int idx = 100 - RecoveryTuning.RecoverBackPoints;
            Assert.AreEqual(AmazonLayout.Track[idx].x, position.x, 0.01f);
            Assert.AreEqual(AmazonLayout.TrackElev[idx] + RecoveryTuning.RecoverLift, position.y, 0.01f);
            Vector3 f = rotation * Vector3.forward;
            Vector2 d = (AmazonLayout.Track[idx + 2] - AmazonLayout.Track[idx - 1]).normalized;
            Assert.Greater(f.x * d.x + f.z * d.y, 0.9f);
        }

        [Test]
        public void SafeSpotNeedsTheTrackLayerAndAnUprightGroundedCar()
        {
            Vector2 t = AmazonLayout.Track[50];
            var on = new Vector3(t.x, AmazonLayout.TrackElev[50] + 0.5f, t.y);
            Assert.IsTrue(RecoveryRules.IsSafeSpot(on, 1f, 4, out int idx));
            Assert.IsTrue(Mathf.Abs(idx - 50) <= 2);
            Assert.IsFalse(RecoveryRules.IsSafeSpot(on, 1f, 1, out _), "airborne");
            Assert.IsFalse(RecoveryRules.IsSafeSpot(on, 0.3f, 4, out _), "on its side");
            Assert.IsFalse(RecoveryRules.IsSafeSpot(on + Vector3.down * 30f, 1f, 4, out _), "on the terrain far below the deck");
        }

        [Test]
        public void FlippedForThreeSecondsRecovers()
        {
            var d = new StuckDetector();
            RecoveryReason r = RecoveryReason.None;
            for (int i = 0; i < 160 && r == RecoveryReason.None; i++) r = d.Step(0.02f, 0.0f, 0f, Vector3.zero);
            Assert.AreEqual(RecoveryReason.Flipped, r);
        }

        [Test]
        public void StuckNeedsThrottleAndNoMovement()
        {
            var d = new StuckDetector();
            for (int i = 0; i < 3000; i++) Assert.AreEqual(RecoveryReason.None, d.Step(0.02f, 1f, 0f, Vector3.zero), "parked without throttle is fine");
            RecoveryReason r = RecoveryReason.None;
            int steps = 0;
            while (r == RecoveryReason.None && steps < 5000) { r = d.Step(0.02f, 1f, 1f, Vector3.zero); steps++; }
            Assert.AreEqual(RecoveryReason.Stuck, r);
            Assert.AreEqual(RecoveryTuning.StuckSeconds, steps * 0.02f, 0.2f);

            d.Reset();
            for (int i = 0; i < 4000; i++) Assert.AreEqual(RecoveryReason.None, d.Step(0.02f, 1f, 1f, new Vector3(i * 0.02f * 2f, 0f, 0f)), "a car that moves is not stuck");
        }
    
        [Test]
        public void RockingForwardAndBackInATrapStillRecovers()
        {
            var d = new StuckDetector();
            RecoveryReason r = RecoveryReason.None;
            int steps = 0;
            for (; r == RecoveryReason.None && steps < 1500; steps++)
            {
                float t = steps * 0.02f, way = Mathf.Repeat(t, 6f) < 3f ? 1f : -1f; // three seconds forward, three back
                r = d.Step(0.02f, 1f, way, new Vector3(Mathf.PingPong(t, 3f), 0f, 0f));
            }

            Assert.AreEqual(RecoveryReason.Stuck, r);
            Assert.AreEqual(RecoveryTuning.StuckSeconds, steps * 0.02f, 0.3f);
        }

        private static ChallengeZone Zone(string name)
        {
            foreach (ChallengeZone z in ChallengeZones.All) if (z.Name == name) return z;
            throw new System.ArgumentException(name);
        }

        [Test, Category("Critical")]
        public void CarBeyondTheGorgeOrMidChallengeIsPutBeforeTheZone()
        {
            ChallengeZone gorge = Zone("gorge");
            Assert.IsTrue(RecoveryRules.PoseBeforeZone(gorge.End - 3f, out ChallengeZone z, out CheckpointPose pose), "landed on the far lip");
            Assert.AreEqual("gorge", z.Name);
            Assert.LessOrEqual(pose.Arc, gorge.Start - CheckpointTuning.ZoneGateMetres + 0.1f);
            Assert.Greater(pose.Arc, gorge.Start - CheckpointTuning.ZoneGateMetres - 1f, "the gate pose exists exactly 20 m before the zone");
            ChallengeZone mud = Zone("Mud pit 1");
            Assert.IsTrue(RecoveryRules.PoseBeforeZone(mud.Mid, out z, out pose));
            Assert.AreEqual("Mud pit 1", z.Name);
            Assert.LessOrEqual(pose.Arc, mud.Start - CheckpointTuning.ZoneGateMetres + 0.1f);
        }

        [Test]
        public void OnlyTheGorgeBridgeZoneRestoresTheGorge()
        {
            Assert.IsTrue(RecoveryRules.IsGorgeZone(Zone("gorge")));
            Assert.IsFalse(RecoveryRules.IsGorgeZone(Zone("Mud pit 1")));
            Assert.IsFalse(RecoveryRules.IsGorgeZone(Zone("creek")));
        }

        [Test, Category("Critical")]
        public void CarOutsideEveryZoneKeepsTheUsualRecovery()
        {
            Assert.IsFalse(RecoveryRules.PoseBeforeZone(430f, out _, out _), "between two challenges");
        }

        [Test, Category("Critical")]
        public void JumpingAZoneDoesNotCountTheCheckpointsBeyondIt()
        {
            ChallengeZone mud = Zone("Mud pit 1");
            var p = new CheckpointProgress();
            p.SetReached(CheckpointRules.LastIndexAtOrBefore(mud.Start - CheckpointTuning.ZoneGateMetres)); // at the gate
            int gate = p.Reached;
            CheckpointPose beyond = CheckpointRules.PoseAtArc(mud.End + 40f, false);
            p.Update(beyond.Position);
            Assert.AreEqual(gate, p.Reached, "landing past the zone without passing its middle counts for nothing");
            p.Update(CheckpointRules.PoseAtArc(mud.Mid, false).Position);
            Assert.Greater(p.Reached, gate, "driving through it does");
        }
}
}
