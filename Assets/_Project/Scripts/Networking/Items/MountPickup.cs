using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FragileCargo.Core.Mounts;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// A car upgrade lying beside the route (host-spawned by <see cref="LootSpawner"/> from the <c>LootPlan</c>, static, no collider). The prefab carries which mount it is
    /// and a code-built model; a player in reach presses E and the host fits it to the bus (see <see cref="LootSpawner.ServerTakeMount"/>).
    /// </summary>
    public sealed class MountPickup : NetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
        }

        [SerializeField] private byte _mount;

        /// <summary>Every mount pickup this machine currently has spawned.</summary>
        public static readonly List<MountPickup> All = new List<MountPickup>();

        /// <summary>Host: index into the LootPlan this pickup came from.</summary>
        public int SpecIndex { get; private set; } = -1;

        public MountId Mount => (MountId)_mount;

        public float Reach => MountConfig.Active.PickupReach;

        /// <summary>"Roof Box" (the HUD prompt reads "[E] Fit Roof Box").</summary>
        public string Label => MountMask.Name(Mount);

        public void ServerInit(int specIndex) => SpecIndex = specIndex;

        public override void OnStartClient()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        public override void OnStopClient() => All.Remove(this);

        /// <summary>A client asks to fit this mount; the host re-checks reach and finds the bus.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void ServerTake(NetworkConnection sender = null)
        {
            LootSpawner.Instance?.ServerTakeMount(this, sender);
        }
    }

    /// <summary>Host to clients: the result of a fit attempt (0 fitted, 1 already on the bus, 2 bus too far away).</summary>
    public struct MountFitBroadcast : FishNet.Broadcast.IBroadcast
    {
        public byte Mount;
        public byte Result;
    }
}
