namespace FragileCargo.Core.Events
{
    /// <summary>Why the host put a rig back on the track.</summary>
    public enum RecoveryReason : byte
    {
        None = 0,
        /// <summary>Fell far below the last safe place or below the terrain.</summary>
        Fell = 1,
        /// <summary>Upside down / on its side for too long.</summary>
        Flipped = 2,
        /// <summary>The driver held the throttle but the car did not move.</summary>
        Stuck = 3,
        /// <summary>Wandered far away from the track.</summary>
        OffTrack = 4,
        /// <summary>The driver asked for it (unstick).</summary>
        Manual = 5,
    }

    /// <summary>The local player's rig was recovered by the host (UI shows a 'Recovered' toast).</summary>
    public readonly struct RecoveryInfo
    {
        public readonly RecoveryReason Reason;
        /// <summary>Crate integrity charged for it.</summary>
        public readonly float Penalty;

        public RecoveryInfo(RecoveryReason reason, float penalty)
        {
            Reason = reason;
            Penalty = penalty;
        }
    }

    public static class RecoveryEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Recovered.Clear();
        }

        /// <summary>Raised on the machines that see the recovered rig (host and clients) from the host's decision.</summary>
        public static readonly EventChannel<RecoveryInfo> Recovered = new EventChannel<RecoveryInfo>();
    }
}
