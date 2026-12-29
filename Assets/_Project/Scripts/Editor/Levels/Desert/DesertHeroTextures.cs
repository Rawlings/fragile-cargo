using System.IO;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Plain carved-sandstone grain for the sculpted statues (sphinx, colossus): no block courses (they cut across a carved body), just fine pitting, soft wavy laminations and a few weathering
    /// blotches, tileable, 256 px = 6 m. Generated PNGs live in Art/Desert/Textures (generated, not committed) like <see cref="DesertSandstoneTextures"/>.
    /// </summary>
    internal static class DesertHeroTextures
    {
        private const string Dir = "Assets/_Project/Art/Desert/Textures";
        private static Texture2D _d, _n;

        internal static Texture2D Albedo() { Ensure(); return _d; }
        internal static Texture2D Normal() { Ensure(); return _n; }

        private static void Ensure()
        {
            if (_d != null && _n != null) return;
            string dp = Dir + "/Sandstone_Carved_D.png", np = Dir + "/Sandstone_Carved_N.png";
            if (!File.Exists(dp) || !File.Exists(np)) { Directory.CreateDirectory(Dir); Generate(dp, np); }
            _d = AssetDatabase.LoadAssetAtPath<Texture2D>(dp); _n = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / (float)0x1000000; }
        }

        private static int Mod(int a, int m) => ((a % m) + m) % m;

        private static float VNoise(float x, float y, int p, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(Mod(x0, p), Mod(y0, p), seed), b = Hash(Mod(x0 + 1, p), Mod(y0, p), seed), c = Hash(Mod(x0, p), Mod(y0 + 1, p), seed), d = Hash(Mod(x0 + 1, p), Mod(y0 + 1, p), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float u, float v, int cells, int oct, int seed)
        {
            float a = 0.5f, s = 0f, t = 0f;
            for (int o = 0; o < oct; o++) { s += a * VNoise(u * cells, v * cells, cells, seed + o); t += a; cells *= 2; a *= 0.5f; }
            return s / t;
        }

        private static void Generate(string dp, string np)
        {
            const int N = 256;
            var h = new float[N * N]; var px = new Color[N * N];
            Color light = new Color(0.86f, 0.72f, 0.55f), dark = new Color(0.66f, 0.52f, 0.38f), dust = new Color(0.93f, 0.82f, 0.64f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float lam = 0.5f + 0.5f * Mathf.Sin((v + 0.06f * Fbm(u, v, 4, 2, 5)) * Mathf.PI * 2f * 9f);          // wavy horizontal laminations
                    float grain = Fbm(u, v, 16, 4, 11), blot = Fbm(u, v, 3, 3, 23), pit = Mathf.Pow(Fbm(u, v, 48, 2, 31), 3f);
                    float t = Mathf.Clamp01(0.45f + 0.25f * (lam - 0.5f) + 0.5f * (blot - 0.5f) + 0.3f * (grain - 0.5f) - 0.7f * pit);
                    px[y * N + x] = Color.Lerp(Color.Lerp(dark, light, t), dust, 0.18f * Mathf.Clamp01(blot * 2f - 0.6f));
                    h[y * N + x] = 0.5f * grain + 0.3f * lam - 0.9f * pit;
                }

            var nrm = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = h[y * N + (x + 1) % N] - h[y * N + (x + N - 1) % N], dy = h[((y + 1) % N) * N + x] - h[((y + N - 1) % N) * N + x];
                    var n = new Vector3(-dx * 3.2f, -dy * 3.2f, 1f).normalized;
                    nrm[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }

            Write(dp, px, N, false); Write(np, nrm, N, true);
        }

        private static void Write(string path, Color[] px, int n, bool normal)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels(px); File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; imp.sRGBTexture = !normal;
            imp.wrapMode = TextureWrapMode.Repeat; imp.filterMode = FilterMode.Trilinear; imp.anisoLevel = 8; imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
    }
}
