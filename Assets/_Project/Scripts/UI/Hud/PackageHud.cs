using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>Pure text/screen maths for the package HUD (testable without a canvas).</summary>
    public static class PackageHudText
    {
        public static string Counter(int count, int total) => "PACKAGES  " + count + "/" + total;

        public static string Loaded(PackageProgress p, string place) => "Package " + p.Count + "/" + p.Total + " on the trailer: " + place;

        public const string CarryLine = "<color=#F5C747>CARRYING A PACKAGE</color>   Take it to the trailer";

        public const string AllLoaded = "All packages aboard: deliver them to the Harbour";

        public const string FellOff = "A package fell off the trailer!";

        public static string Need(int missing) => missing == 1 ? "Need 1 more package" : "Need " + missing + " more packages";

        /// <summary>Clamps a viewport point (0..1, may be outside or behind the camera) to an on-screen margin; behind-camera points are mirrored to the bottom.</summary>
        public static Vector2 EdgeClamp(Vector2 viewport, bool behind, float margin)
        {
            if (behind) viewport = new Vector2(1f - viewport.x, 0f);
            return new Vector2(Mathf.Clamp(viewport.x, margin, 1f - margin), Mathf.Clamp(viewport.y, margin, 1f - margin));
        }
    }

    /// <summary>
    /// Packages panel under the integrity bar (one small crate icon per package that fills in while it rests on the trailer deck, plus n/10), loaded / refused-delivery toasts
    /// (through <see cref="HudEvents.Toast"/>) and a floating objective marker (diamond + name and distance, clamped to the screen edge).
    /// Updated by events; per frame it only re-projects one point and eases the pop of a just-loaded icon.
    /// </summary>
    public sealed class PackageHud : MonoBehaviour
    {
        private const int MaxIcons = 12;
        private int _lastCount;
        private const float PopSeconds = 0.5f;
        private static readonly Color Empty = new Color(0.55f, 0.62f, 0.72f, 0.28f);

        private GameObject _root, _row;
        private bool _near;
        private Canvas _canvas;
        private Text _counter, _markerName, _markerDist;
        private RectTransform _marker, _markerPill;
        private CanvasGroup _markerGroup;
        private RectTransform _pointer;
        private bool _nameShown = true;
        private float _fullPillWidth = 220f;
        private static readonly string[] MetreText = new string[400], KmText = new string[300];
        private string _shownName;
        private float _markerAlpha;
        private readonly Image[] _icons = new Image[MaxIcons];
        private readonly float[] _pop = new float[MaxIcons];
        private ObjectiveInfo _objective;
        private Camera _camera;
        private int _shownBucket = -1;
        private int _iconCount;
        private RectTransform _carryPill;
        private Text _carryLabel;
        private bool _carrying;

        public string CounterText => _counter != null ? _counter.text : null;

        private void Awake() => Build();

        private void OnEnable()
        {
            PackageEvents.Changed.Subscribe(OnChanged);
            PackageEvents.DeliveryBlocked.Subscribe(OnBlocked);
            PackageEvents.Objective.Subscribe(OnObjective);
            PackageEvents.Carrying.Subscribe(OnCarrying);
            HudEvents.Paused.Subscribe(OnPaused);
        }

        private void OnDisable()
        {
            PackageEvents.Changed.Unsubscribe(OnChanged);
            PackageEvents.DeliveryBlocked.Unsubscribe(OnBlocked);
            PackageEvents.Objective.Unsubscribe(OnObjective);
            PackageEvents.Carrying.Unsubscribe(OnCarrying);
            HudEvents.Paused.Unsubscribe(OnPaused);
        }

        private bool _paused;

        private void OnPaused(bool on) => _paused = on;

        public void Build()
        {
            if (_root != null) return;
            _canvas = HudKit.MakeAmbientCanvas("PackageHudCanvas", transform, 5);
            _root = _canvas.gameObject;
            int total = Mathf.Min(MaxIcons, PickupTuning.Total);
            _iconCount = total;
            // one compact chip hung directly under the cargo value card in the same card style, shown only once carrying or near the goals
            float rowW = (total - 1) * 22f + 18f, chipW = Mathf.Max(rowW + 98f, 328f); // same width as the cargo card above
            RectTransform card = HudKit.Card(_root.transform, "Packages", new Vector2(chipW, 36f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(HudKit.Safe + 78f + 6f)));
            _row = card.gameObject;
            for (int i = 0; i < total; i++)
            {
                RectTransform box = HudKit.Rect(card, "Icon", new Vector2(20f, 20f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(23f + i * 22f, 0f));
                _icons[i] = HudKit.Fill(box, "Box", Empty, null);
                _icons[i].sprite = HudKit.CrateIcon;
                _icons[i].preserveAspect = true;
            }

            _counter = HudKit.LabelAt(card, HudKit.Caption, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(60f, 26f), HudKit.Cream, true);
            _counter.text = "0/" + PickupTuning.Total;
            _row.SetActive(false);

            // The waypoint is ONE unit on its own nested canvas (it moves every frame, so it must not re-batch the static rows): a pointer plus a name/distance pill.
            _marker = HudKit.Rect(_root.transform, "Waypoint", new Vector2(30f, 30f), Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero);
            HudKit.Dynamic(_marker);
            _markerGroup = _marker.gameObject.AddComponent<CanvasGroup>();
            _markerGroup.blocksRaycasts = false;
            var diamond = HudKit.Fill(_marker, "Pointer", HudKit.Accent, null);
            diamond.sprite = HudKit.Diamond;
            _markerPill = HudKit.Card(_marker, "Pill", new Vector2(220f, 34f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, 22f));
            _markerName = HudKit.LabelAt(_markerPill, HudKit.Caption, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(150f, 30f), HudKit.Cream, true);
            _markerDist = HudKit.LabelAt(_markerPill, HudKit.Caption, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(80f, 30f), HudKit.Accent, true);
            _pointer = diamond.rectTransform;
            _marker.gameObject.SetActive(false);

            // carry state: a pill above the key hint bar while a package is in the player's hands
            _carryPill = HudKit.Card(_root.transform, "CarryPill", new Vector2(420f, 44f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, HudKit.Safe + 70f));
            _carryLabel = HudKit.Label(_carryPill, HudKit.Body, TextAnchor.MiddleCenter, HudKit.Cream, true);
            _carryLabel.supportRichText = true;
            _carryLabel.text = PackageHudText.CarryLine;
            _carryPill.gameObject.SetActive(false);
        }

        public void OnCarrying(bool carrying)
        {
            Build();
            _carrying = carrying;
            _carryPill.gameObject.SetActive(carrying);
            RefreshRow();
        }

        public void OnChanged(PackageProgress p)
        {
            Build();
            _counter.text = p.Count + "/" + p.Total;
            for (int i = 0; i < _iconCount; i++)
            {
                bool loaded = ((p.Mask >> i) & 1) != 0;
                if (loaded && _icons[i].color.a < 0.9f) _pop[i] = PopSeconds;
                _icons[i].color = loaded ? Color.white : Empty;
                if (!loaded) _icons[i].transform.parent.localScale = Vector3.one;
            }

            if (p.Count == p.Total && p.LastIndex >= 0 && _lastCount < p.Total)
                HudEvents.Toast.Raise(new HudToast(PackageHudText.AllLoaded, ToastTone.Good));
            else if (p.LastIndex >= 0 && p.LastIndex < PickupTuning.Total)
                HudEvents.Toast.Raise(new HudToast(PackageHudText.Loaded(p, FragileCargo.Core.Level.LevelContext.Current.CheckpointNames[PickupTuning.CampOf(p.LastIndex)]), ToastTone.Good));
            else if (p.LastIndex == PackageProgress.LostFromDeck && p.Count < _lastCount)
                HudEvents.Toast.Raise(new HudToast(PackageHudText.FellOff, ToastTone.Warn));
            _lastCount = p.Count;
            RefreshRow();
        }

        private void RefreshRow()
        {
            bool show = _lastCount > 0 || _near || _carrying;
            if (_row.activeSelf != show) _row.SetActive(show);
        }

        public void OnBlocked(int missing)
        {
            Build();
            HudEvents.Toast.Raise(new HudToast(PackageHudText.Need(missing), ToastTone.Warn));
        }

        public void OnObjective(ObjectiveInfo info)
        {
            Build();
            _objective = info;
            _near = info.Active && info.Distance < 150f;
            RefreshRow();
            _marker.gameObject.SetActive(false); // owner: no on-screen checkpoint marker
            return;
        }

        private void UnusedMarkerText(ObjectiveInfo info)
        {
            if (!ReferenceEquals(info.Label, _shownName))
            {
                _shownName = info.Label;
                _markerName.text = info.Label;
                _markerName.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(_markerName.preferredWidth) + 4f, 30f);
                _fullPillWidth = _markerName.rectTransform.sizeDelta.x + 14f + 12f + 72f + 14f;
                _markerPill.sizeDelta = new Vector2(_nameShown ? _fullPillWidth : 100f, 34f);
                _shownBucket = -1;
            }

            // 5 m buckets under 2 km, 0.1 km above: the text changes (and rebuilds) at most every few metres, from a cache, so steady frames allocate nothing
            float d = info.Distance;
            int bucket = d < 2000f ? Mathf.RoundToInt(d / 5f) : 1000 + Mathf.Min(299, Mathf.RoundToInt(d / 100f));
            if (bucket == _shownBucket) return;
            _shownBucket = bucket;
            _markerDist.text = DistanceText(d);
        }

        private static string DistanceText(float metres)
        {
            if (metres < 2000f)
            {
                int i = Mathf.Min(399, Mathf.RoundToInt(metres / 5f));
                return MetreText[i] ?? (MetreText[i] = i * 5 + " m");
            }

            int k = Mathf.Min(299, Mathf.RoundToInt(metres / 100f));
            return KmText[k] ?? (KmText[k] = (k / 10f).ToString("0.0") + " km");
        }

        private void Update()
        {
            for (int i = 0; i < _iconCount; i++)
            {
                if (_pop[i] <= 0f) continue;
                _pop[i] -= Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_pop[i] / PopSeconds);
                _icons[i].transform.parent.localScale = Vector3.one * (1f + 0.45f * t * t);
            }

            return; // owner: no checkpoint markers or pointers on the HUD (the minimap / big map carry the objective)
#pragma warning disable CS0162
            if (_marker == null || !_objective.Active) return;
            if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if (_camera == null) return;
            // hidden under pause / the big map, and once you are practically there (the world already shows it)
            Vector3 vp = _camera.WorldToViewportPoint(_objective.Target + Vector3.up * 3f);
            bool behind = vp.z < 0f;
            bool inside = !behind && vp.x > 0.06f && vp.x < 0.94f && vp.y > 0.2f && vp.y < 0.76f && _objective.Distance < 60f; // far goals are a small chip on the horizon band, not a label floating over the road
            bool wanted = !_paused && !MapEvents.IsOpen && _objective.Distance > 18f;
            _markerAlpha = Mathf.MoveTowards(_markerAlpha, wanted ? (inside ? 0.95f : 0.97f) : 0f, 5f * Time.unscaledDeltaTime);
            _markerGroup.alpha = _markerAlpha;
            if (_markerAlpha <= 0f)
            {
                if (_marker.gameObject.activeSelf) _marker.gameObject.SetActive(false);
                return;
            }

            Vector2 clamped = PackageHudText.EdgeClamp(new Vector2(vp.x, vp.y), behind, 0.08f);
            clamped.y = _objective.Distance < 60f ? Mathf.Clamp(clamped.y, 0.18f, 0.74f) : Mathf.Clamp(Mathf.Max(clamped.y, 0.66f), 0.66f, 0.74f); // far: pinned to the horizon band // clear of the hint bar below and the cargo / packages cards above
            float scale = Mathf.Max(0.01f, _canvas.scaleFactor);
            var pixels = new Vector2(clamped.x * Screen.width / scale, clamped.y * Screen.height / scale);
            // off-screen the pointer already says where; drop the name so the edge marker is a small distance chip instead of a label parked over the scene
            if (inside != _nameShown)
            {
                _nameShown = inside;
                _markerName.gameObject.SetActive(inside);
                _markerPill.sizeDelta = new Vector2(inside ? _fullPillWidth : 96f, inside ? 34f : 30f);
                _markerDist.fontSize = HudKit.Caption;
                _markerDist.alignment = inside ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                _markerDist.rectTransform.sizeDelta = new Vector2(inside ? 80f : 90f, 28f);
                _markerDist.rectTransform.anchoredPosition = new Vector2(inside ? -14f : 0f, 0f);
                _markerDist.rectTransform.anchorMin = _markerDist.rectTransform.anchorMax = new Vector2(inside ? 1f : 0.5f, 0.5f);
                _markerDist.rectTransform.pivot = new Vector2(inside ? 1f : 0.5f, 0.5f);
            }

            float half = _markerPill.sizeDelta.x * 0.5f + 8f, canvasWidth = Screen.width / scale;
            _marker.anchoredPosition = pixels;
            // keep the pill inside the screen: slide it, not the pointer
            float slide = Mathf.Clamp(pixels.x, half, Mathf.Max(half, canvasWidth - half)) - pixels.x;
            _markerPill.anchoredPosition = new Vector2(slide, inside ? 22f : 30f);
            if (inside)
            {
                _pointer.localRotation = Quaternion.identity;
                _pointer.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.unscaledTime * 4f));
            }
            else
            {
                // off-screen: a flattened diamond that points the way, rotated toward the target's bearing
                Vector2 dir = new Vector2(vp.x - 0.5f, behind ? -1f : vp.y - 0.5f);
                float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                _pointer.localRotation = Quaternion.Euler(0f, 0f, ang);
                _pointer.localScale = new Vector3(0.6f, 1.0f, 1f);
            }

            if (!_marker.gameObject.activeSelf) _marker.gameObject.SetActive(true);
#pragma warning restore CS0162
        }
    }
}
