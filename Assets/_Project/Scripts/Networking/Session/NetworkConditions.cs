using System;

namespace FragileCargo.Networking
{
    /// <summary>
    /// A named network quality profile, expressed as what a player would quote: round-trip time and the chance a
    /// round trip loses a packet. FishNet's simulator is per-direction and has no jitter, so <see cref="OneWayLatencyMs"/>,
    /// <see cref="PerDirectionLoss"/> and <see cref="OutOfOrder"/> translate it (each side of the connection applies its own half).
    /// </summary>
    public readonly struct NetworkConditions
    {
        public readonly string Name;
        public readonly int RttMs;
        /// <summary>Probability (0..1) that a request/response round trip is disturbed by loss.</summary>
        public readonly float RoundTripLoss;
        /// <summary>Stand-in for jitter: fraction (0..1) of unreliable packets delivered out of order.</summary>
        public readonly float OutOfOrder;
        /// <summary>Round-trip time wobbles within +/- this many ms (the simulator re-rolls each side's latency every frame, which also reorders packets).</summary>
        public readonly int JitterMs;

        public NetworkConditions(string name, int rttMs, float roundTripLoss, float outOfOrder, int jitterMs = 0)
        {
            JitterMs = Math.Max(0, jitterMs);
            Name = name;
            RttMs = Math.Max(0, rttMs);
            RoundTripLoss = Math.Min(1f, Math.Max(0f, roundTripLoss));
            OutOfOrder = Math.Min(1f, Math.Max(0f, outOfOrder));
        }

        public bool IsPerfect => RttMs == 0 && RoundTripLoss <= 0f && OutOfOrder <= 0f && JitterMs == 0;

        /// <summary>Latency each side adds to its outgoing packets (ms).</summary>
        public long OneWayLatencyMs => RttMs / 2;

        /// <summary>Loss each side applies so that both directions together give <see cref="RoundTripLoss"/>: 1 - sqrt(1 - p).</summary>
        public double PerDirectionLoss => 1d - Math.Sqrt(1d - RoundTripLoss);

        public static readonly NetworkConditions Perfect = new NetworkConditions("Perfect", 0, 0f, 0f);
        public static readonly NetworkConditions Lan = new NetworkConditions("Lan", 10, 0f, 0f);
        public static readonly NetworkConditions Good = new NetworkConditions("Good", 50, 0.005f, 0f);
        /// <summary>The Phase 0 acceptance profile: 100 ms RTT, 2 % loss, a little reordering for jitter.</summary>
        public static readonly NetworkConditions Typical = new NetworkConditions("Typical", 100, 0.02f, 0.01f);
        /// <summary>The Phase 0 criterion-2 profile exactly as written: 100 ms RTT, 2 % loss, 20 ms jitter (no artificial reordering).</summary>
        public static readonly NetworkConditions Spec = new NetworkConditions("Spec", 100, 0.02f, 0f, 20);
        public static readonly NetworkConditions Poor = new NetworkConditions("Poor", 200, 0.05f, 0.02f);
        public static readonly NetworkConditions Awful = new NetworkConditions("Awful", 350, 0.10f, 0.05f);

        public static readonly NetworkConditions[] All = { Perfect, Lan, Good, Typical, Spec, Poor, Awful };

        /// <summary>Case-insensitive lookup by name; returns false for unknown names.</summary>
        public static bool TryParse(string name, out NetworkConditions result)
        {
            foreach (NetworkConditions c in All)
            {
                if (string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    result = c;
                    return true;
                }
            }

            result = Perfect;
            return false;
        }

        public override string ToString() => string.Format("{0} (RTT {1} ms +/-{4}, loss {2:P1}, reorder {3:P1})", Name, RttMs, RoundTripLoss, OutOfOrder, JitterMs);
    }
}
