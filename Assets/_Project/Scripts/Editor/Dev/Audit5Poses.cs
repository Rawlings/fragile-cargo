using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FragileCargo.Game.Art;

namespace FragileCargo.EditorTools
{
    /// <summary>audit5: writes look poses (Tools/poses/look_poses_audit5.txt) that face each camp structure from the track side, camera y = 0 (recorder clamps to terrain + 1.8 m).</summary>
    public static class Audit5Poses
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Amazon.unity");
            var sb = new StringBuilder("# audit5 before/after poses: y=0 -> clamped to terrain+1.8 m by the recorder; camera stands on the track side looking at the structure\n");
            int n = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                string nm = t.name;
                if (!(nm == "Tent" || nm == "LanternMast" || nm == "StiltHut" || nm == "LogPile" || nm == "BellTower" || nm == "GatePost" || nm == "DecorTarp")) continue;
                Vector3 c = t.position; float tall = nm == "LanternMast" || nm == "BellTower" ? 1f : 0f;
                float best = float.MaxValue; Vector2 dir = Vector2.right;
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f; Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float dd = TrackPath.DistanceTo(c.x + d.x * 10f, c.z + d.y * 10f);
                    if (dd < best) { best = dd; dir = d; }
                }
                float dist = tall > 0 ? 34f : 12f;
                Vector3 cam = new Vector3(c.x + dir.x * dist, 0f, c.z + dir.y * dist);
                float yaw = Mathf.Atan2(-dir.x, -dir.y) * Mathf.Rad2Deg;
                sb.AppendLine($"a5_{nm}_{n++} {cam.x:F1} 0 {cam.z:F1} {yaw:F0} {(tall > 0 ? 22 : 9)}   # target {c.x:F1} {c.y:F1} {c.z:F1}");
            }
            System.IO.File.WriteAllText("Tools/poses/look_poses_audit5.txt", sb.ToString());
            Debug.Log("[Audit5Poses] wrote " + n + " poses");
        }
    }
}
