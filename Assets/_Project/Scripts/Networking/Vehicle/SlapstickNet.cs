using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Host to every client: state of one slapstick device (drawbridge progress, board angle, stone transform...). Small and unreliable; the host re-sends every second so late joiners catch up.</summary>
    public struct SlapstickStateBroadcast : IBroadcast
    {
        public byte Id;
        public Vector3 Pos;
        public Quaternion Rot;
        public float A;
        public float B;
        public byte Flags;
    }

    /// <summary>Client to host: this rider is holding the crank of device <see cref="Id"/> (sent on change and as a 5 Hz heartbeat while held). The host checks the rider really stands at the winch.</summary>
    public struct SlapstickCrankBroadcast : IBroadcast
    {
        public byte Id;
        public bool Held;
    }

    /// <summary>
    /// Plain MonoBehaviour (no NetworkObject to spawn) bridging the slapstick kit to FishNet: the host simulates the devices and broadcasts their state; clients mirror it. Riders are found / tumbled through
    /// <see cref="NetworkedPlayer"/> and <see cref="Ragdoll"/>, so every launch is decided by the host. Host authority only: a client can ask to crank but never sets progress. UNVERIFIED over a real network
    /// (loopback only); predicted bodies launched by the host are corrected by the usual reconcile.
    /// </summary>
    public sealed class SlapstickNet : MonoBehaviour
    {
        [SerializeField] private NetworkManager _networkManager;

        private const float SendInterval = 0.05f, KeepAlive = 1f;
        private float _nextSend, _nextCrank;
        private bool _wasHeld; private int _heldId = -1;
        private readonly Dictionary<int, SlapState> _sent = new Dictionary<int, SlapState>();
        private readonly Dictionary<int, float> _sentAt = new Dictionary<int, float>();

        private void OnEnable()
        {
            if (_networkManager == null) return;
            SlapstickWorld.FillRiders = FillRiders;
            SlapstickWorld.LaunchRider = Launch;
            _networkManager.ClientManager.RegisterBroadcast<SlapstickStateBroadcast>(OnState);
            _networkManager.ServerManager.RegisterBroadcast<SlapstickCrankBroadcast>(OnCrank);
        }

        private void OnDisable()
        {
            SlapstickWorld.FillRiders = null; SlapstickWorld.LaunchRider = null; SlapstickWorld.Authoritative = true;
            if (_networkManager == null) return;
            _networkManager.ClientManager.UnregisterBroadcast<SlapstickStateBroadcast>(OnState);
            _networkManager.ServerManager.UnregisterBroadcast<SlapstickCrankBroadcast>(OnCrank);
        }

        private static void FillRiders(List<Transform> into)
        {
            for (int i = 0; i < NetworkedPlayer.ServerAll.Count; i++)
            {
                NetworkedPlayer p = NetworkedPlayer.ServerAll[i];
                if (p != null && !p.InSeat) into.Add(p.transform);
            }
        }

        private static bool Launch(Transform rider, Vector3 dv)
        {
            NetworkedPlayer p = rider != null ? rider.GetComponent<NetworkedPlayer>() : null;
            return p != null && Ragdoll.Hit(p, dv, RagdollCause.Other);
        }

        private void Update()
        {
            if (_networkManager == null) return;
            bool host = _networkManager.IsServerStarted;
            SlapstickWorld.Authoritative = !_networkManager.IsClientStarted || host;
            if (host) HostSend();
            if (_networkManager.IsClientStarted) ClientCrank();
        }

        private void HostSend()
        {
            if (Time.unscaledTime < _nextSend) return;
            _nextSend = Time.unscaledTime + SendInterval;
            for (int i = 0; i < SlapstickWorld.Devices.Count; i++)
            {
                SlapstickDevice d = SlapstickWorld.Devices[i];
                if (d == null || d.Id < 0) continue;
                SlapState s = d.Capture();
                bool had = _sent.TryGetValue(d.Id, out SlapState old);
                bool stale = !_sentAt.TryGetValue(d.Id, out float at) || Time.unscaledTime - at > KeepAlive;
                bool changed = !had || old.Flags != s.Flags || Mathf.Abs(old.A - s.A) > 0.002f || Mathf.Abs(old.B - s.B) > 0.01f || (old.Pos - s.Pos).sqrMagnitude > 0.0004f || Quaternion.Angle(old.Rot, s.Rot) > 0.4f;
                if (!changed && !stale) continue;
                _sent[d.Id] = s; _sentAt[d.Id] = Time.unscaledTime;
                _networkManager.ServerManager.Broadcast(new SlapstickStateBroadcast { Id = (byte)d.Id, Pos = s.Pos, Rot = s.Rot, A = s.A, B = s.B, Flags = s.Flags }, false, Channel.Unreliable);
            }
        }

        private void OnState(SlapstickStateBroadcast m, Channel channel)
        {
            if (_networkManager.IsServerStarted) return;   // the host already simulated it
            SlapstickDevice d = SlapstickWorld.ById(m.Id);
            if (d != null) d.Apply(new SlapState { Pos = m.Pos, Rot = m.Rot, A = m.A, B = m.B, Flags = m.Flags });
        }

        /// <summary>SOLO FALLBACK cue: while a rig waits at a shut gate the countdown runs; say so (one contextual line, only near the gate) so a lone driver knows to stay put instead of ramming it.</summary>
        private static void OfferGateWaitHint(Vector3 from)
        {
            for (int i = 0; i < SlapstickWorld.Devices.Count; i++)
            {
                SlapstickDevice d = SlapstickWorld.Devices[i];
                float w = d is GateLatch gl ? gl.WaitFraction : d is MillstoneTrap mt ? mt.WaitFraction : 0f;
                if (w <= 0.02f || (d.transform.position - from).sqrMagnitude > 45f * 45f) continue;
                ContextHints.Offer("Wait", "The gate is winching open");
                return;
            }
        }

        private void ClientCrank()
        {
            NetworkedPlayer me = NetworkedPlayer.Local;
            ISlapHold near = null;
            if (me != null && !me.Driving && !me.InSeat)
                for (int i = 0; i < SlapstickWorld.Devices.Count; i++)
                    if (SlapstickWorld.Devices[i] is ISlapHold h && h.HoldAvailable && (h.HoldPoint - me.transform.position).sqrMagnitude < h.HoldReach * h.HoldReach) { near = h; break; }

            if (me != null) OfferGateWaitHint(me.transform.position);
            bool held = near != null && PlayerBridge.Intent.Winch;
            if (near != null) ContextHints.Offer(PlayerBridge.WinchLabel, held ? near.HoldingVerb : near.HoldVerb);
            if ((held != _wasHeld || (held && Time.unscaledTime >= _nextCrank)) )
            {
                int id = near != null ? near.Id : _heldId;
                if (id >= 0)
                {
                    _networkManager.ClientManager.Broadcast(new SlapstickCrankBroadcast { Id = (byte)id, Held = held }, Channel.Unreliable);
                    _nextCrank = Time.unscaledTime + 0.2f;
                }
            }

            _wasHeld = held; _heldId = near != null ? near.Id : (held ? _heldId : -1);
        }

        private void OnCrank(NetworkConnection conn, SlapstickCrankBroadcast m, Channel channel)
        {
            if (!_networkManager.IsServerStarted || !m.Held) return;
            if (!(SlapstickWorld.ById(m.Id) is ISlapHold d)) return;
            for (int i = 0; i < NetworkedPlayer.ServerAll.Count; i++)
            {
                NetworkedPlayer p = NetworkedPlayer.ServerAll[i];
                if (p == null || p.Owner != conn || p.InSeat) continue;
                float reach = d.HoldReach + 1f;
                if ((p.transform.position - d.HoldPoint).sqrMagnitude <= reach * reach) d.Hold(conn.ClientId);
                return;
            }
        }
    }
}
