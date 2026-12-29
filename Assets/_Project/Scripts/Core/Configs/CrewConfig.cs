using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// Tunables for what the non-drivers do while the bus rolls: brace the cargo and call out
    /// (ScriptableObjects/Resources/CrewConfig.asset, optional: <see cref="Active"/> falls back to these defaults). Feel is NOT human-verified.
    /// </summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Crew Config", fileName = "CrewConfig")]
    public sealed class CrewConfig : ScriptableObject
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _active = default; }

        [Tooltip("Share of collision damage the cargo takes while a seated rider braces it.")] [Range(0f, 1f)] public float BraceDamageScale = 0.5f;
        [Tooltip("Seconds one brace holds. Short on purpose: the rider has to watch the road and time it.")] [Min(0.1f)] public float BraceSeconds = 1.5f;
        [Tooltip("Seconds from one brace to the next (longer than the hold, so it cannot be kept up).")] [Min(0.1f)] public float BraceCooldown = 3.5f;
        [Tooltip("Bus speed (m/s) above which the brace and shout hints are offered.")] [Min(0f)] public float HintSpeed = 2.5f;
        [Tooltip("Seconds between two horns / shouts of one player.")] [Min(0.1f)] public float CallCooldown = 1.2f;

        private static CrewConfig _active;
        public static CrewConfig Active
        {
            get
            {
                if (_active == null) { _active = Resources.Load<CrewConfig>("CrewConfig"); if (_active == null) _active = CreateInstance<CrewConfig>(); }
                return _active;
            }
        }
    }
}
