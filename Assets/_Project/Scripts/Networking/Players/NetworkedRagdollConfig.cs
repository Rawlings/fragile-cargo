using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Comedy knobs for the slapstick ragdoll. One asset (ScriptableObjects/Ragdoll/RagdollConfig_Default.asset); all values are metres, seconds, m/s.</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Ragdoll Config", fileName = "RagdollConfig")]
    public sealed class RagdollConfig : ScriptableObject
    {
        [Header("Triggers")]
        [Tooltip("A heavy body hitting the player faster than this (relative, m/s) knocks them over.")]
        public float HitSpeed = 5f;
        [Tooltip("Ignore bodies lighter than this (crates, props): only cars and trailers count.")]
        public float HitMinMass = 150f;
        [Tooltip("Falling further than this (m) before landing flops the player.")]
        public float FallHeight = 3f;
        [Tooltip("Platform (trailer/barge) acceleration above this (m/s^2) while standing on it throws the rider.")]
        public float JerkAccel = 18f; // above hard braking (~9 m/s2) and kerb bumps: only a real crash throws you
        [Tooltip("Forward hop of the deliberate flop key (m/s).")]
        public float FlopHop = 3.5f;
        public float FlopUp = 3f;

        [Header("Timing")]
        public float StunTime = 2f;
        public float MaxStunTime = 6f;
        [Tooltip("Pelvis speed under which the player may get up (after StunTime).")]
        public float SettleSpeed = 1f;
        public float Cooldown = 1.5f;
        public float GetUpBlend = 0.45f;

        [Header("Comedy")]
        [Tooltip("Scales every incoming impulse.")]
        public float ImpulseMultiplier = 1f;
        public float MaxImpulse = 18f;
        public float HitUpBias = 3f;
        public float Spin = 6f;
        public float TotalMass = 55f;
        public float LimbDrag = 0.15f;
        public float LimbAngularDrag = 0.6f;
        public float Friction = 0.8f;
        public float Bounciness = 0.2f;
        [Tooltip("Camera shake strength (0..1) per 10 m/s of impulse.")]
        public float BoingPer10 = 0.5f;

        [Header("Network")]
        [Tooltip("A remote ragdoll further than this from the owner's reported pelvis is pulled toward it; far beyond twice this it is teleported.")]
        public float RemoteSnapDistance = 2.5f;
    }
}
