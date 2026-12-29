using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>
    /// The large map (M): a full-screen overlay with the whole 3.6 km route, live markers, a legend, progress and the next objective. Wheel zooms, dragging pans, right click
    /// recentres (all fed through <see cref="MapEvents"/> by the composition root). It does not pause the game. Built once, hidden when closed (no work while closed).
    /// </summary>
    public sealed class BigMap : MonoBehaviour
    {
        private const float ViewW = 800f, ViewH = 780f, CardW = 1380f, CardH = 900f, TickSeconds = 0.15f;
        private const float MinZoom = 1f, MaxZoom = 8f;

        private GameObject _root;
        private MapView _view;
        private Text _progressText, _objectiveText;
        private RectTransform _progressFill;
        private Vector2 _center;
        private float _zoom = 1f;
        private float _nextTick;
        private int _shownKm = -1, _shownMeters = -1;
        private string _shownLabel;
        private bool _built;

        public bool Visible => _root != null && _root.activeSelf;

        private static float FitScale => Mathf.Min(ViewW / MapRaster.WorldW, ViewH / MapRaster.WorldH);

        private void Awake() => Build();

        private void OnEnable()
        {
            MapProgress.Subscribe();
            MapEvents.Open.Subscribe(OnOpen);
            MapEvents.Pan.Subscribe(OnPan);
            MapEvents.Zoom.Subscribe(OnZoom);
            MapEvents.Recentre.Subscribe(OnRecentre);
        }

        private void OnDisable()
        {
            MapEvents.Open.Unsubscribe(OnOpen);
            MapEvents.Pan.Unsubscribe(OnPan);
            MapEvents.Zoom.Unsubscribe(OnZoom);
            MapEvents.Recentre.Unsubscribe(OnRecentre);
        }

        private void OnOpen(bool open)
        {
            Build();
            _root.SetActive(open);
            if (!open) return;
            _zoom = MinZoom;
            _center = new Vector2(FragileCargo.Core.Level.LevelContext.Current.MinX + MapRaster.WorldW * 0.5f, FragileCargo.Core.Level.LevelContext.Current.MinZ + MapRaster.WorldH * 0.5f);
            _shownKm = _shownMeters = -1;
            _nextTick = 0f;
        }

        private void OnPan(Vector2 pixels)
        {
            if (!Visible) return;
            float ui = Screen.height / HudKit.RefHeight;
            float scale = FitScale * _zoom;
            _center -= pixels / (ui * scale);
            ClampCenter();
        }

        private void OnZoom(float steps)
        {
            if (!Visible) return;
            _zoom = Mathf.Clamp(_zoom * Mathf.Pow(1.25f, steps), MinZoom, MaxZoom);
            ClampCenter();
        }

        private void OnRecentre(bool focusPlayer)
        {
            if (!Visible) return;
            if (MapMarkers.HasFocus)
            {
                _zoom = Mathf.Max(_zoom, 3f);
                _center = new Vector2(MapMarkers.FocusPosition.x, MapMarkers.FocusPosition.z);
            }
            else
            {
                _zoom = MinZoom;
                _center = new Vector2(FragileCargo.Core.Level.LevelContext.Current.MinX + MapRaster.WorldW * 0.5f, FragileCargo.Core.Level.LevelContext.Current.MinZ + MapRaster.WorldH * 0.5f);
            }

            ClampCenter();
        }

        private void ClampCenter()
        {
            _center.x = Mathf.Clamp(_center.x, FragileCargo.Core.Level.LevelContext.Current.MinX, FragileCargo.Core.Level.LevelContext.Current.MaxX);
            _center.y = Mathf.Clamp(_center.y, FragileCargo.Core.Level.LevelContext.Current.MinZ, FragileCargo.Core.Level.LevelContext.Current.MaxZ);
        }

        public void Build()
        {
            if (_built) return;
            _built = true;
            Canvas canvas = HudKit.MakeCanvas("BigMapCanvas", transform, 14);
            _root = canvas.gameObject;
            Image dim = HudKit.Fill(canvas.transform, "Dim", new Color(0f, 0f, 0f, 0.62f), null);
            dim.raycastTarget = false;
            RectTransform card = HudKit.Card(dim.rectTransform, "Panel", new Vector2(CardW, CardH), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, HudKit.Panel);

            Text title = HudKit.LabelAt(card, HudKit.Heading, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -18f), new Vector2(400f, 44f), HudKit.Cream, true);
            title.text = "MAP";
            Text sub = HudKit.LabelAt(card, HudKit.Caption, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(120f, -18f), new Vector2(500f, 44f), HudKit.Muted);
            sub.text = LevelText.MapSubtitle;

            RectTransform rule = HudKit.Rect(card, "HeaderRule", new Vector2(CardW - 72f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -68f));
            HudKit.Fill(rule, "Line", HudKit.Rim, null);

            RectTransform frame = HudKit.Rect(card, "Frame", new Vector2(ViewW, ViewH), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -84f));
            HudKit.Fill(frame, "Back", new Color(0.11f, 0.15f, 0.14f, 1f), HudKit.RoundSmall);
            RectTransform viewport = HudKit.Rect(frame, "Viewport", new Vector2(ViewW, ViewH), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();
            _view = new MapView(viewport, 1.15f, true);
            HudKit.Fill(frame, "Rim", HudKit.Rim, HudKit.SmallRing);

            BuildSide(card);
            _root.SetActive(false);
        }

        private void BuildSide(RectTransform card)
        {
            const float x = 876f, w = 468f;
            float y = -90f;
            Section(card, x, -82f, w, 180f);   // next stop + progress
            Section(card, x, -268f, w, 326f);  // legend
            Section(card, x, -656f, w, 224f);  // controls
            Text head = HudKit.LabelAt(card, HudKit.Small, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, 24f), HudKit.Muted, true);
            head.text = "NEXT";
            y -= 24f;
            _objectiveText = HudKit.LabelAt(card, 32, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, 46f), HudKit.Accent, true);
            y -= 64f;
            head = HudKit.LabelAt(card, HudKit.Small, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, 24f), HudKit.Muted, true);
            head.text = "ROUTE PROGRESS";
            y -= 28f;
            HudKit.Bar(card, "Progress", new Vector2(w, 12f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), HudKit.Good, out _progressFill, out _);
            y -= 18f;
            _progressText = HudKit.LabelAt(card, HudKit.Caption, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, 28f), HudKit.Cream);
            y -= 54f;

            head = HudKit.LabelAt(card, HudKit.Small, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, 24f), HudKit.Muted, true);
            head.text = "LEGEND";
            y -= 32f;
            LegendRow(card, x, ref y, MapIcons.Arrow, HudKit.Accent, 0f, "You");
            LegendRow(card, x, ref y, MapIcons.Arrow, new Color(0.55f, 0.86f, 0.97f), 0f, "Teammates");
            LegendRow(card, x, ref y, MapIcons.Car, HudKit.Cream, 0f, "Car");
            LegendRow(card, x, ref y, MapIcons.Trailer, HudKit.Cardboard, 0f, "Trailer with the crate");
            LegendRow(card, x, ref y, MapIcons.Square, HudKit.Amber, 45f, "Pickup point; grey once loaded");
            LegendRow(card, x, ref y, MapIcons.Star, HudKit.Accent, 0f, LevelText.GoalName + ", the goal");
            LegendRow(card, x, ref y, MapIcons.Square, HudKit.Cardboard, 45f, "Package or loot pile");
            LegendRow(card, x, ref y, MapIcons.Trailer, new Color(0.98f, 0.96f, 0.88f), 90f, "Bridge (red: broken, needs a plank)");

            // key hints along the bottom of the right column
            float hy = 24f;
            Hint(card, x, hy + 0f, MapEvents.KeyNorth, "Minimap: turns with the camera / north up");
            Hint(card, x, hy + 40f, "Right click", "Recentre on you");
            Hint(card, x, hy + 80f, "Drag", "Pan the map");
            Hint(card, x, hy + 120f, "Scroll", "Zoom");
            Hint(card, x, hy + 160f, MapEvents.KeyMap + " or Esc", "Close the map (the game keeps running)");
        }

        private static void Section(RectTransform card, float x, float y, float w, float h)
        {
            RectTransform r = HudKit.Rect(card, "Section", new Vector2(w + 28f, h), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x - 14f, y));
            HudKit.Fill(r, "Back", new Color(1f, 1f, 1f, 0.04f), HudKit.Round);
            HudKit.Fill(r, "Rim", new Color(0.85f, 0.90f, 0.97f, 0.12f), HudKit.Ring);
        }

        private static void LegendRow(RectTransform card, float x, ref float y, Sprite sprite, Color colour, float rotation, string text)
        {
            var rect = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(card, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f); // rotate about the centre so diamonds stay on their row
            rect.sizeDelta = new Vector2(24f, 24f);
            rect.anchoredPosition = new Vector2(x + 16f, y - 16f);
            rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
            var image = rect.GetComponent<Image>();
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            Text label = HudKit.LabelAt(card, HudKit.Caption, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x + 44f, y - 2f), new Vector2(420f, 28f), HudKit.Cream);
            label.text = text;
            y -= 34f;
        }

        private static void Hint(RectTransform card, float x, float fromBottom, string key, string text)
        {
            var row = new KeyHintRow(card, HudKit.Caption);
            row.Root.anchorMin = row.Root.anchorMax = Vector2.zero;
            row.Root.anchoredPosition = new Vector2(x, fromBottom + 14f);
            row.Set(key.Replace(" or ", " ").Replace("Right click", "RMB"), text);
        }

        private void LateUpdate()
        {
            if (!Visible) return;
            MapMarkers.Refresh();
            float scale = FitScale * _zoom;
            _view.Place(_center, 0f, scale, Vector2.zero);
            _view.Layout(new Rect(-ViewW * 0.5f - 40f, -ViewH * 0.5f - 40f, ViewW + 80f, ViewH + 80f));

            float now = Time.unscaledTime;
            if (now < _nextTick) return;
            _nextTick = now + TickSeconds;
            if (MapMarkers.HasFocus) MapProgress.Tick(MapMarkers.FocusPosition);
            _view.Restyle();

            float arc = MapProgress.ReachedArc, total = FragileCargo.Core.Level.LevelContext.Current.TrackLength;
            HudKit.SetBar(_progressFill, arc / total);
            int km10 = Mathf.RoundToInt(arc / 100f);
            if (km10 != _shownKm)
            {
                _shownKm = km10;
                _progressText.text = (arc / 1000f).ToString("0.0") + " of " + (total / 1000f).ToString("0.0") + " km";
            }

            if (MapProgress.ObjectiveActive)
            {
                int m = Mathf.RoundToInt(MapProgress.ObjectiveDistance / 10f) * 10;
                if (m != _shownMeters || !ReferenceEquals(_shownLabel, MapProgress.ObjectiveLabel))
                {
                    _shownMeters = m;
                    _shownLabel = MapProgress.ObjectiveLabel;
                    _objectiveText.text = (_shownLabel ?? "Next stop") + "   " + (m >= 1000 ? (m / 1000f).ToString("0.0") + " km" : m + " m");
                }
            }
        }
    }
}
