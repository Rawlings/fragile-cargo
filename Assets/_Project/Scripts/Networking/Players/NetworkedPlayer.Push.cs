using FishNet.Object;
using FragileCargo.Core;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Shove the bus: an on-foot player walking at the bus pushes it. The owner only sends its walking direction (intent, ~10 Hz); the host checks
    /// the player is really beside the hull, adds up every pusher's force (PushRules) and hands it to the bus (NetworkedVehicle), which applies it in the predicted step. Feel is not human-verified.
    /// </summary>
    public sealed partial class NetworkedPlayer
    {
        private const float PushSendInterval = 0.1f;
        private Collider[] _hull;
        private Transform _hullOf;
        private NetworkedVehicle _hullBus;
        private Rigidbody _hullBody; // cached with the hull: no GetComponent per fixed step
        private float _pushLogAt;
        private Vector3 _pushLogFrom;
        private float _nextPushSend;
        private bool _pushSent;
        private float _pushSentAt = -10f; // owner: when the last shove intent went out; the predicted pose expires on its own, whichever code path stops the sending
        private Vector3 _pushDir;
        private float _pushUntil;
        private static readonly Pusher[] PushBuffer = new Pusher[8];

        private readonly FishNet.Object.Synchronizing.SyncVar<bool> _pushing = new FishNet.Object.Synchronizing.SyncVar<bool>();

        /// <summary>True while the host holds a live shove intent from this player. Host: the live intent; everyone else (the pusher included): the synced bit, so every client can show the push pose.</summary>
        public bool Pushing => IsServerStarted ? Time.time < _pushUntil : IsOwner ? _pushSent && Time.time < _pushSentAt + PushConfig.Active.IntentLife : _pushing.Value; // the owner predicts its own pose from the intent it is sending, so it does not wait a round trip

        // Host: mirror the live-intent state into the one-bit SyncVar (writes only on change)
        private void SyncPushing()
        {
            bool live = Time.time < _pushUntil;
            if (_pushing.Value != live) _pushing.Value = live;
        }

        private bool HullPoint(Transform car, Vector3 from, out Vector3 point)
        {
            if (_hullOf != car) { _hull = car.GetComponentsInChildren<Collider>(); _hullBody = car.GetComponent<Rigidbody>(); _hullBus = car.GetComponent<NetworkedVehicle>(); _hullOf = car; }
            float best = float.MaxValue;
            point = from;
            foreach (Collider c in _hull)
            {
                if (c == null || c.isTrigger || !c.enabled) continue;
                Vector3 p = c.ClosestPoint(from);
                float d = (p - from).sqrMagnitude;
                if (d < best) { best = d; point = p; }
            }
            return best < float.MaxValue;
        }

        /// <summary>True when the feet at <paramref name="feet"/> are on the bus itself (cabin floor, roof, boards).</summary>
        private bool Aboard(Vector3 feet) =>
            _vehicle.Value != null && Physics.Raycast(feet + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)
            && hit.rigidbody != null && hit.rigidbody.transform == _vehicle.Value.transform;

        // Owner: tell the host which way we are walking while we are at the bus. Stop sending (intent expires) when we are not.
        private void PushOwnerTick(PlayerIntent intent, float now)
        {
            if (_vehicle.Value == null || !intent.Sprint || intent.Move.sqrMagnitude < 0.04f || Aboard(transform.position)) { _pushSent = false; return; }
            Vector3 dir = Quaternion.Euler(0f, intent.CameraYaw, 0f) * new Vector3(intent.Move.x, 0f, intent.Move.y);
            PushConfig cfg = PushConfig.Active;
            if (!HullPoint(_vehicle.Value.transform, transform.position, out Vector3 hp)) { _pushSent = false; return; }
            Vector3 to = hp - transform.position; to.y = 0f;
            if (!PushRules.Counts(new Pusher(dir, to.magnitude, to), cfg.Reach, cfg.MinFacing)) { _pushSent = false; return; }
            if (now < _nextPushSend) return;
            _nextPushSend = now + PushSendInterval;
            _pushSent = true;
            _pushSentAt = now;
            ServerPush(dir.x, dir.z);
        }

        [ServerRpc]
        private void ServerPush(float x, float z)
        {
            if (InSeat || float.IsNaN(x + z) || float.IsInfinity(x + z)) return;
            var dir = new Vector3(x, 0f, z);
            if (dir.sqrMagnitude < 0.01f) return;
            if (Aboard(_serverPos)) return; // walking about inside the bus is not a shove (it released the brakes and tyre grip)
            _pushDir = dir.normalized;
            _pushUntil = Time.time + PushConfig.Active.IntentLife;
        }

        // Host: runs once per fixed step (from the first player), sums every live pusher per bus and applies the force.
        private void FixedUpdate()
        {
            if (!IsServerStarted || ServerAll.Count == 0 || ServerAll[0] != this) return;
            PushConfig cfg = PushConfig.Active;
            for (int i = 0; i < ServerAll.Count; i++)
            {
                NetworkedPlayer a = ServerAll[i];
                if (a._vehicle.Value == null || !a.Pushing) continue;
                bool first = true;
                for (int k = 0; k < i; k++) if (ServerAll[k]._vehicle.Value == a._vehicle.Value && ServerAll[k].Pushing) { first = false; break; }
                if (!first) continue; // this bus was already handled through an earlier pusher
                Transform car = a._vehicle.Value.transform;
                a.HullPoint(car, car.position, out _); // fills the cached body
                int n = 0;
                for (int j = i; j < ServerAll.Count && n < PushBuffer.Length; j++)
                {
                    NetworkedPlayer p = ServerAll[j];
                    if (p._vehicle.Value != a._vehicle.Value || !p.Pushing || p.InSeat) continue;
                    if (!p.HullPoint(car, p._serverPos, out Vector3 hp)) continue;
                    Vector3 to = hp - p._serverPos; to.y = 0f;
                    PushBuffer[n++] = new Pusher(p._pushDir, to.magnitude, to);
                }
                float reach = cfg.Reach + 0.4f; // +0.4: pose lag
                Vector3 force = PushRules.Sum(PushBuffer, n, cfg.ForcePerPusher, cfg.MaxTotalForce, reach, cfg.MinFacing);
                NetworkedVehicle bus = a._hullBus;
                Rigidbody rb = a._hullBody;
                // The bus is a predicted body owned by its driver: shoving is for a stuck/slow bus (D-push); above MaxBusSpeed the crowd is ignored.
                if (rb == null || bus == null || force.sqrMagnitude <= 0f || rb.linearVelocity.magnitude > cfg.MaxBusSpeed) continue;
                int crew = PushRules.Count(PushBuffer, n, reach, cfg.MinFacing);
                bus.ServerSetPush(force, crew);
                if (Time.time >= a._pushLogAt)
                {
                    if (a._pushLogFrom == Vector3.zero) a._pushLogFrom = car.position; // first line: nothing to measure from yet
                    Debug.Log("[PUSH] pushers=" + crew + " force=" + force.magnitude.ToString("F0") + " moved=" + (car.position - a._pushLogFrom).magnitude.ToString("F2") + " speed=" + rb.linearVelocity.magnitude.ToString("F2"));
                    a._pushLogAt = Time.time + 1f;
                    a._pushLogFrom = car.position;
                }
            }
        }
    }
}
