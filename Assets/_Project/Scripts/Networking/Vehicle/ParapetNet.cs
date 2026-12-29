using FishNet.Broadcast;
using FishNet.Managing;
using FishNet.Transporting;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Host to every client: parapet block <see cref="Index"/> burst (with its neighbours) with this push.</summary>
    public struct ParapetBurstBroadcast : IBroadcast
    {
        public int Index;
        public Vector3 Dir;
        public float Speed;
    }

    /// <summary>
    /// Plain MonoBehaviour (no NetworkObject, nothing to spawn): the host decides a burst from a contact, applies it and broadcasts it; clients only mirror.
    /// </summary>
    public sealed class ParapetNet : MonoBehaviour
    {
        [SerializeField] private NetworkManager _networkManager;

        private void OnEnable()
        {
            if (_networkManager == null) return;
            ParapetField.BurstRequested = OnRequested;
            _networkManager.ClientManager.RegisterBroadcast<ParapetBurstBroadcast>(OnBurst);
            _networkManager.ClientManager.OnClientConnectionState += OnClientState;
        }

        private void OnDisable()
        {
            ParapetField.BurstRequested = null;
            ParapetField.Authoritative = true;
            if (_networkManager == null) return;
            _networkManager.ClientManager.UnregisterBroadcast<ParapetBurstBroadcast>(OnBurst);
            _networkManager.ClientManager.OnClientConnectionState -= OnClientState;
        }

        private void OnClientState(ClientConnectionStateArgs args) => ParapetField.Authoritative = _networkManager.IsServerStarted;

        private void Update() => ParapetField.Authoritative = _networkManager == null || !_networkManager.IsClientStarted || _networkManager.IsServerStarted;

        private void OnRequested(int index, Vector3 dir, float speed)
        {
            if (!_networkManager.IsServerStarted) return; // only the host decides
            _networkManager.ServerManager.Broadcast(new ParapetBurstBroadcast { Index = index, Dir = dir, Speed = speed }, false);
            if (!_networkManager.IsClientStarted) ParapetField.ApplyBurst(index, dir, speed); // dedicated server: no client side to apply it
        }

        private static void OnBurst(ParapetBurstBroadcast m, Channel channel) => ParapetField.ApplyBurst(m.Index, m.Dir, m.Speed);
    }
}
