using FishNet;
using FishNet.Managing;
using FishNet.Managing.Transporting;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Applies a <see cref="NetworkConditions"/> profile to FishNet's latency simulator for THIS process.
    /// The simulator delays/drops only what this process sends, so each side applies half the round trip:
    /// run the same profile on both server and client to get the full RTT.
    /// Dev/Phase 0 tool; compile it out of shipping builds before release.
    /// </summary>
    public sealed class NetworkConditionSimulator : MonoBehaviour
    {
        [SerializeField] private NetworkManager _networkManager;

        public NetworkConditions Current { get; private set; } = NetworkConditions.Perfect;

        private System.Random _jitterRandom = new System.Random(20260101);
        private LatencySimulator _simulator;

        private void Update()
        {
            // FishNet's simulator has a fixed latency; wobble it ourselves. Each side moves by +/- jitter/2 so the round trip moves by +/- jitter.
            if (_simulator == null || Current.JitterMs <= 0) return;
            double wobble = (_jitterRandom.NextDouble() * 2d - 1d) * Current.JitterMs * 0.5d;
            _simulator.SetLatency(System.Math.Max(0L, (long)System.Math.Round(Current.OneWayLatencyMs + wobble)));
        }

        public void Apply(NetworkConditions conditions)
        {
            NetworkManager nm = _networkManager != null ? _networkManager : InstanceFinder.NetworkManager;
            if (nm == null)
            {
                Debug.LogWarning("[FragileCargo] NetworkConditionSimulator: no NetworkManager yet.");
                return;
            }

            LatencySimulator sim = nm.TransportManager.LatencySimulator;
            _simulator = sim;
            _jitterRandom = new System.Random(20260101);
            sim.SetEnabled(!conditions.IsPerfect);
            sim.SetLatency(conditions.OneWayLatencyMs);
            sim.SetPacketLoss(conditions.PerDirectionLoss);
            sim.SetOutOfOrder(conditions.OutOfOrder);
            Current = conditions;
            Debug.Log("[FragileCargo] Network conditions (this side): " + conditions);
        }

        public bool TryApplyByName(string name)
        {
            if (!NetworkConditions.TryParse(name, out NetworkConditions c)) return false;
            Apply(c);
            return true;
        }
    }
}
