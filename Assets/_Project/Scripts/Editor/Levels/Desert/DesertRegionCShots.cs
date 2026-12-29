using System;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane REGION-C stills: road-eye (driver height) frames per sub-zone of the tail Control[19..30] plus aerials. Poses come from the track, no scene info needed.</summary>
    internal static class DesertRegionCShots
    {
        internal static float ArcOf(float control)
        {
            int a = Mathf.FloorToInt(control), b = Mathf.Min(a + 1, DesertLayout.Control.Length - 1);
            float sa = Arc(a), sb = Arc(b);
            return Mathf.Lerp(sa, sb, control - a);
        }

        private static float Arc(int c)
        {
            DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int i);
            return DesertLayout.TrackArc[Mathf.Max(i, 0)];
        }

        internal static Vector2 At(float arc, out Vector2 dir)
        {
            var t = DesertLayout.Track; int i = 1;
            while (i < t.Length - 1 && DesertLayout.TrackArc[i] < arc) i++;
            dir = (t[Mathf.Min(i + 3, t.Length - 1)] - t[Mathf.Max(i - 3, 0)]).normalized;
            return t[i];
        }

        public static void Run(string outDir, Action<string, string, float, float, float, float, float> shoot)
        {
            string only = null;
            foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith("regc=")) only = a.Substring(5);
            void Eye(string name, float control, float dArc, float h = 2.8f, float pitch = 2f, float yawOff = 0f)
            {
                if (only != null && !name.Contains(only)) return;
                Vector2 p = At(ArcOf(control) + dArc, out Vector2 d);
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + yawOff;
                shoot(outDir, name, p.x, DesertHeight.SurfaceHeight(p.x, p.y) + h, p.y, yaw, pitch);
            }
            void Air(string name, float control, float dArc, float h, float back, float pitch, float yawOff = 0f)
            {
                if (only != null && !name.Contains(only)) return;
                Vector2 p = At(ArcOf(control) + dArc, out Vector2 d);
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + yawOff;
                Vector2 b = p - new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)) * back;
                shoot(outDir, name, b.x, DesertHeight.SurfaceHeight(p.x, p.y) + h, b.y, yaw, pitch);
            }
            Eye("c1_exit_cut", 19.4f, 0f);
            Eye("c2_descent", 20.6f, 0f);
            Eye("c3_crater_gate", 21.7f, 0f);
            Eye("c4_avenue", 22.6f, 0f);
            Eye("c5_plaza", 23.2f, 0f);
            Eye("c6_colossus_side", 23.0f, 0f, 2.8f, 4f, 60f);
            Eye("c7_rim_climb", 24.7f, 0f);
            Eye("c8_cliff_road", 26.6f, 0f);
            Eye("c8b_cliff_look", 26.8f, 0f, 2.8f, 8f, 70f);
            Eye("c8c_cliff_down", 26.9f, 0f, 4f, 14f, 90f);
            Eye("c9_salt_entry", 27.4f, 0f);
            Eye("c10_salt_flat", 28.2f, 0f);
            Eye("c11_wreck", 28.0f, 0f, 2.8f, 2f, -40f);
            Eye("c12_gorge", 29.3f, 0f);
            Eye("c13_gorge_up", 29.8f, 0f);
            Eye("c14_oasis_final", 30f, -60f);
            if (only == null || "w".Contains(only) || only.StartsWith("w"))
            {
                Vector2 pc = DesertRegionC.PanCentre;
                shoot(outDir, "w1_pan_mirror", -1240f, 5.5f, -1225f, 8f, 3f);
                shoot(outDir, "w2_dust_wall", pc.x + 40f, 12f, pc.y - 60f, 200f, 5f);
                Vector2 fs = DesertRegionC.FacadeSpot(), e = DesertRegionC.EndDir();
                shoot(outDir, "w3_facade", fs.x - e.x * 70f, DesertRegionC.FacadeBenchY + 9f, fs.y - e.y * 70f, Mathf.Atan2(e.x, e.y) * Mathf.Rad2Deg, 7f);
                shoot(outDir, "w4_salt_towers", pc.x + 20f, 6f, pc.y + 50f, 150f, 4f);
            }
            Air("a1_city", 23f, 0f, 140f, 160f, 28f);
            Air("a2_pan", 27.8f, 0f, 150f, 150f, 26f);
            Air("a3_gorge", 29.4f, 0f, 90f, 120f, 24f);
            Air("a4_oasis", 29.9f, 0f, 70f, 130f, 20f);
        }
    }
}
