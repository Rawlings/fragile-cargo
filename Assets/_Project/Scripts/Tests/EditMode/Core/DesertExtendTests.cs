using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests
{
    public class DesertExtendTests
    {
        [Test]
        public void NewBeatsAreOrderedAndFinaleIsTheOasis()
        {
            Assert.AreEqual(DesertLayout.Beat.SunkenCity, DesertLayout.BeatOf(DesertLayout.CityIndex));
            Assert.AreEqual(DesertLayout.Beat.SaltPan, DesertLayout.BeatOf(DesertLayout.WreckIndex));
            Assert.AreEqual(DesertLayout.Beat.Oasis, DesertLayout.BeatOf(DesertLayout.DeliveryIndex));
            Assert.AreEqual(DesertLayout.Control.Length - 1, DesertLayout.DeliveryIndex);
            Assert.AreEqual(DesertLayout.Control.Length, DesertLayout.TrackDune.Length > 0 ? DesertLayout.Control.Length : -1);
        }

        [Test]
        public void ExtensionGradesStayUnderMax()
        {
            for (int i = 19; i < DesertLayout.Control.Length - 1; i++)
            {
                Vector3 a = DesertLayout.Control[i], b = DesertLayout.Control[i + 1];
                float run = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                Assert.Less(Mathf.Abs(b.y - a.y) / run, DesertLayout.MaxGrade, "segment " + i);
            }
        }

        [Test]
        public void RouteStaysInsideTheMapAndLegsDoNotCrowdEachOther()
        {
            foreach (Vector2 p in DesertLayout.Track)
            {
                Assert.That(p.x, Is.InRange(DesertLayout.MinX + 200f, DesertLayout.MaxX - 200f));
                Assert.That(p.y, Is.InRange(DesertLayout.MinZ + 200f, DesertLayout.MaxZ - 200f));
            }

            // two samples far apart along the route must never be near each other in the plane (would blend two roads into one)
            for (int i = DesertLayout.SpiralCount; i < DesertLayout.Track.Length; i += 3)   // the pyramid spiral laps stack by design
                for (int j = i + 1; j < DesertLayout.Track.Length; j += 3)
                    if (DesertLayout.TrackArc[j] - DesertLayout.TrackArc[i] > 500f)
                        Assert.Greater(Vector2.Distance(DesertLayout.Track[i], DesertLayout.Track[j]), 110f, "arc " + DesertLayout.TrackArc[i] + " vs " + DesertLayout.TrackArc[j]);
        }

        [Test]
        public void RouteIsMuchLongerAndTempleLedgeIsInTheCity()
        {
            Assert.Greater(DesertLayout.TrackLength, 5500f);
            Assert.Greater(DesertLayout.TempleLedgeArc, DesertLayout.TrackArc[FindArc(DesertLayout.Control[21])]);
            Assert.Less(DesertLayout.TempleLedgeArc, DesertLayout.TrackArc[FindArc(DesertLayout.Control[24])]);
            Assert.AreEqual(2, DesertLayout.SaltDriftStart.Length);
            for (int d = 0; d < 2; d++) Assert.Greater(DesertLayout.SaltDriftEnd[d] - DesertLayout.SaltDriftStart[d], 80f);
        }

        [Test]
        public void CraterRimIsBoundedAndSlopesAreClimbable()
        {
            Vector3 c = DesertLayout.Control[DesertLayout.CityIndex];
            Assert.AreEqual(0f, DesertHeight.CityRim(c.x, c.z), 1e-4f, "bowl is flat");
            float peak = 0f;
            for (float r = 0f; r < 450f; r += 4f)
            {
                float h = DesertHeight.CityRim(c.x + r, c.z), h2 = DesertHeight.CityRim(c.x + r + 4f, c.z);
                peak = Mathf.Max(peak, h);
                Assert.Less(Mathf.Abs(h2 - h) / 4f, 0.3f, "rim slope at r=" + r);
            }

            Assert.Greater(peak, 12f);
            Assert.Less(peak, DesertHeight.CityRimHeight * 1.25f);
        }

        [Test]
        public void SaltIsWhiteOnThePanAndNotInTheDunes()
        {
            Vector3 w = DesertLayout.Control[DesertLayout.WreckIndex], dune = DesertLayout.Control[5];
            Assert.Greater(DesertExtend.SaltWeight(w.x, w.z), 0.9f);
            Assert.AreEqual(0f, DesertExtend.SaltWeight(dune.x, dune.z), 1e-3f);
        }

        [Test]
        public void SaltDriftsAreSoftAndTheRoadAroundThemIsFirm()
        {
            float mid = (DesertLayout.SaltDriftStart[0] + DesertLayout.SaltDriftEnd[0]) * 0.5f;
            int i = 0; while (DesertLayout.TrackArc[i] < mid) i++;
            Assert.Greater(DesertBeats.DriftSoftnessAt(i, 0f), 0.8f);
            Vector3 flat = DesertLayout.Control[27];
            Assert.Less(DesertSoftness.At(flat.x, flat.z), 0.3f);
        }

        private static int FindArc(Vector3 c) { DesertLayout.NearestTrack(new Vector2(c.x, c.z), 80f, out _, out int i); return i; }
    }
}
