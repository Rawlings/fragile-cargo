using FragileCargo.Core.Slapstick;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.FieldBuilding.Tests
{
    public sealed class BranchPileTests
    {
        private GameObject _go, _pile;
        private BranchPile _dev;
        private BoxCollider _box;
        private SlapstickConfig _cfg;
        private bool _auth;

        [SetUp]
        public void SetUp()
        {
            _auth = SlapstickWorld.Authoritative;
            SlapstickWorld.Authoritative = true;
            _cfg = ScriptableObject.CreateInstance<SlapstickConfig>();
            _go = new GameObject("BranchPileTest");
            _pile = new GameObject("Pile");
            _pile.transform.SetParent(_go.transform, false);
            _box = _go.AddComponent<BoxCollider>();
            _dev = _go.AddComponent<BranchPile>();
            _dev.Cfg = _cfg;
            _dev.Setup(_pile.transform, _go.transform, new Collider[] { _box });
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_cfg);
            SlapstickWorld.Authoritative = _auth;
        }

        // seconds of continuous work by `riders` hands until the pile is gone (host steps at 50 Hz, holds refreshed every step)
        private float ClearTime(int riders)
        {
            float t = 0f;
            while (!_dev.Cleared && t < 30f)
            {
                for (int k = 0; k < riders; k++) _dev.Hold(100 + k);
                _dev.Step(0.02f);
                t += 0.02f;
            }

            return t;
        }

        [Test]
        public void NobodyHoldingNeverClearsIt()
        {
            for (int i = 0; i < 1000; i++) _dev.Step(0.02f);
            Assert.IsFalse(_dev.Cleared);
            Assert.AreEqual(0f, _dev.Progress);
            Assert.IsTrue(_box.enabled);
        }

        [Test]
        public void OneRiderClearsInAboutTheConfiguredTime_MoreHandsAreFaster()
        {
            float one = ClearTime(1);
            Assert.AreEqual(_cfg.BranchClearSeconds, one, 0.1f);
            Assert.IsTrue(_dev.Cleared);
            Assert.IsFalse(_box.enabled, "the blocker is gone once cleared");
            Assert.IsFalse(_pile.activeSelf);
            TearDown(); SetUp();
            float three = ClearTime(3);
            TestContext.WriteLine($"[BRANCHCLEAR] one rider {one:F2} s, three riders {three:F2} s");
            Assert.Less(three, one * 0.6f);
        }

        [Test]
        public void HalfWorkedPileStaysHalfWorked_AndALapsedHoldStopsCounting()
        {
            for (int i = 0; i < 90; i++) { _dev.Hold(1); _dev.Step(0.02f); }
            for (int i = 0; i < 40; i++) _dev.Step(0.02f);   // the last hold lingers 0.45 s, then nothing counts
            float half = _dev.Progress;
            Assert.Greater(half, 0.3f);
            Assert.Less(half, 0.7f);
            for (int i = 0; i < 200; i++) _dev.Step(0.02f);
            Assert.AreEqual(half, _dev.Progress, 1e-4f, "progress is kept, and a hold that is not refreshed adds nothing");
            Assert.Less(_pile.transform.localScale.x, 1f, "the pile has visibly shrunk");
        }

        [Test]
        public void ClientMirrorsHostState()
        {
            for (int i = 0; i < 40; i++) { _dev.Hold(1); _dev.Step(0.02f); }
            SlapState s = _dev.Capture();
            TearDown(); SetUp();
            _dev.Apply(s);
            Assert.AreEqual(s.A, _dev.Progress, 1e-5f);
            s.Flags = 1; s.A = 1f;
            _dev.Apply(s);
            Assert.IsTrue(_dev.Cleared);
            Assert.IsFalse(_box.enabled);
        }
    }
}
