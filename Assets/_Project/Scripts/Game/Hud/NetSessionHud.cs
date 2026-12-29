using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FragileCargo.Game
{
    /// <summary>Phase 0 dev UI: start host/server/client, switch network-condition presets, read prediction stats.</summary>
    public sealed class NetSessionHud : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _showDebug = default;
        }

        [SerializeField] private NetSession _session;
        [SerializeField] private NetworkConditionSimulator _conditions;

        private LocalVehicle _local;
        private GUIStyle _style;

        private void OnEnable() => NetworkEvents.LocalVehicleStarted += OnLocal;

        private void OnDisable() => NetworkEvents.LocalVehicleStarted -= OnLocal;

        private void OnLocal(LocalVehicle v) => _local = v;

        private void Update()
        {
            if (_session == null || !GameInput.DevToolsEnabled) return;

            bool running = _session.IsServerStarted || _session.IsClientStarted;
            if (GameInput.DebugPressed(Key.F11)) _showDebug = !_showDebug;
            if (!running)
            {
                if (GameInput.DebugPressed(Key.H)) _session.StartHost();
                if (GameInput.DebugPressed(Key.J)) _session.StartClient("127.0.0.1");
                if (GameInput.DebugPressed(Key.K)) _session.StartServer();
            }
            else if (GameInput.DebugPressed(Key.F12))
            {
                _session.Stop();
            }

            if (_conditions == null) return;
            Key[] keys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6 };
            for (int i = 0; i < keys.Length && i < NetworkConditions.All.Length; i++)
            {
                if (GameInput.DebugPressed(keys[i])) _conditions.Apply(NetworkConditions.All[i]);
            }
        }

        private static bool _showDebug;

        private void OnGUI()
        {
            if (_session == null || !GameInput.DevToolsEnabled || !_showDebug) return; // dev readout: development builds only, behind F11
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            string state = _session.IsServerStarted && _session.IsClientStarted ? "HOST" : _session.IsServerStarted ? "SERVER" : _session.IsClientStarted ? "CLIENT" : "offline";
            if (state != "offline" && !_showDebug) return; // owner: no developer text on screen while playing; F11 toggles it
            string text = "Net: " + state;
            if (state == "offline") text += "   [H] host   [J] join localhost   [K] dedicated server";
            else text += "   RTT " + _session.RoundTripMs + " ms   [F12] disconnect";
            text += "\nConditions (this side): " + (_conditions != null ? _conditions.Current.ToString() : "n/a") + "   [F1..F6] Perfect Lan Good Typical Spec Poor (Awful: -netcond only)";
            if (_local != null) text += "\nPrediction: " + _local.Stats;
            if (state != "offline" && state != "SERVER") text += "\nDrive: [W/S or arrows] throttle/brake  [A/D] steer  [Space] handbrake  [Backspace] reset  [R] place plank  [B] autopilot";
            GUI.Label(new Rect(12, Screen.height - 92, Screen.width - 24, 86), text, _style);
        }
    }
}
