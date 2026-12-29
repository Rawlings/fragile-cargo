namespace FragileCargo.Core.Events
{
    /// <summary>The local player's crate integrity after a change. Plain data so UI can react without knowing about crates or networking.</summary>
    public readonly struct CargoIntegrity
    {
        public readonly float Integrity;
        public readonly float Max;
        /// <summary>Integrity lost by this change (0 for the initial announcement).</summary>
        public readonly float Damage;
        /// <summary>What the cargo is worth now (money) and what it was worth undamaged.</summary>
        public readonly int Value;
        public readonly int BaseValue;
        /// <summary>Money lost by this change (0 for the initial announcement).</summary>
        public readonly int ValueLost;
        /// <summary>Signed money change of this announcement (+100 when a package is stowed, -4 after a crash, 0 initially).</summary>
        public readonly int Change;

        public CargoIntegrity(float integrity, float max, float damage, int value = 0, int baseValue = 0, int valueLost = 0, int change = 0)
        {
            Change = change;
            ValueLost = valueLost;
            Integrity = integrity;
            Max = max;
            Damage = damage;
            Value = value;
            BaseValue = baseValue;
        }
    }

    /// <summary>Game-wide channels the UI listens to. Raised by the composition root (Game); listened to by UI.</summary>
    public static class CargoEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LocalCrateIntegrity.Clear();
            CargoStrain.Clear();
        }

        public static readonly EventChannel<CargoIntegrity> LocalCrateIntegrity = new EventChannel<CargoIntegrity>();

        /// <summary>Pre-warning: how close the local crate is to taking a hit, 0 (calm) .. 1 (about to be hit). Raised only when the quantised level changes.</summary>
        public static readonly EventChannel<float> CargoStrain = new EventChannel<float>();
    }
}
