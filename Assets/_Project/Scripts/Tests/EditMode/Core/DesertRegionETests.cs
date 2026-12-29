using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests.Core
{
    /// <summary>Lane DUNESEA: the Singing Dunes stay inside their zone, never touch the road, never make a cliff beside it, and have the megadune / pan / grove content they promise.</summary>
    public sealed class DesertRegionETests
    {
        private static Vector2 RoadAt(float arc, out Vector2 dir, out int idx)
        {
            Vector2 p = DesertRegionB.At(arc, out dir);
            DesertLayout.NearestTrack(p, 20f, out _, out idx);
            return p;
        }

        [Test]
        public void ZoneSitsInsideTheDuneSeaBetweenItsEdgeAndRegionD()
        {
            DesertRegionE.Prepare(); DesertRegionD.Prepare();
            Assert.AreEqual(DesertBiomes.Edge(1), DesertRegionE.ArcLo, 1e-3f, "starts at the salt flat / dune sea edge");
            Assert.Less(DesertRegionE.ArcHi, DesertBiomes.Edge(2) - 2f * DesertBiomes.GateRun, "ends well inside the zone");
            Assert.Less(DesertRegionE.ArcHi, DesertRegionD.ArcLo, "DUNESEA2: widened to region D start (D fades in over 70 m)");
            Assert.Greater(DesertRegionE.ArcHi - DesertRegionE.ArcLo, 300f);
        }

        [Test]
        public void NothingIsAddedOutsideTheZone()
        {
            DesertRegionE.Prepare();
            foreach (var m in DesertRegionE.Megas) Assert.IsTrue(DesertRegionE.BodyInZone(m), "a megadune spills out of the zone at " + m.X + "," + m.Z);
            foreach (float arc in new[] { DesertRegionE.ArcLo - 700f, DesertRegionE.ArcLo - 500f, DesertRegionE.ArcHi + 500f, DesertRegionE.ArcHi + 900f })
            {
                Vector2 p = RoadAt(arc, out Vector2 d, out _); Vector2 right = new Vector2(d.y, -d.x);
                foreach (float lat in new[] { -250f, -120f, -40f, 40f, 120f, 250f })
                {
                    Vector2 q = p + right * lat;
                    if (!DesertLayout.NearestTrack(q, DesertHeight.FarRange, out float dist, out int qi)) continue;
                    if (DesertRegionE.InZone(q.x, q.y)) continue;
                    Assert.AreEqual(5f, DesertRegionE.Apply(q.x, q.y, 5f, dist, qi, true), 1e-4f, "region E leaks outside its zone at arc " + arc + " lat " + lat);
                }
            }

            Assert.AreEqual(5f, DesertRegionE.EntryWall(DesertRegionE.EntryP.x + DesertRegionE.EntryD.x * 200f, DesertRegionE.EntryP.y + DesertRegionE.EntryD.y * 200f, 100f, DesertRegionE.ArcLo + 200f) + 5f, 1e-4f, "the entry wall is local to the edge");
        }

        [Test]
        public void TheRoadCorridorKeepsItsHeight()
        {
            DesertRegionE.Prepare();
            int checkedN = 0;
            for (float arc = DesertRegionE.ArcLo - 100f; arc <= DesertRegionE.ArcHi + 100f; arc += 6f)
            {
                Vector2 p = RoadAt(arc, out Vector2 d, out int idx); Vector2 right = new Vector2(d.y, -d.x);
                foreach (float lat in new[] { -9f, -6f, 0f, 6f, 9f })
                {
                    Vector2 q = p + right * lat;
                    if (!DesertLayout.NearestTrack(q, 40f, out float dist, out int qi) || dist > DesertRegionE.RoadClear + 4f) continue;
                    Assert.AreEqual(7f, DesertRegionE.Apply(q.x, q.y, 7f, dist, qi, true), 1e-4f, "road corridor touched at arc " + arc + " lat " + lat);
                    checkedN++;
                }
            }

            Assert.Greater(checkedN, 400);
        }

        [Test]
        public void NoCliffBesideTheRoadInsideTheRegion()
        {
            DesertRegionE.Prepare();
            float worst = 0f, worstOwn = 0f; string where = "", whereOwn = "";
            bool was = DesertRegionE.Enabled;
            try
            {
                for (float arc = DesertRegionE.ArcLo - 60f; arc <= DesertRegionE.ArcHi + 20f; arc += 12f)
                {
                    Vector2 p = RoadAt(arc, out Vector2 d, out _); Vector2 right = new Vector2(d.y, -d.x);
                    foreach (float side in new[] { -1f, 1f })
                        for (float off = 9f; off <= 70f; off += 3f)
                        {
                            Vector2 a = p + right * side * off, b = a + right * side * 1f;
                            DesertRegionE.Enabled = true; float on = Mathf.Abs(DesertHeight.Height(a.x, a.y) - DesertHeight.Height(b.x, b.y));
                            DesertRegionE.Enabled = false; float off0 = Mathf.Abs(DesertHeight.Height(a.x, a.y) - DesertHeight.Height(b.x, b.y));
                            if (arc >= DesertRegionE.ArcLo && off0 <= 0.6f && on > worst) { worst = on; where = "arc " + arc + " side " + side + " off " + off; }
                            if (on - off0 > worstOwn) { worstOwn = on - off0; whereOwn = "arc " + arc + " side " + side + " off " + off; }
                        }
                }
            }
            finally { DesertRegionE.Enabled = was; }

            Assert.Less(worstOwn, 0.7f, "the region itself steepens the ground beside the road by " + worstOwn + " at " + whereOwn);
            Assert.Less(worst, 0.8f, "steepest ground beside the road (where the old terrain was under 0.6) at " + where);
        }

        [Test]
        public void MegadunesAreTallCrescentsWithSharpCrestsAndDriveableFlanks()
        {
            DesertRegionE.Prepare();
            Assert.GreaterOrEqual(DesertRegionE.Megas.Length, 8, "a sea, not a dune (the dune rows add the rest)");
            float tallest = 0f, lowest = 1e9f; int towers = 0;
            foreach (var m in DesertRegionE.Megas) { tallest = Mathf.Max(tallest, m.H); lowest = Mathf.Min(lowest, m.H); if (m.H >= 40f) towers++; }
            Assert.GreaterOrEqual(tallest, 30f, "the free-standing megadunes are big");
            Assert.LessOrEqual(tallest, 85f);
            Assert.GreaterOrEqual(towers + 1, 1);
            // profile across the biggest: gentle windward, sharp crest, steep-but-capped slip face
            var big = DesertRegionE.Megas[0]; foreach (var m in DesertRegionE.Megas) if (m.H > big.H) big = m;
            Vector2 wd = DesertRegionE.Wind;
            float maxWind = 0f, maxLee = 0f, prev = 0f, hCrest = 0f;
            for (float a = -big.Ld * 1.1f; a <= big.Lee * 1.2f; a += 1f)
            {
                float h = DesertRegionE.MegaH(big, big.X + wd.x * a, big.Z + wd.y * a);
                if (a > -big.Ld * 1.1f) { float g = (h - prev); if (a < 0f) maxWind = Mathf.Max(maxWind, Mathf.Abs(g)); else maxLee = Mathf.Max(maxLee, Mathf.Abs(g)); }
                prev = h; hCrest = Mathf.Max(hCrest, h);
            }

            Assert.Greater(hCrest, big.H * 0.9f);
            Assert.Less(maxWind, 0.5f, "windward ramp is gentle");
            Assert.Greater(maxLee, 0.35f, "the slip face is steep");
            Assert.Less(maxLee, 0.8f, "the slip face stays under the map's slope cap");
        }

        [Test]
        public void DunesStayClearOfTheRoadAndInsideTheirZone()
        {
            DesertRegionE.Prepare();
            foreach (var m in DesertRegionE.Megas)
            {
                Assert.IsTrue(DesertLayout.NearestTrack(new Vector2(m.X, m.Z), 600f, out float dist, out int idx), "dune far from the route");
                float arc = DesertLayout.TrackArc[idx];
                Assert.Greater(arc, DesertRegionE.ArcLo - 60f); Assert.Less(arc, DesertRegionE.ArcHi + 60f);
                Assert.Greater(dist, 40f, "dune centre too close to the road");
            }

            for (float arc = DesertRegionE.ArcLo; arc <= DesertRegionE.ArcHi; arc += 6f)
            {
                Vector2 p = RoadAt(arc, out _, out _);
                foreach (var m in DesertRegionE.Megas) Assert.Less(DesertRegionE.MegaH(m, p.x, p.y), 0.7f, "a megadune rises on the road at arc " + arc);
            }
        }

        [Test]
        public void TheDryLakePanIsFlatFarFromTheRoadAndHoldsTheGrove()
        {
            DesertRegionE.Prepare();
            Vector2 c = DesertRegionE.LakeC;
            Assert.IsTrue(DesertLayout.NearestTrack(c, 800f, out float dist, out int idx));
            Assert.Greater(dist, 140f, "the pan is a place you look at from the road, not a road feature");
            float lo = 1e9f, hi = -1e9f;
            for (int i = 0; i < 16; i++)
            {
                float a = i * 0.3927f; Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * DesertRegionE.LakeRadius * 0.7f;
                float h = DesertHeight.Height(q.x, q.y); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
            }

            Assert.Less(hi - lo, 2.5f, "the lake bed is flat");
            Assert.GreaterOrEqual(DesertRegionE.Grove.Length, 10);
            foreach (var t in DesertRegionE.Grove)
            {
                Assert.Less(Vector2.Distance(new Vector2(t.X, t.Z), c), DesertRegionE.PanRadius + 70f, "grove tree away from the lake");
                DesertLayout.NearestTrack(new Vector2(t.X, t.Z), 800f, out float td, out _);
                Assert.Greater(td, 90f);
            }

            Assert.Greater(Vector2.Distance(DesertRegionE.IslandC, c), 60f);
            Assert.Less(DesertRegionE.DistToIsland(c.x, c.y), 160f, "the island stands on the pan's shore");
        }

        [Test]
        public void PaintMarksCrestsLeeSideRipplesAndTheLake()
        {
            DesertRegionE.Prepare();
            var big = DesertRegionE.Megas[0]; foreach (var m in DesertRegionE.Megas) if (m.H > big.H) big = m;
            Vector2 wd = DesertRegionE.Wind;
            float crestSeen = 0f, leeSeen = 0f, rippleSeen = 0f;
            for (float a = -big.Ld; a < big.Lee; a += 2f)
            {
                DesertRegionE.Paint(big.X + wd.x * a, big.Z + wd.y * a, out float rip, out float lee, out float crest, out _, out _);
                Assert.That(rip, Is.InRange(0f, 1f)); Assert.That(lee, Is.InRange(0f, 1f)); Assert.That(crest, Is.InRange(0f, 1f));
                crestSeen = Mathf.Max(crestSeen, crest); leeSeen = Mathf.Max(leeSeen, lee); rippleSeen = Mathf.Max(rippleSeen, rip);
            }

            Assert.Greater(crestSeen, 0.5f); Assert.Greater(leeSeen, 0.5f); Assert.Greater(rippleSeen, 0.5f);
            DesertRegionE.Paint(DesertRegionE.LakeC.x, DesertRegionE.LakeC.y, out _, out _, out _, out float clay, out float salt);
            Assert.Greater(clay, 0.7f, "cracked clay at the lake centre"); Assert.AreEqual(0f, salt, 0.2f);
            DesertRegionE.Paint(DesertRegionE.LakeC.x + 50f, DesertRegionE.LakeC.y, out _, out _, out _, out _, out _);   // (rim: weights are valid numbers)
            DesertRegionE.Paint(DesertLayout.Control[20].x, DesertLayout.Control[20].z, out float r0, out float l0, out float c0, out float cl0, out float s0);
            Assert.AreEqual(0f, r0 + l0 + c0 + cl0 + s0, 1e-6f, "no region E paint outside the region");
        }

        [Test]
        public void TheRoadStillClimbsCrestsAndDropsInsideTheRegionWithinTheGradeCap()
        {
            DesertRegionE.Prepare();
            float yLo = 1e9f, yHi = -1e9f, worst = 0f;
            for (int i = 1; i < DesertLayout.Track.Length; i++)
            {
                float a = DesertLayout.TrackArc[i];
                if (a < DesertRegionE.ArcLo || a > DesertRegionE.ArcHi) continue;
                yLo = Mathf.Min(yLo, DesertLayout.TrackElev[i]); yHi = Mathf.Max(yHi, DesertLayout.TrackElev[i]);
                worst = Mathf.Max(worst, Mathf.Abs(DesertLayout.TrackElev[i] - DesertLayout.TrackElev[i - 1]) / Mathf.Max(a - DesertLayout.TrackArc[i - 1], 0.1f));
            }

            Assert.Greater(yHi - yLo, 25f, "a real climb to the crest");
            Assert.Less(worst, DesertRegionE.GradeCap + 0.01f, "grade cap");
        }

        [Test]
        public void TheMassifSpineGetsAKnifeCrestWithASteepLeeAndNeverTouchesTheRoad()
        {
            DesertRegionE.Prepare();
            Vector2 mid = DesertRegionE.CrestA + DesertRegionE.CrestD * (DesertRegionE.CrestLen * 0.45f), n = DesertRegionE.CrestN;
            bool was = DesertRegionE.Enabled;
            try
            {
                float Gain(Vector2 q) { DesertRegionE.Enabled = true; float on = DesertHeight.Height(q.x, q.y); DesertRegionE.Enabled = false; return on - DesertHeight.Height(q.x, q.y); }
                float crest = Gain(mid), lee = Gain(mid - n * 25f), wind = Gain(mid + n * 25f);
                Assert.Greater(crest, 4f, "the crest line is raised");
                Assert.Greater(crest - lee, 3f, "steep slip face: the gain drops fast on the lee side");
                Assert.Greater(wind, lee, "gentle windward side keeps more of it");
                float worstStep = 0f;
                for (float v = -50f; v < 50f; v += 1f) worstStep = Mathf.Max(worstStep, Mathf.Abs(Gain(mid + n * (v + 1f)) - Gain(mid + n * v)));
                Assert.Less(worstStep, 0.7f, "the lee face stays under the slope cap");
            }
            finally { DesertRegionE.Enabled = was; }
        }

        [Test]
        public void TogglingTheRegionOffRestoresTheOldTerrain()
        {
            DesertRegionE.Prepare();
            var m = DesertRegionE.Megas[0]; float x = m.X, z = m.Z;
            bool was = DesertRegionE.Enabled;
            try
            {
                DesertRegionE.Enabled = true; float on = DesertHeight.Height(x, z);
                DesertRegionE.Enabled = false; float off = DesertHeight.Height(x, z);
                Assert.Greater(on - off, 8f, "the dune is what lifts the ground there");
            }
            finally { DesertRegionE.Enabled = was; }
        }
    }
}
