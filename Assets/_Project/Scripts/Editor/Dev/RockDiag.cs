using System;
using System.IO;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>ROCKREAL diagnostics on the BUILT desert scene (no rebuild): terrain layer weights across the canyon floor at the rockfall plug, and the stills for canyon_wall_slot / rockfall_plug re-shot from absolute poses with LOOK_DIAG (what is near the camera, first ray hit). Run: -executeMethod FragileCargo.EditorTools.RockDiag.Run -lookout DIR</summary>
    internal static class RockDiag
    {
        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs(); int k = Array.IndexOf(args, "-lookout"); string outDir = k >= 0 ? args[k + 1] : "Logs/rockdiag";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            Terrain t = Terrain.activeTerrain; var td = t.terrainData;
            CanyonSetPieces.Frame f = CanyonSetPieces.SqueezeFrame;
            Debug.Log("[DIAG] layers " + td.terrainLayers.Length + " alphamapRes " + td.alphamapResolution);
            for (float l = -9f; l <= 9f; l += 3f)
            {
                Vector2 p = f.P + f.D * 4f + f.R * l;
                float u = (p.x - t.transform.position.x) / td.size.x, v = (p.y - t.transform.position.z) / td.size.z;
                int ax = Mathf.Clamp((int)(u * td.alphamapResolution), 0, td.alphamapResolution - 1), az = Mathf.Clamp((int)(v * td.alphamapResolution), 0, td.alphamapResolution - 1);
                float[,,] a = td.GetAlphamaps(ax, az, 1, 1); string s = "";
                for (int i = 0; i < a.GetLength(2); i++) s += i + ":" + a[0, 0, i].ToString("F2") + " ";
                Debug.Log("[DIAG] plug lat " + l + " pos " + p + " weights " + s);
            }
            Vector2 pl = f.P + f.D * -13f; Vector3 cam = new Vector3(pl.x, DesertPlace.Ground(pl.x, pl.y) + 3.4f, pl.y);
            float yaw = Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg;
            CanyonSetPieces.Frame g = CanyonSetPieces.At(CanyonSetPieces.SqueezeArc - 40f);
            Vector3 c2 = new Vector3(g.P.x, DesertPlace.Ground(g.P.x, g.P.y) + 3.2f, g.P.y);
            Vector3 c3 = c2; float yw3 = Mathf.Atan2(g.D.x, g.D.y) * Mathf.Rad2Deg;
            {   // ext_city_gate with / without drift banks
                int i = 0; float arcT = DesertLayout.TempleLedgeArc - 150f; while (i < DesertLayout.TrackArc.Length - 1 && DesertLayout.TrackArc[i] < arcT) i++;
                Vector2 d = DesertLayout.Track[Mathf.Min(i + 3, DesertLayout.Track.Length - 1)] - DesertLayout.Track[i]; float yw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; Vector2 p0 = DesertLayout.Track[i];
                Vector3 q = new Vector3(p0.x, DesertHeight.Height(p0.x, p0.y) + 5f, p0.y) - Quaternion.Euler(0f, yw, 0f) * Vector3.forward * 16f;
                Debug.Log("[DIAG] gate cam " + q + " yaw " + yw);
                var nd = GameObject.Find("NaturalDrifts"); int cnt = 0;
                if (nd != null) { foreach (var r in nd.GetComponentsInChildren<Renderer>()) { r.enabled = false; cnt++; } }
                Debug.Log("[DIAG] hid drift renderers " + cnt);
                Vector2 fw = new Vector2(Mathf.Sin(yw * Mathf.Deg2Rad), Mathf.Cos(yw * Mathf.Deg2Rad)); Vector2 pcn = new Vector2(q.x, q.z) + fw * 26f;
                foreach (var r in nd.GetComponentsInChildren<Renderer>())
                {
                    Vector2 bc = new Vector2(r.bounds.center.x, r.bounds.center.z); if (Vector2.Distance(bc, pcn) > 22f) continue;
                    string near = ""; float best = 9f;
                    foreach (var o in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (o.name.StartsWith("Own_") && o.GetComponentInChildren<MeshFilter>() != null) { float dd = Vector2.Distance(bc, new Vector2(o.position.x, o.position.z)); if (dd < best) { best = dd; near = o.name + " par=" + (o.parent ? o.parent.name : "-"); } }
                    Debug.Log("[DIAG] drift at " + r.bounds.center + " size " + r.bounds.size + " nearest piece " + near + " d=" + best.ToString("F1"));
                }
            }
            Debug.Log("[DIAG] done");
        }
    }
}
