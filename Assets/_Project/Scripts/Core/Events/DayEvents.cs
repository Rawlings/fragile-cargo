namespace FragileCargo.Core.Events
{
    /// <summary>Light-of-day channels, raised by the Game layer's DayCycle as route progress moves the sun.</summary>
    public static class DayEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Night.Clear();
        }

        /// <summary>0 = daylight .. 1 = deep dusk. Raised when it changes by a visible step (camp fireflies and glow listen).</summary>
        public static readonly EventChannel<float> Night = new EventChannel<float>();
    }
}
