using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// The always-on minimap, top right: a round window (about 220 px at 1080p, 250 m radius) on the baked map, centred on the local player (the car while driving),
    /// turning with the camera (heading-up) unless north-up is on. Shows markers from <see cref="MapMarkers"/>, the faint 100 m checkpoint dots with the next one highlighted,
    /// a range ring and a pointer at the border to the next objective. Positions are re-projected each frame (no allocations); styling and the caption refresh at 10 Hz.
    /// </summary>
    public sealed class Minimap : MonoBehaviour
    {
        public const float RadiusMetres = 250f;
        private const float Diameter = 224f, CardW = 248f, TickSeconds = 0.1f;

        private MapView _view;
        private RectTransform _card, _compass;
        private Text _caption, _northText;
        private float _nextTick;

        public bool Built => _view != null;
        public string CaptionText => _caption != null ? _caption.text : null;

        private void Awake() => Build();

        private void OnEnable()
        {
            MapProgress.Subscribe();
            Build();
        }

        public void Build()
        {
            if (_view != null) return;
            Canvas canvas = HudKit.MakeAmbientCanvas("MinimapCanvas", transform, 5);
            _card = HudKit.Rect(canvas.transform, "Minimap", new Vector2(CardW, Diameter + 8f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-HudKit.Safe + 12f, -HudKit.Safe)); // circle only, no panel

            // soft drop shadow so the round window lifts off bright canopy and sky
            Image drop = HudKit.Fill(_card, "Drop", HudKit.Shadow, HudKit.SoftShadow);
            drop.rectTransform.anchorMin = drop.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            drop.rectTransform.pivot = new Vector2(0.5f, 1f);
            drop.rectTransform.sizeDelta = new Vector2(Diameter + 40f, Diameter + 40f);
            drop.rectTransform.anchoredPosition = new Vector2(0f, 16f);
            // bezel: the same slate glass and hairline rim as every other HUD card, so the round window reads as part of the set
            Bezel(_card, "Bezel", Diameter + 18f, HudKit.PanelDeep, MapIcons.Disc);
            Bezel(_card, "BezelRim", Diameter + 18f, HudKit.Rim, MapIcons.Ring);
            RectTransform disc = HudKit.Rect(_card, "Window", new Vector2(Diameter, Diameter), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f));
            Image mask = disc.gameObject.AddComponent<Image>();
            mask.sprite = MapIcons.Disc;
            mask.color = new Color(0.11f, 0.15f, 0.14f, 1f); // dark backdrop for anything outside the map
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            _view = new MapView(disc, 1f, false);
            _view.SetEdgeRadius(Diameter * 0.5f - 12f);

            Image range = Ring(disc, "Range", Diameter * 0.5f, new Color(1f, 1f, 1f, 0.22f));
            range.rectTransform.SetAsLastSibling();
            Image frame = Ring(_card, "Frame", Diameter + 6f, new Color(0.88f, 0.92f, 0.98f, 0.40f));
            frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            frame.rectTransform.pivot = new Vector2(0.5f, 1f);
            frame.rectTransform.anchoredPosition = new Vector2(0f, -4f + 3f);

            // fixed bearing ticks on the bezel (screen up / right / down / left); the N badge rides them
            for (int i = 0; i < 4; i++)
            {
                RectTransform tick = HudKit.Rect(_card, "Tick" + i, new Vector2(2f, 7f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero);
                float a = i * Mathf.PI * 0.5f, tr = Diameter * 0.5f + 5.5f;
                tick.anchoredPosition = new Vector2(Mathf.Sin(a) * tr, -4f - Diameter * 0.5f + Mathf.Cos(a) * tr);
                tick.localRotation = Quaternion.Euler(0f, 0f, -90f * i);
                HudKit.Fill(tick, "Line", HudKit.Muted, null);
            }

            _compass = HudKit.Rect(disc, "North", new Vector2(24f, 24f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            Image badge = HudKit.Fill(_compass, "Badge", HudKit.PanelDeep, null);
            badge.sprite = MapIcons.Disc;
            _northText = HudKit.Label(_compass, 15, TextAnchor.MiddleCenter, HudKit.Amber, true);
            _northText.text = "N";

            // no caption / key cap: the waypoint marker already names the objective with its distance, and the map key lives in the controls sheet
            _caption = HudKit.LabelAt(_card, HudKit.Caption, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(150f, 34f), HudKit.Cream, true);
            _caption.gameObject.SetActive(false);
            _caption.text = string.Empty;
        }

        private static Image Bezel(RectTransform card, string name, float diameter, Color colour, Sprite sprite)
        {
            RectTransform rect = HudKit.Rect(card, name, new Vector2(diameter, diameter), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f + (diameter - Diameter) * 0.5f)); // concentric with the map window
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private static Image Ring(Transform parent, string name, float diameter, Color colour)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(diameter, diameter);
            var image = rect.GetComponent<Image>();
            image.sprite = MapIcons.Ring;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private void LateUpdate()
        {
            if (_view == null) return;
            Vector3 focus = MapMarkers.HasFocus ? MapMarkers.FocusPosition : FragileCargo.Core.Level.LevelContext.Current.BaseCamp;
            float rotation = MapEvents.IsNorthUp ? 0f : MapMarkers.ViewYaw;
            float scale = Diameter * 0.5f / RadiusMetres;
            MapMarkers.Refresh();
            _view.Place(new Vector2(focus.x, focus.z), rotation, scale, Vector2.zero);
            _view.Layout(new Rect(-Diameter * 0.6f, -Diameter * 0.6f, Diameter * 1.2f, Diameter * 1.2f));

            // N marker rides the rim of the window at the world's north
            float rad = rotation * Mathf.Deg2Rad, r = Diameter * 0.5f - 11f;
            _compass.anchoredPosition = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad)) * r;

            float now = Time.unscaledTime;
            if (now < _nextTick) return;
            _nextTick = now + TickSeconds;
            MapProgress.Tick(focus);
            _view.Restyle();
        }
    }
}
