using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Host-side helpers of the unstick command (hold Backspace; the request is a ServerRpc on <see cref="NetworkedPlayer"/>). A driver puts the rig back at the last
    /// checkpoint (<see cref="NetworkedVehicle.ServerUnstick"/>); anybody else is teleported into the car: driver's seat when free, otherwise a free spot beside it.
    /// Also keeps the counters the smoke report prints.
    /// </summary>
    public static class UnstickService
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RigCount = default;
            PlayerCount = default;
            Refused = default;
            ConfirmedLocal = default;
        }

        /// <summary>Seconds between two unsticks of the same on-foot player.</summary>
        public const float PlayerCooldownSeconds = 3f;
        /// <summary>Players within this distance (m) of a rig that is put back are carried along beside it.</summary>
        public const float BystanderRadius = 25f;

        /// <summary>Unsticks the host carried out: the rig (driver) and players (into the car). Smoke report.</summary>
        public static int RigCount { get; private set; }
        public static int PlayerCount { get; private set; }
        public static int Refused { get; private set; }

        /// <summary>Unsticks the LOCAL player saw confirmed (client side).</summary>
        public static int ConfirmedLocal { get; private set; }

        // Spots beside the car in its Graphics space (x left/right, z front/back); the first one with free ground and room wins.
        private static readonly Vector3[] Spots =
        {
            new Vector3(-2.2f, 0f, -0.2f), new Vector3(2.2f, 0f, -0.2f), new Vector3(-2.2f, 0f, -1.6f), new Vector3(2.2f, 0f, -1.6f),
            new Vector3(-3.2f, 0f, -0.2f), new Vector3(3.2f, 0f, -0.2f), new Vector3(-2.2f, 0f, 1.4f), new Vector3(2.2f, 0f, 1.4f),
            new Vector3(-3.2f, 0f, -1.6f), new Vector3(3.2f, 0f, -1.6f), new Vector3(0f, 0f, 3.5f), new Vector3(0f, 0f, -6f),
        };

        internal static void CountRig() => RigCount++;

        internal static void CountPlayer() => PlayerCount++;

        internal static void CountRefused() => Refused++;

        internal static void CountConfirmed(UnstickKind kind)
        {
            if (kind == UnstickKind.Rig || kind == UnstickKind.Player) ConfirmedLocal++;
        }

        /// <summary>A free standing spot on solid ground next to the car (never inside geometry, never on another player). False when none fits.</summary>
        internal static bool FindSpotBesideCar(Transform car, Transform graphics, NetworkedPlayer self, out Vector3 spot)
        {
            Transform g = graphics != null ? graphics : car;
            for (int i = 0; i < Spots.Length; i++)
            {
                Vector3 around = g.TransformPoint(Spots[i]);
                if (!StandableGround(around, out Vector3 ground)) continue;
                bool taken = false;
                var all = NetworkedPlayer.ServerAll;
                for (int k = 0; k < all.Count; k++)
                {
                    NetworkedPlayer other = all[k];
                    if (other != null && other != self && !other.ServerDriving && (other.ServerPosition - ground).sqrMagnitude < 0.8f * 0.8f) { taken = true; break; }
                }

                if (taken) continue;
                spot = ground;
                return true;
            }

            spot = car.position + Vector3.up * 2.5f; // last resort: drop onto the car's roof rather than leave the player stuck where they are
            return false;
        }

        private static bool StandableGround(Vector3 around, out Vector3 ground)
        {
            ground = around;
            if (!Physics.Raycast(around + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.rigidbody != null || hit.normal.y < 0.7f) return false; // not the car, the trailer, a prop or a steep face
            ground = hit.point + Vector3.up * 0.06f;
            return !Physics.CheckCapsule(ground + Vector3.up * 0.4f, ground + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Host only: a rig was just teleported away from <paramref name="from"/>; players standing near it (on the trailer deck, beside the car) come along.</summary>
        internal static void MoveBystanders(NetworkedVehicle car, Vector3 from)
        {
            var all = NetworkedPlayer.ServerAll;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkedPlayer p = all[i];
                if (p == null || !p.IsSpawned || p.ServerDriving || p.ServerCar != car) continue;
                if ((p.ServerPosition - from).sqrMagnitude > BystanderRadius * BystanderRadius) continue;
                p.ServerPlaceBesideCar();
            }
        }
    }
}
