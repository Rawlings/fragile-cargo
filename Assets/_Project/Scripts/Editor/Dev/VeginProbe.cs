using System.Linq;
using FragileCargo.Core.Level;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>VEGIN probe: lists the renderers a still would see (name, path, mesh, materials, size) so a defect in a shot can be traced to its builder. Dev only.</summary>
    internal static class VeginProbe
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            int n = DesertLayout.Track.Length;
            Vector3 cp = DesertLayout.Control[DesertLayout.CheckpointIndex[1]];
            DesertLayout.NearestTrack(new Vector2(cp.x, cp.z), 40f, out _, out int i);
            Vector2 t0 = DesertLayout.Track[Mathf.Max(i - 3, 0)], t1 = DesertLayout.Track[Mathf.Min(i + 3, n - 1)];
            Vector2 cd = (t1 - t0).normalized; Vector2 cc = new Vector2(cp.x, cp.z); Vector2 p2 = cc - cd * 22f;
            Dump("camp1_near", new Vector3(p2.x, DesertHeight.Height(p2.x, p2.y) + 3f, p2.y), Mathf.Atan2(cd.x, cd.y) * Mathf.Rad2Deg, 7f, 60f);
            foreach (var b in Object.FindObjectsByType<FragileCargo.Game.ScatterInstancer>(FindObjectsSortMode.None))
                foreach (var bt in b.Batches) { int near = 0; foreach (Matrix4x4 m in bt.Matrices) if (Vector3.Distance(m.GetColumn(3), new Vector3(p2.x, 0f, p2.y)) < 60f) near++; if (near > 0) Debug.Log("[VP] instanced near camp1: " + bt.Mesh.name + " x" + near + " tris=" + bt.Mesh.triangles.Length / 3); }
            int ArcIdx(float arc) { int k = 0; while (k < DesertLayout.TrackArc.Length - 1 && DesertLayout.TrackArc[k] < arc) k++; return k; }
            int g = ArcIdx(DesertLayout.TempleLedgeArc - 150f); Vector2 gp = DesertLayout.Track[g]; Vector2 gd = DesertLayout.Track[Mathf.Min(g + 3, n - 1)] - gp; float gy = Mathf.Atan2(gd.x, gd.y) * Mathf.Rad2Deg;
            Vector3 gc = new Vector3(gp.x, DesertHeight.Height(gp.x, gp.y) + 5f, gp.y) - Quaternion.Euler(0f, gy, 0f) * Vector3.forward * 16f;
            Dump("ext_city_gate", gc, gy, 8f, 40f);
            foreach (var b in Object.FindObjectsByType<FragileCargo.Game.ScatterInstancer>(FindObjectsSortMode.None))
                foreach (var bt in b.Batches) { int near = 0; foreach (Matrix4x4 m in bt.Matrices) if (Vector3.Distance(m.GetColumn(3), gc) < 50f) near++; if (near > 0) Debug.Log("[VP] instanced near gate: " + bt.Mesh.name + " x" + near + " tris=" + bt.Mesh.triangles.Length / 3); }
            Vector3 sg = new Vector3(721.69f, 41.56f, -228.07f);
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) { if (Vector3.Distance(r.bounds.center, sg) > 14f || r.bounds.size.magnitude < 1f) continue; var mf = r.GetComponent<MeshFilter>(); string pth = r.name; Transform tt = r.transform.parent; for (int k = 0; k < 3 && tt != null; k++, tt = tt.parent) pth = tt.name + "/" + pth; Debug.Log("[VP] sag " + pth + " mesh=" + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.name + "/" + mf.sharedMesh.triangles.Length / 3 : "-") + " mats=" + string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name : "null"))); }
            Debug.Log("[VP] done");
        }


        /// <summary>The VEGIN shot list (on the freshly built desert scene): the lane's proof poses plus close-ups of the nearest palm, saguaro and scatter boulder.</summary>
        internal static void Shoot(string outDir)
        {
            int n = DesertLayout.Track.Length;
            Vector3 cp = DesertLayout.Control[DesertLayout.CheckpointIndex[1]];
            DesertLayout.NearestTrack(new Vector2(cp.x, cp.z), 40f, out _, out int i);
            Vector2 t0 = DesertLayout.Track[Mathf.Max(i - 3, 0)], t1 = DesertLayout.Track[Mathf.Min(i + 3, n - 1)];
            Vector2 cd = (t1 - t0).normalized; Vector2 cc = new Vector2(cp.x, cp.z); float cy = Mathf.Atan2(cd.x, cd.y) * Mathf.Rad2Deg;
            Vector2 p2 = cc - cd * 22f; LookShots.Shoot(outDir, "camp1_near", p2.x, DesertHeight.Height(p2.x, p2.y) + 3f, p2.y, cy, 7f);
            Vector2 p4 = cc - cd * 50f; LookShots.Shoot(outDir, "camp1_causeway", p4.x, DesertHeight.Height(p4.x, p4.y) + 3f, p4.y, cy, 7f);
            Vector2 d = new Vector2(DesertLayout.Delivery.x, DesertLayout.Delivery.z);
            Vector2 dir = (DesertLayout.Track[n - 1] - DesertLayout.Track[n - 9]).normalized; float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            Vector2 b = d - dir * 30f; LookShots.Shoot(outDir, "oasis_gate", b.x, DesertHeight.Height(b.x, b.y) + 3f, b.y, yaw, 4f);
            Vector2 q = DesertLayout.Track[n - 12]; Vector2 dd = DesertLayout.Track[n - 9] - DesertLayout.Track[n - 12]; float y2 = Mathf.Atan2(dd.x, dd.y) * Mathf.Rad2Deg;
            Vector3 p3 = new Vector3(q.x, DesertHeight.Height(q.x, q.y) + 4f, q.y) - Quaternion.Euler(0f, y2, 0f) * Vector3.forward * 14f;
            LookShots.Shoot(outDir, "des_delivery", p3.x, p3.y, p3.z, y2, 12f);
            Vector2 e = d - dir * 25f; LookShots.Shoot(outDir, "oasis_aerial", e.x, DesertHeight.Height(d.x, d.y) + 70f, e.y, yaw, 42f);
            int ArcIdx(float arc) { int k = 0; while (k < DesertLayout.TrackArc.Length - 1 && DesertLayout.TrackArc[k] < arc) k++; return k; }
            int g = ArcIdx(DesertLayout.TempleLedgeArc - 150f); Vector2 gp = DesertLayout.Track[g]; Vector2 gd = DesertLayout.Track[Mathf.Min(g + 3, n - 1)] - gp; float gy = Mathf.Atan2(gd.x, gd.y) * Mathf.Rad2Deg;
            Vector3 gc = new Vector3(gp.x, DesertHeight.Height(gp.x, gp.y) + 5f, gp.y) - Quaternion.Euler(0f, gy, 0f) * Vector3.forward * 16f;
            LookShots.Shoot(outDir, "ext_city_gate", gc.x, gc.y, gc.z, gy, 8f);
            CloseUp(outDir, "closeup_boulder", "Own_Desert_Boulder_0", gc, 5.5f, 1.4f);
            CloseUp(outDir, "closeup_palm", "Own_Desert_Palm_0", new Vector3(d.x, 0f, d.y), 7f, 1.2f);
            CloseUp(outDir, "closeup_saguaro", "Own_Desert_Saguaro", new Vector3(cc.x, 0f, cc.y), 6f, 1.6f);
            Debug.Log("[VP] shots done");
        }

        private static void CloseUp(string outDir, string tag, string prefix, Vector3 near, float dist, float up)
        {
            Transform best = null; float bd = 1e9f;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith(prefix) || t.name.EndsWith("LOD1") || t.GetComponentInChildren<MeshFilter>() == null) continue;
                float dd = new Vector2(t.position.x - near.x, t.position.z - near.z).magnitude; if (tag == "closeup_boulder" && dd < 4f) continue;
                if (dd < bd) { bd = dd; best = t; }
            }
            if (best == null) { Debug.Log("[VP] closeup " + tag + ": none"); return; }
            Bounds bb = new Bounds(best.position, Vector3.zero); foreach (Renderer r in best.GetComponentsInChildren<Renderer>()) bb.Encapsulate(r.bounds);
            DesertLayout.NearestTrack(new Vector2(best.position.x, best.position.z), 400f, out _, out int ix); Vector2 tp = DesertLayout.Track[Mathf.Max(ix, 0)];
            Vector3 dir = new Vector3(tp.x - best.position.x, 0f, tp.y - best.position.z); dir = dir.sqrMagnitude < 1f ? Vector3.back : dir.normalized;
            Vector3 cam = bb.center + dir * (dist + bb.extents.magnitude * 0.6f); cam.y = Mathf.Max(DesertHeight.Height(cam.x, cam.z) + up, bb.center.y);
            Vector3 look = bb.center - cam;
            Debug.Log("[VP] closeup " + tag + " of " + best.name + " at " + best.position + " bounds " + bb.size);
            LookShots.Shoot(outDir, tag, cam.x, cam.y, cam.z, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, -Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg);
        }

        private static void Dump(string tag, Vector3 pos, float yaw, float pitch, float maxD)
        {
            var go = new GameObject("vp"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60f; cam.aspect = 16f / 9f;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, 0f));
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                float d = Vector3.Distance(pos, r.bounds.center); if (d > maxD || r.bounds.size.magnitude < 0.6f || r.bounds.size.magnitude > 300f) continue;
                string path = r.name; Transform t = r.transform.parent; for (int k = 0; k < 3 && t != null; k++, t = t.parent) path = t.name + "/" + path;
                var mf = r.GetComponent<MeshFilter>();
                Debug.Log("[VP] " + tag + " d=" + d.ToString("F0") + " " + path + " mesh=" + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.name + "/" + mf.sharedMesh.triangles.Length / 3 : "-") + " size=" + r.bounds.size.ToString("F1") + " mats=" + string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name : "null")));
            }
            Object.DestroyImmediate(go);
        }
    }
}
