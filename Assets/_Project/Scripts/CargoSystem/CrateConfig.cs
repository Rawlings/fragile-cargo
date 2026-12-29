using UnityEngine;

namespace FragileCargo.CargoSystem
{
    /// <summary>Tunables for the fragile crate: physical size/mass and how impacts turn into integrity loss.</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Crate Config", fileName = "CrateConfig")]
    public sealed class CrateConfig : ScriptableObject
    {
        [Header("Body")]
        public Vector3 Size = new Vector3(1.1f, 0.9f, 1.1f);
        [Min(1f)] public float Mass = 80f;
        [Range(0f, 2f)] public float Friction = 0.9f;
        [Range(0f, 1f)] public float Bounciness = 0.05f;
        [Tooltip("Shifts the centre of mass (local). Phase 1 drives this from the cargo's contents.")]
        public Vector3 CenterOfMassOffset = Vector3.zero;

        [Header("Shifting load (centre of mass slosh)")]
        [Tooltip("Max distance (m) the load's centre of mass can shift along the crate's local X/Z. 0 = rigid load. NOTE: a shift of ~0.2 m makes the greybox crate tip off the open flatbed in the bot's hard turn; 0.04 is the greybox default until the trailer has rails.")]
        [Min(0f)] public float SloshMaxOffset = 0.04f;
        [Tooltip("Spring pulling the load back to the middle (1/s^2). Higher = stiffer, faster slosh.")]
        [Min(0.1f)] public float SloshStiffness = 18f;
        [Tooltip("Damping of the slosh (1/s). Critical damping is 2*sqrt(stiffness).")]
        [Min(0f)] public float SloshDamping = 3.5f;
        [Tooltip("How strongly crate-frame acceleration shoves the load (dimensionless; 1 = load lags like a free mass).")]
        [Min(0f)] public float SloshGain = 0.6f;

        [Header("Value (money)")]
        [Tooltip("Money the undamaged cargo pays on delivery. Value = BaseValue x (integrity fraction ^ ValueExponent); a fully trashed crate pays 0 but the run goes on.")]
        [Min(0f)] public float BaseValue = 1000f;
        [Tooltip("1 = linear in remaining integrity.")]
        [Min(0.1f)] public float ValueExponent = 1f;

        [Header("Damage")]
        [Min(1f)] public float MaxIntegrity = 100f;
        [Tooltip("Collision impulse (N*s) below which nothing happens. Resting contact and gentle bumps are free.")]
        [Min(0f)] public float ImpulseThreshold = 120f;
        [Tooltip("Integrity lost per N*s of impulse above the threshold.")]
        [Min(0f)] public float DamagePerImpulse = 0.08f;
    }
}
