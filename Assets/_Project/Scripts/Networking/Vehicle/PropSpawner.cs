using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Spawns a fixed set of loose props when this process starts a server (positions are scene data, not magic numbers in code).
    /// A plain MonoBehaviour on purpose: scene NetworkObjects need FishNet's editor-time scene-id pass, which a generated scene lacks.
    /// </summary>
    public sealed class PropSpawner : MonoBehaviour
    {
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private NetworkObject _propPrefab;
        [SerializeField] private Transform[] _points;

        private bool _spawned;
        private readonly System.Collections.Generic.List<NetworkObject> _live = new System.Collections.Generic.List<NetworkObject>();

        private void OnEnable()
        {
            if (_networkManager != null) _networkManager.ServerManager.OnServerConnectionState += OnServerState;
        }

        private void OnDisable()
        {
            if (_networkManager != null) _networkManager.ServerManager.OnServerConnectionState -= OnServerState;
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Stopped) _spawned = false;
            if (args.ConnectionState != LocalConnectionState.Started || _spawned || _propPrefab == null || _points == null) return;
            _spawned = true;
            SpawnAll();
        }

        private void SpawnAll()
        {
            foreach (Transform point in _points)
            {
                if (point == null) continue;
                NetworkObject prop = Instantiate(_propPrefab, point.position, point.rotation);
                _networkManager.ServerManager.Spawn(prop);
                _live.Add(prop);
            }
        }

        /// <summary>Host, run restart: every loose prop (barrels, logs) the last run knocked about goes back to its scene point.</summary>
        public void ServerRespawn()
        {
            if (_networkManager == null || !_networkManager.IsServerStarted || !_spawned || _propPrefab == null || _points == null) return;
            foreach (NetworkObject prop in _live) if (prop != null && prop.IsSpawned) _networkManager.ServerManager.Despawn(prop);
            _live.Clear();
            SpawnAll();
        }
    }
}
