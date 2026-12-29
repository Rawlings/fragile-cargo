using System.Collections.Generic;
using FragileCargo.Core;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Clothing for the realistic (Quaternius, CC0) rider avatar, which ships in underwear. Sits on the character root (the Animator object). At OnEnable it cuts shirt / trousers / boots shells out of the
    /// body mesh by dominant bone, pushes them out a centimetre along the normal, rebinds them to the same skeleton and dresses them in a per-seat colour from <see cref="IRiderIdentity"/>
    /// (same variant rule as <see cref="RiderDress"/>). Meshes are cached per source mesh; visual only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RealisticRider : MonoBehaviour
    {
        // one loud hue per seat (orange / blue / red / yellow), none of them jungle green; the hat and backpack (Tools/blender/make_rider_gear.py) repeat it
        private static readonly Color[] Shirt = { new Color(0.95f, 0.38f, 0.04f), new Color(0.06f, 0.30f, 0.82f), new Color(0.76f, 0.06f, 0.09f), new Color(0.96f, 0.70f, 0.05f) };
        private static readonly Color[] Trousers = { new Color(0.14f, 0.18f, 0.29f), new Color(0.66f, 0.55f, 0.36f), new Color(0.15f, 0.15f, 0.18f), new Color(0.22f, 0.32f, 0.52f) };

        /// <summary>The seat's identifying colour.</summary>
        public static Color Accent(int seat) => Shirt[Mathf.Abs(seat) % Shirt.Length];

        private static readonly Color Boots = new Color(0.14f, 0.10f, 0.08f);

        private enum Part { Shirt, Trousers, Boots }

        private static readonly Dictionary<(Mesh, Part), Mesh> Cache = new Dictionary<(Mesh, Part), Mesh>();
        private static readonly Dictionary<Color, Material> Mats = new Dictionary<Color, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Cache.Clear(); Mats.Clear(); }

        /// <summary>Outfit of this look (set by QuaterniusCharacters.Spawn and saved in the prefab); -1 = take the seat from <see cref="IRiderIdentity"/>.</summary>
        public int VariantOverride = -1;

        private bool _built;
        private static readonly int SeatedId = Animator.StringToHash("Seated");
        private Animator _animator;
        private Renderer[] _worn;
        private bool _wornShown = true;

        private void Start()
        {
            _animator = GetComponent<Animator>();
            var list = new List<Renderer>();
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.StartsWith("Pack") || r.name.StartsWith("Straps")) list.Add(r);
            _worn = list.ToArray();
        }

        private void LateUpdate()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null || _worn == null) return;
            bool show = !_animator.GetBool(SeatedId);
            if (show == _wornShown) return;
            _wornShown = show;
            foreach (Renderer r in _worn) if (r != null) r.forceRenderingOff = !show;
        }

        private void OnEnable()
        {
            if (_built || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var support = GetComponentInParent<IRiderIdentity>();
            // the look's own outfit (baked by the builder, so shirt, hat and pack always match); the seat number arrives after OnEnable on a networked spawn, which left everyone in seat 0's shirt
            int variant = VariantOverride >= 0 ? VariantOverride % 4 : support != null ? Mathf.Abs(support.RiderIndex) % 4 : 3;
            SkinnedMeshRenderer body = null;
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (body == null || r.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = r;
            if (body == null || body.sharedMesh == null || !body.sharedMesh.isReadable) return;
            _built = true;
            Add(body, Part.Shirt, Shirt[variant], 0.02f, "Shirt");
            Add(body, Part.Trousers, Trousers[variant], 0.012f, "Trousers");
            bool booted = false; // the Blender boots (rider gear) replace the foot-shaped shell
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true)) booted |= r.name.StartsWith("Boot");
            if (!booted) Add(body, Part.Boots, Boots, 0.016f, "Boots");
        }

        private void Add(SkinnedMeshRenderer body, Part part, Color colour, float inflate, string label)
        {
            if (!Cache.TryGetValue((body.sharedMesh, part), out Mesh m) || m == null)
            {
                m = Cut(body, part, inflate);
                Cache[(body.sharedMesh, part)] = m;
            }
            if (m == null) return;
            var go = new GameObject(label);
            go.transform.SetParent(body.transform.parent, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = m;
            r.bones = body.bones;
            r.rootBone = body.rootBone;
            r.localBounds = body.localBounds;
            r.sharedMaterial = ClothMaterial(colour, part == Part.Boots);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.updateWhenOffscreen = false;
        }

        /// <summary>Bind-pose joint position (mesh space) of the named bone, or null.</summary>
        private static Vector3? Joint(SkinnedMeshRenderer body, string name)
        {
            Transform[] bones = body.bones; Matrix4x4[] bp = body.sharedMesh.bindposes;
            for (int i = 0; i < bones.Length && i < bp.Length; i++)
                if (bones[i] != null && bones[i].name == name) return bp[i].inverse.MultiplyPoint3x4(Vector3.zero);
            return null;
        }

        /// <summary>Snaps a vertex that poked past the garment's cut planes onto them, so hems, cuffs and the neckline are straight lines instead of a triangle sawtooth.</summary>
        private static Vector3 ClampTo(Vector3 v, Part part, float hemY, float waistY, float bootTop, float neckY, float sleeveEnd, float h)
        {
            switch (part)
            {
                case Part.Shirt: v.z = Mathf.Clamp(v.z, hemY, Mathf.Abs(v.x) > 0.1f ? neckY + 0.06f * h : neckY); v.x = Mathf.Clamp(v.x, -sleeveEnd, sleeveEnd); break;
                case Part.Trousers: v.z = Mathf.Clamp(v.z, bootTop - 0.02f * h, waistY); break;
                default: v.z = Mathf.Min(v.z, bootTop); break;
            }
            return v;
        }

        private static Mesh Cut(SkinnedMeshRenderer body, Part part, float inflate)
        {
            Mesh src = body.sharedMesh;
            Vector3[] p = src.vertices, n = src.normals;
            BoneWeight[] w = src.boneWeights;
            int[] tris = src.triangles;
            if (w.Length != p.Length || n.Length != p.Length) return null;
            // Garments are cut with planes in the bind pose (T-pose) so hems, cuffs and sleeve ends are clean horizontal / vertical lines, not the ragged edge of bone-weight blends.
            float h = src.bounds.size.z; // FBX mesh space is Z-up (height on z, arms along x)
            Vector3? pel = Joint(body, "pelvis"), foot = Joint(body, "foot_l"), up = Joint(body, "upperarm_l"), low = Joint(body, "lowerarm_l"), neck = Joint(body, "neck_01");
            if (pel == null || foot == null || up == null || low == null) return null;
            float hemY = pel.Value.z - 0.005f * h, waistY = pel.Value.z + 0.05f * h;
            float bootTop = foot.Value.z + 0.075f * h;
            float neckY = neck != null ? neck.Value.z + 0.0f * h : src.bounds.max.z - 0.2f * h;
            float shoulder = Mathf.Abs(up.Value.x), sleeveEnd = shoulder + (Mathf.Abs(low.Value.x) - shoulder) * 0.5f;
            var inPart = new bool[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                Vector3 v = p[i];
                switch (part)
                {
                    case Part.Shirt: inPart[i] = v.z >= hemY && v.z <= (Mathf.Abs(v.x) > 0.1f ? neckY + 0.06f * h : neckY) && Mathf.Abs(v.x) <= sleeveEnd; break;
                    case Part.Trousers: inPart[i] = v.z >= bootTop - 0.02f * h && v.z <= waistY; break;
                    default: inPart[i] = v.z <= bootTop; break;
                }
            }
            var remap = new Dictionary<int, int>();
            var verts = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var bw = new List<BoneWeight>(); var idx = new List<int>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int c = (inPart[tris[t]] ? 1 : 0) + (inPart[tris[t + 1]] ? 1 : 0) + (inPart[tris[t + 2]] ? 1 : 0);
                if (c < 1) continue;
                for (int k = 0; k < 3; k++)
                {
                    int s = tris[t + k];
                    if (!remap.TryGetValue(s, out int d))
                    {
                        d = verts.Count; remap[s] = d;
                        verts.Add(ClampTo(p[s] + n[s] * inflate, part, hemY, waistY, bootTop, neckY, sleeveEnd, h));
                        nrm.Add(n[s]);
                        uv.Add(new Vector2((p[s].x + p[s].y) * 2.2f, p[s].z * 2.2f)); // planar weave coordinates
                        bw.Add(w[s]);
                    }
                    idx.Add(d);
                }
            }
            if (idx.Count == 0) return null;
            var m = new Mesh { name = src.name + " " + part, hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(verts); m.SetNormals(nrm); m.SetUVs(0, uv); m.boneWeights = bw.ToArray(); m.bindposes = src.bindposes;
            m.SetTriangles(idx, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static Material ClothMaterial(Color c, bool leather)
        {
            if (Mats.TryGetValue(c, out Material cached) && cached != null) return cached;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return null;
            var m = new Material(lit) { name = "Rider cloth", hideFlags = HideFlags.HideAndDontSave };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", leather ? 0.38f : 0.16f);
            m.SetFloat("_Metallic", 0f);
            Texture2D weave = ArtTextures.NormalFrom(ArtTextures.Fabric(), leather ? 1.2f : 3.5f);
            if (weave != null)
            {
                m.SetTexture("_BumpMap", weave);
                m.SetFloat("_BumpScale", leather ? 0.25f : 0.14f);
                m.EnableKeyword("_NORMALMAP");
            }
            Mats[c] = m;
            return m;
        }
    }
}
