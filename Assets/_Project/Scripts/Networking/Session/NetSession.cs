using FishNet;
using FishNet.Managing;
using FishNet.Managing.Timing;
using FishNet.Transporting;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Starts/stops a FishNet session as host, dedicated server or client over the transport on the NetworkManager
    /// (Tugboat/UDP for Phase 0; FishyFacepunch arrives with Steam in Phase 2). Honours <see cref="LaunchOptions"/> from the command line.
    /// </summary>
    public sealed class NetSession : MonoBehaviour
    {
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private NetworkConditionSimulator _conditions;
        [SerializeField] private ushort _tickRate = 50;

        public LaunchOptions Options { get; private set; }
        internal NetworkManager Manager => _networkManager != null ? _networkManager : InstanceFinder.NetworkManager;

        public bool IsServerStarted => Manager != null && Manager.IsServerStarted;
        public bool IsClientStarted => Manager != null && Manager.IsClientStarted;
        /// <summary>Raised on a remote client when its connection ends without <see cref="Stop"/> (host quit, timeout). Not raised for a host or for a local Leave.</summary>
        public event System.Action ConnectionLost;

        private bool _handoffClient;
        private bool _clientWasStarted;

        /// <summary>The address the last <see cref="StartClient"/> used (a campaign level change reconnects there).</summary>
        public static string LastClientAddress = "127.0.0.1";
        private bool _stopping;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { LastClientAddress = "127.0.0.1"; }

        public long RoundTripMs => Manager != null ? Manager.TimeManager.RoundTripTime : 0;

        private void Awake()
        {
            Options = LaunchOptions.Parse(System.Environment.GetCommandLineArgs());
            // Campaign level change / load: the scene was reloaded on purpose, so start the same role again without the title screen.
            // A dedicated server / explicit -client launch keeps its own mode (and port/address) from the command line; only the retry-until-up behaviour is added.
            var role = FragileCargo.Core.Campaign.CampaignState.Handoff;
            if (role != FragileCargo.Core.Campaign.CampaignState.Role.None)
            {
                LaunchOptions o = Options;
                if (role == FragileCargo.Core.Campaign.CampaignState.Role.Server) o.Mode = LaunchMode.Server;
                else if (role == FragileCargo.Core.Campaign.CampaignState.Role.Host) o.Mode = LaunchMode.Host;
                else { o.Mode = LaunchMode.Client; o.Address = FragileCargo.Core.Campaign.CampaignState.HandoffAddress; }
                Options = o;
                _handoffClient = role == FragileCargo.Core.Campaign.CampaignState.Role.Client;
                Debug.Log("[CAMPAIGN] handoff: restarting as " + o.Mode + " port " + o.Port);
                FragileCargo.Core.Campaign.CampaignState.Handoff = FragileCargo.Core.Campaign.CampaignState.Role.None;
            }
        }

        private void Start()
        {
            NetworkManager nm = Manager;
            if (nm == null)
            {
                Debug.LogError("[FragileCargo] NetSession: no NetworkManager in scene.");
                return;
            }

            // 50 Hz matches the rate the vehicle was tuned and soak-tested at (Time.fixedDeltaTime = 0.02).
            nm.ClientManager.OnClientConnectionState += OnClientState;
            nm.TimeManager.SetTickRate(_tickRate);
            if (nm.TimeManager.PhysicsMode != PhysicsMode.TimeManager)
            {
                Debug.LogError("[FragileCargo] TimeManager.PhysicsMode must be TimeManager for predicted physics; it is " + nm.TimeManager.PhysicsMode);
            }

            if (Options.StateInterpolation >= 0)
            {
                // Experiment hook (the field has no public setter): input redundancy = state interpolation + 1.
                var field = typeof(FishNet.Managing.Predicting.PredictionManager).GetField("_stateInterpolation",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var prediction = nm.GetComponent<FishNet.Managing.Predicting.PredictionManager>();
                field?.SetValue(prediction, (byte)Options.StateInterpolation);
                Debug.Log("[FragileCargo] StateInterpolation override: " + prediction.StateInterpolation);
            }

            if (_conditions != null && !string.IsNullOrEmpty(Options.ConditionName) && !_conditions.TryApplyByName(Options.ConditionName))
            {
                Debug.LogWarning("[FragileCargo] Unknown -netcond '" + Options.ConditionName + "'");
            }

            switch (Options.Mode)
            {
                case LaunchMode.Host: StartHost(); break;
                case LaunchMode.Server: StartServer(); break;
                case LaunchMode.Client: StartClient(Options.Address); if (_handoffClient) StartCoroutine(RetryHandoff()); break;
            }
        }

        private void OnDestroy()
        {
            NetworkManager nm = Manager;
            if (nm != null) nm.ClientManager.OnClientConnectionState -= OnClientState;
        }

        private void OnClientState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started) _clientWasStarted = true;
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                bool lost = _clientWasStarted && !_stopping && !Manager.IsServerStarted && FragileCargo.Core.Campaign.CampaignState.Handoff == FragileCargo.Core.Campaign.CampaignState.Role.None; // a planned level change is not a lost host
                _clientWasStarted = _stopping = false;
                if (lost) ConnectionLost?.Invoke();
            }
        }

        public void StartHost()
        {
            StartServer();
            Manager.TransportManager.Transport.SetClientAddress("127.0.0.1");
            Manager.ClientManager.StartConnection();
        }

        public void StartServer()
        {
            Manager.TransportManager.Transport.SetPort(Options.Port);
            Manager.ServerManager.StartConnection();
        }

        /// <summary>After a level change the host's new scene may not be listening yet: keep retrying for a while.</summary>
        private System.Collections.IEnumerator RetryHandoff()
        {
            for (int i = 0; i < 40 && !Manager.IsClientStarted; i++)
            {
                yield return new WaitForSecondsRealtime(1.5f);
                if (Manager.IsClientStarted) break;
                Manager.ClientManager.StopConnection();
                yield return null;
                Manager.ClientManager.StartConnection();
            }
        }

        public void StartClient(string address)
        {
            LastClientAddress = address;
            Manager.TransportManager.Transport.SetClientAddress(address);
            Manager.TransportManager.Transport.SetPort(Options.Port);
            Manager.ClientManager.StartConnection();
        }

        /// <summary>Port used by <see cref="StartHost"/>/<see cref="StartClient"/> (the title screen's "host:port").</summary>
        public void SetPort(ushort port)
        {
            LaunchOptions o = Options;
            o.Port = port;
            Options = o;
        }

        /// <summary>Players connected, as this machine sees them (server: its client list; client: the list the host shares).</summary>
        public int PlayerCount => Manager == null ? 0 : Manager.IsServerStarted ? Manager.ServerManager.Clients.Count : Manager.ClientManager.Clients.Count;

        public void Stop()
        {
            _stopping = _clientWasStarted; // the Stopped callback may arrive a frame later; it clears the flag
            StopInternal();
        }

        private void StopInternal()
        {
            if (!Manager.IsClientStarted) Manager.ClientManager.StopConnection(); // also abandons a connection attempt that never finished
            if (Manager.IsClientStarted) Manager.ClientManager.StopConnection();
            if (Manager.IsServerStarted) Manager.ServerManager.StopConnection(true);
        }
    }
}
