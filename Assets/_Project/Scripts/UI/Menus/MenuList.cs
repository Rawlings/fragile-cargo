using System;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>A vertical list of big buttons in the HUD style: one selected row (keyboard) that follows the mouse hover; each row can be a text field. Built once; relabelled in place.</summary>
    public sealed class MenuList
    {
        public const float Row = 62f;
        private readonly float _pitch;
        private readonly RectTransform[] _rows;
        private readonly Image[] _fill;
        private readonly Image[] _bar;
        private readonly Text[] _text;
        private readonly Text[] _hint;
        private readonly bool[] _field;

        public int Count { get; private set; }
        public int Selected { get; private set; }

        public MenuList(RectTransform parent, int capacity, float width, float top, float pitch = Row, int textSize = HudKit.Heading, int hintSize = HudKit.Caption)
        {
            _pitch = pitch;
            _rows = new RectTransform[capacity];
            _fill = new Image[capacity];
            _bar = new Image[capacity];
            _text = new Text[capacity];
            _hint = new Text[capacity];
            _field = new bool[capacity];
            for (int i = 0; i < capacity; i++)
            {
                RectTransform item = HudKit.Rect(parent, "Item", new Vector2(width, _pitch - 10f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -top - i * _pitch));
                _rows[i] = item;
                _fill[i] = HudKit.Fill(item, "Fill", Color.clear, HudKit.RoundSmall);
                _bar[i] = HudKit.Fill(item, "Bar", HudKit.Accent, HudKit.RoundSmall);
                _bar[i].rectTransform.anchorMax = new Vector2(0f, 1f);
                _bar[i].rectTransform.offsetMax = new Vector2(6f, 0f);
                _text[i] = HudKit.Label(item, textSize, TextAnchor.MiddleLeft, HudKit.Cream, true);
                _text[i].rectTransform.offsetMin = new Vector2(26f, 0f);
                _hint[i] = HudKit.Label(item, hintSize, TextAnchor.MiddleRight, HudKit.Muted, false, false);
                _hint[i].rectTransform.offsetMax = new Vector2(-22f, 0f);
                item.gameObject.SetActive(false);
            }
        }

        public void Set(params string[] labels) => Set(null, labels);

        /// <summary>Show these rows (rest hidden); <paramref name="fieldRow"/> marks a row drawn as an outlined text field.</summary>
        public void Set(bool[] fields, params string[] labels)
        {
            Count = labels.Length;
            for (int i = 0; i < _rows.Length; i++)
            {
                bool on = i < Count;
                _rows[i].gameObject.SetActive(on);
                if (!on) continue;
                _field[i] = fields != null && fields[i];
                _text[i].text = labels[i];
                _hint[i].text = "";
            }

            Selected = 0;
            Refresh();
        }

        public void SetText(int i, string text) { if (i < Count) _text[i].text = text; }

        public void SetHint(int i, string text) { if (i < Count) _hint[i].text = text; }

        public void Move(int delta)
        {
            if (Count == 0) return;
            Selected = (Selected + delta + Count) % Count;
            Refresh();
        }

        public void Select(int i)
        {
            if (i < 0 || i >= Count || i == Selected) return;
            Selected = i;
            Refresh();
        }

        /// <summary>Row under the screen position, or -1.</summary>
        public int HitTest(Vector2 screen)
        {
            for (int i = 0; i < Count; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(_rows[i], screen, null)) return i;
            }

            return -1;
        }

        private void Refresh()
        {
            for (int i = 0; i < Count; i++)
            {
                bool on = i == Selected;
                Color accent = HudKit.Accent;
                _fill[i].color = _field[i] ? new Color(0f, 0f, 0f, on ? 0.45f : 0.30f) : on ? new Color(accent.r, accent.g, accent.b, 0.22f) : new Color(1f, 1f, 1f, 0.05f);
                _bar[i].enabled = on;
                _text[i].color = on ? HudKit.Cream : HudKit.Muted;
            }
        }
    }
}
