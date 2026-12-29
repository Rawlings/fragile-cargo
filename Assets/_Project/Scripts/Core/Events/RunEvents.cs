namespace FragileCargo.Core.Events
{
    /// <summary>How a run ended. Plain data so the results screen needs to know nothing about crates, zones or networking.</summary>
    public readonly struct RunResult
    {
        /// <summary>True when the crate reached the delivery zone. The run can no longer be lost: damage only lowers the payout.</summary>
        public readonly bool Delivered;
        public readonly float Integrity;
        public readonly float MaxIntegrity;
        /// <summary>Seconds from the start of the run (host clock) to its end.</summary>
        public readonly float Seconds;
        /// <summary>Money awarded for this delivery (cargo value at the moment of delivery; 0 if trashed).</summary>
        public readonly int Payout;

        public RunResult(bool delivered, float integrity, float maxIntegrity, float seconds, int payout = 0)
        {
            Payout = payout;
            Delivered = delivered;
            Integrity = integrity;
            MaxIntegrity = maxIntegrity;
            Seconds = seconds;
        }
    }

    /// <summary>Run-level channels. Raised by the composition root (Game) from the host's decision; listened to by UI.</summary>
    public static class RunEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Finished.Clear();
            Restarted.Clear();
        }

        public static readonly EventChannel<RunResult> Finished = new EventChannel<RunResult>();

        /// <summary>The host started a fresh run (crate repaired, rig back at the start); the payload is the new run's number (1-based, counting the first).</summary>
        public static readonly EventChannel<int> Restarted = new EventChannel<int>();
    }
}
