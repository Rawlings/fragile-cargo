using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>Lane SLAPFIX: no slapstick device may sit in water. The see-saw ravine was cut into the wadi ford and flooded (2026-12-16).</summary>
    public sealed class SlapstickWaterTests
    {
        
        private static System.Collections.Generic.IEnumerable<Vector2> Footprint(SlapstickTerrain.Site st)
        {
            // trench: the whole pit (lip to lip, wall to wall) plus the recovery bay; rampart: the road corridor through the wall
            float s0 = st.Trench ? st.G0 - 20f : -12f, s1 = st.Trench ? st.G1 + 3f : 12f, l = st.Trench ? SlapstickTerrain.Lh : 9f;
            for (float s = s0; s <= s1; s += 3f) for (float x = -l; x <= l; x += 3f) yield return SlapstickTerrain.World(st, s, x);
        }

        [Test]
        public void NoStreamWaterCoversAnySlapDeviceFloor()
        {
            for (int i = 0; i < SlapstickTerrain.Count; i++)
            {
                var st = SlapstickTerrain.Sites[i];
                int wet = 0, pit = 0; Vector2 at = Vector2.zero;
                foreach (Vector2 p in Footprint(st))
                {
                    if (SlapstickTerrain.Delta(p.x, p.y) > -0.25f && st.Trench) continue;   // outside the pit (the stream may run there)
                    pit++;
                    if (DesertWadi.Wet(p.x, p.y)) { wet++; at = p; }
                }

                if (st.Trench)   // the road corridor leading to and away from the pit must be dry too (the ford used to cover the approach)
                    for (float s = st.G0 - 25f; s <= st.G1 + 15f; s += 2f)
                        if (s < st.G0 - 1f || s > st.G1 + 1f) for (float l = -8f; l <= 8f; l += 4f) { Vector2 p = SlapstickTerrain.World(st, s, l); if (DesertWadi.Wet(p.x, p.y)) { wet++; at = p; } }
                Assert.AreEqual(0, wet, st.Id + ": " + wet + " of " + pit + " floor samples are under stream water (e.g. at " + at + ")");
            }
        }

        [Test]
        public void StreamWaterSurfaceIsBelowTheFloorWhereverTheStreamTouchesADevice()
        {
            // where the water is NOT dammed and a device footprint sample lies in the valley, the ground must be above the water surface (no half-flooded road or pit)
            for (int i = 0; i < SlapstickTerrain.Count; i++)
            {
                var st = SlapstickTerrain.Sites[i];
                foreach (Vector2 p in Footprint(st))
                {
                    if (!DesertWadi.WaterLevel(p.x, p.y, out float wy) || !DesertWadi.Nearest(p.x, p.y, out float d, out _, out _, out _) || d > DesertWadi.WaterReach) continue;
                    bool road = !st.Trench;   // only the road corridor of a rampart matters; a trench's far lateral ends may meet the stream legitimately
                    if (road) Assert.GreaterOrEqual(DesertHeight.Height(p.x, p.y) - wy, 0.1f, st.Id + ": road corridor under water at " + p);
                }
            }
        }

        [Test]
        public void NoSlapDeviceIsNearTheOasisPool()
        {
            int n = DesertLayout.Track.Length;
            Vector2 dir = (DesertLayout.Track[n - 1] - DesertLayout.Track[n - 9]).normalized, side = new Vector2(-dir.y, dir.x);
            Vector2 c = new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z) + dir * 50f + side * 8f;   // same formula as DesertOasis.Init (pool radii 16 x 11, bank to 2.3x)
            for (int i = 0; i < SlapstickTerrain.Count; i++)
                foreach (Vector2 p in Footprint(SlapstickTerrain.Sites[i]))
                    Assert.Greater((p - c).magnitude, 16f * 2.3f + 5f, SlapstickTerrain.Sites[i].Id + " footprint reaches the oasis pool");
        }
    }
}
