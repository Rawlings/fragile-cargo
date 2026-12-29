using UnityEngine;

namespace FragileCargo.CargoSystem
{
    /// <summary>Tunables for the tow hitch (a ConfigurableJoint between car and trailer). Angles in degrees, damping in N*m*s/rad.</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Hitch Config", fileName = "HitchConfig")]
    public sealed class HitchConfig : ScriptableObject
    {
        [Header("Anchors (local space)")]
        [Tooltip("Hitch ball position in the towing vehicle's local space.")]
        public Vector3 AnchorOnTow = new Vector3(0f, 0.29f, -3.658f);
        [Tooltip("Coupler position in the trailer's local space.")]
        public Vector3 AnchorOnTrailer = new Vector3(0f, -0.15f, 3.31f);

        [Header("Swing limits")]
        [Range(5f, 120f)] public float YawLimit = 60f;
        [Range(1f, 60f)] public float PitchLimit = 20f;
        [Range(1f, 60f)] public float RollLimit = 12f;

        [Header("Stability")]
        [Tooltip("Rotational damping across the hitch (16000 keeps a heavy trailer from snaking the car into a spin at 25 m/s). Removes trailer sway; too high makes the trailer feel welded on.")]
        [Min(0f)] public float AngularDamping = 16000f;
        [Tooltip("Distance (m) at which PhysX snaps the joint back together; guards against stretch under heavy impacts.")]
        [Min(0.001f)] public float ProjectionDistance = 0.02f;
        [Tooltip("Force (N) that tears the hitch apart. 0 = unbreakable.")]
        [Min(0f)] public float BreakForce = 0f;

        public bool Validate(out string problem)
        {
            if (PitchLimit <= 0f || RollLimit <= 0f || YawLimit <= 0f) { problem = "limits must be > 0"; return false; }
            if ((AnchorOnTow - AnchorOnTrailer).sqrMagnitude < 1e-6f) { problem = "anchors coincide"; return false; }
            problem = null;
            return true;
        }
    }
}
