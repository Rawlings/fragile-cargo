using UnityEngine;

namespace FragileCargo.VehiclePhysics
{
    /// <summary>Pure kill-plane rule: a body that is below the kill height, or whose position is not a number, has left the world and must be recovered.</summary>
    public static class FallRule
    {
        public static bool ShouldRecover(Vector3 position, float killHeight)
        {
            if (float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsNaN(position.z)) return true;
            if (float.IsInfinity(position.x) || float.IsInfinity(position.y) || float.IsInfinity(position.z)) return true;
            return position.y < killHeight;
        }
    }
}
