using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.Game.Tests
{
    /// <summary>
    /// GORGEPROPS root cause: stock URP Lit ignores vertex colour, so the AO / moss / weathering baked by Tools/blender/gorge_ao.py was invisible in game. Rules:
    /// (1) every Own model whose mesh carries vertex colour AND that went through gorge_ao.vc_roles names its slots VC_*: any model with colour whose slots are stock roles must be on the legacy list (a ratchet:
    /// new models must use VC_ roles); (2) the PropVC shader really reads the vertex colour and keeps the additional-light / SSAO keywords (night check); (3) generated VC_* material assets use PropVC.
    /// </summary>
    public class PropVertexColourShaderTests
    {
        private const string OwnRoot = "Assets/_Project/Art/Own";
        private const string ShaderPath = OwnRoot + "/Shaders/PropVC.shader";

        // models authored before PropVC that carry vertex colour on stock-Lit roles (legacy debt: convert with gorge_ao.vc_roles when next touched)
        private static readonly HashSet<string> Legacy = new HashSet<string>(LegacyList());

        private static IEnumerable<string> LegacyList()
        {
            string p = "Tools/testdata/propvc_legacy.txt";
            if (!File.Exists(p)) yield break;
            foreach (string l in File.ReadAllLines(p)) { string t = l.Trim(); if (t.Length > 0 && t[0] != '#') yield return t; }
        }

        private static bool ReadsVertexColourShader(string role) => role.StartsWith("VC_") || role == "RiverRock" || role == "JamFoam" || role == "EndGrain" || role == "WaterFoam";

        [Test]
        public void PropVcShader_ReadsVertexColour_AndKeepsAdditionalLightAndSsaoKeywords()
        {
            string src = File.ReadAllText(ShaderPath);
            StringAssert.Contains(": COLOR", src, "PropVC must take the vertex colour as an input");
            StringAssert.Contains("input.color", src);
            StringAssert.Contains("_ADDITIONAL_LIGHTS", src, "lanterns / headlamps");
            StringAssert.Contains("_ADDITIONAL_LIGHT_SHADOWS", src);
            StringAssert.Contains("_SCREEN_SPACE_OCCLUSION", src);
            StringAssert.Contains("multi_compile_fog", src);
        }

        [Test]
        public void OwnModelsWithVertexColour_UseVertexColourRoles()
        {
            var bad = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { OwnRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx") || path.Contains("_LOD")) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                if (Legacy.Contains(name)) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || mf.sharedMesh.colors32.Length == 0) continue;
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        string role = m.name.Split('.')[0];
                        if (!ReadsVertexColourShader(role)) bad.Add(name + ": slot '" + role + "' on a mesh with vertex colour (stock URP Lit ignores it; rename via gorge_ao.vc_roles or add the model to Tools/testdata/propvc_legacy.txt)");
                    }
                }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void GeneratedVcMaterials_UsePropVcShader()
        {
            string dir = OwnRoot + "/Materials";
            if (!Directory.Exists(dir)) Assert.Ignore("Own role materials not generated yet (scene build creates them)");
            var bad = new List<string>();
            foreach (string f in Directory.GetFiles(dir, "VC_*.mat"))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(f.Replace('\\', '/'));
                if (m != null && (m.shader == null || m.shader.name != "FragileCargo/PropVC")) bad.Add(Path.GetFileName(f) + " uses " + (m.shader != null ? m.shader.name : "null"));
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
