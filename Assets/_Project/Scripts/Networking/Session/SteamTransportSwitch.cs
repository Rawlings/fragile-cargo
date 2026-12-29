
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Opt-in switch to the Steam transport. With <c>-steam</c> on the command line it adds FishyFacepunch to the NetworkManager's GameObject before the
    /// NetworkManager initialises; FishNet's TransportManager then finds it with <c>TryGetComponent</c> and uses it instead of adding Tugboat (UDP).
    /// Without <c>-steam</c> it does nothing, so every existing loopback test and the default scene are unaffected (FishyFacepunch calls
    /// <c>SteamClient.Init</c> on initialise, which must never run when Steam is not wanted).
    /// <b>UNVERIFIED</b>: no Steam client or second account exists in the development environment. Usage: host <c>-host -steam</c>;
    /// guest <c>-client -steam -address &lt;host SteamID64&gt;</c> (the host's id is published in the Steam lobby, see <see cref="SteamLobbyService"/>).
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class SteamTransportSwitch : MonoBehaviour
    {
        private void Awake()
        {
            if (!LaunchOptions.Parse(System.Environment.GetCommandLineArgs()).Steam) return;
            if (GetComponent<FishNet.Transporting.Transport>() != null) return; // a transport is already chosen in the scene
            gameObject.AddComponent<global::FishyFacepunch.FishyFacepunch>();
            Debug.Log("[STEAM] FishyFacepunch transport added (-steam). Unverified without a Steam client.");
        }
    }
}
