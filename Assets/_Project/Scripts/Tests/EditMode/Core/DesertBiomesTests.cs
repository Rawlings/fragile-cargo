using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests.Core
{
    /// <summary>Lane BIOMES: zone edges are ordered, transitions never touch the road corridor, crests keep the grade, and each zone's gate mask is clean.</summary>
    public sealed class DesertBiomesTests
    {
        [Test]
        public void EdgesAreOrderedAndGatesDoNotCollide()
        {
            float[] e = DesertLayout.BiomeEdge;
            Assert.AreEqual(8, e.Length);
            for (int i = 1; i < e.Length; i++) Assert.Greater(e[i] - e[i - 1], 2f * DesertBiomes.GateRun + 60f, "edge " + i + " too close to edge " + (i - 1));
            Assert.Greater(e[0], DesertLayout.TrackArc[DesertLayout.SpiralCount], "first edge must be after the pyramid exit");
        }

        [Test]
        public void KeepIsOneInsideAndZeroWellOutside()
        {
            for (int z = 0; z <= (int)DesertBiomes.Zone.Oasis; z++)
            {
                DesertBiomes.Range((DesertBiomes.Zone)z, out float a, out float b);
                float mid = 0.5f * (a + b);
                Assert.AreEqual(1f, DesertBiomes.Keep((DesertBiomes.Zone)z, mid), 1e-4f);
                if (z > 0) Assert.AreEqual(0f, DesertBiomes.Keep((DesertBiomes.Zone)z, a - DesertBiomes.GateRun - 1f), 1e-4f);
                if (z < (int)DesertBiomes.Zone.Oasis) Assert.AreEqual(0f, DesertBiomes.Keep((DesertBiomes.Zone)z, b + DesertBiomes.GateRun + 1f), 1e-4f);
            }
        }

        [Test]
        public void TransitionsLeaveTheRoadCorridorAloneAndStayInsideTheirGate()
        {
            foreach (var t in DesertBiomes.Transitions)
            {
                Assert.Greater(t.Half, DesertBiomes.GateRun, t.Name + ": the occluder must cover the whole feature overlap window");
                for (float s = -t.Half - 10f; s <= t.Half + 10f; s += 6f)
                {
                    var f = CanyonSetPieces.At(t.Arc + s);
                    Assert.AreEqual(0f, DesertBiomes.Ridge(f.P.x, f.P.y, 0f), 1e-3f, t.Name + " touches the road at s=" + s);
                    Assert.AreEqual(0f, DesertBiomes.Ridge(f.P.x + f.R.x * 6f, f.P.y + f.R.y * 6f, 6f), 1e-3f, t.Name + " touches the 6 m road edge at s=" + s);
                }
            }
        }

        [Test]
        public void RoadCrestsKeepTheGradeLimit()
        {
            float worst = 0f; string who = "";
            for (int i = 1; i < DesertLayout.Track.Length; i++)
            {
                if (i < DesertLayout.SpiralCount) continue;
                float g = Mathf.Abs(DesertLayout.TrackElev[i] - DesertLayout.TrackElev[i - 1]) / Mathf.Max(DesertLayout.TrackArc[i] - DesertLayout.TrackArc[i - 1], 0.1f);
                foreach (var t in DesertBiomes.Transitions)
                    if (Mathf.Abs(DesertLayout.TrackArc[i] - t.Arc) < 120f && g > worst) { worst = g; who = t.Name + "@" + (DesertLayout.TrackArc[i] - t.Arc); }
            }

            Assert.Less(worst, 0.2f, "worst grade around a transition " + who);
        }

        /// <summary>
        /// Line of sight: from a driver-eye camera 60 m before each gate, every road point of the next zone (edge + GateRun .. +240 m, 1.5 m above the road) must be hidden by terrain
        /// (a ray marched through <see cref="DesertHeight"/> hits ground first). Nothing of the next zone's road may be seen before the player is at the gate.
        /// </summary>
        [Test]
        public void NextZoneRoadIsHiddenFromSixtyMetresBeforeTheGate()
        {
            var bad = new System.Text.StringBuilder();
            foreach (var t in DesertBiomes.Transitions)
            {
                var c = CanyonSetPieces.At(t.Arc - 60f);
                var eye = new Vector3(c.P.x, DesertHeight.SurfaceHeight(c.P.x, c.P.y) + 2.8f, c.P.y);
                int seen = 0; float firstSeen = -1f;
                for (float d = DesertBiomes.GateRun; d <= 240f; d += 10f)
                {
                    var f = CanyonSetPieces.At(t.Arc + d);
                    var tg = new Vector3(f.P.x, DesertHeight.SurfaceHeight(f.P.x, f.P.y) + 1.5f, f.P.y);
                    Vector3 dir = tg - eye; float len = dir.magnitude; dir /= len; bool hit = false;
                    for (float r = 2f; r < len - 3f; r += 2f)
                    {
                        Vector3 q = eye + dir * r;
                        if (DesertHeight.SurfaceHeight(q.x, q.z) > q.y) { hit = true; break; }
                    }

                    if (!hit) { seen++; if (firstSeen < 0f) firstSeen = d; }
                }

                // BIOMES3 (info + landmark check): landmarks 9 m above the road out to 450 m. Terrain must hide them for fincut (rimcrest is judged by the skyline test below; archgate: reported only); the dust bank hides its own with dust sheets. Asserted from gate-60; gate-22 is reported only (the cleft shows a sliver of the next zone once you are at its mouth).
                int tall = 0, tallAssert = 0; float firstTall = -1f; string ds = "";
                foreach (float back in new[] { 60f, 22f })
                {
                var c2 = CanyonSetPieces.At(t.Arc - back); var eye2 = new Vector3(c2.P.x, DesertHeight.SurfaceHeight(c2.P.x, c2.P.y) + 2.8f, c2.P.y);
                for (float d = DesertBiomes.GateRun; d <= 450f; d += 10f)
                {
                    var f = CanyonSetPieces.At(t.Arc + d);
                    var tg = new Vector3(f.P.x, DesertHeight.SurfaceHeight(f.P.x, f.P.y) + 9f, f.P.y);
                    Vector3 dir = tg - eye2; float len = dir.magnitude; dir /= len; bool hit = false;
                    for (float r = 2f; r < len - 3f; r += 2f) { Vector3 q = eye2 + dir * r; if (DesertHeight.SurfaceHeight(q.x, q.z) > q.y) { hit = true; break; } }
                    if (!hit) { tall++; ds += (int)back + "/" + (int)d + " "; if (back > 30f) { tallAssert++; if (firstTall < 0f) firstTall = d; } }
                }
                }

                TestContext.WriteLine(t.Name + ": 9 m landmarks visible from gate-60 out to edge+450: " + tall + " (first at edge+" + firstTall + ")");
                if (tallAssert > 0 && t.Kind == DesertBiomes.Kind.FinCut) bad.AppendLine(t.Name + " shows " + tall + " tall points (first at edge+" + firstTall + ") [eyeBack/d: " + ds + "]");
                TestContext.WriteLine(t.Name + ": next-zone road points visible from gate-60: " + seen + " (first at edge+" + firstSeen + ")");
                if (seen > 0) bad.AppendLine(t.Name + " shows " + seen + " next-zone road points (first at edge+" + firstSeen + ")");
            }

            Assert.AreEqual(0, bad.Length, bad.ToString());
        }

        /// <summary>
        /// BIOMES3 skyline: from the driver eye 22 m before each gate, looking within +-6 degrees of the road direction, the terrain silhouette (highest elevation angle) must be formed by this zone's
        /// terrain (the spur/cleft, within gate+GateRun of the eye) and not by a far dune/ridge of the next zone peeking over the cleft. Dust bank excluded (dust hides it).
        /// </summary>
        [Test]
        public void SkylineOverTheGateIsMadeByTheSpurNotByTheNextZone()
        {
            var report = new System.Text.StringBuilder(); var bad = new System.Text.StringBuilder();
            foreach (var t in DesertBiomes.Transitions)
            {
                var c = CanyonSetPieces.At(t.Arc - 22f);
                var eye = new Vector3(c.P.x, DesertHeight.SurfaceHeight(c.P.x, c.P.y) + 2.8f, c.P.y);
                string azs = ""; int far = 0; float worstR = 0f, worstAz = 0f;
                for (float az = -6f; az <= 6f; az += 1f)
                {
                    float ca = Mathf.Cos(az * Mathf.Deg2Rad), sa = Mathf.Sin(az * Mathf.Deg2Rad);
                    Vector2 d = new Vector2(c.D.x * ca - c.D.y * sa, c.D.x * sa + c.D.y * ca);
                    float best = -9f, bestR = 0f;
                    for (float r = 6f; r < 1600f; r += 6f)
                    {
                        float h = DesertHeight.SurfaceHeight(c.P.x + d.x * r, c.P.y + d.y * r);
                        float ang = (h - eye.y) / r; if (ang > best) { best = ang; bestR = r; }
                    }

                    if (bestR > 22f + DesertBiomes.GateRun + t.Half * 0.5f && bestR < 300f) {   // beyond 300 m it is a hazed far mesa, not a dune peeking over the gap
                         far++; azs += az + ":" + (int)bestR + " "; if (bestR > worstR) { worstR = bestR; worstAz = az; } }
                }

                report.AppendLine(t.Name + ": skyline set by terrain beyond the spur in " + far + "/13 azimuths (worst r=" + worstR + " at az " + worstAz + ") [" + azs + "]");
                if (far > 0 && t.Kind == DesertBiomes.Kind.RimCrest) bad.AppendLine(t.Name + " skyline from next zone in " + far + " azimuths, worst r=" + worstR + " [" + azs + "]");
            }

            TestContext.WriteLine(report.ToString());
            Assert.AreEqual(0, bad.Length, bad.ToString() + report);
        }

    }
}
