using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Owner: never show Unity's on-screen Development Console (red errors, Open Log File / Clear / Close). It is forced hidden at start and every few frames, with no hotkey to bring it back.</summary>
    public sealed class DevConsoleToggle : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            Debug.developerConsoleVisible = false;
            if (Object.FindFirstObjectByType<DevConsoleToggle>() != null) return;
            var go = new GameObject("DevConsoleToggle");
            DontDestroyOnLoad(go);
            go.AddComponent<DevConsoleToggle>();
        }

        private void Update()
        {
            if (Debug.developerConsoleVisible) Debug.developerConsoleVisible = false;
        }
    }
}
