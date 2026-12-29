using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Procedural sandstone for the pyramid (no downloads, deterministic, tileable): ashlar block courses with chipped joints, pitting, laminations, weathering stains and a matching
    /// height-derived normal map; and a wall version (2:1) with a plaster band of CARVED hieroglyph-like glyphs. Both tile horizontally and vertically. Generated PNGs live in
    /// Art/Desert/Textures (generated, not committed). Blocks: 512 px = 6 m (6 courses of 1 m). Wall: 1024 x 512 px = 11 m x 5.5 m (5 courses of 1.1 m, the middle one is the glyph band).
    /// </summary>
    internal static class DesertSandstoneTextures
    {
        private const string Dir = "Assets/_Project/Art/Desert/Textures";

        private static readonly Color Light = new Color(0.80f, 0.66f, 0.50f), Dark = new Color(0.62f, 0.49f, 0.36f), Mortar = new Color(0.40f, 0.30f, 0.21f), Carve = new Color(0.26f, 0.17f, 0.10f), Dust = new Color(0.92f, 0.80f, 0.62f), Plaster = new Color(0.86f, 0.74f, 0.58f);

        internal static Texture2D Blocks() => Make("Sandstone_Blocks2", 512, 512, 6, false, false);
        internal static Texture2D BlocksNormal() => Make("Sandstone_Blocks2", 512, 512, 6, false, true);
        internal static Texture2D Wall() => Make("Sandstone_Wall2", 1024, 512, 5, true, false);
        internal static Texture2D WallNormal() => Make("Sandstone_Wall2", 1024, 512, 5, true, true);
        internal static Texture2D HieroglyphBand() => Wall();

        /// <summary>PYRFIX: seamless 256 px grey detail map (mid-grey = no change; URP detail albedo is x2) of slow weathering blotches plus long thin rain/wind streaks. Used as the Lit detail layer on the pyramid terraces and walls so far views keep tonal variation instead of reading as smooth plastic rings.</summary>
        internal static Texture2D Weather()
        {
            string p = Dir + "/Sandstone_Weather_D.png";
            if (!File.Exists(p))
            {
                Directory.CreateDirectory(Dir);
                const int n = 256; var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = x / (float)n, v = y / (float)n;
                        float blot = Fbm(u, v, 4, 4, 4, 77), streak = Fbm(u, v, 16, 2, 3, 91), grit = Fbm(u, v, 48, 48, 2, 5);
                        float g = 0.5f + (blot - 0.5f) * 0.7f + (streak - 0.5f) * 0.55f + (grit - 0.5f) * 0.18f;
                        g = Mathf.Clamp01(g);
                        px[y * n + x] = new Color(g, g * 0.97f, g * 0.92f, 1f);
                    }

                WritePng(p, px, n, n, false);
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        /// <summary>Applies the weathering detail layer to a Lit material; tile = world metres per repeat along u and v (given the mesh's UV scale in metres per UV unit).</summary>
        internal static void ApplyWeather(Material m, Vector2 uvMetres, Vector2 tileMetres, float strength = 1f)
        {
            m.SetTexture("_DetailAlbedoMap", Weather());
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(uvMetres.x / tileMetres.x, uvMetres.y / tileMetres.y));
            m.SetFloat("_DetailAlbedoMapScale", strength);
            m.EnableKeyword("_DETAIL_MULX2");
        }

        private static Texture2D Make(string name, int w, int h, int courses, bool glyphs, bool normal)
        {
            string dp = Dir + "/" + name + "_D.png", np = Dir + "/" + name + "_N.png";
            if (!File.Exists(dp) || !File.Exists(np))
            {
                Directory.CreateDirectory(Dir);
                Generate(dp, np, w, h, courses, glyphs);
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(normal ? np : dp);
        }

        private static void Generate(string dp, string np, int w, int h, int courses, bool glyphs)
        {
            var px = new Color[w * h]; var hgt = new float[w * h];
            int ch = h / courses, bandCourse = glyphs ? courses / 2 : -1;
            float[] bandMask = glyphs ? GlyphBand(w, h, ch, bandCourse) : null;
            for (int c = 0; c < courses; c++)
            {
                var rng = new System.Random(c * 131 + 7);
                bool band = c == bandCourse;
                int n = band ? 1 : (w >= 1024 ? 4 + rng.Next(0, 2) : 2 + rng.Next(0, 2));
                var cuts = new List<int>(); float shift = (float)rng.NextDouble() * w;
                for (int i = 0; i < n; i++) cuts.Add((int)((shift + (i + (rng.NextDouble() - 0.5) * 0.45) * w / n) % w));
                cuts.Sort();
                var bid = new int[w]; var dxm = new float[w];
                for (int x = 0; x < w; x++)
                {
                    int id = cuts.Count - 1; float dmin = 9999f;
                    for (int i = 0; i < cuts.Count; i++)
                    {
                        if (cuts[i] <= x) id = i;
                        float d = Mathf.Abs(x - cuts[i]); d = Mathf.Min(d, w - d); dmin = Mathf.Min(dmin, d);
                    }

                    bid[x] = id; dxm[x] = band ? 9999f : dmin;
                }

                for (int yIn = 0; yIn < ch; yIn++)
                {
                    int y = c * ch + yIn; float v = y / (float)h;
                    float dy = Mathf.Min(yIn, ch - 1 - yIn);
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w;
                        float wob = (Fbm(u, v, 10, 10, 3, 5) - 0.5f) * 10f;
                        float d = Mathf.Min(dxm[x], dy) + wob;
                        float e = Fbm(u, v, 24, 24, 3, 9), pit = Fbm(u, v, 70, 70, 2, 13);
                        float tone = Hash(c * 977 + bid[x] * 31, 3, 1);
                        Color col = Color.Lerp(Dark, Light, 0.15f + 0.75f * tone);
                        float lam = VNoise(u * 3f, v * 60f, 3, 60, 21);                       // thin horizontal laminations
                        col *= (0.86f + 0.28f * e) * (0.93f + 0.14f * lam);
                        col = Color.Lerp(col, col * new Color(1.04f, 0.98f, 0.9f), Fbm(u, v, 3, 3, 2, 31));   // slow patina drift
                        float t = yIn / (float)ch;
                        col *= 1f - 0.16f * (1f - Ss(0f, 0.3f, t));              // soot / damp stain at each block's foot
                        col = Color.Lerp(col, Dust, 0.2f * Ss(0.86f, 1f, t));     // dust on the top bed
                        float ht = Ss(2.5f, 9f, d) * (0.62f + 0.38f * e);
                        if (pit > 0.72f) { ht -= 0.25f * (pit - 0.72f) / 0.28f; col *= 0.9f; }
                        if (d < 2.5f)
                        {
                            col = Color.Lerp(Mortar, Dust * 0.7f, 0.25f * e); ht = 0f;
                        }
                        else col *= 0.62f + 0.38f * Ss(2.5f, 10f, d);            // occlusion in the joints

                        if (band)
                        {
                            col = Color.Lerp(col, Plaster, 0.4f); ht = 0.45f + 0.1f * e;
                            float m = bandMask[y * w + x];
                            if (m > 0f) { col = Color.Lerp(col, Carve, 0.8f * m); ht -= 0.55f * m; }
                        }

                        px[y * w + x] = new Color(col.r, col.g, col.b, 1f); hgt[y * w + x] = ht;
                    }
                }
            }

            WritePng(dp, px, w, h, false);
            var nm = new Color[w * h]; const float K = 3.2f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float hx = hgt[y * w + (x + 1) % w] - hgt[y * w + (x + w - 1) % w], hy = hgt[((y + 1) % h) * w + x] - hgt[((y + h - 1) % h) * w + x];
                    var nrm = new Vector3(-hx * K, -hy * K, 1f).normalized;
                    nm[y * w + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
                }

            WritePng(np, nm, w, h, true);
        }

        private static void WritePng(string path, Color[] px, int w, int h, bool normal)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = !normal;
            imp.wrapMode = TextureWrapMode.Repeat; imp.filterMode = FilterMode.Trilinear; imp.anisoLevel = 8; imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }

        // ---- tileable value noise ----
        private static float Hash(int x, int y, int seed)
        {
            unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / (float)0x1000000; }
        }

        /// <summary>GLSL smoothstep (Mathf.SmoothStep is a different thing: it eases between two values).</summary>
        private static float Ss(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

        private static int Mod(int a, int m) => ((a % m) + m) % m;

        private static float VNoise(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(Mod(x0, px), Mod(y0, py), seed), b = Hash(Mod(x0 + 1, px), Mod(y0, py), seed), c = Hash(Mod(x0, px), Mod(y0 + 1, py), seed), d = Hash(Mod(x0 + 1, px), Mod(y0 + 1, py), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Fractal value noise over the unit tile; cx,cy = lattice cells of the first octave (doubles per octave), so it wraps in both directions.</summary>
        private static float Fbm(float u, float v, int cx, int cy, int oct, int seed)
        {
            float a = 0.5f, s = 0f, tot = 0f;
            for (int o = 0; o < oct; o++) { s += a * VNoise(u * cx, v * cy, cx, cy, seed + o); tot += a; cx *= 2; cy *= 2; a *= 0.5f; }
            return s / tot;
        }

        // ---- glyph band mask (0..1), only the band course has non-zero values ----
        private static float[] GlyphBand(int w, int h, int ch, int course)
        {
            var mask = new float[w * h];
            int y0 = course * ch, cell = 64, glyphPx = 32;
            var rng = new System.Random(2026);
            for (int x = 0; x < w; x++)                                  // two frame ridges (carved lines) above and below the glyph row
                foreach (int yy in new[] { y0 + 9, y0 + 10, y0 + 11, y0 + ch - 12, y0 + ch - 11, y0 + ch - 10 }) mask[yy * w + x] = 1f;
            for (int ci = 0; ci < w / cell; ci++)
            {
                var g = new float[glyphPx * glyphPx];
                DrawGlyph(g, glyphPx, rng.Next(0, 6));
                int cx0 = ci * cell + cell / 2 - cell / 2, cy0 = y0 + ch / 2 - cell / 2 + 1;
                for (int yy = 0; yy < cell; yy++)
                    for (int xx = 0; xx < cell; xx++)
                    {
                        float gx = (xx + 0.5f) * glyphPx / cell - 0.5f, gy = (yy + 0.5f) * glyphPx / cell - 0.5f;
                        float m = Ss(0.25f, 0.65f, Bilinear(g, glyphPx, gx, gy));
                        int px = cx0 + xx, py = cy0 + yy;
                        if (m > 0f && py > y0 + 13 && py < y0 + ch - 13) mask[py * w + px % w] = Mathf.Max(mask[py * w + px % w], m);
                    }
            }

            return mask;
        }

        private static float Bilinear(float[] g, int n, float x, float y)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, n - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(y), 0, n - 1), x1 = Mathf.Min(x0 + 1, n - 1), y1 = Mathf.Min(y0 + 1, n - 1);
            float fx = Mathf.Clamp01(x - x0), fy = Mathf.Clamp01(y - y0);
            return Mathf.Lerp(Mathf.Lerp(g[y0 * n + x0], g[y0 * n + x1], fx), Mathf.Lerp(g[y1 * n + x0], g[y1 * n + x1], fx), fy);
        }

        private static void Dot(float[] g, int n, int x, int y, int r)
        {
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                    if (dx * dx + dy * dy <= r * r + 1) { int xx = x + dx, yy = y + dy; if (xx >= 0 && xx < n && yy >= 0 && yy < n) g[yy * n + xx] = 1f; }
        }

        private static void Line(float[] g, int n, int x0, int y0, int x1, int y1, int r = 1)
        {
            int k = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) + 1;
            for (int i = 0; i <= k; i++) Dot(g, n, Mathf.RoundToInt(Mathf.Lerp(x0, x1, i / (float)k)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, i / (float)k)), r);
        }

        /// <summary>Six stylised glyphs (eye, reed, water, ankh, bird, sun) on a 32 px local grid centred at (16, 16).</summary>
        private static void DrawGlyph(float[] g, int n, int kind)
        {
            int cx = n / 2, cy = n / 2;
            switch (kind)
            {
                case 0:
                    for (int a = 0; a < 40; a++) { float t = a / 39f * Mathf.PI; int gx = cx - 10 + Mathf.RoundToInt(t / Mathf.PI * 20f); Dot(g, n, gx, cy + Mathf.RoundToInt(Mathf.Sin(t) * 6f), 1); Dot(g, n, gx, cy - Mathf.RoundToInt(Mathf.Sin(t) * 6f), 1); }
                    Dot(g, n, cx, cy, 3); Line(g, n, cx, cy - 8, cx + 3, cy - 14); break;
                case 1:
                    Line(g, n, cx, cy - 12, cx, cy + 12); for (int i = 0; i < 3; i++) { Line(g, n, cx, cy + 8 - i * 5, cx - 6, cy + 13 - i * 5); Line(g, n, cx, cy + 8 - i * 5, cx + 6, cy + 13 - i * 5); } break;
                case 2:
                    for (int r = -1; r <= 1; r++) { int y = cy + r * 7; for (int i = 0; i < 4; i++) Line(g, n, cx - 12 + i * 6, y + (i % 2 == 0 ? 3 : -3), cx - 6 + i * 6, y + (i % 2 == 0 ? -3 : 3)); } break;
                case 3:
                    for (int a = 0; a < 36; a++) { float t = a / 36f * Mathf.PI * 2f; Dot(g, n, cx + Mathf.RoundToInt(Mathf.Cos(t) * 5f), cy + 6 + Mathf.RoundToInt(Mathf.Sin(t) * 6f), 1); }
                    Line(g, n, cx, cy, cx, cy - 12); Line(g, n, cx - 7, cy - 4, cx + 7, cy - 4); break;
                case 4:
                    Line(g, n, cx - 10, cy - 4, cx + 2, cy + 6); Line(g, n, cx + 2, cy + 6, cx + 9, cy + 2); Line(g, n, cx - 10, cy - 4, cx + 4, cy - 4); Dot(g, n, cx + 8, cy + 4, 2); Line(g, n, cx - 4, cy - 4, cx - 6, cy - 12); Line(g, n, cx + 1, cy - 4, cx + 2, cy - 12); break;
                default:
                    for (int a = 0; a < 36; a++) { float t = a / 36f * Mathf.PI * 2f; Dot(g, n, cx + Mathf.RoundToInt(Mathf.Cos(t) * 8f), cy + Mathf.RoundToInt(Mathf.Sin(t) * 8f), 1); }
                    Dot(g, n, cx, cy, 3); break;
            }
        }
    }
}
