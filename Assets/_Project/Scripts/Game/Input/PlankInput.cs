using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Press R (GameAction.PlacePlank) to ask the host to lay a plank ahead of the local car.</summary>
    public sealed class PlankInput : MonoBehaviour
    {
        private LocalVehicle _vehicle;

        private void OnEnable() => NetworkEvents.LocalVehicleStarted += OnVehicle;

        private void OnDisable() => NetworkEvents.LocalVehicleStarted -= OnVehicle;

        private void OnVehicle(LocalVehicle vehicle) => _vehicle = vehicle;

        private void Update()
        {
            return; // anchor-based auto planks are gone: planks are carried and placed by hand (BuildInput)
            if (PlayerBridge.PlayerMode) return; // the on-foot player places planks itself (NetworkedPlayer: near an anchor, or ahead of the car while driving)
            if (_vehicle?.RequestPlank != null && GameInput.Pressed(GameAction.PlacePlank)) _vehicle.RequestPlank();
        }
    }
}
