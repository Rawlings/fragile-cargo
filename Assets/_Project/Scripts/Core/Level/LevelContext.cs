using UnityEngine;
using UnityEngine.SceneManagement;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Which level is loaded. Several runtime systems (recovery, checkpoints, minimap, river rules, HUD pointer) read Amazon-only coordinates; they ask
    /// <see cref="IsDesert"/> and stand down on the desert scene until the desert has its own data. Decided by the active scene's name, cached per scene load.
    /// </summary>
    public static class LevelContext
    {
        private static int _desert = -1; // -1 unknown, 0 no, 1 yes

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _desert = -1;
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode) => _desert = -1;

        /// <summary>True while the desert scene is the active scene.</summary>
        public static bool IsDesert
        {
            get
            {
                if (_desert < 0) _desert = ActiveSceneIsDesert() ? 1 : 0;
                return _desert == 1;
            }
        }

        /// <summary>The level the shared gameplay runs on (recovery, checkpoints, packages, maps, HUD, building). Amazon unless the desert scene is loaded.</summary>
        public static ILevel Current => IsDesert ? (ILevel)DesertLevel.Instance : AmazonLevel.Instance;

        private static bool ActiveSceneIsDesert()
        {
            try { return IsDesertScene(SceneManager.GetActiveScene().name); }
            catch (System.Exception) { return false; } // no engine (the engine-free test runner): Amazon
        }

        public static bool IsDesertScene(string sceneName) => !string.IsNullOrEmpty(sceneName) && sceneName.IndexOf("Desert", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
