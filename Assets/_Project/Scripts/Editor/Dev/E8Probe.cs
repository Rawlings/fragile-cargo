using FragileCargo.Core.Level;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>ENGINE8 probe: what solid things stand on the avenue road line (colliders overlapping a box along the track), on the built desert scene. Dev only.</summary>
    internal static class E8Probe
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            Physics.SyncTransforms();
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.AvenueWheel);
            foreach (float hh in new[] { 0.6f, 1.5f, 2.6f })
            {
                string row = "h" + hh + ": ";
                for (float l = -9f; l <= 9f; l += 1f)
                {
                    Vector2 w0 = SlapstickTerrain.World(st, -40f, l); float g0 = Terrain.activeTerrain.SampleHeight(new Vector3(w0.x, 0, w0.y)) + Terrain.activeTerrain.transform.position.y;
                    bool hit = Physics.Raycast(new Vector3(w0.x, g0 + hh + 0.5f, w0.y), new Vector3(st.F.D.x, 0, st.F.D.y), out RaycastHit rh, 30f, ~0, QueryTriggerInteraction.Ignore);
                    row += l + ":" + (hit && !(rh.collider is TerrainCollider) ? rh.distance.ToString("F0") : "-") + " ";
                }
                Debug.Log("[E8] ray " + row);
            }
            Collider gate = null; foreach (var c in Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None)) if (c.name == "Own_Desert_Gate_01") gate = c;
            if (gate != null)
                for (float s = -30f; s <= -10f; s += 2.5f)
                {
                    string row = "gate hits s=" + s + ": ";
                    for (float l = -8f; l <= 8f; l += 2f)
                    {
                        Vector2 w1 = SlapstickTerrain.World(st, s, l); float g1 = Terrain.activeTerrain.SampleHeight(new Vector3(w1.x, 0, w1.y)) + Terrain.activeTerrain.transform.position.y;
                        bool ov = Physics.CheckBox(new Vector3(w1.x, g1 + 1.4f, w1.y), new Vector3(0.9f, 1.0f, 1.2f), Quaternion.LookRotation(new Vector3(st.F.D.x, 0, st.F.D.y)), ~0, QueryTriggerInteraction.Ignore);
                        row += l + (ov ? "#" : ".") + " ";
                    }
                    Debug.Log("[E8] " + row);
                }
            for (float s = -45f; s <= 110f; s += 5f)
            {
                Vector2 w = SlapstickTerrain.World(st, s, 0f); float gy = Terrain.activeTerrain.SampleHeight(new Vector3(w.x, 0, w.y)) + Terrain.activeTerrain.transform.position.y;
                var hits = Physics.OverlapBox(new Vector3(w.x, gy + 1.6f, w.y), new Vector3(2.2f, 1.2f, 2.5f), Quaternion.LookRotation(new Vector3(st.F.D.x, 0, st.F.D.y)), ~0, QueryTriggerInteraction.Ignore);
                string o = ""; foreach (var h in hits) if (!(h is TerrainCollider)) o += h.name + " bounds c=" + h.bounds.center + " ext=" + h.bounds.extents + " conv=" + ((h as MeshCollider) != null ? ((MeshCollider)h).convex.ToString() : "-") + " tris=" + ((h as MeshCollider) != null && ((MeshCollider)h).sharedMesh != null ? ((MeshCollider)h).sharedMesh.triangles.Length / 3 : 0) + " " + h.name + "(" + (h.transform.parent != null ? h.transform.parent.name : "-") + ") ";
                if (o != "") Debug.Log("[E8] s=" + s + " at " + w + " y=" + gy + " : " + o);
            }
        }
    }
}
namespace FragileCargo.EditorTools
{
    /// <summary>ENGINE8 step 4: bisect the canyon_wall_slot streaks (hide sun shafts / flat wall material / _BumpScale 0 / hide wall meshes one by one).</summary>
    internal static class E8WallBisect
    {
        public static void Run()
        {
            string[] args = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(args, "-lookout"); string dir = k >= 0 ? args[k + 1] : "Logs/e8b";
            System.IO.Directory.CreateDirectory(dir);
            if (System.Array.IndexOf(args, "-e8build") >= 0) { GameSceneBuilder.RunDesert(); LookShots.Shoot(dir, "w_road", 0f, 0f, 0f, 0f, 0f); }
            else EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            CanyonSetPieces.Frame g = CanyonSetPieces.At(CanyonSetPieces.SqueezeArc - 40f);
            float yaw = Mathf.Atan2(g.D.x, g.D.y) * Mathf.Rad2Deg; float y = DesertPlace.Ground(g.P.x, g.P.y) + 3.2f;
            void Snap(string n) => LookShots.Shoot(dir, n, g.P.x, y, g.P.y, yaw, 0f);
            Snap("b0_base");
            { CanyonSetPieces.Frame r2 = CanyonSetPieces.At(Mathf.Min(CanyonSetPieces.SqueezeArc + 25f, 1e9f)); LookShots.Shoot(dir, "b0_slot_in", r2.P.x, DesertPlace.Ground(r2.P.x, r2.P.y) + 3.2f, r2.P.y, Mathf.Atan2(r2.D.x, r2.D.y) * Mathf.Rad2Deg, 0f); }
            if (System.Array.IndexOf(args, "-e8build") >= 0) { Debug.Log("[E8B] build+shots done"); return; }
            var all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var names = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var r in all) { if (Vector3.Distance(r.bounds.center, new Vector3(g.P.x, y, g.P.y)) > 90f) continue; string n = r.name; names[n] = names.TryGetValue(n, out int c) ? c + 1 : 1; }
            string lst = ""; foreach (var kv in names) lst += kv.Key + "x" + kv.Value + " "; Debug.Log("[E8B] renderers within 90 m: " + lst);
            // a) sun shafts
            foreach (var r in all) if (r != null && (r.name.ToLower().Contains("shaft") || r.name.ToLower().Contains("ray"))) r.enabled = false;
            Snap("b1_noshafts");
            // b) _BumpScale 0 + flat colour on every canyon wall material
            foreach (var r in all)
            {
                if (r == null || !r.name.Contains("CanyonWall")) continue;
                foreach (var m in r.sharedMaterials) if (m != null && m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0f);
            }
            Snap("b2_bump0");
            foreach (var r in all)
            {
                if (r == null || !r.name.Contains("CanyonWall")) continue;
                var mats = new Material[r.sharedMaterials.Length]; var flat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.6f, 0.4f, 0.3f) };
                for (int i = 0; i < mats.Length; i++) mats[i] = flat; r.sharedMaterials = mats;
            }
            Snap("b3_flatunlit");
            // c) hide each wall mesh in turn (re-enable after), shoot
            int idx = 0;
            foreach (var r in all)
            {
                if (r == null || !r.name.Contains("CanyonWall") || Vector3.Distance(r.bounds.center, new Vector3(g.P.x, y, g.P.y)) > 120f) continue;
                r.enabled = false; Snap("b4_hide" + idx + "_" + r.name + "_" + (int)r.bounds.center.x + "_" + (int)r.bounds.center.z); r.enabled = true; idx++;
            }
            Debug.Log("[E8B] done " + idx);
        }
    }
}
namespace FragileCargo.EditorTools
{
    internal static class E8WallUv
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (!mf.name.StartsWith("Own_CanyonWall") || mf.sharedMesh == null) continue;
                Mesh m = mf.sharedMesh; var uv = m.uv; var v = m.vertices; var tr = m.triangles; int bad = 0; float worst = 0f; Vector3 at = Vector3.zero;
                for (int i = 0; i < tr.Length; i += 3)
                {
                    float a = (uv[tr[i]] - uv[tr[i + 1]]).magnitude, b = (uv[tr[i + 1]] - uv[tr[i + 2]]).magnitude, c = (uv[tr[i]] - uv[tr[i + 2]]).magnitude; float mx = Mathf.Max(a, Mathf.Max(b, c));
                    // metres per uv unit: the real span of the triangle in world / uv span
                    float w = Mathf.Max((v[tr[i]] - v[tr[i + 1]]).magnitude, Mathf.Max((v[tr[i + 1]] - v[tr[i + 2]]).magnitude, (v[tr[i]] - v[tr[i + 2]]).magnitude));
                    float ratio = mx / Mathf.Max(w, 0.01f);
                    if (ratio > 1.0f && mx > 1f) { bad++; if (ratio > worst) { worst = ratio; at = mf.transform.TransformPoint(v[tr[i]]); } }
                }
                {   // open boundary edges after welding vertices by position (cracks), vertical ones near the slot camera
                    var cnt = new System.Collections.Generic.Dictionary<(Vector3Int, Vector3Int), int>(); Vector3Int Q(Vector3 p) => Vector3Int.RoundToInt(p * 100f);
                    void E(Vector3 a, Vector3 b) { var qa = Q(a); var qb = Q(b); var key = qa.x < qb.x || (qa.x == qb.x && (qa.y < qb.y || (qa.y == qb.y && qa.z <= qb.z))) ? (qa, qb) : (qb, qa); cnt[key] = cnt.TryGetValue(key, out int c0) ? c0 + 1 : 1; }
                    for (int i = 0; i < tr.Length; i += 3) { E(v[tr[i]], v[tr[i + 1]]); E(v[tr[i + 1]], v[tr[i + 2]]); E(v[tr[i + 2]], v[tr[i]]); }
                    int open = 0, vert = 0; string ex = "";
                    foreach (var kv in cnt) if (kv.Value == 1)
                    {
                        open++; Vector3 a = (Vector3)kv.Key.Item1 / 100f, b = (Vector3)kv.Key.Item2 / 100f; float len = (a - b).magnitude;
                        if (len > 1.5f && Mathf.Abs(a.y - b.y) > 0.8f * len) { vert++; if (vert <= 6) ex += mf.transform.TransformPoint(a) + "->" + mf.transform.TransformPoint(b) + " "; }
                    }
                    Debug.Log("[E8UV] " + mf.name + " openEdges=" + open + " longVertical=" + vert + " e.g. " + ex);
                }
                var mats = ""; foreach (var mm in mf.GetComponent<Renderer>().sharedMaterials) mats += (mm != null ? mm.name + "/" + mm.shader.name : "null") + " ";
                Debug.Log("[E8UV] " + mf.name + " tris=" + tr.Length / 3 + " uvJumpTris=" + bad + " worstRatio=" + worst.ToString("F2") + " at " + at + " subMeshes=" + m.subMeshCount + " mats=" + mats);
            }
        }
    }
}
