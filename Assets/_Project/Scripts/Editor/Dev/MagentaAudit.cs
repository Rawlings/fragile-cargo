using System.Text;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Hunts error-pink: lists every renderer/terrain material whose shader is missing or unsupported in Game_Desert, and what lies under the pink pixels of the pyr_start frame.
    /// Run: -executeMethod FragileCargo.EditorTools.MagentaAudit.Run (batch, no window).</summary>
    public static class MagentaAudit
    {
        public static void Run()
        {
            bool asyncPrev = EditorSettings.asyncShaderCompilation;
            if (System.Environment.GetEnvironmentVariable("MAG_SYNC") == "1") EditorSettings.asyncShaderCompilation = false;
            Debug.Log("[MAG] asyncShaderCompilation=" + EditorSettings.asyncShaderCompilation);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            int bad = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials)
                {
                    if (m != null && m.shader != null && m.shader.isSupported && !m.shader.name.Contains("InternalError")) continue;
                    bad++; Debug.Log("[MAG] BAD " + Path(r.transform) + " mat=" + (m ? m.name + " shader=" + (m.shader ? m.shader.name : "null") : "null") + " pos=" + r.bounds.center.ToString("F0"));
                }
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var mt = t.materialTemplate; Debug.Log("[MAG] terrain " + t.name + " template=" + (mt ? mt.name + " shader=" + mt.shader.name + " supported=" + mt.shader.isSupported : "null") + " layers=" + t.terrainData.terrainLayers.Length);
                foreach (var l in t.terrainData.terrainLayers) Debug.Log("[MAG]   layer " + (l ? l.name + " diffuse=" + (l.diffuseTexture ? l.diffuseTexture.name : "NULL") + " normal=" + (l.normalMapTexture ? l.normalMapTexture.name : "-") + " mask=" + (l.maskMapTexture ? l.maskMapTexture.name : "-") : "NULL LAYER"));
            }
            Debug.Log("[MAG] bad renderer materials: " + bad);
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials) if (m != null && m.shader != null && m.shader.name.Contains("Water")) Debug.Log("[MAG] WATER " + Path(r.transform) + " mat=" + m.name + " shader=" + m.shader.name + " c=" + r.bounds.center.ToString("F0") + " size=" + r.bounds.size.ToString("F0"));
            // what is under the pink of pyr_start (1280x720 px): patch centres from the still
            Vector2 c = PyramidLayout.Center; Vector2 d0 = (PyramidLayout.Spiral[6] - PyramidLayout.Spiral[0]).normalized;
            float yaw0 = Mathf.Atan2(d0.x, d0.y) * Mathf.Rad2Deg; Vector3 fwd = new Vector3(d0.x, 0f, d0.y);
            Vector3 cam = new Vector3(c.x, PyramidLayout.SummitY + 0.1f, c.y) - fwd * 13f + Vector3.up * 5.2f;
            var go = new GameObject("MagCam"); var pc = go.AddComponent<Camera>(); pc.fieldOfView = 60f; pc.aspect = 16f / 9f; pc.pixelRect = new Rect(0, 0, 1280, 720);
            go.transform.SetPositionAndRotation(cam, Quaternion.Euler(13f, yaw0, 0f));
            Terrain ter = Terrain.activeTerrain;
            foreach (var px in new[] { new Vector2(335, 275), new Vector2(405, 262), new Vector2(550, 287) })
            {
                float th = Mathf.Tan(30f * Mathf.Deg2Rad); Vector3 ld = new Vector3((px.x / 1280f * 2f - 1f) * th * 16f / 9f, (1f - px.y / 720f * 2f) * th, 1f); Ray ray = new Ray(cam, Quaternion.Euler(13f, yaw0, 0f) * ld.normalized);
                var hits = Physics.RaycastAll(ray, 4000f, ~0, QueryTriggerInteraction.Ignore); System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                var sb = new StringBuilder("[MAG] px " + px + " ray hits:");
                for (int i = 0; i < Mathf.Min(4, hits.Length); i++) sb.Append(" " + Path(hits[i].collider.transform) + "@" + hits[i].distance.ToString("F0") + hits[i].point.ToString("F0"));
                Debug.Log(sb);
                if (hits.Length > 0 && hits[0].collider is TerrainCollider && ter != null)
                {
                    var td = ter.terrainData; Vector3 q = hits[0].point;
                    int ax = Mathf.Clamp((int)((q.x - ter.transform.position.x) / td.size.x * td.alphamapWidth), 0, td.alphamapWidth - 1), az = Mathf.Clamp((int)((q.z - ter.transform.position.z) / td.size.z * td.alphamapHeight), 0, td.alphamapHeight - 1);
                    float[,,] w = td.GetAlphamaps(ax, az, 1, 1); string ws = ""; for (int i = 0; i < w.GetLength(2); i++) ws += i + ":" + w[0, 0, i].ToString("F2") + " ";
                    Debug.Log("[MAG]   terrain weights " + ws);
                }
                // renderers whose bounds the ray crosses (non-terrain), far to near
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.bounds.IntersectRay(ray, out float dist) && r.bounds.size.magnitude < 600f && r.bounds.size.magnitude > 8f) Debug.Log("[MAG]   crosses " + Path(r.transform) + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "null") + " d=" + dist.ToString("F0") + " size=" + r.bounds.size.ToString("F0"));
            }
            Object.DestroyImmediate(go);
            // bisect: render the pyr_start pose with every shader group (and the terrain) switched off in turn; the group whose removal drops the pink count is the culprit
            if (System.Environment.GetEnvironmentVariable("MAG_ENV") == "1") { DynamicGI.UpdateEnvironment(); Debug.Log("[MAG] UpdateEnvironment called"); }
            string dir = "Logs/magbis"; System.IO.Directory.CreateDirectory(dir);
            LookShots.Shoot(dir, "base", cam.x, cam.y, cam.z, yaw0, 13f); Debug.Log("[MAG] bis base pink=" + Pink(dir + "/base.png")); LookShots.Shoot(dir, "base2", cam.x, cam.y, cam.z, yaw0, 13f); Debug.Log("[MAG] bis base2 pink=" + Pink(dir + "/base2.png"));
            var groups = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<Renderer>>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.sharedMaterial == null) continue; string k = r.sharedMaterial.shader.name;
                if (!groups.TryGetValue(k, out var l)) groups[k] = l = new System.Collections.Generic.List<Renderer>(); l.Add(r);
            }
            int gi = 0;
            foreach (var kv in groups)
            {
                foreach (var r in kv.Value) r.enabled = false;
                string n = "g" + (gi++); LookShots.Shoot(dir, n, cam.x, cam.y, cam.z, yaw0, 13f);
                Debug.Log("[MAG] bis without '" + kv.Key + "' (" + kv.Value.Count + " renderers) pink=" + Pink(dir + "/" + n + ".png"));
                foreach (var r in kv.Value) r.enabled = true;
            }
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)) t.drawHeightmap = false;
            LookShots.Shoot(dir, "noterrain", cam.x, cam.y, cam.z, yaw0, 13f); Debug.Log("[MAG] bis without terrain pink=" + Pink(dir + "/noterrain.png"));
            EditorSettings.asyncShaderCompilation = asyncPrev;
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static int Pink(string png)
        {
            var t = new Texture2D(2, 2); t.LoadImage(System.IO.File.ReadAllBytes(png)); int n = 0;
            foreach (var c in t.GetPixels32()) if (c.r - c.g >= 80 && c.b - c.g >= 80 && Mathf.Abs(c.r - c.b) <= 45 && c.g <= 130) n++;
            Object.DestroyImmediate(t); return n;
        }

        private static string Path(Transform t) { string s = t.name; for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s; return s; }
    }
}
