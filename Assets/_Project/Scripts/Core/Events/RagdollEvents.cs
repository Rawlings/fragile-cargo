using UnityEngine;

namespace FragileCargo.Core.Events
{
    /// <summary>Why a character went limp.</summary>
    public enum RagdollCause : byte
    {
        Manual = 0,
        Vehicle = 1,
        Fall = 2,
        Jerk = 3,
        Explosion = 4,
        Other = 5,
    }

    /// <summary>A player started (or finished) flopping. Raised on every machine; <see cref="IsLocal"/> is true for the player this machine controls.</summary>
    public readonly struct RagdollNotice
    {
        public readonly int ClientId;
        public readonly bool IsLocal;
        public readonly Vector3 Position;
        public readonly Vector3 Impulse;
        public readonly RagdollCause Cause;

        public RagdollNotice(int clientId, bool isLocal, Vector3 position, Vector3 impulse, RagdollCause cause)
        {
            ClientId = clientId;
            IsLocal = isLocal;
            Position = position;
            Impulse = impulse;
            Cause = cause;
        }
    }

    /// <summary>A cheap "boing": camera shake / sound hook. Strength is 0..1 at the source; listeners attenuate by distance.</summary>
    public readonly struct RagdollBoing
    {
        public readonly Vector3 Position;
        public readonly float Strength;

        public RagdollBoing(Vector3 position, float strength)
        {
            Position = position;
            Strength = strength;
        }
    }

    /// <summary>Ask the host to knock players over (hazards, explosions) without referencing Networking. Impulse is a velocity change in m/s at the centre.</summary>
    public readonly struct RagdollHitRequest
    {
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly float Impulse;
        public readonly RagdollCause Cause;

        public RagdollHitRequest(Vector3 position, float radius, float impulse, RagdollCause cause)
        {
            Position = position;
            Radius = radius;
            Impulse = impulse;
            Cause = cause;
        }
    }

    /// <summary>Ragdoll channels. Started/Recovered are raised by Networking on every machine; cargo handlers listen to Started to drop what they carry.</summary>
    public static class RagdollEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PlayerRagdolled.Clear();
            PlayerRecovered.Clear();
            Boing.Clear();
            HitRequested.Clear();
        }

        public static readonly EventChannel<RagdollNotice> PlayerRagdolled = new EventChannel<RagdollNotice>();
        public static readonly EventChannel<RagdollNotice> PlayerRecovered = new EventChannel<RagdollNotice>();
        public static readonly EventChannel<RagdollBoing> Boing = new EventChannel<RagdollBoing>();
        public static readonly EventChannel<RagdollHitRequest> HitRequested = new EventChannel<RagdollHitRequest>();

        /// <summary>Explosion-style knockback: every player within <paramref name="radius"/> of <paramref name="position"/> flies away from it (host acts on it).</summary>
        public static void Explode(Vector3 position, float radius, float impulse) =>
            HitRequested.Raise(new RagdollHitRequest(position, radius, impulse, RagdollCause.Explosion));
    }
}
