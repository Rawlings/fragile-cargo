using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.UI
{
    /// <summary>
    /// Context key hint bar, bottom centre: one pill with a keycap row per <see cref="ContextHints"/> offer of this frame. Draws in
    /// LateUpdate (after every producer's Update), relays out only when an offered string changed, and settles to a calmer opacity
    /// when the set has not changed for a while.
    /// </summary>
    public sealed class KeyHintBar : MonoBehaviour
    {
        private const float RowGap = 38f, PadX = 28f, Height = 58f, LearnAfter = 30f;
        private const int LearnSlots = 24;

        private readonly KeyHintRow[] _rows = new KeyHintRow[ContextHints.MaxRows];
        private RectTransform _card;
        private CanvasGroup _group;
        private int _shown = -1;
        private readonly int[] _pick = new int[ContextHints.MaxRows];
        private readonly PromptRow[] _kept = new PromptRow[ContextHints.MaxRows];
        private readonly PromptArbiter _arbiter = new PromptArbiter();
        private readonly string[] _seenKeys = new string[LearnSlots];
        private readonly float[] _seenSeconds = new float[LearnSlots];
        private int _seenCount;
        private float _changedAt;
        private bool _paused;

        public int VisibleRows => _shown;

        private void Awake() => Build();

        private void OnEnable() => HudEvents.Paused.Subscribe(OnPaused);

        private void OnDisable() => HudEvents.Paused.Unsubscribe(OnPaused);

        private void OnPaused(bool paused) => _paused = paused;

        public void Build()
        {
            if (_card != null) return;
            Canvas canvas = HudKit.MakeAmbientCanvas("KeyHintCanvas", transform, 6);
            _card = HudKit.Rect(canvas.transform, "HintBar", new Vector2(300f, Height), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, HudKit.Safe)); 
            HudKit.Fill(_card, "Backing", new Color(0.05f, 0.06f, 0.08f, 0.82f), HudKit.Round).rectTransform.SetAsFirstSibling(); // dark pill so the keys read over any scene
            _group = _card.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < _rows.Length; i++) _rows[i] = new KeyHintRow(_card, HudKit.Body);
            _card.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            int offered = _paused || MenuState.Any || MapEvents.IsOpen ? 0 : ContextHints.Count; // the title / results / map screens carry their own key legend
            int kept = 0;
            for (int i = 0; i < offered; i++)
            {
                PromptRow r = ContextHints.At(i);
                // a key set that has been on screen for LearnAfter seconds is learned: stop offering it (keyless warnings and grouped prompts always show)
                if (r.Group == PromptGroup.None && r.Priority < PromptPriority.Modal && !string.IsNullOrEmpty(r.Keys) && Learn(r.Keys, Time.unscaledDeltaTime)) continue;
                _kept[kept++] = r;
            }

            int count = kept == 0 ? 0 : _arbiter.Resolve(_kept, kept, Time.unscaledTime, _pick); // one headline prompt + at most one companion

            bool changed = count != _shown;
            for (int i = 0; i < count && !changed; i++)
            {
                PromptRow r = _kept[_pick[i]];
                if (!_rows[i].Matches(r.Keys, r.Verb, null)) changed = true;
            }

            if (changed)
            {
                _shown = count;
                _changedAt = Time.unscaledTime;
                float x = PadX;
                for (int i = 0; i < _rows.Length; i++)
                {
                    if (i >= count)
                    {
                        _rows[i].SetActive(false);
                        continue;
                    }

                    PromptRow r = _kept[_pick[i]];
                    _rows[i].Set(r.Keys, r.Verb);
                    _rows[i].SetActive(true);
                    _rows[i].Root.anchoredPosition = new Vector2(x, 0f);
                    x += _rows[i].Width + RowGap;
                }

                _card.sizeDelta = new Vector2(Mathf.Max(120f, x - RowGap + PadX), Height);
            }

            bool show = count > 0;
            if (_card.gameObject.activeSelf != show) _card.gameObject.SetActive(show);
            if (!show) return;
            _group.alpha = PromptRules.CardAlpha(Time.unscaledTime - _changedAt, true); // fully in, never a half-faded resting state
        }

        /// <summary>Adds dt to this key set's on-screen time; true once it has been shown long enough to count as learned. Ordinal compares, no allocation.</summary>
        private bool Learn(string keys, float dt)
        {
            for (int i = 0; i < _seenCount; i++)
            {
                if (!string.Equals(_seenKeys[i], keys)) continue;
                if (_seenSeconds[i] >= LearnAfter) return true;
                _seenSeconds[i] += dt;
                return false;
            }

            if (_seenCount < LearnSlots)
            {
                _seenKeys[_seenCount] = keys;
                _seenSeconds[_seenCount++] = dt;
            }

            return false;
        }
    }
}
