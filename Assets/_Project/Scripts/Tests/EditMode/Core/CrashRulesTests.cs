using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class CrashRulesTests
    {
        private static readonly CrashTuning T = CrashTuning.Default;

        [Test, Category("Critical")]
        public void BelowThresholdCostsNothingAndRampIsContinuous()
        {
            Assert.AreEqual(0f, CrashRules.IntegrityLoss(0f, T));
            Assert.AreEqual(0f, CrashRules.IntegrityLoss(T.Threshold, T));
            float a = CrashRules.IntegrityLoss(T.Threshold + T.SoftRamp - 0.01f, T);
            float b = CrashRules.IntegrityLoss(T.Threshold + T.SoftRamp + 0.01f, T);
            Assert.AreEqual(a, b, 0.01f, "no jump where the ramp meets the linear part");
            Assert.Less(CrashRules.IntegrityLoss(T.Threshold + 50f, T), 0.1f, "just over the threshold is a nudge");
        }

        [Test, Category("Critical")]
        public void IsMonotonicAndCapped()
        {
            float prev = 0f;
            for (float i = 0; i < 20000f; i += 25f)
            {
                float l = CrashRules.IntegrityLoss(i, T);
                Assert.GreaterOrEqual(l, prev);
                prev = l;
            }
            Assert.AreEqual(T.MaxLossPerHit, CrashRules.IntegrityLoss(1e6f, T));
        }

        [Test, Category("Critical")]
        public void OrdinaryDrivingLosesUnderTenPercentOverSixtySeconds()
        {
            // 60 s stretch: a curb or small bump every second (impulses 150..790), plus a rough hit every 10 s (850..1000).
            float lost = 0f;
            for (int s = 0; s < 60; s++)
            {
                lost += CrashRules.IntegrityLoss(150f + (s * 37 % 640), T);
                if (s % 10 == 5) lost += CrashRules.IntegrityLoss(850f + (s * 13 % 150), T);
            }
            Assert.Less(lost, 10f, "lost " + lost);
        }

        [Test, Category("Critical")]
        public void RecklessWallHitIsHeavyAndBarricadeRamIsSurvivable()
        {
            // Measured on the route: flat-out wall hits 25000+ N s, a ~6 m/s log barricade ram ~13000, a drop into the culvert pit ~8400.
            float wall = CrashRules.IntegrityLoss(30000f, T);
            float barricade = CrashRules.IntegrityLoss(13000f, T);
            Assert.Less(CrashRules.IntegrityLoss(8400f, T), 15f, "one washed-out ditch is not the run");
            Assert.GreaterOrEqual(wall, 30f, "wall " + wall);
            Assert.Greater(barricade, 15f, "barricade " + barricade);
            Assert.Less(barricade, 30f, "barricade " + barricade);
        }

        [Test, Category("Critical")]
        public void WindowSumsOnceThenGoesRefractory()
        {
            var w = new CrashWindow();
            float imp;
            w.Add(500f, 0f, T); w.Add(700f, 0.1f, T);
            Assert.IsFalse(w.TryClose(0.2f, T, out imp));
            Assert.IsTrue(w.TryClose(0.26f, T, out imp));
            Assert.AreEqual(1200f, imp);
            w.Add(5000f, 0.5f, T);
            Assert.IsFalse(w.TryClose(1f, T, out imp), "ignored while refractory");
            w.Add(900f, 1.3f, T);
            Assert.IsTrue(w.TryClose(1.6f, T, out imp));
            Assert.AreEqual(900f, imp);
        }
    
        [Test, Category("Critical")]
        public void SlowTouchesNeverDamage()
        {
            Assert.IsFalse(ContactRules.CanDamage(0.3f, 5000f), "pushing a parked rig / a rider leaning on it");
            Assert.IsFalse(ContactRules.CanDamage(ContactRules.MinImpactSpeed - 0.01f, 5000f));
            Assert.IsTrue(ContactRules.CanDamage(ContactRules.MinImpactSpeed, 100f));
        }

        [Test, Category("Critical")]
        public void DamageCurveIsPinned()
        {
            Assert.AreEqual(0f, CrashRules.IntegrityLoss(2500f, T), 1e-4f);
            Assert.AreEqual(0.9375f, CrashRules.IntegrityLoss(4000f, T), 1e-3f);
            Assert.AreEqual(3.75f, CrashRules.IntegrityLoss(5500f, T), 1e-3f);
            Assert.AreEqual(23.75f, CrashRules.IntegrityLoss(13500f, T), 1e-2f);
            Assert.AreEqual(30f, CrashRules.IntegrityLoss(100000f, T), 1e-3f);
        }

        [Test]
        public void LowSpeedClipIsCappedAndHardHitsKeepTheFullCurve()
        {
            // the logged squeeze-chicane hit: 22431 N*s at 12 m/s must still cost the full 30 %
            Assert.AreEqual(30f, CrashRules.IntegrityLoss(22431f, 12f, T), 1e-3f);
            // a 4 m/s stub clip (about 11200 N*s, 18 % on the impulse curve alone) is capped at the low-speed limit
            Assert.Greater(CrashRules.IntegrityLoss(11200f, T), T.LowSpeedMaxLoss);
            Assert.AreEqual(T.LowSpeedMaxLoss, CrashRules.IntegrityLoss(11200f, 4f, T), 1e-3f);
            // a gentle 3 m/s brush stays at or under the cap, and a very low impulse is unchanged
            Assert.LessOrEqual(CrashRules.IntegrityLoss(8400f, 3f, T), T.LowSpeedMaxLoss + 1e-3f);
            Assert.AreEqual(0f, CrashRules.IntegrityLoss(3000f, 2f, T), 1e-4f, "a 2 m/s nudge is free");
            Assert.AreEqual(0f, CrashRules.IntegrityLoss(20000f, T.FreeImpactSpeed, T), 1e-4f, "at or below the free speed nothing is lost, whatever the impulse");
            // the cap ramps linearly between the two speeds and never exceeds MaxLossPerHit
            Assert.AreEqual(T.LowSpeedMaxLoss, CrashRules.SpeedCap(T.LowImpactSpeed, T), 1e-4f);
            Assert.AreEqual(T.MaxLossPerHit, CrashRules.SpeedCap(T.HighImpactSpeed, T), 1e-4f);
            Assert.AreEqual(T.MaxLossPerHit, CrashRules.SpeedCap(40f, T), 1e-4f);
            float mid = CrashRules.SpeedCap((T.LowImpactSpeed + T.HighImpactSpeed) * 0.5f, T);
            Assert.AreEqual((T.LowSpeedMaxLoss + T.MaxLossPerHit) * 0.5f, mid, 1e-3f);
        }

        [Test]
        public void DesertWalkSlowDropHitsReplayedThroughSpeedCap()
        {
            // (segment, summed impulse N*s, fastest relV m/s, loss logged before the speed cap, loss with the cap)
            var hits = new (int seg, float imp, float relV, float logged, float expected)[]
            {
                (76, 9639f, 3.7f, 14.1f, 3.2f),    // SaltGate, nose, crawl: the cap trims 14.1 to 3.2
                (77, 6339f, 3.5f, 5.8f, 2.67f),
                (89, 7758f, 4.4f, 9.4f, 6.08f),
                (90, 5768f, 4.4f, 4.4f, 4.4f),
                (106, 6986f, 8.1f, 7.5f, 7.5f),
                (108, 4470f, 8.4f, 1.6f, 1.6f),
                (126, 6650f, 8.9f, 6.6f, 6.6f),
                (86, 35415f, 13.0f, 30.0f, 30.0f), // a real 13 m/s ram into a kicker: full hit stays
            };
            foreach (var h in hits)
            {
                Assert.AreEqual(h.logged, CrashRules.IntegrityLoss(h.imp, T), 0.06f, "raw curve seg " + h.seg);
                Assert.AreEqual(h.expected, CrashRules.IntegrityLoss(h.imp, h.relV, T), 0.06f, "capped seg " + h.seg);
                if (h.seg == 76 || h.seg == 77 || h.seg == 89 || h.seg == 90) Assert.LessOrEqual(CrashRules.IntegrityLoss(h.imp, h.relV, T), 6.2f, "a gate tap at crawl speed costs a few percent at most, seg " + h.seg);
            }
        }

        [Test]
        public void WindowReportsTheFastestImpactSpeed()
        {
            var w = new CrashWindow();
            w.Add(3000f, 0f, T, 2f);
            w.Add(4000f, 0.1f, T, 7f);
            Assert.IsTrue(w.TryClose(0.3f, T, out float imp, out float v));
            Assert.AreEqual(7000f, imp, 1e-3f);
            Assert.AreEqual(7f, v, 1e-3f);
        }

        [Test]
        public void SwingingLogClipCostsAFewPercentAndAFullHitMore()
        {
            var cfg = ScriptableObject.CreateInstance<FragileCargo.Core.Slapstick.SlapstickConfig>();
            float clip = CrashRules.IntegrityLoss(CrashRules.Soften(31700f, cfg.SwingCrashScale), T);   // measured: 3.6 m/s nose clip on the kinematic log (desert walk seg 95)
            float full = CrashRules.IntegrityLoss(CrashRules.Soften(70000f, cfg.SwingCrashScale), T);
            Assert.That(clip, Is.InRange(2f, 9f), "a careful (clipping) crossing costs a few %");
            Assert.That(full, Is.GreaterThan(clip * 2f).And.LessThan(T.MaxLossPerHit), "a reckless full-speed hit costs clearly more but is not the 30 % cap");
            Assert.GreaterOrEqual(full, 10f, "the swinging log keeps its teeth: a full-speed hit (70k N*s, softened by SwingCrashScale) still costs at least 10 %");
            // and with the speed cap on top, a careful 3.6 m/s clip costs about 3 %, a 12 m/s hit keeps the softened-impulse curve
            Assert.LessOrEqual(CrashRules.IntegrityLoss(CrashRules.Soften(31700f, cfg.SwingCrashScale), 3.6f, T), 3.5f, "careful clip with both softenings");
            Assert.GreaterOrEqual(CrashRules.IntegrityLoss(CrashRules.Soften(70000f, cfg.SwingCrashScale), 12f, T), 10f, "full-speed log hit with both softenings");
            Object.DestroyImmediate(cfg);
        }

        [Test]
        public void WalkHarnessSlowDropFlagFollowsSpeedCap()
        {
            var d = CrashTuning.Default;
            Assert.IsFalse(CrashRules.IsUnfairLowSpeedLoss(3f, 4.4f, 5f, d), "seg 76: 3 % at 4.4 m/s is within the cap (~6 %)");
            Assert.IsFalse(CrashRules.IsUnfairLowSpeedLoss(6f, 4.4f, 5f, d), "seg 89: 6 % at 4.4 m/s is the legitimate gate tap");
            Assert.IsFalse(CrashRules.IsUnfairLowSpeedLoss(7f, 4.4f, 5f, d), "rounding slack");
            Assert.IsTrue(CrashRules.IsUnfairLowSpeedLoss(10f, 4.4f, 5f, d), "10 % at 4.4 m/s exceeds the cap");
            Assert.IsTrue(CrashRules.IsUnfairLowSpeedLoss(2f, 2f, 5f, d), "any real loss at walking pace is unfair (cap 0)");
            Assert.IsFalse(CrashRules.IsUnfairLowSpeedLoss(20f, 8f, 5f, d), "above the fair speed: not this check's business");
        }
    }
}
