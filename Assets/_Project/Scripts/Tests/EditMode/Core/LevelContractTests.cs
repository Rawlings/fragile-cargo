using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>Every level must satisfy the same contract so the shared gameplay (recovery, checkpoints, packages, maps, HUD, building) works on all of them.</summary>
    public class LevelContractTests
    {
        private static ILevel[] Levels => new ILevel[] { AmazonLevel.Instance, DesertLevel.Instance };

        [Test]
        public void EveryLevelHonoursTheContract()
        {
            foreach (ILevel level in Levels)
            {
                string n = level.Name;
                Assert.Greater(level.Track.Length, 50, n);
                Assert.AreEqual(level.Track.Length, level.TrackElev.Length, n);
                Assert.AreEqual(level.Track.Length, level.TrackArc.Length, n);
                Assert.Greater(level.TrackLength, 1000f, n + " route length");
                Assert.AreEqual(level.Checkpoints.Length, level.CheckpointNames.Length, n);
                Assert.GreaterOrEqual(level.Checkpoints.Length, 3, n + " pickup camps");
                Assert.Less(level.MinX, level.MaxX, n);
                Assert.Less(level.MinZ, level.MaxZ, n);
                Assert.IsTrue(level.NearestTrack(new Vector2(level.BaseCamp.x, level.BaseCamp.z), 30f, out _, out int idx), n + " base camp is on the track");
                Assert.AreEqual(0, idx, n + " the track starts at base camp");
                foreach (Vector3 c in level.Checkpoints)
                    Assert.IsTrue(level.NearestTrack(new Vector2(c.x, c.z), 40f, out _, out _), n + " every camp is on the track");
                Assert.IsFalse(float.IsNaN(level.HeightAt(level.BaseCamp.x, level.BaseCamp.z)), n);
                for (int i = 1; i < level.TrackArc.Length; i++) Assert.GreaterOrEqual(level.TrackArc[i], level.TrackArc[i - 1], n + " arc is monotonic");
            }
        }

        [Test]
        public void AmazonAdapterForwardsTheOldData()
        {
            Assert.AreEqual(AmazonLayout.Crossings.Length, AmazonLevel.Instance.Crossings.Length);
            Assert.AreEqual(AmazonLayout.TrackLength, AmazonLevel.Instance.TrackLength);
            Assert.AreEqual(AmazonLayout.WaterY, AmazonLevel.Instance.WaterY);
            Assert.AreEqual(AmazonHeight.CrossingLipHalf(0), AmazonLevel.Instance.Crossings[0].LipHalf, 1e-4f);
        }

        [Test]
        public void TheDesertHasNoWaterSoNobodyIsEverInTheRiver()
        {
            Assert.IsTrue(float.IsNegativeInfinity(DesertLevel.Instance.WaterY));
            Assert.IsFalse(DesertLevel.Instance.InWaterZone(new Vector3(0f, -50f, 0f)));
        }

        [Test]
        public void BridgeDecksMeetTheGroundAtBothEnds()
        {
            // Decks are flat at the crossing's track elevation: the ground at each deck end must match it (a ramp at one end / a buried end at the other was the owner-reported gorge defect).
            for (int i = 0; i < AmazonLayout.Crossings.Length; i++)
            {
                AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[i];
                float half = System.Math.Max(i == 0 ? 32f : 20f, AmazonHeight.CrossingLipHalf(i) * 2f + 6f) * 0.5f;
                foreach (float z in new[] { -half, half })
                {
                    Vector2 p = c.Center + c.Dir * z;
                    Assert.AreEqual(0f, AmazonHeight.Height(p.x, p.y) - c.DeckY, 0.1f, "crossing " + i + " deck end at " + z);
                }
                // no kink at the edge of the levelled stretch: the approach 70 m out stays gentle
                foreach (float z in new[] { -70f, 70f })
                {
                    Vector2 p = c.Center + c.Dir * z;
                    Assert.Less(Mathf.Abs(AmazonHeight.Height(p.x, p.y) - c.DeckY) / 70f, 0.2f, "crossing " + i + " approach at " + z);
                }
            }
        }
    }
}
