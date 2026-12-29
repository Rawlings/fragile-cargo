using System.Collections.Generic;
using FishNet.Object;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Lives on a player's car. The owner asks for a plank near a point; the host decides: it only ever uses anchors from the scene,
    /// refuses points far from the requester, rate-limits, caps how many planks one player has out, and never reuses an occupied span.
    /// (Roles — "only a support player may do this" — arrive with the player-role work; for now every car can.)
    /// </summary>
    public sealed class PlankPlacer : NetworkBehaviour
    {
        [SerializeField] private NetworkObject _plankPrefab;
        [SerializeField] private PlankConfig _config;
        [Tooltip("How far (m) from the requester's car the aim point may be.")]
        [SerializeField] private float _maxReach = 20f;
        [SerializeField] private float _cooldownSeconds = 1f;
        [SerializeField] private int _maxPlanksPerPlayer = 3;
        [Tooltip("How far ahead of the car (m) RequestAhead aims.")]
        [SerializeField] private float _aheadDistance = 8f;

        private readonly List<PlankAnchor> _anchors = new List<PlankAnchor>();
        private readonly Queue<NetworkObject> _mine = new Queue<NetworkObject>();
        private float _lastPlaced = float.NegativeInfinity;

        public int Accepted { get; private set; }
        public int Rejected { get; private set; }

        /// <summary>Owner side (the driver): ask the host for a plank ahead of the car. The host works out the aim point itself.</summary>
        public void RequestAhead()
        {
            if (!IsOwner) return;
            ServerPlaceAheadRpc();
        }

        [ServerRpc]
        private void ServerPlaceAheadRpc() => PlaceAheadOnServer();

        /// <summary>
        /// Host only: lay a plank ahead of this car. Called for the driver's own request and for a support player riding the car; the aim
        /// is always derived from the car's authoritative pose, never from anything a client sent.
        /// </summary>
        public void PlaceAheadOnServer()
        {
            Vector3 aim = transform.position + Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized * _aheadDistance;
            PlaceOnServer(aim, transform.position);
        }

        /// <summary>The plank tuning (clients use it to know where a plank could go, for the "Place plank" prompt).</summary>
        public PlankConfig Config => _config;

        /// <summary>Host only: a player on foot asks for a plank where it stands (the host's own record of where that player is, never a client's claim).</summary>
        public void PlaceNearOnServer(Vector3 playerPosition) => PlaceOnServer(playerPosition, playerPosition);

        private void PlaceOnServer(Vector3 aim, Vector3 reachFrom)
        {
            if (!IsServerStarted) return;
            if (!Validate(aim, reachFrom, out PlankPose pose, out string reason))
            {
                Rejected++;
                Debug.Log(string.Format("[PLANK] rejected ({0}): aim={1} car={2} anchors={3}", reason, aim, transform.position, _anchors.Count));
                return;
            }

            while (_mine.Count >= _maxPlanksPerPlayer)
            {
                NetworkObject oldest = _mine.Dequeue();
                if (oldest != null && oldest.IsSpawned) ServerManager.Despawn(oldest);
            }

            Vector3 up = pose.Rotation * Vector3.up;
            Vector3 position = pose.Position - up * (_config.Thickness * 0.5f); // top surface level with the anchors
            NetworkObject plank = Instantiate(_plankPrefab, position, pose.Rotation);
            plank.GetComponent<NetworkedPlank>().Plank.LoadScale = PlankAnchorPoint.LoadScaleNear(pose.Position, _config.Length * 0.5f); // crumbling spans (canyon ledge): a weaker plank
            ServerManager.Spawn(plank);
            _mine.Enqueue(plank);
            _lastPlaced = Time.time;
            Accepted++;
        }

        private bool Validate(Vector3 aim, Vector3 reachFrom, out PlankPose pose, out string reason)
        {
            pose = default;
            reason = "ok";
            if (_plankPrefab == null || _config == null) { reason = "not configured"; return false; }
            if (float.IsNaN(aim.x) || float.IsNaN(aim.y) || float.IsNaN(aim.z) || float.IsInfinity(aim.x + aim.y + aim.z)) { reason = "bad aim"; return false; }
            if (Time.time - _lastPlaced < _cooldownSeconds) { reason = "cooldown"; return false; }
            if ((aim - reachFrom).sqrMagnitude > _maxReach * _maxReach) { reason = "too far from the requester"; return false; }

            PlankAnchorPoint.Collect(_anchors);
            if (!PlankMath.TrySnap(aim, _anchors, _config, out pose)) { reason = "no bridgeable anchor pair near the aim point"; return false; }

            // One plank per span.
            for (int i = 0; i < NetworkedPlank.All.Count; i++)
            {
                if ((NetworkedPlank.All[i].transform.position - pose.Position).sqrMagnitude < 1f) { reason = "span occupied"; return false; }
            }

            return true;
        }
    }
}
