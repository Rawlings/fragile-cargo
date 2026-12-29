using UnityEngine;

namespace FragileCargo.Core.Events
{
    public enum CrewCueKind { Brace, Shout, Horn, Saved }

    /// <summary>Something a crew member did that every machine should see and hear. Raised from the host's broadcast, never from local input.</summary>
    public readonly struct CrewCue
    {
        public readonly CrewCueKind Kind;
        public readonly Vector3 Position;
        public CrewCue(CrewCueKind kind, Vector3 position) { Kind = kind; Position = position; }
    }

    public static class CrewEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Cue.Clear();

        public static readonly EventChannel<CrewCue> Cue = new EventChannel<CrewCue>();
    }
}
