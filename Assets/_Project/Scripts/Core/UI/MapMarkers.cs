using System.Collections.Generic;
using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Core.UI
{
    public enum MapMarkerKind { Player, Car, Trailer, Camp, Goal, Pickup, Barge, Other }

    /// <summary>One thing the map draws. Follow a <see cref="Source"/> transform (position + yaw are copied by <see cref="MapMarkers.Refresh"/>) or set Position/Yaw yourself.</summary>
    public sealed class MapMarker
    {
        public MapMarkerKind Kind;
        public string Label;
        public Vector3 Position;
        /// <summary>Heading in degrees, 0 = +z (north), 90 = +x (east).</summary>
        public float Yaw;
        public bool Local;
        public bool Active = true;
        /// <summary>Camps: index of the package checkpoint (0..2), -1 for Base Camp / others. Used to grey out visited ones.</summary>
        public int Tag = -1;
        public Transform Source;
    }

    /// <summary>
    /// Registry of everything the minimap and the large map show. Modules that know about positions (Networking, Game, Editor-built scenery) register markers
    /// here; the UI only reads this. Update <see cref="Refresh"/> a few times a second. Cheap: a list of a few dozen small objects, no allocation after setup.
    /// </summary>
    public static class MapMarkers
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Items.Clear();
            Version = default;
            HasFocus = default;
            FocusPosition = default;
            FocusYaw = default;
            ViewYaw = default;
        }

        private static readonly List<MapMarker> Items = new List<MapMarker>();

        /// <summary>Bumped whenever a marker is added or removed.</summary>
        public static int Version { get; private set; }

        public static int Count => Items.Count;

        public static MapMarker At(int index) => Items[index];

        /// <summary>The marker the minimap centres on (local player on foot, the car while driving). Set by the composition root; positions come from the camera when unset.</summary>
        public static bool HasFocus;
        public static Vector3 FocusPosition;
        public static float FocusYaw;
        /// <summary>The camera heading (degrees, 0 = +z); the minimap rotates by this unless north-up.</summary>
        public static float ViewYaw;

        public static MapMarker Register(MapMarkerKind kind, Transform source, string label = null, bool local = false)
        {
            var m = new MapMarker { Kind = kind, Source = source, Label = label, Local = local };
            if (source != null) { m.Position = source.position; m.Yaw = source.eulerAngles.y; }
            Items.Add(m);
            Version++;
            return m;
        }

        public static MapMarker Register(MapMarkerKind kind, Vector3 position, string label = null, float yaw = 0f, int tag = -1)
        {
            var m = new MapMarker { Kind = kind, Position = position, Label = label, Yaw = yaw, Tag = tag };
            Items.Add(m);
            Version++;
            return m;
        }

        public static void Unregister(MapMarker marker)
        {
            if (marker != null && Items.Remove(marker)) Version++;
        }

        public static void Clear()
        {
            Items.Clear();
            Version++;
            HasFocus = false;
        }

        /// <summary>Copies positions of followed transforms; markers whose transform was destroyed are removed.</summary>
        public static void Refresh()
        {
            for (int i = Items.Count - 1; i >= 0; i--)
            {
                MapMarker m = Items[i];
                if ((object)m.Source == null) continue; // static marker (reference check: a destroyed Transform compares equal to null)
                if (!m.Source) { Items.RemoveAt(i); Version++; continue; } // destroyed UnityEngine.Object
                m.Position = m.Source.position;
                m.Yaw = m.Source.eulerAngles.y;
            }
        }
    }

    /// <summary>Map UI state shared between the composition root (input) and the UI (drawing). UI never reads keys.</summary>
    public static class MapEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Open.Clear();
            NorthUp.Clear();
            Pan.Clear();
            Zoom.Clear();
            Recentre.Clear();
            KeyMap = "M";
            KeyNorth = "N";
            IsOpen = default;
            IsNorthUp = default;
        }

        /// <summary>The large map was opened (true) or closed (false).</summary>
        public static readonly EventChannel<bool> Open = new EventChannel<bool>();

        /// <summary>The minimap rotates with the camera (false) or stays north-up (true).</summary>
        public static readonly EventChannel<bool> NorthUp = new EventChannel<bool>();

        /// <summary>Pan the large map by this many screen pixels (drag), zoom by wheel steps (+ = in), recentre on the player.</summary>
        public static readonly EventChannel<Vector2> Pan = new EventChannel<Vector2>();
        public static readonly EventChannel<float> Zoom = new EventChannel<float>();
        public static readonly EventChannel<bool> Recentre = new EventChannel<bool>();

        /// <summary>Key labels for the hints, set by the composition root from GameInput.</summary>
        public static string KeyMap = "M", KeyNorth = "N";

        public static bool IsOpen { get; private set; }

        public static bool IsNorthUp { get; private set; }

        public static void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            IsOpen = open;
            Open.Raise(open);
        }

        public static void SetNorthUp(bool northUp)
        {
            if (IsNorthUp == northUp) return;
            IsNorthUp = northUp;
            NorthUp.Raise(northUp);
        }
    }
}
