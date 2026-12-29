using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane REGION-B (Control 10..14, 2026-12-15): the landmarks of the badlands and railway country, placed on <see cref="DesertHeight"/> (the terrain features come from
    /// <see cref="DesertRegionB"/>): a steel truss rail viaduct over the road in its gorge with rails running out along both embankments, a derelict locomotive on the line,
    /// a rail tower, the rock-cut tunnel portal the road drives through, a petrified forest, hoodoos and the sinkhole pool. Models: Tools/blender/props_regionb.py.
    /// </summary>
    public static class DesertRegionBBuild
    {
        private const int Seed = 20261215;
        public static Vector3 ViaductPos, PortalPos, CenotePos3;

        public static void Build(Transform root)
        {
            DesertRegionB.Prepare();
            var rng = new System.Random(Seed);
            var rootGo = new GameObject("DesertRegionB"); rootGo.transform.SetParent(root, false);
            Transform T(string n) { var g = new GameObject(n); g.transform.SetParent(rootGo.transform, false); return g.transform; }
            Transform rail = T("Rail"), logs = T("PetrifiedForest"), hoo = T("Hoodoos"), land = T("Landmarks");
            float F() => (float)rng.NextDouble();

            // ---- viaduct: perpendicular to the road at ViaductArc, deck level = road + DeckLift ----
            Vector2 vp = DesertRegionB.At(DesertRegionB.ViaductArc, out Vector2 vdir);
            Vector2 vn = new Vector2(vdir.y, -vdir.x);                       // right of travel
            float roadY = DesertLayout.TerrainElev[Nearest(vp)];
            float deckY = roadY + DesertRegionB.DeckLift;
            float yawAlong = Mathf.Atan2(vdir.x, vdir.y) * Mathf.Rad2Deg;
            GameObject truss = DesertPlace.Spawn("Own_Desert_TrussSpan_01", rail);
            if (truss != null)
            {
                truss.transform.SetPositionAndRotation(new Vector3(vp.x, deckY - 7.2f, vp.y), Quaternion.Euler(0f, yawAlong + 90f, 0f));
                foreach (MeshFilter mf in truss.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                Static(truss);
            }

            ViaductPos = new Vector3(vp.x, deckY, vp.y);
            // rails running out along both embankments (and a derelict loco + wagons on the right arm)
            for (int side = -1; side <= 1; side += 2)
            {
                for (float L = 36f; L < 255f; L += 11.8f)
                {
                    Vector2 p0 = vp + vn * side * L, p1 = vp + vn * side * (L + 11.8f);
                    float y0 = DesertTerrain.Surface(p0.x, p0.y), y1 = DesertTerrain.Surface(p1.x, p1.y);   // BUILD2: baked-terrain height so the embankment rails do not float over steep deltas
                    var go = DesertPlace.Spawn("Own_Desert_RailBay_01", rail);
                    if (go == null) continue;
                    Vector2 mid = (p0 + p1) * 0.5f; float ym = (y0 + y1) * 0.5f;
                    float pitch = -Mathf.Atan2(y1 - y0, 11.8f) * Mathf.Rad2Deg;
                    go.transform.SetPositionAndRotation(new Vector3(mid.x, ym - 0.12f, mid.y), Quaternion.Euler(pitch * side, yawAlong + 90f + (side > 0 ? 0f : 180f) + 0f, 0f));
                    Static(go);
                }
            }

            Vector2 lp = vp + vn * 118f;
            var loco = DesertPlace.Spawn("Own_Desert_Locomotive_01", land);
            if (loco != null)
            {
                float ly = DesertHeight.Height(lp.x, lp.y);
                loco.transform.SetPositionAndRotation(new Vector3(lp.x, ly + 0.55f, lp.y), Quaternion.Euler(0f, yawAlong + 90f + 8f, 0f)); loco.transform.localScale = Vector3.one * 1.15f;
                Static(loco);
                var wg = DesertPlace.Spawn("Own_Desert_WagonOpen_01", land);
                Vector2 wp = vp + vn * 131f;
                if (wg != null) { wg.transform.SetPositionAndRotation(new Vector3(wp.x, DesertHeight.Height(wp.x, wp.y) + 0.55f, wp.y), Quaternion.Euler(0f, yawAlong + 90f + 3f, 0f)); Static(wg); }
            }

            Vector2 tw = vp + vn * -62f + vdir * 36f;
            DesertPlace.Put("Own_Desert_RailTower_01", land, tw.x, tw.y, Random(rng, 0f, 360f), 1.35f, 3f, 0.3f, true);

            // (the rail tunnel portal facade was removed 2026-12-16: tunnels are banned; the archgate transition owns this spot)

            // ---- petrified forest on the open right side of the gully, hoodoos along the whole stretch ----
            float aLo = DesertRegionB.ArcLo + 100f, aHi = DesertLayout.TrackArc[Nearest(new Vector2(DesertLayout.Control[14].x, DesertLayout.Control[14].z))] - 60f;
            var placed = new List<Vector3>();
            bool Free(Vector2 q, float r) { foreach (Vector3 o in placed) if ((o.x - q.x) * (o.x - q.x) + (o.z - q.y) * (o.z - q.y) < (o.y + r) * (o.y + r)) return false; return true; }
            bool Allowed(Vector2 q, float arc)
            {
                if (Vector2.Distance(q, new Vector2(DesertLayout.Control[11].x, DesertLayout.Control[11].z)) < 80f) return false;   // Railway Halt camp
                float a12 = DesertRegionB.ArcOfControl(12, 0f);
                if (arc > a12 - 95f && arc < a12 + 30f) return false;                                                           // BigJump site
                return true;
            }

            float aCen = DesertRegionB.CenotArc;
            int nLogs = 0;
            for (int tries = 0; tries < 900 && nLogs < 34; tries++)
            {
                float arc = aCen + Random(rng, -110f, 150f); Vector2 tp = DesertRegionB.At(arc, out Vector2 d); Vector2 n = new Vector2(d.y, -d.x);
                Vector2 q = tp + n * Random(rng, 24f, 130f) + d * Random(rng, -12f, 12f);
                if (!Allowed(q, arc) || !Free(q, 6f)) continue;
                if (Vector2.Distance(q, DesertRegionB.CenotePos) < DesertRegionB.CenoteR * 1.6f) continue;
                if (Slope(q) > 0.35f) continue;
                string nm = rng.NextDouble() < 0.55 ? "Own_Desert_PetrifiedLog_01" : "Own_Desert_PetrifiedLog_02";
                var g = DesertPlace.Put(nm, logs, q.x, q.y, Random(rng, 0f, 360f), Random(rng, 1.3f, 2.3f), 3.6f, 0.25f, true);
                if (g != null) { placed.Add(new Vector3(q.x, 5f, q.y)); nLogs++; }
            }

            int nH = 0;
            for (int tries = 0; tries < 1800 && nH < 70; tries++)
            {
                float arc = Random(rng, aLo, aHi); Vector2 tp = DesertRegionB.At(arc, out Vector2 d); Vector2 n = new Vector2(d.y, -d.x);
                float lat = Random(rng, 17f, 150f) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                Vector2 q = tp + n * lat;
                if (!Allowed(q, arc) || !Free(q, 5f) || Slope(q) > 0.55f) continue;
                if (Vector2.Distance(q, DesertRegionB.CenotePos) < DesertRegionB.CenoteR * 1.8f) continue;
                int v = rng.Next(3) + 1;
                float sc = Random(rng, 0.8f, 1.9f);
                var g = DesertPlace.Put("Own_Desert_Hoodoo_0" + v, hoo, q.x, q.y, Random(rng, 0f, 360f), sc, 2.8f, 1.05f, Mathf.Abs(lat) < 70f);
                if (g != null) { placed.Add(new Vector3(q.x, 3.5f * sc, q.y)); nH++; }
            }

            // ---- butte crowns: sculpted caprock + talus skirt (props_landmarks.py) sat on the terrain mesas so their tops stop reading as stacked terraces ----
            int nB = 0;
            for (int i = 0; i < DesertRegionB.Buttes.Length; i++)
            {
                DesertRegionB.Butte b = DesertRegionB.Buttes[i];
                int v = (Mathf.Abs(b.Seed) % 3) + 1; float baseR = v == 1 ? 28f : v == 2 ? 34f : 24f;
                float sc = Mathf.Clamp(b.R * 0.48f / baseR, 0.8f, 2.4f);
                float top = DesertHeight.Height(b.X, b.Z);
                bool near = DesertLayout.NearestTrack(new Vector2(b.X, b.Z), b.R * 1.6f + 60f, out _, out _);
                var g = DesertPlace.Spawn("Own_Desert_ButteCap_0" + v, land);
                if (g == null) break;
                g.transform.SetPositionAndRotation(new Vector3(b.X, top - 3.0f * sc + 0.6f * sc, b.Z), Quaternion.Euler(0f, b.Seed * 37f % 360f, 0f)); g.transform.localScale = new Vector3(sc, sc * 0.85f, sc);
                if (near) foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                Static(g); nB++;
            }

            // ---- sinkhole pool ----
            Vector2 c = DesertRegionB.CenotePos;
            float wy = DesertHeight.Height(c.x, c.y) + 3.6f;
            CenotePos3 = new Vector3(c.x, wy, c.y);
            var disc = new GameObject("CenotePool"); disc.transform.SetParent(land, false); disc.transform.position = new Vector3(c.x, wy, c.y);
            var mf2 = disc.AddComponent<MeshFilter>(); mf2.sharedMesh = Disc(17.5f, 28);
            var mr = disc.AddComponent<MeshRenderer>(); mr.sharedMaterial = CenoteMat(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Debug.Log("[DesertRegionB] viaduct " + ViaductPos + " portal " + PortalPos + " cenote " + CenotePos3 + " logs " + nLogs + " hoodoos " + nH + " buttes " + DesertRegionB.Buttes.Length);
        }

        private static float Random(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();
        private static int Nearest(Vector2 p) { DesertLayout.NearestTrack(p, 80f, out _, out int i); return Mathf.Max(i, 0); }
        private static float Slope(Vector2 q)
        {
            const float e = 2.5f; float h0 = DesertHeight.Height(q.x, q.y);
            return Mathf.Max(Mathf.Abs(DesertHeight.Height(q.x + e, q.y) - h0), Mathf.Abs(DesertHeight.Height(q.x, q.y + e) - h0)) / e;
        }

        private static void Static(GameObject go)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
        }

        private static Mesh Disc(float r, int seg)
        {
            var m = new Mesh { name = "CenoteDisc" }; var v = new List<Vector3> { Vector3.zero }; var tri = new List<int>();
            for (int i = 0; i < seg; i++) { float a = i * Mathf.PI * 2f / seg; v.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); }
            for (int i = 0; i < seg; i++) { tri.Add(0); tri.Add(1 + (i + 1) % seg); tri.Add(1 + i); }
            m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Material CenoteMat()
        {
            const string path = OwnAssets.Root + "/Materials/CenotePool.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CenotePool" }; AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.03f, 0.36f, 0.40f)); m.SetFloat("_Smoothness", 0.95f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
