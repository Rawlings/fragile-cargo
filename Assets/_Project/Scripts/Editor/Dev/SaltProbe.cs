using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FragileCargo.Core.Level;

namespace FragileCargo.EditorTools
{
    /// <summary>SALTSURF: which channel of the wall material draws the canyon_wall_slot hairlines (albedo / normal / lighting).</summary>
    internal static class SaltProbe
    {
        public static void Run()
        {
            string[] args = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(args, "-lookout"); string dir = k >= 0 ? args[k + 1] : "Logs/saltprobe";
            System.IO.Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            CanyonSetPieces.Frame g = CanyonSetPieces.At(CanyonSetPieces.SqueezeArc - 40f);
            float yaw = Mathf.Atan2(g.D.x, g.D.y) * Mathf.Rad2Deg; float y = DesertPlace.Ground(g.P.x, g.P.y) + 3.2f;
            void Snap(string n) => LookShots.Shoot(dir, n, g.P.x, y, g.P.y, yaw, 0f);
            Snap("p0_base");
            var walls = new System.Collections.Generic.List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name.Contains("CanyonWall")) walls.Add(r);
            var orig = new System.Collections.Generic.Dictionary<Renderer, Material[]>(); foreach (var r in walls) orig[r] = r.sharedMaterials;
            void Each(System.Func<Material, Material> f) { foreach (var r in walls) { var s = orig[r]; var n = new Material[s.Length]; for (int i = 0; i < s.Length; i++) n[i] = f(s[i]); r.sharedMaterials = n; } }
            Each(m => { var c = new Material(m); c.SetTexture("_BumpMap", null); c.DisableKeyword("_NORMALMAP"); return c; }); Snap("p1_nobump");
            Each(m => { var c = new Material(m); c.SetTexture("_BaseMap", null); return c; }); Snap("p2_nobase");
            Each(m => { var c = new Material(Shader.Find("Universal Render Pipeline/Unlit")); c.SetTexture("_BaseMap", m.GetTexture("_BaseMap")); c.SetColor("_BaseColor", m.GetColor("_BaseColor")); return c; }); Snap("p3_unlit_albedo");
            Each(m => { var c = new Material(Shader.Find("Universal Render Pipeline/Unlit")); c.SetColor("_BaseColor", m.GetColor("_BaseColor")); return c; }); Snap("p4_unlit_color");
            Each(m => { var c = new Material(m); c.SetTexture("_BaseMap", null); c.SetTexture("_BumpMap", null); c.DisableKeyword("_NORMALMAP"); return c; }); Snap("p5_lit_color");
            foreach (var r in walls) r.sharedMaterials = orig[r];
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None); var ls = new LightShadows[lights.Length];
            for (int i = 0; i < lights.Length; i++) { ls[i] = lights[i].shadows; Debug.Log("[SALTPROBE] light " + lights[i].name + " type " + lights[i].type + " shadows " + lights[i].shadows + " bias " + lights[i].shadowBias + " nb " + lights[i].shadowNormalBias); }
            for (int i = 0; i < lights.Length; i++) lights[i].shadows = LightShadows.None; Snap("p6_noshadows");
            for (int i = 0; i < lights.Length; i++) lights[i].shadows = ls[i];
            foreach (var r in walls) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided; Snap("p7_twosided");
            foreach (var r in walls) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Snap("p8_wallsnocast");

            Debug.Log("[SALTPROBE] done");
        }

        public static void Ray()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            CanyonSetPieces.Frame g = CanyonSetPieces.At(CanyonSetPieces.SqueezeArc - 40f);
            float yaw = Mathf.Atan2(g.D.x, g.D.y) * Mathf.Rad2Deg; float y = DesertPlace.Ground(g.P.x, g.P.y) + 3.2f;
            Vector3 o = new Vector3(g.P.x, y, g.P.y); Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float tanH = Mathf.Tan(30f * Mathf.Deg2Rad), asp = 1280f / 720f;
            Physics.SyncTransforms();
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int py = 90; py < 160; py += 7)
                for (int px = 722; px < 732; px++)
                {
                    float nx = (px + 0.5f) / 1280f * 2f - 1f, ny = 1f - (py + 0.5f) / 720f * 2f;
                    Vector3 d = q * new Vector3(nx * tanH * asp, ny * tanH, 1f).normalized;
                    if (!Physics.Raycast(o, d, out RaycastHit h, 300f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var mc = h.collider as MeshCollider; if (mc == null) { Debug.Log("[SALTRAY] px " + px + "," + py + " hit " + h.collider.name); continue; }
                    Mesh m = mc.sharedMesh; var tr = m.triangles; int t = h.triangleIndex; int sub = -1;
                    for (int s2 = 0; s2 < m.subMeshCount; s2++) { var sm = m.GetSubMesh(s2); if (t * 3 >= sm.indexStart && t * 3 < sm.indexStart + sm.indexCount) sub = s2; }
                    var v = m.vertices; Vector3 a = v[tr[t * 3]], b = v[tr[t * 3 + 1]], c = v[tr[t * 3 + 2]];
                    string key = h.collider.name + " sub" + sub + " a=" + a.ToString("F2") + " b=" + b.ToString("F2") + " c=" + c.ToString("F2") + " n=" + h.normal.ToString("F2") + " dist=" + h.distance.ToString("F1") + " rot=" + h.collider.transform.eulerAngles.y.ToString("F1") + " pos=" + h.collider.transform.position.ToString("F1");
                    if (seen.Add(key)) Debug.Log("[SALTRAY] px " + px + "," + py + " " + key);
                }
            Debug.Log("[SALTRAY] done");
        }
    }
}