using System;
using System.IO;
using FragileCargo.Core.Level;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Lane BACKDROP stills (no scene rebuild): the REVEAL3 vista poses plus pyramid/salt poses. -executeMethod FragileCargo.EditorTools.BackdropShots.Run -lookout DIR [-bdsalt]</summary>
    internal static class BackdropShots
    {
        public static void Run()
        {
            string[] a = Environment.GetCommandLineArgs(); string dir = "Logs/bd";
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-lookout") dir = a[i + 1];
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            var am = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Atmosphere/Atmosphere.mat");
            if (am != null) { am.SetFloat("_RidgeMode", Array.IndexOf(a, "-bdold") >= 0 ? 0f : 1f); am.SetFloat("_GroundY", 5f); }   // in-memory only: VisualSetup writes it at scene build
            if (Array.IndexOf(a, "-bdpick") >= 0)
            {
                float va = DesertReveals.VistaA; var f = CanyonSetPieces.At(va + 45f); float yaw = Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg - 60f;
                var go = new GameObject("pick"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60f; cam.aspect = 16f / 9f;
                go.transform.SetPositionAndRotation(new Vector3(f.P.x, DesertHeight.Height(f.P.x, f.P.y) + 2.8f, f.P.y), Quaternion.Euler(4f, yaw, 0f));
                Physics.SyncTransforms();
                foreach (var rd in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    var bb = rd.bounds; if (bb.size.x > 60f || bb.size.x < 4f) continue;
                    if ((bb.center - go.transform.position).magnitude > 45f) continue;
                    var mf = rd.GetComponent<MeshFilter>(); Debug.Log("[PICK] near " + rd.name + " parent=" + rd.transform.parent?.name + " mesh=" + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.name + "/" + mf.sharedMesh.triangles.Length / 3 : "?") + " rel=" + (bb.center - go.transform.position) + " size=" + bb.size);
                }
                foreach (var si in UnityEngine.Object.FindObjectsByType<FragileCargo.Game.ScatterInstancer>(FindObjectsSortMode.None))
                    foreach (var b in si.Batches)
                        foreach (var m in b.Matrices)
                        {
                            Vector3 pp = m.GetColumn(3); Vector3 rel = pp - go.transform.position;
                            if (rel.magnitude < 40f && Vector3.Angle(rel, go.transform.forward) < 50f && b.Mesh.bounds.size.x * m.lossyScale.x > 5f) Debug.Log("[PICK] inst " + b.Mesh.name + " at " + rel + " scale " + m.lossyScale + " tris " + b.Mesh.triangles.Length / 3);
                        }
                foreach (var sp in new[] { new Vector2(390, 440), new Vector2(250, 470), new Vector2(500, 300), new Vector2(950, 300) })
                {
                    Ray r = cam.ScreenPointToRay(new Vector3(sp.x, 720f - sp.y, 0f)); float best = 1e9f; Renderer br = null;
                    foreach (var rd in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) { if (rd.bounds.IntersectRay(r, out float d) && d < best && d < 80f) { best = d; br = rd; Debug.Log("[PICK] cand " + rd.name + " d=" + d + " size=" + rd.bounds.size); } }
                    if (Physics.Raycast(cam.ScreenPointToRay(new Vector3(sp.x, 720f - sp.y, 0f)), out RaycastHit hh, 400f)) Debug.Log("[PICK] phys " + sp + " " + hh.collider.name + " parent=" + hh.collider.transform.parent?.name + " d=" + hh.distance + " type=" + hh.collider.GetType().Name);
                    if (br != null) { var mf = br.GetComponent<MeshFilter>(); Debug.Log("[PICK] " + sp + " -> " + br.name + " path=" + br.transform.parent?.name + " mesh=" + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.name + " tris=" + mf.sharedMesh.triangles.Length / 3 : "?") + " d=" + best + " size=" + br.bounds.size); }
                }
                return;
            }
            bool salt = Array.IndexOf(a, "-bdsalt") >= 0;
            if (!salt) { Reveal3Shots.Run(dir); }
            float px = PyramidLayout.Center.x, pz = PyramidLayout.Center.y;
            LookShots.Shoot(dir, "salt_top", px + 257f, 390f, pz, 0f, 90f);
            LookShots.Shoot(dir, "salt_top_b", px + 257f, 390f, pz, 90f, 90f);
            LookShots.Shoot(dir, "salt_obl_a", px + 120f, DesertHeight.Height(px + 120f, pz) + 120f, pz - 140f, 20f, 22f);
            LookShots.Shoot(dir, "salt_obl_b", px + 120f, DesertHeight.Height(px + 120f, pz) + 120f, pz + 140f, 160f, 22f);
            LookShots.Shoot(dir, "salt_obl_c", px + 120f, DesertHeight.Height(px + 120f, pz) + 120f, pz, 90f, 25f);
            Debug.Log("[LOOK] done");
        }
    }
}
