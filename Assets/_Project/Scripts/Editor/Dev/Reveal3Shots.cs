using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane REVEAL3 stills: road-eye (driver height) frames through the slot canyon and the canyon vista, the repaired pan hill and salt flat, plus aerials.</summary>
    internal static class Reveal3Shots
    {
        public static void Run(string outDir, string pre = "r3_")
        {
            void Eye(string name, float arc, float h = 2.8f, float pitch = 2f, float yawOff = 0f)
            {
                var f = CanyonSetPieces.At(arc); float yaw = Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg + yawOff;
                LookShots.Shoot(outDir, name, f.P.x, DesertHeight.Height(f.P.x, f.P.y) + h, f.P.y, yaw, pitch);
            }
            void Air(string name, float arc, float lat, float high, float pitch, float yawBias = 0f)
            {
                var f = CanyonSetPieces.At(arc); Vector2 p = f.P + f.R * lat; Vector2 d = f.P - p;
                LookShots.Shoot(outDir, name, p.x, DesertHeight.Height(p.x, p.y) + high, p.y, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + yawBias, pitch);
            }
            if (pre == "r4_")
            {
                float pa = DesertWadi.PondArc - 30f;
                foreach (float ph in new[] { 0f, 1.1f }) { Shader.SetGlobalFloat("_FcWindPhase", ph); Eye(pre + "wind_palms_t" + (ph > 0 ? "1" : "0"), pa, 2.4f, 4f, 75f); }
                Shader.SetGlobalFloat("_FcWindPhase", 0f);
            }
            float sa = DesertReveals.SlotA, sb = DesertReveals.SlotB, va = DesertReveals.VistaA;
            Eye(pre + "slot_1_approach", sa - 70f); Eye(pre + "slot_2_mouth", sa - 6f); Eye(pre + "slot_3_inside", (sa + sb) * 0.5f, 2.8f, 4f); Eye(pre + "slot_4_exit", sb - 10f);
            Eye(pre + "slot_5_look_up", (sa + sb) * 0.5f, 2.8f, 38f, 20f);
            Air(pre + "slot_a_aerial", (sa + sb) * 0.5f, 110f, 80f, 28f);
            Eye(pre + "vista_1_approach", DesertReveals.BermA); Eye(pre + "vista_2_berm", va - 35f); Eye(pre + "vista_2b_crest", va - 6f, 2.8f, 7f, -32f); Eye(pre + "vista_3_lip", va + 8f, 2.8f, 9f, -42f);
            Eye(pre + "vista_4_view", va + 45f, 2.8f, 11f, -70f); Eye(pre + "vista_5_road", va + 90f);
            Air(pre + "vista_a_aerial", va + 80f, 330f, 110f, 18f, 0f);
            Air(pre + "vista_b_aerial", va + 80f, -140f, 160f, 24f, 0f);
        }
    }
}
