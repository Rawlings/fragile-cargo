using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.FieldBuilding.Tests
{
    /// <summary>The desert kicker trenches (DesertChallenges.GapJump) put a PlankAnchor on each lip: a default plank must be able to snap across the trench.</summary>
    public class PlankTrenchSpanTests
    {
        private static bool Snaps(float gap)
        {
            var cfg = ScriptableObject.CreateInstance<PlankConfig>();
            var anchors = new List<PlankAnchor> { new PlankAnchor(new Vector3(0f, 3.4f, 0f)), new PlankAnchor(new Vector3(0f, 3.4f, gap)) };
            bool ok = PlankMath.TrySnap(new Vector3(0f, 3.4f, gap * 0.5f), anchors, cfg, out _);
            Object.DestroyImmediate(cfg);
            return ok;
        }

        [Test] public void KickerTrenchOf3mIsBridgeable() => Assert.IsTrue(Snaps(3.0f));
        [Test] public void OldAnchorSpacingOf3_7mWasNot() => Assert.IsFalse(Snaps(3.7f));
    }
}
