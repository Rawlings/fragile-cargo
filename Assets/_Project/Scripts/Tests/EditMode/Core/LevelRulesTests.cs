using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>The shared rules (checkpoints, recovery, packages, zones, map) run on every level, not just the Amazon.</summary>
    public class LevelRulesTests
    {
        private static ILevel[] Levels => new ILevel[] { AmazonLevel.Instance, DesertLevel.Instance };

        [TestCaseSource(nameof(Levels))]
        public void CheckpointsFollowTheTrackWithStrictlyIncreasingArc(ILevel level)
        {
            CheckpointPose[] poses = CheckpointRules.Generate(level);
            Assert.Greater(poses.Length, 5, level.Name);
            for (int i = 1; i < poses.Length; i++) Assert.Greater(poses[i].Arc, poses[i - 1].Arc, level.Name + " #" + i);
            foreach (CheckpointPose p in poses)
            {
                Assert.IsTrue(level.NearestTrack(new Vector2(p.Position.x, p.Position.z), 8f, out _, out _), level.Name + " pose is on the track");
                Assert.LessOrEqual(p.Arc, level.TrackLength, level.Name);
            }
        }

        [TestCaseSource(nameof(Levels))]
        public void EveryCampGetsAForcedCheckpoint(ILevel level)
        {
            CheckpointPose[] poses = CheckpointRules.Generate(level);
            foreach (Vector3 camp in level.Checkpoints)
            {
                level.NearestTrack(new Vector2(camp.x, camp.z), camp.y, 40f, out _, out int idx);
                bool found = false;
                foreach (CheckpointPose p in poses) found |= p.Forced && Mathf.Abs(p.Arc - level.TrackArc[idx]) < 6f;
                Assert.IsTrue(found, level.Name + " camp " + camp);
            }
        }

        [TestCaseSource(nameof(Levels))]
        public void RecoverySpotAndPoseSitOnTheTrack(ILevel level)
        {
            int i = level.Track.Length / 2;
            Vector2 t = level.Track[i];
            var on = new Vector3(t.x, level.TrackElev[i] + 0.5f, t.y);
            Assert.IsTrue(RecoveryRules.IsSafeSpot(level, on, 1f, 4, out int idx), level.Name);
            Assert.LessOrEqual(Mathf.Abs(idx - i), 2);
            Assert.IsTrue(RecoveryRules.TryArcOf(level, on, out float arc));
            Assert.AreEqual(level.TrackArc[idx], arc, 8f);
            RecoveryRules.RecoverPose(level, idx, out Vector3 pos, out _);
            Assert.AreEqual(level.TrackElev[idx - RecoveryTuning.RecoverBackPoints] + RecoveryTuning.RecoverLift, pos.y, 0.01f);
        }

        [TestCaseSource(nameof(Levels))]
        public void WaterRulesFollowTheLevel(ILevel level)
        {
            Vector3 low = new Vector3(level.BaseCamp.x, -50f, level.BaseCamp.z);
            if (float.IsNegativeInfinity(level.WaterY)) Assert.IsFalse(RecoveryRules.IsInRiver(level, low, level.WaterY), level.Name + " has no river");
            Assert.IsFalse(RecoveryRules.IsInDeepRavine(level, new Vector3(level.BaseCamp.x, level.BaseCamp.y - 100f, level.BaseCamp.z)) && level.Crossings.Length == 0);
        }

        [TestCaseSource(nameof(Levels))]
        public void PackagePilesStandNearTheirCamps(ILevel level)
        {
            for (int p = 1; p < PickupTuning.Total; p++)
            {
                Vector3 pos = PilePlacement.SlotPosition(level, p);
                Vector3 camp = level.Checkpoints[PickupTuning.CampOf(p)];
                Assert.Less(new Vector2(pos.x - camp.x, pos.z - camp.z).magnitude, 12f, level.Name + " package " + p);
                Assert.IsFalse(PilePlacement.IsLost(level, new Vector3(pos.x, camp.y, pos.z)), level.Name);
            }

            Vector3 s = PilePlacement.StarterPosition(level);
            Assert.Less(new Vector2(s.x - level.BaseCamp.x, s.z - level.BaseCamp.z).magnitude, 15f, level.Name);
            Assert.AreEqual(0, ObjectiveMath.NearestMissing(level, 0, level.Checkpoints[0]), level.Name);
        }

        [Test]
        public void ZonesComeFromTheLevel()
        {
            Assert.AreEqual(AmazonLevel.Instance.Crossings.Length + ChallengeZones.Challenges.Length, ChallengeZones.For(AmazonLevel.Instance).Length);
            Assert.AreEqual(DesertLevel.Instance.Crossings.Length, ChallengeZones.For(DesertLevel.Instance).Length, "no Amazon set pieces in the desert");
            Assert.AreEqual(ChallengeZones.For(AmazonLevel.Instance).Length, ChallengeZones.All.Length);
        }

        [TestCaseSource(nameof(Levels))]
        public void MapRenderUsesTheLevelBounds(ILevel level)
        {
            Color32[] px = MapRaster.Render(level, 64);
            Assert.AreEqual(64 * MapRaster.HeightFor(level, 64), px.Length);
            Vector2 uv = MapRaster.WorldToUv(level, level.BaseCamp.x, level.BaseCamp.z);
            Assert.That(uv.x, Is.InRange(0f, 1f));
            Assert.That(uv.y, Is.InRange(0f, 1f));
        }
    }
}
