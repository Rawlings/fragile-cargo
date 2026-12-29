using System.Collections.Generic;
using FragileCargo.Core.Items;
using UnityEngine;

namespace FragileCargo.UI
{
    /// <summary>Item icons: the Blender renders in Resources/UI/Items, else a runtime render, else a small procedural silhouette. Built lazily, cached.</summary>
    public static class InventoryIcons
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Cache.Clear();
        }

        private const int Size = 64;
        private static readonly Dictionary<ItemId, Sprite> Cache = new Dictionary<ItemId, Sprite>();

        public static Sprite Get(ItemId id)
        {
            if (Cache.TryGetValue(id, out Sprite s) && s != null) return s;
            var baked = Resources.Load<Texture2D>("UI/Items/" + (int)id);             // Blender-rendered icon (Tools/blender/item_icons.py)
            if (baked != null) return Cache[id] = Sprite.Create(baked, new Rect(0, 0, baked.width, baked.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            if (ItemIconRegistry.TryGet(id, out Sprite rendered)) return rendered;   // fallback: rendered at run time from the code-built model (Game/Art/Icons)
            ItemDef def = ItemCatalog.Get(id);
            if (def == null) return null;
            s = Make(def);
            Cache[id] = s;
            return s;
        }

        private static Sprite Make(ItemDef def)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = "Icon_" + def.Key };
            var px = new Color32[Size * Size];
            Color dark = Color.Lerp(def.Colour, new Color(0.08f, 0.05f, 0.03f), 0.6f);
            Color light = Color.Lerp(def.Colour, Color.white, 0.35f);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = (x + 0.5f) / Size * 2f - 1f, v = (y + 0.5f) / Size * 2f - 1f;
                    float d = Distance(def.Shape, u, v, out float detail);
                    float cover = Mathf.Clamp01(0.5f - d * Size * 0.5f);
                    if (cover <= 0f) { px[y * Size + x] = new Color32(0, 0, 0, 0); continue; }
                    float edge = Mathf.Clamp01((d + 0.10f) / 0.10f);            // 0 inside .. 1 at the outline
                    Color c = Color.Lerp(def.Colour, light, Mathf.Clamp01(v * 0.5f + 0.2f) * 0.6f);
                    c = Color.Lerp(c, dark, detail * 0.55f);
                    c = Color.Lerp(c, dark, edge);
                    c.a = cover;
                    px[y * Size + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        // ---- signed distance helpers (negative inside) ---------------------------------------------------------------------

        private static float Box(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x - cx) - (hw - r), qy = Mathf.Abs(y - cy) - (hh - r);
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static void Rotate(ref float x, ref float y, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float nx = x * c - y * s, ny = x * s + y * c;
            x = nx; y = ny;
        }

        private static float Circle(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        private static float Ring(float x, float y, float cx, float cy, float r, float w) => Mathf.Abs(Circle(x, y, cx, cy, r)) - w;

        private static float Distance(ItemShape shape, float x, float y, out float detail)
        {
            detail = 0f;
            switch (shape)
            {
                case ItemShape.Bar:
                {
                    float ax = x, ay = y - 0.30f; Rotate(ref ax, ref ay, -28f);
                    float bx = x, by = y + 0.28f; Rotate(ref bx, ref by, -28f);
                    float d1 = Box(ax, ay, 0f, 0f, 0.86f, 0.19f, 0.06f), d2 = Box(bx, by, 0f, 0f, 0.86f, 0.19f, 0.06f);
                    detail = Mathf.Abs(Mathf.Sin(x * 14f + y * 5f)) > 0.93f ? 0.7f : 0f;
                    return Mathf.Min(d1, d2);
                }

                case ItemShape.Round:
                {
                    float d = Circle(x, y, 0f, 0f, 0.74f);
                    detail = Mathf.Abs(Circle(x, y, 0f, 0f, 0.46f)) < 0.07f ? 0.8f : (Circle(x, y, 0f, 0f, 0.2f) < 0f ? 0.9f : 0f);
                    return d;
                }

                case ItemShape.Square:
                {
                    float d = Box(x, y, 0f, 0f, 0.72f, 0.64f, 0.1f);
                    detail = (Mathf.Abs(x) < 0.07f || Mathf.Abs(y) < 0.07f || Mathf.Abs(Mathf.Abs(x) - 0.55f) < 0.04f) ? 0.45f : 0f;
                    return d;
                }

                case ItemShape.Coil:
                {
                    float d = Circle(x, y, 0f, 0f, 0.74f);
                    float r = Mathf.Sqrt(x * x + y * y);
                    detail = r < 0.22f ? 1f : (Mathf.Sin(r * 38f) > 0.55f ? 0.5f : 0f);
                    return d;
                }

                case ItemShape.Sack:
                {
                    float body = Box(x, y, 0f, -0.12f, 0.66f - Mathf.Max(0f, y + 0.1f) * 0.25f, 0.6f, 0.32f);
                    float neck = Box(x, y, 0f, 0.66f, 0.2f, 0.12f, 0.05f);
                    detail = Mathf.Abs(y - 0.5f) < 0.05f ? 0.8f : 0f;
                    return Mathf.Min(body, neck);
                }

                case ItemShape.Can:
                {
                    float body = Box(x, y, 0f, -0.1f, 0.5f, 0.66f, 0.1f);
                    float cap = Box(x, y, -0.18f, 0.72f, 0.2f, 0.12f, 0.04f);
                    detail = Mathf.Abs(y - 0.25f) < 0.05f || Mathf.Abs(y + 0.45f) < 0.05f ? 0.6f : 0f;
                    return Mathf.Min(body, cap);
                }

                case ItemShape.Cross:
                {
                    float ax = x, ay = y; Rotate(ref ax, ref ay, 45f);
                    float bx = x, by = y; Rotate(ref bx, ref by, -45f);
                    float d = Mathf.Min(Box(ax, ay, 0f, 0f, 0.8f, 0.17f, 0.06f), Box(bx, by, 0f, 0f, 0.8f, 0.17f, 0.06f));
                    detail = Mathf.Abs(d) < 0.02f ? 0f : (Circle(x, y, 0f, 0f, 0.12f) < 0f ? 0.8f : 0f);
                    return d;
                }

                default: // Hook
                {
                    float shaft = Box(x, y, 0.22f, 0.2f, 0.16f, 0.62f, 0.05f);
                    float arc = Ring(x, y, -0.12f, -0.3f, 0.42f, 0.16f);
                    if (y > -0.3f) arc = 1f;
                    detail = 0f;
                    return Mathf.Min(shaft, arc);
                }
            }
        }
    }
}
