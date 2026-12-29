using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane BIOMES: driver-eye frames through each zone boundary (approach, gate, exit) so before/after can be compared. Run: -executeMethod LookShots.Run -lookdesert -lookbiomes [-lookbuild].</summary>
    internal static class BiomeShots
    {
        public static void Run(string outDir)
        {
            void Eye(string name, float arc, float h = 2.8f, float pitch = 2f, float yawOff = 0f)
            {
                var f = CanyonSetPieces.At(arc); float yaw = Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg + yawOff;
                Vector2 p = f.P - f.D * 6f;
                LookShots.Shoot(outDir, name, p.x, DesertHeight.SurfaceHeight(p.x, p.y) + h, p.y, yaw, pitch);
            }
            void Air(string name, float arc, float lat, float high, float pitch, float back = 0f)
            {
                var f = CanyonSetPieces.At(arc); Vector2 p = f.P + f.R * lat - f.D * back; Vector2 d = f.P - p;
                LookShots.Shoot(outDir, name, p.x, DesertHeight.Height(p.x, p.y) + high, p.y, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, pitch);
            }
            foreach (var t in DesertBiomes.Transitions)
            {
                float e = t.Arc;
                Eye("bm_" + t.Name + "_1_far", e - 150f); Eye("bm_" + t.Name + "_2_near", e - 70f); Eye("bm_" + t.Name + "_3_gate", e - 22f);
                Eye("bm_" + t.Name + "_4_inside", e); Eye("bm_" + t.Name + "_5_exit", e + 50f);
                Air("bm_" + t.Name + "_a_aerial", e, 160f, 90f, 24f, 40f);
            }
        }
    }
}
