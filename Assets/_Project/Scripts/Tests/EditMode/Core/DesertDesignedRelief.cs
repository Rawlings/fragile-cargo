using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Core.Tests
{
    /// <summary>
    /// Where the desert's slope caps do not apply because the relief is a designed landscape piece, each with its own tests or an owner decision
    /// (D-reveal5: the vista lip is a drop-off with no railing, recovered by ServerWatch; slot canyon; region B roadside walls and cuttings; region D escarpment and mesas;
    /// region A inselbergs and sand walls; region C red cut, crater, gorge and amphitheatre; biome transition occluders). Beside the plain dune, salt and wadi road the caps still hold.
    /// </summary>
    internal static class DesertDesignedRelief
    {
        public static bool Near(float x, float z)
        {
            var p = new Vector2(x, z);
            if (!DesertLayout.NearestTrack(p, 250f, out float dist, out int idx)) return true;   // beyond 250 m from the road: edge mountain ring and backdrop mesas, not play space
            if (idx < DesertLayout.SpiralCount + 25) return true;   // the start pyramid and its foot are PyramidLayout's (own mesh, tested there)
            float arc = DesertLayout.TrackArc[idx];
            DesertRegionB.Prepare(); DesertRegionD.Prepare();
            if (DesertRegionB.ArcHi > 0f && arc > DesertRegionB.ArcLo - 200f && arc < DesertRegionB.ArcHi + 90f) return true;
            if (arc > DesertRegionD.ArcLo - 90f && arc < DesertRegionD.ArcHi + 90f) return true;
            if (arc > DesertRegionC.ArcAt(19f) - 90f) return true;
            DesertRegionA.Local(x, z, idx, out float s, out _);
            if ((DesertRegionA.Active(s) || DesertRegionA.Active(s - 150f) || DesertRegionA.Active(s + 150f)) && dist < 300f) return true;
            if (DesertReveals.Active(s) && dist < 300f) return true;
            if (DesertReveals.VistaDepth(x, z) > 0.01f) return true;
            return Mathf.Abs(DesertBiomes.Ridge(x, z, dist)) > 0.01f;
        }
    }
}
