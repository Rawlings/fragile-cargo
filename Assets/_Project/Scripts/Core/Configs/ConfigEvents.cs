using System;
using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// Raised (dev-only live tuning) after a config ScriptableObject was re-imported while the game runs.
    /// Consumers that copy config values into physics objects (rigidbody mass, joints...) re-apply them here;
    /// consumers that read the asset each use need nothing. Host owns truth: on loopback clients see the same asset.
    /// </summary>
    public static class ConfigEvents
    {
        public static event Action Changed;
        public static void RaiseChanged() => Changed?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Changed = null;
    }
}
