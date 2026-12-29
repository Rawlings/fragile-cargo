using FragileCargo.Core.Level;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class DesertScaffoldTests
    {
        [Test]
        public void LayoutIndicesAreConsistent()
        {
            Assert.AreEqual(DesertLayout.Control.Length - 1, DesertLayout.DeliveryIndex);
            Assert.AreEqual(DesertLayout.CheckpointIndex.Length, DesertLayout.CheckpointNames.Length);
            foreach (int i in DesertLayout.CheckpointIndex)
                Assert.That(i, Is.InRange(1, DesertLayout.DeliveryIndex - 1));
            Assert.AreEqual(System.Enum.GetValues(typeof(DesertLayout.Beat)).Length, DesertLayout.BeatStart.Length);
            for (int i = 1; i < DesertLayout.BeatStart.Length; i++)
                Assert.Greater(DesertLayout.BeatStart[i], DesertLayout.BeatStart[i - 1]);
        }

        [Test]
        public void ControlPointsStayInsideTheMapAndEndAtTheOasis()
        {
            foreach (var c in DesertLayout.Control)
            {
                Assert.That(c.x, Is.InRange(DesertLayout.MinX, DesertLayout.MaxX));
                Assert.That(c.z, Is.InRange(DesertLayout.MinZ, DesertLayout.MaxZ));
            }

            Assert.AreEqual(DesertLayout.Beat.SaltFlat, DesertLayout.BeatOf(0));
            Assert.AreEqual(DesertLayout.Beat.Oasis, DesertLayout.BeatOf(DesertLayout.DeliveryIndex));
        }

        [Test]
        public void SandSlowsHardAndBoardsRestoreIt()
        {
            Assert.AreEqual(1f, SandRules.GripMultiplier(0f), 1e-6f, "firm ground is untouched");
            Assert.AreEqual(0f, SandRules.ExtraRollingResistance(0f), 1e-6f);
            Assert.LessOrEqual(SandRules.GripMultiplier(1f), 0.5f, "deep sand cuts grip hard");
            Assert.GreaterOrEqual(SandRules.RollingResistanceAt(1f, 3f), 0.2f, "and at walking pace drags more than mud (0.18)");
            Assert.Greater(SandRules.RollingResistanceAt(1f, 3f), SandRules.RollingResistanceAt(1f, 0f));

            float boarded = SandRules.EffectiveSoftness(1f, 1f);
            Assert.AreEqual(0f, boarded, 1e-6f, "a fully boarded patch is firm");
            Assert.Less(SandRules.EffectiveSoftness(1f, 0.5f), 1f);
            Assert.Greater(SandRules.EffectiveSoftness(1f, 0.5f), 0f, "half cover helps but does not cancel");

            Assert.GreaterOrEqual(SandRules.GripMultiplier(0.5f), SandRules.GripMultiplier(1f), "monotonic");
        }

        [Test]
        public void TrackIsDenseAndStartsAndEndsOnTheControlPoints()
        {
            Assert.Greater(DesertLayout.TrackLength, 2500f, "a ~3 km route");
            Assert.AreEqual(DesertLayout.BaseCamp.x, DesertLayout.Track[0].x, 1e-3f);
            int last = DesertLayout.Track.Length - 1;
            Assert.AreEqual(DesertLayout.Delivery.z, DesertLayout.Track[last].y, 1e-3f);
            for (int i = 1; i < DesertLayout.Track.Length; i++)
                Assert.Less(UnityEngine.Vector2.Distance(DesertLayout.Track[i - 1], DesertLayout.Track[i]), 9f, "samples about 6-8 m apart (the route grew regions A-D; sample spacing follows curvature)");
        }

        [Test]
        public void HeightMatchesTheTrackOnTheCorridorAndStaysInRange()
        {
            for (int i = 0; i < DesertLayout.Track.Length; i += 7)
            {
                UnityEngine.Vector2 t = DesertLayout.Track[i];
                if (i < DesertLayout.SpiralCount + 25) continue; // the pyramid spiral and its foot are PyramidLayout's (tested there)
                if (DesertHeight.PadInfo(t, out _) < DesertLayout.PadRadius + DesertHeight.PadBlend) continue; // pads pull the road flat near camps
                if (RegionBOnly(t)) continue; // region B and the vista shape the road profile on purpose (dry riverbed, plateau climb, gorge)
                if (CanyonSetPieces.Cut(t.x, t.y) > 0.01f) continue; // the chasm / ledge breaks cut the road on purpose
                Assert.AreEqual(DesertLayout.TrackElev[i], DesertHeight.Height(t.x, t.y), 1.5f, "road sits on route elevation at sample " + i + " " + t + " cut " + CanyonSetPieces.Cut(t.x, t.y) + " wall " + DesertHeight.CanyonWall(t.x, t.y, 0f));
            }

            UnityEngine.Vector3 camp = DesertLayout.Control[DesertLayout.CheckpointIndex[0]];
            Assert.AreEqual(camp.y, DesertHeight.Height(camp.x + 5f, camp.z), 0.5f, "camp pad is flat at its control elevation");

            for (float x = DesertLayout.MinX; x <= DesertLayout.MaxX; x += 97f)
                for (float z = DesertLayout.MinZ; z <= DesertLayout.MaxZ; z += 97f)
                    Assert.That(DesertHeight.Height(x, z), Is.InRange(DesertHeight.MinHeight, DesertHeight.MaxHeight));
        }

        private static bool RegionBOnly(UnityEngine.Vector2 t) { DesertLayout.NearestTrack(t, 20f, out _, out int i); DesertRegionB.Prepare(); float a = DesertLayout.TrackArc[i]; return a > DesertRegionB.ArcLo - 20f && a < DesertRegionB.ArcHi + 20f; }

        [Test]
        public void RouteGradeStaysDrivableForALoadedRig()
        {
            for (int i = 1; i < DesertLayout.Control.Length - 1; i++) // Control[0] is the pyramid summit; its descent is the spiral
            {
                UnityEngine.Vector3 a = DesertLayout.Control[i], b = DesertLayout.Control[i + 1];
                float run = UnityEngine.Vector2.Distance(new UnityEngine.Vector2(a.x, a.z), new UnityEngine.Vector2(b.x, b.z));
                Assert.LessOrEqual(UnityEngine.Mathf.Abs(b.y - a.y) / run, DesertLayout.MaxGrade, "control " + i + " -> " + (i + 1));
            }
        }

        [Test]
        public void GroundBesideTheCorridorIsRecoverable()
        {
            float[] offsets = { 10f, 20f, 40f, 60f };
            for (int i = DesertLayout.SpiralCount + 25; i < DesertLayout.Track.Length - 1; i += 11)
            {
                UnityEngine.Vector2 t = DesertLayout.Track[i];
                if (InCanyonCountry(t) || DesertDesignedRelief.Near(t.x, t.y)) continue; // the red-rock canyon is cliff by design (Docs/design/LEVEL_DESERT.md, canyon)
                UnityEngine.Vector2 tan = (DesertLayout.Track[i + 1] - DesertLayout.Track[i - 1]).normalized;
                UnityEngine.Vector2 normal = new UnityEngine.Vector2(-tan.y, tan.x);
                foreach (float side in new[] { -1f, 1f })
                    foreach (float d in offsets)
                    {
                        UnityEngine.Vector2 p = t + normal * side * d, q = t + normal * side * (d + 1f);
                        float step = UnityEngine.Mathf.Abs(DesertHeight.Height(p.x, p.y) - DesertHeight.Height(q.x, q.y));
                        Assert.Less(step, DesertHeight.SideSlope + 0.3f, "no cliff one metre apart across the road (track sample " + i + ", side " + side + ", " + d + " m)");
                    }
            }
        }

        [Test]
        public void DesertSceneIsRecognisedByName()
        {
            Assert.IsTrue(LevelContext.IsDesertScene("Game_Desert"));
            Assert.IsFalse(LevelContext.IsDesertScene("Game_Amazon"));
            Assert.IsFalse(LevelContext.IsDesertScene(""));
            Assert.IsFalse(LevelContext.IsDesertScene(null));
        }

        [Test]
        public void NoDesertRoutePointCountsAsInTheAmazonRiver()
        {
            for (int i = 0; i < DesertLayout.Track.Length; i += 5)
            {
                UnityEngine.Vector2 t = DesertLayout.Track[i];
                var feet = new UnityEngine.Vector3(t.x, DesertHeight.Height(t.x, t.y), t.y);
                Assert.IsFalse(RecoveryRules.IsInRiver(feet, AmazonLayout.WaterY), "desert track sample " + i + " must not be in the Amazon river rule");
            }
        }

        [Test]
        public void NoWallsAnywhereOnTheMap()
        {
            int bad = 0; string first = null;
            for (float x = DesertLayout.MinX + 3f; x < DesertLayout.MaxX; x += 37f)
                for (float z = DesertLayout.MinZ + 3f; z < DesertLayout.MaxZ; z += 37f)
                {
                    if (NearSteepBeat(x, z)) continue; // the dune wall and canyon ledge are intentionally steep
                    float h = DesertHeight.Height(x, z);
                    float dx = UnityEngine.Mathf.Abs(DesertHeight.Height(x + 1f, z) - h), dz = UnityEngine.Mathf.Abs(DesertHeight.Height(x, z + 1f) - h);
                    if (UnityEngine.Mathf.Max(dx, dz) > 0.8f) { bad++; first = first ?? (x + "," + z + " step " + UnityEngine.Mathf.Max(dx, dz)); }
                }

            Assert.AreEqual(0, bad, bad + " points have a >0.8 m step per metre; first at " + first);
        }

        [Test]
        public void WadiCutsAChannelAcrossTheRouteAndNothingOnTheSaltFlat()
        {
            float cut = 0f;
            for (int k = 0; k < DesertWadi.Count; k++) { UnityEngine.Vector2 q = DesertWadi.PointAt(k); cut = UnityEngine.Mathf.Max(cut, DesertHeight.WadiDepth(q.x, q.y)); }
            Assert.Greater(cut, 1.5f, "a real stream channel along the wadi");
            Assert.AreEqual(0f, DesertHeight.WadiDepth(DesertLayout.Control[3].x, DesertLayout.Control[3].z), 1e-4f, "no wadi on the salt flat");
        }

        [Test]
        public void CanyonWallsRiseBesideTheRoadInTheCanyonBeat()
        {
            int i = NearestSample(DesertLayout.Control[16]);
            UnityEngine.Vector2 t = DesertLayout.Track[i], tan = (DesertLayout.Track[i + 1] - DesertLayout.Track[i - 1]).normalized, n = new UnityEngine.Vector2(-tan.y, tan.x);
            float road = DesertHeight.Height(t.x, t.y), best = 0f;
            foreach (float side in new[] { -1f, 1f })
            {
                UnityEngine.Vector2 q = t + n * side * 80f;
                best = UnityEngine.Mathf.Max(best, DesertHeight.Height(q.x, q.y) - road);
            }

            Assert.Greater(best, 12f, "walls tower over the road");
            Assert.AreEqual(0f, DesertHeight.CanyonWall(0f, 0f, 80f), 1e-6f, "no walls outside the canyon stretch");
        }

        [Test]
        public void NoCliffAnywhereAfterWadiAndCanyon()
        {
            float worst = 0f, wx = 0f, wz = 0f;
            for (float x = DesertLayout.MinX; x < DesertLayout.MaxX - 4f; x += 14f)
                for (float z = DesertLayout.MinZ; z < DesertLayout.MaxZ - 4f; z += 14f)
                {
                    if (NearSteepBeat(x, z)) continue;
                    float h = DesertHeight.Height(x, z);
                    float sl = UnityEngine.Mathf.Max(UnityEngine.Mathf.Abs(DesertHeight.Height(x + 3f, z) - h) / 3f, UnityEngine.Mathf.Abs(DesertHeight.Height(x, z + 3f) - h) / 3f);
                    if (sl > worst) { worst = sl; wx = x; wz = z; }
                }

            Assert.LessOrEqual(worst, 0.85f, "steepest ground slope at " + wx + "," + wz);
        }

        /// <summary>True within 90 m of the dune wall face or the canyon ledge: the two beats that are steep on purpose (named exception to the global slope cap).</summary>
        private static bool NearSteepBeat(float x, float z)
        {
            UnityEngine.Vector2 p = new UnityEngine.Vector2(x, z);
            if (InCanyonCountry(p)) return true;
            if (DesertDesignedRelief.Near(x, z)) return true;
            if (SlapstickTerrain.NearSite(x, z)) return true; // lane FORCE: ravines and gate walls of the slapstick sites are steep on purpose
            if (DesertWadi.NearPit(x, z, 8f)) return true; // the wadi pond and the broken-bridge pinch have steep banks on purpose
            foreach (float arc in new[] { DesertLayout.WallArc - DesertBeats.WallRun * 0.5f, DesertLayout.LedgeArc, DesertLayout.TempleLedgeArc })
            {
                int i = 0;
                while (i < DesertLayout.TrackArc.Length - 1 && DesertLayout.TrackArc[i] < arc) i++;
                if (UnityEngine.Vector2.Distance(p, DesertLayout.Track[i]) < 90f) return true;
            }

            return false;
        }

        /// <summary>Within 290 m of the canyon stretch (Control 14..19): layered cliffs, slot canyons and the chasm are steep on purpose.</summary>
        private static bool InCanyonCountry(UnityEngine.Vector2 p)
        {
            int a = NearestSample(DesertLayout.Control[14]), b = NearestSample(DesertLayout.Control[19]);
            for (int i = a; i <= b; i += 3) if (UnityEngine.Vector2.Distance(p, DesertLayout.Track[i]) < 290f) return true;
            return false;
        }

        private static int NearestSample(UnityEngine.Vector3 c)
        {
            DesertLayout.NearestTrack(new UnityEngine.Vector2(c.x, c.z), 50f, out _, out int i);
            return i;
        }

        [Test]
        public void TheDesertHasNoBridgeCrossings()
        {
            Assert.AreEqual(0, DesertLevel.Instance.Crossings.Length);
        }
    }
}
