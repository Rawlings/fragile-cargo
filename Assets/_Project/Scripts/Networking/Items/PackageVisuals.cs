using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Hooks that let <see cref="NetworkedPackage"/> dress itself with the Game module's package art (Networking cannot reference Game). The boxes on the
    /// trailer deck are real physics objects now, so this class no longer draws anything itself.
    /// </summary>
    public static class PackageVisuals
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            BuildBox = default;
            DestroyMeshes = default;
        }

        /// <summary>Builds one package model under the given transform (the camp index picks the label colour). Registered by the Game module's art; null draws nothing.</summary>
        public static System.Action<Transform, int> BuildBox;

        /// <summary>Frees the generated meshes under a package that is being removed (registered with <see cref="BuildBox"/>).</summary>
        public static System.Action<Transform> DestroyMeshes;
    }
}
