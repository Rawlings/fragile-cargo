using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    public sealed class CanyonSetPiecesTests
    {
        private static Vector2 World(CanyonSetPieces.Frame f, float s, float l) => f.P + f.D * s + f.R * l;

        [Test]
        public void TheChasmIsAPitAcrossTheRoadWithAReturnRampAndSandFloor()
        {
            CanyonSetPieces.Frame f = CanyonSetPieces.ChasmFrame;
            Vector2 mid = World(f, 0f, 0f), far = World(f, 0f, 30f), before = World(f, -CanyonSetPieces.ChasmEdge - CanyonSetPieces.EscapeLength - 15f, 0f);
            Assert.Greater(CanyonSetPieces.Cut(mid.x, mid.y), CanyonSetPieces.ChasmDepth - 0.1f, "pit floor at the centre");
            Assert.AreEqual(0f, CanyonSetPieces.Cut(before.x, before.y), 1e-3f, "road before the escape ramp is untouched");
            Assert.AreEqual(1f, CanyonSetPieces.PitSoftness(mid.x, mid.y), "the pit floor is soft sand");
            float prev = CanyonSetPieces.ChasmDepth + 1f;
            for (float s = -CanyonSetPieces.ChasmEdge - 1f; s > -CanyonSetPieces.ChasmEdge - CanyonSetPieces.EscapeLength; s -= 3f)
            {
                Vector2 p = World(f, s, 11.5f); float c = CanyonSetPieces.Cut(p.x, p.y);
                Assert.LessOrEqual(c, prev + 1e-3f, "the return ramp climbs steadily");
                prev = c;
            }

            Assert.Less(prev, 1.2f, "and meets road level at its far end");
            Assert.AreEqual(0f, CanyonSetPieces.Cut(far.x, far.y), 1e-3f * 50f + 1f, "beyond the canyon floor the ground is not cut");
        }

        [Test]
        public void TheSwitchbackDropsOnTheOutsideOnly()
        {
            float mid = 0.5f * (CanyonSetPieces.DropArc0 + CanyonSetPieces.DropArc1);
            CanyonSetPieces.Frame f = CanyonSetPieces.At(mid);
            Vector2 outer = f.P + f.R * CanyonSetPieces.DropSide * 16f, inner = f.P - f.R * CanyonSetPieces.DropSide * 16f;
            Assert.Greater(CanyonSetPieces.Cut(outer.x, outer.y), CanyonSetPieces.DropDepth * 0.7f);
            Assert.AreEqual(0f, CanyonSetPieces.Cut(inner.x, inner.y), 1e-3f);
            Assert.AreEqual(0f, CanyonSetPieces.Cut(f.P.x, f.P.y), 1e-3f, "the road itself is whole");
        }

        [Test]
        public void CanyonWallsAreTallAndTheRockfallSlotHasABench()
        {
            CanyonSetPieces.Frame f = CanyonSetPieces.At(CanyonSetPieces.DropArc0 - 120f);
            float best = 0f;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2 p = f.P + f.R * side * 70f; best = Mathf.Max(best, DesertHeight.CanyonWall(p.x, p.y, 70f));
            }

            Assert.Greater(best, 30f, "layered walls tower over the road");
            CanyonSetPieces.Frame q = CanyonSetPieces.SqueezeFrame;
            Vector2 bench = q.P + q.R * CanyonSetPieces.SlotSide[0] * (CanyonSetPieces.SqueezeFloorHalf + CanyonSetPieces.SlotBench * 4.5f);
            float h = DesertHeight.CanyonWall(bench.x, bench.y, Vector2.Distance(bench, q.P));
            Assert.That(h, Is.InRange(CanyonSetPieces.SlotBench - 2.5f, CanyonSetPieces.SlotBench + 2.5f), "the slot floor rises to a flat bench for the cascade boulders");
        }
    }
}
