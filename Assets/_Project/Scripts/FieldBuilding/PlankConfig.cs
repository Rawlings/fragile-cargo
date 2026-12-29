using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>Tunables for a bridging plank. Units: metres, kg, newtons, seconds.</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Plank Config", fileName = "PlankConfig")]
    public sealed class PlankConfig : ScriptableObject
    {
        [Header("Shape")]
        [Min(0.5f)] public float Length = 4f;
        [Min(0.2f)] public float Width = 1.8f;
        [Min(0.02f)] public float Thickness = 0.15f;
        [Min(1f)] public float Mass = 150f;

        [Header("Strength")]
        [Tooltip("Total weight (N, summed over wheels) the plank carries without failing. A 1200 kg car is ~11.8 kN at rest.")]
        [Min(100f)] public float LoadLimit = 14000f;
        [Tooltip("How long (s) the plank may stay above its load limit before it snaps. Short spikes (landing) are survivable.")]
        [Min(0f)] public float OverloadSeconds = 0.15f;

        [Header("Placement")]
        [Tooltip("How far (m) each end of the plank must rest on the ground beyond the gap.")]
        [Min(0.05f)] public float MinimumBearing = 0.4f;
        [Tooltip("Anchors farther than this (m) from the aim point are ignored.")]
        [Min(0.5f)] public float AimRadius = 6f;
        [Tooltip("The smallest gap (m) worth bridging.")]
        [Min(0f)] public float MinimumGap = 0.5f;
    }
}
