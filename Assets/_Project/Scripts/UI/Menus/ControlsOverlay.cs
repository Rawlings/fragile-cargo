using System.Collections.Generic;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>Full controls list drawn from <see cref="ControlsSheet"/> (so labels follow the bindings): shown while Tab is held, or latched from the pause menu.</summary>
    public sealed class ControlsOverlay : MonoBehaviour
    {
        private const float ColumnWidth = 470f, RowHeight = 46f, HeaderHeight = 54f;

        private GameObject _root;
        private bool _built, _held, _latched, _paused;
        private int _builtFor = -1;
        private RectTransform _card;
        private readonly List<GameObject> _generated = new List<GameObject>();

        public bool Visible => _root != null && _root.activeSelf;

        private void Awake() => Build();

        private void OnEnable()
        {
            HudEvents.ControlsHeld.Subscribe(OnHeld);
            HudEvents.PauseChosen.Subscribe(OnChoice);
            HudEvents.Paused.Subscribe(OnPaused);
        }

        private void OnDisable()
        {
            HudEvents.ControlsHeld.Unsubscribe(OnHeld);
            HudEvents.PauseChosen.Unsubscribe(OnChoice);
            HudEvents.Paused.Unsubscribe(OnPaused);
        }

        private void OnHeld(bool held)
        {
            _held = held;
            Refresh();
        }

        private void OnChoice(PauseChoice choice)
        {
            if (choice != PauseChoice.Controls) return;
            _latched = !_latched;
            Refresh();
        }

        private void OnPaused(bool paused)
        {
            _paused = paused;
            if (!paused) _latched = false;
            Refresh();
        }

        public void Build()
        {
            if (_root != null) return;
            Canvas canvas = HudKit.MakeCanvas("ControlsCanvas", transform, 20);
            _root = canvas.gameObject;
            HudKit.Fill(canvas.transform, "Dim", new Color(0f, 0f, 0f, 0.62f), null);
            _root.SetActive(false);
        }

        private void Refresh()
        {
            Build();
            bool show = _held || (_latched && _paused);
            if (show && _builtFor != ControlsSheet.Entries.Length) Populate();
            _root.SetActive(show);
        }

        private void Populate()
        {
            for (int i = 0; i < _generated.Count; i++) Destroy(_generated[i]);
            _generated.Clear();
            ControlsSheet.Entry[] entries = ControlsSheet.Entries;
            _builtFor = entries.Length;

            var sections = new List<string>();
            for (int i = 0; i < entries.Length; i++) if (!sections.Contains(entries[i].Section)) sections.Add(entries[i].Section);
            var counts = new int[sections.Count];
            int tallest = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                int s = sections.IndexOf(entries[i].Section);
                tallest = Mathf.Max(tallest, ++counts[s]);
            }

            float width = sections.Count * ColumnWidth + 80f;
            float height = 130f + HeaderHeight + tallest * RowHeight + 40f;
            _card = HudKit.Card(_root.transform, "Card", new Vector2(width, height), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, HudKit.PanelDeep);
            _generated.Add(_card.gameObject);

            Text title = HudKit.LabelAt(_card, HudKit.Title, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -26f), new Vector2(600f, 60f), HudKit.Cream, true);
            title.text = "CONTROLS";
            Text sub = HudKit.LabelAt(_card, HudKit.Caption, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -38f), new Vector2(420f, 36f), HudKit.Muted);
            sub.text = "Release Tab to close";
            var rule = HudKit.Fill(_card, "Rule", HudKit.Rim, null);
            rule.rectTransform.anchorMin = new Vector2(0f, 1f);
            rule.rectTransform.anchorMax = new Vector2(1f, 1f);
            rule.rectTransform.offsetMin = new Vector2(40f, -92f);
            rule.rectTransform.offsetMax = new Vector2(-40f, -91f);

            var row = new int[sections.Count];
            for (int i = 0; i < sections.Count; i++)
            {
                float x = 40f + i * ColumnWidth;
                Text header = HudKit.LabelAt(_card, HudKit.Caption, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -108f), new Vector2(ColumnWidth - 30f, 36f), HudKit.Accent, true);
                header.text = sections[i].ToUpperInvariant();
            }

            for (int i = 0; i < entries.Length; i++)
            {
                int s = sections.IndexOf(entries[i].Section);
                var r = new KeyHintRow(_card, HudKit.Body);
                r.Set(entries[i].Keys, entries[i].Action);
                RectTransform rt = r.Root;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(40f + s * ColumnWidth, -(108f + HeaderHeight - 8f + row[s]++ * RowHeight));
            }
        }
    }
}
