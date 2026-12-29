using FragileCargo.Core.Economy;
using FragileCargo.Core.Events;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>Pure helper so the bar maths is testable without a canvas.</summary>
    public static class IntegrityMath
    {
        public static float Fraction(float integrity, float max)
        {
            if (max <= 0f || float.IsNaN(integrity)) return 0f;
            return Mathf.Clamp01(integrity / max);
        }

        /// <summary>Olive green when healthy, amber when damaged, signal red when nearly broken.</summary>
        public static Color Tint(float fraction)
        {
            return fraction > 0.6f ? HudKit.Good : fraction > 0.25f ? HudKit.Amber : HudKit.Warn;
        }
    }

    /// <summary>
    /// Fragile-crate integrity card (top centre, shown from the first cargo announcement, i.e. the whole drive): "FRAGILE CARGO", a bar that drains with every
    /// hit (green, amber, red; percent beside it) and "$N at stake" (the packages aboard, minus damage) only while something is loaded: an empty trailer shows no money.
    /// A "+$100" / "-$4" text drifts up beside the card on a change. Reacts to <see cref="CargoEvents.LocalCrateIntegrity"/> only.
    /// </summary>
    public sealed class IntegrityBar : MonoBehaviour
    {
        public const float ChangeSeconds = 0.8f, TintSeconds = 0.3f, RisePixels = 14f;
        private static readonly Color Red = new Color(1f, 0.42f, 0.35f, 1f);

        private Text _label, _value, _change, _percent;
        private RectTransform _changeRect, _fill;
        private Image _fillImage, _glow, _icon;
        private GameObject _root;
        private RectTransform _card;
        private float _changeLeft, _tintLeft;
        private Color _tintColour = Color.white;
        private Vector2 _changeStart;

        public float Fraction { get; private set; } = 1f;
        public bool Visible => _root != null && _root.activeSelf;
        public string ValueText => _value != null ? _value.text : string.Empty;
        public string PercentText => _percent != null ? _percent.text : string.Empty;
        public string ChangeText => _change != null ? _change.text : string.Empty;
        public float ChangeAlpha => _change != null ? _change.color.a : 0f;

        private void Awake() => Build();

        private void OnEnable() => CargoEvents.LocalCrateIntegrity.Subscribe(OnIntegrity);

        private void OnDisable() => CargoEvents.LocalCrateIntegrity.Unsubscribe(OnIntegrity);

        // OnEnable/OnDisable do not run for objects created in EditMode tests; these are the same subscriptions, callable directly.
        public void OnEnable_ForTests() => OnEnable();

        public void OnDisable_ForTests() => OnDisable();

        /// <summary>Kept for callers that still announce strain; the card no longer reacts to it.</summary>
        public void OnStrain(float level) { }

        /// <summary>Explicit setup; also what tests call (Awake does not run for EditMode-created objects).</summary>
        public void Build()
        {
            if (_root != null) return;
            Canvas canvas = HudKit.MakeAmbientCanvas("IntegrityCanvas", transform, 5);
            _root = canvas.gameObject;
            _card = HudKit.Card(canvas.transform, "Card", new Vector2(330f, 78f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -HudKit.Safe), new Color(0.05f, 0.06f, 0.08f, 0.88f));
            // low-integrity glow: a red ring that breathes (alpha driven in Update)
            RectTransform glowRect = HudKit.Rect(_card, "Glow", new Vector2(0f, 0f), Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero);
            _glow = glowRect.gameObject.AddComponent<Image>();
            _glow.sprite = HudKit.SoftShadow; _glow.type = Image.Type.Sliced; _glow.raycastTarget = false; _glow.color = Color.clear;
            glowRect.anchorMin = Vector2.zero; glowRect.anchorMax = Vector2.one; glowRect.offsetMin = new Vector2(-14f, -14f); glowRect.offsetMax = new Vector2(14f, 14f);
            glowRect.SetAsFirstSibling();
            RectTransform plate = HudKit.Rect(_card, "IconPlate", new Vector2(56f, 56f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(11f, 0f));
            Image plateBg = plate.gameObject.AddComponent<Image>();
            plateBg.sprite = HudKit.Round; plateBg.type = Image.Type.Sliced; plateBg.color = new Color(1f, 1f, 1f, 0.09f); plateBg.raycastTarget = false;
            RectTransform icon = HudKit.Rect(plate, "Crate", new Vector2(40f, 40f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            _icon = icon.gameObject.AddComponent<Image>();
            _icon.sprite = HudKit.CrateIcon; _icon.raycastTarget = false;
            _label = HudKit.LabelAt(_card, HudKit.Caption, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(76f, -7f), new Vector2(130f, 24f), new Color(0.80f, 0.83f, 0.88f, 1f), true);
            _label.text = "CARGO";
            _value = HudKit.LabelAt(_card, HudKit.Body, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -6f), new Vector2(120f, 26f), HudKit.Cream, true);
            _value.text = string.Empty;
            HudKit.Bar(_card, "Bar", new Vector2(176f, 22f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(76f, 11f), HudKit.Good, out _fill, out _fillImage);
            _percent = HudKit.LabelAt(_card, HudKit.Body, TextAnchor.MiddleRight, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 9f), new Vector2(64f, 26f), HudKit.Cream, true);
            _percent.text = "100%";
            _changeStart = new Vector2(8f, 0f);
            _changeRect = HudKit.Rect(_card, "Change", new Vector2(110f, 28f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), _changeStart);
            _change = HudKit.Label(_changeRect, 20, TextAnchor.MiddleLeft, Color.clear, true);
            RectTransform cr = _change.rectTransform;
            cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one; cr.offsetMin = cr.offsetMax = Vector2.zero;
            _root.SetActive(false);
        }

        private int _lastValue = int.MinValue;

        public void OnIntegrity(CargoIntegrity v)
        {
            Build();
            Fraction = IntegrityMath.Fraction(v.Integrity, v.Max);
            _value.text = v.Value > 0 ? "$" + v.Value : string.Empty; // never a bare "$0": it reads as broken
            _percent.text = Mathf.RoundToInt(Fraction * 100f) + "%";
            HudKit.SetBar(_fill, Fraction);
            _fillImage.color = IntegrityMath.Tint(Fraction);
            _percent.color = Fraction > 0.6f ? HudKit.Cream : IntegrityMath.Tint(Fraction);
            if (_root.activeSelf && v.Change != 0 && v.Value != _lastValue)
            {
                Color c = v.Change > 0 ? HudKit.Good : Red;
                _change.text = CargoValueMath.FormatChange(v.Change);
                _change.color = c;
                _tintColour = c;
                _changeLeft = ChangeSeconds;
                _tintLeft = TintSeconds;
            }

            _lastValue = v.Value;
            _root.SetActive(true);
        }

        private void Update()
        {
            if (_card == null) return;
            if (_changeLeft > 0f)
            {
                _changeLeft -= Time.unscaledDeltaTime;
                float t = 1f - Mathf.Clamp01(_changeLeft / ChangeSeconds);
                _changeRect.anchoredPosition = _changeStart + new Vector2(0f, RisePixels * HudKit.EaseOut(t));
                Color c = _change.color;
                c.a = _changeLeft > 0f ? (t < 0.5f ? 1f : 1f - (t - 0.5f) / 0.5f) : 0f;
                _change.color = c;
            }

            // Damaged cargo grows a little and, when nearly broken, breathes: the bar earns attention only when there is something to worry about.
            float target = Fraction > 0.6f ? 1f : Fraction > 0.25f ? 1.03f : 1.07f + (Time.unscaledTime % 1.2f < 0.6f ? 0.03f : 0f);
            float s = Mathf.MoveTowards(_card.localScale.x, target, Time.unscaledDeltaTime * 0.6f);
            _card.localScale = new Vector3(s, s, 1f);
            // red breathing glow + pulsing bar while nearly broken; amber steady glow when damaged
            float glow = Fraction > 0.6f ? 0f : Fraction > 0.25f ? 0.22f : 0.35f + 0.4f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
            Color gc = Fraction > 0.25f ? HudKit.Amber : HudKit.Warn; gc.a = glow;
            _glow.color = gc;
            if (Fraction <= 0.25f) { Color fc = _fillImage.color; _fillImage.color = Color.Lerp(HudKit.Warn, new Color(1f, 0.55f, 0.45f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)); }
            if (_tintLeft > 0f)
            {
                _tintLeft -= Time.unscaledDeltaTime;
                _value.color = Color.Lerp(HudKit.Cream, _tintColour, Mathf.Clamp01(_tintLeft / TintSeconds) * 0.6f);
            }
        }
    }
}
