using System;
using System.Collections.Generic;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Collects how far the client's prediction was from the server's authoritative state each time a reconcile arrives.
    /// This is the raw material for the Phase 0 desync / rubber-banding criteria.
    /// </summary>
    public sealed class ReconcileStats
    {
        private readonly List<float> _errors = new List<float>(1024);

        public int Count => _errors.Count;
        public float Max { get; private set; }
        public int Unmatched { get; private set; }
        /// <summary>Reconciles whose tick label was off by one against local history (scored against the matching neighbour).</summary>
        public int Slips { get; private set; }

        private readonly List<float> _times = new List<float>(1024);

        /// <param name="seconds">When the reconcile was scored (any monotonic clock); lets <see cref="Recovery"/> report how long a correction burst lasted.</param>
        public void Record(float errorMetres, float seconds = float.NaN)
        {
            if (float.IsNaN(errorMetres) || float.IsInfinity(errorMetres)) errorMetres = float.MaxValue;
            _errors.Add(errorMetres);
            _times.Add(seconds);
            if (errorMetres > Max) Max = errorMetres;
        }

        /// <summary>
        /// Number of distinct correction *events* above the threshold: a run of consecutive over-threshold reconciles
        /// counts once (one rubber-band the player feels, not one per tick it lasts).
        /// </summary>
        public int CountEventsAbove(float thresholdMetres)
        {
            int events = 0;
            bool inEvent = false;
            for (int i = 0; i < _errors.Count; i++)
            {
                bool over = _errors[i] > thresholdMetres;
                if (over && !inEvent) events++;
                inEvent = over;
            }

            return events;
        }

        /// <summary>A reconcile arrived but the client had no recorded local state for that tick to compare with.</summary>
        public void RecordUnmatched() => Unmatched++;

        public void RecordSlip() => Slips++;

        /// <summary>Forget everything recorded so far (smoke harness: the dev warp teleports the rig 1.9 km, which is not a prediction error a player can have).</summary>
        public void Clear() { _times.Clear(); _errors.Clear(); Max = 0f; Unmatched = 0; Slips = 0; }

        public int CountAbove(float thresholdMetres)
        {
            int n = 0;
            for (int i = 0; i < _errors.Count; i++)
            {
                if (_errors[i] > thresholdMetres) n++;
            }

            return n;
        }

        /// <summary>Percentile in [0,1] using nearest-rank; 0 when empty.</summary>
        public float Percentile(float p)
        {
            if (_errors.Count == 0) return 0f;
            var sorted = new List<float>(_errors);
            sorted.Sort();
            int rank = (int)Math.Ceiling(Math.Min(1f, Math.Max(0f, p)) * sorted.Count) - 1;
            return sorted[Math.Max(0, Math.Min(sorted.Count - 1, rank))];
        }

        /// <summary>First time the error exceeded <paramref name="bigMetres"/> and the last time it was still above <paramref name="settledMetres"/> afterwards (burst length = last - first). False when it never went big or no clock was given.</summary>
        public bool Recovery(float bigMetres, float settledMetres, out float firstBig, out float lastUnsettled)
        {
            firstBig = lastUnsettled = 0f;
            int first = -1;
            for (int i = 0; i < _errors.Count; i++) if (_errors[i] > bigMetres && !float.IsNaN(_times[i])) { first = i; break; }
            if (first < 0) return false;
            firstBig = _times[first];
            lastUnsettled = firstBig;
            for (int i = first; i < _errors.Count; i++) if (_errors[i] > settledMetres) lastUnsettled = _times[i];
            return true;
        }

        public override string ToString()
        {
            string rec = Recovery(0.25f, 0.05f, out float a, out float b) ? string.Format(" burst first>0.25m@{0:F1}s last>0.05m@{1:F1}s recovery={2:F1}s", a, b, b - a) : "";
            return string.Format("reconciles={0} unmatched={1} tickSlips={8} err p50={2:F3} p95={3:F3} p99={4:F3} max={5:F3} m, >0.25m={6} events>0.25m={7}",
                Count, Unmatched, Percentile(0.5f), Percentile(0.95f), Percentile(0.99f), Max, CountAbove(0.25f), CountEventsAbove(0.25f), Slips) + rec;
        }
    }
}
