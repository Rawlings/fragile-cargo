using UnityEngine;

namespace FragileCargo.Game
{
    public sealed partial class ScreenshotRecorder
    {
        /// <summary>Dev harnesses (-buildctl): take one named still of the live game now (needs -shots DIR).</summary>
        internal static void Shot(string name)
        {
            ScreenshotRecorder r = FindFirstObjectByType<ScreenshotRecorder>();
            if (r != null && r.enabled && r._target != null) r.Capture(name);
        }
    }
}
