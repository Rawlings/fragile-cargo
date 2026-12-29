using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Gives a flat ground slab a grass look at runtime: metre-scaled UVs (so every slab, whatever its size, tiles at the same density) and a small
    /// procedural, seamlessly tiling grass texture (two octaves of value noise plus light flecks). Nothing is saved into the scene or any asset.
    /// Visual only; skipped without a graphics device. Put it on a cube-mesh slab.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GroundDetail : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] private float _tileMetres = 4f;
        [SerializeField, Range(0f, 1f)] private float _variation = 0.35f;

        private static Texture2D _texture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _texture = null;

        private Mesh _mesh;
        private Material _material;

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var filter = GetComponent<MeshFilter>();
            var renderer = GetComponent<MeshRenderer>();
            if (filter.sharedMesh == null || renderer.sharedMaterial == null) return;

            Mesh mesh = Instantiate(filter.sharedMesh);
            mesh.name = "Ground slab";
            _mesh = mesh;
            Vector3[] vertices = mesh.vertices;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 world = transform.TransformPoint(vertices[i]);
                uv[i] = new Vector2(world.x, world.z) / _tileMetres;
            }

            mesh.uv = uv;
            filter.sharedMesh = mesh;

            Material material = renderer.material; // an instance: the shared asset is left alone
            _material = material;
            if (_texture == null) _texture = MakeGrass(_variation);
            material.SetTexture("_BaseMap", _texture);
            material.mainTexture = _texture;
        }

        private static Texture2D MakeGrass(float variation)
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "Grass (procedural)",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float broad = ArtShapes.TileableNoise(u, v, 6, 11);
                    float mid = ArtShapes.TileableNoise(u, v, 24, 23);
                    float fine = ArtShapes.TileableNoise(u, v, 96, 37);
                    float n = broad * 0.5f + mid * 0.3f + fine * 0.2f;
                    float shade = 1f + (n - 0.5f) * 2f * variation;
                    float fleck = ArtShapes.Hash01(x, y, 5) > 0.985f ? 0.18f : 0f; // lighter grass tips
                    byte r = Channel(shade * 0.96f + fleck), g = Channel(shade * 1.02f + fleck), b = Channel(shade * 0.85f);
                    pixels[y * size + x] = new Color32(r, g, b, 255);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }

        private static byte Channel(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f * 0.82f), 0, 255);
    }
}
