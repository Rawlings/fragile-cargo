using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests.Core
{
    /// <summary>Lane WADI: the stream crosses the road at a ford (shallow, road dips into it), a pond with islets and a narrow gap; everything else is a valley the road stays level in.</summary>
    public sealed class DesertWadiTests
    {
        private static float RoadSolidFrac(float arc, float half, float lat, out int runs, out float worstGap, System.Text.StringBuilder log)
        {
            Vector2 c = DesertWadi.CrossingCentre(arc, out _);
            Vector2 rd = DesertWadi.RoadDirAt(arc);
            runs = 0; worstGap = 0f; float gapStart = 0f; bool inGap = false; int solid = 0, n = 0;
            for (float t = -half; t <= half; t += 0.05f)
            {
                Vector2 p = c + rd * t + new Vector2(rd.y, -rd.x) * lat;
                DesertLayout.NearestTrack(p, 60f, out _, out int ti);
                bool s = DesertHeight.Height(p.x, p.y) >= DesertLayout.TrackElev[ti] - 0.25f;
                n++; if (s) solid++;
                if (!s && !inGap) { inGap = true; gapStart = t; runs++; }
                if (s && inGap) { inGap = false; float w = t - gapStart; if (w < 0.5f) runs--; /* a sliver under 0.5 m is a seam, not a gap: any wheel or plank end bridges it */ worstGap = Mathf.Max(worstGap, w); if (log != null) log.Append(" gap[" + gapStart.ToString("0.00") + ".." + t.ToString("0.00") + "]=" + w.ToString("0.00")); }
            }

            return solid / (float)n;
        }

        [Test]
        public void CrossingsAreCutIntoTheRoad()
        {
            var log2 = new System.Text.StringBuilder();
            RoadSolidFrac(DesertWadi.PondArc, 13f, 0f, out int pr, out float pw, null);
            RoadSolidFrac(DesertWadi.GapArc, 11f, 0f, out int gr, out float gw, null);
            Assert.That(pr, Is.InRange(2, 3), "the pond has two real gaps (bank to islet, islet to islet) plus a sliver where the second islet meets the bank (after PROVE2 the islet tops sit 0.2-0.4 m off the road level, so the 0.15 m solid test splits them)");
            Assert.LessOrEqual(pw, 5.2f, "each pond gap is a plank span (a 6 m plank bears 0.4 m on each side of 5.2 m)");
            RoadSolidFrac(DesertWadi.GapArc, 11f, DesertWadi.PillarLat, out int lr, out float lw, log2);
            Assert.AreEqual(2, lr, "the plank lane has two spans over the remnant pillar (1.6 + 3.9 m): " + log2);
            Assert.LessOrEqual(lw, 5.2f, "each plank span fits one plank: " + log2);
            Assert.AreEqual(1, gr, "the broken bridge has one gap");
            Assert.That(gw, Is.InRange(5.5f, 9.5f), "the gap is a real jump but not an absurd one");
        }

        [Test]
        public void TheRoadDipsIntoTheFordButNoWhereElse()
        {
            int i = 0;
            while (DesertLayout.TrackArc[i] < DesertWadi.FordArc) i++;
            float dip = DesertWadi.FordDipAt(DesertWadi.FordArc, DesertWadi.FordArc);
            Assert.AreEqual(DesertWadi.FordDip, dip, 1e-4f);
            Assert.AreEqual(0f, DesertWadi.FordDipAt(DesertWadi.FordArc + 60f, DesertWadi.FordArc), 1e-4f);
            Vector2 t = DesertLayout.Track[i];
            Assert.AreEqual(DesertLayout.TrackElev[i], DesertHeight.Height(t.x, t.y), 1.0f, "the road corridor follows the dipped route elevation");
        }

        [Test]
        public void ValleyEasesIntoTheDunesAndHasNoCliffsOutsideThePits()
        {
            float worst = 0f; float wx = 0f, wz = 0f;
            for (int k = 0; k < DesertWadi.Count; k += 7)
            {
                Vector2 c = DesertWadi.PointAt(k);
                for (float dx = -80f; dx <= 80f; dx += 3f)
                    for (float dz = -80f; dz <= 80f; dz += 3f)
                    {
                        float x = c.x + dx, z = c.y + dz;
                        if (DesertWadi.NearPit(x, z, 8f) || FragileCargo.Core.Tests.DesertDesignedRelief.Near(x, z)) continue;
                        float h = DesertHeight.Height(x, z);
                        float sl = Mathf.Max(Mathf.Abs(DesertHeight.Height(x + 1.5f, z) - h), Mathf.Abs(DesertHeight.Height(x, z + 1.5f) - h)) / 1.5f;
                        if (sl > worst) { worst = sl; wx = x; wz = z; }
                    }
            }

            DesertWadi.Nearest(wx, wz, out float wd, out float wa, out _, out _); string info = ("WADI worst slope " + worst + " d=" + wd + " arc=" + wa + " fall=" + DesertWadi.FallArc + " ford=" + DesertWadi.FordArc + " cut=" + DesertWadi.Cut(wx, wz) + " distGap=" + Vector2.Distance(new Vector2(wx, wz), DesertWadi.CrossingCentre(DesertWadi.GapArc, out _)) + " distPond=" + Vector2.Distance(new Vector2(wx, wz), DesertWadi.CrossingCentre(DesertWadi.PondArc, out _)));
            Assert.LessOrEqual(worst, 0.9f, "steepest valley/bank slope at " + wx + "," + wz + " " + info);
        }

        [Test]
        public void WaterSitsBelowTheValleyFloorAndFlowsDownhill()
        {
            Vector2 c = DesertWadi.PointAt(DesertWadi.Count / 2);
            Assert.IsTrue(DesertWadi.WaterLevel(c.x, c.y, out float w));
            Assert.Less(DesertHeight.Height(c.x, c.y), w, "the channel bed is below the water");
            Assert.Greater(DesertWadi.Fall(DesertWadi.FallArc - 20f), DesertWadi.Fall(DesertWadi.FallArc + 20f), "the waterfall: the valley floor is higher upstream");
        }
    }
}
