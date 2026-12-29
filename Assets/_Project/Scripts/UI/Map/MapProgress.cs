using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.UI
{
    /// <summary>
    /// Shared map state: the ~100 m invisible checkpoint dots along the track (positions and arcs), how far along the team has got (greys out the reached ones, highlights the
    /// next), which package camps have loaded, and the current objective. Fed by events plus one cheap <see cref="Tick"/> from the minimap (10 Hz). Pure UI state.
    /// </summary>
    public static class MapProgress
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ReachedArc = default;
            PackageMask = default;
            ObjectiveActive = default;
            ObjectiveTarget = default;
            ObjectiveLabel = default;
            ObjectiveDistance = default;
            StyleVersion = default;
            _subscribed = default;
            _external = default;
        }

        public const float DotSpacing = 100f;

        public static Vector2[] DotPos { get; private set; }
        public static float[] DotArc { get; private set; }
        public static int DotCount => DotPos.Length;

        /// <summary>Arc length (m) of the furthest track point the local focus has been within reach of; resets on a new run.</summary>
        public static float ReachedArc { get; private set; }
        public static int PackageMask { get; private set; }
        public static bool ObjectiveActive { get; private set; }
        public static Vector3 ObjectiveTarget { get; private set; }
        public static string ObjectiveLabel { get; private set; }
        public static float ObjectiveDistance { get; private set; }
        /// <summary>Bumped whenever the reached / next dot or the package mask changes (views restyle then).</summary>
        public static int StyleVersion { get; private set; }

        private static bool _subscribed, _external;

        static MapProgress()
        {
            int n = Mathf.Max(0, Mathf.FloorToInt((FragileCargo.Core.Level.LevelContext.Current.TrackLength - 40f) / DotSpacing));
            DotPos = new Vector2[n];
            DotArc = new float[n];
            int k = 1;
            for (int i = 0; i < n; i++)
            {
                float arc = (i + 1) * DotSpacing;
                while (k < FragileCargo.Core.Level.LevelContext.Current.TrackArc.Length - 1 && FragileCargo.Core.Level.LevelContext.Current.TrackArc[k] < arc) k++;
                float a0 = FragileCargo.Core.Level.LevelContext.Current.TrackArc[k - 1], a1 = FragileCargo.Core.Level.LevelContext.Current.TrackArc[k];
                float t = a1 > a0 ? (arc - a0) / (a1 - a0) : 0f;
                DotPos[i] = Vector2.Lerp(FragileCargo.Core.Level.LevelContext.Current.Track[k - 1], FragileCargo.Core.Level.LevelContext.Current.Track[k], t);
                DotArc[i] = arc;
            }
        }

        public static void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            PackageEvents.Changed.Subscribe(OnPackages);
            PackageEvents.Objective.Subscribe(OnObjective);
            RunEvents.Restarted.Subscribe(OnRestarted);
        }

        public static void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            PackageEvents.Changed.Unsubscribe(OnPackages);
            PackageEvents.Objective.Unsubscribe(OnObjective);
            RunEvents.Restarted.Unsubscribe(OnRestarted);
        }

        private static void OnPackages(PackageProgress p)
        {
            if (PackageMask == p.Mask) return;
            PackageMask = p.Mask;
            StyleVersion++;
        }

        private static void OnObjective(ObjectiveInfo info)
        {
            _external = true;
            ObjectiveActive = info.Active;
            ObjectiveTarget = info.Target;
            ObjectiveLabel = info.Label;
            ObjectiveDistance = info.Distance;
        }

        private static void OnRestarted(int run)
        {
            ReachedArc = 0f;
            PackageMask = 0;
            StyleVersion++;
        }

        private static void Fallback()
        {
            for (int i = 0; i < FragileCargo.Core.Level.LevelContext.Current.Checkpoints.Length; i++)
            {
                if ((PackageMask & (1 << i)) != 0) continue;
                ObjectiveActive = true;
                ObjectiveTarget = FragileCargo.Core.Level.LevelContext.Current.Checkpoints[i];
                ObjectiveLabel = FragileCargo.Core.Level.LevelContext.Current.CheckpointNames[i];
                return;
            }

            ObjectiveActive = true;
            ObjectiveTarget = FragileCargo.Core.Level.LevelContext.Current.DeliveryZone;
            ObjectiveLabel = FragileCargo.Core.UI.LevelText.GoalName;
        }

        /// <summary>Index of the first dot not yet reached (the highlighted one), or -1 when all are reached.</summary>
        public static int NextDot
        {
            get
            {
                for (int i = 0; i < DotArc.Length; i++) if (DotArc[i] > ReachedArc) return i;
                return -1;
            }
        }

        /// <summary>Advance progress from where the local player is (only while close to the track, at about the right height, and not jumping far ahead).</summary>
        public static void Tick(Vector3 focus)
        {
            if (!_external) Fallback();
            ObjectiveDistance = Mathf.Sqrt((ObjectiveTarget.x - focus.x) * (ObjectiveTarget.x - focus.x) + (ObjectiveTarget.z - focus.z) * (ObjectiveTarget.z - focus.z));
            if (!FragileCargo.Core.Level.LevelContext.Current.NearestTrack(new Vector2(focus.x, focus.z), focus.y, 30f, out _, out int idx)) return;
            if (Mathf.Abs(FragileCargo.Core.Level.LevelContext.Current.TrackElev[idx] - focus.y) > 14f) return;
            float arc = FragileCargo.Core.Level.LevelContext.Current.TrackArc[idx];
            if (arc <= ReachedArc || arc > ReachedArc + 260f) return;
            int before = NextDot;
            ReachedArc = arc;
            if (NextDot != before) StyleVersion++;
        }
    }
}
