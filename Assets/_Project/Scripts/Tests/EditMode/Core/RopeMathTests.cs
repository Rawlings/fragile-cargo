using FragileCargo.Core.Build;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class RopeMathTests
    {
        [Test]
        public void ZiplineNeedsDropAndLength()
        {
            Assert.AreEqual(RopeVerdict.None, RopeMath.CheckSpan(RopeKind.Zipline, new Vector3(0, 6, 0), new Vector3(20, 3, 0)));
            Assert.AreEqual(RopeVerdict.TooFlat, RopeMath.CheckSpan(RopeKind.Zipline, new Vector3(0, 3, 0), new Vector3(20, 3.1f, 0)));
            Assert.AreEqual(RopeVerdict.TooShort, RopeMath.CheckSpan(RopeKind.Zipline, Vector3.zero, new Vector3(1, -1, 0)));
            Assert.AreEqual(RopeVerdict.TooLong, RopeMath.CheckSpan(RopeKind.TowLine, Vector3.zero, new Vector3(60, 0, 0)));
            Assert.AreEqual(RopeVerdict.None, RopeMath.CheckSpan(RopeKind.TowLine, Vector3.zero, new Vector3(12, 0, 0)));
        }

        [Test]
        public void SagDipsMiddleOnly()
        {
            Vector3 a = new Vector3(0, 5, 0), b = new Vector3(20, 5, 0);
            float sag = RopeMath.Sag(RopeKind.Zipline, 20f);
            Assert.AreEqual(5f, RopeMath.Point(a, b, sag, 0f).y, 1e-4f);
            Assert.AreEqual(5f - sag, RopeMath.Point(a, b, sag, 0.5f).y, 1e-4f);
            Assert.Greater(RopeMath.Length(a, b, sag), 20f);
        }

        [Test]
        public void CarriageSlidesDownAndEnds()
        {
            RopeMath.Order(new Vector3(0, 3, 0), new Vector3(20, 6, 0), out Vector3 hi, out Vector3 lo);
            Assert.AreEqual(6f, hi.y);
            float len = RopeMath.Length(hi, lo, 0.5f), sin = (hi.y - lo.y) / len;
            var c = new RopeMath.Carriage { Speed = RopeMath.ZipStartSpeed };
            int steps = 0;
            while (!c.Done && steps++ < 5000) RopeMath.Step(ref c, len, sin, 0.02f);
            Assert.IsTrue(c.Done);
            Assert.LessOrEqual(c.Speed, RopeMath.ZipMaxSpeed + 1e-3f);
            Assert.Less(steps, 1500);
            Assert.Greater(RopeMath.ReleaseVelocity(hi, lo, c.Speed).y, 2f);
        }

        [Test]
        public void TowPullIsSlackThenCapped()
        {
            Assert.AreEqual(0f, RopeMath.TowForce(2f));
            Assert.Greater(RopeMath.TowForce(4f), 0f);
            Assert.AreEqual(RopeMath.TowMaxForce, RopeMath.TowForce(100f));
        }

        [Test]
        public void CostScalesWithSpan()
        {
            Assert.AreEqual(2, RopeMath.Cost(RopeKind.Zipline, 8f));
            Assert.AreEqual(6, RopeMath.Cost(RopeKind.Zipline, 28f));
            Assert.AreEqual(1, RopeMath.Cost(RopeKind.TowLine, 5f));
        }
    
        [Test]
        public void TowForceUsesConfigAndCaps()
        {
            Assert.AreEqual(0f, RopeMath.TowForce(2f, 2.5f, 1000f, 5000f));
            Assert.AreEqual(2000f, RopeMath.TowForce(4.5f, 2.5f, 1000f, 5000f), 0.01f);
            Assert.AreEqual(5000f, RopeMath.TowForce(40f, 2.5f, 1000f, 5000f));
        }

        [Test]
        public void ExtrapolateAdvancesAndClamps()
        {
            Assert.AreEqual(7f, RopeMath.Extrapolate(5f, 10f, 0.2f, 30f), 0.001f);
            Assert.AreEqual(30f, RopeMath.Extrapolate(29f, 10f, 1f, 30f), 0.001f);
            Assert.AreEqual(5f, RopeMath.Extrapolate(5f, 10f, -1f, 30f), 0.001f);
        }
}
}
