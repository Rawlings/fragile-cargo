using UnityEngine;

namespace FragileCargo.Core.Mounts
{
    /// <summary>
    /// Tunables for the car mounts (ScriptableObjects/Resources/Mounts/MountConfig.asset). <see cref="Active"/> loads it once and falls back to these defaults when the asset
    /// is missing (tests, headless tools). Data-driven: the effect of each mount lives here, never in the mount code.
    /// </summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Mount Config", fileName = "MountConfig")]
    public sealed class MountConfig : ScriptableObject
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _active = default;
        }

        private static MountConfig _active;

        public static MountConfig Active
        {
            get
            {
                if (_active != null) return _active;
                _active = Resources.Load<MountConfig>("Mounts/MountConfig");
                if (_active == null) { _active = CreateInstance<MountConfig>(); _active.hideFlags = HideFlags.HideAndDontSave; }
                return _active;
            }
        }

        [Header("Roof box")]
        [Tooltip("Extra vehicle-inventory slots the roof box adds (the inventory panel shows 20 locked slots, keep this at or below that).")]
        [Range(0, 20)] public int RoofBoxSlots = 20;

        [Header("Headlights (stock bus lamps vs lamp bar)")]
        public float StockRange = 20f;
        [Range(10f, 120f)] public float StockAngle = 58f;
        public float StockIntensity = 30f;
        public float BarRange = 70f;
        [Range(10f, 160f)] public float BarAngle = 105f;
        public float BarIntensity = 260f;

        [Header("Tyre chains (mud only; 0 = no help, 1 = road grip / no extra drag)")]
        [Range(0f, 1f)] public float ChainsMudGrip = 0.85f;
        [Range(0f, 1f)] public float ChainsMudDrag = 0.35f;

        [Header("Mud flaps + skid plate")]
        [Range(0f, 1f)] public float MudKitMudDrag = 0.5f;

        [Tooltip("Winch, bull bar, snorkel and beacon tunables (a plain serializable class so the pure rules in MountMath test without the engine).")]
        public MountTuning Tuning = new MountTuning();

        [Header("Pickups")]
        [Tooltip("Press-E reach (m) to a mount pickup, and how close the bus has to be (m) to fit it.")]
        public float PickupReach = 3.2f;
        public float BusRange = 45f;
    }
}
