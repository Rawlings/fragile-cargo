using System;
using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Baked procedural textures for the hero vehicles and packages (paint, planks, steel, canvas, mud, plywood, leather, labels). Built once on first use,
    /// 256 px tiles with metre UVs, cached for the session. Pure functions of their arguments, so every peer bakes the same pixels. Visual only.
    /// </summary>
    internal static class ArtTextures
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Cache.Clear();

        private const int Size = 256;

        private static float Fbm(float u, float v, int seed, int baseCells = 4)
        {
            float a = 0.5f, sum = 0f, norm = 0f;
            int cells = baseCells;
            for (int o = 0; o < 4; o++)
            {
                sum += a * ArtShapes.TileableNoise(u, v, cells, seed + o * 17);
                norm += a; a *= 0.5f; cells *= 2;
            }
            return sum / norm;
        }

        private static Texture2D Bake(string key, int w, int h, Func<float, float, Color> f, bool clamp = false, bool linear = false)
        {
            if (Cache.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear)
            {
                name = "Art " + key, wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
                anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave,
            };
            t.SetPixels32(px);
            t.Apply(true);
            Cache[key] = t;
            return t;
        }

        /// <summary>
        /// Tangent-space normal map baked from the luminance of a (readable, tileable) albedo, so planks, steel, paint and canvas catch the light with real relief
        /// instead of reading as flat colour. Cached per source; null when the source cannot be read. Visual only.
        /// </summary>
        public static Texture2D NormalFrom(Texture2D src, float strength = 2.2f)
        {
            if (src == null || !src.isReadable) return null;
            string key = "nrm:" + src.GetInstanceID() + ":" + strength;
            if (Cache.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
            int w = src.width, h = src.height;
            Color32[] s = src.GetPixels32();
            var hgt = new float[w * h];
            for (int i = 0; i < hgt.Length; i++) hgt[i] = (s[i].r * 0.3f + s[i].g * 0.59f + s[i].b * 0.11f) / 255f;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int xl = (x + w - 1) % w, xr = (x + 1) % w, yd = (y + h - 1) % h, yu = (y + 1) % h;
                    float dx = (hgt[y * w + xr] - hgt[y * w + xl]) * strength;
                    float dy = (hgt[yu * w + x] - hgt[yd * w + x]) * strength;
                    float inv = 1f / Mathf.Sqrt(dx * dx + dy * dy + 1f);
                    px[y * w + x] = new Color32((byte)((-dx * inv * 0.5f + 0.5f) * 255f), (byte)((-dy * inv * 0.5f + 0.5f) * 255f), (byte)((inv * 0.5f + 0.5f) * 255f), 255);
                }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true)
            {
                name = "Art normal " + src.name, wrapMode = src.wrapMode, filterMode = FilterMode.Bilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave,
            };
            t.SetPixels32(px);
            t.Apply(true);
            Cache[key] = t;
            return t;
        }

        private static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        /// <summary>Tangent-space normal map from a height function (finite differences, tileable): orange-peel clear coat when <paramref name="coarse"/> is false, rubber grain when true.</summary>
        public static Texture2D Normal(bool coarse) => Bake(coarse ? "normalRubber" : "normalPeel", Size, Size, (u, v) =>
        {
            float cells = coarse ? 12f : 40f;
            float e = 1f / Size;
            float H(float a, float b) => ArtShapes.TileableNoise(a, b, (int)cells, 41) * 0.6f + ArtShapes.TileableNoise(a, b, (int)cells * 3, 43) * 0.4f;
            float dx = H(u + e, v) - H(u - e, v), dy = H(u, v + e) - H(u, v - e);
            float k = coarse ? 5f : 2.2f;
            var n = new Vector3(-dx * k * 8f, -dy * k * 8f, 1f).normalized;
            return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
        }, false, true);

        /// <summary>Near-white weathered paint: mottling, sun-fade, specks and a few scratches. Multiply with the paint colour.</summary>
        public static Texture2D Paint() => Bake("paint", Size, Size, (u, v) =>
        {
            float m = Fbm(u, v, 3, 2);
            float k = 0.84f + 0.16f * m;
            float speck = ArtShapes.Hash01(Mathf.FloorToInt(u * 128f), Mathf.FloorToInt(v * 128f), 5);
            if (speck > 0.998f) k *= 0.8f;
            float scratch = 0f;
            for (int i = 0; i < 6; i++)
            {
                float a = ArtShapes.Hash01(i, 1, 70) * 3.14159f;
                float cx = ArtShapes.Hash01(i, 2, 70), cy = ArtShapes.Hash01(i, 3, 70);
                float dx = u - cx, dy = v - cy;
                float along = dx * Mathf.Cos(a) + dy * Mathf.Sin(a), across = -dx * Mathf.Sin(a) + dy * Mathf.Cos(a);
                if (Mathf.Abs(across) < 0.0025f && Mathf.Abs(along) < 0.12f + 0.1f * ArtShapes.Hash01(i, 4, 70)) scratch = 1f;
            }
            if (scratch > 0f) k *= 0.72f;
            float rust = Mathf.SmoothStep(0.78f, 0.9f, Fbm(u, v, 21, 4));
            var col = Mul(Color.white, k);
            return Color.Lerp(col, new Color(0.55f * k, 0.30f * k, 0.15f * k), rust * 0.3f);
        });

        /// <summary>Weathered deck planks (5 across the 1 m tile); grain runs along V, or along U when <paramref name="alongU"/> (for vertical rail faces).</summary>
        public static Texture2D Planks(bool alongU) => Bake(alongU ? "planksU" : "planksV", Size, Size, (a, b) =>
        {
            float u = alongU ? b : a, v = alongU ? a : b;        // u: across the planks, v: along them
            int plank = Mathf.FloorToInt(u * 5f);
            float fu = u * 5f - plank;
            float tone = 0.78f + 0.3f * ArtShapes.Hash01(plank, 1, 33);
            float grain = 0.5f + 0.5f * Mathf.Sin((fu * 9f + Fbm(u * 3f % 1f, v, 40 + plank, 3) * 5f) * 3.14159f * 2f);
            float k = tone * (0.82f + 0.18f * grain) * (0.88f + 0.12f * Fbm(u, v, 9, 4));
            float gap = Mathf.SmoothStep(0.05f, 0.0f, fu) + Mathf.SmoothStep(0.95f, 1.0f, fu);
            float nail = 0f;
            float fv = (v * 2f) % 1f;
            if (fv > 0.46f && fv < 0.5f && (fu > 0.18f && fu < 0.28f || fu > 0.72f && fu < 0.82f)) nail = 1f;
            var wood = new Color(0.9f * k, 0.68f * k, 0.44f * k);
            wood = Color.Lerp(wood, new Color(0.10f, 0.09f, 0.08f), gap * 0.9f);
            return Color.Lerp(wood, new Color(0.15f, 0.15f, 0.16f), nail * 0.85f);
        });

        /// <summary>Plain pale plywood / pine with grain along V (crates, trim).</summary>
        public static Texture2D Plywood() => Bake("plywood", Size, Size, (u, v) =>
        {
            float g = Mathf.Sin((u * 14f + Fbm(u, v, 12, 2) * 4f) * 3.14159f * 2f) * 0.5f + 0.5f;
            float k = 0.80f + 0.12f * g + 0.1f * Fbm(u, v, 14, 4);
            return new Color(0.92f * k, 0.74f * k, 0.50f * k);
        });

        /// <summary>Hero crate skin: six cream-painted wooden slats with dark seams, visible grain through chipped paint, nail heads at both rails and a worn bare-wood edge (grain along V).</summary>
        public static Texture2D CrateSlats() => Bake("crateSlats", Size, Size, (u, v) =>
        {
            const int slats = 6;
            float su = u * slats; int slat = Mathf.FloorToInt(su); float fu = su - slat;
            float tone = 0.88f + 0.12f * ArtShapes.Hash01(slat, 7, 51);
            float grain = Mathf.Sin((fu * 7f + Fbm(u * 2f % 1f, v, 60 + slat, 3) * 3f) * 3.14159f * 2f) * 0.5f + 0.5f;
            float chip = Mathf.SmoothStep(0f, 1f, (Fbm(u, v, 23, 5) - 0.62f) / 0.14f) * (0.6f + 0.4f * ArtShapes.Hash01(slat, 3, 52));
            Color paint = new Color(0.93f, 0.91f, 0.83f) * (tone * (0.93f + 0.07f * grain));
            Color wood = new Color(0.66f, 0.46f, 0.27f) * (0.8f + 0.2f * grain);
            Color c = Color.Lerp(paint, wood, chip);
            float seam = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Min(fu, 1f - fu) / 0.07f);
            c = Color.Lerp(c, new Color(0.12f, 0.09f, 0.07f), Mathf.Clamp01(seam) * 0.9f);
            float dv = Mathf.Min(Mathf.Abs(v - 0.14f), Mathf.Abs(v - 0.86f));
            if (dv < 0.012f && fu > 0.2f && fu < 0.8f && Mathf.Abs(fu - 0.5f) < 0.07f) c = new Color(0.22f, 0.21f, 0.22f);
            c *= 0.9f + 0.1f * Fbm(u, v, 31, 6);
            c.a = 1f;
            return c;
        });

        /// <summary>Dark painted steel with scratches and rusty patches.</summary>
        public static Texture2D Steel() => Bake("steel", Size, Size, (u, v) =>
        {
            float n = Fbm(u, v, 31, 4);
            float k = 0.55f + 0.45f * n;
            float rust = Mathf.SmoothStep(0.52f, 0.68f, Fbm(u, v, 47, 3));
            float streak = ArtShapes.TileableNoise(u * 1f, v, 24, 9) * 0.2f;
            var c = new Color(0.36f * k + streak * 0.2f, 0.37f * k + streak * 0.2f, 0.40f * k + streak * 0.2f);
            return Color.Lerp(c, new Color(0.48f * k, 0.24f * k, 0.10f * k), rust * 0.7f);
        });

        /// <summary>Smooth enamel for the bus frame and body: near-white, very low-contrast sun-fade, fine grain, sparse small chips (bare metal). No rust blotches.</summary>
        public static Texture2D Enamel() => Bake("enamel", Size, Size, (u, v) =>
        {
            float k = 0.965f + 0.035f * Fbm(u, v, 3, 2);
            k *= 0.99f + 0.01f * ArtShapes.Hash01(Mathf.FloorToInt(u * 256f), Mathf.FloorToInt(v * 256f), 8);
            int cx = Mathf.FloorToInt(u * 32f), cy = Mathf.FloorToInt(v * 32f);
            if (ArtShapes.Hash01(cx, cy, 55) > 0.965f)
            {
                float px = (cx + 0.2f + 0.6f * ArtShapes.Hash01(cx, cy, 56)) / 32f, py = (cy + 0.2f + 0.6f * ArtShapes.Hash01(cx, cy, 57)) / 32f;
                float d = Mathf.Sqrt((u - px) * (u - px) + (v - py) * (v - py)) * 32f;
                if (d < 0.16f) return new Color(0.45f, 0.43f, 0.40f); // chip down to primer
            }
            return Mul(Color.white, k);
        });

        /// <summary>Stitched vinyl / cloth upholstery (1 m tile): fine grain, vertical channel seams every 0.25 m with dashed stitch lines either side. Tint to taste.</summary>
        public static Texture2D Upholstery() => Bake("upholstery", Size, Size, (u, v) =>
        {
            float grain = 0.93f + 0.07f * ArtShapes.TileableNoise(u, v, 64, 71);
            float k = grain * (0.96f + 0.04f * Fbm(u, v, 72, 3));
            float f = Mathf.Repeat(u * 4f, 1f), dist = Mathf.Min(f, 1f - f) * 0.25f; // metres from the seam
            if (dist < 0.006f) k *= 0.55f;                                           // the seam groove
            else if (Mathf.Abs(dist - 0.016f) < 0.0022f && Mathf.Repeat(v * 40f, 1f) < 0.6f) k *= 0.72f; // dashed stitching
            return new Color(k, k, k);
        });

        /// <summary>Mirror glass: pale sky fading to hazy horizon and a dark canopy line below (clamped 0..1 UVs, v up). Smooth, so it never shows the reflection probe's blocks.</summary>
        public static Texture2D MirrorFace() => Bake("mirrorface", 16, 64, (u, v) =>
        {
            Color sky = new Color(0.66f, 0.74f, 0.78f), haze = new Color(0.78f, 0.82f, 0.80f), tree = new Color(0.14f, 0.22f, 0.15f), road = new Color(0.36f, 0.30f, 0.24f);
            float line = 0.50f + 0.05f * Mathf.Sin(u * 9f);
            Color c = v > line ? Color.Lerp(haze, sky, Mathf.SmoothStep(line, 1f, v)) : Color.Lerp(tree, road, Mathf.SmoothStep(0.15f, 0f, v));
            if (v < line && v > line - 0.04f) c = Color.Lerp(haze, tree, (line - v) / 0.04f);
            return c;
        }, true);

        /// <summary>Khaki canvas weave.</summary>
        public static Texture2D Canvas() => Bake("canvas", Size, Size, (u, v) =>
        {
            float weave = 0.85f + 0.15f * (Mathf.Sin(u * 160f * 3.14159f) * Mathf.Sin(v * 160f * 3.14159f));
            float k = weave * (0.82f + 0.18f * Fbm(u, v, 61, 3));
            return new Color(0.52f * k, 0.50f * k, 0.32f * k);
        });

        /// <summary>Wet red-brown Amazon mud.</summary>
        public static Texture2D Mud() => Bake("mud", Size, Size, (u, v) =>
        {
            float n = Fbm(u, v, 77, 3);
            float k = 0.55f + 0.6f * n;
            float lump = Mathf.SmoothStep(0.55f, 0.75f, Fbm(u, v, 78, 6));
            return new Color(0.34f * k + 0.05f * lump, 0.19f * k, 0.10f * k);
        });

        private static float Edge(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>Dark mud splash decal for a vehicle flank (1024 x 256, alpha-blended): u runs rear to front, v runs from the sill (0) up to 1.2 m. Heavy low down, thrown upward in streaks and fine flecks, noise-driven.</summary>
        public static Texture2D MudDecal() => Bake("mudDecal", 1024, 256, (u, v) =>
        {
            float big = Fbm(u, v, 311, 8);
            float fine = Fbm(u, v, 351, 32);
            float streak = Fbm(u, v * 0.35f, 391, 24);
            float reach = Mathf.Lerp(0.32f, 0.62f, Fbm(u, 0.5f, 333, 6));            // how high the splash gets at this z
            float tide = Edge(reach + 0.18f * (big - 0.5f) + 0.10f * (streak - 0.5f), reach - 0.12f, v);
            float fling = Edge(0.60f, 0.78f, fine * 0.55f + big * 0.5f) * Edge(0.95f, 0.15f, v);
            float a = Mathf.Clamp01(Mathf.Max(tide, fling * 0.9f));
            a *= Mathf.Lerp(0.75f, 1.0f, Fbm(u, v, 371, 16));
            float k = 0.55f + 0.6f * fine;
            return new Color(0.20f * k, 0.12f * k, 0.07f * k, a);
        }, true);

        /// <summary>Worn tan leather / vinyl for the seats.</summary>
        public static Texture2D Leather() => Bake("leather", Size, Size, (u, v) =>
        {
            float pore = ArtShapes.TileableNoise(u, v, 48, 5) * 0.25f;
            float k = 0.78f + 0.12f * Fbm(u, v, 90, 3) + pore * 0.3f;
            return new Color(0.58f * k, 0.36f * k, 0.18f * k);
        });

        /// <summary>Woven upholstery cloth: a coarse two-over-two twill with fibre noise and wear. Greyish so it can be tinted; ArtMaterials.Textured bakes its normal map.</summary>
        public static Texture2D Fabric() => Bake("fabric", Size, Size, (u, v) =>
        {
            const float threads = 80f;
            float tu = u * threads, tv = v * threads;
            float over = Mathf.Repeat(Mathf.Floor(tu) + Mathf.Floor(tv), 4f) < 2f ? 1f : 0f; // diagonal twill
            float warp = 0.5f + 0.5f * Mathf.Sin(tu * Mathf.PI * 2f), weft = 0.5f + 0.5f * Mathf.Sin(tv * Mathf.PI * 2f);
            float thread = Mathf.Lerp(weft, warp, over);
            float fibre = ArtShapes.TileableNoise(u, v, 96, 31);
            float wear = Fbm(u, v, 33, 3);
            float k = (0.80f + 0.12f * thread) * (0.90f + 0.10f * fibre) * (0.92f + 0.08f * wear);
            return new Color(k, k * 0.98f, k * 0.94f);
        });

        /// <summary>Ribbed black rubber floor mat with a worn, dusty sheen (tint to taste).</summary>
        public static Texture2D RubberMat() => Bake("rubbermat", Size, Size, (u, v) =>
        {
            float rib = 0.5f + 0.5f * Mathf.Sin(u * 40f * Mathf.PI * 2f);
            float k = (0.55f + 0.45f * Mathf.SmoothStep(0.15f, 0.85f, rib)) * (0.8f + 0.2f * Fbm(u, v, 97, 4));
            float dust = Mathf.SmoothStep(0.6f, 0.8f, Fbm(u, v, 98, 5)) * 0.25f;
            return new Color(k * 0.5f + dust, k * 0.48f + dust * 0.9f, k * 0.46f + dust * 0.8f);
        });

        /// <summary>Instrument dial (clamped, 0..1 UVs): dark face, a tick ring, numerals hint and a red needle tip pointing at about 10 o'clock; the needle is baked so no extra mesh is needed.</summary>
        public static Texture2D Dial(string key, float needleDeg, Color accent) => Bake("dial:" + key, 128, 128, (u, v) =>
        {
            float x = u - 0.5f, y = v - 0.5f, r = Mathf.Sqrt(x * x + y * y), ang = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            if (r > 0.5f) return new Color(0.05f, 0.05f, 0.05f);
            if (r > 0.47f) return new Color(0.78f, 0.78f, 0.74f); // chrome bezel
            Color face = new Color(0.07f, 0.075f, 0.07f) * (0.9f + 0.2f * Fbm(u, v, 5, 3));
            // tick ring over a 270 degree sweep, bottom-left to bottom-right
            float sweep = Mathf.DeltaAngle(-225f, ang);
            float t = Mathf.Repeat(sweep, 360f);
            if (r > 0.34f && r < 0.43f && t < 270f)
            {
                float step = Mathf.Repeat(t, 27f);
                bool major = step < 2.2f || step > 24.8f;
                float len = major ? 0.34f : 0.39f;
                if (r > len && (major || Mathf.Repeat(t, 13.5f) < 1.6f || Mathf.Repeat(t, 13.5f) > 11.9f)) return new Color(0.92f, 0.9f, 0.8f);
            }
            if (t > 220f && t < 270f && r > 0.33f && r < 0.43f) return accent * 0.9f; // red-zone arc
            // needle
            float nd = Mathf.Abs(Mathf.DeltaAngle(ang, needleDeg));
            float perp = r * Mathf.Sin(nd * Mathf.Deg2Rad);
            if (nd < 90f && r < 0.40f && perp < 0.012f) return accent;
            if (r < 0.045f) return new Color(0.7f, 0.7f, 0.68f); // hub
            return face;
        }, true);

        /// <summary>Paper label: 128 x 64, a stripe in <paramref name="stripe"/> across the top, big lettering, a rope-tie hint and wear.</summary>
        public static Texture2D Label(string key, string text, Color stripe, Color ink)
        {
            string id = "label:" + key;
            return Bake(id, 128, 64, (u, v) =>
            {
                bool edge = u < 0.03f || u > 0.97f || v < 0.05f || v > 0.95f;
                float wear = 0.9f + 0.1f * Fbm(u, v, 5, 4);
                var paper = new Color(0.93f * wear, 0.89f * wear, 0.78f * wear);
                if (v > 0.70f) paper = stripe;
                if (edge) paper = Mul(paper, 0.55f);
                // lettering in the lower 60 %: 5 x 7 font, up to 8 characters
                float ty = (v - 0.08f) / 0.58f;
                if (ty > 0f && ty < 1f && text.Length > 0)
                {
                    float charW = 0.84f / Mathf.Max(text.Length, 6);
                    float tx = (u - 0.08f) / charW;
                    int ci = Mathf.FloorToInt(tx);
                    if (ci >= 0 && ci < text.Length)
                    {
                        int col = Mathf.FloorToInt((tx - ci) * 6f / 5f * 5f * 0.9f / 0.9f), row = Mathf.FloorToInt((1f - ty) * 7f);
                        col = Mathf.FloorToInt((tx - ci) / 0.85f * 5f);
                        if ((tx - ci) < 0.85f && CarModels.GlyphBit(text[ci], col, row)) paper = ink;
                    }
                }
                return paper;
            }, true);
        }
    }
}
