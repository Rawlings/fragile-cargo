using FishNet.Object;
using FragileCargo.Core.Items;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Test hooks for the effect probes (<c>FC_FXPROBE</c> environment variable on every process; no effect without it).</summary>
    [global::FragileCargo.Core.AllowStatic("Environment test switch read once; constant for the process.")]
    public static class FxProbeHooks
    {
        public static readonly bool Enabled = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("FC_FXPROBE"));

        /// <summary>Set by the local player: stash planks (+/-), flip the car, move the body. Null until it exists.</summary>
        public static System.Action<int> Stash;
        public static System.Action Flip;
        public static System.Action<Vector3> Move;
    }

    public sealed partial class NetworkedPlayer
    {
        private void RegisterFxProbe()
        {
            if (!FxProbeHooks.Enabled) return;
            FxProbeHooks.Stash = DevStash;
            FxProbeHooks.Flip = DevFlipCar;
            FxProbeHooks.Move = DevMoveTo;
        }

        /// <summary>Probe: the host adds (positive) or removes (negative) planks in the shared stash, which fires the stash fly-in / fly-out effect on every client.</summary>
        public void DevStash(int planks) => DevStashRpc(planks);

        /// <summary>Probe: the host drops the rig upside down where it stands, as if the driver had rolled it.</summary>
        public void DevFlipCar() => DevFlipRpc();

        /// <summary>Probe: the host puts this player's body at a world point.</summary>
        public void DevMoveTo(Vector3 position) => DevMoveRpc(position);

        [ServerRpc]
        private void DevStashRpc(int planks)
        {
            if (!FxProbeHooks.Enabled || VehicleInventory.Instance == null) return;
            if (planks > 0) VehicleInventory.Instance.ServerAddToVehicle(ItemId.Plank, planks);
            else VehicleInventory.Instance.ServerRemoveFromVehicle(ItemId.Plank, -planks);
        }

        [ServerRpc]
        private void DevFlipRpc()
        {
            if (!FxProbeHooks.Enabled) return;
            NetworkedVehicle car = ServerCar;
            if (car == null) return;
            Vector3 p = car.transform.position + Vector3.up * 0.8f;
            car.DevWarpUpsideDown(p, car.transform.eulerAngles.y);
        }

        [ServerRpc]
        private void DevMoveRpc(Vector3 position)
        {
            if (!FxProbeHooks.Enabled) return;
            ServerRelocate(position);
        }
    }
}
