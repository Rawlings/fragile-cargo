using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Gives each connecting player their avatar. With <c>-roles</c> the first player is the driver (car + trailer + crate) and everyone
    /// after is a support player riding that car; without it every player gets their own car (the older multi-car prediction tests).
    /// </summary>
    public sealed class RoleSpawner : MonoBehaviour
    {
        [SerializeField] private NetworkObject _driverPrefab;
        [SerializeField] private NetworkObject _supportPrefab;
        [Tooltip("On-foot human (NetworkedPlayer + NetworkedSupport). When set (with -roles) every connection gets one: the first also gets the car, the rest walk and can drive.")]
        [SerializeField] private NetworkObject _playerPrefab;
        public Transform[] Spawns = new Transform[0];

        private NetworkManager _networkManager;
        private bool _roles;
        private int _nextSpawn;
        private int _supportCount;
        private NetworkObject _driver;

        public void SetPlayerPrefab(NetworkObject player) => _playerPrefab = player;

        public void SetPrefabs(NetworkObject driver, NetworkObject support)
        {
            _driverPrefab = driver;
            _supportPrefab = support;
        }

        private void Awake()
        {
            _networkManager = GetComponentInParent<NetworkManager>();
            _roles = LaunchOptions.Parse(System.Environment.GetCommandLineArgs()).Roles;
            _networkManager.SceneManager.OnClientLoadedStartScenes += OnClientLoaded;
            _networkManager.ServerManager.OnServerConnectionState += OnServerState;
            _networkManager.ServerManager.OnRemoteConnectionState += OnRemoteState;
        }

        private void OnDestroy()
        {
            if (_networkManager == null) return;
            _networkManager.SceneManager.OnClientLoadedStartScenes -= OnClientLoaded;
            _networkManager.ServerManager.OnServerConnectionState -= OnServerState;
            _networkManager.ServerManager.OnRemoteConnectionState -= OnRemoteState;
        }

        /// <summary>FishNet (LiteNetLib) hands a freed connection id to the next joiner: a rejoining or late player must not be mistaken for the one who left, or it would get no body.</summary>
        private void OnRemoteState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped) _spawnedFor.Remove(conn.ClientId);
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Stopped) return;
            _nextSpawn = 0;
            _supportCount = 0;
            _driver = null;
            _spawnedFor.Clear();
        }

        private readonly System.Collections.Generic.HashSet<int> _spawnedFor = new System.Collections.Generic.HashSet<int>();

        private void OnClientLoaded(NetworkConnection conn, bool asServer)
        {
            if (!asServer) return;
            CampaignSession cs = CampaignSession.Instance;
            if (cs != null && !cs.HasIdentity(conn)) { StartCoroutine(WaitForIdentity(conn)); return; } // the stable id is what maps a reconnect to its old slot
            Spawn(conn);
        }

        private System.Collections.IEnumerator WaitForIdentity(NetworkConnection conn)
        {
            for (float t = 0f; t < 3f && conn.IsActive && !CampaignSession.Instance.HasIdentity(conn); t += Time.unscaledDeltaTime) yield return null;
            if (conn.IsActive) Spawn(conn);
        }

        private void Spawn(NetworkConnection conn)
        {
            // one body per connection: OnClientLoadedStartScenes plus the identity wait could otherwise both reach here
            if (CampaignSession.Instance != null && CampaignSession.Instance.IsRedirected(conn)) { Debug.Log("[ROLES] connection " + conn.ClientId + " is being sent to this level; no body for its old-level session"); return; }
            if (!_spawnedFor.Add(conn.ClientId)) { Debug.Log("[ROLES] connection " + conn.ClientId + " already has a body; ignoring the duplicate spawn request"); return; }
            if (_roles && _playerPrefab != null)
            {
                SpawnPlayer(conn);
                return;
            }

            bool support = _roles && _driver != null && _driver.IsSpawned;
            NetworkObject prefab = support ? _supportPrefab : _driverPrefab;
            if (prefab == null)
            {
                Debug.LogWarning("[RoleSpawner] no prefab for connection " + conn.ClientId);
                return;
            }

            Transform spawn = Spawns.Length > 0 ? Spawns[_nextSpawn % Spawns.Length] : null;
            Vector3 position = spawn != null ? spawn.position : prefab.transform.position;
            Quaternion rotation = spawn != null ? spawn.rotation : prefab.transform.rotation;
            if (!support) _nextSpawn++;

            Debug.Log(string.Format("[ROLES] connection {0}: roles={1} driverSpawned={2} -> {3}", conn.ClientId, _roles, _driver != null && _driver.IsSpawned, support ? "support" : "driver"));
            NetworkObject nob = Instantiate(prefab, position, rotation);
            _networkManager.ServerManager.Spawn(nob, conn);
            _networkManager.SceneManager.AddOwnerToDefaultScene(nob);

            if (support) nob.GetComponent<NetworkedSupport>().ServerAssign(_driver, _supportCount++);
            else if (_roles) _driver = nob;
        }

        /// <summary>Player mode: the first connection gets the rig (car, trailer, crate) and everyone gets a human standing by the driver door.</summary>
        private void SpawnPlayer(NetworkConnection conn)
        {
            bool first = _driver == null || !_driver.IsSpawned;
            Transform spawn = Spawns.Length > 0 ? Spawns[0] : null;
            CampaignSession campaign = CampaignSession.Instance;
            if (first)
            {
                Vector3 carPosition = spawn != null ? spawn.position : _driverPrefab.transform.position;
                Quaternion carRotation = spawn != null ? spawn.rotation : _driverPrefab.transform.rotation;
                // A rig that is created mid-run (loaded save, or the driver left and somebody rejoined) starts at the group's last checkpoint, not at the start.
                int checkpoint = FragileCargo.Core.Campaign.CampaignState.RestoreSaved ? FragileCargo.Core.Campaign.CampaignState.Model.Checkpoint
                    : CheckpointTracker.Instance != null ? CheckpointTracker.Instance.Reached : -1;
                if (checkpoint >= 0 && FragileCargo.Core.Level.CheckpointRules.Count > 0)
                {
                    FragileCargo.Core.Level.CheckpointPose pose = FragileCargo.Core.Level.CheckpointRules.At(FragileCargo.Core.Level.CheckpointRules.PlaceableAtOrBefore(checkpoint));
                    carPosition = pose.Position;
                    carRotation = pose.Rotation;
                }

                _driver = Instantiate(_driverPrefab, carPosition, carRotation);
                _networkManager.ServerManager.Spawn(_driver, conn);
                _networkManager.SceneManager.AddOwnerToDefaultScene(_driver);
            }

            // Beside the driver door (left of the car), a little further out for each later player.
            Transform car = _driver.transform;
            int campaignSlot = campaign != null ? campaign.SlotOf(conn) : -1;
            int slot = first ? 0 : campaignSlot > 0 ? campaignSlot : 1 + _supportCount;
            if (campaign != null) campaign.NoteRole(conn, first);
            // The driver starts a few metres behind the trailer's rear, off to the left, so the first camera frame (behind the player) shows trailer, crate, bus and the road ahead.
            Vector3 stand = first
                ? car.TransformPoint(new Vector3(-2.6f, -0.75f, -10.5f))
                : car.TransformPoint(new Vector3(FragileCargo.Core.BusArtConfig.Active.BusScale * 2.2f + 0.9f * (slot % 2), -0.75f, -0.2f - 1.1f * (slot / 2))); // the sliding door is on the right: everybody after the first starts beside it
            NetworkObject player = Instantiate(_playerPrefab, stand, first ? car.rotation : car.rotation * Quaternion.Euler(0f, -90f, 0f));
            _networkManager.ServerManager.Spawn(player, conn);
            _networkManager.SceneManager.AddOwnerToDefaultScene(player);
            player.GetComponent<NetworkedPlayer>().ServerSetVehicle(_driver);

            var support = player.GetComponent<NetworkedSupport>();
            if (support != null)
            {
                if (first) support.ServerSetLook(3);
                else support.ServerAssign(_driver, _supportCount);
            }

            if (!first) _supportCount++;
            if (first) Debug.Log("[ROLES] rig car " + car.position.ToString("F1") + " fwd " + car.forward.ToString("F2") + " player " + stand.ToString("F1") + " playerYaw " + player.transform.eulerAngles.y.ToString("F0"));
            if (first)
            {
                float groundY = float.NaN;
                RaycastHit[] hits = Physics.RaycastAll(car.position + Vector3.up * 30f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                    if (!hits[i].collider.transform.IsChildOf(car) && (float.IsNaN(groundY) || hits[i].point.y > groundY) && hits[i].point.y < car.position.y + 1.5f) groundY = hits[i].point.y;
                Debug.Log(string.Format("[ROLES] rig spawn scene={0} carY={1:F2} groundY={2:F2} checkpoint={3}", SceneManager.GetActiveScene().name, car.position.y, groundY, FragileCargo.Core.Campaign.CampaignState.Model.Checkpoint));
            }

            Debug.Log(string.Format("[ROLES] connection {0}: player mode -> {1} (on foot beside the car)", conn.ClientId, first ? "driver-capable (owns the car)" : "support player"));
        }
    }
}
