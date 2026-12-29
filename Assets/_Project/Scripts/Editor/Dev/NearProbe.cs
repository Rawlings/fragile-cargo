using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Dev: lists renderers/particle systems near a point of the built desert scene (-nearpos x,y,z,r). Used to find mystery geometry in a still.</summary>
    public static class NearProbe
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            if (System.Environment.GetEnvironmentVariable("NEARCAM") != null) { RunCam(); return; }
            string[] a = System.Environment.GetEnvironmentVariable("NEARPOS").Split(',');
            var c = new Vector3(float.Parse(a[0]), float.Parse(a[1]), float.Parse(a[2])); float r = float.Parse(a[3]);
            foreach (Renderer rd in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (rd.bounds.SqrDistance(c) > r * r) continue;
                string path = rd.name; for (Transform t = rd.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                string mats = ""; foreach (Material m in rd.sharedMaterials) mats += (m != null ? m.name + ":" + m.shader.name : "null") + ";";
                Debug.Log("[NEAR] " + path + " | " + rd.GetType().Name + " | size " + rd.bounds.size + " | " + mats);
            }
        }

        /// <summary>NEARCAM=1: where the title backdrop camera (the scene's Main Camera) sits, the terrain height under it, and which renderer bounds a grid of view rays hit first (finds the "slab" in the title still).</summary>
        private static void RunCam()
        {
            Camera cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            Debug.Log("[NEARCAM] camera " + cam.transform.position + " euler " + cam.transform.eulerAngles + " fov " + cam.fieldOfView + " far " + cam.farClipPlane + " near " + cam.nearClipPlane);
            Terrain t = Terrain.activeTerrain;
            if (t != null) Debug.Log("[NEARCAM] terrain height under camera " + t.SampleHeight(cam.transform.position) + " (terrain y " + t.transform.position.y + ")");
            var rs = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (float v = 0.95f; v >= 0.5f; v -= 0.1f)
            for (float u = 0.55f; u <= 0.96f; u += 0.1f)
            {
                Ray ray = cam.ViewportPointToRay(new Vector3(u, v, 0f));
                float best = float.MaxValue; Renderer hit = null;
                foreach (Renderer rd in rs)
                {
                    if (rd is ParticleSystemRenderer) continue;
                    if (rd.bounds.IntersectRay(ray, out float d) && d < best) { best = d; hit = rd; }
                }
                string path = hit != null ? hit.name : "none"; for (Transform tr = hit != null ? hit.transform.parent : null; tr != null; tr = tr.parent) path = tr.name + "/" + path;
                Debug.Log("[NEARCAM] ndc " + u.ToString("0.00") + "," + v.ToString("0.00") + " -> " + path + " d=" + best.ToString("0") + (hit != null ? " size " + hit.bounds.size : ""));
            }
        }
    }
}
