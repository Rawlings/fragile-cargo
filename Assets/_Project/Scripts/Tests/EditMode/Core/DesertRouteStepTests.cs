using System.Collections.Generic;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>GATEFIX: no unannounced step on the drivable route. Pure (runs in fast.py): rise of the baked route elevation over any 1 m of road.</summary>
    public class DesertRouteStepTests
    {
        // Intended build-to-cross beats (steep on purpose): the canyon ledge needs a ramp of planks, the wall/ford/climb/biome edges are authored.
        private static bool Intended(float s)
        {
            if (s > DesertLayout.LedgeArc - DesertBeats.LedgeRun - 3f && s < DesertLayout.LedgeArc + 3f) return true;
            if (s > DesertLayout.WallArc - DesertBeats.WallRun - 3f && s < DesertLayout.WallArc + DesertBeats.WallTop + DesertBeats.WallBack + 3f) return true;
            foreach (float e in DesertLayout.BiomeEdge) if (Mathf.Abs(s - e) < 30f) return true;   // BIOMES road crests (smooth, authored, a hump rather than a step)
            float a12 = DesertRegionB.ArcOfControl(12, 0f), a13 = DesertRegionB.ArcOfControl(13, 0f);   // REGION-B climb to the plateau: a graded road, authored
            if ((s > a12 + 25f && s < a12 + 120f) || (s > a13 - 105f && s < a13 - 5f)) return true;
            return false;
        }

        [Test]
        public void TempleLedgeIsADrivableRampUnderTheStepLimit()
        {
            float worst = 0f;
            for (float u = -DesertBeats.TempleLedgeRun - 5f; u < DesertBeats.LedgeTop + DesertBeats.LedgeBack + 5f; u += 0.25f)
                worst = Mathf.Max(worst, Mathf.Abs(DesertBeats.TempleLedge(DesertLayout.TempleLedgeArc + u + 1f, DesertLayout.TempleLedgeArc) - DesertBeats.TempleLedge(DesertLayout.TempleLedgeArc + u, DesertLayout.TempleLedgeArc)));
            TestContext.WriteLine("temple ledge worst rise per metre " + worst);
            Assert.LessOrEqual(worst, DesertBeats.MaxStep, "the temple steps must not exceed " + DesertBeats.MaxStep + " m per metre");
            Assert.AreEqual(DesertBeats.LedgeHeight, DesertBeats.TempleLedge(DesertLayout.TempleLedgeArc + 1f, DesertLayout.TempleLedgeArc), 0.01f, "it is still a full-height ledge (a ruin step you climb)");
        }

        [Test]
        public void NoStepOverTheLimitAnywhereOnTheRouteExceptTheIntendedBeats()
        {
            var bad = new List<string>();
            float[] arc = DesertLayout.TrackArc, elev = DesertLayout.TrackElev;
            int j = 0;
            for (int i = 0; i < arc.Length; i++)
            {
                while (j < arc.Length - 1 && arc[j] < arc[i] + 1f) j++;
                if (arc[j] - arc[i] < 0.5f) break;
                float rise = Mathf.Abs(elev[j] - elev[i]) / (arc[j] - arc[i]);
                if (rise > DesertBeats.MaxStep && !Intended(arc[i])) bad.Add("s=" + arc[i].ToString("F0") + " rise/m=" + rise.ToString("F2"));
            }

            TestContext.WriteLine(bad.Count + " steep samples: " + string.Join(" ", bad));
            Assert.That(bad, Is.Empty, "arcs ledge " + DesertLayout.LedgeArc + " temple " + DesertLayout.TempleLedgeArc + " wall " + DesertLayout.WallArc + " biome " + string.Join(",", DesertLayout.BiomeEdge) + " unannounced steps (> " + DesertBeats.MaxStep + " m per metre) on the drivable route: " + string.Join(" ", bad));
        }
    }
}
