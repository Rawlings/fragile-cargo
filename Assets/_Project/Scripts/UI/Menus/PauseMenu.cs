using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>Pause menu: Resume, Restart, Controls, Quit. Keyboard driven through <see cref="HudEvents.MenuInput"/> (fed from GameInput by the composition root); picks go out on <see cref="HudEvents.PauseChosen"/>.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        private static readonly string[] Items = { "Resume", "Restart run", "Save game", "Load game", "Controls", "Settings", "Quit game" };
        private static readonly PauseChoice[] Choices = { PauseChoice.Resume, PauseChoice.Restart, PauseChoice.Save, PauseChoice.Load, PauseChoice.Controls, PauseChoice.Graphics, PauseChoice.Quit };
        private const float ItemHeight = 58f;

        private GameObject _root;
        private Canvas _canvas;
        private readonly Image[] _itemFill = new Image[Items.Length];
        private readonly Image[] _itemBar = new Image[Items.Length];
        private readonly Text[] _itemText = new Text[Items.Length];
        private readonly Text[] _itemChevron = new Text[Items.Length];
        private readonly RectTransform[] _itemRect = new RectTransform[Items.Length];
        private int _selected;

        public bool Visible => _root != null && _root.activeSelf;
        public int Selected => _selected;

        private void Awake() => Build();

        private void OnEnable()
        {
            HudEvents.Paused.Subscribe(OnPaused);
            HudEvents.MenuInput.Subscribe(OnNav);
            HudEvents.MenuPointerMoved.Subscribe(OnPointer);
        }

        private void OnDisable()
        {
            HudEvents.Paused.Unsubscribe(OnPaused);
            HudEvents.MenuInput.Unsubscribe(OnNav);
            HudEvents.MenuPointerMoved.Unsubscribe(OnPointer);
        }

        // The Settings screen owns the display while open: hide the pause card (and its dim) behind it.
        private void Update() { if (_canvas != null && _canvas.enabled == MenuState.GraphicsOpen) _canvas.enabled = !MenuState.GraphicsOpen; }

        private void OnPointer(MenuPointer p)
        {
            if (!Visible || MenuState.GraphicsOpen) return;
            for (int i = 0; i < Items.Length; i++)
            {
                if (_itemRect[i] == null || !RectTransformUtility.RectangleContainsScreenPoint(_itemRect[i], p.Position, null)) continue;
                if (_selected != i) { _selected = i; Highlight(); }
                if (p.Pressed) HudEvents.PauseChosen.Raise(Choices[i]);
                return;
            }
        }

        private void OnPaused(bool paused)
        {
            Build();
            _selected = 0;
            Highlight();
            _root.SetActive(paused);
        }

        private void OnNav(MenuNav nav)
        {
            if (!Visible || MenuState.GraphicsOpen) return;
            switch (nav)
            {
                case MenuNav.Up: _selected = (_selected + Items.Length - 1) % Items.Length; Highlight(); break;
                case MenuNav.Down: _selected = (_selected + 1) % Items.Length; Highlight(); break;
                case MenuNav.Confirm: HudEvents.PauseChosen.Raise(Choices[_selected]); break;
                case MenuNav.Back: HudEvents.PauseChosen.Raise(PauseChoice.Resume); break;
            }
        }

        public void Build()
        {
            if (_root != null) return;
            Canvas canvas = HudKit.MakeCanvas("PauseCanvas", transform, 30);
            _root = canvas.gameObject;
            _canvas = canvas;
            HudKit.Fill(canvas.transform, "Dim", new Color(0f, 0f, 0f, 0.6f), null);
            float height = 96f + Items.Length * ItemHeight + 90f;
            RectTransform card = HudKit.Card(canvas.transform, "Card", new Vector2(520f, height), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, HudKit.PanelDeep);
            HudKit.LabelAt(card, HudKit.Heading, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(440f, 40f), HudKit.Cream, true).text = "PAUSED";
            HudKit.AccentRule(card, -66f, 56f);
            for (int b = 0; b < 2; b++) // pause glyph left of the title
            {
                RectTransform bar = HudKit.Rect(card, "PauseBar", new Vector2(6f, 20f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-84f + b * 11f, -42f));
                Image bi = bar.gameObject.AddComponent<Image>();
                bi.sprite = HudKit.RoundSmall; bi.type = Image.Type.Sliced; bi.color = HudKit.Accent; bi.raycastTarget = false;
            }
            for (int i = 0; i < Items.Length; i++)
            {
                RectTransform item = HudKit.Rect(card, "Item", new Vector2(440f, ItemHeight - 8f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f - i * ItemHeight));
                _itemRect[i] = item;
                _itemFill[i] = HudKit.Fill(item, "Fill", Color.clear, HudKit.RoundSmall);
                _itemBar[i] = HudKit.Fill(item, "Bar", HudKit.Accent, HudKit.RoundSmall);
                _itemBar[i].rectTransform.anchorMax = new Vector2(0f, 1f);
                _itemBar[i].rectTransform.offsetMax = new Vector2(6f, 0f);
                _itemText[i] = HudKit.Label(item, HudKit.Heading, TextAnchor.MiddleLeft, HudKit.Cream, true);
                _itemText[i].rectTransform.offsetMin = new Vector2(24f, 0f);
                _itemText[i].text = Items[i];
                _itemChevron[i] = HudKit.LabelAt(item, HudKit.Heading, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(40f, 40f), HudKit.Accent, true);
                _itemChevron[i].text = ">";
            }

            var up = new KeyHintRow(card, HudKit.Caption);
            up.Set("W S", "Select");
            up.Root.anchorMin = up.Root.anchorMax = new Vector2(0f, 0f);
            up.Root.anchoredPosition = new Vector2(40f, 38f);
            var ok = new KeyHintRow(card, HudKit.Caption);
            ok.Set("Enter", "Confirm");
            ok.Root.anchorMin = ok.Root.anchorMax = new Vector2(0f, 0f);
            ok.Root.anchoredPosition = new Vector2(190f, 38f);
            var esc = new KeyHintRow(card, HudKit.Caption);
            esc.Set("Esc", "Resume");
            esc.Root.anchorMin = esc.Root.anchorMax = new Vector2(0f, 0f);
            esc.Root.anchoredPosition = new Vector2(350f, 38f);
            Highlight();
            _root.SetActive(false);
        }

        private void Highlight()
        {
            for (int i = 0; i < Items.Length; i++)
            {
                bool on = i == _selected;
                if (_itemFill[i] == null) continue;
                _itemFill[i].color = on ? new Color(HudKit.Accent.r, HudKit.Accent.g, HudKit.Accent.b, 0.20f) : Color.clear;
                _itemBar[i].enabled = on;
                bool quit = Choices[i] == PauseChoice.Quit;
                _itemText[i].color = on ? HudKit.Cream : quit ? new Color(0.80f, 0.55f, 0.52f, 1f) : HudKit.Muted;
                if (_itemChevron[i] != null) _itemChevron[i].enabled = on;
                if (on && quit) { _itemFill[i].color = new Color(HudKit.Warn.r, HudKit.Warn.g, HudKit.Warn.b, 0.25f); _itemBar[i].color = HudKit.Warn; }
                else if (_itemBar[i] != null) _itemBar[i].color = HudKit.Accent;
            }
        }
    }
}
