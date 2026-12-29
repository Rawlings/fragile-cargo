using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>Recovery / respawn on the pyramid spiral (pure): a rig on any terrace maps to its own lap's track sample (not the lap above/below), the recovery pose lies on the road surface, and the summit spawn is on the flat top.</summary>
    public class PyramidRecoveryTests
    {
        [Test]
        public void RigOnEveryLapMapsToItsOwnLapAndRecoversOntoTheRoad()
        {
            int bad = 0; string first = null;
            for (float s = 0.05f; s < PyramidLayout.Laps - 0.05f; s += 0.037f)
            {
                Vector3 road = PyramidLayout.RoadPoint(s);
                float y = road.y + 1.2f;
                Assert.IsTrue(DesertLayout.NearestTrackAt(new Vector2(road.x, road.z), y, RecoveryTuning.OffTrackMetres, out float dist, out int idx, 2f));
                float elevErr = Mathf.Abs(DesertLayout.TrackElev[idx] - road.y);
                if (dist > RecoveryTuning.SafeNearTrack || elevErr > 1.5f) { bad++; first = first ?? ("s=" + s + " dist=" + dist + " elevErr=" + elevErr); }
                int back = Mathf.Clamp(idx - RecoveryTuning.RecoverBackPoints, 0, DesertLayout.Track.Length - 1);
                Vector2 q = DesertLayout.Track[back];
                float surf = PyramidLayout.Height(q.x, q.y);
                if (Mathf.Abs(surf - DesertLayout.TrackElev[back]) > 1.0f) { bad++; first = first ?? ("recover pose off surface s=" + s + " surf=" + surf + " elev=" + DesertLayout.TrackElev[back]); }
            }
            Assert.AreEqual(0, bad, first);
        }

        [Test]
        public void RigLandedOnTheTerraceBelowMapsToTheLowerLap()
        {
            for (int lap = 1; lap < PyramidLayout.Laps - 1; lap++)
                foreach (float th in new[] { 0.3f, 1.7f, 3.1f, 4.6f })
                {
                    float s = lap + th / PyramidLayout.TwoPi;
                    Vector2 land = PyramidLayout.PointAt(PyramidLayout.RTop + PyramidLayout.Step * (s + 1f + 0.5f), th); // road of the lap below, same bearing
                    float ly = PyramidLayout.Height(land.x, land.y) + 1f;
                    Assert.IsTrue(DesertLayout.NearestTrackAt(land, ly, RecoveryTuning.OffTrackMetres, out float dist, out int idx, 2f));
                    Assert.Less(Mathf.Abs(DesertLayout.TrackElev[idx] - (ly - 1f)), 2.0f, "lap " + lap + " th " + th + ": recovery would put the rig on the wrong terrace (elev " + DesertLayout.TrackElev[idx] + " vs " + (ly - 1f) + ")");
                    Assert.Less(dist, RecoveryTuning.SafeNearTrack);
                }
        }

        [Test]
        public void SummitSpawnAndTheRidersBehindItAreOnSolidFlatGround()
        {
            Vector3 c = DesertLayout.Control[0];
            Assert.AreEqual(PyramidLayout.SummitY, PyramidLayout.Height(c.x, c.z), 1e-3f);
            // spawn lanes (x -8..16 across the first heading) and the standing spots up to 11 m behind the car must all have a surface within 0.5 m of the summit or the first descent
            for (float dx = -8f; dx <= 16f; dx += 4f)
                for (float back = 0f; back <= 12f; back += 3f)
                {
                    float h = PyramidLayout.Height(c.x + dx, c.z - back);
                    Assert.AreEqual(PyramidLayout.SummitY, h, 1.2f, "no flat ground at dx " + dx + " back " + back);
                }
        }
    }
}
