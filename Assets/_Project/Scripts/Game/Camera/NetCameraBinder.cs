using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Points the chase camera at the local player's networked car as soon as it spawns.</summary>
    public sealed class NetCameraBinder : MonoBehaviour
    {
        [SerializeField] private ChaseCamera _camera;

        private void OnEnable() => NetworkEvents.LocalVehicleStarted += Bind;

        private void OnDisable() => NetworkEvents.LocalVehicleStarted -= Bind;

        private void Bind(LocalVehicle vehicle)
        {
            if (_camera == null) return;
            // Follow the smoothed graphics, not the physics root, so reconciles don't jolt the camera.
            _camera.SetTarget(vehicle.Graphics != null ? vehicle.Graphics : vehicle.Root);
        }
    }
}
