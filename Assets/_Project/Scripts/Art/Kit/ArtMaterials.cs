using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>Flat lit and glowing URP materials for code-built models.</summary>
    internal static class ArtMaterials
    {
        private static readonly Dictionary<Color, Material> Tints = new Dictionary<Color, Material>();
        private static readonly Dictionary<string, Material> Glows = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Tints.Clear();
            Glows.Clear();
            Mattes.Clear();
            Texts.Clear();
            Glossy.Clear();
            _glass = null;
        }

        public static Material Tint(Color colour)
        {
            if (Tints.TryGetValue(colour, out Material cached) && cached != null) return cached;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null; // never build a Material from a null shader
            var material = new Material(shader) { name = "Art tint", hideFlags = HideFlags.HideAndDontSave };
            material.SetColor("_BaseColor", colour);
            material.color = colour;
            Tints[colour] = material;
            return material;
        }

        private static readonly Dictionary<(Texture, Color, float, float), Material> Texts = new Dictionary<(Texture, Color, float, float), Material>();
        private static Material _glass;

        /// <summary>A shared lit material with a texture (metre UVs), tinted by <paramref name="tint"/>.</summary>
        public static Material Textured(Texture2D texture, Color tint, float smooth = 0.3f, float metal = 0f)
        {
            var key = ((Texture)texture, tint, smooth, metal);
            if (Texts.TryGetValue(key, out Material cached) && cached != null) return cached;
            Material baseMat = Tint(tint);
            if (baseMat == null) return null;
            var m = new Material(baseMat) { name = "Art textured " + (texture != null ? texture.name : "none"), hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", texture);
            m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            Texture2D normal = ArtTextures.NormalFrom(texture);
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            Texts[key] = m;
            return m;
        }

        private static readonly Dictionary<(Color, float, float, int), Material> Special = new Dictionary<(Color, float, float, int), Material>();

        /// <summary>Painted metal enamel: smooth, subtle fine peel (no rust blotches, no stone-like relief), sparse chips baked in the albedo.</summary>
        public static Material Enamel(Color tint, float smooth = 0.88f, float metal = 0.15f) => Special2(tint, smooth, metal, 0, ArtTextures.Enamel(), 0.012f, "Art enamel");

        /// <summary>Stitched upholstery (seats, door cards): fine grain, seam grooves and dashed stitching; a soft normal so it reads as cloth/vinyl, not noise.</summary>
        public static Material Upholstery(Color tint, float smooth = 0.3f) => Special2(tint, smooth, 0f, 1, ArtTextures.Upholstery(), 0.5f, "Art upholstery");

        private static Material Special2(Color tint, float smooth, float metal, int kind, Texture2D tex, float bump, string name)
        {
            var key = (tint, smooth, metal, kind);
            if (Special.TryGetValue(key, out Material cached) && cached != null) return cached;
            Material baseMat = Tint(tint);
            if (baseMat == null) return null;
            var m = new Material(baseMat) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            Texture2D normal = kind == 0 ? ArtTextures.Normal(false) : kind == 1 ? ArtTextures.NormalFrom(tex, 1.0f) : null;
            if (normal != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
            Special[key] = m;
            return m;
        }

        /// <summary>Mirror glass with a baked, smooth sky/horizon gradient (UVs 0..1 on the face quad), low reflectivity so the probe's blocky cube never shows.</summary>
        public static Material MirrorGlass()
        {
            Material m = Special2(Color.white, 0.7f, 0f, 2, ArtTextures.MirrorFace(), 0f, "Art mirror glass");
            if (m != null && m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
            return m;
        }

        private static readonly Dictionary<(Color, float, float, bool), Material> Glossy = new Dictionary<(Color, float, float, bool), Material>();

        /// <summary>Car paint / rubber: textured, with a fine normal map (orange-peel clear coat, or rubber grain), high smoothness and a metallic flake so it picks up the sky.</summary>
        public static Material Paint(Color tint, float smooth = 0.72f, float metal = 0.3f, bool rubber = false)
        {
            var key = (tint, smooth, metal, rubber);
            if (Glossy.TryGetValue(key, out Material cached) && cached != null) return cached;
            Material m = Textured(rubber ? null : ArtTextures.Paint(), tint, smooth, metal);
            if (m == null) return null;
            m = new Material(m) { name = rubber ? "Art rubber" : "Art car paint", hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", ArtTextures.Normal(rubber));
                m.SetFloat("_BumpScale", rubber ? 0.9f : 0.06f);
                m.EnableKeyword("_NORMALMAP");
            }
            Glossy[key] = m;
            return m;
        }

        /// <summary>Tinted see-through window glass. Prefers the Resources material (so a player build keeps the transparent shader variant), else builds one.</summary>
        public static Material Glass()
        {
            if (_glass != null) return _glass;
            _glass = Resources.Load<Material>("Car_Glass");
            if (_glass != null)
            {
                // Glossy glass mirrors the bright sky at grazing angles and goes opaque cream: keep it clearer so the driver and seats read through the windows.
                _glass.SetFloat("_Smoothness", 0.5f); _glass.SetFloat("_Metallic", 0.1f); _glass.SetFloat("_EnvironmentReflections", 0.5f); _glass.SetFloat("_SpecularHighlights", 0f); _glass.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); // soft sky sheen, no second pin-sharp sun disc (sun glint) in the windscreen
                Color gc = new Color(0.10f, 0.20f, 0.19f, 0.22f); _glass.SetColor("_BaseColor", gc);
                return _glass;
            }
            Material baseMat = Tint(new Color(0.12f, 0.17f, 0.20f, 0.38f));
            if (baseMat == null) return null;
            _glass = new Material(baseMat) { name = "Art glass", hideFlags = HideFlags.HideAndDontSave };
            MakeTransparent(_glass, new Color(0.12f, 0.17f, 0.20f, 0.38f));
            return _glass;
        }

        /// <summary>Switches a URP Lit material to alpha-blended transparent.</summary>
        public static void MakeTransparent(Material m, Color colour)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_DstBlend", 10f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Smoothness", 0.95f);
            m.SetFloat("_Metallic", 0.55f);
            m.SetColor("_BaseColor", colour);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = 3000;
        }

        private static readonly Dictionary<(Color, float, float), Material> Mattes = new Dictionary<(Color, float, float), Material>();

        /// <summary>A fully matte lit material: no specular highlight, no environment reflection (skin, hair, cloth headliners that must never mirror the sky). <paramref name="emission"/> is a fraction of the colour that is self-lit so an interior never reads black.</summary>
        public static Material Matte(Color colour, float emission = 0f, float smooth = 0.04f)
        {
            var key = (colour, emission, smooth);
            if (Mattes.TryGetValue(key, out Material cached) && cached != null) return cached;
            Material tint = Tint(colour);
            if (tint == null) return null;
            var m = new Material(tint) { name = "Art matte", hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (emission > 0f) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; m.SetColor("_EmissionColor", colour * emission); }
            Mattes[key] = m;
            return m;
        }

        public static Material Glow(string name, Color colour, float strength = 1.2f)
        {
            string key = "glow:" + name;
            if (Glows.TryGetValue(key, out Material cached) && cached != null) return cached;
            Material material = Tint(colour);
            if (material == null) return null;
            material = new Material(material) { name = "Art " + name, hideFlags = HideFlags.HideAndDontSave };
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetColor("_EmissionColor", colour * strength);
            Glows[key] = material;
            return material;
        }
    }
}
