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
    /// <summary>Lane AVENUE (D-avenue-1): the runaway wheel of the Sunken City avenue. Pure rules + where the site stands.</summary>
    public class WheelChaseRulesTests
    {
        private static WheelChaseRules.Tune Cfg() => WheelChaseRules.Tune.Default;
        private const float Dt = 0.02f;

        private static WheelChaseRules.Wheel Run(WheelChaseRules.Tune c, System.Func<WheelChaseRules.Wheel, float, (bool l, bool r)> levers, out float seconds)
        {
            var w = WheelChaseRules.Release(new WheelChaseRules.Wheel()); seconds = 0f;
            while (w.Phase != WheelChaseRules.Phase.Cooldown && seconds < 120f) { var (l, r) = levers(w, seconds); w = WheelChaseRules.Step(w, Dt, l, r, false, c); seconds += Dt; }
            return w;
        }

        [Test]
        public void ReleasingWakesOnlyAnArmedWheel()
        {
            var w = WheelChaseRules.Release(new WheelChaseRules.Wheel());
            Assert.AreEqual(WheelChaseRules.Phase.Rolling, w.Phase);
            w.S = 40f;
            Assert.AreEqual(40f, WheelChaseRules.Release(w).S, "a rolling wheel is not re-released");
        }

        [Test]
        public void WithNoLeverTheWheelRollsTheWholeRunThenCrumblesByItself()
        {
            WheelChaseRules.Tune c = Cfg();
            WheelChaseRules.Wheel w = Run(c, (x, t) => (false, false), out float secs);
            Assert.AreEqual(WheelChaseRules.Phase.Cooldown, w.Phase);
            Assert.AreEqual(0, w.Side, "never diverted");
            Assert.AreEqual(c.Length, w.S, 0.01f, "crumbled at the end of the avenue");
            Assert.Less(secs, 2f * c.Length / c.Speed + 6f, "the chase lasts seconds, not minutes (" + secs + " s)");
        }

        [Test]
        public void SoloGuaranteeTheWholeCycleEndsOnItsOwnWellInsideAMinute()
        {
            WheelChaseRules.Tune c = Cfg();
            Run(c, (x, t) => (false, false), out float secs);
            Assert.Less(secs + c.RearmSeconds, WheelChaseRules.MaxCycleSeconds(c), "bound is honest");
            Assert.Less(WheelChaseRules.MaxCycleSeconds(c), 45f, "release -> armed again with nobody pressing anything: " + WheelChaseRules.MaxCycleSeconds(c) + " s");
            // an armed-again wheel is bitwise fresh
            var w = Run(c, (x, t) => (false, false), out _);
            for (float t = 0f; t < c.RearmSeconds + 1f; t += Dt) w = WheelChaseRules.Step(w, Dt, false, false, false, c);
            Assert.AreEqual(WheelChaseRules.Phase.Armed, w.Phase);
            Assert.AreEqual(0f, w.S); Assert.IsFalse(w.LatchL || w.LatchR);
        }

        [Test]
        public void ARigSittingInTheTriggerZoneHoldsTheWheelInCooldownButNeverRollsIt()
        {
            WheelChaseRules.Tune c = Cfg();
            var w = Run(c, (x, t) => (false, false), out _);
            for (float t = 0f; t < 3f * c.RearmSeconds; t += Dt) w = WheelChaseRules.Step(w, Dt, false, false, true, c);
            Assert.AreEqual(WheelChaseRules.Phase.Cooldown, w.Phase, "waits for the zone to clear before it re-arms (no instant re-release under a rig)");
            w = WheelChaseRules.Step(w, Dt, false, false, false, c);
            Assert.AreEqual(WheelChaseRules.Phase.Armed, w.Phase);
        }

        [Test]
        public void ALeftLeverStampedInItsWindowSendsTheWheelIntoTheLeftChannelAndItStopsOffTheRoad()
        {
            WheelChaseRules.Tune c = Cfg();
            WheelChaseRules.Wheel w = Run(c, (x, t) => (x.S > c.SwitchS - 10f, false), out _);
            Assert.AreEqual(-1, w.Side);
            Assert.Less(w.S, c.Length, "stopped well short of the end of the avenue");
            Assert.AreEqual(1f, w.Div, 0.001f);
            Assert.AreEqual(-c.ChannelLat, WheelChaseRules.Lateral(w, c), 0.01f, "parked in the left channel");
        }

        [Test]
        public void ASecondChanceRightLeverWorksWhenTheFirstWasMissed()
        {
            WheelChaseRules.Tune c = Cfg();
            WheelChaseRules.Wheel w = Run(c, (x, t) => (false, x.S > c.SwitchS2 - 10f), out _);
            Assert.AreEqual(1, w.Side);
            Assert.AreEqual(c.ChannelLat, WheelChaseRules.Lateral(w, c), 0.01f);
            Assert.Greater(w.S, c.SwitchS, "it got past the first switch point first");
        }

        [Test]
        public void ALeverStampedTooEarlyOrTooLateDoesNothing()
        {
            WheelChaseRules.Tune c = Cfg();
            WheelChaseRules.Wheel early = Run(c, (x, t) => (x.S < c.SwitchS - c.LeverReach - 1f, false), out _);
            Assert.AreEqual(0, early.Side, "stamped before the window opened");
            WheelChaseRules.Wheel late = Run(c, (x, t) => (x.S > c.SwitchS + 0.5f, false), out _);
            Assert.AreEqual(0, late.Side, "stamped after the points");
        }

        [Test]
        public void BothLeversTakeTheLeftFirst()
        {
            WheelChaseRules.Tune c = Cfg();
            WheelChaseRules.Wheel w = Run(c, (x, t) => (true, true), out _);
            Assert.AreEqual(-1, w.Side);
        }

        [Test]
        public void TheWheelStaysInsideItsAlcoveUntilItRollsAndEntersTheRoadSmoothly()
        {
            WheelChaseRules.Tune c = Cfg();
            var w = new WheelChaseRules.Wheel();
            Assert.AreEqual(c.AlcoveLat, WheelChaseRules.Lateral(w, c), 0.001f);
            Assert.Less(Mathf.Abs(c.AlcoveLat), 12f, "close enough to the road to read as part of it");
            Assert.Greater(Mathf.Abs(c.AlcoveLat) - c.Width, 6.5f, "the sleeping wheel is off a 12 m road corridor (half 6 m)");
            float prev = WheelChaseRules.Lateral(w, c);
            for (float s = 0f; s <= c.Length; s += 0.5f)
            {
                w.S = s; float l = WheelChaseRules.Lateral(w, c);
                Assert.Less(Mathf.Abs(l - prev), 1.2f, "no teleporting sideways at s=" + s);
                if (s >= c.EntryRun) Assert.LessOrEqual(Mathf.Abs(l), 6f - 0.5f * c.Width + 0.01f, "weave stays on the 12 m road at s=" + s);
                prev = l;
            }
        }

        [Test]
        public void ARigThatKeepsDrivingOutrunsTheWheelAndAHesitantOneIsOnlyBowledForwardAtACap()
        {
            WheelChaseRules.Tune c = Cfg();
            Assert.IsFalse(WheelChaseRules.RigIsCaught(16f, c.Speed + 1f, c), "a driver at wheel speed + 1 m/s from 16 m ahead is never touched");
            Assert.IsFalse(WheelChaseRules.RigIsCaught(16f, 9f, c), "even a laden 9 m/s rig starting 16 m ahead gets through the 84 m run");
            Assert.IsTrue(WheelChaseRules.RigIsCaught(16f, 3f, c), "a crawling rig is caught");
            Assert.IsTrue(WheelChaseRules.RigIsCaught(16f, 0f, c), "so is a stopped one");
            Assert.AreEqual(0f, WheelChaseRules.BowlForward(c.Speed, c.Speed + 3f, c), "outrunning: nothing to bowl");
            Assert.AreEqual(c.BowlRig, WheelChaseRules.BowlForward(c.Speed, 0f, c), 0.001f, "a stopped rig is bowled at the cap, not at wheel speed");
            Assert.LessOrEqual(c.BowlRig, 5f, "a bowl is a bonk, not a crate-killer");
        }

        [Test]
        public void ADivertedWheelStopsDangerousBeforeItLeavesTheRoadEdge()
        {
            WheelChaseRules.Tune c = Cfg();
            var w = WheelChaseRules.Release(new WheelChaseRules.Wheel());
            float dangerousUntilDiv = -1f;
            w.LatchL = true; w.S = c.SwitchS - 0.01f; w.V = c.Speed;
            for (float t = 0f; t < 20f && w.Phase != WheelChaseRules.Phase.Cooldown; t += Dt)
            {
                w = WheelChaseRules.Step(w, Dt, false, false, false, c);
                if (WheelChaseRules.Dangerous(w)) dangerousUntilDiv = w.Div;
            }

            Assert.Less(dangerousUntilDiv, 0.61f, "no longer a threat once it is clear of the road");
            Assert.IsFalse(WheelChaseRules.Dangerous(new WheelChaseRules.Wheel()), "a sleeping wheel is harmless");
        }

        [Test]
        public void TheDesignerConfigDefaultsAreTheTestedTune()
        {
            // SlapstickConfig fields initialise from Tune.Default, so the tested numbers ARE the shipped numbers (Tune.From copies them).
            Assert.AreEqual(11f, WheelChaseRules.Tune.Default.Speed);
        }

        [Test]
        public void ReplicatedFieldsFitTheGenericSlapState()
        {
            // RunawayWheel.Capture packs phase (3 bits), side+1 (2 bits) and two latch bits into one byte
            int max = (int)WheelChaseRules.Phase.Cooldown | (2 << 3) | 32 | 64;
            Assert.LessOrEqual(max, 255);
            Assert.LessOrEqual((int)WheelChaseRules.Phase.Cooldown, 7);
        }

        // ------------------------------------------------------------ where the site stands
        private static Vector2 RoadAt(float arc)
        {
            float[] ta = DesertLayout.TrackArc; int hi = 1;
            while (hi < ta.Length - 1 && ta[hi] < arc) hi++;
            return Vector2.Lerp(DesertLayout.Track[hi - 1], DesertLayout.Track[hi], Mathf.Clamp01((arc - ta[hi - 1]) / Mathf.Max(ta[hi] - ta[hi - 1], 1e-4f)));
        }

        [Test]
        public void TheAvenueSiteStaysInsideTheSunkenCityZoneBetweenItsGateAndTheTempleLedge()
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.AvenueWheel);
            WheelChaseRules.Tune c = Cfg();
            Assert.IsTrue(st.Flat); Assert.IsFalse(st.Trench);
            float zoneStart = DesertLayout.BiomeEdge[(int)DesertBiomes.Zone.SunkenCity - 1], zoneEnd = DesertLayout.BiomeEdge[(int)DesertBiomes.Zone.SunkenCity];
            Assert.AreEqual(11890f, zoneStart, 2f, "BIOMES: sunken city starts at 11 890");
            float gateArc = DesertLayout.TempleLedgeArc - 150f;
            Assert.Greater(st.Arc, gateArc + 10f, "alcove is past the collapsed gate");
            Assert.Greater(st.Arc, zoneStart + DesertBiomes.GateRun); Assert.Less(st.Arc + c.Length, zoneEnd);
            Assert.Less(st.Arc + c.Length + 8f, DesertLayout.TempleLedgeArc - 30f, "the wheel crumbles 30+ m before the temple-steps ledge and its loot stacks");
        }

        [Test]
        public void TheAvenueRoadIsStraightAndGentleOverTheWholeRun()
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.AvenueWheel);
            WheelChaseRules.Tune c = Cfg();
            float lo = float.MaxValue, hi = float.MinValue;
            for (float s = -10f; s <= c.Length + 10f; s += 3f)
            {
                Vector2 p = RoadAt(st.Arc + s) - st.F.P;
                Assert.Less(Mathf.Abs(Vector2.Dot(p, st.F.R)), 3f, "the real road stays within 3 m of the site's straight line at s=" + s);
                Vector2 q = SlapstickTerrain.World(st, s, 0f); float h = DesertHeight.Height(q.x, q.y); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
            }

            Assert.Less(hi - lo, 5.2f, "the whole run drops/rises < 5.2 m (a 5 % grade)");
        }

        [Test]
        public void TheAvenueSiteAddsNoTerrainAndKeepsClearOfTheOtherSites()
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.AvenueWheel);
            for (float s = -30f; s <= 130f; s += 10f)
                foreach (float l in new[] { -14f, -10.5f, 0f, 10.5f, 14f }) { Vector2 p = SlapstickTerrain.World(st, s, l); Assert.AreEqual(0f, SlapstickTerrain.Delta(p.x, p.y), 0f, "no terrain delta at s=" + s + " l=" + l); }
            foreach (SlapstickTerrain.Site b in SlapstickTerrain.Sites)
                if (b.Id != st.Id) Assert.Greater(Vector2.Distance(st.F.P, b.F.P), 300f, b.Id.ToString());
            Assert.AreEqual(SlapstickTerrain.Count, SlapstickTerrain.Sites.Length);
        }

        private static string Manifest([CallerFilePath] string here = "")
        {
            string dir = Path.GetDirectoryName(here);
            for (int i = 0; i < 5; i++) dir = Path.GetDirectoryName(dir);   // Core, EditMode, Tests, Scripts, _Project -> Assets
            return Path.Combine(Path.GetDirectoryName(dir), "Assets", "_Project", "Art", "Own", "Avenue", "manifest.json");
        }

        private static float Num(string text, string pattern) => float.Parse(Regex.Match(text, pattern, RegexOptions.Singleline).Groups[1].Value, CultureInfo.InvariantCulture);

        // Lane SAILART: the reworked alcove must stay clear of the wheel's rim and hub (script measures every alcove vertex against the wheel envelope) and the plates keep the 3 x 0.18 x 3 m footprint.
        [Test]
        public void AlcoveStaysClearOfTheWheelAndPlatesKeepTheirFootprint()
        {
            string path = Manifest(); Assert.IsTrue(File.Exists(path), "run Tools/blender/props_avenue.py: " + path);
            string j = File.ReadAllText(path);
            Assert.GreaterOrEqual(Num(j, "Own_Avenue_Alcove_01.*?\"wheel_clearance_m\":\\s*([0-9.]+)"), 0.15f, "alcove vs wheel rim / hub clearance (m)");
            Assert.AreEqual(3f, Num(j, "\"plate\":\\s*([0-9.]+)"), 1e-4f); Assert.AreEqual(0.18f, Num(j, "\"deck_top\":\\s*([0-9.]+)"), 1e-4f, "deck top == collider top");
            foreach (string n in new[] { "Own_Avenue_PlateHand_01", "Own_Avenue_PlateFoot_01" })
            {
                Match sz = Regex.Match(j, n + ".*?\"size_m\":\\s*\\[\\s*([0-9.]+),\\s*([0-9.]+),\\s*([0-9.]+)", RegexOptions.Singleline); Assert.IsTrue(sz.Success, n);
                Assert.AreEqual(3f, float.Parse(sz.Groups[1].Value, CultureInfo.InvariantCulture), 0.12f, n + " width"); Assert.AreEqual(3f, float.Parse(sz.Groups[2].Value, CultureInfo.InvariantCulture), 0.12f, n + " depth");
            }
        }

        // Lane WHEELART: Own_Avenue_Wheel_01 (Tools/blender/props_avenue.py) must roll with the radius the rules and device use; reads the manifest the script writes.
        [Test]
        public void WheelModelRadiusAndWidthMatchTheTune()
        {
            string path = Manifest(); Assert.IsTrue(File.Exists(path), "run Tools/blender/props_avenue.py: " + path);
            string j = File.ReadAllText(path); WheelChaseRules.Tune t = WheelChaseRules.Tune.Default;
            Assert.AreEqual(t.Radius, Num(j, "\"radius\":\\s*([0-9.]+)"), 1e-4f, "script RADIUS constant vs Tune.Radius");
            Match sz = Regex.Match(j, "Own_Avenue_Wheel_01.*?\"size_m\":\\s*\\[\\s*([0-9.]+),\\s*([0-9.]+),\\s*([0-9.]+)", RegexOptions.Singleline);
            Assert.IsTrue(sz.Success);
            float x = float.Parse(sz.Groups[1].Value, CultureInfo.InvariantCulture), dy = float.Parse(sz.Groups[2].Value, CultureInfo.InvariantCulture), dz = float.Parse(sz.Groups[3].Value, CultureInfo.InvariantCulture);
            Assert.AreEqual(t.Radius * 2f, dy, 0.12f, "diameter along the road (rim chips may bite a little)");
            Assert.AreEqual(t.Radius * 2f, dz, 0.12f, "diameter vertical");
            Assert.LessOrEqual(x, t.Width + 0.5f, "axle width inside the hit box (half width + 0.5 m margin)");
        }

        // Lane SOFTLOCK desk review: no lever pattern, however perverse, leaves the wheel dangerous or un-rearmed for good.
        [Test]
        public void SoftlockAnyLeverPatternEndsHarmlessAndRearmsWithinTheCycleBound()
        {
            WheelChaseRules.Tune c = Cfg(); var rng = new System.Random(7);
            for (int trial = 0; trial < 200; trial++)
            {
                float a = (float)rng.NextDouble() * 12f, b = a + (float)rng.NextDouble() * 12f; bool mask = rng.Next(2) == 0, flip = rng.Next(2) == 0;
                var w = WheelChaseRules.Release(new WheelChaseRules.Wheel()); float t = 0f; bool harmlessAtEnd = false;
                while (t < WheelChaseRules.MaxCycleSeconds(c) + 1f)
                {
                    bool on = (t >= a && t <= b) == mask; w = WheelChaseRules.Step(w, Dt, flip ? on : !on, on || flip, false, c); t += Dt;
                    if (w.Phase == WheelChaseRules.Phase.Armed) { harmlessAtEnd = true; break; }
                    Assert.LessOrEqual(w.S, c.Length + 8.5f, "never runs past the run");
                }

                Assert.IsTrue(harmlessAtEnd, "trial " + trial + ": armed again inside MaxCycleSeconds");
                Assert.IsFalse(WheelChaseRules.Dangerous(w));
            }
        }

        [Test]
        public void SoftlockAParkedRigInTheTriggerNeverReArmsTheWheelAndANoDangerStateIsHeld()
        {
            WheelChaseRules.Tune c = Cfg();
            var w = WheelChaseRules.Release(new WheelChaseRules.Wheel());
            for (int i = 0; i < 20000; i++)   // 400 s with a rig parked in the trigger zone
            {
                w = WheelChaseRules.Step(w, Dt, false, false, true, c);
                if (i * Dt > WheelChaseRules.MaxCycleSeconds(c)) { Assert.AreEqual(WheelChaseRules.Phase.Cooldown, w.Phase); Assert.IsFalse(WheelChaseRules.Dangerous(w)); }
            }
        }

        [Test]
        public void SoftlockTheWheelEndsOffTheRoadWhenDivertedAndThenNeverOnItAgainBeforeRearm()
        {
            WheelChaseRules.Tune c = Cfg();
            var w = Run(c, (x, t) => (x.S >= c.SwitchS - 10f, false), out _);
            Assert.AreEqual(-1, w.Side); Assert.Greater(Mathf.Abs(WheelChaseRules.Lateral(w, c)), 8f, "parked in the channel, clear of the +-6 m road");
        }
    }
}
