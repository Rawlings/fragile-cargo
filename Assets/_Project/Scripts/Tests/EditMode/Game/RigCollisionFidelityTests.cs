using FragileCargo.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace FragileCargo.Game.Tests
{
    /// <summary>
    /// What you see is what blocks you: the built bus and trailer prefabs (with their art) must stop an on-foot capsule (CharacterController 0.3 x 1.75) wherever the drawn model is solid.
    /// No lateral gap wider than the capsule on any of the four sides at ground, knee and deck height (RigCollisionAudit; ~10 s). Skipped when the prefabs are not built (builder output is gitignored).
    /// </summary>
    public class RigCollisionFidelityTests
    {
        private const string Trailer = "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxTrailer.prefab", Bus = "Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxCar.prefab";

        private static RigCollisionAudit.RigResult Run(string label, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) Assert.Ignore(path + " not built (python3 Tools/go.py)");
            LogAssert.ignoreFailingMessages = true;   // art builders call Object.Destroy on throw-away helpers: harmless in edit mode
            try { return RigCollisionAudit.AuditPrefab(label, path); }
            finally { LogAssert.ignoreFailingMessages = false; }
        }

        [Test]
        public void TrailerHasNoGapWiderThanThePlayerCapsule()
        {
            RigCollisionAudit.RigResult r = Run("Trailer", Trailer);
            Assert.AreEqual(0, r.WideGapRuns, string.Join("\n", r.Notes) + "\n" + string.Join("\n", r.Sides.ConvertAll(s => s.Side + " " + s.Height + " pass " + s.Pass + " inside " + s.Inside + " run " + s.MaxGapRun)));
            Assert.LessOrEqual(r.TotalGapSamples, 24, "samples where the capsule enters the drawn trailer by > 0.2 m: " + r.TotalGapSamples);
        }

        [Test]
        public void TrailerDeckAndDrawbarFaceTheSameWayAsTheColliders()
        {
            RigCollisionAudit.RigResult r = Run("Trailer", Trailer);
            // The drawn deck must reach the tail overhang the colliders cover and the drawbar must point at the bus (+z): a turned-around model (the FBX imports 180 deg off) leaves walkable deck without collision.
            Assert.LessOrEqual(r.NoColliderUnderVisual, 10, "drawn surfaces above 0.5 m with no collider beneath: " + r.NoColliderUnderVisual);
        }

        [Test]
        public void TrailerCollidersStayWithinTheDrawnBoardsAndOnlyTheNamedCageRisesAboveThem()
        {
            RigCollisionAudit.RigResult r = Run("Trailer", Trailer);
            Assert.AreEqual(0, r.DeckWideRuns, "the deck-standing sweep must find no gap either (tail rails and headboard are StandPlayer* boxes)");
            // The only collider far above the drawn trailer is the crate cage (StandCage*, layer RigLayers.Cage: cargo-only, the player and static scenery ignore it). The audit measures the capsule
            // without it: the player-visible top must stay within 0.15 m of the drawn top (rails 0.55 m vs the board posts: ratchet, was 2.95 m above with the cage counted).
            Assert.LessOrEqual(r.ColliderAboveVisual, 100, "cells where a player-visible collider is > 0.15 m above the drawn surface: " + r.ColliderAboveVisual + "\n" + string.Join("\n", r.Notes));
            Assert.LessOrEqual(r.PlayerTopAboveVisual, 0.15f, "player-visible collider top above the drawn top (m)");
        }

        [Test]
        public void BusHasNoNewGapWiderThanThePlayerCapsule()
        {
            RigCollisionAudit.RigResult r = Run("Bus", Bus);
            Assert.LessOrEqual(r.WideGapRuns, 1, "known: the sliding-door opening only (bull bar, rear bumper and spare wheel are StandPlayer* colliders now); a new gap fails: " + string.Join("\n", r.Sides.ConvertAll(s => s.Side + " " + s.Height + " pass " + s.Pass + " inside " + s.Inside + " run " + s.MaxGapRun)));
        }
    }
}
