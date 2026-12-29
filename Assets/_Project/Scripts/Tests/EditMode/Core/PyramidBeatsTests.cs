using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public class PyramidBeatsTests
    {
        [Test]
        public void EveryLapHasABeatAndNoTwoAdjacentLapsMatch()
        {
            Assert.AreEqual(PyramidLayout.Laps, PyramidBeats.Count);
            for (int k = 1; k < PyramidLayout.Laps; k++)
                Assert.AreNotEqual(PyramidBeats.For(k - 1).Type, PyramidBeats.For(k).Type, "laps " + (k - 1) + " and " + k + " repeat");
        }

        [Test]
        public void FourOrMoreDistinctBeatTypes() { Assert.GreaterOrEqual(PyramidBeats.DistinctTypes(), 4); }

        [Test]
        public void AClearLineAlwaysExistsAndBeatsAvoidTheGatesAndLapEnds()
        {
            for (int k = 0; k < PyramidLayout.Laps; k++)
            {
                PyramidBeat b = PyramidBeats.For(k);
                Assert.GreaterOrEqual(PyramidBeats.ClearLane(b.Type), PyramidBeats.MinClearLane, "lap " + k);
                float half = b.Length * 0.5f / PyramidBeats.LapLength(k);
                Assert.Greater(b.Fraction - half, 0.04f, "lap " + k + " starts too near the lap start"); Assert.Less(b.Fraction + half, 0.96f, "lap " + k + " ends too near the lap end");
                bool gateLap = k >= 2 && k % 2 == 0;
                if (gateLap && b.Type != PyramidBeatType.None) Assert.Greater(System.Math.Abs(PyramidBeats.AlongFrom(b, 0.5f)), b.Length * 0.5f + 6f, "beat on lap " + k + " sits under the temple gate");
            }
        }

        [Test]
        public void WeakWindowsMoveFromLapToLap()
        {
            for (int k = 1; k < PyramidLayout.Laps; k++)
            {
                float d = PyramidBeats.WeakWindowStart(k) - PyramidBeats.WeakWindowStart(k - 1); d -= UnityEngine.Mathf.Round(d);
                Assert.Greater(UnityEngine.Mathf.Abs(d), 0.15f, "weak window of lap " + k + " lines up with the lap below");
            }

            int weak = 0;
            for (float f = 0f; f < 1f; f += 0.001f) if (PyramidBeats.IsWeak(5, f)) weak++;
            Assert.That(weak, Is.InRange(5, 80), "a window, not the whole lap");
        }

        [Test]
        public void DriftIsSlowNotAStop()
        {
            // drift drag must stay below the same bound the sand rules already guarantee (a stopped bus can always pull away)
            Assert.LessOrEqual(PyramidBeats.DriftRolling, 0.2f);
            Assert.GreaterOrEqual(PyramidBeats.DriftGrip, 0.3f);
            Assert.IsTrue(PyramidBeats.InDrift(2, 0.78f));
            Assert.IsFalse(PyramidBeats.InDrift(1, 0.30f));
        }
    
        [Test]
        public void SqueezeSlalomLineClearsEveryWallWithABusAndMargin()
        {
            const float half = 1.6f + 0.2f;   // real bus half width (boards, steps: measured contact at 1.6 m) + margin
            Assert.Greater(PyramidBeats.SqueezeLaneT(-PyramidBeats.SqueezeSpacing) - half, PyramidBeats.SqueezeWallGapEdge, "wall 0 gap");
            Assert.Greater(PyramidBeats.SqueezeLaneT(PyramidBeats.SqueezeSpacing) - half, PyramidBeats.SqueezeWallGapEdge, "wall 2 gap");
            Assert.Less(PyramidBeats.SqueezeLaneT(0f) + half, PyramidBeats.SqueezeStubInner, "stub");
            Assert.Less(PyramidBeats.SqueezeLaneT(PyramidBeats.SqueezeSwapIn1) + half, PyramidBeats.SqueezeStubInner, "stub lane reached before the stub");
            Assert.Less(PyramidBeats.SqueezeStubInner - PyramidBeats.SqueezeWallGapEdge, 2f * 1.6f, "no straight line clears both: the chicane stays a chicane");
            for (float a = -30f; a <= 30f; a += 0.5f)   // never steer harder than ~0.5 m of lateral per metre
                Assert.Less(Mathf.Abs(PyramidBeats.SqueezeLaneT(a + 0.5f) - PyramidBeats.SqueezeLaneT(a)), 0.4f);
        }
    }
}
