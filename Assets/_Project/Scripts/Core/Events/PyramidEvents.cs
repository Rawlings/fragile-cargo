namespace FragileCargo.Core.Events
{
    /// <summary>Pyramid crash-drop announcements (raised on every machine from the host's landing decision).</summary>
    public static class PyramidEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => LocalLanding.Clear();

        /// <summary>The local player's rig just landed a drop: payload is the strength 0..1 (camera shake).</summary>
        public static readonly EventChannel<float> LocalLanding = new EventChannel<float>();
    }
}
