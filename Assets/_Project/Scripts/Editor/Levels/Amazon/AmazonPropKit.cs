using System.IO;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Poly Haven CC0 props (barrel_01, old_tyre, metal_jerrycan_green, wooden_crate_01; 1k diffuse) used by the loot piles. Names are "PH_&lt;id&gt;". Editor-time only; falls back to null (callers then use procedural art).</summary>
    internal static class AmazonPropKit
    {
        private const string Dir = "Assets/_Project/Art/Props/";

        internal static bool IsKit(string name) => name != null && name.StartsWith("PH_");

        /// <summary>An unpacked collider-free instance with a textured URP Lit material, or null if the asset is missing.</summary>
        internal static GameObject Spawn(string name)
        {
            if (System.Environment.GetEnvironmentVariable("NOKIT") == "1") return null;
            string id = name.Substring(3);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + id + "/" + id + "_1k.fbx");
            if (fbx == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Material m = MaterialFor(id);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            return go;
        }

        private static Material MaterialFor(string id)
        {
            string matPath = Dir + id + "/PH_" + id + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null) return existing;
            string tex = File.Exists(Dir + id + "/" + id + "_diff_1k.jpg") ? Dir + id + "/" + id + "_diff_1k.jpg" : Dir + id + "/" + id + "_diff_1k.png";
            string nor = Dir + id + "/" + id + "_nor_1k.png";
            if (!File.Exists(nor)) nor = Dir + id + "/" + id + "_nor_1k.exr";
            AssetDatabase.ImportAsset(tex, ImportAssetOptions.ForceSynchronousImport);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PH_" + id };
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", id.Contains("tyre") ? 0.15f : 0.35f);
            m.SetFloat("_Metallic", id.Contains("jerrycan") || id.Contains("barrel") || id.Contains("pot_") ? 0.3f : 0f);
            if (File.Exists(nor))
            {
                AssetDatabase.ImportAsset(nor, ImportAssetOptions.ForceSynchronousImport);
                var imp = AssetImporter.GetAtPath(nor) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor));
                m.EnableKeyword("_NORMALMAP");
            }
            AssetDatabase.CreateAsset(m, matPath);
            return m;
        }
    }
}
