using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// A flat, animated river surface built at runtime: a grid with per-vertex shore fade and foam (the FragileCargoWater shader reads vertex colour:
    /// r = 1 - foam, a = opacity). Used for the creeks (full water body, sky-tinted, no mirror camera) and as the foam fringe along the big river's banks
    /// (the river itself is a <see cref="WaterReflection"/> sheet). Visual only: no collider, nothing replicated. The object's local x is the flow axis,
    /// local z the width, the surface sits at the object's y.
    /// </summary>
    public sealed class RiverWater : MonoBehaviour
    {
        [SerializeField] private Vector2 _size = new Vector2(100f, 12f);
        [SerializeField, Min(0.5f)] private float _cell = 2f;
        [SerializeField, Min(0f)] private float _fadeEnds = 12f;
        [SerializeField, Min(0f)] private float _fadeSides = 1.2f;
        [SerializeField, Min(0.1f)] private float _foamWidth = 1.8f;
        [SerializeField, Range(0f, 1f)] private float _foamStrength = 0.8f;
        [Tooltip("When > 0 the bank fade/foam only applies beyond this |x| (the harbour basin in the middle has quay walls, no shore).")]
        [SerializeField] private float _coreHalfX;
        [Tooltip("Draw only the foam fringe (alpha 0 elsewhere) instead of a water body.")]
        [SerializeField] private bool _foamOnly;
        [SerializeField] private Vector2 _flow = new Vector2(0.5f, 0f);
        [SerializeField] private Material _template;

        private Mesh _mesh;
        private Material _material;

        public void Configure(Vector2 size, float fadeEnds, float fadeSides, float coreHalfX, bool foamOnly, Vector2 flow, Material template)
        {
            _size = size;
            _fadeEnds = fadeEnds;
            _fadeSides = fadeSides;
            _coreHalfX = coreHalfX;
            _foamOnly = foamOnly;
            _flow = flow;
            _template = template;
        }

        private void Awake()
        {
            Prepare();
        }

        /// <summary>Builds the surface; Awake does it in the player, the editor look tool calls it by hand.</summary>
        public void Prepare()
        {
            if (_mesh != null) return;
            if (!Application.isPlaying)
            {
                // Editor look tool: hidden surfaces left by an earlier domain reload would stack up.
                for (int c = transform.childCount - 1; c >= 0; c--)
                {
                    Transform child = transform.GetChild(c);
                    if (child.gameObject.hideFlags == HideFlags.HideAndDontSave && child.name.StartsWith("River")) DestroyImmediate(child.gameObject);
                }
            }

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Shader shader = Resources.Load<Shader>("Shaders/FragileCargoWater");
            if (_template == null && shader == null) return;
            _material = _template != null ? new Material(_template) : new Material(shader);
            _material.name = "River (runtime)";
            _material.SetFloat("_Mirror", 0f);
            _material.SetFloat("_VertexColor", 1f);
            _material.SetFloat("_FoamOnly", _foamOnly ? 1f : 0f);
            _material.SetVector("_Flow", new Vector4(_flow.x, _flow.y, 0f, 0f));
            _mesh = Build();
            var go = new GameObject(_foamOnly ? "RiverFoam" : "RiverSurface");
            go.transform.SetParent(transform, false);
            if (!Application.isPlaying) go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void OnEnable()
        {
            FragileCargo.Game.WaterDepthRequest.Acquire();
        }

        private void OnDisable()
        {
            FragileCargo.Game.WaterDepthRequest.Release();
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }

        private Mesh Build()
        {
            int nx = Mathf.Max(2, Mathf.CeilToInt(_size.x / _cell)), nz = Mathf.Max(2, Mathf.CeilToInt(_size.y / _cell));
            // Side vertices of the grid are denser so the bank fade has a few rows to work with.
            int vx = nx + 1, vz = nz + 1;
            var verts = new Vector3[vx * vz];
            var cols = new Color[vx * vz];
            var foamAt = new float[vx * vz];
            float hx = _size.x * 0.5f, hz = _size.y * 0.5f;
            for (int iz = 0; iz < vz; iz++)
            {
                float z = -hz + _size.y * iz / nz;
                for (int ix = 0; ix < vx; ix++)
                {
                    float x = -hx + _size.x * ix / nx;
                    float dEnd = Mathf.Min(hx - Mathf.Abs(x), 1e6f);
                    float dSide = hz - Mathf.Abs(z);
                    float w = _coreHalfX > 0f ? Mathf.Clamp01((Mathf.Abs(x) - _coreHalfX) / 6f) : 1f;
                    float side = Mathf.Lerp(1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dSide / Mathf.Max(0.01f, _fadeSides))), w);
                    float end = _fadeEnds > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dEnd / _fadeEnds)) : 1f;
                    float foam = (1f - Mathf.Clamp01(dSide / _foamWidth)) * _foamStrength * w;
                    float a = _foamOnly ? Mathf.Clamp01(foam * 1.4f) * Mathf.Max(end, 0f) : side * end;
                    int i = iz * vx + ix;
                    verts[i] = new Vector3(x, _foamOnly ? 0.03f : 0f, z);
                    cols[i] = new Color(1f - foam, 1f, 1f, a);
                    foamAt[i] = _foamOnly ? a : 1f;
                }
            }

            var tris = new System.Collections.Generic.List<int>(nx * nz * 6);
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    int i0 = iz * vx + ix, i1 = i0 + 1, i2 = i0 + vx, i3 = i2 + 1;
                    if (_foamOnly && foamAt[i0] <= 0f && foamAt[i1] <= 0f && foamAt[i2] <= 0f && foamAt[i3] <= 0f) continue;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = "RiverSurface", indexFormat = verts.Length > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.SetTriangles(tris, 0);
            mesh.normals = NormalsUp(verts.Length);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3[] NormalsUp(int n)
        {
            var a = new Vector3[n];
            for (int i = 0; i < n; i++) a[i] = Vector3.up;
            return a;
        }
    }
}
