using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Holder for the Blender-built cargo models (Tools/blender/props_trailer_cargo.py): trailer body, fragile crate, hand-over package. The scene builder assigns the three
    /// references (they live under Art/Own/, not Resources); Awake publishes them to statics so every art builder (TrailerBodyArt, PackageArt) finds them. In the Editor
    /// (look harnesses, builders that create art without this component) the models are loaded straight from the asset database. Null model or env <c>FC_CODE_CARGO=1</c>
    /// = the code-built art is used instead (kept as fallback). Materials are mapped by ROLE name onto the same textured art materials the code path used.
    /// </summary>
    public sealed class OwnCargoModels : MonoBehaviour
    {
        public const string TrailerPath = "Assets/_Project/Art/Own/Vehicles/Trailer/Own_Vehicle_Trailer.fbx";
        public const string CratePath = "Assets/_Project/Art/Own/Cargo/Own_Prop_FragileCrate.fbx";
        public const string PackagePath = "Assets/_Project/Art/Own/Cargo/Own_Prop_Package.fbx";

        [SerializeField] private GameObject _trailer;
        [SerializeField] private GameObject _crate;
        [SerializeField] private GameObject _package;

        private static GameObject s_trailer, s_crate, s_package;
        /// <summary>Yaw (deg) that turns the imported Own_Vehicle_Trailer back to its authored frame (headboard +z, coupler +z); guarded by RigCollisionAudit.</summary>
        internal const float TrailerImportYaw = 180f;
        private static readonly Vector3 CrateAuthored = new Vector3(1.5f, 0.95f, 0.66f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_trailer = s_crate = s_package = null; }

        public void Assign(GameObject trailer, GameObject crate, GameObject package) { _trailer = trailer; _crate = crate; _package = package; Register(); }
        private void Awake() => Register();

        /// <summary>Publish this holder's models (also called by TrailerBodyArt in case it wakes before this component).</summary>
        public void Register()
        {
            if (_trailer != null) s_trailer = _trailer;
            if (_crate != null) s_crate = _crate;
            if (_package != null) s_package = _package;
        }

        private static bool Disabled => System.Environment.GetEnvironmentVariable("FC_CODE_CARGO") == "1";

        private static GameObject Get(ref GameObject cache, string editorPath)
        {
            if (Disabled) return null;
            if (cache != null) return cache;
#if UNITY_EDITOR
            cache = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(editorPath);
#endif
            return cache;
        }

        internal static bool CrateAvailable => Get(ref s_crate, CratePath) != null;

        private static Transform Spawn(GameObject model, Transform parent, string name, Vector3 scale)
        {
            var go = Object.Instantiate(model, parent, false);
            go.name = name;
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = scale;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            return go.transform;
        }

        private static void Map(Transform root, System.Func<string, Material> pick)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] m = r.sharedMaterials;
                for (int i = 0; i < m.Length; i++)
                {
                    Material mapped = pick(m[i] != null ? m[i].name : "");
                    if (mapped != null) m[i] = mapped;
                }
                r.sharedMaterials = m;
            }
        }

        private static bool Is(string n, string role) => n.StartsWith(role, System.StringComparison.Ordinal) && (n.Length == role.Length || !char.IsLetter(n[role.Length]));

        /// <summary>Instantiates the Blender trailer (art-root space of TrailerBodyArt: ground y 0, deck top 0.9, no wheels) under <paramref name="root"/>.</summary>
        internal static bool TryTrailer(Transform root, Color paintColour)
        {
            GameObject model = Get(ref s_trailer, TrailerPath);
            if (model == null) return false;
            Transform t = Spawn(model, root, "OwnTrailer", Vector3.one);
            // The FBX imports turned 180 deg about Y (Blender forward -Z export): its drawbar pointed away from the bus and its tail overhang sat on the bus side, so the walkable
            // deck did not match the colliders (found by RigCollisionAudit). The model is authored with the headboard at +z, so turn it back.
            t.localRotation = Quaternion.Euler(0f, TrailerImportYaw, 0f);
            Material paint = ArtMaterials.Enamel(new Color(paintColour.r * 0.78f, paintColour.g * 0.80f, paintColour.b * 0.80f), 0.66f, 0.06f);
            Material planks = ArtMaterials.Textured(ArtTextures.Planks(false), new Color(2.0f, 1.75f, 1.5f), 0.18f, 0f);
            Material boards = ArtMaterials.Textured(ArtTextures.Planks(true), new Color(1.9f, 1.6f, 1.3f), 0.18f, 0f);
            Material steel = ArtMaterials.Textured(ArtTextures.Steel(), Color.white, 0.42f, 0.7f);
            Material dark = ProcMesh.Flat(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f);
            Material rubber = ProcMesh.Flat(new Color(0.07f, 0.07f, 0.075f), 0.25f, 0f);
            Material chrome = ProcMesh.Flat(new Color(0.86f, 0.88f, 0.92f), 0.95f, 1f);
            Material canvas = ArtMaterials.Textured(ArtTextures.Canvas(), Color.white, 0.1f, 0f);
            Material mud = ArtMaterials.Textured(ArtTextures.Mud(), new Color(0.30f, 0.24f, 0.19f), 0.3f, 0f);
            Material tail = ArtMaterials.Glow("Car tail lamp", new Color(0.9f, 0.05f, 0.04f), 1.2f);
            Material amber = ArtMaterials.Glow("Car indicator", new Color(1f, 0.55f, 0.05f), 1.0f);
            Material rust = ProcMesh.Flat(new Color(0.40f, 0.19f, 0.08f), 0.08f, 0.1f);
            Material jerry = ProcMesh.Flat(new Color(0.34f, 0.40f, 0.20f), 0.35f, 0.1f);
            Material plate = ProcMesh.Flat(new Color(0.85f, 0.82f, 0.70f), 0.3f, 0f);
            Map(t, n => Is(n, "Paint") ? paint : Is(n, "Planks") ? planks : Is(n, "Boards") ? boards : Is(n, "Steel") ? steel : Is(n, "Dark") ? dark : Is(n, "Rubber") ? rubber
                : Is(n, "Chrome") ? chrome : Is(n, "Canvas") ? canvas : Is(n, "Mud") ? mud : Is(n, "TailLamp") ? tail : Is(n, "Amber") ? amber : Is(n, "Rust") ? rust
                : Is(n, "Jerry") ? jerry : Is(n, "Plate") ? plate : null);
            return true;
        }

        private static Material[] _crateMats;

        /// <summary>Instantiates the Blender fragile crate scaled to <paramref name="size"/> (authored 1.5 x 0.95 x 0.66, centred).</summary>
        internal static bool TryCrate(Transform parent, Vector3 size)
        {
            GameObject model = Get(ref s_crate, CratePath);
            if (model == null) return false;
            Transform t = Spawn(model, parent, "OwnCrate", new Vector3(size.x / CrateAuthored.x, size.y / CrateAuthored.y, size.z / CrateAuthored.z));
            Material ply = ArtMaterials.Textured(ArtTextures.CrateSlats(), Color.white, 0.2f, 0f);
            Material batten = ProcMesh.Flat(new Color(0.80f, 0.09f, 0.06f), 0.3f, 0f);
            Material cap = ProcMesh.Flat(new Color(0.85f, 0.10f, 0.07f), 0.4f, 0.1f);
            Material strap = ArtMaterials.Textured(ArtTextures.Canvas(), new Color(1.3f, 0.75f, 0.35f), 0.15f, 0f);
            Material steel = ProcMesh.Flat(new Color(0.75f, 0.77f, 0.80f), 0.75f, 0.9f);
            Material fragile = ArtMaterials.Textured(ArtTextures.Label("fragile", "FRAGILE", new Color(0.85f, 0.08f, 0.06f), new Color(0.75f, 0.05f, 0.04f)), Color.white, 0.1f, 0f);
            Material upside = ArtMaterials.Textured(ArtTextures.Label("up", "THIS UP", new Color(0.12f, 0.12f, 0.14f), new Color(0.1f, 0.1f, 0.12f)), Color.white, 0.1f, 0f);
            Material dark = ProcMesh.Flat(new Color(0.10f, 0.06f, 0.05f), 0.2f, 0f);
            Material rope = ArtMaterials.Tint(new Color(0.62f, 0.52f, 0.34f));
            Material tag = ProcMesh.Flat(new Color(0.80f, 0.70f, 0.45f), 0.2f, 0f);
            Map(t, n => Is(n, "Ply") ? ply : Is(n, "Batten") ? batten : Is(n, "Cap") ? cap : Is(n, "Strap") ? strap : Is(n, "Steel") ? steel : Is(n, "LabelFragile") ? fragile
                : Is(n, "LabelUp") ? upside : Is(n, "Dark") ? dark : Is(n, "Rope") ? rope : Is(n, "Tag") ? tag : null);
            return true;
        }

        /// <summary>Instantiates the Blender package box under <paramref name="parent"/>, painted in the camp colour of <paramref name="camp"/>. Label faces -Z.</summary>
        internal static bool TryPackage(Transform parent, int camp, Color paint)
        {
            GameObject model = Get(ref s_package, PackagePath);
            if (model == null) return false;
            Transform t = Spawn(model, parent, "OwnPackage", Vector3.one);
            Material body = ProcMesh.Flat(paint, 0.35f, 0f);
            Material post = ProcMesh.Flat(new Color(paint.r * 0.35f, paint.g * 0.35f, paint.b * 0.35f), 0.3f, 0f);
            Material band = ProcMesh.Flat(new Color(0.96f, 0.92f, 0.78f), 0.2f, 0f);
            Material label = ArtMaterials.Textured(ArtTextures.Label("pkg" + camp, "PACKAGE", new Color(0.96f, 0.92f, 0.78f), new Color(0.1f, 0.07f, 0.05f)), Color.white, 0.1f, 0f);
            Material stencil = ArtMaterials.Textured(ArtTextures.Label("pkgup" + camp, "THIS WAY UP", paint, new Color(0.1f, 0.07f, 0.05f)), Color.white, 0.1f, 0f);
            Material steel = ProcMesh.Flat(new Color(0.75f, 0.77f, 0.80f), 0.75f, 0.9f);
            Material rope = ArtMaterials.Tint(new Color(0.62f, 0.52f, 0.34f));
            Material tag = ProcMesh.Flat(new Color(0.80f, 0.70f, 0.45f), 0.2f, 0f);
            Map(t, n => Is(n, "Paint") ? body : Is(n, "Post") ? post : Is(n, "Band") ? band : Is(n, "LabelPkg") ? label : Is(n, "LabelUp") ? stencil : Is(n, "Steel") ? steel
                : Is(n, "Rope") ? rope : Is(n, "Tag") ? tag : null);
            return true;
        }
    }
}
