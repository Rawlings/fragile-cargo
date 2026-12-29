using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class DesertSoftnessTests
    {
        private static bool InDrift(float arc)
        {
            for (int d = 0; d < DesertLayout.DriftStart.Length; d++)
                if (arc > DesertLayout.DriftStart[d] - 1f && arc < DesertLayout.DriftEnd[d] + 1f) return true;
            for (int d = 0; d < DesertLayout.SaltDriftStart.Length; d++)
                if (arc > DesertLayout.SaltDriftStart[d] - 1f && arc < DesertLayout.SaltDriftEnd[d] + 1f) return true;
            return false;
        }

        [Test]
        public void DriftZonesTurnTheRoadIntoDeepSandAndOnlyThere()
        {
            Assert.AreEqual(3, DesertLayout.DriftStart.Length, "3 drift zones (the dune-hill beat was cut: it stalled a loaded rig)");
            for (int d = 0; d < DesertLayout.DriftStart.Length; d++)
            {
                Assert.Greater(DesertLayout.DriftEnd[d] - DesertLayout.DriftStart[d], 50f, "zone " + d + " is long enough to need boards");
                float mid = (DesertLayout.DriftStart[d] + DesertLayout.DriftEnd[d]) * 0.5f;
                int i = 0;
                while (i < DesertLayout.TrackArc.Length - 1 && DesertLayout.TrackArc[i] < mid) i++;
                Assert.Greater(DesertSoftness.At(DesertLayout.Track[i].x, DesertLayout.Track[i].y), d == 3 ? 0.4f : 0.8f, "road in the middle of drift zone " + d + " is soft sand (the hill is milder: it must stay climbable)");
            }
        }

        [Test]
        public void DriftZoneZeroHasAPreLaidFirmBoardStripBesideADeepCentreLine()
        {
            // D-solo-2: a lone driver has no rider to lay traction boards. The deep centre line (test above) still needs boards or a detour; the right-edge strip is the pre-laid answer.
            float mid = (DesertLayout.DriftStart[DesertBeats.StripZone] + DesertLayout.DriftEnd[DesertBeats.StripZone]) * 0.5f;
            int i = 1;
            while (i < DesertLayout.TrackArc.Length - 2 && DesertLayout.TrackArc[i] < mid) i++;
            Vector2 d = (DesertLayout.Track[i + 1] - DesertLayout.Track[i - 1]).normalized, r = new Vector2(d.y, -d.x);
            Vector2 centre = DesertLayout.Track[i], onStrip = centre + r * DesertBeats.StripCentre, farLeft = centre - r * DesertBeats.StripCentre;
            TestContext.WriteLine("softness at zone 0 middle: centre {0:F2}, strip {1:F2}, mirrored left {2:F2}", DesertSoftness.At(centre.x, centre.y), DesertSoftness.At(onStrip.x, onStrip.y), DesertSoftness.At(farLeft.x, farLeft.y));
            Assert.Greater(DesertSoftness.At(centre.x, centre.y), 0.8f, "the road centre stays deep sand (boards are a lane, not a firm road)");
            Assert.Less(DesertSoftness.At(onStrip.x, onStrip.y), 0.2f, "the pre-laid strip is firm");
            Assert.Greater(DesertSoftness.At(farLeft.x, farLeft.y), 0.8f, "only one edge carries the strip");
            for (int z = 1; z < DesertBeats.StripZoneCount; z++)   // D-solo-3: every deep-sand zone has the same firm strip beside a deep centre line
            {
                float m = (DesertBeats.StripZoneStart(z) + DesertBeats.StripZoneEnd(z)) * 0.5f; int k = 1;
                while (k < DesertLayout.TrackArc.Length - 2 && DesertLayout.TrackArc[k] < m) k++;
                Vector2 dd = (DesertLayout.Track[k + 1] - DesertLayout.Track[k - 1]).normalized, rr = new Vector2(dd.y, -dd.x); Vector2 q = DesertLayout.Track[k] + rr * DesertBeats.StripCentre;
                Assert.Less(DesertSoftness.At(q.x, q.y), 0.2f, "zone " + z + " strip is firm");
                Vector2 cc = DesertLayout.Track[k]; Assert.Greater(DesertSoftness.At(cc.x, cc.y), 0.8f, "zone " + z + " centre line stays deep");
            }
        }

        [Test]
        public void TheDuneWallAndTheCanyonLedgeRaiseTheRouteAndTheBusCanSeeBothSides()
        {
            float wallTop = 0f, ledgeTop = 0f;
            for (int i = 0; i < DesertLayout.Track.Length; i++)
            {
                wallTop = Mathf.Max(wallTop, DesertBeats.Wall(DesertLayout.TrackArc[i], DesertLayout.WallArc));
                ledgeTop = Mathf.Max(ledgeTop, DesertBeats.Ledge(DesertLayout.TrackArc[i], DesertLayout.LedgeArc));
            }

            Assert.AreEqual(DesertBeats.WallHeight, wallTop, 0.5f, "the wall (if any) reaches its full height on the route");
            Assert.AreEqual(DesertBeats.LedgeHeight, ledgeTop, 0.3f, "the ledge reaches its full height on the route");
            Assert.AreEqual(0f, DesertBeats.Wall(0f, DesertLayout.WallArc), 1e-4f, "back at base camp nothing is raised");
        }

        [Test]
        public void RoadAndPadsAreFirm()
        {
            for (int i = 0; i < DesertLayout.Track.Length; i += 7)
            {
                if (InDrift(DesertLayout.TrackArc[i]) || SlapstickTerrain.PitSoftness(DesertLayout.Track[i].x, DesertLayout.Track[i].y) > 0f || CanyonSetPieces.PitSoftness(DesertLayout.Track[i].x, DesertLayout.Track[i].y) > 0f) continue; // (the canyon chasm is a sand-floored pit cut into the road on purpose: CanyonSetPieces.Cut) // (a slapstick ravine floor under the road is soft by design) the authored sand traps are the only soft stretches of road
                Assert.AreEqual(0f, DesertSoftness.At(DesertLayout.Track[i].x, DesertLayout.Track[i].y), 1e-6f, "track sample " + i);
            }
            var pads = new System.Collections.Generic.List<Vector3> { DesertLayout.BaseCamp, DesertLayout.Delivery };
            foreach (int i in DesertLayout.CheckpointIndex) pads.Add(DesertLayout.Control[i]);
            foreach (Vector3 c in pads)
            {
                Assert.AreEqual(0f, DesertSoftness.At(c.x, c.z), 1e-6f);
                Assert.AreEqual(0f, DesertSoftness.At(c.x + DesertLayout.PadRadius, c.z), 1e-6f);
            }
        }

        [Test]
        public void SaltFlatIsFirmEvenOffRoad()
        {
            Vector2 a = DesertLayout.Track[3];
            Assert.Less(DesertSoftness.At(a.x + 80f, a.y + 40f), 0.05f);
        }

        [Test]
        public void StaysInRangeAndHasFirmPartialAndDeepGroundOffRoad()
        {
            int firm = 0, partial = 0, deep = 0, n = 0;
            for (float x = -800f; x < 700f; x += 23f)
                for (float z = -900f; z < 700f; z += 23f)
                {
                    float s = DesertSoftness.At(x, z);
                    Assert.That(s, Is.InRange(0f, 1f));
                    if (!DesertLayout.NearestTrack(new Vector2(x, z), 40f, out _, out int idx) || idx < 0) continue;
                    n++;
                    if (s < 0.1f) firm++; else if (s > 0.8f) deep++; else partial++;
                }

            TestContext.WriteLine("softness near road: firm {0}, partial {1}, deep {2} of {3}", firm, partial, deep, n);
            Assert.Greater(firm, 0); Assert.Greater(partial, 0);
            float mx = 0f, total = 0f; int cnt = 0, deepFar = 0;
            for (float x = -200f; x < 400f; x += 17f)
                for (float z = 150f; z < 650f; z += 17f) { float s = DesertSoftness.At(x, z); mx = Mathf.Max(mx, s); total += s; cnt++; if (s > 0.8f) deepFar++; }
            TestContext.WriteLine("open dune sea: mean {0:F2}, deep samples {1} of {2}", total / cnt, deepFar, cnt);
            Assert.Greater(deepFar, 0, "the open dune sea has deep troughs: mean " + (total / cnt) + " of " + cnt + " max " + mx);
        }

        [Test]
        public void IsDeterministicAndContinuous()
        {
            float worst = 0f;
            for (float x = -300f; x < 500f; x += 37f)
                for (float z = 100f; z < 600f; z += 41f)
                {
                    float a = DesertSoftness.At(x, z);
                    Assert.AreEqual(a, DesertSoftness.At(x, z), 0f);
                    worst = Mathf.Max(worst, Mathf.Abs(a - DesertSoftness.At(x + 0.5f, z)), Mathf.Abs(a - DesertSoftness.At(x, z + 0.5f)));
                }

            TestContext.WriteLine("largest change over 0.5 m: {0:F3}", worst);
            Assert.Less(worst, 0.2f);
        }

        [Test]
        public void RouteCentrelineBogRanges_AreListedAndNonEmpty()
        {
            const float bog = 0.55f; // PushConfig.BogSoftness
            var sb = new System.Text.StringBuilder();
            int count = 0; float start = -1f, prev = 0f;
            for (int i = 0; i < DesertLayout.Track.Length; i++)
            {
                Vector2 p = DesertLayout.Track[i];
                float arc = DesertLayout.TrackArc[i];
                bool soft = DesertSoftness.At(p.x, p.y) >= bog;
                if (soft && start < 0f) start = arc;
                if (!soft && start >= 0f) { sb.Append("[" + start.ToString("F0") + ".." + prev.ToString("F0") + "] "); count++; start = -1f; }
                prev = arc;
            }
            if (start >= 0f) { sb.Append("[" + start.ToString("F0") + ".." + prev.ToString("F0") + "] "); count++; }
            TestContext.WriteLine("BOGRANGES " + sb + " of " + DesertLayout.TrackLength.ToString("F0") + " m");
            for (int d = 0; d < DesertLayout.DriftStart.Length; d++) TestContext.WriteLine("BOGZONE drift " + d + " arc " + DesertLayout.DriftStart[d].ToString("F0") + ".." + DesertLayout.DriftEnd[d].ToString("F0"));
            Assert.Greater(count, 0, "at least one bog stretch on the route centreline");
        }
    }
}
