using System.Collections.Generic;
using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FragileCargo.Game
{
    /// <summary>
    /// Composition-root glue for the maps: registers the static pins (Base Camp, the three camps, the harbour goal), keeps markers for players, cars, trailers and the barge
    /// in step with the network (twice a second), publishes the local focus / camera heading every frame, and turns keys and the mouse into <see cref="MapEvents"/>
    /// (M open/close, N north-up, wheel zoom, drag pan, right click recentre). The game never pauses. Esc closing the map is handled by <see cref="HudDirector"/>.
    /// Launch options for scripted screenshots: <c>-showmap [fromSeconds]</c> holds the large map open for 12 s, <c>-mapcam</c> centres the maps on the camera (tour mode).
    /// </summary>
    public sealed class MapMarkerFeeder : MonoBehaviour
    {
        private const float SweepSeconds = 0.5f, ShowSeconds = 12f;

        private readonly List<Transform> _players = new List<Transform>(), _cars = new List<Transform>(), _trailers = new List<Transform>(), _barges = new List<Transform>();
        private readonly Dictionary<Transform, MapMarker> _tracked = new Dictionary<Transform, MapMarker>();
        private readonly List<Transform> _stale = new List<Transform>();
        private readonly List<MapMarker> _static = new List<MapMarker>();
        private MapMarker _cameraMarker;
        private Transform _localPlayer, _localCar;
        private Camera _camera;
        private float _nextSweep, _showAt = -1f, _startedAt;
        private bool _mapCam, _open;
        private int _stamp;
        private CursorLockMode _previousLock = CursorLockMode.Locked;

        private void Awake()
        {
            MapEvents.KeyMap = GameInput.Label(GameAction.Map);
            MapEvents.KeyNorth = GameInput.Label(GameAction.MapRotate);
            _startedAt = Time.realtimeSinceStartup;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "-mapcam") _mapCam = true;
                else if (a == "-showmap")
                {
                    float t = 10f;
                    if (i + 1 < args.Length) float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out t);
                    _showAt = t;
                }
            }

            _static.Add(MapMarkers.Register(MapMarkerKind.Camp, FragileCargo.Core.Level.LevelContext.Current.BaseCamp, "Base Camp"));
            for (int i = 0; i < FragileCargo.Core.Level.LevelContext.Current.Checkpoints.Length; i++)
                _static.Add(MapMarkers.Register(MapMarkerKind.Camp, FragileCargo.Core.Level.LevelContext.Current.Checkpoints[i], FragileCargo.Core.Level.LevelContext.Current.CheckpointNames[i], 0f, i));
            _static.Add(MapMarkers.Register(MapMarkerKind.Goal, FragileCargo.Core.Level.LevelContext.Current.DeliveryZone, FragileCargo.Core.Level.LevelContext.Current.DeliveryName));
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _static.Count; i++) MapMarkers.Unregister(_static[i]);
            foreach (KeyValuePair<Transform, MapMarker> kv in _tracked) MapMarkers.Unregister(kv.Value);
            _tracked.Clear();
            if (_cameraMarker != null) MapMarkers.Unregister(_cameraMarker);
            MapMarkers.HasFocus = false;
            if (_open) SetOpen(false);
        }

        private void SetOpen(bool open)
        {
            if (_open == open && MapEvents.IsOpen == open) return;
            _open = open;
            MapEvents.SetOpen(open);
            if (Application.isBatchMode) return;
            if (open)
            {
                if (Cursor.lockState != CursorLockMode.None) _previousLock = Cursor.lockState;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else Cursor.lockState = _previousLock;
        }

        private void Update()
        {
            float since = Time.realtimeSinceStartup - _startedAt;
            if (_showAt >= 0f) SetOpen(since >= _showAt && since < _showAt + ShowSeconds);
            else if (GameInput.Pressed(GameAction.Map)) SetOpen(!MapEvents.IsOpen);
            else if (_open && !MapEvents.IsOpen) { _open = false; if (!Application.isBatchMode) Cursor.lockState = _previousLock; } // closed from elsewhere (Esc)

            if (GameInput.Pressed(GameAction.MapRotate)) MapEvents.SetNorthUp(!MapEvents.IsNorthUp);

            if (MapEvents.IsOpen && Mouse.current != null && !Application.isBatchMode) ReadMouse();

            if (_camera == null) _camera = Camera.main;
            if (_camera != null) MapMarkers.ViewYaw = _camera.transform.eulerAngles.y;

            Transform focus = PickFocus();
            if (focus != null)
            {
                MapMarkers.HasFocus = true;
                MapMarkers.FocusPosition = focus.position;
                MapMarkers.FocusYaw = focus.eulerAngles.y;
            }
            else MapMarkers.HasFocus = false;

            if (Time.unscaledTime >= _nextSweep)
            {
                _nextSweep = Time.unscaledTime + SweepSeconds;
                Sweep();
            }
        }

        private void ReadMouse()
        {
            Mouse m = Mouse.current;
            float scroll = m.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f) MapEvents.Zoom.Raise(Mathf.Sign(scroll));
            Keyboard k = Keyboard.current;
            if (k != null && (k.equalsKey.wasPressedThisFrame || k.numpadPlusKey.wasPressedThisFrame)) MapEvents.Zoom.Raise(1f);
            if (k != null && (k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame)) MapEvents.Zoom.Raise(-1f);
            if (m.leftButton.isPressed)
            {
                Vector2 d = m.delta.ReadValue();
                if (d.sqrMagnitude > 0f) MapEvents.Pan.Raise(d);
            }

            if (m.rightButton.wasPressedThisFrame) MapEvents.Recentre.Raise(true);
        }

        private Transform PickFocus()
        {
            if (_mapCam && _camera != null) return _camera.transform;
            if (PlayerBridge.LocalDriving && _localCar != null) return _localCar;
            if (_localPlayer != null) return _localPlayer;
            if (_localCar != null) return _localCar;
            return _camera != null && _tracked.Count == 0 ? _camera.transform : null;
        }

        private void Sweep()
        {
            MapFeed.Collect(_players, _cars, _trailers, _barges, out _localPlayer, out _localCar);
            _stamp++;
            Mirror(_players, MapMarkerKind.Player);
            Mirror(_cars, MapMarkerKind.Car);
            Mirror(_trailers, MapMarkerKind.Trailer);
            Mirror(_barges, MapMarkerKind.Barge);
            if (_mapCam && _camera != null)
            {
                if (_cameraMarker == null) { _cameraMarker = MapMarkers.Register(MapMarkerKind.Player, _camera.transform, "You", true); }
            }

            _stale.Clear();
            foreach (KeyValuePair<Transform, MapMarker> kv in _tracked)
                if (kv.Value.Tag != _stamp || kv.Key == null) _stale.Add(kv.Key);
            for (int i = 0; i < _stale.Count; i++)
            {
                if (_tracked.TryGetValue(_stale[i], out MapMarker m)) MapMarkers.Unregister(m);
                _tracked.Remove(_stale[i]);
            }
        }

        private void Mirror(List<Transform> sources, MapMarkerKind kind)
        {
            for (int i = 0; i < sources.Count; i++)
            {
                Transform t = sources[i];
                if (t == null) continue;
                bool local = (kind == MapMarkerKind.Player && t == _localPlayer && !_mapCam) || (kind == MapMarkerKind.Car && t == _localCar);
                if (!_tracked.TryGetValue(t, out MapMarker m))
                {
                    m = MapMarkers.Register(kind, t, null, local);
                    _tracked.Add(t, m);
                }

                m.Tag = _stamp;
                m.Local = local;
                if (local && kind == MapMarkerKind.Player) m.Label = "You";
            }
        }
    }
}
