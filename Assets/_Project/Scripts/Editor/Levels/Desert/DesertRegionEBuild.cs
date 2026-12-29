using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane DUNESEA: dressing for the Singing Dunes (<see cref="DesertRegionE"/>): the hero wind-eroded rock island on the dry-lake pan's windward shore (Tools/blender/props_dunesea.py),
    /// the lone dead-tree grove on mounds at the lake's lee shore, bones and yardangs on the pan, talus boulders, and boulders on the shoulders of the entry wall's cleft. Generic scatter is
    /// cleared from the pan so the grove reads as lone. Models: Own_DuneSea_* + Own_Desert_*.
    /// </summary>
    public static class DesertRegionEBuild
    {
        private static float Slope(float x, float z)
        {
            float h = DesertHeight.Height(x, z);
            return Mathf.Max(Mathf.Max(Mathf.Abs(DesertHeight.Height(x + 2f, z) - h), Mathf.Abs(DesertHeight.Height(x - 2f, z) - h)), Mathf.Max(Mathf.Abs(DesertHeight.Height(x, z + 2f) - h), Mathf.Abs(DesertHeight.Height(x, z - 2f) - h))) / 2f;
        }

        public static void Build(Transform root)
        {
            if (!DesertRegionE.Enabled) return;
            DesertRegionE.Prepare();
            var rng = new System.Random(20261217);
            float F() => (float)rng.NextDouble();
            float R(float a, float b) => a + (b - a) * F();
            var rootGo = new GameObject("DesertRegionE"); rootGo.transform.SetParent(root, false);
            Transform T(string n) { var g = new GameObject(n); g.transform.SetParent(rootGo.transform, false); return g.transform; }
            Transform island = T("RockIsland"), grove = T("DeadGrove"), pan = T("PanDebris"), gate = T("EntryWall");
            Vector2 lake = DesertRegionE.LakeC, ic = DesertRegionE.IslandC;
            int cleared = ClearScatter(root, lake, DesertRegionE.PanRadius + 40f, ic, 34f);

            // hero: the rock island (collider: it is a solid landmark; the pan floor around it is open, the bus can drive round)
            var hero = DesertPlace.Put("Own_DuneSea_RockIsland_01", island, ic.x, ic.y, DesertRegionE.IslandYaw, 1.15f, 12f, 1.6f, true);
            if (hero == null) Debug.LogWarning("[DesertRegionE] hero model missing (run Tools/blender/props_dunesea.py)");
            // talus boulders and wind-cut yardangs round the island's feet
            var placed = new List<Vector3> { new Vector3(ic.x, 26f, ic.y) };
            bool Free(Vector2 q, float r) { foreach (Vector3 o in placed) if ((o.x - q.x) * (o.x - q.x) + (o.z - q.y) * (o.z - q.y) < (o.y + r) * (o.y + r)) return false; return true; }
            int n = 0;
            for (int t = 0; t < 400 && n < 10; t++)
            {
                float ang = F() * 6.2832f, rad = R(30f, 52f); Vector2 q = ic + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                if (!Free(q, 4f) || Slope(q.x, q.y) > 0.4f || DesertRegionE.DistToIsland(q.x, q.y) < 26f) continue;
                string nm = "Own_Desert_Boulder_0" + (1 + rng.Next(6)); float sc = R(1.4f, 3.0f);
                if (DesertPlace.Put(nm, island, q.x, q.y, R(0f, 360f), sc, 2.5f, 0.35f, true) != null) { placed.Add(new Vector3(q.x, 4f, q.y)); n++; }
            }
            n = 0;
            float yaw0 = Mathf.Atan2(DesertRegionE.Wind.x, DesertRegionE.Wind.y) * Mathf.Rad2Deg;
            for (int t = 0; t < 400 && n < 5; t++)
            {
                Vector2 q = ic + DesertRegionE.Wind * R(46f, 110f) + new Vector2(-DesertRegionE.Wind.y, DesertRegionE.Wind.x) * R(-60f, 60f);
                if (!Free(q, 14f) || Slope(q.x, q.y) > 0.3f || Vector2.Distance(q, lake) < DesertRegionE.LakeRadius * 0.9f) continue;
                var g = DesertPlace.Put("Own_Desert_Yardang_0" + (1 + rng.Next(3)), pan, q.x, q.y, yaw0 + R(-12f, 12f), R(1.1f, 1.9f), 3.2f, 0.5f, true);
                if (g != null) { placed.Add(new Vector3(q.x, 12f, q.y)); n++; }
            }

            // the lone grove on its mounds (the mounds are in the heightmap: DesertRegionE.Grove)
            string[] tree = { "Own_DuneSea_DeadTree_01", "Own_DuneSea_DeadTree_02", "Own_Desert_DeadTree_01" };
            int i3 = 0;
            foreach (var t in DesertRegionE.Grove)
            {
                string nm = tree[i3++ % tree.Length];
                DesertPlace.Put(nm, grove, t.X, t.Z, t.Yaw, t.Scale * (nm.StartsWith("Own_DuneSea") ? 1f : 1.6f), 0.9f, 0.15f, false, 0f);
            }

            // bones on the lake's clay and at the grove
            Vector2 side = new Vector2(-DesertRegionE.Wind.y, DesertRegionE.Wind.x);
            DesertPlace.Put("Own_Desert_Skull_01", pan, lake.x + side.x * 14f + DesertRegionE.Wind.x * 22f, lake.y + side.y * 14f + DesertRegionE.Wind.y * 22f, 70f, 2.2f, 0.6f, 0.05f, false);
            DesertPlace.Put("Own_Desert_Ribs_01", pan, lake.x - side.x * 20f + DesertRegionE.Wind.x * 40f, lake.y - side.y * 20f + DesertRegionE.Wind.y * 40f, 20f, 1.8f, 1.2f, 0.05f, false);
            DesertPlace.Put("Own_Desert_BonePile_01", pan, lake.x + side.x * 4f + DesertRegionE.Wind.x * 60f, lake.y + side.y * 4f + DesertRegionE.Wind.y * 60f, 130f, 2.0f, 1.0f, 0.05f, false);

            // entry wall: boulders on both shoulders of the cleft, none in the road corridor
            n = 0;
            for (int t = 0; t < 500 && n < 14; t++)
            {
                float s = R(-DesertRegionE.EntryHalf + 12f, DesertRegionE.EntryHalf - 12f), l = R(18f, 70f) * (F() < 0.5f ? -1f : 1f);
                Vector2 q = DesertRegionE.EntryP + DesertRegionE.EntryD * s + DesertRegionE.EntryR * l;
                if (!Free(q, 3f) || Slope(q.x, q.y) > 0.45f) continue;
                if (FragileCargo.Core.Level.DesertLayout.NearestTrack(q, 40f, out float roadDist, out _) && roadDist < 14f) continue;   // the cleft axis is not the route: keep every shoulder boulder out of the road corridor wherever the route bends (DesertCentreLineClearanceTests, s=8507)
                string nm = "Own_Desert_Boulder_0" + (1 + rng.Next(6)); float sc = R(1.3f, 3.0f);
                if (DesertPlace.Put(nm, gate, q.x, q.y, R(0f, 360f), sc, 2.5f, 0.35f, true) != null) { placed.Add(new Vector3(q.x, 4f, q.y)); n++; }
            }

            Debug.Log("[DesertRegionE] built: " + DesertRegionE.Megas.Length + " megadunes, " + DesertRegionE.Grove.Length + " grove trees, scatter cleared " + cleared + ", lake " + lake + ", island " + ic);
        }

        /// <summary>Removes generic scatter instances inside the pan (so the grove reads as lone) and on the island's footing. Returns how many were removed.</summary>
        private static int ClearScatter(Transform root, Vector2 lake, float lakeR, Vector2 island, float islandR)
        {
            Transform sc = root.Find("DesertScatter"); int n = 0;
            if (sc == null) return 0;
            for (int k = sc.childCount - 1; k >= 0; k--)
            {
                Transform kind = sc.GetChild(k);
                for (int c = kind.childCount - 1; c >= 0; c--)
                {
                    Vector3 p = kind.GetChild(c).position; var q = new Vector2(p.x, p.z);
                    if (Vector2.Distance(q, lake) < lakeR || Vector2.Distance(q, island) < islandR) { Object.DestroyImmediate(kind.GetChild(c).gameObject); n++; }
                }
            }

            return n;
        }
    }
}
