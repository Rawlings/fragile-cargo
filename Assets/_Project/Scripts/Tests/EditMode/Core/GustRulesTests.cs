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
    /// <summary>Lane BEAT2 (D-beat2): the salt-pan gusts. Pure rules + where the site stands in the route's beat gap.</summary>
    public class GustRulesTests
    {
        private static GustRules.Tune C() => GustRules.Tune.Default;
        private const float Dt = 0.02f;

        [Test]
        public void TheCycleHasACalmAWarningAGustAndALullInThatOrder()
        {
            GustRules.Tune c = C();
            Assert.AreEqual(0f, GustRules.Strength(0.5f, c)); Assert.AreEqual(0f, GustRules.Curtain(0.5f, c));
            float tw = c.Calm + 0.5f * c.Warn;
            Assert.AreEqual(0f, GustRules.Strength(tw, c), "the warning is not wind"); Assert.AreEqual(0.5f, GustRules.Curtain(tw, c), 1e-4f);
            float peak = c.Calm + c.Warn + 0.5f * c.Blow;
            Assert.AreEqual(1f, GustRules.Strength(peak, c), 1e-4f); Assert.AreEqual(1f, GustRules.Curtain(peak, c));
            Assert.AreEqual(0f, GustRules.Strength(c.Period - 0.2f, c), "lull"); Assert.Greater(c.Period, c.Calm + c.Warn + c.Blow + 0.5f);
            Assert.AreEqual(GustRules.Strength(3.3f, c), GustRules.Strength(3.3f + c.Period, c), 1e-4f, "periodic");
        }

        [Test]
        public void TheWarningGivesAtLeastTwoSecondsAndCountsDown()
        {
            GustRules.Tune c = C();
            Assert.GreaterOrEqual(c.Warn, 2f);
            Assert.AreEqual(c.Warn, GustRules.SecondsToGust(c.Calm, c), 1e-4f);
            Assert.AreEqual(0f, GustRules.SecondsToGust(c.Calm + c.Warn + 1f, c));
            Assert.AreEqual(c.Calm + c.Warn + c.Period - (c.Calm + c.Warn + c.Blow) , GustRules.SecondsToGust(c.Calm + c.Warn + c.Blow, c), 1e-3f);
        }

        [Test]
        public void ASailRisesWhileHeldStaysUpForTheLingerThenFalls()
        {
            GustRules.Tune c = C(); float up = 0f, hold = 0f;
            for (float t = 0f; t < 1.2f; t += Dt) GustRules.StepSail(ref up, ref hold, true, Dt, c);
            Assert.AreEqual(1f, up, 1e-3f, "taut inside ~1 s");
            for (float t = 0f; t < c.Linger - 0.2f; t += Dt) GustRules.StepSail(ref up, ref hold, false, Dt, c);
            Assert.AreEqual(1f, up, 1e-3f, "still up inside the linger");
            for (float t = 0f; t < 0.5f + 1f / c.Lower; t += Dt) GustRules.StepSail(ref up, ref hold, false, Dt, c);
            Assert.AreEqual(0f, up, 1e-3f, "falls by itself once nobody holds it");
        }

        [Test]
        public void ATautSailShelterstheRoadBehindItAndOnlyThere()
        {
            GustRules.Tune c = C();
            Assert.AreEqual(1f, GustRules.Shelter(c.Panel0, 0f, 0f, 0f, c), 1e-4f, "no sail up: full wind");
            Assert.AreEqual(c.ShelterFloor, GustRules.Shelter(c.Panel0, 1f, 0f, 0f, c), 1e-4f);
            Assert.AreEqual(c.ShelterFloor, GustRules.Shelter(c.Panel0 + c.ShadowCore - 0.1f, 1f, 0f, 0f, c), 0.02f);
            Assert.AreEqual(1f, GustRules.Shelter(c.Panel0 + c.ShadowCore + c.ShadowFade + 1f, 1f, 0f, 0f, c), 1e-4f);
            float half = 0.5f * GustRules.Shelter(c.Panel0, 0.5f, 0f, 0f, c) + 0.5f * 1f;
            Assert.Greater(GustRules.Shelter(c.Panel0, 0.5f, 0f, 0f, c), c.ShelterFloor, "half up = half sheltered");
            Assert.Less(half, 1f);
        }

        [Test]
        public void ThreeSailsCoverMostButNotAllOfTheZoneSoRidersMustSplitUp()
        {
            GustRules.Tune c = C(); int covered = 0, total = 0;
            for (float s = 0f; s <= c.Length; s += 1f) { total++; if (GustRules.Shelter(s, 1f, 1f, 1f, c) < 0.5f) covered++; }
            Assert.Greater(covered / (float)total, 0.68f, "three hands cover most of the zone");
            int one = 0; for (float s = 0f; s <= c.Length; s += 1f) if (GustRules.Shelter(s, 1f, 0f, 0f, c) < 0.5f) one++;
            Assert.Less(one / (float)total, 0.45f, "one hand covers well under half: a second and third rider matter");
            Assert.Less(covered / (float)total, 1f);
        }

        [Test]
        public void PanelsAreOrderedAndInsideTheZone()
        {
            GustRules.Tune c = C();
            Assert.Less(c.Panel0, c.Panel1); Assert.Less(c.Panel1, c.Panel2);
            Assert.Greater(c.Panel0 - c.ShadowCore, 0f); Assert.Less(c.Panel2 + c.ShadowCore + c.ShadowFade, c.Length + c.EdgeFade);
            Assert.Greater(c.Panel1 - c.Panel0, 2f * c.ShadowCore - 1f, "shadows do not pile onto each other (each hand matters)");
        }

        [Test]
        public void ThePushIsCappedAndDoesNotRunAwayOnAParkedRig()
        {
            GustRules.Tune c = C();
            float v = 0f, lat = 0f; float t = c.Calm + c.Warn;
            for (int i = 0; i < 20000; i++)   // 400 s parked in the zone (s = 50), never steered
            {
                float w = GustRules.WindAt(50f, lat, t, 0f, 0f, 0f, c);
                v += GustRules.PushDv(v, w, Dt, c);
                if (w <= 0f) v = Mathf.MoveTowards(v, 0f, 3f * Dt);
                lat -= v * Dt; t = GustRules.Advance(t, Dt, c);
                Assert.LessOrEqual(v, c.LatCap + 1e-3f);
            }

            Assert.Greater(lat, -(c.MaxLee + 2.5f), "a parked rig is never blown further than the leeward limit (" + lat + " m)");
        }

        [Test]
        public void SoloGuaranteeAnUnsheltedRigIsNudgedNotBlownOffAndLosesNoTime()
        {
            GustRules.Tune c = C();
            foreach (float v in new[] { 4f, 8f, 12f, 16f })
            {
                float drift = GustRules.WorstDrift(v, c);
                Assert.Less(drift, c.MaxLee + 2.5f, "worst unsteered drift at " + v + " m/s = " + drift + " m");
            }

            Assert.AreEqual(0f, GustRules.PushDv(0f, 0f, Dt, c), "no wind, no push");
            Assert.AreEqual(0f, GustRules.WindAt(-20f, 0f, c.Calm + c.Warn + 2f, 0f, 0f, 0f, c), "outside the zone no wind");
            Assert.AreEqual(0f, GustRules.WindAt(c.Length + 20f, 0f, c.Calm + c.Warn + 2f, 0f, 0f, 0f, c));
            // nothing here waits: the device exposes no countdown and no latch, and the cycle is exactly one period long
            Assert.Less(c.Period, 45f);
        }

        [Test]
        public void AFastDriverStillFeelsItButCanSteerBackWithRoomToSpare()
        {
            GustRules.Tune c = C();
            float drift = GustRules.WorstDrift(12f, c);
            Assert.Greater(drift, 1.0f, "a gust that moves nothing is not a beat (" + drift + " m)");
            Assert.Less(drift, 8f, "the 12 m road plus its flat 8 m corridor holds it");
        }

        [Test]
        public void OnlyUnlashedRidersInAFullGustAreBlownAndALashedHandIsNot()
        {
            GustRules.Tune c = C();
            Assert.IsTrue(GustRules.RiderBlown(GustRules.WindAt(50f, 0f, c.Calm + c.Warn + 0.5f * c.Blow, 0f, 0f, 0f, c), c));
            Assert.IsFalse(GustRules.RiderBlown(GustRules.WindAt(c.Panel1, 0f, c.Calm + c.Warn + 0.5f * c.Blow, 0f, 1f, 0f, c), c), "a rider in a taut sail's lee stays on their feet");
            Assert.IsFalse(GustRules.RiderBlown(GustRules.WindAt(50f, 0f, 0.5f, 0f, 0f, 0f, c), c), "calm");
        }

        [Test]
        public void ReplicatedFieldsFitTheGenericSlapState()
        {
            // SaltGust.Capture: Pos = (up0, up1, up2), A = cycle time (0..Period), B = current gust strength
            GustRules.Tune c = C();
            Assert.Less(c.Period, 1000f);
            Assert.AreEqual(3, GustRules.Panels);
        }

        // ------------------------------------------------------------ where the site stands
        [Test]
        public void TheGustSiteFillsTheSaltPanGapBetweenTheTwoDriftsInsideTheSaltPanZone()
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.SaltGust);
            GustRules.Tune c = C();
            Assert.IsTrue(st.Flat); Assert.IsFalse(st.Trench);
            float zoneStart = DesertLayout.BiomeEdge[(int)DesertBiomes.Zone.SaltPan - 1], zoneEnd = DesertLayout.BiomeEdge[(int)DesertBiomes.Zone.SaltPan];
            Assert.Greater(st.Arc, zoneStart + DesertBiomes.GateRun); Assert.Less(st.Arc + c.Length, zoneEnd - DesertBiomes.GateRun);
            Assert.Greater(st.Arc, DesertLayout.SaltDriftEnd[0] + 10f, "past the first dust drift");
            Assert.Less(st.Arc + c.Length, DesertLayout.SaltDriftStart[1] - 40f, "well before the second drift and the wagon field");
        }

        [Test]
        public void TheGustRoadIsStraightFlatAndHasThePanOnTheWindwardRight()
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.SaltGust);
            GustRules.Tune c = C();
            float lo = float.MaxValue, hi = float.MinValue;
            for (float s = -10f; s <= c.Length + 10f; s += 3f)
            {
                float[] ta = DesertLayout.TrackArc; int k = 1; while (k < ta.Length - 1 && ta[k] < st.Arc + s) k++;
                Vector2 p = Vector2.Lerp(DesertLayout.Track[k - 1], DesertLayout.Track[k], Mathf.Clamp01((st.Arc + s - ta[k - 1]) / Mathf.Max(ta[k] - ta[k - 1], 1e-4f))) - st.F.P;
                Assert.Less(Mathf.Abs(Vector2.Dot(p, st.F.R)), 14f, "road within 14 m (the device measures the lee limit from the REAL road via sampled lateral offsets) of the site's straight line at s=" + s);
                float h = DesertLayout.TrackElev[k]; lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);   // the ROAD's own height
            }

            Assert.Less((hi - lo) / (c.Length + 20f), DesertLayout.MaxGrade, "the run is a steady descent under the route grade cap, ~14 % (" + (hi - lo) + " m): a known compromise, the only dry stretch between the two drifts (D-beat2)");
            Vector2 pan = DesertRegionC.PanCentre - st.F.P;
            Assert.Greater(Vector2.Dot(pan, st.F.R), 20f, "the pan basin is to the RIGHT, so the wind (blowing toward the left) pushes AWAY from it");
        }

        [Test]
        public void TheGustSiteAddsNoTerrainAndKeepsClearOfTheOtherSites()
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.SaltGust);
            for (float s = -30f; s <= 140f; s += 10f)
                foreach (float l in new[] { -14f, -7.5f, 0f, 8.4f, 14f }) { Vector2 p = SlapstickTerrain.World(st, s, l); Assert.AreEqual(0f, SlapstickTerrain.Delta(p.x, p.y), 0f, "no terrain delta at s=" + s + " l=" + l); }
            foreach (SlapstickTerrain.Site b in SlapstickTerrain.Sites)
                if (b.Id != st.Id) Assert.Greater(Vector2.Distance(st.F.P, b.F.P), 300f, b.Id.ToString());
        }

        [Test]
        public void TheDesignerConfigDefaultsAreTheTestedTune()
        {
            Assert.AreEqual(2.2f, GustRules.Tune.Default.Accel);
            Assert.AreEqual(GustRules.Tune.Default.Period, GustRules.Tune.Default.Calm + GustRules.Tune.Default.Warn + GustRules.Tune.Default.Blow + 1.5f, 1e-4f, "1.5 s lull");
        }

        [Test]
        public void TheBeatGapAuditNoRiderBeatGapIsLongerThanTheDuneSeaAndTheSaltPanRunWasTheWorst()
        {
            // Audit (D-beat2): every slapstick site + the wadi / canyon / temple-steps set pieces (rider jobs), ascending route arc, pyramid ignored. Driver-only kickers are NOT counted.
            var arcs = new System.Collections.Generic.List<float>();
            foreach (SlapstickTerrain.Site s in SlapstickTerrain.Sites) if (s.Id != SlapstickTerrain.SiteId.SaltGust && s.Id != SlapstickTerrain.SiteId.Causeway) arcs.Add(s.Arc);   // BEAT3: the causeway also closes the temple -> gusts gap
            arcs.Add(DesertLayout.WadiArc); arcs.Add(DesertLayout.WadiArc + 120f); arcs.Add(DesertLayout.WadiArc + 250f);   // ford, pond, broken bridge
            arcs.Add(DesertLayout.LedgeArc); arcs.Add(DesertLayout.TempleLedgeArc);
            arcs.Add(CanyonSetPieces.ChasmArc); arcs.Add(CanyonSetPieces.SqueezeArc); arcs.Add(CanyonSetPieces.DropArc0); arcs.Add(CanyonSetPieces.BridgeArc);
            float end = DesertLayout.TrackLength, start = DesertLayout.TrackArc[DesertLayout.SpiralCount];
            float before = Gap(arcs, start, end, out float atBefore);
            Assert.Greater(atBefore, DesertLayout.TempleLedgeArc - 1f, "before BEAT2 the longest rider-beat gap was the stretch after the temple steps (" + before + " m from " + atBefore + ")");
            Assert.Greater(before, 1400f);
            arcs.Add(SlapstickTerrain.Get(SlapstickTerrain.SiteId.SaltGust).Arc + 0.5f * C().Length);
            float after = Gap(arcs, start, end, out float atAfter);
            TestContext.WriteLine("longest rider-beat gap: before " + before + " m (from " + atBefore + "), after " + after + " m (from " + atAfter + ")");
            Assert.Less(after, 1250f, "after BEAT2 no rider-beat gap beyond the dune-sea start (" + after + " m from " + atAfter + ")");
            Assert.Less(Gap2(arcs, DesertLayout.TempleLedgeArc, end), 1000f, "the post-temple run is now split in two (temple steps -> gusts is the longer half)");
        }

        private static float Gap(System.Collections.Generic.List<float> arcs, float start, float end, out float at)
        {
            var l = new System.Collections.Generic.List<float>(arcs) { start, end }; l.Sort(); float worst = 0f; at = start;
            for (int i = 1; i < l.Count; i++) if (l[i] >= start && l[i - 1] >= start && l[i] - l[i - 1] > worst) { worst = l[i] - l[i - 1]; at = l[i - 1]; }
            return worst;
        }

        private static float Gap2(System.Collections.Generic.List<float> arcs, float from, float end)
        {
            var l = new System.Collections.Generic.List<float> { from, end }; foreach (float a in arcs) if (a > from && a < end) l.Add(a); l.Sort(); float worst = 0f;
            for (int i = 1; i < l.Count; i++) worst = Mathf.Max(worst, l[i] - l[i - 1]);
            return worst;
        }

        // Lane SOFTLOCK desk review: crate security under the push, and bounded rest positions for parked rigs at any point of the zone.
        [Test]
        public void SoftlockPeakLateralPushIsGentlerThanACratesBedFrictionSoNoCageImpactIsNeeded()
        {
            GustRules.Tune c = C();
            Assert.Less(c.Accel, 0.3f * 9.81f, "peak lateral accel (m/s^2) below even a 0.3 mu crate-on-bed grip");
            Assert.LessOrEqual(GustRules.PushDv(0f, 1f, Dt, c), c.Accel * Dt + 1e-6f);
            Assert.Less(c.MinMass, 1000f); Assert.Greater(c.MinMass, 80f, "the 80 kg crate is never pushed on its own (it rides the trailer)");
        }

        [Test]
        public void SoftlockAParkedRigAnywhereInTheZoneRestsNoFurtherThanTheLeewardLimitPlusItsSlide()
        {
            GustRules.Tune c = C(); float slide = c.LatCap * c.LatCap / (2f * 3f);
            for (float s0 = 0f; s0 <= c.Length; s0 += 9f)
            {
                float v = 0f, lat = 0f, t = 0f, worst = 0f;
                for (int i = 0; i < 40000; i++)
                {
                    float w = GustRules.WindAt(s0, lat, t, 0f, 0f, 0f, c); v += GustRules.PushDv(v, w, Dt, c);
                    if (w <= 0f) v = Mathf.MoveTowards(v, 0f, 3f * Dt);
                    lat -= v * Dt; t = GustRules.Advance(t, Dt, c); worst = Mathf.Max(worst, -lat);
                }

                Assert.LessOrEqual(worst, c.MaxLee + slide + 0.1f, "s=" + s0);
            }
        }

        [Test]
        public void SoftlockNoWindOutsideTheZoneOrWithAZeroStrengthCycleSoNothingNullOrPushedAtTheEnds()
        {
            GustRules.Tune c = C(); float peak = c.Calm + c.Warn + 0.5f * c.Blow;
            Assert.AreEqual(0f, GustRules.WindAt(-1f, 0f, peak, 0f, 0f, 0f, c)); Assert.AreEqual(0f, GustRules.WindAt(c.Length + 1f, 0f, peak, 0f, 0f, 0f, c));
            Assert.AreEqual(0f, GustRules.PushDv(5f, 1f, Dt, c), "already at the cap: no more push");
        }

        // Lane SAILART: Own_Gust_Sail_01 / Plate (Tools/blender/props_gusts.py) must match what DesertSlapstick.Gust.cs and the collider assume.
        private static string GustManifest([CallerFilePath] string here = "")
        {
            string dir = Path.GetDirectoryName(here); for (int i = 0; i < 5; i++) dir = Path.GetDirectoryName(dir);
            string path = Path.Combine(Path.GetDirectoryName(dir), "Assets", "_Project", "Art", "Own", "Gust", "manifest.json"); Assert.IsTrue(File.Exists(path), "run Tools/blender/props_gusts.py: " + path); return path;
        }

        [Test]
        public void GustModelsMatchTheBuilderDimensions()
        {
            string j = File.ReadAllText(GustManifest());
            float Num(string pat) => float.Parse(Regex.Match(j, pat, RegexOptions.Singleline).Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.AreEqual(4.7f, Num("\"mast_top\":\\s*([0-9.]+)"), 1e-4f, "mast tops reach the boom at 4.7 m (builder boom y)");
            Assert.AreEqual(4.6f, Num("\"mast_y\":\\s*([0-9.]+)"), 1e-4f, "masts at +-4.6 m along the route");
            Assert.AreEqual(9.4f, Num("\"boom_len\":\\s*([0-9.]+)"), 1e-4f); Assert.AreEqual(3f, Num("\"plate\":\\s*([0-9.]+)"), 1e-4f); Assert.AreEqual(0.18f, Num("\"deck_top\":\\s*([0-9.]+)"), 1e-4f, "deck top == the 0.18 m collider top");
            Assert.AreEqual(4.7f, Num("\"canvas_pivot_y\":\\s*([0-9.]+)"), 1e-4f, "Canvas pivot = the boom axis (mast_top), so the lean rotates about the boom");
            Assert.AreEqual(9f, Num("\"Canvas\":\\s*\\[\\s*[0-9.]+,\\s*([0-9.]+)"), 0.2f, "cloth 9 m along the route");
            Assert.AreEqual(3f, Num("Own_Gust_Plate_01.*?\"size_m\":\\s*\\[\\s*([0-9.]+)"), 0.4f, "plate footprint (ring bolt lead rope may overhang a little)");
        }
    }
}
