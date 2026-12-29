using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FragileCargo.UI
{
    /// <summary>Loads the baked map image (Resources "UI/Map/MapBase"); when it is missing renders a small one from the level data at runtime. Shared by both views.</summary>
    public static class MapTexture
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _tex = default;
        }

        public const int FallbackWidth = 420;
        private static Texture2D _tex;

        public static Texture2D Get()
        {
            if (_tex != null) return _tex;
            string levelName = FragileCargo.Core.Level.LevelContext.Current.Name;
            _tex = Resources.Load<Texture2D>(levelName == "Amazon" ? "UI/Map/MapBase" : "UI/Map/MapBase_" + levelName); // each level bakes its own map image
            if (_tex != null) return _tex;
            int w = FallbackWidth, h = MapRaster.HeightFor(w);
            _tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _tex.SetPixels32(MapRaster.Render(w));
            _tex.Apply(false, true);
            return _tex;
        }
    }

    /// <summary>
    /// Draws the map into a viewport: the baked image (one scaled/rotated RawImage), the faint ~100 m checkpoint dots, and pooled marker icons from <see cref="MapMarkers"/>.
    /// Icons live in an unscaled overlay layer and are positioned by projection, so they stay crisp at any zoom. Allocation-free per frame.
    /// Screen units are 1080p canvas units; <c>scale</c> is canvas units per metre; <c>rotation</c> is the CCW angle applied to the world (camera yaw = heading-up).
    /// </summary>
    public sealed class MapView
    {
        private const int MaxSlots = 72;

        private sealed class Slot
        {
            public RectTransform Root;
            public Image Icon, Halo;
            public Text Label;
            public MapMarker Marker;
            public float Size;
            public bool Upright; // icon never turns with a heading (pins)
        }

        private readonly RectTransform _viewport, _world, _overlay;
        private readonly Slot[] _slots = new Slot[MaxSlots];
        private readonly RectTransform[] _dots;
        private readonly Image[] _dotImages;
        private readonly Image _objectiveRing, _objectiveDiamond, _edgeArrow;
        private readonly float _iconScale;
        private readonly bool _labels;
        private int _used;
        private Vector2 _focus, _pan;
        private float _rotation, _scale = 0.5f;
        private float _edgeRadius;
        private int _styleSeen = -1, _markerVersionSeen = -1;

        public RectTransform Viewport => _viewport;
        public float Scale => _scale;

        public MapView(RectTransform viewport, float iconScale, bool labels)
        {
            _viewport = viewport;
            _iconScale = iconScale;
            _labels = labels;

            _world = HudKit.Rect(viewport, "World", new Vector2(MapRaster.WorldW, MapRaster.WorldH), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var raw = _world.gameObject.AddComponent<RawImage>();
            raw.texture = MapTexture.Get();
            raw.raycastTarget = false;

            _overlay = HudKit.Rect(viewport, "Overlay", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            _overlay.anchorMin = Vector2.zero;
            _overlay.anchorMax = Vector2.one;
            _overlay.offsetMin = _overlay.offsetMax = Vector2.zero;

            _dots = new RectTransform[MapProgress.DotCount];
            _dotImages = new Image[MapProgress.DotCount];
            for (int i = 0; i < _dots.Length; i++)
            {
                _dotImages[i] = Icon(_overlay, "Dot", HudKit.Circle, 6f);
                _dots[i] = _dotImages[i].rectTransform;
            }

            _objectiveRing = Icon(_overlay, "ObjectiveRing", HudKit.CircleRing, 38f);
            _objectiveRing.color = HudKit.Accent;
            _objectiveDiamond = Icon(_overlay, "Objective", HudKit.Diamond, 18f);
            _objectiveDiamond.color = HudKit.Accent;

            for (int i = 0; i < MaxSlots; i++)
            {
                RectTransform root = HudKit.Rect(_overlay, "M", new Vector2(8f, 8f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
                Image halo = Icon(root, "Halo", MapIcons.Disc, 30f); // dark disc behind places and vehicles so they read on any ground
                halo.color = new Color(0.05f, 0.07f, 0.10f, 0.72f);
                Image icon = Icon(root, "Icon", MapIcons.Arrow, 24f);
                _slots[i] = new Slot { Root = root, Icon = icon, Halo = halo };
                root.gameObject.SetActive(false);
            }

            _edgeArrow = Icon(_overlay, "Edge", MapIcons.Chevron, 22f);
            _edgeArrow.color = HudKit.Accent;
            _edgeArrow.gameObject.SetActive(false);
        }

        private static Image Icon(Transform parent, string name, Sprite sprite, float size)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            var image = rect.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Radius (view units) at which an off-view objective is shown as an edge arrow; 0 disables it (the large map).</summary>
        public void SetEdgeRadius(float radius) => _edgeRadius = radius;

        // ---- projection -----------------------------------------------------------------------------------------------

        public Vector2 Project(float x, float z)
        {
            float vx = (x - _focus.x) * _scale, vz = (z - _focus.y) * _scale;
            float rad = _rotation * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector2(c * vx - s * vz, s * vx + c * vz) + _pan;
        }

        /// <summary>Position the map: the world point <paramref name="focus"/> (x, z) is at the viewport centre (plus <paramref name="pan"/> view units).</summary>
        public void Place(Vector2 focus, float rotation, float scale, Vector2 pan)
        {
            _focus = focus;
            _rotation = rotation;
            _scale = scale;
            _pan = pan;
            _world.localScale = new Vector3(scale, scale, 1f);
            _world.localRotation = Quaternion.Euler(0f, 0f, rotation);
            _world.anchoredPosition = Project(FragileCargo.Core.Level.LevelContext.Current.MinX, FragileCargo.Core.Level.LevelContext.Current.MinZ);
        }

        // ---- per frame --------------------------------------------------------------------------------------------------

        /// <summary>Re-project dots and markers. Call after <see cref="Place"/>, every frame the view is visible.</summary>
        public void Layout(Rect clip)
        {
            if (_styleSeen != MapProgress.StyleVersion || _markerVersionSeen != MapMarkers.Version) Restyle();

            for (int i = 0; i < _dots.Length; i++)
            {
                Vector2 p = Project(MapProgress.DotPos[i].x, MapProgress.DotPos[i].y);
                bool on = false && clip.Contains(p); // no checkpoint dots
                if (_dotImages[i].enabled != on) _dotImages[i].enabled = on;
                if (on) _dots[i].anchoredPosition = p;
            }

            for (int i = 0; i < _used; i++)
            {
                Slot s = _slots[i];
                MapMarker m = s.Marker;
                Vector2 p = Project(m.Position.x, m.Position.z);
                s.Root.anchoredPosition = p;
                if (!s.Upright) s.Icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, _rotation - m.Yaw);
                else s.Icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f * (s.Icon.sprite == MapIcons.Square ? 1f : 0f));
            }

            bool obj = MapProgress.ObjectiveActive;
            _objectiveRing.enabled = _objectiveDiamond.enabled = obj;
            bool edge = false;
            if (obj)
            {
                Vector2 p = Project(MapProgress.ObjectiveTarget.x, MapProgress.ObjectiveTarget.z);
                _objectiveRing.rectTransform.anchoredPosition = _objectiveDiamond.rectTransform.anchoredPosition = p;
                float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 4f);
                _objectiveRing.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                if (_edgeRadius > 0f && p.magnitude > _edgeRadius)
                {
                    edge = true;
                    Vector2 d = p.normalized;
                    _edgeArrow.rectTransform.anchoredPosition = d * _edgeRadius;
                    _edgeArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                }
            }

            if (_edgeArrow.gameObject.activeSelf != edge) _edgeArrow.gameObject.SetActive(edge);
        }

        // ---- restyle (event driven: marker set or progress changed, plus the 10 Hz refresh) ---------------------------

        private static readonly MapMarkerKind[] Order =
        {
            MapMarkerKind.Pickup, MapMarkerKind.Other, MapMarkerKind.Camp, MapMarkerKind.Goal, MapMarkerKind.Barge, MapMarkerKind.Trailer, MapMarkerKind.Car, MapMarkerKind.Player,
        };

        public void Restyle()
        {
            _styleSeen = MapProgress.StyleVersion;
            _markerVersionSeen = MapMarkers.Version;

            int next = MapProgress.NextDot;
            for (int i = 0; i < _dotImages.Length; i++)
            {
                _dotImages[i].enabled = false; continue; // owner: no checkpoint markers
                bool reached = MapProgress.DotArc[i] <= MapProgress.ReachedArc, isNext = i == next;
                _dotImages[i].color = isNext ? HudKit.Accent : reached ? new Color(0.78f, 0.78f, 0.74f, 0.28f) : new Color(0.97f, 0.93f, 0.82f, 0.8f);
                float size = isNext ? 13f : reached ? 5f : 7f;
                _dots[i].sizeDelta = new Vector2(size, size) * _iconScale;
            }

            _used = 0;
            for (int pass = 0; pass < Order.Length; pass++)
            {
                for (int pass2 = 0; pass2 < 2; pass2++) // remote markers first, the local one on top
                {
                    for (int i = 0; i < MapMarkers.Count && _used < MaxSlots; i++)
                    {
                        MapMarker m = MapMarkers.At(i);
                        if (!m.Active || m.Kind != Order[pass] || m.Local != (pass2 == 1)) continue;
                        Setup(_slots[_used++], m);
                    }
                }
            }

            for (int i = _used; i < MaxSlots; i++) if (_slots[i].Root.gameObject.activeSelf) _slots[i].Root.gameObject.SetActive(false);
        }

        private void Setup(Slot s, MapMarker m)
        {
            s.Marker = m;
            if (!s.Root.gameObject.activeSelf) s.Root.gameObject.SetActive(true);
            Sprite sprite;
            Color colour;
            float size;
            s.Upright = false;
            switch (m.Kind)
            {
                case MapMarkerKind.Player:
                    sprite = MapIcons.Arrow;
                    colour = m.Local ? HudKit.Accent : new Color(0.55f, 0.86f, 0.97f);
                    size = m.Local ? 30f : 24f;
                    break;
                case MapMarkerKind.Car:
                    sprite = MapIcons.Car;
                    colour = HudKit.Cream;
                    size = 26f;
                    break;
                case MapMarkerKind.Trailer:
                    sprite = MapIcons.Trailer;
                    colour = HudKit.Cardboard;
                    size = 20f;
                    break;
                case MapMarkerKind.Camp:
                {
                    sprite = MapIcons.Square;
                    bool done = m.Tag >= 0 && (MapProgress.PackageMask & (1 << m.Tag)) != 0;
                    colour = done ? new Color(0.62f, 0.62f, 0.58f) : m.Tag < 0 ? HudKit.Cardboard : HudKit.Amber;
                    size = 22f;
                    s.Upright = true;
                    break;
                }
                case MapMarkerKind.Goal:
                    sprite = MapIcons.Star;
                    colour = HudKit.Accent;
                    size = 32f;
                    s.Upright = true;
                    break;
                case MapMarkerKind.Barge:
                    sprite = MapIcons.Trailer;
                    colour = new Color(0.45f, 0.78f, 0.85f);
                    size = 22f;
                    break;
                default:
                    sprite = MapIcons.Square;
                    colour = HudKit.Cardboard;
                    size = 14f;
                    s.Upright = true;
                    break;
            }

            s.Icon.sprite = sprite;
            s.Icon.color = colour;
            s.Size = size * _iconScale;
            s.Icon.rectTransform.sizeDelta = new Vector2(s.Size, s.Size);
            bool halo = m.Kind == MapMarkerKind.Camp || m.Kind == MapMarkerKind.Goal || m.Kind == MapMarkerKind.Car || (m.Kind == MapMarkerKind.Player && m.Local);
            s.Halo.enabled = halo;
            if (halo) s.Halo.rectTransform.sizeDelta = new Vector2(s.Size * 1.4f, s.Size * 1.4f);

            bool label = _labels && !string.IsNullOrEmpty(m.Label);
            if (label && s.Label == null)
            {
                s.Label = HudKit.LabelAt(s.Root, HudKit.Small, TextAnchor.UpperCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(220f, 22f), HudKit.Cream, true);
            }

            if (s.Label != null)
            {
                s.Label.gameObject.SetActive(label);
                if (label)
                {
                    s.Label.text = m.Label;
                    s.Label.rectTransform.anchoredPosition = new Vector2(0f, -s.Size * 0.55f - 1f);
                    s.Label.color = m.Kind == MapMarkerKind.Camp && m.Tag >= 0 && (MapProgress.PackageMask & (1 << m.Tag)) != 0 ? HudKit.Muted : HudKit.Cream;
                }
            }
        }
    }
}
