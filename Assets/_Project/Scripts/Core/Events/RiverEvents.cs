namespace FragileCargo.Core.Events
{
    /// <summary>A raft bump: where (world) and how hard (closing speed, m/s).</summary>
    public readonly struct RaftBump
    {
        public readonly UnityEngine.Vector3 Point;
        public readonly float Speed;
        public RaftBump(UnityEngine.Vector3 point, float speed) { Point = point; Speed = speed; }
    }

    /// <summary>River-ride channels. Raised by the host-side raft; presentation (splash) listens.</summary>
    public static class RiverEvents
    {
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RaftBumped.Clear();
            JamsStruck.Clear();
            OarsManned = 0;
            OarSteer = 0f;
        }

        /// <summary>Bit per <see cref="Level.RaftHazards"/> jam already broken by the raft (0 after a restart).</summary>
        public static readonly EventChannel<int> JamsStruck = new EventChannel<int>();

        /// <summary>For the oar art: bit per manned station, and the push -1..1.</summary>
        public static int OarsManned;
        public static float OarSteer;

        public static readonly EventChannel<RaftBump> RaftBumped = new EventChannel<RaftBump>();
    }
}
