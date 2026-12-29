using FragileCargo.Core.Mounts;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class MountMathTests
    {
        private static MountTuning Cfg() => new MountTuning();

        [Test]
        public void WinchStopsPullingAtReelSpeed()
        {
            var t = new MountTuning();
            Vector3 from = Vector3.zero, to = new Vector3(0f, 0f, 10f);
            Assert.AreEqual(1f, MountMath.WinchSpeedFactor(Vector3.zero, from, to, t), 1e-4f);
            Assert.AreEqual(0f, MountMath.WinchSpeedFactor(Vector3.forward * (t.WinchReelSpeed + 1f), from, to, t), 1e-4f);
        }

        [Test]
        public void MaskHoldsAllSevenMounts()
        {
            Assert.AreEqual(7, MountMask.Count);
            Assert.AreEqual(0x7F, MountMask.All);
            byte m = 0;
            m = m.With(MountId.Winch).With(MountId.Beacon);
            Assert.IsTrue(m.Has(MountId.Winch));
            Assert.IsFalse(m.Has(MountId.BullBar));
            for (int i = 0; i < MountMask.Count; i++) Assert.IsNotEmpty(MountMask.Name((MountId)i));
        }

        [Test]
        public void WinchPicksTheNearestTreeInFrontInsideRange()
        {
            MountTuning c = Cfg();
            var list = new[] { new Vector3(0, 0, -10), new Vector3(30, 0, 5), new Vector3(2, 0, 18), new Vector3(1, 0, 9), new Vector3(0, 0, 2) };
            Assert.AreEqual(3, MountMath.PickWinchAnchor(Vector3.zero, Vector3.forward, list, c), "behind, out of range, too close are skipped; nearest ahead wins");
            Assert.AreEqual(-1, MountMath.PickWinchAnchor(Vector3.zero, Vector3.forward, new[] { new Vector3(0, 0, 40) }, c));
        }

        [Test]
        public void WinchPullPointsAtTheAnchorAndStopsWhenClose()
        {
            MountTuning c = Cfg();
            Vector3 f = MountMath.WinchPull(Vector3.zero, new Vector3(0, 0, 15), 0f, c);
            Assert.Greater(f.z, c.WinchForce * 0.9f);
            Assert.AreEqual(0f, MountMath.WinchPull(Vector3.zero, new Vector3(0, 0, 2f), 0f, c).magnitude, 1e-4f);
            Assert.IsTrue(MountMath.WinchDone(Vector3.zero, new Vector3(0, 0, 2f), c));
            Assert.IsFalse(MountMath.WinchDone(Vector3.zero, new Vector3(0, 0, 15f), c));
        }

        [Test]
        public void BullBarOnlyHelpsOnSlowFrontalBumps()
        {
            MountTuning c = Cfg();
            Assert.AreEqual(c.BullBarDamageFactor, MountMath.BullBarDamageScale(true, 4f, 0.95f, c), 1e-5f);
            Assert.AreEqual(1f, MountMath.BullBarDamageScale(false, 4f, 0.95f, c), 1e-5f, "not fitted");
            Assert.AreEqual(1f, MountMath.BullBarDamageScale(true, c.BullBarMaxSpeed + 1f, 0.95f, c), 1e-5f, "too fast");
            Assert.AreEqual(1f, MountMath.BullBarDamageScale(true, 4f, 0.1f, c), 1e-5f, "glancing / side hit");
        }

        [Test]
        public void SnorkelRaisesTheWadeLimitAndPowerFadesBeyondIt()
        {
            MountTuning c = Cfg();
            Assert.Greater(MountMath.WadeLimit(true, c), MountMath.WadeLimit(false, c));
            float stock = MountMath.WadeLimit(false, c);
            Assert.AreEqual(1f, MountMath.WadePower(stock - 0.1f, stock, c), 1e-5f);
            Assert.AreEqual(c.WadeMinPower, MountMath.WadePower(stock + 5f, stock, c), 1e-5f);
            Assert.Greater(MountMath.WadePower(stock + 0.3f, MountMath.WadeLimit(true, c), c), MountMath.WadePower(stock + 0.3f, stock, c));
        }
    }
}
