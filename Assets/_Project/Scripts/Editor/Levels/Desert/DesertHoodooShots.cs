using System;
using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane HOODOO stills (-lookhoodoo): the DuneSea rock island, salt-flat hoodoo clusters, the mirror-lake block, the oasis facade / tower / spire. Poses are found by model name (sorted by x then z), so the same poses are shot before and after as long as placement is unchanged.</summary>
    internal static class DesertHoodooShots
    {
        private static List<Transform> Find(string prefix)
        {
            var l = new List<Transform>();
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name.StartsWith(prefix) && t.GetComponentInChildren<Renderer>() != null && (t.parent == null || !t.parent.name.StartsWith(prefix))) l.Add(t);
            l.Sort((a, b) => a.position.x != b.position.x ? a.position.x.CompareTo(b.position.x) : a.position.z.CompareTo(b.position.z));
            return l;
        }

        public static void Run(string outDir, Action<string, string, float, float, float, float, float> shoot)
        {
            void Look(string name, Vector3 cam, Vector3 at)
            {
                Vector3 d = at - cam; float h = new Vector2(d.x, d.z).magnitude;
                shoot(outDir, name, cam.x, cam.y, cam.z, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(-d.y, h) * Mathf.Rad2Deg);
            }
            Vector3 Around(Vector3 c, float yawDeg, float dist, float up) { float r = yawDeg * Mathf.Deg2Rad; return new Vector3(c.x + Mathf.Sin(r) * dist, DesertHeight.Height(c.x + Mathf.Sin(r) * dist, c.z + Mathf.Cos(r) * dist) + up, c.z + Mathf.Cos(r) * dist); }

            DesertRegionE.Prepare();
            Vector2 ic = DesertRegionE.IslandC, wd = DesertRegionE.Wind, sd = new Vector2(-wd.y, wd.x);
            Vector3 iw = new Vector3(ic.x, DesertHeight.Height(ic.x, ic.y) + 6f, ic.y);
            Look("h01_island_close", new Vector3(ic.x - wd.x * 70f - sd.x * 20f, DesertHeight.Height(ic.x - wd.x * 70f - sd.x * 20f, ic.y - wd.y * 70f - sd.y * 20f) + 14f, ic.y - wd.y * 70f - sd.y * 20f), iw);
            Look("h02_island_east", Around(iw, 90f, 62f, 8f), iw);
            Look("h03_island_low", Around(iw, 210f, 50f, 2.6f), iw);

            List<Transform> salt = Find("Own_RegionC_SaltTower");
            if (salt.Count > 0)
            {
                int best = 0, bn = -1;
                for (int i = 0; i < salt.Count; i++) { int n = 0; foreach (Transform o in salt) if (Vector3.Distance(o.position, salt[i].position) < 32f) n++; if (n > bn) { bn = n; best = i; } }
                Vector3 c = salt[best].position + Vector3.up * 4f;
                Look("h04_salt_cluster", Around(c, 20f, 38f, 6f), c);
                Look("h05_salt_cluster_b", Around(c, 130f, 52f, 3f), c);
                Look("h06_salt_near", Around(salt[Mathf.Min(salt.Count - 1, 3)].position + Vector3.up * 3f, 60f, 18f, 3.2f), salt[Mathf.Min(salt.Count - 1, 3)].position + Vector3.up * 4f);
            }
            // mirror lake: the whole pan view + any block standing on / beside a mirror sheet
            Vector3 Floor(Vector2 c, float dist, float up)   // a camera spot on the pan floor (the pan is a bowl: rim spots are inside terrain)
            {
                for (int k = 0; k < 12; k++) { float a = (k * 30f + 45f) * Mathf.Deg2Rad; float x = c.x + Mathf.Sin(a) * dist, z = c.y + Mathf.Cos(a) * dist; float g = DesertHeight.Height(x, z); if (g < 3.6f) return new Vector3(x, g + up, z); }
                return new Vector3(c.x + dist, DesertHeight.Height(c.x + dist, c.y) + up, c.y);
            }
            Look("h07_pan_lake", Floor(new Vector2(-1225f, -1120f), 75f, 4.5f), new Vector3(-1225f, 2.2f, -1120f));
            Look("h08_pan_lake2", Floor(new Vector2(-1120f, -1005f), 60f, 3.5f), new Vector3(-1120f, 2.2f, -1005f));
            foreach (string pre in new[] { "Own_Desert_Obelisk", "Own_Desert_Wagon", "Own_RegionC_SaltTower" })
            {
                foreach (Transform t in Find(pre))
                    foreach (Vector4 r in DesertRegionC.MirrorRects)
                        if (Mathf.Abs(t.position.x - r.x) < r.z + 12f && Mathf.Abs(t.position.z - r.y) < r.w + 12f)
                        { Look("h09_mirror_block_" + pre.Substring(4, 6), Around(t.position, 40f, 26f, 5f), t.position + Vector3.up * 1.5f); goto nextPre; }
                nextPre:;
            }
            Vector2 fs = DesertRegionC.FacadeSpot(), e = DesertRegionC.EndDir(), sdr = new Vector2(e.y, -e.x);
            Vector3 fc = new Vector3(fs.x, DesertRegionC.FacadeBenchY + 8f, fs.y);
            shoot(outDir, "h10_facade", fs.x - e.x * 70f, DesertRegionC.FacadeBenchY + 9f, fs.y - e.y * 70f, Mathf.Atan2(e.x, e.y) * Mathf.Rad2Deg, 7f);
            Look("h11_facade_flank", new Vector3(fs.x - e.x * 55f + sdr.x * 62f, DesertRegionC.FacadeBenchY + 12f, fs.y - e.y * 55f + sdr.y * 62f), fc);
            Look("h12_facade_low", new Vector3(fs.x - e.x * 50f - sdr.x * 30f, DesertRegionC.FacadeBenchY + 2.6f, fs.y - e.y * 50f - sdr.y * 30f), fc);
            List<Transform> tw = Find("Own_RegionC_Tower");
            if (tw.Count > 0) Look("h13_tower", Around(tw[0].position, 200f, 85f, 9f), tw[0].position + Vector3.up * 14f);
            List<Transform> sp = Find("Own_RegionC_Spire");
            if (sp.Count > 0) { Look("h14_spire", Around(sp[0].position, 20f, 46f, 6f), sp[0].position + Vector3.up * 8f); if (sp.Count > 4) Look("h15_spire_b", Around(sp[4].position, 150f, 52f, 6f), sp[4].position + Vector3.up * 8f); }
        }
    }
}
