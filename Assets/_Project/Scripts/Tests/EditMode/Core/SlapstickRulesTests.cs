using FragileCargo.Core.Level;
using FragileCargo.Core.Slapstick;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class SlapstickRulesTests
    {
        private static SlapstickConfig Cfg() => ScriptableObject.CreateInstance<SlapstickConfig>();

        [Test]
        public void TarpLaunchGrowsWithLandingSpeedAndIsCapped()
        {
            SlapstickConfig c = Cfg();
            Assert.AreEqual(c.TarpKick, SlapstickRules.TarpLaunch(0f, c), 1e-4f);
            Assert.Greater(SlapstickRules.TarpLaunch(8f, c), SlapstickRules.TarpLaunch(2f, c));
            Assert.AreEqual(c.TarpMaxUp, SlapstickRules.TarpLaunch(500f, c), 1e-4f);
            Assert.AreEqual(c.TarpKick, SlapstickRules.TarpLaunch(-4f, c), 1e-4f, "rising bodies never lose the kick");
        }

        [Test]
        public void SlamNeedsMassAndSpeed()
        {
            SlapstickConfig c = Cfg();
            Assert.IsTrue(SlapstickRules.IsSlam(c.FlingerSlamMass, c.FlingerSlamSpeed, c));
            Assert.IsFalse(SlapstickRules.IsSlam(c.FlingerSlamMass - 1f, 5f, c));
            Assert.IsFalse(SlapstickRules.IsSlam(500f, c.FlingerSlamSpeed - 0.1f, c));
        }

        [Test]
        public void EveryRiderFlingLandsOnTheFlingerGatePlate()
        {
            SlapstickConfig c = Cfg();
            float want = FragileCargo.Core.Level.SlapGateGeometry.PlateS - FragileCargo.Core.Level.SlapGateGeometry.CradleS, half = FragileCargo.Core.Level.SlapGateGeometry.PlateHalf;
            foreach (float v in new[] { c.FlingerMinLaunch, c.FlingerMaxLaunch })
            {
                float reach = SlapstickRules.FlingReach(v, c.FlingerAngle, SlapstickRules.RagdollDrag, FragileCargo.Core.Level.SlapGateGeometry.PelvisHeight, FragileCargo.Core.Level.SlapGateGeometry.WallTop + 0.9f);
                Assert.Greater(reach, 0f, "launch " + v + " m/s clears the wall");
                Assert.AreEqual(want, reach, half * 0.8f, "launch " + v + " m/s lands on the plate (reach " + reach + ", plate at " + want + ")");
            }
        }

        [Test]
        public void LightRidersFlyFurtherThanCrates()
        {
            SlapstickConfig c = Cfg();
            float rider = SlapstickRules.FlingSpeed(1800f, 3f, 75f, c), crate = SlapstickRules.FlingSpeed(1800f, 3f, 600f, c);
            Assert.GreaterOrEqual(rider, crate);
            Assert.LessOrEqual(rider, c.FlingerMaxLaunch);
            Assert.GreaterOrEqual(crate, c.FlingerMinLaunch);
            Assert.Greater(SlapstickRules.FlingRange(c.FlingerMaxLaunch, c.FlingerAngle), 8f, "a flung rider must clear a 3.5 m wall");
        }

        [Test]
        public void FlingDirectionIsAboveHorizonAndUnit()
        {
            Vector3 d = SlapstickRules.FlingDirection(new Vector3(3f, 9f, 4f), 60f);
            Assert.AreEqual(1f, d.magnitude, 1e-4f);
            Assert.AreEqual(Mathf.Sin(60f * Mathf.Deg2Rad), d.y, 1e-4f);
            Assert.AreEqual(0.6f, d.x / Mathf.Cos(60f * Mathf.Deg2Rad), 1e-3f);
        }

        [Test]
        public void WinchCrankingLowersAndLocksThenSlips()
        {
            SlapstickConfig c = Cfg();
            var w = new SlapstickRules.Winch();
            float t = 0f;
            while (w.Phase != SlapstickRules.WinchPhase.Locked && t < 60f) { w = SlapstickRules.WinchStep(w, true, false, 0.02f, c); t += 0.02f; }
            Assert.AreEqual(SlapstickRules.WinchPhase.Locked, w.Phase);
            Assert.AreEqual(SlapstickRules.FullCrankSeconds(c), t, 0.2f);
            Assert.IsTrue(w.Passable);
            for (float s = 0f; s < c.WinchLockSeconds - 0.1f; s += 0.02f) w = SlapstickRules.WinchStep(w, false, false, 0.02f, c);
            Assert.IsTrue(w.Passable, "pawl still holds just before the window ends");
            for (int i = 0; i < 20; i++) w = SlapstickRules.WinchStep(w, false, false, 0.02f, c);
            Assert.AreEqual(SlapstickRules.WinchPhase.Snapping, w.Phase);
            for (int i = 0; i < 100; i++) w = SlapstickRules.WinchStep(w, false, false, 0.02f, c);
            Assert.AreEqual(0f, w.Progress, 1e-4f);
            Assert.AreEqual(SlapstickRules.WinchPhase.Raised, w.Phase);
        }

        [Test]
        public void WinchNeverSnapsUnderALoadAndUnwindsWhenIdle()
        {
            SlapstickConfig c = Cfg();
            var w = new SlapstickRules.Winch { Progress = 1f, Phase = SlapstickRules.WinchPhase.Locked, LockTimer = 0.01f };
            for (int i = 0; i < 500; i++) w = SlapstickRules.WinchStep(w, false, true, 0.02f, c);
            Assert.AreEqual(SlapstickRules.WinchPhase.Locked, w.Phase, "the bus on the deck keeps the pawl engaged");
            var half = new SlapstickRules.Winch { Progress = 0.5f, Phase = SlapstickRules.WinchPhase.Cranking };
            half = SlapstickRules.WinchStep(half, false, false, 1f, c);
            Assert.Less(half.Progress, 0.5f, "idle: counterweight hauls it back");
            half = new SlapstickRules.Winch { Progress = 0.5f, Phase = SlapstickRules.WinchPhase.Cranking };
            half = SlapstickRules.WinchStep(half, false, true, 1f, c);
            Assert.AreEqual(0.5f, half.Progress, 1e-4f, "a loaded deck does not rise");
        }

        [Test]
        public void DeckAngleFallsFromRaisedToFlat()
        {
            Assert.AreEqual(80f, SlapstickRules.DeckAngle(0f), 1e-3f);
            Assert.AreEqual(0f, SlapstickRules.DeckAngle(1f), 1e-3f);
            Assert.Less(SlapstickRules.DeckAngle(0.6f), SlapstickRules.DeckAngle(0.3f));
        }

        [Test]
        public void JumpSpeedGrowsWithGapAndFallsWithRamp()
        {
            Assert.Greater(SlapstickRules.MinJumpSpeed(14f, 18f, 0f), SlapstickRules.MinJumpSpeed(8f, 18f, 0f));
            Assert.Less(SlapstickRules.MinJumpSpeed(12f, 22f, 0f), SlapstickRules.MinJumpSpeed(12f, 12f, 0f));
            Assert.Less(SlapstickRules.MinJumpSpeed(12f, 18f, 1.5f), SlapstickRules.MinJumpSpeed(12f, 18f, 0f), "landing lower is easier");
            Assert.IsTrue(float.IsInfinity(SlapstickRules.MinJumpSpeed(30f, 5f, -5f)));
        }

        [Test]
        public void SoloCountdownGrowsWhileWaitingAndDrainsWhenTheRigLeaves()
        {
            float t = 0f;
            for (int i = 0; i < 100; i++) t = SlapstickRules.WaitStep(t, true, 0.1f, 60f);
            Assert.AreEqual(10f, t, 1e-3f);
            Assert.AreEqual(10f / 60f, SlapstickRules.WaitFraction(t, 60f), 1e-4f);
            t = SlapstickRules.WaitStep(t, false, 1f, 60f);
            Assert.AreEqual(8f, t, 1e-3f, "drains at twice the speed");
            for (int i = 0; i < 700; i++) t = SlapstickRules.WaitStep(t, true, 0.1f, 60f);
            Assert.AreEqual(60f, t, 1e-3f, "clamped at the full countdown");
            Assert.AreEqual(1f, SlapstickRules.WaitFraction(t, 60f));
        }

        [Test]
        public void NosingIntoTheRaisedDeckAtWalkingPaceCostsTheCrateNothingOrAlmostNothing()
        {
            SlapstickConfig c = Cfg();
            CrashTuning t = CrashTuning.Default;
            float billed = CrashRules.Soften(7832f, c.DrawbridgeCrashScale);   // measured: 3.5 m/s into the half-raised deck (desert walk seg 77, unscaled 2.8 % loss)
            Assert.Less(CrashRules.IntegrityLoss(billed, 3.5f, t), 1f);
            Assert.Less(SlapstickRules.SoloBridgeSeconds(c), 60f, "a lone driver waits well under a minute for the deck");
            Assert.Less(c.SwingAutoSeconds, 30f);
        }

        [Test]
        public void EveryDesertGateAsksALonePlayerForTheSameWait()
        {
            SlapstickConfig c = Cfg();
            Assert.AreEqual(c.SaltAutoSeconds, c.FlingerAutoSeconds, 1e-3f);
            Assert.AreEqual(c.SaltAutoSeconds, c.MillAutoSeconds, 1e-3f);
            Assert.LessOrEqual(c.SaltAutoSeconds, 20f);
        }

        [Test]
        public void ASoloDriverIsNeverAskedForMoreThanTwoMinutesPerForcedSite()
        {
            SlapstickConfig c = Cfg();
            Assert.Less(SlapstickRules.SoloGateSeconds(c.SaltAutoSeconds, c), 120f);
            Assert.Less(SlapstickRules.SoloGateSeconds(c.FlingerAutoSeconds, c), 120f);
            Assert.Less(SlapstickRules.SoloGateSeconds(c.MillAutoSeconds, c), 120f);
            Assert.Less(SlapstickRules.SoloBridgeSeconds(c), 120f);
            Assert.Greater(c.WaitMinMass, 150f, "a rider or barrel never counts as the waiting rig");
            // the pawl holds long enough for a driver to run from the winch to the car and cross (about 14 m + 12 m deck at walking/driving pace)
            Assert.GreaterOrEqual(c.WinchLockSeconds, 20f);
        }

        [Test]
        public void AutoCrankAloneLocksTheDeckDownWithoutAnyHelper()
        {
            SlapstickConfig c = Cfg();
            var w = new SlapstickRules.Winch();
            for (int i = 0; i < 2000; i++) w = SlapstickRules.WinchStep(w, true, false, 0.02f, c);   // what the auto-lower feeds in: cranking = true
            Assert.AreEqual(SlapstickRules.WinchPhase.Locked, w.Phase);
            Assert.IsTrue(w.Passable);
        }
    
        [Test]
        public void AnyOccupantHoldsAGateAndAClosingGateReopensOnlyOnceItHasMoved()
        {
            Assert.IsFalse(SlapstickRules.GateOccupied(0, 0));
            Assert.IsTrue(SlapstickRules.GateOccupied(1, 0), "a rig or a prop");
            Assert.IsTrue(SlapstickRules.GateOccupied(0, 1), "a rider on foot (no rigidbody)");
            Assert.IsTrue(SlapstickRules.GateMustReopen(0.6f, true));
            Assert.IsFalse(SlapstickRules.GateMustReopen(0.6f, false));
            Assert.IsFalse(SlapstickRules.GateMustReopen(0f, true), "a shut gate is not opened by someone standing beside it");
        }
}
}
