using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public sealed class RiverShapeTests
    {
        [Test]
        public void CrossingIsUnchanged()
        {
            for (float x = -44f; x <= 44f; x += 4f)
            {
                Assert.AreEqual(AmazonHeight.RiverCenterZ, AmazonHeight.RiverCenterAt(x), 1e-3f);
                Assert.AreEqual(AmazonHeight.RiverHalfBand, AmazonHeight.RiverHalfAt(x, 1f), 1e-3f);
                Assert.AreEqual(AmazonHeight.RiverHalfBand, AmazonHeight.RiverHalfAt(x, -1f), 1e-3f);
            }
        }

        [Test]
        public void MeandersWithinReachAndStaysOffTheRoad()
        {
            float lo = 1e9f, hi = -1e9f, wMin = 1e9f, wMax = 0f;
            for (float x = AmazonLayout.MinX; x <= AmazonLayout.MaxX; x += 5f)
            {
                float c = AmazonHeight.RiverCenterAt(x);
                Assert.LessOrEqual(Mathf.Abs(c - AmazonHeight.RiverCenterAt(x + 1f)), 3f, "centre line too steep at x=" + x);
                float hn = AmazonHeight.RiverHalfAt(x, 1f), hs = AmazonHeight.RiverHalfAt(x, -1f);
                lo = Mathf.Min(lo, c); hi = Mathf.Max(hi, c);
                wMin = Mathf.Min(wMin, hn + hs); wMax = Mathf.Max(wMax, hn + hs);
                Assert.LessOrEqual(Mathf.Abs(c - AmazonHeight.RiverCenterZ) + Mathf.Max(hn, hs), AmazonHeight.RiverReach, "reach at x=" + x);
            }

            Assert.Greater(hi - lo, 150f, "river should meander strongly");
            Assert.GreaterOrEqual(wMin, 26f); Assert.LessOrEqual(wMax, 66f);
            // the road (south end of the track) keeps clear of the water
            foreach (Vector2 t in AmazonLayout.Track)
            {
                float sz = t.y - AmazonHeight.RiverCenterAt(t.x);
                if (Mathf.Abs(t.x) < 5f && t.y > AmazonLayout.HarborDockZ - 1f) continue; // the dock approach itself
                Assert.Greater(Mathf.Abs(sz), AmazonHeight.RiverHalfAt(t.x, sz) + 8f, "track at " + t);
            }
        }
    }
}
