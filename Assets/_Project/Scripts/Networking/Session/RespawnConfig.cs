using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>What happens when a rig falls out of the world: where the kill plane is and what the recovery costs.</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Respawn Config", fileName = "RespawnConfig")]
    public sealed class RespawnConfig : ScriptableObject
    {
        [Tooltip("A car below this world height is recovered. The basin floor is at -3 m, so anything lower has fallen out of the level.")]
        public float KillHeight = -15f;
        [Tooltip("Crate integrity lost per recovery (a flat penalty, not an impact).")]
        [Min(0f)] public float CratePenalty = 15f;
        [Tooltip("Lift (m) above the spawn point so the rig settles instead of starting inside the ground.")]
        [Min(0f)] public float Lift = 0.5f;
        [Tooltip("Seconds after a recovery or restart during which the crate ignores impacts: the teleported rig re-seating on the ground is not the player's fault.")]
        [Min(0f)] public float ImmunitySeconds = 2f;
        [Tooltip("Crate integrity lost when a driver unsticks the rig (Backspace held): small, so it is a last resort rather than a free teleport.")]
        [Min(0f)] public float UnstickPenalty = 5f;
        [Tooltip("Crate integrity lost to an AUTOMATIC recovery (stuck, off-track, flipped): 0, because the player did not choose it and the stuck loop can fire many times.")]
        [Min(0f)] public float AutoRecoveryPenalty = 0f;
        [Tooltip("Seconds before the same car can be unstuck again.")]
        [Min(0f)] public float UnstickCooldownSeconds = 10f;
    }
}
