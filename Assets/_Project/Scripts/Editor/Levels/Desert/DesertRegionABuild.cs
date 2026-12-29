using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane REGION-A landmark placement (Blender meshes from Tools/blender/props_regiona.py): the arch over the road, a hoodoo field, a lone wreck and cinder rocks. Seeded, on the real terrain.</summary>
    public static class DesertRegionABuild
    {
        public static void Build(Transform root)
        {
            var rootGo = new GameObject("DesertRegionA"); rootGo.transform.SetParent(root, false);
            var rng = new System.Random(20261215);
            GameObject arch = OwnAssets.Load("Own_RegionA_Arch_01"), wreck = OwnAssets.Load("Own_RegionA_Wreck_01");
            var hoo = new[] { OwnAssets.Load("Own_RegionA_Hoodoo_01"), OwnAssets.Load("Own_RegionA_Hoodoo_02"), OwnAssets.Load("Own_RegionA_Hoodoo_03") };
            var cin = new[] { OwnAssets.Load("Own_RegionA_Cinder_01"), OwnAssets.Load("Own_RegionA_Cinder_02") };
            if (arch == null) { Debug.LogWarning("[DesertRegionA] meshes missing (run Tools/blender/props_regiona.py)"); return; }

            // the arch: spans the road, piers at +-12.5 m
            {
                var f = CanyonSetPieces.At(DesertRegionA.ArchS);
                Vector2 a = f.P + f.R * 12.5f, b = f.P - f.R * 12.5f;
                float y = Mathf.Min(DesertHeight.Height(a.x, a.y), DesertHeight.Height(b.x, b.y));
                y = Mathf.Min(y, Mathf.Min(DesertHeight.Height(f.P.x, f.P.y), Mathf.Min(DesertHeight.Height((f.P + f.R * 22f).x, (f.P + f.R * 22f).y), DesertHeight.Height((f.P - f.R * 22f).x, (f.P - f.R * 22f).y)))) - 1.6f + 0.3f;   // mesh ground line is 1.6 m above its foot (props_landmarks.py)
                var go = Place(arch, rootGo.transform, new Vector3(f.P.x, y, f.P.y), Quaternion.LookRotation(new Vector3(f.D.x, 0f, f.D.y)), 1f, true);
                go.name = "NaturalArch";
            }

            // lone wreck on the salt, off the road
            {
                var f = CanyonSetPieces.At(DesertRegionA.WreckS); Vector2 p = f.P + f.R * 34f;
                Place(wreck, rootGo.transform, new Vector3(p.x, GroundMin(p, 3f) - 0.3f, p.y), Quaternion.Euler(0f, 70f, 0f), 1.4f, true).name = "LoneWreck";
            }

            // hoodoo field
            int n = 0;
            for (float s = DesertRegionA.HoodooA; s < DesertRegionA.HoodooB; s += 6f)
                for (int side = -1; side <= 1; side += 2)
                {
                    if (rng.NextDouble() > 0.5) continue;
                    var f = CanyonSetPieces.At(s); float lat = (float)(24 + Mathf.Pow((float)rng.NextDouble(), 1.5f) * 80) * side;
                    Vector2 p = f.P + f.R * lat + f.D * ((float)rng.NextDouble() - 0.5f) * 6f;
                    float sc = 0.9f + (float)rng.NextDouble() * 1.3f;
                    Place(hoo[rng.Next(hoo.Length)], rootGo.transform, new Vector3(p.x, GroundMin(p, 2.6f * sc) - 1.05f * sc, p.y), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), sc, true).name = "Hoodoo";
                    n++;
                }

            // fins: 8 unique sculpted ridges (props_landmarks.py) replace the terrain slabs; alternate sides every 8.5 m, varied mesh/scale/lean/lateral offset
            int nf = 0;
            {
                var fins = new GameObject[8];
                for (int i = 0; i < fins.Length; i++) fins[i] = OwnAssets.Load("Own_RegionA_Fin_0" + (i + 1));
                if (fins[0] != null)
                {
                    int k = 0;
                    for (float s = DesertRegionA.FinA - 24f; s < DesertRegionA.FinB + 24f; s += 8.7f, k++)
                    {
                        int side = (k & 1) == 0 ? 1 : -1;
                        int mi = (k * 5 + (int)(rng.NextDouble() * 3)) % fins.Length;
                        var f = CanyonSetPieces.At(s + ((float)rng.NextDouble() - 0.5f) * 4f);
                        float edge = Mathf.Clamp01(Mathf.Min(s - (DesertRegionA.FinA - 24f), (DesertRegionA.FinB + 24f) - s) / 30f);   // fins shrink toward both ends of the corridor
                        float sy = (0.9f + (float)rng.NextDouble() * 0.3f) * (0.6f + 0.4f * edge), sx = 0.85f + (float)rng.NextDouble() * 0.3f, sz = (0.85f + (float)rng.NextDouble() * 0.2f) * (0.75f + 0.25f * edge);
                        float len = 46f * sz;                                     // fins are ~38-52 m long; keep the free tip >= 13 m from the road centre line
                        float lat = (13f + len * 0.5f + (float)rng.NextDouble() * 4f) * side;
                        Vector2 p = f.P + f.R * lat; Vector2 away = f.R * side;
                        float yaw = Mathf.Atan2(away.x, away.y) * Mathf.Rad2Deg + ((float)rng.NextDouble() - 0.5f) * 14f;
                        float gy = float.MaxValue;
                        for (int j = -3; j <= 3; j++) for (int q = -1; q <= 1; q++)
                        { Vector2 w = p + away * (j * len * 0.16f) + f.D * (q * 4f * sx); gy = Mathf.Min(gy, DesertHeight.Height(w.x, w.y)); }
                        var go = Place(fins[mi], rootGo.transform, new Vector3(p.x, gy - 2.2f * sy + 0.5f, p.y), Quaternion.Euler(0f, yaw, 0f), 1f, true);
                        go.transform.localScale = new Vector3(sx, sy, sz); go.name = "Fin";
                        nf++;
                    }
                }
            }

            // cinder rocks over the volcanic plain
            int c = 0;
            for (float s = DesertRegionA.VolcA - 30f; s < DesertRegionA.VolcB + 30f; s += 2.2f)
                for (int side = -1; side <= 1; side += 2)
                {
                    if (rng.NextDouble() > 0.7) continue;
                    var f = CanyonSetPieces.At(s); float lat = (16f + Mathf.Pow((float)rng.NextDouble(), 1.6f) * 140f) * side;
                    Vector2 p = f.P + f.R * lat;
                    float sc = 0.7f + (float)rng.NextDouble() * (rng.NextDouble() < 0.1 ? 2.2f : 1.1f);
                    int ci = rng.Next(cin.Length); float cyaw = (float)rng.NextDouble() * 360f;
                    if (DesertLayout.NearestTrack(p, 14f, out _, out _)) continue;   // FLOATFIX: a cinder rock 16 m off ONE leg of a hairpin sat on the road of another (s=8702)
                    Place(cin[ci], rootGo.transform, new Vector3(p.x, GroundMin(p, 0.8f * sc) - 0.12f * sc, p.y), Quaternion.Euler(0f, cyaw, 0f), sc, false);
                    c++;
                }

            Debug.Log("[DesertRegionA] arch + wreck + " + nf + " fins + " + n + " hoodoos + " + c + " cinder rocks");
        }

        private static GameObject Place(GameObject proto, Transform parent, Vector3 pos, Quaternion rot, float scale, bool collider)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(proto, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Collider k in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(k);
            OwnAssets.ApplyRoleMaterials(go);
            go.transform.SetPositionAndRotation(pos, rot); go.transform.localScale = Vector3.one * scale;
            if (collider) { var mf = go.GetComponentInChildren<MeshFilter>(); if (mf != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; }
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return go;
        }

        private static float GroundMin(Vector2 p, float r)
        {
            float y = DesertHeight.Height(p.x, p.y);
            y = Mathf.Min(y, DesertHeight.Height(p.x + r, p.y)); y = Mathf.Min(y, DesertHeight.Height(p.x - r, p.y));
            y = Mathf.Min(y, DesertHeight.Height(p.x, p.y + r)); return Mathf.Min(y, DesertHeight.Height(p.x, p.y - r));
        }
    }
}
