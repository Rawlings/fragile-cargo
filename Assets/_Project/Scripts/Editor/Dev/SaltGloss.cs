using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>SALTGLOSS: bisect what makes the salt pan read as white plaster at the gust_sails pose (and a low sun). -executeMethod FragileCargo.EditorTools.SaltGloss.Run -lookout DIR [-sgfix]</summary>
    internal static class SaltGloss
    {
        public static void Run()
        {
            string[] args = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(args, "-lookout"); string dir = k >= 0 ? args[k + 1] : "Logs/saltgloss";
            System.IO.Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            Transform site = null;
            foreach (var m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (m != null && m.GetType().Name == "SaltGust") { site = m.transform; break; }
            if (site == null) { Debug.Log("[SALTGLOSS] no SaltGust"); return; }
            Vector3 p = site.TransformPoint(new Vector3(2f, 6f, 6f)); float yaw = site.eulerAngles.y;
            Debug.Log("[SALTGLOSS] pose " + p + " yaw " + yaw);
            void Snap(string n) => LookShots.Shoot(dir, n, p.x, p.y, p.z, yaw, 0f);
            Snap("a_base");
            Renderer crust = null; foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name == "SaltCrust") crust = r;
            Material orig = crust.sharedMaterial; Debug.Log("[SALTGLOSS] crust mat " + orig.name + " color " + orig.GetColor("_BaseColor") + " smooth " + orig.GetFloat("_Smoothness") + " bump " + orig.GetFloat("_BumpScale"));
            Material V(System.Action<Material> f) { var m = new Material(orig); f(m); return m; }
            void Try(string n, Material m) { crust.sharedMaterial = m; Snap(n); }
            crust.enabled = false; Snap("b_crust_hidden"); crust.enabled = true;
            Try("c_color0.6", V(m => m.SetColor("_BaseColor", new Color(0.6f, 0.6f, 0.6f))));
            Try("d_nospec_noenv", V(m => { m.SetFloat("_Smoothness", 0f); m.SetFloat("_SpecularHighlights", 0f); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }));
            Material fix = V(m => { m.SetColor("_BaseColor", new Color(0.72f, 0.66f, 0.56f)); m.SetFloat("_Smoothness", 0f); m.SetFloat("_SpecularHighlights", 0f); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_BumpScale", 0.3f); });
            Try("e_fix", fix);
            var sun = new System.Collections.Generic.List<Light>(); foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) sun.Add(l);
            var rot = sun[0].transform.rotation; foreach (var l in sun) l.transform.rotation = Quaternion.Euler(14f, l.transform.eulerAngles.y, 0f);
            Try("g_lowsun_fix", fix); Try("h_lowsun_base", orig);
            Debug.Log("[SALTGLOSS] done");
        }
    }
}
