using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.CargoSystem.Tests
{
    public class DeliveryTests
    {
        [Test]
        public void DeliversOnlyAfterSettlingInsideTheZone()
        {
            var rule = new DeliveryRule();
            bool done = false;
            for (int i = 0; i < 74 && !done; i++) done = rule.Step(true, 0.1f, 0.02f, 1.5f, 0.75f);
            Assert.IsFalse(done, "1.48 s is not yet 1.5 s");
            for (int i = 0; i < 3 && !done; i++) done = rule.Step(true, 0.1f, 0.02f, 1.5f, 0.75f); // float summation may need one more step
            Assert.IsTrue(done);
            Assert.IsTrue(rule.Delivered);
            Assert.IsFalse(rule.Step(true, 0f, 0.02f, 1.5f, 0.75f), "reports completion once");
        }

        [Test]
        public void LeavingOrMovingFastResetsTheClock()
        {
            var rule = new DeliveryRule();
            for (int i = 0; i < 70; i++) rule.Step(true, 0f, 0.02f, 1.5f, 0.75f);
            rule.Step(true, 5f, 0.02f, 1.5f, 0.75f); // flung through at speed
            Assert.AreEqual(0f, rule.SettledSeconds);
            for (int i = 0; i < 70; i++) rule.Step(true, 0f, 0.02f, 1.5f, 0.75f);
            rule.Step(false, 0f, 0.02f, 1.5f, 0.75f); // left the zone
            Assert.AreEqual(0f, rule.SettledSeconds);
            Assert.IsFalse(rule.Delivered);
        }

        [Test]
        public void BraceHalvesAHitAndReportsWhatItSaved()
        {
            var go = new GameObject("Crate");
            var config = ScriptableObject.CreateInstance<CrateConfig>();
            try
            {
                var crate = go.AddComponent<Crate>();
                crate.Configure(config);
                float saved = 0f;
                crate.BraceSaved.Subscribe(v => saved += v);
                crate.GrantBrace(0.5f, 1f);
                Assert.AreEqual(5f, crate.ApplyCrashLoss(10f, 500f), 1e-4f);
                Assert.AreEqual(5f, saved, 1e-4f);
                crate.GrantBrace(0.5f, 0f);
                Assert.AreEqual(10f, crate.ApplyCrashLoss(10f, 500f), 1e-4f, "an expired brace does nothing");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ZoneContainsPointsInItsOwnRotatedFrame()
        {
            var go = new GameObject("Zone");
            var zone = go.AddComponent<DeliveryZone>();
            zone.Size = new Vector3(2f, 2f, 10f);
            go.transform.SetPositionAndRotation(new Vector3(0f, 0f, 20f), Quaternion.Euler(0f, 90f, 0f)); // long axis now runs along world X
            try
            {
                Assert.IsTrue(zone.Contains(new Vector3(4f, 0f, 20f)));
                Assert.IsFalse(zone.Contains(new Vector3(0f, 0f, 24f)), "that would be inside the unrotated box");
                Assert.IsFalse(zone.Contains(new Vector3(0f, 1.5f, 20f)));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
