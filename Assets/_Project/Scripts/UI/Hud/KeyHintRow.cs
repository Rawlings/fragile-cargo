using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// One "[W][A][S][D] Drive" row: up to <see cref="MaxCaps"/> keycaps then a label (verb in cream, optional target muted).
    /// Pooled children, built once; <see cref="Set"/> re-lays out only when a string reference changed, so steady frames cost nothing.
    /// The root is anchored left-middle; <see cref="Width"/> is valid after Set.
    /// </summary>
    public sealed class KeyHintRow
    {
        public const int MaxCaps = 5;
        private const float CapGap = 5f;

        private readonly RectTransform[] _caps = new RectTransform[MaxCaps];
        private readonly Text[] _capText = new Text[MaxCaps];
        private readonly Text _label;
        private string _keys, _verb, _target;

        public RectTransform Root { get; }
        public float Width { get; private set; }

        public KeyHintRow(Transform parent, int labelSize = HudKit.Body, bool floating = false)
        {
            Root = HudKit.Rect(parent, "KeyRow", new Vector2(10f, HudKit.KeycapSize), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero);
            for (int i = 0; i < MaxCaps; i++)
            {
                _caps[i] = HudKit.Keycap(Root, "?", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, out _capText[i]);
                _caps[i].gameObject.SetActive(false);
            }

            _label = HudKit.Label(Root, labelSize, TextAnchor.MiddleLeft, HudKit.Cream, true, true);
            RectTransform rt = _label.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            if (floating) _label.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.25f);
        }

        public bool Matches(string keys, string verb, string target) =>
            ReferenceEquals(_keys, keys) && ReferenceEquals(_verb, verb) && ReferenceEquals(_target, target);

        /// <summary>Returns true when the layout was rebuilt.</summary>
        public bool Set(string keys, string verb, string target = null)
        {
            if (Matches(keys, verb, target)) return false;
            _keys = keys;
            _verb = verb;
            _target = target;

            float x = 0f;
            int n = 0;
            if (!string.IsNullOrEmpty(keys))
            {
                int start = 0;
                for (int i = 0; i <= keys.Length && n < MaxCaps; i++)
                {
                    if (i != keys.Length && keys[i] != ' ') continue;
                    if (i > start)
                    {
                        string token = keys.Substring(start, i - start);
                        RectTransform cap = _caps[n];
                        cap.gameObject.SetActive(true);
                        _capText[n].text = token;
                        cap.sizeDelta = new Vector2(HudKit.KeycapWidth(token), HudKit.KeycapSize);
                        cap.anchoredPosition = new Vector2(x, 0f);
                        x += cap.sizeDelta.x + CapGap;
                        n++;
                    }

                    start = i + 1;
                }
            }

            for (int i = n; i < MaxCaps; i++) _caps[i].gameObject.SetActive(false);
            if (n > 0) x += HudKit.KeyGap - CapGap;

            _label.text = string.IsNullOrEmpty(target) ? verb : verb + "   <color=#" + HudKit.MutedHex + ">·  " + target + "</color>";
            if (_label.font != null) _label.font.RequestCharactersInTexture(_label.text, _label.fontSize, _label.fontStyle); // glyphs not yet in the atlas measure too narrow (prompt text overlapped itself)
            _label.cachedTextGenerator.Invalidate();
            float labelWidth = Mathf.Ceil(_label.preferredWidth) + 10f;
            _label.rectTransform.sizeDelta = new Vector2(labelWidth, HudKit.KeycapSize + 8f);
            _label.rectTransform.anchoredPosition = new Vector2(x, 0f);
            Width = x + labelWidth;
            Root.sizeDelta = new Vector2(Width, HudKit.KeycapSize);
            return true;
        }

        public void SetActive(bool active)
        {
            if (Root.gameObject.activeSelf != active) Root.gameObject.SetActive(active);
        }
    }
}
