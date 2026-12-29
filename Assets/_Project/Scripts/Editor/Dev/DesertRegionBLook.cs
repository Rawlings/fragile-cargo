using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane REGION-B stills: a driver-height road-eye frame per sub-zone plus aerials (run: LookShots.Run -lookdesert -lookregionb).</summary>
    internal static class DesertRegionBLook
    {
        public static void Run(string outDir)
        {
            DesertRegionB.Prepare();
            void Eye(string name, float arc, float back = 9f, float up = 2.5f, float pitch = 3f, float yawAdd = 0f)
            {
                Vector2 p = DesertRegionB.At(arc, out Vector2 d); float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                int i = 0; DesertLayout.NearestTrack(p, 40f, out _, out i);
                float y = DesertLayout.TrackElev[Mathf.Max(i, 0)] + up;
                Vector2 q = p - d * back;
                LookShots.Shoot(outDir, name, q.x, y, q.y, yaw + yawAdd, pitch);
            }

            float a10 = DesertRegionB.ArcOfControl(10, 0f), a11 = DesertRegionB.ArcOfControl(11, 0f), a12 = DesertRegionB.ArcOfControl(12, 0f), a13 = DesertRegionB.ArcOfControl(13, 0f), a14 = DesertRegionB.ArcOfControl(14, 0f);
            Eye("rb_01_gully_in", a10 - 60f); Eye("rb_02_gully_mid", a10 + 20f); Eye("rb_03_cenote", DesertRegionB.CenotArc - 20f, 9f, 2.5f, 3f, 25f);
            Eye("rb_04_camp_approach", a11 - 100f); Eye("rb_05_climb", a12 + 40f); Eye("rb_06_viaduct_far", DesertRegionB.ViaductArc - 70f);
            Eye("rb_07_viaduct_near", DesertRegionB.ViaductArc - 28f, 9f, 2.5f, -6f); Eye("rb_08_viaduct_under", DesertRegionB.ViaductArc + 8f, 9f, 2.5f, -12f);
            Eye("rb_09_cutting", a13 + 50f); Eye("rb_10_portal_far", DesertRegionB.PortalArc - 45f); Eye("rb_11_portal_exit", DesertRegionB.PortalArc + 30f, 9f, 2.5f, 3f);
            Eye("rb_12_after", a14 - 40f);
            Vector3 v = ViaductAerial();
            LookShots.Shoot(outDir, "rb_a1_viaduct_aerial", v.x - 70f, v.y + 55f, v.z - 70f, 45f, 25f);
            Vector2 mid = DesertRegionB.At((a10 + a14) * 0.5f, out Vector2 md);
            float my = DesertHeight.Height(mid.x, mid.y);
            LookShots.Shoot(outDir, "rb_a2_region_aerial", mid.x - 260f, my + 230f, mid.y + 260f, 135f, 28f);
            LookShots.Shoot(outDir, "rb_a3_region_aerial_b", mid.x + 330f, my + 140f, mid.y + 60f, 262f, 18f);
            Vector3 c = DesertRegionBBuild.CenotePos3;
            LookShots.Shoot(outDir, "rb_a4_cenote", c.x + 40f, c.y + 24f, c.z + 40f, 225f, 28f);
            Vector3 pt = DesertRegionBBuild.PortalPos;
            LookShots.Shoot(outDir, "rb_a5_portal_aerial", pt.x + 40f, pt.y + 35f, pt.z + 40f, 225f, 25f);
        }

        private static Vector3 ViaductAerial() => DesertRegionBBuild.ViaductPos;
    }
}
