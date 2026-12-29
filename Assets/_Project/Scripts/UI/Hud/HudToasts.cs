using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>One-line toast under the package panel. The newest <see cref="HudEvents.Toast"/> replaces the current one; eased fade in/out.</summary>
    public sealed class HudToasts : MonoBehaviour
    {
        private const float Seconds = 4f, FadeIn = 0.15f, FadeOut = 0.45f;

        private RectTransform _card;
        private CanvasGroup _group;
        private Text _text;
        private Image _dot;
        private Text _glyph;
        private float _until, _start, _baseY;

        public string CurrentText => _card != null && _card.gameObject.activeSelf ? _text.text : null;

        private void Awake() => Build();

        /// <summary>Tour/dev stills: end the current toast now (it would otherwise be in the first seconds of every shot).</summary>
        public void Dismiss() => _until = 0f;

        private void OnEnable()
        {
            HudEvents.Toast.Subscribe(OnToast);
            HudEvents.Paused.Subscribe(OnPaused);
        }

        private void OnDisable()
        {
            HudEvents.Toast.Unsubscribe(OnToast);
            HudEvents.Paused.Unsubscribe(OnPaused);
        }

        private void OnPaused(bool paused)
        {
            if (paused) Dismiss(); // a stale toast under the pause card reads as clutter
        }

        public void Build()
        {
            if (_card != null) return;
            Canvas canvas = HudKit.MakeAmbientCanvas("ToastCanvas", transform, 8);
            _card = HudKit.Card(canvas.transform, "Toast", new Vector2(420f, 52f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(HudKit.Safe + 78f + 8f + 26f + 10f)));
            _baseY = _card.anchoredPosition.y;
            _group = _card.gameObject.AddComponent<CanvasGroup>();
            _dot = HudKit.Fill(_card, "Dot", HudKit.Accent, HudKit.Circle);
            _dot.type = Image.Type.Simple;
            _dot.rectTransform.anchorMin = _dot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _dot.rectTransform.sizeDelta = new Vector2(22f, 22f);
            _dot.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            _glyph = HudKit.Label(_dot.rectTransform, 15, TextAnchor.MiddleCenter, new Color(0.06f, 0.07f, 0.09f, 1f), true, false);
            _text = HudKit.Label(_card, HudKit.Body, TextAnchor.MiddleCenter, HudKit.Cream, true);
            _text.rectTransform.offsetMin = new Vector2(46f, 0f);
            _text.rectTransform.offsetMax = new Vector2(-20f, 0f);
            _card.gameObject.SetActive(false);
        }

        private void OnToast(HudToast toast)
        {
            Build();
            _text.text = toast.Text;
            _glyph.text = toast.Tone == ToastTone.Good ? "+" : toast.Tone == ToastTone.Warn ? "!" : "i";
            _dot.color = toast.Tone == ToastTone.Good ? HudKit.Good : toast.Tone == ToastTone.Warn ? HudKit.Warn : HudKit.Accent;
            _card.sizeDelta = new Vector2(Mathf.Clamp(Mathf.Ceil(_text.preferredWidth) + 82f, 220f, 1100f), 52f);
            _start = Time.unscaledTime;
            _until = _start + Seconds + Mathf.Max(0, toast.Text.Length - 30) * 0.045f; // longer lines stay up long enough to read (the goal line ~5 s)
            _card.gameObject.SetActive(true);
            _group.alpha = 0f;
        }

        private void Update()
        {
            if (!_card.gameObject.activeSelf) return;
            float now = Time.unscaledTime;
            if (now >= _until)
            {
                _card.gameObject.SetActive(false);
                return;
            }

            float a = Mathf.Min(HudKit.EaseOut((now - _start) / FadeIn), Mathf.Clamp01((_until - now) / FadeOut));
            _group.alpha = a * 0.96f;
            _card.anchoredPosition = new Vector2(0f, _baseY - 10f * (1f - HudKit.EaseOut((now - _start) / 0.25f)));
        }
    }
}
