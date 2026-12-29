using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Scene-authored waypoints for the auto-boarding bot (drive to the dock, then onto the barge deck).</summary>
    public sealed class BoardingRoute : MonoBehaviour
    {
        public Transform[] Waypoints;
        [Tooltip("Bot cruise speed (m/s) between waypoints: faster drives hurt the crate more.")]
        public float CruiseSpeed = 6f;
        [Tooltip("Seconds to wait (braked) on arriving at each waypoint before moving on; 0 = don't wait.")]
        public float[] HoldSeconds;

        public Vector3[] Positions()
        {
            var positions = new Vector3[Waypoints != null ? Waypoints.Length : 0];
            for (int i = 0; i < positions.Length; i++) positions[i] = Waypoints[i].position;
            return positions;
        }
    }
}
