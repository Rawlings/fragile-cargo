using System.Collections.Generic;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Builds the realistic rider looks from the Quaternius Universal Base Characters (CC0, local only, see Docs/reference/THIRDPARTY.md): humanoid body + skin material (FragileCargo/CharacterSkin: normal-mapped,
    /// wrapped-diffuse subsurface, rim), eyes, brows, hair attached to the head bone, and the runtime <see cref="RealisticRider"/> clothing. Used by <see cref="LevelPlayer"/> when the pack is present.
    /// </summary>
    public static class QuaterniusCharacters
    {
        private const string Root = QuaterniusImport.Root;
        private const string MatDir = Root + "Materials/";

        // look = (body fbx, skin texture, hair fbx list, hair tint)
        private struct Look { public string Body, Skin, Rough, Normal; public string[] Hair; public Color HairTint; }

        private static readonly Look[] Looks =
        {
            new Look { Body = "Superhero_Male_FullBody", Skin = "T_Superhero_Male_Ligh", Rough = "T_Superhero_Male_Roughness", Normal = "T_Superhero_Male_Normal", Hair = new[] { "Hair_SimpleParted" }, HairTint = new Color(0.55f, 0.36f, 0.22f) },
            new Look { Body = "Superhero_Male_FullBody", Skin = "T_Superhero_Male_Dark", Rough = "T_Superhero_Male_Roughness", Normal = "T_Superhero_Male_Normal", Hair = new[] { "Hair_Buzzed", "Hair_Beard" }, HairTint = new Color(0.16f, 0.12f, 0.10f) },
            new Look { Body = "Superhero_Female_FullBody", Skin = "T_Superhero_Female_Light_BaseColor", Rough = "T_Superhero_Female_Roughness", Normal = "T_Superhero_Female_Normal", Hair = new[] { "Hair_Long" }, HairTint = new Color(0.78f, 0.62f, 0.34f) },
            new Look { Body = "Superhero_Female_FullBody", Skin = "T_Superhero_Female_Dark_BaseColor", Rough = "T_Superhero_Female_Roughness", Normal = "T_Superhero_Female_Normal", Hair = new[] { "Hair_Buns" }, HairTint = new Color(0.20f, 0.12f, 0.08f) },
        };

        public static int LookCount => Looks.Length;

        public static bool Available => AssetDatabase.LoadAssetAtPath<GameObject>(Root + Looks[0].Body + ".fbx") != null && Shader.Find("FragileCargo/CharacterSkin") != null;

        private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

        private static Material MakeMat(string name, Shader sh, System.Action<Material> setup)
        {
            string path = MatDir + name + ".mat";
            var m = Load<Material>(path);
            if (m == null)
            {
                System.IO.Directory.CreateDirectory(MatDir);
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = sh;
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Skin(Look l, Shader skin) => MakeMat("Skin_" + l.Skin, skin, m =>
        {
            m.SetTexture("_BaseMap", Load<Texture2D>(Root + "Textures/" + l.Skin + ".png"));
            m.SetTexture("_BumpMap", Load<Texture2D>(Root + "Textures/" + l.Normal + ".png"));
            m.SetTexture("_RoughMap", Load<Texture2D>(Root + "Textures/" + l.Rough + ".png"));
            m.SetColor("_BaseColor", new Color(1.04f, 0.93f, 0.9f)); // base grade; the shader does the warm shift
            m.SetColor("_SSSColor", new Color(1f, 0.42f, 0.28f)); m.SetFloat("_SSSStrength", 0.6f); m.SetFloat("_SSSWrap", 0.65f); m.SetFloat("_Warm", 0.7f); m.SetFloat("_Sat", 0.85f); m.SetFloat("_SpecSoft", 0.3f); m.SetFloat("_AmbSSS", 0.35f); m.SetFloat("_Smoothness", 0.36f);
        });

        private static Material Hair(Color tint, Shader lit) => MakeMat("Hair_" + ColorUtility.ToHtmlStringRGB(tint), lit, m =>
        {
            m.SetTexture("_BaseMap", Load<Texture2D>(Root + "Textures/T_Hair_1_BaseColor.png"));
            m.SetTexture("_BumpMap", Load<Texture2D>(Root + "Textures/T_Hair_1_Normal.png"));
            m.EnableKeyword("_NORMALMAP");
            m.SetColor("_BaseColor", tint * 1.25f);
            m.SetFloat("_Smoothness", 0.42f); m.SetFloat("_Metallic", 0f);
        });

        public const string GearDir = "Assets/_Project/Art/Own/RiderGear/";

        /// <summary>Per-seat hat, backpack, straps and boots (Tools/blender/make_rider_gear.py, built in the body's T-pose space): rigid on the head / chest bone so each rider reads apart at a glance.</summary>
        private static void AddGear(int look, GameObject go, Animator animator, Shader lit)
        {
            int i = Mathf.Abs(look) % Looks.Length;
            var src = Load<GameObject>(GearDir + "RiderGear_" + i + ".fbx");
            if (src == null || animator == null) return;
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
            if (head == null || chest == null) return;
            GameObject gear = Object.Instantiate(src);
            foreach (MeshRenderer r in gear.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] slots = r.sharedMaterials;
                for (int k = 0; k < slots.Length; k++) slots[k] = GearMaterial(slots[k] != null ? slots[k].name : "", i, lit);
                r.sharedMaterials = slots;
                Transform bone = r.name.StartsWith("HeadGear") ? head
                    : r.name.StartsWith("Boot") ? animator.GetBoneTransform(r.name.StartsWith("Boot_l") ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot) : chest;
                r.transform.SetParent(bone != null ? bone : chest, true);
            }
            Object.DestroyImmediate(gear);
        }

        private static Material GearMaterial(string slot, int look, Shader lit)
        {
            Color c; string name;
            if (slot.StartsWith("Gear_Accent")) { c = RealisticRider.Accent(look); name = "Gear_Accent" + look; }
            else if (slot.StartsWith("Gear_Canvas")) { c = new Color(0.62f, 0.50f, 0.31f); name = "Gear_Canvas"; }
            else if (slot.StartsWith("Gear_Straw")) { c = new Color(0.90f, 0.72f, 0.34f); name = "Gear_Straw"; }
            else if (slot.StartsWith("Gear_White")) { c = new Color(0.92f, 0.90f, 0.84f); name = "Gear_White"; }
            else if (slot.StartsWith("Gear_Leather")) { c = new Color(0.43f, 0.27f, 0.13f); name = "Gear_Leather"; }
            else { c = new Color(0.17f, 0.13f, 0.11f); name = "Gear_Dark"; }
            return MakeMat(name, lit, m => { m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.2f); m.SetFloat("_Metallic", 0f); });
        }

        /// <summary>Instantiates one look standing on the parent's origin, <paramref name="height"/> metres tall. Returns the character root (carries the humanoid Animator) or null.</summary>
        public static GameObject Spawn(int look, Transform parent, float height)
        {
            Look l = Looks[Mathf.Abs(look) % Looks.Length];
            var src = Load<GameObject>(Root + l.Body + ".fbx");
            Shader skin = Shader.Find("FragileCargo/CharacterSkin"), lit = Shader.Find("Universal Render Pipeline/Lit");
            if (src == null || skin == null || lit == null) return null;
            GameObject go = Object.Instantiate(src);
            go.name = "Rider_" + l.Skin;
            Material skinMat = Skin(l, skin), hairMat = Hair(l.HairTint, lit);
            Material eyeMat = MakeMat("Eyes", lit, m =>
            {
                m.SetTexture("_BaseMap", Load<Texture2D>(Root + "Textures/T_Eye_Brown.png"));
                m.SetTexture("_BumpMap", Load<Texture2D>(Root + "Textures/T_Eye_Normal.png")); m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Smoothness", 0.85f);
            });
            Material browMat = Hair(l.HairTint * 0.7f, lit);
            foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                r.sharedMaterial = r.name.StartsWith("Eyebrows") ? browMat : r.name == "Eyes" ? eyeMat : skinMat;

            Animator animator = go.GetComponent<Animator>();
            Transform head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head != null)
                foreach (string h in l.Hair)
                {
                    var hairSrc = Load<GameObject>(Root + "Hair/" + h + ".fbx");
                    if (hairSrc == null) continue;
                    GameObject hair = Object.Instantiate(hairSrc);
                    hair.name = h;
                    foreach (Renderer hr in hair.GetComponentsInChildren<Renderer>(true)) hr.sharedMaterial = h == "Hair_Beard" ? browMat : hairMat;
                    hair.transform.SetParent(head, true); // T-pose, identity at the root: keeps its place on the head
                }

            AddGear(look, go, animator, lit);

            Bounds b = default; bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            float scale = height / Mathf.Max(0.5f, b.size.y);
            go.transform.localScale = Vector3.one * scale;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(-b.center.x * scale, -b.min.y * scale, -b.center.z * scale);
            go.AddComponent<RealisticRider>().VariantOverride = Mathf.Abs(look) % Looks.Length;
            return go;
        }
    }
}
