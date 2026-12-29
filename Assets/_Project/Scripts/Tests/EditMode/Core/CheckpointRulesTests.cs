using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class CheckpointRulesTests
    {
        [Test]
        public void PosesAreSpacedAlongTheTrackAndIncludeForcedOnes()
        {
            CheckpointPose[] poses = CheckpointRules.Generate();
            Assert.GreaterOrEqual(poses.Length, 30, "a 3.6 km route has ~35 checkpoints");
            int forced = 0;
            for (int i = 0; i < poses.Length; i++)
            {
                if (poses[i].Forced) forced++;
                if (i > 0) Assert.Greater(poses[i].Arc, poses[i - 1].Arc, "sorted by arc");
                if (i > 0) Assert.Less(poses[i].Arc - poses[i - 1].Arc, CheckpointTuning.SpacingMetres * 1.5f, "no big gaps");
            }

            Assert.GreaterOrEqual(forced, 6, "3 camps + 3 crossings");
        }

        [Test, Category("Critical")]
        public void ProgressOnlyAdvancesForwards()
        {
            var p = new CheckpointProgress();
            Assert.IsFalse(p.HasPose);
            Assert.AreEqual(-1, p.Reached);
            Assert.IsFalse(p.Update(CheckpointRules.At(CheckpointRules.Count - 1).Position), "a far-away checkpoint is out of lookahead");
            Assert.IsTrue(p.Update(CheckpointRules.At(0).Position));
            Assert.AreEqual(0, p.Reached);
            int k = 0; // a stretch with no gate / zone barrier in between: skipping one is fine (later one within lookahead)
            while (CheckpointRules.IsBarrier(k + 1)) k++;
            p.SetReached(k);
            Assert.IsTrue(p.Update(CheckpointRules.At(k + 2).Position));
            Assert.AreEqual(k + 2, p.Reached);
            Assert.IsFalse(p.Update(CheckpointRules.At(k + 1).Position), "going back never lowers progress");
            Assert.AreEqual(k + 2, p.Reached);
            Assert.AreEqual(CheckpointRules.At(CheckpointRules.PlaceableAtOrBefore(k + 2)).Position, p.LastReachedPose.Position);
            p.Reset();
            Assert.IsFalse(p.HasPose);
        }

        [Test]
        public void DrivingTheWholeTrackReachesEveryCheckpoint()
        {
            var p = new CheckpointProgress();
            for (int i = 0; i < AmazonLayout.Track.Length; i++)
                p.Update(new Vector3(AmazonLayout.Track[i].x, AmazonLayout.TrackElev[i] + 1f, AmazonLayout.Track[i].y));
            Assert.AreEqual(CheckpointRules.Count - 1, p.Reached);
        }

        [Test, Category("Critical")]
        public void RecoveryNeverPutsTheRigOnASetPieceOrBridgeDeck()
        {
            ILevel level = LevelContext.Current;
            var p = new CheckpointProgress();
            for (int i = 0; i < CheckpointRules.Count; i++)
            {
                p.SetReached(i);
                float arc = p.LastReachedPose.Arc;
                Assert.IsFalse(CheckpointRules.IsObstructed(level, arc), "reached " + i + " puts the rig at arc " + arc);
            }

            ChallengeZone[] zones = ChallengeZones.For(level);
            for (int z = 0; z < zones.Length; z++)
                Assert.IsTrue(RecoveryRules.PoseBeforeZone(zones[z].Mid, out _, out CheckpointPose pose) && !CheckpointRules.IsObstructed(level, pose.Arc), zones[z].Name);
        }

        [Test]
        public void DrivingOverTheWinchHillKeepsCountingCheckpoints()
        {
            var p = new CheckpointProgress();
            for (int i = 0; i < AmazonLayout.Track.Length; i++)
            {
                float arc = AmazonLayout.TrackArc[i], lift = arc > 1036f && arc < 1075f ? 9f : 1f; // up on the hill
                p.Update(new Vector3(AmazonLayout.Track[i].x, AmazonLayout.TrackElev[i] + lift, AmazonLayout.Track[i].y));
            }

            Assert.AreEqual(CheckpointRules.Count - 1, p.Reached);
        }

        [Test]
        public void PoseFacesAlongTheTrack()
        {
            CheckpointPose c = CheckpointRules.At(5);
            Vector3 f = c.Rotation * Vector3.forward;
            CheckpointPose n = CheckpointRules.PoseAtArc(c.Arc + 5f, false);
            Vector3 d = (n.Position - c.Position); d.y = 0f;
            Assert.Greater(Vector3.Dot(f, d.normalized), 0.9f);
        }
    }
}
