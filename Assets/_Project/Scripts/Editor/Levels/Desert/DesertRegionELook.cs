using System;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane DUNESEA stills (-lookregione): driver-height road-eye frames every ~60 m from the salt-flat exit to Flinger, plus aerials over the dune sea start. Same poses before/after (arcs, not world coordinates).</summary>
    internal static class DesertRegionELook
    {
        public static void Run(string outDir, Action<string, string, float, float, float, float, float> shoot)
        {
            float a0 = DesertLayout.BiomeEdge[1] - 70f, a1 = DesertLayout.BiomeEdge[2] - 330f;
            void Eye(string name, float arc, float h = 2.8f, float pitch = 2f, float yawOff = 0f)
            {
                var f = CanyonSetPieces.At(arc); float yaw = Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg + yawOff;
                Vector2 p = f.P - f.D * 6f;
                shoot(outDir, name, p.x, DesertHeight.SurfaceHeight(p.x, p.y) + h, p.y, yaw, pitch);
            }
            int n = 0;
            for (float a = a0; a <= a1; a += 60f, n++) Eye("ds_eye_" + n.ToString("00") + "_a" + Mathf.RoundToInt(a), a);
            void Air(string name, Vector2 from, float high, Vector2 at)
            {
                Vector2 d = at - from;
                shoot(outDir, name, from.x, DesertHeight.Height(from.x, from.y) + high, from.y, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 26f);
            }
            DesertRegionE.Prepare();
            Vector2 lk = DesertRegionE.LakeC, ic = DesertRegionE.IslandC, wd = DesertRegionE.Wind, sd = new Vector2(-wd.y, wd.x);
            Air("ds_zz_lake_aerial", lk - wd * 230f + sd * 60f, 70f, lk);
            Air("ds_zz_island_close", ic - wd * 70f - sd * 20f, 14f, ic);
            Air("ds_zz_grove", lk + wd * 20f - sd * 80f, 9f, lk + wd * (DesertRegionE.LakeRadius + 26f));
            Vector2 cm = DesertRegionE.CrestA + DesertRegionE.CrestD * 110f;
            Air("ds_zz_crest_south", cm - DesertRegionE.CrestN * 120f + DesertRegionE.CrestD * -60f, 40f, cm);
            Air("ds_zz_crest_north", cm + DesertRegionE.CrestN * 150f + DesertRegionE.CrestD * -90f, 45f, cm);
            Eye("ds_eye_crest_a8700", 8700f, 3.2f, 0f, 90f);
            Eye("ds_eye_descent_a8860", 8860f, 3.0f, 0f, -40f);
            var mid = CanyonSetPieces.At(0.5f * (a0 + a1)).P;
            Air("ds_zz_air_sw", mid + new Vector2(-330f, -250f), 110f, mid);
            Air("ds_zz_air_n", mid + new Vector2(-40f, 330f), 110f, mid);
            Air("ds_zz_air_e", mid + new Vector2(380f, -60f), 110f, mid);
            Air("ds_zz_air_w", mid + new Vector2(-380f, 40f), 120f, mid);
            Air("ds_zz_sea_wide_sw", mid + new Vector2(-620f, -420f), 230f, mid + new Vector2(-250f, 0f));   // DUNESEA2: the whole sea from the south-west
            Air("ds_zz_sea_wide_ne", mid + new Vector2(260f, 520f), 200f, mid + new Vector2(-250f, 40f));
            Eye("ds_eye_crest_a8620", 8620f, 3.2f, 0f, 70f);
            Eye("ds_eye_crest_a8700b", 8700f, 3.2f, 2f, -70f);
            Eye("ds_eye_descent_a8940", 8940f, 3.0f, 1f, 30f);
        }
    }
}
