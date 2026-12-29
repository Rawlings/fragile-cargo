using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Our own Blender-built props (Assets/_Project/Art/Own/&lt;Family&gt;/Own_*.fbx, made by Tools/blender/props_*.py). Old call sites still ask for the former
    /// <c>SM_Gen_*</c> names; <see cref="Resolve"/> maps them to the <c>Own_*</c> model of the same name. Materials are matched by ROLE: each FBX material is named for
    /// its role (Wood, Metal, Rock, Leaf...), and <see cref="ApplyRoleMaterials"/> swaps in a shared URP Lit material per role (created once under Own/Materials).
    /// </summary>
    internal static class OwnAssets
    {
        internal const string Root = "Assets/_Project/Art/Own";
        private const string MatDir = Root + "/Materials";

        private static readonly Dictionary<string, Color> Palette = new Dictionary<string, Color>
        {
            { "PaintOchre", new Color(0.44f, 0.28f, 0.11f) }, { "EarthFill", new Color(0.30f, 0.25f, 0.12f) }, { "HazStripeY", new Color(0.80f, 0.60f, 0.07f) }, { "HazStripeK", new Color(0.06f, 0.058f, 0.055f) }, { "EndGrain", new Color(0.74f, 0.70f, 0.64f) }, { "Wood", new Color(0.42f, 0.30f, 0.19f) }, { "WoodDark", new Color(0.25f, 0.17f, 0.11f) }, { "Metal", new Color(0.30f, 0.31f, 0.33f) }, { "Rust", new Color(0.40f, 0.19f, 0.08f) },
            { "Dark", new Color(0.05f, 0.05f, 0.055f) }, { "Rope", new Color(0.62f, 0.50f, 0.32f) }, { "Burlap", new Color(0.55f, 0.46f, 0.30f) }, { "Rock", new Color(0.42f, 0.40f, 0.37f) },
            { "Moss", new Color(0.22f, 0.30f, 0.14f) }, { "Leaf", new Color(0.16f, 0.30f, 0.12f) }, { "Bark", new Color(0.30f, 0.22f, 0.15f) }, { "Grass", new Color(0.30f, 0.36f, 0.15f) },
            { "Flower", new Color(0.80f, 0.55f, 0.15f) }, { "Cream", new Color(0.81f, 0.76f, 0.58f) }, { "Olive", new Color(0.25f, 0.29f, 0.16f) }, { "Skin", new Color(0.45f, 0.24f, 0.14f) },
            { "RedPaint", new Color(0.55f, 0.14f, 0.10f) }, { "Orange", new Color(0.86f, 0.36f, 0.08f) }, { "White", new Color(0.86f, 0.84f, 0.78f) }, { "WoodEnd", new Color(0.66f, 0.52f, 0.33f) }, { "Fish", new Color(0.70f, 0.74f, 0.76f) }, { "Lamp", new Color(0.95f, 0.78f, 0.40f) },
            { "Sandstone", new Color(0.62f, 0.45f, 0.30f) }, { "Strata", new Color(0.48f, 0.31f, 0.21f) }, { "Cactus", new Color(0.24f, 0.32f, 0.19f) }, { "CactusDark", new Color(0.20f, 0.27f, 0.17f) },
            { "Bone", new Color(0.58f, 0.51f, 0.40f) }, { "DeadWood", new Color(0.46f, 0.38f, 0.30f) }, { "Scrub", new Color(0.60f, 0.50f, 0.33f) }, { "LogBark", new Color(0.78f, 0.68f, 0.58f) },
            { "CactusSage", new Color(0.27f, 0.37f, 0.33f) }, { "CactusBase", new Color(0.36f, 0.33f, 0.27f) }, { "CactusFlower", new Color(0.92f, 0.88f, 0.74f) }, { "CactusValley", new Color(0.16f, 0.25f, 0.23f) }, { "Spine", new Color(0.80f, 0.76f, 0.64f) }, { "CactusBloom", new Color(0.80f, 0.34f, 0.40f) },
            { "DrumPaint", new Color(0.58f, 0.25f, 0.09f) }, { "DrumRust", new Color(0.30f, 0.15f, 0.07f) }, { "Rubber", new Color(0.17f, 0.16f, 0.15f) }, { "WoodGrey", new Color(0.50f, 0.45f, 0.38f) }, { "MossCover", new Color(0.30f, 0.38f, 0.16f) }, { "MudCake", new Color(0.36f, 0.20f, 0.12f) }, { "Hiero", new Color(0.30f, 0.20f, 0.13f) }, { "Gold", new Color(0.78f, 0.58f, 0.20f) }, { "Flame", new Color(0.85f, 0.27f, 0.04f) },
        };

        private const string CampTex = "Assets/_Project/Art/Camps/Textures/";
        private static readonly Dictionary<string, (string tex, Color tint, float smooth)> ChallengeTex = new Dictionary<string, (string, Color, float)>
        {
            { "HullRust", (CampTex + "corrugated_iron_", new Color(0.62f, 0.34f, 0.20f), 0.25f) }, { "HullTeal", (CampTex + "corrugated_iron_", new Color(0.40f, 0.56f, 0.52f), 0.25f) },
            { "HullSand", (CampTex + "corrugated_iron_", new Color(0.78f, 0.68f, 0.50f), 0.2f) }, { "SheetMetal", (CampTex + "corrugated_iron_", new Color(0.62f, 0.60f, 0.58f), 0.4f) },
            { "PlankWood", (CampTex + "raw_plank_wall_", new Color(0.74f, 0.62f, 0.50f), 0.1f) },
        };

        private static Dictionary<string, string> _paths;

        /// <summary>"SM_Gen_Env_Rock_01" or "Own_Env_Rock_01" -> "Own_Env_Rock_01".</summary>
        internal static string OwnName(string name) => name.StartsWith("SM_Gen_") ? "Own_" + name.Substring("SM_Gen_".Length) : name;

        private static Dictionary<string, string> Paths()
        {
            if (_paths != null) return _paths;
            _paths = new Dictionary<string, string>();
            if (!AssetDatabase.IsValidFolder(Root)) return _paths;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                _paths[Path.GetFileNameWithoutExtension(p)] = p;
            }
            return _paths;
        }

        /// <summary>Forget the cached model list (after Blender wrote new files and the import ran).</summary>
        internal static void Refresh() => _paths = null;

        internal static bool Any => Paths().Count > 0;

        /// <summary>Asset path of the model for this (old or new) name, or null.</summary>
        internal static string PathFor(string name) => Paths().TryGetValue(OwnName(name), out string p) ? p : null;

        internal static GameObject Load(string name)
        {
            string p = PathFor(name);
            return p == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(p);
        }

        /// <summary>The shared material for a role, created on first use (URP Lit, the role's colour, matt).</summary>
        internal static Material RoleMaterial(string role)
        {
            string path = MatDir + "/" + role + ".mat";
            if (role.StartsWith("VC_")) return VcMaterial(role, path);
            if (role == "RiverRock" || role == "JamFoam") return RiverRoleMaterial(role, path);
            if (role == "EndGrain") return EndGrainMaterial(path);
            if (role.StartsWith("RockAO")) return RockAOMaterial(role, path);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) { if (IsSandstoneRole(role)) ApplySandstone(m, role); else if (!ApplyBoulder(m, role)) ApplyRoleTexture(m, role); return m; }   // lane CANYONART: self-healing (the generated grain texture's guid differs per clone)
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");
            Color c = Palette.TryGetValue(role, out Color pc) ? pc : new Color(0.5f, 0.5f, 0.5f);
            m = new Material(shader) { name = role };
            m.SetColor("_BaseColor", c);
            if (role == "LogBark")   // textured role: the model carries real UVs (CC0 Poly Haven bark, already in Camps)
            {
                const string tx = "Assets/_Project/Art/Camps/Textures/bark_brown_01_";
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "diff.jpg"));
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "nor.jpg"));
                m.SetFloat("_BumpScale", 1.4f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (ChallengeTex.TryGetValue(role, out (string tex, Color tint, float smooth) ct))   // lane CHALLENGEART: textured, tinted CC0 roles with box-projected UVs from Tools/blender/props_challenges.py
            {
                m.SetColor("_BaseColor", ct.tint);
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ct.tex + (ct.tex.EndsWith("RiverRock_") ? "D.jpg" : "diff.jpg")));
                var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(ct.tex + (ct.tex.EndsWith("RiverRock_") ? "N.jpg" : "nor.jpg"));
                if (nor != null) { m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            }
            if (IsSandstoneRole(role)) ApplySandstone(m, role); else if (!ApplyBoulder(m, role)) ApplyRoleTexture(m, role);

            if (role.StartsWith("RedRock"))   // CANYONWALL: one CC0 sandstone material (REALISM2's DT_sandstone_cracks) for every red rock; the "bands" are only SUBTLE tints of it, never painted stripes
            {
                const string tx = "Assets/_Project/Art/Terrain/Textures/DT_sandstone_cracks_";
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "D.jpg")); m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "N.jpg")); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1.0f);
                Color rb = new Color(0.90f, 0.62f, 0.50f);
                float k = role == "RedRockDark" ? 0.92f : role == "RedRockPale" ? 1.06f : role == "RedRockCream" ? 1.09f : role == "RedRockMaroon" ? 0.88f : role == "RedRockVarnish" ? 0.62f : role == "RedRockCave" ? 0.12f : 1f;
                m.SetColor("_BaseColor", new Color(rb.r * k, rb.g * k * (role == "RedRockCream" ? 1.04f : 1f), rb.b * k * (role == "RedRockCream" ? 1.06f : 1f)));
            }

            m.SetFloat("_Smoothness", ChallengeTex.TryGetValue(role, out var cs) ? cs.smooth : role == "Metal" ? 0.45f : 0.15f);
            m.SetFloat("_Metallic", role == "Metal" ? 0.6f : 0f);
            if (role == "Gold") { m.SetFloat("_Metallic", 0.5f); m.SetFloat("_Smoothness", 0.45f); }
            if (role == "Lamp") { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.6f); }
            if (role == "Flame") { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1.0f, 0.23f, 0.025f) * 0.6f); m.SetFloat("_Smoothness", 0f); }   // warm orange, soft: the old 1.6x yellow-orange bloomed to a lime-yellow cone
            ApplyRoleTexture(m, role);   // MATFIX: after the generic smoothness / metallic defaults above
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>GORGEPROPS: "VC_Wood" etc. = the role's texture / colour / gloss on FragileCargo/PropVC, which multiplies the baked vertex colour (AO, weathering, moss) that stock URP Lit ignores.
        /// VC_DrumPaint is white: the barrel paint colour comes from the per-instance _PaintTint (PropPaintVariant). Self-healing: re-applied every call.</summary>
        private static Material VcMaterial(string role, string path)
        {
            Shader sh = Shader.Find("FragileCargo/PropVC"); if (sh == null) return RoleMaterial(role.Substring(3));
            Material src = RoleMaterial(role.Substring(3)); if (src == null) return null;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");
                m = new Material(sh) { name = role };
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.shader != sh) m.shader = sh;
            m.SetTexture("_BaseMap", src.GetTexture("_BaseMap")); m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
            m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.SetTextureScale("_BumpMap", src.GetTextureScale("_BumpMap")); m.SetFloat("_BumpScale", 1f);
            bool paint = role == "VC_DrumPaint";
            Color bc = src.GetColor("_BaseColor");
            if (src.GetTexture("_BaseMap") == null && Palette.TryGetValue(role.Substring(3), out Color pal)) bc = pal;   // flat roles: always the current palette (the shared flat material may predate a palette edit)
            if (role == "VC_EndGrain") bc = new Color(0.66f, 0.50f, 0.34f);   // warm the pale ring texture (it read as white/black zebra rings under a lantern)
            m.SetColor("_BaseColor", paint ? Color.white : bc);
            m.SetColor("_PaintTint", paint ? new Color(0.50f, 0.21f, 0.08f) : Color.white);
            m.SetFloat("_Smoothness", paint ? 0.34f : src.GetFloat("_Smoothness")); m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>RIVERFIX: end grain of cut / snapped trunks (river jam): the baked ring texture of Tools/blender/make_endgrain_tex.py, planar-mapped by props_logjam.trunk. Self-healing.</summary>
        private static Material EndGrainMaterial(string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit"); if (sh == null) return null;
                if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");
                m = new Material(sh) { name = "EndGrain" };
                AssetDatabase.CreateAsset(m, path);
            }

            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Own/Hazard/Textures/EndGrain_D.png"));
            m.SetColor("_BaseColor", new Color(0.74f, 0.70f, 0.64f)); m.SetFloat("_Smoothness", 0.06f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static bool IsSandstoneRole(string role) => role == "HeroRock" || role == "HeroRockDark" || role.StartsWith("RedRock") || role == "GateStone" || role == "DuneRock" || role == "Sandstone" || role == "Strata" || role == "Hiero";

        /// <summary>
        /// RIVERROCKS: RiverRock = the triplanar FragileCargo/RockLit stone (Poly Haven aerial_rocks_02) reading the baked vertex colour of Tools/blender/props_riverrocks.py (r AO, g wet waterline base),
        /// with the shader's own smooth up-facing moss (no moss geometry or decal patches); JamFoam = the existing FragileCargo/Water shader in its _FoamOnly mode (vertex colour r = 1 - foam, a = fade),
        /// the same system as the river bank foam. Self-healing: properties are re-applied every call.
        /// </summary>
        private static Material RiverRoleMaterial(string role, string path)
        {
            Shader sh = Shader.Find(role == "RiverRock" ? "FragileCargo/RockLit" : "FragileCargo/Water");
            if (sh == null) return null;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");
                m = new Material(sh) { name = role };
                AssetDatabase.CreateAsset(m, path);
            }

            m.shader = sh;
            if (role == "RiverRock")
            {
                const string tx = "Assets/_Project/Art/Terrain/Textures/PBR_aerial_rocks_02_";
                m.SetTexture("_RockMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "D.jpg")); m.SetTexture("_RockNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "N.jpg"));
                m.SetColor("_BaseColor", new Color(0.78f, 0.76f, 0.7f)); m.SetFloat("_Variation", 0.3f); m.SetFloat("_Tile", 0.34f); m.SetFloat("_Round", 0.15f); m.SetFloat("_Warp", 0.2f);
                m.SetFloat("_Moss", 0.55f); m.SetFloat("_UseVC", 1f); m.SetFloat("_Cull", 2f); m.enableInstancing = true;
            }
            else
            {
                m.SetFloat("_Mirror", 0f); m.SetFloat("_VertexColor", 1f); m.SetFloat("_FoamOnly", 1f); m.SetFloat("_FoamSoft", 1f); m.SetVector("_Flow", new Vector4(0.9f, 0f, 0f, 0f));
                m.renderQueue = 3000;
            }

            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>MATFIX: one real CC0 photo texture (already in the repo) per flat desert role, so nothing near the route is a plain colour. (texture prefix, normal suffix, tint multiplier on the palette colour, tiling over the mesh's 0..1 UVs, smoothness, metallic)</summary>
        private static readonly Dictionary<string, (string tex, string nor, float k, float tile, float smooth, float metal)> RoleTex = BuildRoleTex();

        private static Dictionary<string, (string, string, float, float, float, float)> BuildRoleTex()
        {
            const string bark = "Assets/_Project/Art/Camps/Textures/bark_brown_01_", plank = "Assets/_Project/Art/Camps/Textures/raw_plank_wall_", iron = "Assets/_Project/Art/Camps/Textures/corrugated_iron_",
                         hess = "Assets/_Project/Art/Camps/Textures/hessian_380_", dry = "Assets/_Project/Art/Terrain/Textures/DT_dry_ground_rocks_";
            var d = new Dictionary<string, (string, string, float, float, float, float)>();
            foreach (string r in new[] { "PalmTrunk", "Date", "DeadWood", "Bark", "Cactus", "CactusDark", "CactusSage", "CactusValley" }) d[r] = (bark, "nor.jpg", 2.3f, 2f, 0.10f, 0f);   // trunks / cactus skin: vertical fibre
            foreach (string r in new[] { "Wood", "WoodDark", "WoodEnd", "WoodGrey" }) d[r] = (plank, "nor.jpg", 1.35f, 2f, 0.10f, 0f);
            foreach (string r in new[] { "Metal", "Rust", "RustMetal", "Dark", "Stripe", "Teal" }) d[r] = (iron, "nor.jpg", 1.5f, 2f, 0.30f, 0f);
            d["Gold"] = (iron, "nor.jpg", 1.4f, 3f, 0.45f, 0.5f);
            foreach (string r in new[] { "Canvas", "CanvasDark", "Burlap", "Cream", "Rope", "Rug" }) d[r] = (hess, "nor.jpg", 1.3f, 3f, 0.05f, 0f);
            d["Scrub"] = (bark, "nor.jpg", 1.0f, 2f, 0.05f, 0f);   // MAINCHECK6: dry-grass tufts / tumbleweed took the trunk x2.3 tint, capped to near-white: white spikes all over the desert
            const string rockTex = "Assets/_Project/Art/Terrain/Textures/PBR_aerial_rocks_02_";   // ROCKWHITE: Own_Env_Rock/GorgeRock carry world-scale box UVs but the Rock/Moss role materials were flat colour, so lit boulders read as untextured white-grey blobs
            d["Rock"] = (rockTex, "N.jpg", 1.5f, 1f, 0.10f, 0f); d["Moss"] = (rockTex, "N.jpg", 1.4f, 1f, 0.10f, 0f);
            d["Bone"] = (dry, "N.jpg", 1.25f, 2f, 0.10f, 0f); d["MudBrick"] = (dry, "N.jpg", 1.5f, 2f, 0.05f, 0f); d["Spine"] = (bark, "nor.jpg", 3.0f, 2f, 0.10f, 0f);
            return d;
        }

        /// <summary>Idempotent: gives a flat role material its texture, normal map and tint (also heals materials created before this existed).</summary>
        internal static bool ApplyRoleTexture(Material m, string role, Color? baseColor = null)
        {
            if (!RoleTex.TryGetValue(role, out var t)) return false;
            string suf = t.nor.StartsWith("N") ? "D.jpg" : "diff.jpg";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(t.tex + suf); if (tex == null) return false;
            m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(t.tile, t.tile));
            var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(t.tex + t.nor);
            if (nor != null) { m.SetTexture("_BumpMap", nor); m.SetTextureScale("_BumpMap", new Vector2(t.tile, t.tile)); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            Color c = baseColor ?? (Palette.TryGetValue(role, out Color pc) ? pc : Color.gray);
            m.SetColor("_BaseColor", new Color(Mathf.Min(c.r * t.k, 1f), Mathf.Min(c.g * t.k, 1f), Mathf.Min(c.b * t.k, 1f)));
            m.SetFloat("_Smoothness", t.smooth); m.SetFloat("_Metallic", t.metal);
            if (role == "CactusSage" || role == "CactusValley" || role == "CactusBase")   // DESERTVIS: baked cactus skin (Tools/blender/make_cactus_tex.py; UVs from props_cacti.py: u = rib index, v = one rib width): ribs, areoles + spines, wax bloom, dust. Colour lives in the texture; the base colour only tints (hue variants in DesertNatural.TintCactus)
            {
                var cs = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Own/Desert/Textures/Cactus_D.png");
                if (cs != null)
                {
                    m.SetTexture("_BaseMap", cs); m.SetTextureScale("_BaseMap", Vector2.one); m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP");
                    m.SetColor("_BaseColor", role == "CactusBase" ? new Color(0.36f, 0.30f, 0.22f) : role == "CactusValley" ? new Color(0.74f, 0.78f, 0.76f) : new Color(0.82f, 0.86f, 0.82f));   // PERFMERGE: Valley/Base slots folded into this one; the tint now carries their average darkening m.SetFloat("_Smoothness", 0.08f); m.SetFloat("_Metallic", 0f);
                    EditorUtility.SetDirty(m); return true;
                }
            }
            if (role.StartsWith("Cactus")) { m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", c); m.SetFloat("_BumpScale", 0.7f); m.SetFloat("_Smoothness", 0.04f); m.SetFloat("_Metallic", 0f); }   // VEGIN: the bark photo gave saguaros a dark camo mottle; waxy flat green + the fine fibre normal only
            EditorUtility.SetDirty(m);
            return true;
        }

        /// <summary>SANDROCKS: weathered-sandstone boulders (Tools/blender/props_sandrocks.py) use the AO-aware sandstone shader (vertex R = ray-cast AO, G = per-strata-layer tone) with the
        /// triplanar rock photo; roles RockAO (body) / RockAODark (eroded foot) / RockAOPale (sun-bleached cap). Instancing on (ScatterInstancer draws them in batches).</summary>
        internal static Material RockAOMaterial(string role, string path)
        {
            Shader sh = Shader.Find("FragileCargo/StatueSandstone");
            if (sh == null) return null;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials"); m = new Material(sh) { name = role }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            const string rtx = "Assets/_Project/Art/Terrain/Textures/PH_rock_boulder_cracked_";   // the cracked red photo (luminance grain + normal map): same rock family as the canyon walls
            m.SetTexture("_RockMap", AssetDatabase.LoadAssetAtPath<Texture2D>(rtx + "D.jpg")); m.SetTexture("_RockNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(rtx + "N.jpg"));
            Color c = role == "RockAODark" ? new Color(0.34f, 0.19f, 0.13f) : role == "RockAOPale" ? new Color(0.54f, 0.32f, 0.22f) : new Color(0.47f, 0.25f, 0.16f);
            m.SetColor("_BaseColor", c); m.SetFloat("_Tile", 0.5f); m.SetFloat("_BumpScale", 1.6f); m.SetFloat("_Wrap", 0.12f); m.SetFloat("_VC", 1f); m.SetFloat("_Fill", 0.08f);
            m.SetFloat("_BandContrast", 0.12f); m.SetFloat("_BandScale", 1.6f); m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>ROCKREAL: photoscanned CC0 rock (Poly Haven rock_boulder_cracked for the red canyon boulders, scree and arch), world-scale UVs from Tools/blender/rockreal.py, one continuous material per rock (the Dark / Pale roles are only subtle tints on straight horizontal cuts).</summary>
        internal static bool ApplyBoulder(Material m, string role)
        {
            if (!(role == "BoulderRed" || role == "BoulderDark" || role == "BoulderPale")) return false;
            const string tx = "Assets/_Project/Art/Terrain/Textures/PH_rock_boulder_cracked";
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "_D.jpg")); m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "_N.jpg")); m.SetTextureScale("_BumpMap", Vector2.one); m.SetFloat("_BumpScale", 1.25f); m.EnableKeyword("_NORMALMAP");
            bool dark = role.EndsWith("Dark"), pale = role.EndsWith("Pale");
            Color c = dark ? new Color(0.66f, 0.46f, 0.40f) : pale ? new Color(0.92f, 0.72f, 0.58f) : new Color(0.84f, 0.58f, 0.47f);
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.10f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return true;
        }

        /// <summary>Carved-sandstone grain (generated, <see cref="DesertHeroTextures"/>) tinted per role: HeroRock (statues), RedRock* (canyon strata), GateStone / DuneRock (coursed masonry, pad rocks: no moss, no river-rock photo).</summary>
        internal static void ApplySandstone(Material m, string role)
        {
            if (role.StartsWith("RedRock"))   // ROCKSKIN: hoodoo / buttress / rock-solid faces use the world-Y strata shader (continuous bands across per-face roles, triplanar rock photo + normal); the role only darkens varnish / cave
            {
                Shader cw = Shader.Find("FragileCargo/CanyonWall");
                if (cw != null)
                {
                    if (m.shader != cw) m.shader = cw;
                    const string rtx = "Assets/_Project/Art/Terrain/Textures/PBR_aerial_rocks_02_";
                    m.SetTexture("_RockMap", AssetDatabase.LoadAssetAtPath<Texture2D>(rtx + "D.jpg")); m.SetTexture("_RockNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(rtx + "N.jpg"));
                    float rk = role == "RedRockVarnish" ? 0.62f : role == "RedRockCave" ? 0.12f : role == "RedRockDark" ? 0.96f : role == "RedRockPale" || role == "RedRockCream" ? 1.04f : 1f;
                    m.SetColor("_BaseColor", new Color(rk, rk, rk)); m.SetFloat("_Tile", 0.2f); m.SetFloat("_VC", 0f);
                    EditorUtility.SetDirty(m);
                    return;
                }
            }
            m.SetTexture("_BaseMap", DesertHeroTextures.Albedo()); m.SetTexture("_BumpMap", DesertHeroTextures.Normal()); m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale", role.StartsWith("RedRock") ? 0.9f : role == "GateStone" ? 1.3f : 0.8f);
            Color c = role == "HeroRock" ? new Color(0.80f, 0.70f, 0.60f) : role == "HeroRockDark" ? new Color(0.64f, 0.53f, 0.44f)
                    : role == "RedRock" ? new Color(0.80f, 0.47f, 0.33f) : role == "RedRockDark" ? new Color(0.50f, 0.27f, 0.20f) : role == "RedRockPale" ? new Color(0.93f, 0.68f, 0.50f)
                    : role == "GateStone" ? new Color(0.78f, 0.60f, 0.42f) : role == "Sandstone" ? new Color(0.84f, 0.64f, 0.46f) : role == "Strata" ? new Color(0.66f, 0.43f, 0.31f) : role == "Hiero" ? new Color(0.58f, 0.42f, 0.30f) : new Color(0.86f, 0.68f, 0.50f);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.08f);
            EditorUtility.SetDirty(m);
        }

        /// <summary>COLFACE: Colossus / ruin sandstone (FragileCargo/StatueSandstone): the role's sand tint x triplanar sandstone photo grain, subtle world-Y tone bands and the baked vertex AO + tone from props_colossus.py
        /// (so the statue keeps form when backlit). Palette stays sandy; no red strata. One material per role, saved under Own/Materials.</summary>
        internal static Material StatueMaterial(string role, bool ruin = false)
        {
            Shader sh = Shader.Find("FragileCargo/StatueSandstone");
            if (sh == null) return null;
            string path = MatDir + "/Statue_" + (ruin ? "Ruin_" : "") + role + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials"); m = new Material(sh) { name = "Statue_" + (ruin ? "Ruin_" : "") + role }; AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != sh) m.shader = sh;
            const string rtx = "Assets/_Project/Art/Terrain/Textures/PBR_aerial_rocks_02_";
            m.SetTexture("_RockMap", AssetDatabase.LoadAssetAtPath<Texture2D>(rtx + "D.jpg")); m.SetTexture("_RockNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(rtx + "N.jpg"));
            Color c = role == "Strata" ? new Color(0.47f, 0.31f, 0.20f) : role == "Dark" ? new Color(0.32f, 0.22f, 0.15f) : new Color(0.58f, 0.40f, 0.27f);
            if (ruin)   // COLFACE: RegionC ruin blocks carry no baked AO: warmer + darker sand than the Lit role (which glowed cream), tone bands for shading, VC off
            {
                c = role == "Strata" || role == "StoneDark" ? new Color(0.34f, 0.22f, 0.14f) : new Color(0.46f, 0.30f, 0.19f);
                m.SetColor("_BaseColor", c); m.SetFloat("_Tile", 0.33f); m.SetFloat("_BumpScale", 0.6f); m.SetFloat("_Wrap", 0.18f); m.SetFloat("_VC", 0f); m.SetFloat("_BandContrast", 0.3f); m.SetFloat("_Fill", 0.05f);
                EditorUtility.SetDirty(m);
                return m;
            }
            m.SetColor("_BaseColor", c); m.SetFloat("_Tile", 0.33f); m.SetFloat("_BumpScale", 0.5f); m.SetFloat("_Wrap", 0.18f); m.SetFloat("_VC", 1f); m.SetFloat("_Fill", 0.06f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>STRATA: shared canyon wall material (FragileCargo/CanyonWall: world-Y strata bands, triplanar sandstone, vertex-colour cavity).</summary>
        internal static Material CanyonWallMaterial()
        {
            const string path = "Assets/_Project/Art/Cliffs/CanyonWall.mat";
            Shader sh = Shader.Find("FragileCargo/CanyonWall");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != sh) m.shader = sh;
            const string tx = "Assets/_Project/Art/Terrain/Textures/PBR_aerial_rocks_02_";   // the terrain cliff photo, so wall meshes and terrain walls share detail
            m.SetTexture("_RockMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "D.jpg")); m.SetTexture("_RockNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(tx + "N.jpg"));
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Tile", 0.2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Replaces each renderer material (named for its role in the FBX) with the shared role material.</summary>
        internal static void ApplyRoleMaterials(GameObject go)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                MeshFilter wmf = r.GetComponent<MeshFilter>();
                if (wmf != null && wmf.sharedMesh != null && wmf.sharedMesh.name.Contains("CanyonWall"))   // STRATA: canyon walls are one world-Y strata shader in every slot (slot order kept)
                {
                    Material wm = CanyonWallMaterial();
                    for (int i = 0; i < mats.Length; i++) mats[i] = wm;
                    r.sharedMaterials = mats;
                    continue;
                }
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string role = mats[i].name.Split('.')[0];   // Blender may suffix duplicates (Wood.001)
                    Material rm = RoleMaterial(role);
                    if (rm != null) mats[i] = rm;
                }
                r.sharedMaterials = mats;
            }
        }
    }
}
