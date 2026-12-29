namespace FragileCargo.Core.Events
{
    /// <summary>Money channels. The host owns the balance; clients mirror it from a reliable broadcast and raise these. Listened to by UI / shop.</summary>
    public static class MoneyEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Balance.Clear();
            Awarded.Clear();
        }

        /// <summary>The team's current balance after any change.</summary>
        public static readonly EventChannel<int> Balance = new EventChannel<int>();

        /// <summary>Money just awarded by a delivery (can be 0 for trashed cargo).</summary>
        public static readonly EventChannel<int> Awarded = new EventChannel<int>();
    }
}
