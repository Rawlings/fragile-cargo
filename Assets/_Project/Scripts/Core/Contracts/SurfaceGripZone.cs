using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>Put on a surface collider (or a parent): <c>RaycastVehicle</c> (bus and trailer) reads it because it ignores PhysicsMaterial.</summary>
    public sealed class SurfaceGripZone : MonoBehaviour
    {
        public SurfaceGripConfig Config;
    }
}
