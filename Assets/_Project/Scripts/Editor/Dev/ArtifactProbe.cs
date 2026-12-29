using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Dev probe for visual-artifact hunts: lists renderers near a point of Game_Desert (path, shader, size, bounds) to Logs/art_probe.txt.
    /// Env FC_PROBE="x,z,radius;x,z,radius", optional FC_PROBE_MIN (min bounds size, default 0). Run: Unity -batchmode -nographics -quit -projectPath . -executeMethod FragileCargo.EditorTools.ArtifactProbe.Run</summary>
    public static class ArtifactProbe
    {
        private static string Path(Transform t) { var s = new StringBuilder(t.name); for (t = t.parent; t != null; t = t.parent) s.Insert(0, t.name + "/"); return s.ToString(); }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            string spec = System.Environment.GetEnvironmentVariable("FC_PROBE") ?? "0,0,100";
            float min = float.Parse(System.Environment.GetEnvironmentVariable("FC_PROBE_MIN") ?? "0", CultureInfo.InvariantCulture);
            var sb = new StringBuilder();
            foreach (string q in spec.Split(';'))
            {
                string[] p = q.Split(',');
                var c = new Vector2(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture)); float rad = float.Parse(p[2], CultureInfo.InvariantCulture);
                sb.AppendLine($"== probe {q}");
                foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    Bounds b = r.bounds;
                    if (b.size.magnitude < min) continue;
                    Vector2 d = new Vector2(Mathf.Clamp(c.x, b.min.x, b.max.x), Mathf.Clamp(c.y, b.min.z, b.max.z)) - c;
                    if (d.magnitude > rad) continue;
                    string sh = r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "null";
                    sb.AppendLine($"{Path(r.transform)} | {r.GetType().Name} on={r.enabled && r.gameObject.activeInHierarchy} shader={sh} q={(r.sharedMaterial != null ? r.sharedMaterial.renderQueue : 0)} centre=({b.center.x:0},{b.center.y:0},{b.center.z:0}) size=({b.size.x:0.0},{b.size.y:0.0},{b.size.z:0.0}) shadow={r.shadowCastingMode}");
                }
            }
            Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/art_probe.txt", sb.ToString());
            Debug.Log("[ArtifactProbe] wrote Logs/art_probe.txt");
        }
    }
}
