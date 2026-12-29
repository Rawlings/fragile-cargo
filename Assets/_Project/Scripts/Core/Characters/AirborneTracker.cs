using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>Decides when a rider counts as airborne for animation. A raw "no ground contact" / "moving fast vertically" signal flickers on platforms, bumps and teleports, which put the jump/fall pose on a rider standing still. This requires the signal to hold for <see cref="MinAirSeconds"/> and ignores teleports (a position jump above <see cref="TeleportMeters"/> in one step resets everything).</summary>
    public struct AirborneTracker
    {
        public const float MinAirSeconds = 0.12f;
        public const float TeleportMeters = 2f;

        private float _air;
        private Vector3 _last;
        private bool _hasLast;

        public bool Airborne => _air >= MinAirSeconds;

        /// <summary>Feed once per frame. <paramref name="rawAirborne"/> is the instantaneous guess; returns the debounced result.</summary>
        public bool Step(bool rawAirborne, Vector3 position, float dt)
        {
            if (_hasLast && (position - _last).sqrMagnitude > TeleportMeters * TeleportMeters) _air = 0f;
            else _air = rawAirborne ? _air + dt : 0f;
            _last = position; _hasLast = true;
            return Airborne;
        }

        public void Reset() { _air = 0f; _hasLast = false; }
    }
}
