using System.Collections.Generic;
using FragileCargo.Core.Build;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class BuildTests
    {
        private static BuildConfig Config()
        {
            var c = BuildConfig.CreateDefault();
            return c;
        }

        [Test, Category("Critical")]
        public void EveryPieceHasPartsAndAtLeastOneCollider()
        {
            BuildConfig cfg = Config();
            var parts = new List<BuildPart>();
            foreach (BuildPieceDef def in cfg.Pieces)
            {
                float len = BuildConfig.IsBridge(def.Kind) ? 6f : def.MaxSpan;
                BuildLayout.Generate(def, len, 0, parts);
                int colliders = 0, visible = 0;
                foreach (BuildPart p in parts) { if (p.Collide) colliders++; if (p.Render) visible++; }
                Assert.Greater(colliders, 0, def.Kind + " has no collider");
                Assert.Greater(visible, 5, def.Kind + " has too few visible parts");
            }
        }

        [Test, Category("Critical")]
        public void BridgeDeckColliderCoversTheWholeSpanAtDeckHeight()
        {
            BuildConfig cfg = Config();
            var parts = new List<BuildPart>();
            foreach (BuildKind kind in new[] { BuildKind.PlankBridge, BuildKind.LogBridge })
            {
                BuildPieceDef def = cfg.Get(kind);
                float len = BuildLayout.PieceLength(def, 7f);
                BuildLayout.Generate(def, len, 0, parts);
                BuildPart slab = parts.Find(p => p.Collide);
                Assert.AreEqual(len, slab.Size.z, 1e-3f);
                Assert.AreEqual(0f, slab.Center.y + slab.Size.y * 0.5f, 1e-3f, "deck top must be local y = 0");
            }
        }

        [Test, Category("Critical")]
        public void BridgeLengthIsClampedToTheSpanLimits()
        {
            BuildPieceDef def = Config().Get(BuildKind.PlankBridge);
            Assert.AreEqual(def.MaxSpan + 2f * def.Bearing, BuildLayout.PieceLength(def, 99f), 1e-3f);
            Assert.AreEqual(def.MinSpan + 2f * def.Bearing, BuildLayout.PieceLength(def, 0f), 1e-3f);
        }

        [Test, Category("Critical")]
        public void RampSurfaceRisesByTheRequestedAngle()
        {
            BuildConfig cfg = Config();
            BuildPieceDef def = cfg.Get(BuildKind.Ramp);
            var parts = new List<BuildPart>();
            BuildLayout.Generate(def, def.MaxSpan, 2, parts); // 28 deg
            BuildPart slope = parts.Find(p => p.Collide);
            Vector3 up = slope.Rotation * Vector3.up;
            float top = slope.Center.y + (up * (slope.Size.y * 0.5f)).y;
            Assert.AreEqual(BuildLayout.Height(def, 2, def.MaxSpan) * 0.5f, top, 0.05f);
        }

        [Test, Category("Critical")]
        public void CostsScaleWithBridgeLengthButNotForOtherPieces()
        {
            BuildConfig cfg = Config();
            var small = new List<BuildCost>();
            var large = new List<BuildCost>();
            cfg.CostFor(BuildKind.PlankBridge, 4f, small);
            cfg.CostFor(BuildKind.PlankBridge, 10f, large);
            Assert.Less(small[0].Count, large[0].Count);
            cfg.CostFor(BuildKind.Ramp, 1f, small);
            cfg.CostFor(BuildKind.Ramp, 99f, large);
            Assert.AreEqual(small[0].Count, large[0].Count);
        }

        [Test, Category("Critical")]
        public void OverloadDamageStartsOnlyAboveTheLimitAndSmallBumpsAreFree()
        {
            BuildPieceDef def = Config().Get(BuildKind.PlankBridge);
            Assert.AreEqual(0f, BuildMath.OverloadDamage(def.LoadLimit * 0.99f, def, 0.02f));
            Assert.Greater(BuildMath.OverloadDamage(def.LoadLimit * 1.5f, def, 0.02f), 0f);
            Assert.AreEqual(0f, BuildMath.ImpactDamage(def.ImpactFreeNs * 0.5f, def));
            Assert.Greater(BuildMath.ImpactDamage(def.ImpactFreeNs * 5f, def), 0f);
            // A plank bridge carries one car (~12 kN) but not a car and a loaded trailer's worth of bounce for long.
            Assert.Greater(def.LoadLimit, 12000f);
        }

        [Test, Category("Critical")]
        public void SeesawTiltFollowsTheWeight()
        {
            float max = BuildLayout.SeesawMaxTilt;
            Assert.AreEqual(-max, BuildMath.SeesawTarget(0f, 0f, max, 600f), 1e-3f, "empty rests with the back end down");
            Assert.AreEqual(max, BuildMath.SeesawTarget(0f, 9000f, max, 600f), 1e-3f);
            Assert.AreEqual(-max, BuildMath.SeesawTarget(9000f, 0f, max, 600f), 1e-3f);
            Assert.AreEqual(0f, BuildMath.SeesawTarget(5000f, 5000f, max, 600f), 1e-3f);
        }

        [Test, Category("Critical")]
        public void SagGrowsWithLoadAndDamage()
        {
            Assert.Less(BuildMath.Sag(10f, 0f, 1f), BuildMath.Sag(10f, 1f, 1f));
            Assert.Less(BuildMath.Sag(10f, 0.5f, 1f), BuildMath.Sag(10f, 0.5f, 0.3f));
            Assert.Less(BuildMath.Sag(10f, 1f, 1f), 0.3f, "a healthy bridge never dips more than a hand's width");
        }

        [Test, Category("Critical")]
        public void FootprintOverlapSeesEndToEndTouchAsFreeAndStackingAsBlocked()
        {
            var half = new Vector2(1.4f, 2.75f);
            Assert.IsFalse(BuildPlacement.FootprintsOverlap(Vector3.zero, 0f, half, new Vector3(0f, 0f, 5.5f), 0f, half), "end to end is allowed");
            Assert.IsTrue(BuildPlacement.FootprintsOverlap(Vector3.zero, 0f, half, new Vector3(0f, 0f, 3f), 0f, half));
            Assert.IsTrue(BuildPlacement.FootprintsOverlap(Vector3.zero, 0f, half, new Vector3(1f, 0f, 0f), 90f, half));
            Assert.IsFalse(BuildPlacement.FootprintsOverlap(Vector3.zero, 0f, half, new Vector3(6f, 0f, 0f), 0f, half));
        }

        [Test, Category("Critical")]
        public void EveryPieceCostUsesKnownItems()
        {
            string[] known = { BuildItems.Plank, BuildItems.LongPlank, BuildItems.Log, BuildItems.Rope, BuildItems.ScrapMetal, BuildItems.NailsBolts, BuildItems.Tyre, BuildItems.Barrel, BuildItems.Tarp, BuildItems.Sandbag, BuildItems.VineRope };
            foreach (BuildPieceDef def in Config().Pieces)
                foreach (BuildCost c in def.Cost)
                {
                    Assert.Contains(c.ItemId, known, def.Kind + " uses " + c.ItemId);
                    Assert.Greater(c.Count, 0);
                }
        }

        [Test, Category("Critical")]
        public void LogBridgeSpansTheGorgeButLongerMeansWeaker()
        {
            BuildConfig cfg = Config();
            BuildPieceDef log = cfg.Get(BuildKind.LogBridge);
            Assert.GreaterOrEqual(log.MaxSpan, 27f, "must cover the 26 m gorge at deck level");
            float shortLimit = BuildMath.LimitFor(log, 8f), gorgeLimit = BuildMath.LimitFor(log, 30f);
            Assert.AreEqual(log.LoadLimit, shortLimit, 1f);
            Assert.Less(gorgeLimit, shortLimit);
            const float rigNewtons = 21000f; // 1500 kg car + 450 kg trailer + crate
            Assert.Greater(gorgeLimit, rigNewtons * 1.3f, "a normal rig must cross a gorge-length log bridge without harm");
            Assert.AreEqual(0f, BuildMath.OverloadDamage(rigNewtons, log, 1f, 30f), 1e-4f);
            Assert.Greater(BuildMath.OverloadDamage(rigNewtons * 6f, log, 1f, 30f) * 3f, log.Hp, "six times the weight snaps it within three seconds");
        }

        [Test, Category("Critical")]
        public void GorgeBridgeIsNarrowCreakyButCarriesANormalRig()
        {
            BuildPieceDef gorge = BuildConfig.CreateDefault().Get(BuildKind.GorgeBridge);
            Assert.AreEqual(BuildKind.GorgeBridge, gorge.Kind);
            Assert.AreEqual(0f, BuildMath.OverloadDamage(21000f, gorge, 1f, 32.6f), 1e-4f);
            Assert.Greater(BuildMath.OverloadDamage(gorge.LoadLimit * 2f, gorge, 1f, 32.6f) * 4f, gorge.Hp);
        }

        [Test, Category("Critical")]
        public void WobbleGrowsWithLoadAndIsSmall()
        {
            Assert.AreEqual(0f, BuildMath.Wobble(0.2f, 1.3f, 0f), 1e-5f);
            float peak = 0f;
            for (float t = 0f; t < 6f; t += 0.01f) peak = Mathf.Max(peak, Mathf.Abs(BuildMath.Wobble(1f, t, 0.5f)));
            Assert.Greater(peak, 0.03f);
            Assert.Less(peak, 0.1f);
        }

        [Test, Category("Critical")]
        public void EveryHandPlacedPieceHasAnItemACollidingPartAndAMass()
        {
            var parts = new List<BuildPart>();
            foreach (FreePieceDef f in FreePieceDef.Defaults())
            {
                Assert.IsTrue(FreePieceDef.IsFree(f.Kind), f.Name);
                Assert.IsNotNull(Items.ItemCatalog.Get(f.ItemId.ToLowerInvariant().Replace(' ', '_')), f.Name + " item " + f.ItemId);
                f.Generate(parts, f.Length);
                Assert.IsTrue(parts.Exists(p => p.Collide), f.Name + " collides");
                Assert.Greater(f.MassFor(f.Length), 1f, f.Name);
                Assert.AreEqual(f.Length, f.ClampLength(f.Length * 9f) / (f.Scalable ? 1.5f : 1f), 1e-4f, f.Name + " clamps to 1.5x");
            }
        }

        [Test, Category("Critical")]
        public void RestOffsetPutsAnyOrientedBoxExactlyOnTheSurface()
        {
            Vector3 half = new Vector3(0.3f, 0.05f, 1.5f);
            Assert.AreEqual(0.05f, FreePlaceMath.RestOffset(Quaternion.identity, half, Vector3.up), 1e-5f);
            Assert.AreEqual(1.5f, FreePlaceMath.RestOffset(Quaternion.Euler(90f, 0f, 0f), half, Vector3.up), 1e-4f); // stood on end
            float tilted = FreePlaceMath.RestOffset(Quaternion.Euler(30f, 0f, 0f), half, Vector3.up);
            Assert.AreEqual(Mathf.Cos(30f * Mathf.Deg2Rad) * 0.05f + Mathf.Sin(30f * Mathf.Deg2Rad) * 1.5f, tilted, 1e-4f);
        }

        [Test, Category("Critical")]
        public void SnapButtsAPieceUpToTheEndOfAnotherAndTurnsItToMatch()
        {
            var targets = new List<SnapTarget> { new SnapTarget { Position = new Vector3(0f, 0.05f, 0f), Rotation = Quaternion.identity, Half = new Vector3(0.3f, 0.05f, 1.5f) } };
            Vector3 pos = new Vector3(0.1f, 0.05f, 3.4f); // 0.4 m beyond the end (the end is at z = 1.5, my half length 1.5 -> touching at 3.0)
            Quaternion rot = Quaternion.Euler(0f, 12f, 0f);
            Assert.IsTrue(BuildSnap.Snap(ref pos, ref rot, new Vector3(0.3f, 0.05f, 1.5f), targets, 0.8f));
            Assert.AreEqual(0f, pos.x, 1e-4f);
            Assert.AreEqual(3.0f, pos.z, 1e-4f);
            Assert.Less(Quaternion.Angle(rot, Quaternion.identity), 0.5f);
        }

        [Test, Category("Critical")]
        public void SnapIgnoresFarPiecesAndAwkwardAngles()
        {
            var targets = new List<SnapTarget> { new SnapTarget { Position = Vector3.zero, Rotation = Quaternion.identity, Half = new Vector3(0.3f, 0.05f, 1.5f) } };
            Vector3 pos = new Vector3(0f, 0f, 9f);
            Quaternion rot = Quaternion.identity;
            Assert.IsFalse(BuildSnap.Snap(ref pos, ref rot, new Vector3(0.3f, 0.05f, 1.5f), targets, 0.8f));
            pos = new Vector3(0f, 0f, 3.1f);
            rot = Quaternion.Euler(0f, 45f, 0f);
            Assert.IsFalse(BuildSnap.Snap(ref pos, ref rot, new Vector3(0.3f, 0.05f, 1.5f), targets, 0.8f), "45 degrees is neither parallel nor square");
        }

        [Test, Category("Critical")]
        public void SnapKeepsAPlankOverABarrelInsteadOfShovingItBesideIt()
        {
            var targets = new List<SnapTarget> { new SnapTarget { Position = new Vector3(0f, 0.45f, 0f), Rotation = Quaternion.identity, Half = new Vector3(0.31f, 0.45f, 0.31f) } };
            Vector3 pos = new Vector3(0f, 0.935f, 0f);
            Quaternion rot = Quaternion.identity;
            BuildSnap.Snap(ref pos, ref rot, new Vector3(0.225f, 0.035f, 1.5f), targets, 0.8f);
            Assert.AreEqual(0f, pos.x, 0.01f, "the plank stays centred over the barrel (seesaw), not pushed to its side");
        }

        [Test, Category("Critical")]
        public void SnapSideBySideWidensADeck()
        {
            var targets = new List<SnapTarget> { new SnapTarget { Position = Vector3.zero, Rotation = Quaternion.identity, Half = new Vector3(0.3f, 0.05f, 1.5f) } };
            Vector3 pos = new Vector3(0.9f, 0f, 0.2f);
            Quaternion rot = Quaternion.identity;
            Assert.IsTrue(BuildSnap.Snap(ref pos, ref rot, new Vector3(0.3f, 0.05f, 1.5f), targets, 0.8f));
            Assert.AreEqual(0.61f, pos.x, 1e-3f);
            Assert.AreEqual(0f, pos.z, 1e-3f); // within 0.4 m along the piece: lined up
        }
    }
}
