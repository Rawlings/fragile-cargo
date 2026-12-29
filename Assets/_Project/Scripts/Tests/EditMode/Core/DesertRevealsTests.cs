using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>Lane REVEAL5: the canyon vista must be readable from the driver's seat, fit inside the map (no empty fogged plain behind it) and a drive-off must recover, not soft-lock (no railings: owner rule).</summary>
    public class DesertRevealsTests
    {
        [Test]
        public void LipIsCloseEnoughToSeeTheFloorFromTheDriversEye()
        {
            float s = DesertReveals.VistaA + 45f; var f = CanyonSetPieces.At(s);
            float lip = -1f, deepest = 0f;
            for (float l = 0f; l < 400f; l += 0.5f)
            {
                Vector2 p = f.P - f.R * l; float d = DesertReveals.VistaDepth(p.x, p.y);
                if (lip < 0f && d > 5f) lip = l;
                deepest = Mathf.Max(deepest, d);
            }
            Assert.Greater(lip, 0f, "the canyon is cut left of the road");
            Assert.LessOrEqual(lip, 16f, "lip within 16 m: from a 2.8 m eye it sits >10 deg below the horizon");
            Assert.GreaterOrEqual(deepest, 60f, "the drop is deep");
        }

        [Test]
        public void FarWallStaysInsideTheMap()
        {
            for (float s = DesertReveals.VistaA - 100f; s < DesertReveals.VistaB + 260f; s += 12f)
            {
                var f = CanyonSetPieces.At(s);
                for (float l = 0f; l < 460f; l += 2f)
                {
                    Vector2 p = f.P - f.R * l;
                    if (DesertReveals.VistaDepth(p.x, p.y) <= 1f) continue;
                    Assert.That(p.x, Is.InRange(DesertLayout.MinX + 10f, DesertLayout.MaxX - 10f), "canyon cut x at s=" + s + " lat=" + l);
                    Assert.That(p.y, Is.InRange(DesertLayout.MinZ + 10f, DesertLayout.MaxZ - 10f), "canyon cut z at s=" + s + " lat=" + l);
                }
            }
        }

        [Test]
        public void DrivingOffTheRimRecoversWithoutALandingOrASoftLock()
        {
            // The fall watch runs against the last safe spot (the rim road): 25 m below it is a Fell recovery to the checkpoint, long before the 78 m canyon floor.
            Vector3 safe = new Vector3(0f, 90f, 0f);
            Assert.IsFalse(RecoveryRules.HasFallen(safe + Vector3.down * 10f, -15f, safe.y, float.NaN), "a 10 m ledge hop is not a fall");
            Assert.IsTrue(RecoveryRules.HasFallen(safe + Vector3.down * (RecoveryTuning.FallBelowSafe + 1f), -15f, safe.y, float.NaN), "past 25 m below the rim it is");
            Assert.Less(RecoveryTuning.FallBelowSafe, DesertReveals.VistaDepth0, "the watch fires in the air, so the rig never lands on the canyon floor");
        }
    }
}
