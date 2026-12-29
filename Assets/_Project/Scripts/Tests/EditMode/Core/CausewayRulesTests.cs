using FragileCargo.Core.Level;
using FragileCargo.Core.Slapstick;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>Lane BEAT3 (D-beat3): the crumbling crater-rim causeway. Pure rules, solo bounds, crate safety, site placement, model manifest.</summary>
    public class CausewayRulesTests
    {
        private static CausewayRules.Tune C() => CausewayRules.Tune.Default;
        private const float Dt = 0.02f;

        [Test]
        public void SlabsAreOrderedInsideTheZoneAndAlternateTheirSag()
        {
            CausewayRules.Tune c = C();
            for (int i = 0; i < CausewayRules.Slabs; i++) { Assert.GreaterOrEqual(c.SlabStart(i), 4f); Assert.LessOrEqual(c.SlabStart(i) + c.SlabLen, c.Length - 4f); }
            Assert.Greater(c.Slab1, c.Slab0 + c.SlabLen + 2f); Assert.Greater(c.Slab2, c.Slab1 + c.SlabLen + 2f);
            Assert.AreNotEqual(CausewayRules.Bias(0), CausewayRules.Bias(1)); Assert.AreEqual(CausewayRules.Bias(0), CausewayRules.Bias(2));
            Assert.AreEqual(-1, CausewayRules.SlabAt(c.Slab0 - 0.1f, c)); Assert.AreEqual(1, CausewayRules.SlabAt(c.Slab1 + 1f, c));
        }

        [Test]
        public void OneRiderOnTheBallastPlateNearlyLevelsASlabAndARigOnItLevelsItFully()
        {
            CausewayRules.Tune c = C();
            Assert.AreEqual(0f, CausewayRules.Level(0f, 0f, c));
            Assert.Greater(CausewayRules.Level(75f, 0f, c), 0.8f, "one 75 kg rider");
            Assert.AreEqual(1f, CausewayRules.Level(2000f, 0f, c));
            Assert.AreEqual(c.RigLeanMax, CausewayRules.Level(0f, 1f, c), 1e-4f, "a rig hugging the high edge alone gets only its lean credit");
            Assert.Less(c.RigLeanMax, 0.5f, "hugging never fully solves it: the riders matter");
        }

        [Test]
        public void RigLeanIsZeroOnTheLowHalfAndFullTowardTheHighEdge()
        {
            CausewayRules.Tune c = C();
            Assert.AreEqual(0f, CausewayRules.RigLean(-2f, -1, c), "bias -1 sags left: left of centre is the low half");
            Assert.AreEqual(1f, CausewayRules.RigLean(c.RigLeanRef + 1f, -1, c), 1e-4f);
            Assert.AreEqual(1f, CausewayRules.RigLean(-c.RigLeanRef - 1f, 1, c), 1e-4f);
        }

        [Test]
        public void ASlabSagsSlowlyWhenUnheldAndRightsItselfFaster()
        {
            CausewayRules.Tune c = C(); float sag = 1f;
            for (float t = 0f; t < 1.3f / c.LevelRate; t += Dt) CausewayRules.StepSag(ref sag, 1f, Dt, c);
            Assert.AreEqual(0f, sag, 1e-3f, "levels in ~1.4 s");
            float t2 = 0f; while (sag < 0.99f && t2 < 30f) { CausewayRules.StepSag(ref sag, 0f, Dt, c); t2 += Dt; }
            Assert.Greater(t2, 3.5f, "heavy stone: several seconds to sag again, so a rider can hop off after the rig passes"); Assert.Less(t2, 6f);
        }

        [Test]
        public void ALevelSlabDoesNotPushAndASaggedOneDoesTowardItsLowSideOnly()
        {
            CausewayRules.Tune c = C();
            Assert.AreEqual(0f, CausewayRules.PushDv(0f, 0f, 1f, 1f, Dt, c));
            float dv = CausewayRules.PushDv(0f, 1f, 1f, 1f, Dt, c); Assert.AreEqual(c.Accel * Dt, dv, 1e-6f);
            Assert.AreEqual(0f, CausewayRules.PushDv(c.LatCap, 1f, 1f, 1f, Dt, c), "at the speed cap");
            Assert.AreEqual(0f, CausewayRules.PushDv(0f, 1f, 1f, 0f, Dt, c), "no room left at the road edge");
            Assert.AreEqual(1f, CausewayRules.LowRoom(2f, -1, c), "right of centre on a left-sagging slab: the high half, full room");
            Assert.AreEqual(0f, CausewayRules.LowRoom(-c.MaxLow, -1, c), 1e-4f);
        }

        [Test]
        public void SoloBoundNoRigThatNeverSteersIsCarriedPastTheRoadEdgeAtAnySpeedAndCostsNoTime()
        {
            CausewayRules.Tune c = C(); float slide = c.LatCap * c.LatCap / (2f * 3f);
            foreach (float v in new[] { 0.5f, 3f, 6f, 9f, 12f, 16f })
            {
                float w = CausewayRules.WorstSoloLateral(v, c);
                Assert.LessOrEqual(w, c.MaxLow + slide + 0.2f, "speed " + v); Assert.Less(w, 5.9f, "inside the 6 m half road at speed " + v);
            }
        }

        [Test]
        public void SoloACrateSafePushIsGentlerThanACratesBedFrictionAndTheCrateAloneIsNeverPushed()
        {
            CausewayRules.Tune c = C();
            Assert.Less(c.Accel, 0.3f * 9.81f); Assert.LessOrEqual(CausewayRules.PushDv(0f, 1f, 1f, 1f, Dt, c), c.Accel * Dt + 1e-6f);
            Assert.Greater(c.MinMass, 80f, "the 80 kg crate rides the trailer and is never pushed on its own");
        }

        [Test]
        public void SoloAParkedRigAnywhereOnASlabRestsWithinTheLowLimitAndCanDriveOut()
        {
            CausewayRules.Tune c = C();
            for (int i = 0; i < CausewayRules.Slabs; i++)
            {
                int b = CausewayRules.Bias(i); float v = 0f, lat = 0f;
                for (int k = 0; k < 4000; k++) { v += CausewayRules.PushDv(v * b, 1f, 1f, CausewayRules.LowRoom(lat, b, c), Dt, c) * b; lat += v * Dt; if (CausewayRules.PushDv(v * b, 1f, 1f, CausewayRules.LowRoom(lat, b, c), Dt, c) <= 0f) v = Mathf.MoveTowards(v, 0f, 3f * Dt); }
                Assert.LessOrEqual(Mathf.Abs(lat), c.MaxLow + 1.8f); Assert.AreEqual(0f, CausewayRules.PushDv(0f, 1f, 1f, CausewayRules.LowRoom(c.MaxLow * b, b, c), Dt, c), "no push at the limit, so reversing/steering out is free");
            }
        }

        [Test]
        public void RiderSlipsOnlyOnAClearlySaggedSlabAndRollIsSmallAndSignedByTheBias()
        {
            CausewayRules.Tune c = C();
            Assert.IsFalse(CausewayRules.RiderSlips(0.2f, c)); Assert.IsTrue(CausewayRules.RiderSlips(1f, c));
            Assert.AreEqual(c.MaxTiltDeg, CausewayRules.RollDeg(1f, -1, c)); Assert.AreEqual(-c.MaxTiltDeg, CausewayRules.RollDeg(1f, 1, c)); Assert.AreEqual(0f, CausewayRules.RollDeg(0f, 1, c));
            Assert.LessOrEqual(c.MaxTiltDeg, 5f, "visual roll only: edges stay within ~0.4 m of the road");
        }

        [Test]
        public void TheSiteIsLastFlatInsideTheSunkenCityZoneAndSplitsTheTempleToGustsGap()
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.Causeway); CausewayRules.Tune c = C();
            Assert.AreEqual((int)SlapstickTerrain.SiteId.Causeway, SlapstickTerrain.Count - 1, "enum value added LAST"); Assert.IsTrue(st.Flat); Assert.IsFalse(st.Trench);
            Assert.Greater(st.Arc, DesertLayout.BiomeEdge[(int)DesertBiomes.Zone.SunkenCity - 1] + DesertBiomes.GateRun); Assert.Less(st.Arc + c.Length, DesertLayout.BiomeEdge[(int)DesertBiomes.Zone.SunkenCity] - DesertBiomes.GateRun);
            float centre = st.Arc + 0.5f * c.Length, gust = SlapstickTerrain.Get(SlapstickTerrain.SiteId.SaltGust).Arc + 54f;
            Assert.Less(centre - DesertLayout.TempleLedgeArc, 560f); Assert.Less(gust - centre, 560f, "temple steps -> gusts (0.93 km) is now two ~0.5 km halves");
            foreach (SlapstickTerrain.Site b in SlapstickTerrain.Sites) if (b.Id != st.Id) Assert.Greater(Vector2.Distance(st.F.P, b.F.P), 300f, b.Id.ToString());
            for (float s = -30f; s <= 130f; s += 10f) foreach (float l in new[] { -14f, 0f, 14f }) { Vector2 p = SlapstickTerrain.World(st, s, l); Assert.AreEqual(0f, SlapstickTerrain.Delta(p.x, p.y), 0f); }
        }

        [Test]
        public void TheRoadUnderTheCausewayClimbsGentlyAndSweepsLessThanTwentyFiveDegrees()
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.Causeway); CausewayRules.Tune c = C();
            float[] ta = DesertLayout.TrackArc; int k0 = 1, k1 = 1; while (ta[k0] < st.Arc) k0++; k1 = k0; while (ta[k1] < st.Arc + c.Length) k1++;
            float grade = (DesertLayout.TrackElev[k1] - DesertLayout.TrackElev[k0]) / (ta[k1] - ta[k0]);
            Assert.Less(Mathf.Abs(grade), 0.10f, "mean grade " + grade);
            float turn = Mathf.Abs(Vector2.SignedAngle((DesertLayout.Track[k0] - DesertLayout.Track[k0 - 1]).normalized, (DesertLayout.Track[k1] - DesertLayout.Track[k1 - 1]).normalized));
            Assert.Less(turn, 25f, "sweep " + turn);
        }

        private static string Manifest([CallerFilePath] string here = "")
        {
            string dir = Path.GetDirectoryName(here); for (int i = 0; i < 5; i++) dir = Path.GetDirectoryName(dir);
            string path = Path.Combine(Path.GetDirectoryName(dir), "Assets", "_Project", "Art", "Own", "Causeway", "manifest.json"); Assert.IsTrue(File.Exists(path), "run Tools/blender/props_causeway.py: " + path); return path;
        }

        [Test]
        public void CausewayModelsMatchTheTuneAndTheBuilderColliders()
        {
            string j = File.ReadAllText(Manifest()); CausewayRules.Tune c = C();
            float Num(string pat) => float.Parse(Regex.Match(j, pat, RegexOptions.Singleline).Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.AreEqual(c.SlabLen, Num("\"slab_len\":\\s*([0-9.]+)"), 1e-4f); Assert.AreEqual(2f * c.SlabHalf, Num("\"slab_width\":\\s*([0-9.]+)"), 1e-4f);
            Assert.AreEqual(0.18f, Num("\"plate_deck_top\":\\s*([0-9.]+)"), 1e-4f, "deck top == the 0.18 m ballast collider top"); Assert.AreEqual(3f, Num("\"plate\":\\s*([0-9.]+)"), 1e-4f);
            Assert.AreEqual(3f, Num("Own_Causeway_Gauge_01.*?\"hook\":\\s*\\[\\s*[-0-9.]+,\\s*[-0-9.]+,\\s*([0-9.]+)"), 1e-4f, "hook height, mirrored in the builder's fallback");
            Assert.AreEqual(c.SlabLen, Num("Own_Causeway_Slab_01.*?\"size_m\":\\s*\\[\\s*[0-9.]+,\\s*([0-9.]+)"), 0.3f, "slab modelled to its tuned length (chipped ends included)");
        }

        [Test]
        public void ClearanceTheKerbAndTheDeckNeverRiseMoreThanTwentyCentimetresAboveTheRoadSkin()
        {
            string j = File.ReadAllText(Manifest());
            float top = float.Parse(Regex.Match(j, "Own_Causeway_Slab_01.*?\"bounds_max\":\\s*\\[\\s*[-0-9.]+,\\s*[-0-9.]+,\\s*([-0-9.]+)", RegexOptions.Singleline).Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.Less(top, 0.2f, "highest point of the slab model above its deck datum (road skin + 0.04): wheels never visibly sink deeper");
        }
    }
}
