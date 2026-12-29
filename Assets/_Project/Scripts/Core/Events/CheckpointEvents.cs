namespace FragileCargo.Core.Events
{
    /// <summary>The team passed a checkpoint: zero-based index and how many there are.</summary>
    public readonly struct CheckpointInfo
    {
        public readonly int Index;
        public readonly int Total;

        public CheckpointInfo(int index, int total)
        {
            Index = index;
            Total = total;
        }
    }

    public enum UnstickKind : byte { None = 0, Rig = 1, Player = 2, Cooldown = 3 }

    public static class CheckpointEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Reached.Clear();
        }

        /// <summary>Raised on every machine from the host's decision when a new checkpoint is reached (UI shows a subtle toast).</summary>
        public static readonly EventChannel<CheckpointInfo> Reached = new EventChannel<CheckpointInfo>();
    }

    /// <summary>The unstick command (hold Backspace): local hold progress for the HUD ring, and the host's verdict.</summary>
    public static class UnstickEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Progress.Clear();
            Result.Clear();
        }

        /// <summary>Hold progress 0..1 (0 = not holding). Raised by the Game layer while the key is held and once with 0 when released/done.</summary>
        public static readonly EventChannel<float> Progress = new EventChannel<float>();

        /// <summary>The host carried out (or refused: <see cref="UnstickKind.Cooldown"/>) the local player's unstick.</summary>
        public static readonly EventChannel<UnstickKind> Result = new EventChannel<UnstickKind>();
    }
}
