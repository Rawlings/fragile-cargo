using System.Collections.Generic;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>Lane FORCE: each slapstick site must be a real barrier (no short way round), keep its road corridor, and let a fallen rig climb out.</summary>
    public sealed class SlapstickTerrainTests
    {
        private static float H(Vector2 p) => DesertHeight.Height(p.x, p.y);

        /// <summary>Breadth-first search over a coarse grid: can a vehicle drive (local slope under <paramref name="maxSlope"/>) from a to b inside a +-box? Returns path cells or -1 when blocked.</summary>
        private static int Reach(Vector2 a, Vector2 b, Vector2 centre, float box, float cell, float maxSlope, System.Func<Vector2, bool> blocked = null)
        {
            int n = Mathf.CeilToInt(2f * box / cell) + 1;
            var h = new float[n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { Vector2 w = centre + new Vector2(-box + i * cell, -box + j * cell); h[i, j] = blocked != null && blocked(w) ? 9999f : H(w); }
            (int, int) Cell(Vector2 p) => (Mathf.Clamp(Mathf.RoundToInt((p.x - centre.x + box) / cell), 0, n - 1), Mathf.Clamp(Mathf.RoundToInt((p.y - centre.y + box) / cell), 0, n - 1));
            // a vehicle cannot drive a steep side-hill either: a cell is passable only when the local gradient (steepest direction) is under the limit
            var ok = new bool[n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
            {
                float gx = (h[Mathf.Min(i + 1, n - 1), j] - h[Mathf.Max(i - 1, 0), j]) / (2f * cell), gz = (h[i, Mathf.Min(j + 1, n - 1)] - h[i, Mathf.Max(j - 1, 0)]) / (2f * cell);
                float gm = Mathf.Max(Mathf.Sqrt(gx * gx + gz * gz), Mathf.Max(Mathf.Abs(h[i, j] - h[Mathf.Min(i + 1, n - 1), j]), Mathf.Abs(h[i, j] - h[i, Mathf.Min(j + 1, n - 1)])) / cell);
                ok[i, j] = gm <= maxSlope && h[i, j] < 9000f;
            }

            var dist = new int[n, n]; for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) dist[i, j] = -1;
            var q = new Queue<(int, int)>(); (int, int) s0 = Cell(a), g = Cell(b);
            dist[s0.Item1, s0.Item2] = 0; q.Enqueue(s0);
            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (q.Count > 0)
            {
                (int x, int z) = q.Dequeue();
                if (x == g.Item1 && z == g.Item2) return dist[x, z];
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + dx[k], nz = z + dz[k];
                    if (nx < 0 || nz < 0 || nx >= n || nz >= n || dist[nx, nz] >= 0 || !ok[nx, nz]) continue;
                    float run = cell * (k < 4 ? 1f : 1.414f);
                    if (Mathf.Abs(h[nx, nz] - h[x, z]) / run > maxSlope) continue;
                    dist[nx, nz] = dist[x, z] + 1; q.Enqueue((nx, nz));
                }
            }

            return -1;
        }

        [Test]
        public void EveryTrenchIsDeepAndTheRoadStaysWholeOutsideTheGap()
        {
            foreach (SlapstickTerrain.SiteId id in new[] { SlapstickTerrain.SiteId.CrankGap, SlapstickTerrain.SiteId.BigJump })
            {
                SlapstickTerrain.Site st = SlapstickTerrain.Get(id);
                Assert.AreEqual(-SlapstickTerrain.TrenchDepth, SlapstickTerrain.Delta(SlapstickTerrain.World(st, 0.5f * (st.G0 + st.G1), 0f).x, SlapstickTerrain.World(st, 0.5f * (st.G0 + st.G1), 0f).y), 0.05f, id + " gap floor");
                Assert.GreaterOrEqual(SlapstickTerrain.TrenchDepth, 4f);
                foreach (float s in new[] { -60f, -45f, st.G1 + 3f, st.G1 + 20f })
                {
                    Vector2 p = SlapstickTerrain.World(st, s, 0f);
                    Assert.AreEqual(0f, SlapstickTerrain.Delta(p.x, p.y), 0.01f, id + " road at s=" + s);
                }

                Vector2 far = SlapstickTerrain.World(st, 0.5f * (st.G0 + st.G1), -(SlapstickTerrain.Lh - 5f));
                Assert.Less(SlapstickTerrain.Delta(far.x, far.y), -SlapstickTerrain.TrenchDepth + 0.1f, id + " ravine runs 95 m to each side");
            }
        }

        [Test]
        public void EveryRampartLeavesTheRoadCorridorFlatAndWallsTheSides()
        {
            foreach (SlapstickTerrain.SiteId id in new[] { SlapstickTerrain.SiteId.SaltLedge, SlapstickTerrain.SiteId.Flinger, SlapstickTerrain.SiteId.Millstone })
            {
                SlapstickTerrain.Site st = SlapstickTerrain.Get(id);
                for (float s = -st.TopHalf; s <= st.TopHalf; s += 3f)
                    foreach (float l in new[] { -6f, 0f, 6f })
                    {
                        Vector2 p = SlapstickTerrain.World(st, s, l);
                        Assert.AreEqual(0f, SlapstickTerrain.Delta(p.x, p.y), 0.01f, id + " corridor at s=" + s + " l=" + l);
                    }

                Vector2 side = SlapstickTerrain.World(st, 0f, -40f);
                Assert.Greater(SlapstickTerrain.Delta(side.x, side.y), st.Height - 0.1f, id + " wall runs along the side");
                Vector2 far = SlapstickTerrain.World(st, 0f, 150f);
                Assert.Greater(SlapstickTerrain.Delta(far.x, far.y), 0.5f * st.Height, id + " wall is still tall 150 m out");
            }
        }

        [Test]
        public void NoShortWayRoundAnySite()
        {
            foreach (SlapstickTerrain.Site st in SlapstickTerrain.Sites)
            {
                if (st.Flat) continue;   // D-avenue-1: a road device, not a barrier
                float mid = st.Trench ? 0.5f * (st.G0 + st.G1) : 0f, ahead = st.Trench ? (st.G1 - st.G0) * 0.5f + 70f : st.TopHalf + st.Run + 70f;
                Vector2 a = SlapstickTerrain.World(st, mid - ahead, 0f), b = SlapstickTerrain.World(st, mid + ahead, 0f);
                // the base terrain (dunes) must not offer a short detour: nothing steeper than a 0.45 grade (a bus can climb ~0.35-0.4 laden) in a 600 m box
                SlapstickTerrain.Site site = st;
                // a rampart's gate (a prop) closes its corridor: treat the road corridor through the wall as shut
                System.Func<Vector2, bool> shut = st.Trench ? null : (System.Func<Vector2, bool>)(w => { Vector2 d = w - site.F.P; return Mathf.Abs(Vector2.Dot(d, site.F.R)) < 10f && Mathf.Abs(Vector2.Dot(d, site.F.D)) < site.TopHalf + site.Run + 1f; });
                int path = Reach(a, b, 0.5f * (a + b), 270f, 3f, 0.45f, shut);
                float straight = Vector2.Distance(a, b);
                Assert.That(path < 0 || path * 3f > 400f, st.Id + ": shortest drivable detour is " + (path * 3f) + " m for a " + straight + " m gap");
            }
        }

        [Test]
        public void ARigThatFallsInDrivesBackOutOnTheNearShoulder()
        {
            foreach (SlapstickTerrain.SiteId id in new[] { SlapstickTerrain.SiteId.CrankGap, SlapstickTerrain.SiteId.BigJump })
            {
                SlapstickTerrain.Site st = SlapstickTerrain.Get(id);
                // the near road is where the ROUTE is (Big Jump's road swings 24 m right within 57 m of the lip), not the site frame's straight line
                Vector2 floor = SlapstickTerrain.World(st, 0.5f * (st.G0 + st.G1), 0f), road = RoadAt(st.Arc + st.G0 - SlapstickTerrain.LaneLength - 25f);
                int path = Reach(floor, road, 0.5f * (floor + road), 70f, 1.2f, 0.3f);   // 1.2 m cells: Big Jump's flat pit floor is only ~4.4 m wide (6 m gap less its lip blends)
                Assert.GreaterOrEqual(path, 0, id + ": the pit floor connects to the near road at grade 0.3 or less");
                // a 10 m rig must be able to turn round: a flat floor disc of 6 m radius in the bay
                Vector2 bay = SlapstickTerrain.World(st, st.G0 - 8f, SlapstickTerrain.BayCentre);
                float f0 = H(bay);
                for (float a = 0f; a < 360f; a += 30f)
                    foreach (float rr in new[] { 3f, 6f })
                    {
                        Vector2 q = bay + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * rr;
                        Assert.AreEqual(f0, H(q), 0.9f, id + ": the turning bay floor is flat (r=" + rr + ", a=" + a + ")");
                    }

                Assert.Less(f0, H(SlapstickTerrain.World(st, st.G0 - 8f, 0f)) - SlapstickTerrain.TrenchDepth + 0.8f, id + ": the bay floor is a full ravine depth below the road");
                // and NOT to the far road
                Vector2 farRoad = SlapstickTerrain.World(st, st.G1 + 30f, 0f);
                Assert.Less(Reach(floor, farRoad, 0.5f * (floor + farRoad), 60f, 2.4f, 0.3f), 0, id + ": the pit has no way out forward");
                if (st.FollowRoad) Assert.Greater(SlapstickTerrain.RoadLateral(st, -40f), 8f, id + ": the lane really follows the swung road");
            }
        }

        private static Vector2 RoadAt(float arc)
        {
            float[] ta = DesertLayout.TrackArc; int hi = 1;
            while (hi < ta.Length - 1 && ta[hi] < arc) hi++;
            return Vector2.Lerp(DesertLayout.Track[hi - 1], DesertLayout.Track[hi], Mathf.Clamp01((arc - ta[hi - 1]) / Mathf.Max(ta[hi] - ta[hi - 1], 1e-4f)));
        }

        [Test]
        public void EveryRavineHasASlowDriveAroundForASoloDriver()
        {
            // no soft-lock at the ravines (Crank Gap, Big Jump): a rig that drives round the ravine's closed end reaches the far side. Slow on purpose but bounded. (The three gate walls have no
            // guaranteed detour: their solo path is the gate's auto-open countdown, see GateLatchTests.)
            foreach (SlapstickTerrain.Site st in SlapstickTerrain.Sites)
            {
                if (!st.Trench) continue;
                if (SlapstickTerrain.SoloExemption(st.Id) != null) continue;   // exempt, see BigJumpIsExemptFromTheDriveAroundBecauseTheJumpIsTheSoloPath
                float mid = st.Trench ? 0.5f * (st.G0 + st.G1) : 0f, ahead = st.Trench ? (st.G1 - st.G0) * 0.5f + 70f : st.TopHalf + st.Run + 70f;
                Vector2 a = RoadAt(st.Arc + mid - ahead), b = RoadAt(st.Arc + mid + ahead);   // the far road is where the ROUTE is, not the site frame's straight line
                SlapstickTerrain.Site site = st;
                System.Func<Vector2, bool> shut = st.Trench ? null : (System.Func<Vector2, bool>)(w => { Vector2 d = w - site.F.P; return Mathf.Abs(Vector2.Dot(d, site.F.R)) < 10f && Mathf.Abs(Vector2.Dot(d, site.F.D)) < site.TopHalf + site.Run + 1f; });
                int path = Reach(a, b, 0.5f * (a + b), 300f, 5f, 0.45f, shut);
                Assert.GreaterOrEqual(path, 0, st.Id + ": a drivable way round exists");
                Assert.Less(path * 5f, 1400f, st.Id + ": and it is a detour of at most ~1.4 km (" + path * 5f + " m)");
            }
        }

        [Test]
        public void BigJumpIsExemptFromTheDriveAroundBecauseTheJumpIsTheSoloPath()
        {
            // D-bigjump-1. The ravine sits inside the REVEAL4/5 vista canyon (left) and Region B walls (right): there is no way round and moving the site did not help. The solo way across is the jump itself
            // (SlapstickDeviceTests.BigJumpIsClearedAtSpeedByCarAndTrailer: lip speed ~11.8 m/s, 9 m/s needed) with a wait-at-lip fallback (ViaductPlank) so a rig that cannot make the speed is never stuck.
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.BigJump);
            Assert.IsTrue(st.Trench);
            Assert.AreEqual(FragileCargo.Core.Level.BigJumpGeometry.FarDeckNearS, st.G1, 0.01f, "the far deck edge");
            Assert.AreEqual(FragileCargo.Core.Level.BigJumpGeometry.PitNearS, st.G0, 0.01f, "the pit starts under the cantilevered deck");
            Assert.Less(FragileCargo.Core.Level.BigJumpGeometry.Gap,FragileCargo.Core.Level.BigJumpGeometry.MaxGap, "a straight-at-it human must be able to bridge the ravine");
            Assert.AreEqual("no way round (vista canyon left, Region B walls right); the jump is the solo path (lip ~11.8 m/s, 9 m/s needed) with a 45 s wait-at-lip ViaductPlank fallback (D-bigjump-1)", SlapstickTerrain.SoloExemption(SlapstickTerrain.SiteId.BigJump));
            foreach (SlapstickTerrain.Site s in SlapstickTerrain.Sites) if (s.Id != SlapstickTerrain.SiteId.BigJump) Assert.IsNull(SlapstickTerrain.SoloExemption(s.Id), s.Id + " keeps the drive-around rule");
        }

        [Test]
        public void EveryRavinePitFloorReachesItsNearRoadAtGrade03OrLess()
        {
            foreach (SlapstickTerrain.Site st in SlapstickTerrain.Sites)
            {
                if (!st.Trench) continue;
                Vector2 floor = SlapstickTerrain.World(st, 0.5f * (st.G0 + st.G1), 0f), road = RoadAt(st.Arc + st.G0 - SlapstickTerrain.LaneLength - 25f);
                Assert.GreaterOrEqual(Reach(floor, road, 0.5f * (floor + road), 70f, 1.2f, 0.3f), 0, st.Id + ": pit floor connects to the near road at grade <= 0.3");
            }
        }

        [Test]
        public void SwingingLogLeavesARunUpToTheWadiJump()
        {
            // desert walk seg 95: the log stood 18 m before the wadi kicker toe, so a rig that dashed the log could not build the ~9 m/s the 4.8 m jump needs (and the 3.5 m/s walk pace wedged on the kicker).
            float toe = DesertWadi.GapArc - 0.5f * 4.8f - 0.6f - DesertChallengeKit.KickerLen;
            float beam = SlapstickTerrain.Get(SlapstickTerrain.SiteId.SwingLog).Arc;
            Assert.Less(beam, toe, "the log is before the kicker");
            Assert.GreaterOrEqual(toe - beam, 50f, "run-up between the log beam and the kicker toe");
            Assert.Greater(beam - DesertWadi.PondArc, 30f, "the log is clear of the pond crossing");
        }
    }
}
