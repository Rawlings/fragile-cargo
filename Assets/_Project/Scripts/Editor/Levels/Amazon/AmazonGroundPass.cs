using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Ground-surface upgrade pass, run after AmazonVegetation.Build: swaps the instanced boulder material (Veg_Rock) to the triplanar
    /// <c>FragileCargo/RockLit</c> shader. No-ops (rocks keep the Synty atlas look) when the shader or the CC0 rock photo
    /// (Art/Terrain/Textures/CliffRock_D/N.jpg, Poly Haven aerial_rocks_02, not committed) is missing.
    /// </summary>
    public static class AmazonGroundPass
    {
        private const string TexDir = "Assets/_Project/Art/Terrain/Textures/";

        public static void Apply()
        {
            Shader rock = Shader.Find("FragileCargo/RockLit");
            var d = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "CliffRock_D.jpg");
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "CliffRock_N.jpg");
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Vegetation/Materials/Veg_Rock.mat");
            if (rock == null || d == null || n == null || m == null)
            {
                Debug.Log("[AmazonGroundPass] skipped (shader/textures/material missing)");
                return;
            }

            m.shader = rock;
            m.SetTexture("_RockMap", d);
            m.SetTexture("_RockNormal", n);
            m.SetColor("_BaseColor", new Color(0.92f, 0.9f, 0.86f));
            m.SetFloat("_Variation", 0.5f);
            m.SetFloat("_Cull", 2f);
            m.renderQueue = 2000;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("[AmazonGroundPass] boulders -> FragileCargo/RockLit");
            GameObject amazon = GameObject.Find("Amazon");
            if (amazon != null) AmazonCliffs.Build(amazon.transform);
        }
    }
}
