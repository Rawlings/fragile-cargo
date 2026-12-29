using System.Collections.Generic;
using FragileCargo.Core;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Realism pass for the Synty character looks (sits on a look's root, the object with the Animator): welded smooth normals (the stock low-poly mesh is faceted), a URP Lit
    /// material per look with a per-player clothing colour (hue-shifted atlas that spares skin tones), a woven-cloth detail normal, and a soft contact shadow under the feet
    /// while standing. Runs in OnEnable so it applies each time the look is shown. Visual only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RiderDress : MonoBehaviour
    {
        // hue shift per rider seat: three distinct outfits plus the unchanged driver look (seat 3)
        private static readonly float[] SeatHue = { 0.55f, 0.28f, 0.80f, 0f };

        private static readonly Dictionary<Mesh, Mesh> Smoothed = new Dictionary<Mesh, Mesh>();
        private static readonly Dictionary<(Texture, int), Material> Mats = new Dictionary<(Texture, int), Material>();
        private static Texture2D _blob;
        private static Material _blobMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Smoothed.Clear(); Mats.Clear(); _blob = null; _blobMat = null; }

        private Transform _shadow;
        private Animator _anim;
        private static readonly int SeatedId = Animator.StringToHash("Seated");
        private int _appliedVariant = -1;

        private void OnEnable()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var support = GetComponentInParent<IRiderIdentity>();
            int variant = support != null ? Mathf.Abs(support.RiderIndex) % SeatHue.Length : 3;
            if (variant != _appliedVariant) { if (GetComponent<RealisticRider>() == null) Apply(variant); _appliedVariant = variant; } // realistic avatars keep their own skin/hair materials
            if (_anim == null) _anim = GetComponent<Animator>();
            if (_shadow == null) _shadow = MakeShadow();
        }

        private void LateUpdate()
        {
            if (_shadow != null && _anim != null) { bool show = !_anim.GetBool(SeatedId); if (_shadow.gameObject.activeSelf != show) _shadow.gameObject.SetActive(show); }
        }

        private void Apply(int variant)
        {
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.sharedMesh != null) r.sharedMesh = Smooth(r.sharedMesh);
                Material[] src = r.sharedMaterials;
                var dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++) dst[i] = Dressed(src[i], variant);
                r.sharedMaterials = dst;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        /// <summary>A copy of the mesh whose normals are averaged across coincident vertices (faces within ~70 degrees), so the body reads rounded rather than faceted.</summary>
        internal static Mesh Smooth(Mesh src)
        {
            if (Smoothed.TryGetValue(src, out Mesh cached) && cached != null) return cached;
            if (src.name.EndsWith(" smooth")) return src;
            Mesh m = Object.Instantiate(src);
            m.name = src.name + " smooth";
            Vector3[] p = m.vertices, n = m.normals;
            if (n == null || n.Length != p.Length) { m.RecalculateNormals(); n = m.normals; }
            var groups = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < p.Length; i++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(p[i].x * 2000f), Mathf.RoundToInt(p[i].y * 2000f), Mathf.RoundToInt(p[i].z * 2000f));
                if (!groups.TryGetValue(key, out List<int> g)) groups[key] = g = new List<int>(4);
                g.Add(i);
            }
            var outN = new Vector3[n.Length];
            foreach (List<int> g in groups.Values)
                foreach (int i in g)
                {
                    Vector3 sum = Vector3.zero;
                    foreach (int j in g) if (Vector3.Dot(n[i], n[j]) > 0.34f) sum += n[j];
                    outN[i] = sum.sqrMagnitude > 1e-8f ? sum.normalized : n[i];
                }
            m.normals = outN;
            m.RecalculateTangents();
            Smoothed[src] = m;
            return m;
        }

        private static Material Dressed(Material src, int variant)
        {
            if (src == null) return null;
            Texture atlas = src.mainTexture;
            if (atlas == null) return src;
            var key = (atlas, variant);
            if (Mats.TryGetValue(key, out Material cached) && cached != null) return cached;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return src;
            var m = new Material(lit) { name = "Rider " + atlas.name + " v" + variant, hideFlags = HideFlags.HideAndDontSave };
            Texture2D tex = HueShifted(atlas, SeatHue[variant]);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", new Color(0.30f, 0.28f, 0.27f)); m.EnableKeyword("_EMISSION"); // soft self-fill so shaded sides keep the cloth colour (stands in for the Synty shader's lift)
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetFloat("_Smoothness", 0.22f);
            m.SetFloat("_Metallic", 0f);
            // woven-cloth micro relief across the atlas (fine at this tiling: reads as cloth weave on the dress, just a matte grain on skin)
            Texture2D weave = ArtTextures.NormalFrom(ArtTextures.Fabric(), 3.5f);
            if (weave != null)
            {
                m.SetTexture("_BumpMap", weave);
                m.SetTextureScale("_BumpMap", new Vector2(14f, 14f));
                m.SetFloat("_BumpScale", 0.55f);
                m.EnableKeyword("_NORMALMAP");
            }
            Mats[key] = m;
            return m;
        }

        private static Texture2D HueShifted(Texture src, float shift)
        {
            int w = Mathf.Min(src.width, 256), h = Mathf.Min(src.height, 256);
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = src.name + " hue", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                Color.RGBToHSV(px[i], out float hh, out float s, out float v);
                bool skin = hh < 0.11f && s > 0.12f && s < 0.60f && v > 0.40f;
                bool grey = s < 0.22f;
                if (shift > 0f && !skin && !grey) hh = Mathf.Repeat(hh + shift, 1f);
                // the Synty shader brightens and saturates the atlas; plain Lit does not, so lift it back
                px[i] = Color.HSVToRGB(hh, Mathf.Clamp01(s * (skin ? 1.0f : 1.25f)), Mathf.Clamp01(v * (skin ? 1.12f : 1.3f)));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        private Transform MakeShadow()
        {
            if (_blobMat == null)
            {
                if (_blob == null)
                {
                    const int n = 64;
                    _blob = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                    var px = new Color32[n * n];
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            float d = Mathf.Sqrt(Mathf.Pow((x + 0.5f) / n - 0.5f, 2f) + Mathf.Pow((y + 0.5f) / n - 0.5f, 2f)) * 2f;
                            px[y * n + x] = new Color32(0, 0, 0, (byte)(255f * 0.7f * Mathf.Pow(Mathf.Clamp01(1f - d), 1.3f)));
                        }
                    _blob.SetPixels32(px); _blob.Apply();
                }
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) return null;
                _blobMat = new Material(sh) { name = "Rider contact shadow", hideFlags = HideFlags.HideAndDontSave, renderQueue = 2450 };
                _blobMat.SetTexture("_BaseMap", _blob);
                _blobMat.SetFloat("_Surface", 1f); _blobMat.SetFloat("_Blend", 0f);
                _blobMat.SetOverrideTag("RenderType", "Transparent");
                _blobMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _blobMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _blobMat.SetFloat("_ZWrite", 0f);
                _blobMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _blobMat.SetColor("_BaseColor", Color.white);
            }
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "ContactShadow";
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            quad.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            quad.transform.localScale = Vector3.one * (1.1f / Mathf.Max(0.01f, transform.lossyScale.x)) ;
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _blobMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return quad.transform;
        }
    }
}
