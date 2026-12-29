using FragileCargo.Core.Mounts;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Client side of the winch: while the local rider (driver or on foot, within reach of the bus) holds the winch key the bus asks the host to reel in; releasing lets go. Offers the contextual hint while a winch is fitted. Lives on the bus root.</summary>
    public sealed class WinchUse : MonoBehaviour
    {
        private NetworkedVehicle _car;

        private void Awake() => _car = GetComponent<NetworkedVehicle>();

        private void Update()
        {
            if (_car == null || !_car.IsSpawned || !_car.HasMount(MountId.Winch)) return;
            NetworkedPlayer me = NetworkedPlayer.Local;
            bool near = me != null && (me.Driving || (me.transform.position - _car.transform.position).sqrMagnitude < 14f * 14f);
            if (!near) { _car.ClientWinchHeld(false); return; }
            ContextHints.Offer(PlayerBridge.WinchLabel, _car.WinchActive ? "Reeling in" : "Hold: winch to tree");
            _car.ClientWinchHeld(PlayerBridge.Intent.Winch);
        }
    }
}
