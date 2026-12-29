using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public sealed class RaftHazardsTests
    {
        private const float HalfX = 4f, HalfZ = 11f, Dt = 0.02f;

        /// <summary>Point-mass version of the ride with the shipped numbers: returns the jams touched and the widest drift from the centre line.</summary>
        private static int Ride(System.Func<Vector3, float> steering, out float widest, out string log)
        {
            var pos = new Vector3(0f, 0f, AmazonHeight.RiverCenterAt(0f));
            Vector3 v = Vector3.zero;
            int mask = 0;
            log = "";
            widest = 0f;
            for (float t = 0f; t < 90f && pos.x < 115f; t += Dt)
            {
                float steer = RaftHazards.Combine(steering(pos), 1, 0.85f);
                Vector3 flow = RiverRide.Flow(pos, 2.5f, 0.15f, 1.9f, 3f);
                v += ((flow - v) * 0.5f + RaftHazards.SteerAccel(pos, steer, 1.8f, 3.5f)) * Dt;
                pos += v * Dt;
                float off = pos.z - AmazonHeight.RiverCenterAt(pos.x);
                widest = Mathf.Max(widest, Mathf.Abs(off));
                for (int i = 0; i < RaftHazards.Count; i++)
                    if ((mask & (1 << i)) == 0 && RaftHazards.Hits(i, pos, 0f, HalfX, HalfZ)) { mask |= 1 << i; log += $"jam{i} t={t:F0} off={pos.z - AmazonHeight.RiverCenterAt(pos.x):F1}; "; }
            }

            TestContext.WriteLine(log);
            Assert.Greater(pos.x, 114f, "the ride must not stall");
            int n = 0;
            for (int i = 0; i < RaftHazards.Count; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }

        [Test]
        public void LeftAloneTheRaftHitsMostJams()
        {
            int hits = Ride(_ => 0f, out float widest, out string log);
            TestContext.WriteLine("idle hits " + hits + " widest " + widest);
            Assert.GreaterOrEqual(hits, 3, log);
        }

        [Test]
        public void OnePlayerAtAnOarCanDodgeThemAll()
        {
            int hits = Ride(p => RaftHazards.Dodge(p, HalfX, HalfZ), out float widest, out string log);
            TestContext.WriteLine("steered hits " + hits + " widest " + widest);
            Assert.AreEqual(0, hits, log);
            Assert.Less(widest, 6f);
        }

        [Test]
        public void FullPushNorthDoesNotGroundOnTheBend()
        {
            var pos = new Vector3(0f, 0f, AmazonHeight.RiverCenterAt(0f));
            Vector3 v = Vector3.zero;
            for (float t = 0f; t < 90f && pos.x < 100f; t += Dt)
            {
                v += ((RiverRide.Flow(pos, 2.5f, 0.15f, 1.9f, 3f) - v) * 0.5f + RaftHazards.SteerAccel(pos, 1f, 1.8f, 3.5f)) * Dt;
                pos += v * Dt;
                if (pos.x > 45f && pos.x < 68f) Assert.Less(pos.z - AmazonHeight.RiverCenterAt(pos.x), RaftHazards.NorthLimit(pos.x) + 1.2f, "grounded at x " + pos.x);
            }
        }

        [Test]
        public void OppositePushesCancelAndCrewIsStronger()
        {
            Assert.AreEqual(0f, RaftHazards.Combine(0f, 2, 0.85f));
            Assert.AreEqual(1f, RaftHazards.Combine(2f, 2, 0.85f));
            Assert.AreEqual(0.85f, RaftHazards.Combine(1f, 1, 0.85f), 1e-4f);
        }
    }
}
