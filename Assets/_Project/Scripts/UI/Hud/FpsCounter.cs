using FragileCargo.Core.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>Small top-left frame-rate readout, shown while the FPS counter graphics setting is on. Averaged over half a second.</summary>
    public sealed class FpsCounter : MonoBehaviour
    {
        private Canvas _canvas;
        private Text _text;
        private float _accum;
        private int _frames;

        private void Awake()
        {
            _canvas = HudKit.MakeCanvas("FpsCanvas", transform, 60);
            _text = HudKit.LabelAt(_canvas.transform, HudKit.Caption, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -10f), new Vector2(240f, 28f), HudKit.Amber, true);
            _canvas.gameObject.SetActive(GraphicsSettingsStore.Current.FpsCounter);
        }

        private void OnEnable() => GraphicsSettingsStore.Changed.Subscribe(OnChanged);

        private void OnDisable() => GraphicsSettingsStore.Changed.Unsubscribe(OnChanged);

        private void OnChanged(GraphicsSettings s) => _canvas.gameObject.SetActive(s.FpsCounter);

        private void Update()
        {
            _accum += Time.unscaledDeltaTime;
            _frames++;
            if (_accum < 0.5f) return;
            if (_canvas.gameObject.activeSelf) _text.text = Mathf.RoundToInt(_frames / _accum) + " fps  " + (_accum / _frames * 1000f).ToString("0.0") + " ms";
            _accum = 0f;
            _frames = 0;
        }
    }
}
