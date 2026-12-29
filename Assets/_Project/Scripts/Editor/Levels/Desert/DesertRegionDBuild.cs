using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane BADLANDS (2026-12-16): dressing for region D (<see cref="DesertRegionD"/>): wind-sculpted yardangs in the dune sea, hoodoos and talus boulders at the foot of the
    /// layered escarpment, cobble drifts / driftwood / bones along the dry riverbed and a warning pile at the jump. Models: Tools/blender/props_regiond.py (+ existing Own_Desert_*).
    /// </summary>
    public static class DesertRegionDBuild
    {
        public static Vector3 JumpPos3;

        private static float Slope(float x, float z)
        {
            float h = DesertHeight.Height(x, z);
            return Mathf.Max(Mathf.Max(Mathf.Abs(DesertHeight.Height(x + 2f, z) - h), Mathf.Abs(DesertHeight.Height(x - 2f, z) - h)), Mathf.Max(Mathf.Abs(DesertHeight.Height(x, z + 2f) - h), Mathf.Abs(DesertHeight.Height(x, z - 2f) - h))) / 2f;
        }

        public static void Build(Transform root)
        {
            if (!DesertRegionD.Enabled) return;
            DesertRegionD.Prepare();
            var rng = new System.Random(20261216);
            float F() => (float)rng.NextDouble();
            float R(float a, float b) => a + (b - a) * F();
            var rootGo = new GameObject("DesertRegionD"); rootGo.transform.SetParent(root, false);
            Transform T(string n) { var g = new GameObject(n); g.transform.SetParent(rootGo.transform, false); return g.transform; }
            Transform dunes = T("DuneSea"), foot = T("EscarpmentFoot"), bed = T("DryRiver");
            var placed = new List<Vector3>();
            bool Free(Vector2 q, float r) { foreach (Vector3 o in placed) if ((o.x - q.x) * (o.x - q.x) + (o.z - q.y) * (o.z - q.y) < (o.y + r) * (o.y + r)) return false; return true; }
            float lo = DesertRegionD.ArcLo, hi = DesertRegionD.ArcHi;

            // yardangs standing in the dune sea, long axis downwind
            float yaw0 = Mathf.Atan2(DesertRegionD.Wind.x, DesertRegionD.Wind.y) * Mathf.Rad2Deg;
            int n = 0;
            for (int t = 0; t < 600 && n < 16; t++)
            {
                float arc = R(lo - 20f, hi + 90f); Vector2 tp = DesertRegionD.At(arc, out Vector2 d); Vector2 right = new Vector2(d.y, -d.x);
                Vector2 q = tp + right * R(70f, 240f);
                if (!Free(q, 14f) || Slope(q.x, q.y) > 0.35f) continue;
                string nm = "Own_Desert_Yardang_0" + (1 + rng.Next(3));
                float sc = R(1.1f, 2.0f);
                var g = DesertPlace.Put(nm, dunes, q.x, q.y, yaw0 + R(-14f, 14f), sc, 3.2f, 0.5f, true);
                if (g != null) { placed.Add(new Vector3(q.x, 9f * sc, q.y)); n++; }
            }
            // hoodoos + boulders where the escarpment starts to rise
            n = 0;
            for (int t = 0; t < 900 && n < 40; t++)
            {
                float arc = R(lo - 20f, hi + 50f); Vector2 tp = DesertRegionD.At(arc, out Vector2 d); Vector2 left = new Vector2(-d.y, d.x);
                Vector2 q = tp + left * R(40f, 150f);
                if (!Free(q, 4f) || Slope(q.x, q.y) > 0.5f) continue;
                bool hoodoo = F() < 0.45f;
                string nm = hoodoo ? "Own_Desert_Hoodoo_0" + (1 + rng.Next(3)) : "Own_Desert_Boulder_0" + (1 + rng.Next(6));
                float sc = hoodoo ? R(0.9f, 1.9f) : R(1.4f, 3.2f);
                var g = DesertPlace.Put(nm, foot, q.x, q.y, R(0f, 360f), sc, 2.5f, 0.35f, true);
                if (g != null) { placed.Add(new Vector3(q.x, 4f, q.y)); n++; }
            }

            // dry river: cobble drifts and snags on the bed, bones at the trench
            Vector2 c = DesertRegionD.JumpC, rv = DesertRegionD.RiverDir, qa = DesertRegionD.RiverQ;
            n = 0;
            for (int t = 0; t < 900 && n < 48; t++)
            {
                float tt = R(-300f, 300f), qq = R(-9f, 9f);
                if (Mathf.Abs(tt) < 22f) continue;   // keep the crossing clean
                Vector2 q = c + rv * tt + qa * (qq + DesertRegionD.MeanderAmp * Mathf.Sin(tt / DesertRegionD.MeanderLen) * Mathf.SmoothStep(0f, 1f, Mathf.Abs(tt) / 60f));
                if (!Free(q, 3f) || Slope(q.x, q.y) > 0.4f) continue;
                int k = rng.Next(5);
                string nm = k < 2 ? "Own_Desert_RiverCobbles_0" + (1 + k) : k < 4 ? "Own_Desert_Driftwood_0" + (1 + k % 2 + 0) : "Own_Desert_Boulder_0" + (1 + rng.Next(6));
                float sc = k < 2 ? R(1f, 1.7f) : k < 4 ? R(0.9f, 1.5f) : R(0.8f, 1.5f);
                var g = DesertPlace.Put(nm, bed, q.x, q.y, R(0f, 360f), sc, 1.6f, 0.08f, k == 4);
                if (g != null) { placed.Add(new Vector3(q.x, 2.5f, q.y)); n++; }
            }
            Vector2 sk = c + qa * 18f + rv * 7f;
            DesertPlace.Put("Own_Desert_Skull_01", bed, sk.x, sk.y, 40f, 1.8f, 0.6f, 0.05f, false);
            Vector2 rb = c + qa * 24f - rv * 6f;
            DesertPlace.Put("Own_Desert_Ribs_01", bed, rb.x, rb.y, 100f, 1.6f, 1.2f, 0.05f, false);
            DesertRegionDKicker.Build(rootGo.transform);   // lane SLAPART: crisp berm + lip wall + broken plank lip (the heightmap smears it)
            JumpPos3 = new Vector3(c.x, DesertHeight.Height(c.x, c.y), c.y);
        }
    }
}
