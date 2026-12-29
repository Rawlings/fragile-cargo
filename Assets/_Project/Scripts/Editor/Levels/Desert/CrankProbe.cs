using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Diagnostic (batch): -executeMethod FragileCargo.EditorTools.CrankProbe.Run : prints the walkable surface height along the Crank Gap road (site frame) and the Drawbridge deck, from the saved desert scene.</summary>
    internal static class CrankProbe
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            Physics.SyncTransforms();
            GameObject site = GameObject.Find("CrankGap");
            if (site == null) { Debug.Log("[CRANKPROBE] no CrankGap"); return; }
            Transform t = site.transform;
            var sb = new StringBuilder("[CRANKPROBE] origin " + t.position + " yaw " + t.eulerAngles.y + "\n");
            foreach (float l in new[] { 0f })
            {
                sb.Append("lat " + l + ": ");
                for (float s = -30f; s <= 36f; s += 1.5f)
                {
                    Vector3 o = t.TransformPoint(new Vector3(l, 30f, s));
                    string h = "";
                    foreach (RaycastHit hit in Physics.RaycastAll(o, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore)) h += (hit.collider is TerrainCollider ? "T" : hit.collider.name.Contains("Ramp") ? "R" : "o") + (hit.point.y - t.position.y).ToString("F2") + "/";
                    sb.Append(s.ToString("F0") + "=" + h + " ");
                }
                sb.Append("\n");
            }
            Debug.Log(sb.ToString());
        }
    }
}
