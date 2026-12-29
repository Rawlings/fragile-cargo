using UnityEngine;

namespace FragileCargo.Core.Events
{
    /// <summary>Packages on the trailer deck. <see cref="Mask"/> has a bit per package (0..Total-1). <see cref="LastIndex"/> is the package that just settled on the deck
    /// (>= 0), <see cref="Reset"/> for a reset/state sync or <see cref="LostFromDeck"/> when one left the deck (fell off).</summary>
    public readonly struct PackageProgress
    {
        public const int Reset = -1;
        public const int LostFromDeck = -2;

        public readonly int Count;
        public readonly int Total;
        public readonly int Mask;
        public readonly int LastIndex;

        public PackageProgress(int count, int total, int mask, int lastIndex)
        {
            Count = count;
            Total = total;
            Mask = mask;
            LastIndex = lastIndex;
        }
    }

    /// <summary>Where the team should go next: world position of the target, straight-line distance from the local car, a short label.</summary>
    public readonly struct ObjectiveInfo
    {
        public readonly bool Active;
        public readonly Vector3 Target;
        public readonly float Distance;
        public readonly string Label;

        public ObjectiveInfo(bool active, Vector3 target, float distance, string label)
        {
            Active = active;
            Target = target;
            Distance = distance;
            Label = label;
        }
    }

    /// <summary>Package / objective channels, raised by the composition root and Networking from the host's decisions; listened to by UI.</summary>
    public static class PackageEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Changed.Clear();
            DeliveryBlocked.Clear();
            Objective.Clear();
            Carrying.Clear();
        }

        public static readonly EventChannel<PackageProgress> Changed = new EventChannel<PackageProgress>();

        /// <summary>The rig reached the goal without every package: the payload is how many are still missing.</summary>
        public static readonly EventChannel<int> DeliveryBlocked = new EventChannel<int>();

        public static readonly EventChannel<ObjectiveInfo> Objective = new EventChannel<ObjectiveInfo>();

        /// <summary>The local player picked a package up (true) or put it down / loaded it (false).</summary>
        public static readonly EventChannel<bool> Carrying = new EventChannel<bool>();
    }
}
