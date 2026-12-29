using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class PyramidLayoutTests
    {
        [Test]
        public void SummitIsFlatAndHighAndGroundIsOutside()
        {
            Assert.AreEqual(PyramidLayout.SummitY, PyramidLayout.Height(PyramidLayout.Center.x, PyramidLayout.Center.y), 1e-3f);
            Assert.AreEqual(PyramidLayout.GroundY, PyramidLayout.Height(PyramidLayout.Center.x + PyramidLayout.OuterR + 5f, PyramidLayout.Center.y), 1e-3f);
            Assert.IsFalse(PyramidLayout.IsOn(PyramidLayout.Center.x + PyramidLayout.OuterR + 1f, PyramidLayout.Center.y));
        }

        [Test]
        public void SpiralDescendsGentlyAndEndsOnTheGround()
        {
            var s = PyramidLayout.Spiral; var y = PyramidLayout.SpiralY;
            Assert.AreEqual(PyramidLayout.SummitY, y[0], 1e-3f);
            Assert.AreEqual(PyramidLayout.GroundY, y[y.Length - 1], 0.05f);
            Assert.Greater(PyramidLayout.SpiralArc[s.Length - 1], 3000f, "several minutes of circling");
            for (int i = 1; i < s.Length; i++)
            {
                float d = Vector2.Distance(s[i], s[i - 1]);
                Assert.Less(d, 8f);
                Assert.LessOrEqual(y[i], y[i - 1] + 1e-3f, "never climbs");
                if (d > 1f && i > 10) Assert.Less((y[i - 1] - y[i]) / d, 0.06f, "road grade stays drivable at " + i);
                if (PyramidLayout.IsOn(s[i].x, s[i].y) && i > 8)
                    Assert.AreEqual(y[i], PyramidLayout.Height(s[i].x, s[i].y), 0.3f, "road sits on the surface at " + i);
            }
        }

        [Test]
        public void RoadBandIsDrivableAndEdgeIsParapet()
        {
            var s = PyramidLayout.Spiral;
            for (int i = 10; i < s.Length - 8; i += 5) { PyramidLayout.Terrace(s[i].x, s[i].y, out int kk, out float uu); Assert.IsTrue(PyramidLayout.InRoad(s[i].x, s[i].y), "centreline in road band at " + i + " of " + s.Length + " k=" + kk + " u=" + uu); }
            var e = PyramidLayout.ParapetSamples(10f);
            Assert.Greater(e.Count, 300);
            foreach (var p in e)
            {
                Assert.IsTrue(PyramidLayout.InParapet(p.Pos.x, p.Pos.z));
                Assert.AreEqual(p.Pos.y, PyramidLayout.Height(p.Pos.x, p.Pos.z), 0.4f);
                // dropping off the outside lands about one tier lower (the last lap lands on the ground)
                Assert.AreEqual(Mathf.Max(PyramidLayout.GroundY, p.Pos.y - PyramidLayout.TierH), PyramidLayout.LandingY(p.Pos.x, p.Pos.z), 1.2f);
            }
        }

        [Test]
        public void RiserIsWithinTheSurvivableDrop() { Assert.LessOrEqual(PyramidLayout.TierH, PyramidLayout.MaxSurvivableDrop); }

        [Test]
        public void SurfaceIsContinuousAlongTheRoadAndHasRisersAcross()
        {
            // along a lap the surface is continuous; radially at a fixed angle it steps by TierH at the inner riser
            float th = 1f;
            Vector2 a = PyramidLayout.PointAt(PyramidLayout.RTop + PyramidLayout.Step * (1f + th / PyramidLayout.TwoPi) - 0.05f, th);
            Vector2 b = PyramidLayout.PointAt(PyramidLayout.RTop + PyramidLayout.Step * (1f + th / PyramidLayout.TwoPi) + 0.05f, th);
            Assert.AreEqual(PyramidLayout.TierH - PyramidLayout.BankRise, PyramidLayout.Height(a.x, a.y) - PyramidLayout.Height(b.x, b.y), 0.3f); // the landing bank raises the foot
        }
    }
}
