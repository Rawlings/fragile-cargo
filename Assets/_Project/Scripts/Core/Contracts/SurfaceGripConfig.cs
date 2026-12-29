using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>Tunables for a rolling-surface type (mud, bog): wheels over it lose grip and gain drag. Data-driven; see <see cref="SurfaceGripZone"/>.</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Surface Grip", fileName = "SurfaceGrip")]
    public sealed class SurfaceGripConfig : ScriptableObject
    {
        [Tooltip("Multiplies tyre friction (mu) of every wheel on this surface. 1 = road.")]
        [Range(0.2f, 1f)] public float GripMultiplier = 0.7f;
        [Tooltip("Extra rolling resistance (x wheel load, like VehicleConfig.RollingResistance) while on this surface. 0.18 = about 1.8 m/s^2 of drag.")]
        [Range(0f, 0.6f)] public float ExtraRollingResistance = 0.18f;
    }
}
