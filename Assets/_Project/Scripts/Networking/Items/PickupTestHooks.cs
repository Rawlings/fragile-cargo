namespace FragileCargo.Networking
{
    /// <summary>Test switch: true when the process was started with <c>-pickuptest</c> (the host honours the dev placement RPC only then).</summary>
    public static class PickupTestHooks
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Enabled = false;
            SetKeyE = null;
            foreach (string a in System.Environment.GetCommandLineArgs()) if (a == "-pickuptest") Enabled = true;
        }

        public static bool Enabled { get; private set; }

        /// <summary>Set by the Game layer (it owns the Input System): press (true) / release (false) the real E key by queueing a keyboard state event.</summary>
        public static System.Action<bool> SetKeyE;
    }
}
