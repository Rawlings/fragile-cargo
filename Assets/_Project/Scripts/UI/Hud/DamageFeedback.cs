using FragileCargo.Core;
using FragileCargo.Core.Events;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>Red screen-edge vignette and a floating "CARGO HIT -$N" toast under the cargo-value card whenever the crate takes a hit. Reacts to <see cref="CargoEvents.LocalCrateIntegrity"/> only.</summary>
    public sealed class DamageFeedback : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _vig = default;
        }

        private Image _vignette;
        private Text _float;
        private RectTransform _floatRect;
        private GameObject _root;
        private float _vigLeft, _vigLen, _vigPeak, _floatLeft;
        private Vector2 _floatStart;
        private int _lostSum;

        public float VignetteAlpha => _vignette != null ? _vignette.color.a : 0f;
        public string FloatText => _float != null ? _float.text : "";

        private void Awake() => Build();
        private void OnEnable() => CargoEvents.LocalCrateIntegrity.Subscribe(OnIntegrity);
        private void OnDisable() => CargoEvents.LocalCrateIntegrity.Unsubscribe(OnIntegrity);

        public void Build()
        {
            if (_root != null) return;
            Canvas canvas = HudKit.MakeCanvas("DamageFeedbackCanvas", transform, 4);
            _root = canvas.gameObject;
            _vignette = HudKit.Fill(canvas.transform, "Vignette", Color.clear, MakeVignette());
            _vignette.raycastTarget = false;
            _vignette.type = Image.Type.Simple;
            var vr = _vignette.rectTransform;
            vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = vr.offsetMax = Vector2.zero;
            _floatStart = new Vector2(0f, -HudKit.Safe - 226f); // below the cargo card, package row and goal toast, so a hit never lands on top of them
            _floatRect = HudKit.Rect(canvas.transform, "FloatText", new Vector2(520f, 64f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), _floatStart);
            _float = HudKit.Label(_floatRect, 44, TextAnchor.MiddleCenter, HudKit.Warn, true);
            var fr = _float.rectTransform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            _float.color = Color.clear;
            var outline = _float.gameObject.AddComponent<Outline>(); // dark rim: the number must read over bright dirt and dark foliage alike
            outline.effectColor = new Color(0.1f, 0.02f, 0.02f, 0.9f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
        }

        private static readonly Color FloatColour = new Color(1f, 0.38f, 0.26f, 1f);

        public void OnIntegrity(CargoIntegrity v)
        {
            return; // owner: no vignette, no toast. The change shows as a small +/-$ beside the cargo value (IntegrityBar).
#pragma warning disable CS0162
            if (v.Damage <= 0f) return;
            Build();
            DamageFeedbackConfig c = DamageFeedbackConfig.Active;
            float strength = Mathf.Lerp(c.MinShake, 1f, Mathf.Clamp01(v.Damage / c.DamageForMaxEffect));
            _vigPeak = Mathf.Max(_vigLeft > 0f ? _vigPeak * (_vigLeft / _vigLen) : 0f, c.VignetteMaxAlpha * strength);
            _vigLen = _vigLeft = Mathf.Max(0.05f, c.VignetteSeconds);
            if (v.ValueLost > 0)
            {
                // hits in quick succession add up into one line instead of replacing each other or stacking
                _lostSum = _floatLeft > 0f ? _lostSum + v.ValueLost : v.ValueLost;
                _float.text = "CARGO HIT  -$" + _lostSum; // event-driven (per hit), never per frame
                _floatLeft = c.FloatTextSeconds;
            }
        }

#pragma warning restore CS0162
        private void Update()
        {
            if (_vignette == null) return;
            DamageFeedbackConfig c = DamageFeedbackConfig.Active;
            if (_vigLeft > 0f)
            {
                _vigLeft -= Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_vigLeft / _vigLen);
                _vignette.color = new Color(0.85f, 0.05f, 0.04f, _vigPeak * t * t);
            }
            else if (_vignette.color.a > 0f) _vignette.color = Color.clear;
            if (_floatLeft > 0f)
            {
                _floatLeft -= Time.unscaledDeltaTime;
                float t = 1f - Mathf.Clamp01(_floatLeft / Mathf.Max(0.05f, c.FloatTextSeconds));
                _floatRect.anchoredPosition = _floatStart + new Vector2(0f, -c.FloatTextRise * HudKit.EaseOut(t));
                Color col = FloatColour; col.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                _float.color = _floatLeft > 0f ? col : Color.clear;
            }
        }

        private static Sprite _vig;

        /// <summary>Transparent in the middle, opaque white at the screen edge (tinted by the image colour).</summary>
        private static Sprite MakeVignette()
        {
            if (_vig != null) return _vig;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.4142f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.02f, d));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return _vig = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
