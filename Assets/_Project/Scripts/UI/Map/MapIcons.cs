using UnityEngine;

namespace FragileCargo.UI
{
    /// <summary>
    /// Procedural map icon sprites (anti-aliased from polygon distance fields, built once). Each has a white fill and a dark-grey casing baked in, so tinting an
    /// Image tints the fill and shades the casing. All point up (+y) at zero rotation.
    /// </summary>
    public static class MapIcons
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _arrow = default;
            _car = default;
            _trailer = default;
            _square = default;
            _star = default;
            _chevron = default;
            _disc = default;
            _ring = default;
        }

        public const int Size = 64;

        private static Sprite _arrow, _car, _trailer, _square, _star, _chevron;

        public static Sprite Arrow => _arrow != null ? _arrow : _arrow = Make(new[] { V(0f, 1f), V(0.78f, -0.86f), V(0f, -0.38f), V(-0.78f, -0.86f) });
        public static Sprite Car => _car != null ? _car : _car = Make(new[] { V(0f, 1f), V(0.62f, 0.42f), V(0.62f, -0.92f), V(-0.62f, -0.92f), V(-0.62f, 0.42f) });
        public static Sprite Trailer => _trailer != null ? _trailer : _trailer = Make(new[] { V(0.5f, 0.78f), V(0.5f, -0.78f), V(-0.5f, -0.78f), V(-0.5f, 0.78f) });
        public static Sprite Square => _square != null ? _square : _square = Make(new[] { V(0.78f, 0.78f), V(0.78f, -0.78f), V(-0.78f, -0.78f), V(-0.78f, 0.78f) });
        /// <summary>A thin chevron for the off-screen objective pointer.</summary>
        public static Sprite Chevron => _chevron != null ? _chevron : _chevron = Make(new[] { V(0f, 0.95f), V(0.95f, -0.7f), V(0f, -0.15f), V(-0.95f, -0.7f) });

        public static Sprite Star
        {
            get
            {
                if (_star != null) return _star;
                var pts = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f, r = i % 2 == 0 ? 0.95f : 0.42f;
                    pts[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                }

                return _star = Make(pts);
            }
        }

        private static Sprite _disc, _ring;

        /// <summary>Smooth 256 px disc (mask / backdrop of the round minimap).</summary>
        public static Sprite Disc => _disc != null ? _disc : _disc = MakeRound(0f);

        /// <summary>Thin 256 px ring (frame of the round minimap, range rings).</summary>
        public static Sprite Ring => _ring != null ? _ring : _ring = MakeRound(3.2f);

        private static Sprite MakeRound(float thickness)
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            float half = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float sd = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) - (half - 1f);
                    float cover = Mathf.Clamp01(0.5f - sd);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, thickness > 0f ? cover - Mathf.Clamp01(0.5f - (sd + thickness)) : cover));
                }

            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        private static Sprite Make(Vector2[] poly)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            const float casing = 3.2f;
            float half = Size * 0.5f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f - half) / (half - casing - 1f), (y + 0.5f - half) / (half - casing - 1f));
                    float sd = SignedDistance(poly, p) * (half - casing - 1f); // pixels, negative inside
                    float outer = Mathf.Clamp01(0.5f - (sd - casing));
                    float inner = Mathf.Clamp01(0.5f - sd);
                    float g = Mathf.Lerp(0.2f, 1f, inner);
                    tex.SetPixel(x, y, new Color(g, g, g, outer));
                }
            }

            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static float SignedDistance(Vector2[] poly, Vector2 p)
        {
            float best = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[j], b = poly[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }

            return inside ? -best : best;
        }
    }
}
