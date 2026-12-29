using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// Tunables for the on-foot "shove the bus" verb (ScriptableObjects/Resources/PushConfig.asset, optional: <see cref="Active"/> falls back to these defaults).
    /// Feel is NOT human-verified.
    /// </summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Push Config", fileName = "PushConfig")]
    public sealed class PushConfig : ScriptableObject
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _active = default; }

        [Tooltip("Newtons one pusher adds to the bus.")] [Min(0f)] public float ForcePerPusher = 6000f;
        [Tooltip("Most newtons a crowd can add, however many push.")] [Min(0f)] public float MaxTotalForce = 18000f;
        [Tooltip("Speed (m/s) one pusher can walk the bus at.")] [Min(0f)] public float TargetSpeedOne = 0.5f;
        [Min(0f)] public float TargetSpeedTwo = 1.2f;
        [Tooltip("Three or more.")] [Min(0f)] public float TargetSpeedThree = 1.8f;
        [Tooltip("Share of tyre side grip left while the bus is shoved.")] [Range(0f, 1f)] public float LateralGripWhilePushed = 0.12f;
        [Tooltip("Upward newtons per pusher beyond the first (heaving it over kerbs and out of ditches).")] [Min(0f)] public float LiftPerExtraPusher = 2500f;
        [Tooltip("Share of soft-sand softness removed per pusher while shoving (sand patches are the crew's job).")] [Range(0f, 1f)] public float SandReliefPerPusher = 0.3f;
        [Tooltip("Most sand softness a crew can dig out; the driver still has to commit.")] [Range(0f, 1f)] public float MaxSandRelief = 0.75f;
        [Tooltip("Sand softness at or above which a crawling bus counts as bogged.")] [Range(0f, 1f)] public float BogSoftness = 0.55f;
        [Tooltip("Speed (m/s) at or below which a powered bus in sand counts as bogging.")] [Min(0f)] public float BogSpeed = 1.2f;
        [Tooltip("Seconds bogging before the crew is told to get out and push.")] [Min(0f)] public float BogHoldSeconds = 1.5f;
        [Tooltip("The crowd only shoves a bus slower than this (m/s): the bus is driver-predicted, a host-only force at speed would snap on reconcile.")] [Min(0f)] public float MaxBusSpeed = 2f;
        [Tooltip("A pusher must be within this many metres of the bus hull.")] [Min(0.1f)] public float Reach = 1.4f;
        [Tooltip("Cosine of the widest angle between walking direction and the bus (1 = straight at it).")] [Range(0f, 1f)] public float MinFacing = 0.5f;
        [Tooltip("Seconds a push intent stays alive without a refresh (a dropped packet or a quit stops the shove).")] [Min(0.05f)] public float IntentLife = 0.3f;

        private static PushConfig _active;
        public static PushConfig Active
        {
            get
            {
                if (_active == null) { _active = Resources.Load<PushConfig>("PushConfig"); if (_active == null) _active = CreateInstance<PushConfig>(); }
                return _active;
            }
        }
    }
}
