using UnityEngine;

namespace FragileCargo.Core.Mounts
{
    /// <summary>Car upgrades the crew finds along the route and fits to the bus. Append only (the id is a bit index in the replicated mask).</summary>
    public enum MountId : byte
    {
        RoofBox = 0,
        LampBar = 1,
        TyreChains = 2,
        MudKit = 3,
        Winch = 4,
        BullBar = 5,
        Beacon = 6,
    }

    /// <summary>Pure helpers for the installed-mounts bitmask (one bit per <see cref="MountId"/>), replicated as a single byte.</summary>
    public static class MountMask
    {
        public const int Count = 7;
        public const byte All = 0x7F;

        public static bool Has(this byte mask, MountId id) => (mask & (1 << (int)id)) != 0;

        public static byte With(this byte mask, MountId id) => (byte)(mask | (1 << (int)id));

        public static string Name(MountId id)
        {
            switch (id)
            {
                case MountId.RoofBox: return "Roof Box";
                case MountId.LampBar: return "Lamp Bar";
                case MountId.TyreChains: return "Tyre Chains";
                case MountId.MudKit: return "Mud Flaps & Skid Plate";
                case MountId.Winch: return "Front Winch";
                case MountId.BullBar: return "Bull Bar & Snorkel";
                case MountId.Beacon: return "Roof Beacon & Spotlight";
                default: return id.ToString();
            }
        }

        /// <summary>One line telling the crew what it does (toast text).</summary>
        public static string Blurb(MountId id)
        {
            MountConfig c = MountConfig.Active;
            switch (id)
            {
                case MountId.RoofBox: return "+" + c.RoofBoxSlots + " storage slots";
                case MountId.LampBar: return "much brighter lights in the dark";
                case MountId.TyreChains: return "far better grip in mud";
                case MountId.MudKit: return "less drag in mud and bog";
                case MountId.Winch: return "hold the winch key near a tree to reel the bus in";
                case MountId.BullBar: return "shrugs off small frontal bumps, fords deeper water";
                case MountId.Beacon: return "amber hazard beacon and a swivelling spotlight";
                default: return string.Empty;
            }
        }
    }

    /// <summary>Plain tunables of the winch, bull bar, snorkel and beacon (nested in <see cref="MountConfig.Tuning"/>).</summary>
    [System.Serializable]
    public sealed class MountTuning
    {
        [Header("Winch (hold the winch key near a tree or post)")]
        [Tooltip("Pull on the bus (N) at full reel. The 4.5 t bus + trailer needs this much to climb a mud slope.")]
        public float WinchForce = 38000f;
        [Tooltip("Reel speed (m/s): the pull fades out as the bus reaches it, so it is hauled up, not catapulted into the anchor.")]
        public float WinchReelSpeed = 4f;
        [Tooltip("Longest cable (m) from the fairlead to a tree or post.")]
        public float WinchRange = 32f;
        [Tooltip("The reel stops (cable 'slack') when the bus is this close (m) to the anchor.")]
        public float WinchStopDistance = 3.6f;
        [Tooltip("Max angle (deg) between the bus nose and the anchor that a winch can pick.")]
        [Range(10f, 180f)] public float WinchCone = 70f;
        [Tooltip("The winch rider must be within this many metres of the bus.")]
        public float WinchRiderReach = 16f;
        [Tooltip("Slapstick: how hard the cable twangs the bus sideways (fraction of the pull) as it comes taut.")]
        [Range(0f, 0.6f)] public float WinchTwang = 0.18f;

        [Header("Bull bar + snorkel")]
        [Tooltip("Crate damage multiplier for a low-speed frontal impact (0.35 = takes 35 %).")]
        [Range(0f, 1f)] public float BullBarDamageFactor = 0.35f;
        [Tooltip("Frontal impacts slower than this (m/s relative) are shrugged off.")]
        public float BullBarMaxSpeed = 8f;
        [Tooltip("How frontal the contact has to be (cosine of the angle between the nose and the push-back direction).")]
        [Range(0.2f, 1f)] public float BullBarFrontalCos = 0.6f;
        [Tooltip("Seconds the damage reduction lasts after a bump (the crate feels it a moment later through the hitch).")]
        public float BullBarWindow = 0.6f;

        [Header("Wading (water depth over the wheel contacts)")]
        [Tooltip("Stock bus: deeper than this (m) the engine starts to drown.")]
        public float StockWadeDepth = 3f;
        [Tooltip("Extra depth (m) the snorkel adds.")]
        public float SnorkelWadeBonus = 1.1f;
        [Tooltip("Over how many metres past the limit the engine goes from full power to the minimum.")]
        public float WadeFade = 0.6f;
        [Range(0f, 1f)] public float WadeMinPower = 0.15f;

        [Header("Beacon + spotlight")]
        public float BeaconSpinDegPerSec = 220f;
        public float SpotRange = 85f;
        [Range(5f, 60f)] public float SpotAngle = 22f;
        public float SpotIntensity = 420f;
        [Tooltip("How far (deg) the spot swings with the steering.")]
        public float SpotPanDegrees = 38f;
    }
}
