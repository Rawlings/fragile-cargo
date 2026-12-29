using FragileCargo.FieldBuilding;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.FieldBuilding.Tests
{
    /// <summary>Pure pins for PlankAnchorPoint.WidthScaleNear / LoadScaleNear (they fold PlankMath.Fold*Scale over the anchor registry). WidthScale is scene data: host and clients must derive the same plank width.</summary>
    public class PlankScaleSelectionTests
    {
        private static readonly Vector3 Here = new Vector3(100f, 0f, 0f);

        private static float Width(params (float x, float scale)[] anchors)
        {
            float best = 1f;
            foreach (var a in anchors) best = PlankMath.FoldWidthScale(best, new Vector3(a.x, 0f, 0f), a.scale, Here, 3f);
            return best;
        }

        private static float Load(params (float x, float scale)[] anchors)
        {
            float best = float.MaxValue;
            foreach (var a in anchors) best = PlankMath.FoldLoadScale(best, new Vector3(a.x, 0f, 0f), a.scale, Here, 3f);
            return best == float.MaxValue ? 1f : best;
        }

        [Test] public void WidthNoAnchorsIsOne() => Assert.AreEqual(1f, Width(), 1e-6f);
        [Test] public void WidthNearestPondAnchorScaleApplies() => Assert.AreEqual(1.26f, Width((101f, 1.26f)), 1e-6f);
        [Test] public void WidthLargestInRangeWins() => Assert.AreEqual(1.5f, Width((99f, 1.26f), (102f, 1.5f), (100f, 1f)), 1e-6f);
        [Test] public void WidthOutOfRangeIsOne() => Assert.AreEqual(1f, Width((110f, 2f)), 1e-6f);
        [Test] public void WidthOutOfRangeAnchorDoesNotBeatInRange() => Assert.AreEqual(1.26f, Width((100f, 1.26f), (150f, 3f)), 1e-6f);
        [Test] public void WidthNeverBelowOne() => Assert.AreEqual(1f, Width((100f, 0.5f)), 1e-6f);
        [Test] public void WidthRangeIsExclusive() => Assert.AreEqual(1f, Width((103f, 2f)), 1e-6f);

        [Test] public void LoadNoAnchorsIsOne() => Assert.AreEqual(1f, Load(), 1e-6f);
        [Test] public void LoadSoundSpanRaisesTheLimit() => Assert.AreEqual(2f, Load((100f, 2f), (101f, 2f)), 1e-6f);
        [Test] public void LoadSmallestInRangeWins() => Assert.AreEqual(0.7f, Load((100f, 2f), (101f, 0.7f)), 1e-6f);
        [Test] public void LoadOutOfRangeIsOne() => Assert.AreEqual(1f, Load((120f, 0.3f)), 1e-6f);
    }
}
