using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Remembers where a predicted body was on each local tick so a later server reconcile (labelled with a tick) can be scored
    /// against what the client predicted. The reconcile's tick label occasionally slips by one against the local tick (see
    /// ROADMAP P0-3a), so a poor match is re-scored against the neighbouring ticks and reported as a slip.
    /// </summary>
    public sealed class ReconcileHistory
    {
        private const int Size = 512;
        private const float SlipCheckMetres = 0.05f;

        private readonly uint[] _ticks = new uint[Size];
        private readonly Vector3[] _positions = new Vector3[Size];
        private readonly Quaternion[] _rotations = new Quaternion[Size];

        public void Record(uint tick, Vector3 position, Quaternion rotation)
        {
            uint slot = tick % Size;
            _ticks[slot] = tick;
            _positions[slot] = position;
            _rotations[slot] = rotation;
        }

        /// <summary>Scores a server state. False if no local state exists for that tick (e.g. history not yet filled).</summary>
        public bool TryScore(uint tick, Vector3 serverPosition, Quaternion serverRotation, out float positionError, out float angleErrorDegrees, out bool slipped)
        {
            slipped = false;
            positionError = angleErrorDegrees = 0f;
            if (!Has(tick)) return false;

            uint chosen = tick;
            float error = Vector3.Distance(_positions[tick % Size], serverPosition);
            if (error > SlipCheckMetres)
            {
                foreach (uint candidate in new[] { tick - 1, tick + 1 })
                {
                    if (!Has(candidate)) continue;
                    float e = Vector3.Distance(_positions[candidate % Size], serverPosition);
                    if (e <= SlipCheckMetres && e < error)
                    {
                        error = e;
                        chosen = candidate;
                        slipped = true;
                    }
                }
            }

            positionError = error;
            angleErrorDegrees = Quaternion.Angle(_rotations[chosen % Size], serverRotation);
            return true;
        }

        // tick 0 is the array's default fill: a reconcile labelled 0 (a late joiner's first state) would match an empty slot and score a ~1 km 'error' against the origin
        private bool Has(uint tick) => tick != 0 && _ticks[tick % Size] == tick;
    }
}
