using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Host to every client: the highest checkpoint reached (-1 none); Silent for a state sync (late joiner / reset) that must not toast.</summary>
    public struct CheckpointBroadcast : IBroadcast
    {
        public short Reached;
        public bool Silent;
        /// <summary>Dev warp: clients toast "Warped to checkpoint N / total".</summary>
        public bool Warp;
    }

    /// <summary>
    /// Host-side progress along the invisible checkpoints (<see cref="CheckpointRules"/>), a plain MonoBehaviour like <see cref="PickupManager"/> /
    /// <see cref="RunDirector"/>. Four times a second every car's position is fed to the forwards-only <see cref="CheckpointProgress"/>; clients get a
    /// small reliable broadcast and raise <see cref="CheckpointEvents.Reached"/>. <see cref="TryGetLastPose"/> is where any recovery puts the rig.
    /// <c>-showcheckpoints</c> draws a faint marker at every pose on every machine (debug only).
    /// </summary>
    public sealed class CheckpointTracker : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _dev = default;
            LastWarp = -1;
            Instance = default;
        }

        private const float Interval = 0.25f;

        [SerializeField] private NetworkManager _networkManager;

        private CheckpointProgress _server;
        private int _client = -1;
        private float _next;
        private GameObject _markers;
        private int _warp = -1;
        private float _warpAt = -1f;
        private float _flipArc = -1f;
        private float _flipAt = -1f;
        private bool _flipTeleported;
        private float _autoWarpSeconds;
        private float _autoWarpAt = -1f;
        private static bool _dev;

        /// <summary>Dev tools allowed: editor or a development player only.</summary>
        public static bool DevEnabled => DebugGate.Open; // release builds never allow dev tools, even with -dev

        /// <summary>Last dev warp the host did (smoke report): target checkpoint, -1 = none.</summary>
        public static int LastWarp { get; private set; } = -1;

        /// <summary>Server only (dev): puts the rig at the next (+1) or previous (-1) checkpoint, sets progress to it and tells everyone.</summary>
        public bool ServerWarpRelative(NetworkedVehicle car, int direction)
        {
            if (!DevEnabled || _networkManager == null || !_networkManager.IsServerStarted || car == null || !car.IsSpawned) return false;
            int target = Mathf.Clamp(_server.Reached + direction, 0, CheckpointRules.Count - 1);
            car.ServerDebugWarpTo(CheckpointRules.At(CheckpointRules.PlaceableAtOrBefore(target)));
            _server.SetReached(target);
            LastWarp = target;
            Debug.Log("[WARP] warp=ok checkpoint=" + (target + 1) + "/" + CheckpointRules.Count);
            _networkManager.ServerManager.Broadcast(new CheckpointBroadcast { Reached = (short)target, Silent = true, Warp = true }, false);
            return true;
        }

        public static CheckpointTracker Instance { get; private set; }

        /// <summary>Highest checkpoint reached as this machine knows it (the host's truth on a server, the last broadcast on a client); -1 = none.</summary>
        public int Reached => _networkManager != null && _networkManager.IsServerStarted ? _server.Reached : _client;

        public int Total => CheckpointRules.Count;

        /// <summary>Server only: the pose of the last checkpoint reached, if any.</summary>
        public static bool TryGetLastPose(out CheckpointPose pose)
        {
            CheckpointTracker t = Instance;
            if (t != null && t._server.HasPose)
            {
                pose = t._server.LastReachedPose;
                return true;
            }

            pose = default;
            return false;
        }

        private void OnEnable()
        {
            Instance = this;
            if (_networkManager == null) return;
            _networkManager.ServerManager.OnServerConnectionState += OnServerState;
            _networkManager.ServerManager.OnRemoteConnectionState += OnRemoteState;
            _networkManager.ClientManager.RegisterBroadcast<CheckpointBroadcast>(OnBroadcast);
            _networkManager.TimeManager.OnPostTick += OnPostTick;
            LaunchOptions options = LaunchOptions.Parse(System.Environment.GetCommandLineArgs());
            _warp = options.CheckpointWarp;
            _flipArc = options.FlipAtArc;
            _dev = options.Dev;
            _autoWarpSeconds = options.AutoWarpSeconds;
            if (options.ShowCheckpoints) BuildMarkers();
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (_markers != null) Destroy(_markers);
            if (_networkManager == null) return;
            _networkManager.ServerManager.OnServerConnectionState -= OnServerState;
            _networkManager.ServerManager.OnRemoteConnectionState -= OnRemoteState;
            _networkManager.ClientManager.UnregisterBroadcast<CheckpointBroadcast>(OnBroadcast);
            _networkManager.TimeManager.OnPostTick -= OnPostTick;
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started) _server.Reset();
        }

        private void OnRemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Started) return;
            _networkManager.ServerManager.Broadcast(connection, new CheckpointBroadcast { Reached = (short)_server.Reached, Silent = true }, false);
        }

        /// <summary>Server only (campaign load): progress jumps to a saved checkpoint, silently.</summary>
        public void ServerRestore(int index)
        {
            if (_networkManager == null || !_networkManager.IsServerStarted) return;
            _server.SetReached(index);
            _networkManager.ServerManager.Broadcast(new CheckpointBroadcast { Reached = (short)_server.Reached, Silent = true }, false);
        }

        /// <summary>Server only: a fresh run starts from the first checkpoint again.</summary>
        public void ServerReset()
        {
            _server.Reset();
            if (_networkManager != null && _networkManager.IsServerStarted)
                _networkManager.ServerManager.Broadcast(new CheckpointBroadcast { Reached = -1, Silent = true }, false);
        }

        private void OnPostTick()
        {
            if (!_networkManager.IsServerStarted) return;
            if (_warp >= 0 && NetworkedVehicle.All.Count > 0)
            {
                if (_warpAt < 0f) _warpAt = Time.time + 6f;
                else if (Time.time >= _warpAt && NetworkedVehicle.All[0].IsSpawned)
                {
                    Debug.Log("[CHECKPOINT] smoke warp to checkpoint " + _warp);
                    NetworkedVehicle.All[0].ServerWarpTo(CheckpointRules.At(CheckpointRules.PlaceableAtOrBefore(_warp)));
                    _warp = -1;
                }
            }

            if (_flipArc >= 0f && NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0].IsSpawned)
            {
                if (_flipAt < 0f) _flipAt = Time.time + 6f;
                else if (!_flipTeleported && Time.time >= _flipAt)
                {
                    _flipTeleported = true;
                    _flipAt = Time.time + 2f;
                    Debug.Log("[RECOVER] smoke: placing the car at arc " + _flipArc.ToString("F0") + " to flip it there");
                    NetworkedVehicle.All[0].ServerDebugWarpTo(CheckpointRules.PoseAtArc(_flipArc, false));
                }
                else if (_flipTeleported && _flipArc >= 0f && Time.time >= _flipAt)
                {
                    _flipArc = -1f;
                    NetworkedVehicle.All[0].ServerDebugFlipRecover();
                }
            }

            if (_autoWarpSeconds > 0f && LastWarp < 0 && NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0].IsSpawned)
            {
                if (_autoWarpAt < 0f) _autoWarpAt = Time.time + _autoWarpSeconds;
                else if (Time.time >= _autoWarpAt) ServerWarpRelative(NetworkedVehicle.All[0], 1);
            }

            if (Time.time < _next) return;
            _next = Time.time + Interval;
            var cars = NetworkedVehicle.All;
            for (int i = 0; i < cars.Count; i++)
            {
                NetworkedVehicle car = cars[i];
                if (car == null || !car.IsSpawned || car.Vehicle == null) continue;
                int before = _server.Reached;
                if (!_server.Update(car.Vehicle.Body.position)) continue;
                Debug.Log(string.Format("[CHECKPOINT] reached {0}/{1} (was {2}) arc={3:F0}", _server.Reached + 1, CheckpointRules.Count, before + 1, CheckpointRules.At(_server.Reached).Arc));
                _networkManager.ServerManager.Broadcast(new CheckpointBroadcast { Reached = (short)_server.Reached }, false);
            }
        }

        private void OnBroadcast(CheckpointBroadcast message, Channel channel)
        {
            _client = message.Reached;
            if (message.Warp) HudEvents.Toast.Raise(new HudToast("Warped to checkpoint " + (message.Reached + 1) + " / " + CheckpointRules.Count, ToastTone.Info));
            if (!message.Silent && message.Reached >= 0) CheckpointEvents.Reached.Raise(new CheckpointInfo(message.Reached, CheckpointRules.Count));
        }

        private void BuildMarkers()
        {
            _markers = new GameObject("CheckpointMarkers");
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = new Color(1f, 0.85f, 0.2f, 1f) };
            for (int i = 0; i < CheckpointRules.Count; i++)
            {
                CheckpointPose pose = CheckpointRules.At(i);
                GameObject m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(m.GetComponent<Collider>());
                m.name = "Checkpoint" + i;
                m.transform.SetParent(_markers.transform, false);
                m.transform.position = pose.Position + Vector3.up * 1.5f;
                m.transform.rotation = pose.Rotation;
                m.transform.localScale = new Vector3(0.6f, 3f, 0.6f);
                m.GetComponent<Renderer>().sharedMaterial = material;
            }
        }
    }
}
