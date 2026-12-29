using System;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane BADLANDS stills: driver-height road-eye frames along region D plus the dry-river jump and aerials. Poses come from the track.</summary>
    internal static class DesertRegionDShots
    {
        public static void Run(string outDir, Action<string, string, float, float, float, float, float> shoot)
        {
            DesertRegionD.Prepare();
            Transform kp = GameObject.Find("RiverKickerBerm") != null ? GameObject.Find("RiverKickerBerm").transform.parent : null;   // fast iteration: rebuild just the kicker in the opened scene
            if (kp != null)
            {
                UnityEngine.Object.DestroyImmediate(GameObject.Find("RiverKickerBerm"));
                var lipOld = GameObject.Find("Own_Desert_RiverKickerLip_01"); if (lipOld != null) UnityEngine.Object.DestroyImmediate(lipOld);
                DesertRegionDKicker.Build(kp);
            }
            var yd = GameObject.Find("Own_Desert_Yardang_01"); if (yd == null) yd = GameObject.Find("Own_Desert_Yardang_02");
            if (yd != null) { Vector3 yp = yd.transform.position; shoot(outDir, "sa_yardang_close", yp.x - 22f, yp.y + 7f, yp.z - 22f, 45f, 14f); }
            void Eye(string name, float arc, float h = 2.8f, float pitch = 2f, float yawOff = 0f)
            {
                Vector2 p = DesertRegionD.At(arc, out Vector2 d);
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + yawOff;
                shoot(outDir, name, p.x, DesertHeight.SurfaceHeight(p.x, p.y) + h, p.y, yaw, pitch);
            }
            void Air(string name, float arc, float h, float back, float pitch, float yawOff = 0f)
            {
                Vector2 p = DesertRegionD.At(arc, out Vector2 d);
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + yawOff;
                Vector2 b = p - new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)) * back;
                shoot(outDir, name, b.x, DesertHeight.SurfaceHeight(p.x, p.y) + h, b.y, yaw, pitch);
            }
            Air("d_kicker_aerial", DesertRegionD.JumpArc, 22f, 34f, 24f, 28f);
            Eye("d_kicker_low", DesertRegionD.JumpArc - 20f, 1.4f, 3f, 25f);
            SlapSites(outDir, shoot);
            float lo = DesertRegionD.ArcLo, j = DesertRegionD.JumpArc, hi = DesertRegionD.ArcHi;
            Eye("d1_enter", lo - 10f);
            Eye("d2_escarpment", lo + 40f, 2.8f, 4f, -55f);
            Eye("d3_dunes", lo + 60f, 2.8f, 3f, 60f);
            Eye("d4_approach", j - 70f);
            Eye("d5_dip", j - 26f, 2.8f, 4f);
            Eye("d6_kicker", j - 12f, 2.6f, 2f);
            Eye("d7_beyond", j + 40f);
            Eye("d8_bed_up", j - 3f, 3f, 5f, 95f);
            Eye("d9_exit", hi - 20f);
            Air("d_aerial_crossing", j, 38f, 60f, 22f, 35f);
            Air("d_aerial_wide", (lo + hi) * 0.5f, 120f, 150f, 24f, 0f);
            Air("d_aerial_dunes", (lo + hi) * 0.5f, 90f, 40f, 20f, 85f);
        }

        /// <summary>SLAPART: 3/4 aerials of the see-saw (empty rest pose, then tipped as if loaded) and the swinging log (rest, mid-swing) found by name in the open scene.</summary>
        private static void SlapSites(string outDir, Action<string, string, float, float, float, float, float> shoot)
        {
            GameObject ss = GameObject.Find("SeeSaw"), lg = GameObject.Find("SwingLogGate");
            void At(string n, Transform t, Vector3 local, float yaw, float pitch) { Vector3 w = t.TransformPoint(local); shoot(outDir, n, w.x, w.y, w.z, t.eulerAngles.y + yaw, pitch); }
            if (ss != null)
            {
                Transform t = ss.transform;
                At("sa_seesaw_empty_34", t, new Vector3(-17f, 11f, -17f), 45f, 24f);
                At("sa_seesaw_driver", t, new Vector3(0f, 3.2f, -30f), 0f, 6f);
                Transform plank = t.Find("SeeSawPivot/Plank"); Quaternion q0 = plank.rotation;
                plank.rotation = q0 * Quaternion.Euler(20f, 0f, 0f);   // from the rest tilt (-10) to +10: tipped by a rig
                At("sa_seesaw_loaded_34", t, new Vector3(-17f, 11f, -17f), 45f, 24f);
                plank.rotation = q0;
            }
            if (lg != null)
            {
                Transform t = lg.transform;
                At("sa_log_rest_34", t, new Vector3(-16f, 8f, -18f), 38f, 18f);
                At("sa_log_driver", t, new Vector3(0f, 3.3f, -24f), 0f, 4f);
                Transform sp = t.Find("SwingLog/SwingPivot"); Quaternion q0 = sp.rotation;
                sp.rotation = q0 * Quaternion.Euler(-32f, 0f, 0f);
                At("sa_log_midswing_34", t, new Vector3(-16f, 8f, -18f), 38f, 18f);
                sp.rotation = q0;
            }
        }
    }
}
