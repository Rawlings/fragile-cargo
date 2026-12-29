using FragileCargo.Core.Level;
using FragileCargo.Core.Slapstick;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>Lane SLAP3: the see-saw plank bridge and the swinging log gate must work for a lone driver and be funnier (and different) with riders.</summary>
    public sealed class BalanceRulesTests
    {
        private static SlapstickConfig Cfg() => ScriptableObject.CreateInstance<SlapstickConfig>();
        private const float RigMass = 1500f, TrailerMass = 700f;

        [Test]
        public void EmptyPlankRestsNearEndDownAsARamp()
        {
            SlapstickConfig c = Cfg();
            Assert.AreEqual(-c.SeeSawMaxTilt, BalanceRules.SeeSawTarget(0f, c), 1e-3f);
            // the near end (-9 m) is then flush with the road: the pivot is lifted by exactly that end's drop
            Assert.AreEqual(-BalanceRules.PointHeight(-9f, -c.SeeSawMaxTilt), 9f * Mathf.Sin(c.SeeSawMaxTilt * Mathf.Deg2Rad), 1e-3f);
        }

        [Test]
        public void ALoneRigRidesTheFlipOverAndExitsDownhill()
        {
            SlapstickConfig c = Cfg();
            // rig (car + trailer 4.5 m behind) driving across: car centre at z, trailer at z - 4.5
            float prev = float.NegativeInfinity; bool tipped = false;
            for (float z = -6f; z <= 8f; z += 0.25f)
            {
                float t = BalanceRules.SeeSawTarget(BalanceRules.Torque(RigMass, z) + BalanceRules.Torque(TrailerMass, z - 4.5f), c);
                Assert.GreaterOrEqual(t, prev - 1e-3f, "tilt target is monotonic in how far the rig has come");
                prev = t; if (t > 0f) tipped = true;
            }

            Assert.IsTrue(tipped);
            Assert.AreEqual(c.SeeSawMaxTilt, prev, 1e-3f, "by the time the car is near the far end the far end is down");
            // the flip is a visible lurch, not a teleport and not a crawl
            Assert.That(BalanceRules.FlipSeconds(c), Is.InRange(0.5f, 1.5f));
        }

        [Test]
        public void RidersAtTheFarEndPreTipItAndAtTheNearEndHoldItDown()
        {
            SlapstickConfig c = Cfg();
            float rider = BalanceRules.Torque(c.SeeSawRiderWeight, 8f);
            Assert.Greater(BalanceRules.SeeSawTarget(3f * rider, c), 0f, "three riders at the far end tip it");
            float carAtCentre = BalanceRules.Torque(RigMass, 2f) + BalanceRules.Torque(TrailerMass, -2.5f);
            Assert.Greater(BalanceRules.SeeSawTarget(carAtCentre, c), BalanceRules.SeeSawTarget(carAtCentre - 3f * rider, c), "riders on the near end counter the rig");
            // a rig plus one rider hopping to the near end can hold the plank exactly level somewhere: balance is reachable
            bool level = false;
            for (float z = 0f; z < 6f && !level; z += 0.05f) level = Mathf.Abs(BalanceRules.SeeSawTarget(BalanceRules.Torque(RigMass, z) - rider, c)) < 0.2f;
            Assert.IsTrue(level);
        }

        [Test]
        public void TheSwingIsPeriodicHoistsToTheForwardExtremeAndResumes()
        {
            SlapstickConfig c = Cfg();
            float ph = 0f, dt = 0.02f;
            for (int i = 0; i < 300; i++) ph = BalanceRules.SwingPhaseStep(ph, false, dt, c.SwingOmega);
            Assert.AreEqual(300 * dt * c.SwingOmega, ph, 1e-3f);
            for (int i = 0; i < 400; i++) ph = BalanceRules.SwingPhaseStep(ph, true, dt, c.SwingOmega);
            Assert.AreEqual(c.SwingAmp, BalanceRules.SwingAngle(ph, c.SwingAmp), 0.01f, "hoisted = at the forward extreme");
            Assert.AreEqual(0f, BalanceRules.LogSpeed(ph, c.SwingOmega, c.SwingAmp, c.SwingRope), 1e-3f, "and at rest");
            float after = BalanceRules.SwingPhaseStep(ph, false, dt, c.SwingOmega);
            Assert.Less(BalanceRules.SwingAngle(after, c.SwingAmp), c.SwingAmp, "released it swings back");
        }

        [Test]
        public void TheLogIsTimeableSoloButNotAFreeWalk()
        {
            SlapstickConfig c = Cfg();
            float beam = c.SwingRope + 0.8f + 0.5f;
            float clear = BalanceRules.ClearFraction(c, 0.8f, beam, 2.6f);   // a rig is ~2.2 m tall
            TestContext.WriteLine("swinging log: underside above 2.6 m for {0:P0} of the swing", clear);
            Assert.That(clear, Is.InRange(0.30f, 0.65f), "a window every swing, but about half the time it blocks the road");
            Assert.Less(BalanceRules.LogUnderside(0f, c.SwingRope, 0.8f, beam), 0.6f, "hanging straight it blocks the road");
            // lone driver worst case: wait out a swing then dash: the window is wide enough for a 6 m/s rig to clear the 18 m of beam zone
            float period = 2f * Mathf.PI / c.SwingOmega;
            Assert.That(period * clear / 2f, Is.GreaterThan(1.6f), "each window lasts long enough to cross");
            Assert.That(BalanceRules.LogAlong(c.SwingAmp, c.SwingRope), Is.LessThan(8.5f), "extreme stays inside the gate walls' footprint");
        }

        [Test]
        public void TheNewSitesAreWellPlacedBarriers()
        {
            SlapstickTerrain.Site see = SlapstickTerrain.Get(SlapstickTerrain.SiteId.SeeSaw), log = SlapstickTerrain.Get(SlapstickTerrain.SiteId.SwingLog);
            Assert.IsTrue(see.Trench); Assert.IsFalse(log.Trench);
            foreach (SlapstickTerrain.Site a in new[] { see, log })
                foreach (SlapstickTerrain.Site b in SlapstickTerrain.Sites)
                    if (a.Id != b.Id) Assert.Greater(Vector2.Distance(a.F.P, b.F.P), a.Id == SlapstickTerrain.SiteId.SwingLog && b.Id == SlapstickTerrain.SiteId.SeeSaw || b.Id == SlapstickTerrain.SiteId.SwingLog && a.Id == SlapstickTerrain.SiteId.SeeSaw ? 100f : 150f, a.Id + " vs " + b.Id);   // see-saw / log: the log moved 47 m back to leave a run-up before the wadi jump (111 m apart, walls 14 m wide)
            Vector2 mid = SlapstickTerrain.World(see, 0.5f * (see.G0 + see.G1), 0f);
            Assert.AreEqual(-(see.Depth > 0f ? see.Depth : SlapstickTerrain.TrenchDepth), SlapstickTerrain.Delta(mid.x, mid.y), 0.05f, "see-saw ravine floor");
            Vector2 road = SlapstickTerrain.World(log, 0f, 0f), wall = SlapstickTerrain.World(log, 0f, 14f);
            Assert.AreEqual(0f, SlapstickTerrain.Delta(road.x, road.y), 0.01f, "gate corridor stays flat");
            Assert.Greater(SlapstickTerrain.Delta(wall.x, wall.y), 4f, "wall beside the corridor");
            Assert.AreEqual(1f, SlapstickTerrain.PitSoftness(mid.x, mid.y), "pit is soft sand");
        }
    }
}
