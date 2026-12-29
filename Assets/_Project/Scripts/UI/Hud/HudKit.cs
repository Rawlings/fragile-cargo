using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// The HUD design system: neutral dark-slate cards, soft white text, blue accent, Inter. Level-specific words and
    /// colours come from level data (Core.UI.LevelText), never from here. All sizes are canvas units at the 1920x1080 reference (1 unit = 1 px at 1080p).
    /// Everything is built once at construction; nothing here runs per frame.
    /// </summary>
    public static class HudKit
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _round = default;
            _roundSmall = default;
            _ring = default;
            _smallRing = default;
            _soft = default;
            _circle = default;
            _circleRing = default;
            _diamond = default;
            _sheen = default;
            _crateIcon = default;
            _font = default;
            _fontStrong = default;
        }

        // ---- Colour tokens -------------------------------------------------------------------------------------------------
        public static readonly Color Panel = new Color(0.08f, 0.10f, 0.13f, 0.80f);        // dark slate glass card (the sheen overlay lifts the top edge)
        public static readonly Color PanelDeep = new Color(0.06f, 0.07f, 0.09f, 0.92f);
        public static readonly Color Rim = new Color(0.85f, 0.90f, 0.97f, 0.22f);          // cool hairline
        public static readonly Color Shadow = new Color(0f, 0f, 0f, 0.35f);
        public static readonly Color Cream = new Color(0.94f, 0.95f, 0.97f, 1f);           // primary text
        public static readonly Color Muted = new Color(0.67f, 0.71f, 0.77f, 1f);           // secondary text
        public static readonly Color Faint = new Color(0.45f, 0.49f, 0.55f, 1f);
        public static readonly Color Accent = new Color(0.30f, 0.62f, 0.95f, 1f);          // blue accent
        public static readonly Color Good = new Color(0.40f, 0.78f, 0.52f, 1f);            // green
        public static readonly Color Warn = new Color(0.85f, 0.31f, 0.22f, 1f);            // red
        public static readonly Color Amber = new Color(0.96f, 0.78f, 0.28f, 1f);           // amber
        public static readonly Color Track = new Color(0f, 0f, 0f, 0.38f);
        public static readonly Color Cardboard = new Color(0.72f, 0.68f, 0.60f, 1f);
        public static readonly Color KeycapFill = new Color(0.95f, 0.96f, 0.98f, 1f);
        public static readonly Color KeycapLip = new Color(0.55f, 0.59f, 0.66f, 1f);
        public static readonly Color KeycapInk = new Color(0.10f, 0.12f, 0.15f, 1f);
        public static readonly string MutedHex = ColorUtility.ToHtmlStringRGB(Muted);
        public static readonly string AccentHex = ColorUtility.ToHtmlStringRGB(Accent);

        // ---- Layout tokens ---------------------------------------------------------------------------------------------------
        public const float RefWidth = 1920f, RefHeight = 1080f;
        public const float Safe = 48f, Gap = 8f, Pad = 20f;
        public const float KeycapSize = 30f, KeyGap = 8f, KeyFontSize = 16f;
        public const int Title = 40, Heading = 26, Body = 21, Caption = 17, Small = 16;
        public const float FadeSeconds = 0.15f;

        private static Sprite _crateIcon, _round, _roundSmall, _ring, _smallRing, _soft, _circle, _circleRing, _diamond, _sheen;
        private static Font _font, _fontStrong;

        public static Font Font => _font != null ? _font : _font = Resources.Load<Font>("UI/Fonts/Inter-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Font FontStrong => _fontStrong != null ? _fontStrong : _fontStrong = Resources.Load<Font>("UI/Fonts/Inter-SemiBold") ?? Font;

        public static Sprite Round => _round != null ? _round : _round = MakeRounded(64, 8f, 0f, false);
        public static Sprite RoundSmall => _roundSmall != null ? _roundSmall : _roundSmall = MakeRounded(32, 5f, 0f, false);
        public static Sprite Ring => _ring != null ? _ring : _ring = MakeRounded(64, 8f, 1.5f, true);
        public static Sprite SmallRing => _smallRing != null ? _smallRing : _smallRing = MakeRounded(32, 5f, 1f, true);
        public static Sprite SoftShadow => _soft != null ? _soft : _soft = MakeSoftShadow();
        public static Sprite Circle => _circle != null ? _circle : _circle = MakeCircle(32, 0f);
        public static Sprite CircleRing => _circleRing != null ? _circleRing : _circleRing = MakeCircle(64, 4f);
        /// <summary>Vertical white-to-clear gradient (nine-sliced): the glass sheen laid over a card's top half.</summary>
        public static Sprite Sheen => _sheen != null ? _sheen : _sheen = MakeSheen();
        /// <summary>Little wooden crate glyph (plank border, X brace, tape): the HUD's "cargo" icon.</summary>
        public static Sprite CrateIcon => _crateIcon != null ? _crateIcon : _crateIcon = MakeCrateIcon();
        public static Sprite Diamond => _diamond != null ? _diamond : _diamond = MakeDiamond();

        /// <summary>Screen-overlay canvas scaled to a 1080-unit height (so 1080p is 1:1 and everything scales with the window).</summary>
        public static Canvas MakeCanvas(string name, Transform parent, int sortingOrder)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            if (parent != null) root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.matchWidthOrHeight = 0.5f; // blend: a narrow window shrinks the UI instead of clipping it
            scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
            return canvas;
        }

        /// <summary>A canvas for ambient HUD (not a full panel): it fades out while any full-screen panel is open (<see cref="AmbientFade"/>).</summary>
        public static Canvas MakeAmbientCanvas(string name, Transform parent, int sortingOrder)
        {
            Canvas canvas = MakeCanvas(name, parent, sortingOrder);
            canvas.gameObject.AddComponent<CanvasGroup>();
            canvas.gameObject.AddComponent<AmbientFade>();
            return canvas;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        /// <summary>Full-size image stretched to its parent; a sprite makes it nine-sliced.</summary>
        public static Image Fill(Transform parent, string name, Color colour, Sprite sprite)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.GetComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
            }

            return image;
        }

        /// <summary>A card: soft shadow, dark brown surface, warm hairline rim. Add children to the returned rect.</summary>
        public static RectTransform Card(Transform parent, string name, Vector2 size, Vector2 anchor, Vector2 pivot, Vector2 position, Color? fill = null)
        {
            var card = Rect(parent, name, size, anchor, pivot, position);
            var shadow = Fill(card, "Shadow", Shadow, SoftShadow);
            shadow.rectTransform.offsetMin = new Vector2(-22f, -28f);
            shadow.rectTransform.offsetMax = new Vector2(22f, 16f);
            Fill(card, "Fill", fill ?? Panel, Round);
            var sheen = Fill(card, "Sheen", new Color(1f, 1f, 1f, 0.07f), Sheen);
            sheen.rectTransform.anchorMin = new Vector2(0f, 0.45f);
            sheen.rectTransform.offsetMin = new Vector2(3f, 0f);
            sheen.rectTransform.offsetMax = new Vector2(-3f, -2f);
            Fill(card, "Rim", Rim, Ring);
            return card;
        }

        /// <summary>Short rounded accent bar centred under a card heading; the shared "this is a screen" motif.</summary>
        public static Image AccentRule(Transform parent, float y, float width = 72f)
        {
            RectTransform rect = Rect(parent, "AccentRule", new Vector2(width, 4f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y));
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = RoundSmall;
            image.type = Image.Type.Sliced;
            image.color = Accent;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Puts a rect on its own nested canvas so that what animates every frame (bars, flashes, a moving marker) rebuilds only its own batch and the
        /// static panel behind it is never re-batched. Use for the few per-frame-dynamic children only: each nested canvas costs a draw call.
        /// </summary>
        public static Canvas Dynamic(RectTransform rect)
        {
            var canvas = rect.gameObject.GetComponent<Canvas>() ?? rect.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = false;
            return canvas;
        }

        public static Text Label(Transform parent, int size, TextAnchor alignment, Color? colour = null, bool bold = false, bool shadow = true)
        {
            var rect = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = rect.GetComponent<Text>();
            text.font = bold ? FontStrong : Font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = colour ?? Cream;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            if (shadow && size >= 18) // drop shadows smear small type; captions sit on dark cards anyway
            {
                var s = text.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.55f);
                s.effectDistance = new Vector2(1f, -1.5f);
            }

            return text;
        }

        public static Text LabelAt(Transform parent, int size, TextAnchor alignment, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 box, Color? colour = null, bool bold = false)
        {
            Text text = Label(parent, size, alignment, colour, bold);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = box;
            rect.anchoredPosition = position;
            return text;
        }

        public static float KeycapWidth(string label) => label == null || label.Length <= 1 ? KeycapSize : Mathf.Max(KeycapSize, 16f + label.Length * 9f);

        /// <summary>A physical-looking keycap (cream face, darker lip). Width grows with the label.</summary>
        public static RectTransform Keycap(Transform parent, string label, Vector2 anchor, Vector2 pivot, Vector2 position, out Text text)
        {
            var root = Rect(parent, "Keycap", new Vector2(KeycapWidth(label), KeycapSize), anchor, pivot, position);
            var lip = Fill(root, "Lip", KeycapLip, RoundSmall);
            lip.rectTransform.offsetMin = new Vector2(0f, -3f);
            lip.rectTransform.offsetMax = new Vector2(0f, -3f);
            var cap = Fill(root, "Cap", KeycapFill, RoundSmall);
            Fill(cap.rectTransform, "Edge", new Color(0.3f, 0.2f, 0.1f, 0.35f), SmallRing);
            text = Label(cap.rectTransform, (int)KeyFontSize, TextAnchor.MiddleCenter, KeycapInk, true, false);
            text.text = label;
            return root;
        }

        /// <summary>A progress bar: dark track plus a fill whose width is set by anchorMax.x (see <see cref="SetBar"/>).</summary>
        public static RectTransform Bar(Transform parent, string name, Vector2 size, Vector2 anchor, Vector2 pivot, Vector2 position, Color fillColour, out RectTransform fill, out Image fillImage)
        {
            var bar = Rect(parent, name, size, anchor, pivot, position);
            Fill(bar, "Track", Track, RoundSmall);
            fillImage = Fill(bar, "Fill", fillColour, RoundSmall);
            fill = fillImage.rectTransform;
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);
            return bar;
        }

        public static void SetBar(RectTransform fill, float fraction) => fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);

        public static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        // ---- procedural sprites (anti-aliased from distance fields) ---------------------------------------------------------
        private static float RoundedDistance(float px, float py, float half, float radius)
        {
            float qx = Mathf.Abs(px) - (half - radius), qy = Mathf.Abs(py) - (half - radius);
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static Texture2D NewTexture(int size) =>
            new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };

        private static Sprite MakeRounded(int size, float radius, float rim, bool outlineOnly)
        {
            Texture2D texture = NewTexture(size);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float sd = RoundedDistance(x + 0.5f - half, y + 0.5f - half, half, radius);
                    float cover = Mathf.Clamp01(0.5f - sd);
                    float alpha = outlineOnly ? cover - Mathf.Clamp01(0.5f - (sd + rim)) : cover;
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        private static Sprite MakeSoftShadow()
        {
            const int size = 96, border = 40;
            const float body = 20f, fade = 14f;
            Texture2D texture = NewTexture(size);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float sd = RoundedDistance(x + 0.5f - half, y + 0.5f - half, body, 8f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, sd <= 0f ? 1f : Mathf.Exp(-(sd / fade) * (sd / fade))));
                }
            }

            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite MakeCircle(int size, float thickness)
        {
            Texture2D texture = NewTexture(size);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float sd = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) - (half - 0.5f);
                    float cover = Mathf.Clamp01(0.5f - sd);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, thickness > 0f ? cover - Mathf.Clamp01(0.5f - (sd + thickness)) : cover));
                }
            }

            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static Sprite MakeSheen()
        {
            const int w = 16, h = 32;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < h; y++)
            {
                float a = Mathf.Pow(y / (h - 1f), 1.5f); // texture y=0 is the bottom: clear at the bottom, white at the top
                for (int x = 0; x < w; x++) texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }

            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(7f, 0f, 7f, 0f));
        }

        private static Sprite MakeCrateIcon()
        {
            const int size = 64;
            Texture2D texture = NewTexture(size);
            float half = size * 0.5f;
            Color wood = new Color(0.90f, 0.72f, 0.40f, 1f), dark = new Color(0.46f, 0.29f, 0.13f, 1f), tape = new Color(0.97f, 0.95f, 0.88f, 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half, py = y + 0.5f - half;
                    float sd = RoundedDistance(px, py, 27f, 5f);
                    float cover = Mathf.Clamp01(0.5f - sd);
                    Color c = wood;
                    if (sd > -5f) c = dark; // plank border
                    else if (Mathf.Abs(Mathf.Abs(px) - Mathf.Abs(py)) < 2.6f) c = dark; // X brace
                    else if (Mathf.Abs(py) < 4f) c = tape; // tape band
                    texture.SetPixel(x, y, new Color(c.r, c.g, c.b, cover));
                }
            }

            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>A chunky diamond with a soft edge (objective marker).</summary>
        private static Sprite MakeDiamond()
        {
            const int size = 64;
            Texture2D texture = NewTexture(size);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = (Mathf.Abs(x + 0.5f - half) + Mathf.Abs(y + 0.5f - half)) - (half - 2f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d * 0.7f)));
                }
            }

            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
