using System.Collections.Generic;
using FragileCargo.Core.Settings;
using Aud = FragileCargo.Core.Settings.AudioSettings;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// Graphics settings screen, opened from the title menu or the pause menu (<see cref="GraphicsSettingsStore.MenuRequested"/> / <see cref="PauseChoice.Graphics"/>).
    /// One column of rows: Up/Down select, Left/Right (or Enter / click) change, Esc back. Every change is applied and saved at once through
    /// <see cref="GraphicsSettingsStore.Set"/>; the applier in Game/ does the work. While open it owns menu navigation (<see cref="MenuState.GraphicsOpen"/>).
    /// </summary>
    public sealed class GraphicsMenu : MonoBehaviour
    {
        private const float RowHeight = 40f, RowWidth = 640f, Top = 92f;

        private sealed class Row
        {
            public string Label;
            public System.Func<string> Value;       // null = action row
            public System.Action<int> Change;       // delta: -1 / +1 (action rows: Confirm = +1)
            public RectTransform Rect;
            public Image Fill, Bar, Track, Level;
            public System.Func<float> Frac; // 0-1 slider fill for value rows (null = no bar)
            public Text Name, Val;
            public int Tab; // 0 Graphics, 1 Audio, 2 Controls, -1 always shown (section row, Back)
        }

        private readonly List<Row> _rows = new List<Row>();
        private GameObject _root;
        private int _selected, _tab;
        private RectTransform _card;
        private Text _title;
        private bool _closeNext;
        private int _openFrame = -1;
        private GraphicsSettings _s;
        private Vector2Int[] _resolutions;

        public bool Visible => _root != null && _root.activeSelf;
        public int RowCount => _rows.Count;

        private void Awake() => Build();

        private void OnEnable()
        {
            HudEvents.MenuInput.Subscribe(OnNav);
            HudEvents.MenuPointerMoved.Subscribe(OnPointer);
            HudEvents.PauseChosen.Subscribe(OnPauseChoice);
            GraphicsSettingsStore.MenuRequested.Subscribe(OnRequested);
        }

        private void OnDisable()
        {
            HudEvents.MenuInput.Unsubscribe(OnNav);
            HudEvents.MenuPointerMoved.Unsubscribe(OnPointer);
            HudEvents.PauseChosen.Unsubscribe(OnPauseChoice);
            GraphicsSettingsStore.MenuRequested.Unsubscribe(OnRequested);
            MenuState.GraphicsOpen = false;
        }

        private void OnPauseChoice(PauseChoice c) { if (c == PauseChoice.Graphics) Open(); }

        private void OnRequested(bool open) { if (open) Open(); }

        public void Open()
        {
            Build();
            _s = GraphicsSettingsStore.Current;
            _selected = 0;
            _tab = 0;
            Layout();
            _closeNext = false;
            _openFrame = Time.frameCount; // the click / key that opened this must not also act here
            MenuState.GraphicsOpen = true;
            _root.SetActive(true);
            Refresh();
        }

        /// <summary>Jump to a section (0 Graphics, 1 Audio, 2 Controls); used by screenshot tours.</summary>
        public void ShowTab(int tab) { _tab = Mathf.Clamp(tab, 0, Tabs.Length - 1); _selected = 0; Layout(); }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
            _closeNext = true; // the flag drops in LateUpdate so the menu underneath does not also see this Back / click
        }

        private void LateUpdate()
        {
            if (!_closeNext) return;
            _closeNext = false;
            MenuState.GraphicsOpen = false;
        }

        private void OnNav(MenuNav nav)
        {
            if (!Visible || Time.frameCount == _openFrame) return;
            switch (nav)
            {
                case MenuNav.Up: MoveSel(-1); break;
                case MenuNav.Down: MoveSel(1); break;
                case MenuNav.Left: Change(-1); break;
                case MenuNav.Right:
                case MenuNav.Confirm: Change(1); break;
                case MenuNav.Back: Close(); break;
            }
        }

        private void MoveSel(int dir)
        {
            do _selected = (_selected + _rows.Count + dir) % _rows.Count; while (!InTab(_rows[_selected]));
            Refresh();
        }

        private void OnPointer(MenuPointer p)
        {
            if (!Visible || Time.frameCount == _openFrame) return;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (!InTab(_rows[i]) || !RectTransformUtility.RectangleContainsScreenPoint(_rows[i].Rect, p.Position, null)) continue;
                if (_selected != i) { _selected = i; Refresh(); }
                if (p.Pressed) Change(1);
                return;
            }
        }

        private void Change(int delta)
        {
            Row row = _rows[_selected];
            row.Change(delta);
            Refresh();
        }

        // ---- settings plumbing -----------------------------------------------------------------------------------------------

        /// <summary>Apply an edit of a quality-tied field: the preset label follows (Custom when nothing matches).</summary>
        private void Edit(System.Action<GraphicsSettings> edit, bool quality = true)
        {
            edit(_s);
            _s.Clamp();
            if (quality) _s.Preset = _s.DetectPreset();
            GraphicsSettingsStore.Set(_s);
        }

        private static int Wrap(int v, int count) => ((v % count) + count) % count;

        private static float Step(float v, float min, float max, float step, int delta, bool wrap = true)
        {
            int n = Mathf.RoundToInt((max - min) / step);
            int i = Mathf.RoundToInt((v - min) / step) + delta;
            return min + (wrap ? Wrap(i, n + 1) : Mathf.Clamp(i, 0, n)) * step;
        }

        private void BuildRows()
        {
            _resolutions = ListResolutions();
            string[] windows = { "Fullscreen", "Borderless", "Windowed" };
            string[] shadows = { "Off", "Low", "Medium", "High" };
            string[] water = { "Off", "Low", "High" };
            string[] aa = { "Off", "FXAA", "SMAA" };
            string[] msaa = { "Off", "2x", "4x" };

            Add("Section", () => Tabs[_tab], d => { _tab = Wrap(_tab + d, Tabs.Length); _selected = 0; Layout(); }, -1);
            _tab = 0;
            Add("Quality preset", () => _s.Preset.ToString(), d =>
            {
                int p = _s.PresetIndex == (int)QualityPreset.Custom ? (d > 0 ? -1 : 4) : _s.PresetIndex;
                _s.ApplyPreset((QualityPreset)Wrap(p + d, 4));
                GraphicsSettingsStore.Set(_s);
            });
            Add("Resolution", () => _s.ResolutionWidth == 0 ? "Current" : _s.ResolutionWidth + " x " + _s.ResolutionHeight, d =>
            {
                int i = 0;
                for (int k = 0; k < _resolutions.Length; k++) if (_resolutions[k].x == _s.ResolutionWidth && _resolutions[k].y == _s.ResolutionHeight) i = k;
                Vector2Int r = _resolutions[Wrap(i + d, _resolutions.Length)];
                Edit(s => { s.ResolutionWidth = r.x; s.ResolutionHeight = r.y; }, false);
            });
            Add("Window mode", () => windows[_s.Window], d => Edit(s => s.Window = Wrap(s.Window + d, 3), false));
            Add("VSync", () => _s.VSync ? "On" : "Off", d => Edit(s => s.VSync = !s.VSync, false));
            Add("Frame rate cap", () => _s.FpsCap == 0 ? "Unlimited" : _s.FpsCap + " fps", d =>
                Edit(s =>
                {
                    int[] caps = GraphicsSettings.FpsCaps;
                    int i = System.Array.IndexOf(caps, s.FpsCap);
                    s.FpsCap = caps[Wrap(i + d, caps.Length)];
                }, false));
            Add("Render scale", () => Mathf.RoundToInt(_s.RenderScale * 100f) + "%", d => Edit(s => s.RenderScale = Step(s.RenderScale, GraphicsSettings.MinRenderScale, GraphicsSettings.MaxRenderScale, 0.05f, d)));
            Add("Anti-aliasing (post)", () => aa[_s.Aa], d => Edit(s => s.Aa = Wrap(s.Aa + d, 3)));
            Add("Anti-aliasing (MSAA)", () => msaa[_s.Msaa], d => Edit(s => s.Msaa = Wrap(s.Msaa + d, 3)));
            Add("Shadow quality", () => shadows[_s.Shadows], d => Edit(s => s.Shadows = Wrap(s.Shadows + d, 4)));
            Add("Shadow distance", () => Mathf.RoundToInt(_s.ShadowDistance) + " m", d => Edit(s => s.ShadowDistance = Step(s.ShadowDistance, 30f, 200f, 10f, d)));
            Add("Ambient occlusion", () => _s.Ssao ? "On" : "Off", d => Edit(s => s.Ssao = !s.Ssao));
            Add("Water reflections", () => water[_s.Water], d => Edit(s => s.Water = Wrap(s.Water + d, 3)));
            Add("Vegetation distance", () => Mathf.RoundToInt(_s.VegDistance * 100f) + "%", d => Edit(s => s.VegDistance = Step(s.VegDistance, 0.3f, 1f, 0.1f, d)));
            Add("Vegetation density", () => Mathf.RoundToInt(_s.VegDensity * 100f) + "%", d => Edit(s => s.VegDensity = Step(s.VegDensity, 0.25f, 1f, 0.25f, d)));
            Add("View distance", () => _s.ViewDistance >= GraphicsSettings.MaxViewDistance ? "Max" : Mathf.RoundToInt(_s.ViewDistance) + " m", d => Edit(s => s.ViewDistance = Step(s.ViewDistance, 300f, GraphicsSettings.MaxViewDistance, 100f, d)));
            Add("Post-processing (bloom, grade)", () => _s.PostProcessing ? "On" : "Off", d => Edit(s => s.PostProcessing = !s.PostProcessing));
            Add("FPS counter", () => _s.FpsCounter ? "On" : "Off", d => Edit(s => s.FpsCounter = !s.FpsCounter, false));
            Add("Reset graphics to defaults", null, d => { GraphicsSettingsStore.ResetToDefault(); _s = GraphicsSettingsStore.Current; });

            Add("Master volume", () => Pct(Aud.Master), d => Aud.Master = Step(Aud.Master, 0f, 1f, 0.05f, d, false), 1, () => Aud.Master);
            Add("Music volume", () => Pct(Aud.Music), d => Aud.Music = Step(Aud.Music, 0f, 1f, 0.05f, d, false), 1, () => Aud.Music);
            Add("Effects volume", () => Pct(Aud.Sfx), d => Aud.Sfx = Step(Aud.Sfx, 0f, 1f, 0.05f, d, false), 1, () => Aud.Sfx);
            Add("Reset audio to defaults", null, d => Aud.ResetToDefault(), 1);

            Add("Mouse sensitivity", () => ControlSettings.MouseSensitivity.ToString("0.0") + "x", d => ControlSettings.MouseSensitivity = Step(ControlSettings.MouseSensitivity, ControlSettings.MouseMin, ControlSettings.MouseMax, 0.1f, d, false), 2, () => Mathf.InverseLerp(ControlSettings.MouseMin, ControlSettings.MouseMax, ControlSettings.MouseSensitivity));
            Add("Reset controls to defaults", null, d => ControlSettings.MouseSensitivity = ControlSettings.MouseDefault, 2);

            Add("Back", null, d => Close(), -1);
        }

        private static readonly string[] Tabs = { "Graphics", "Audio", "Controls" };

        private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

        private void Add(string label, System.Func<string> value, System.Action<int> change, int tab = 0, System.Func<float> frac = null) => _rows.Add(new Row { Label = label, Value = value, Change = change, Tab = tab, Frac = frac });

        private bool InTab(Row r) => r.Tab < 0 || r.Tab == _tab;

        /// <summary>Show only the current section's rows (plus the section row and Back), stacked from the top.</summary>
        private void Layout()
        {
            if (_card == null) return;
            float y = -Top;
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                bool show = InTab(r);
                r.Rect.gameObject.SetActive(show);
                if (!show) continue;
                bool back = i == _rows.Count - 1;
                if (back) y -= 16f;
                r.Rect.anchoredPosition = new Vector2(0f, y);
                y -= RowHeight;
            }

            _card.sizeDelta = new Vector2(_card.sizeDelta.x, -y + 16f + 70f); // fit the card to the section: short tabs no longer float in an empty panel
            _title.text = "Settings";
            Refresh();
        }

        private static Vector2Int[] ListResolutions()
        {
            var list = new List<Vector2Int> { Vector2Int.zero };
            foreach (Resolution r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (r.width >= 1024 && r.height >= 576 && !list.Contains(v)) list.Add(v);
            }

            return list.ToArray();
        }

        public void Build()
        {
            if (_root != null) return;
            _s = GraphicsSettingsStore.Current;
            BuildRows();
            Canvas canvas = HudKit.MakeCanvas("GraphicsCanvas", transform, 50);
            _root = canvas.gameObject;
            HudKit.Fill(canvas.transform, "Dim", new Color(0.02f, 0.025f, 0.04f, 0.9f), null);
            float gap = 16f;
            int most = 0;
            for (int t = 0; t < Tabs.Length; t++) { int c = 0; foreach (Row q in _rows) if (q.Tab < 0 || q.Tab == t) c++; most = Mathf.Max(most, c); }
            float height = Top + most * RowHeight + gap + 70f;
            RectTransform card = HudKit.Card(canvas.transform, "Card", new Vector2(RowWidth + 80f, height), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Color(0.055f, 0.065f, 0.085f, 1f));
            _card = card;
            _title = HudKit.LabelAt(card, HudKit.Title, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(RowWidth, 56f), HudKit.Cream, true);
            _title.text = "Settings";
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                float y = -Top;
                r.Rect = HudKit.Rect(card, "Row", new Vector2(RowWidth, RowHeight - 4f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y));
                r.Fill = HudKit.Fill(r.Rect, "Fill", Color.clear, HudKit.RoundSmall);
                r.Bar = HudKit.Fill(r.Rect, "Bar", HudKit.Accent, HudKit.RoundSmall);
                r.Bar.rectTransform.anchorMax = new Vector2(0f, 1f);
                r.Bar.rectTransform.offsetMax = new Vector2(5f, 0f);
                r.Name = HudKit.Label(r.Rect, HudKit.Body, TextAnchor.MiddleLeft, HudKit.Cream, false, false);
                r.Name.rectTransform.offsetMin = new Vector2(20f, 0f);
                r.Name.text = r.Label;
                if (r.Frac != null)
                {
                    r.Track = HudKit.Fill(HudKit.Rect(r.Rect, "Slider", new Vector2(150f, 8f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-132f, 0f)), "Track", new Color(0f, 0f, 0f, 0.55f), HudKit.RoundSmall);
                    r.Level = HudKit.Fill(r.Track.transform, "Level", HudKit.Accent, HudKit.RoundSmall);
                }

                r.Val = HudKit.Label(r.Rect, HudKit.Body, TextAnchor.MiddleRight, HudKit.Cream, true, false);
                r.Val.rectTransform.offsetMax = new Vector2(-18f, 0f);
                if (r.Frac != null) r.Val.rectTransform.offsetMin = new Vector2(RowWidth - 112f, 0f);
            }

            var foot = HudKit.LabelAt(card, HudKit.Body, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(RowWidth, 34f), HudKit.Muted, false);
            foot.text = "Up / Down  select      Left / Right  change      Esc  back";
            Layout();
            _root.SetActive(false);
        }

        private void Refresh()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                bool on = i == _selected;
                r.Fill.color = on ? new Color(HudKit.Accent.r, HudKit.Accent.g, HudKit.Accent.b, 0.22f) : new Color(1f, 1f, 1f, 0.09f);
                r.Bar.enabled = on;
                r.Name.color = on ? HudKit.Cream : new Color(0.82f, 0.85f, 0.9f, 1f);
                string v = r.Value != null ? r.Value() : "";
                r.Val.text = on && r.Value != null ? "<color=#" + HudKit.AccentHex + ">< </color>" + v + "<color=#" + HudKit.AccentHex + "> ></color>" : v;
                r.Val.color = on ? HudKit.Cream : new Color(0.82f, 0.85f, 0.9f, 1f);
                if (r.Level != null)
                {
                    RectTransform lv = r.Level.rectTransform;
                    lv.anchorMax = new Vector2(Mathf.Clamp01(r.Frac()), 1f);
                    r.Level.color = on ? HudKit.Accent : HudKit.Muted;
                }
            }
        }
    }
}
