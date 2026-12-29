using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Debug readout for the vehicle spike (IMGUI; deliberately throwaway).</summary>
    public sealed class VehicleHud : MonoBehaviour
    {
        [SerializeField] private RaycastVehicle _vehicle;
        [SerializeField] private PlayerVehicleInput _input;

        private GUIStyle _style;
        private static bool Input_ShowDebug() => UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f11Key.isPressed;

        private void OnGUI()
        {
            if (_vehicle == null || !GameInput.DevToolsEnabled || !Input_ShowDebug()) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            VehicleTelemetry t = _vehicle.Telemetry;
            GUI.Label(new Rect(12, 8, 560, 140),
                string.Format("Speed {0:F0} km/h   fwd {1:F1}  lat {2:F1} m/s\nWheels grounded {3}/{4}   steer {5:F0}°   up {6:F2}\nBot: {7}   (W/S drive, A/D steer, Space handbrake, B bot, R reset)",
                    t.Speed * 3.6f, t.ForwardSpeed, t.LateralSpeed, t.GroundedWheels, _vehicle.WheelCount, t.SteerAngle, t.UpDot,
                    _input != null && _input.UseBot ? "ON" : "off"), _style);
        }
    }
}
