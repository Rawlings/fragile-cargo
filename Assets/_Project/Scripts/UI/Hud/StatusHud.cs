using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>Speed as bare numerals (bottom right), shown only while driving; updates from events and only touches text when the value changes.</summary>
    public sealed class StatusHud : MonoBehaviour
    {
        private static readonly string[] SpeedStrings = new string[400];

        private Text _speed;
        private GameObject _root;
        private int _lastSpeed = -1;

        public string SpeedText => _speed != null ? _speed.text : null;

        private void Awake() => Build();

        private void OnEnable()
        {
            HudEvents.SpeedKmh.Subscribe(OnSpeed);
            HudEvents.Mode.Subscribe(OnMode);
        }

        private void OnDisable()
        {
            HudEvents.SpeedKmh.Unsubscribe(OnSpeed);
            HudEvents.Mode.Unsubscribe(OnMode);
        }

        public void Build()
        {
            if (_speed != null) return;
            Canvas canvas = HudKit.MakeAmbientCanvas("StatusCanvas", transform, 5);
            RectTransform speed = HudKit.Rect(canvas.transform, "Speed", new Vector2(220f, 72f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-HudKit.Safe, HudKit.Safe));
            _root = speed.gameObject;
            _speed = HudKit.LabelAt(speed, 54, TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-62f, 0f), new Vector2(150f, 66f), HudKit.Cream, true);
            _speed.text = "0";
            Text unit = HudKit.LabelAt(speed, HudKit.Caption, TextAnchor.LowerLeft, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 6f), new Vector2(56f, 28f), HudKit.Muted, true);
            unit.text = "km/h";
            _root.SetActive(false); // only while driving
        }

        private void OnMode(ControlMode mode)
        {
            Build();
            _root.SetActive(false); // owner: no persistent HUD numbers; speed is felt, not read
        }

        private void OnSpeed(int kmh)
        {
            Build();
            if (kmh == _lastSpeed) return;
            _lastSpeed = kmh;
            int clamped = Mathf.Clamp(kmh, 0, SpeedStrings.Length - 1);
            _speed.text = SpeedStrings[clamped] ?? (SpeedStrings[clamped] = clamped.ToString());
        }
    }
}
