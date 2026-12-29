using UnityEditor;
using UnityEditor.SceneManagement;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// One-click "show me what has been built so far": regenerates the harbour scene from the current code and enters Play mode.
    /// In Play mode: H = host a session, then B = autopilot (watch the bot play the whole level), P = place a plank near the gap,
    /// Enter = play again after the results screen, WASD/arrows to drive yourself. See Docs/reference/PLAYTEST.md.
    /// </summary>
    public static class DemoMenu
    {
        [MenuItem("Fragile Cargo/Demo/Rebuild level and Play (then press H)", priority = 1)]
        public static void RebuildAndPlay()
        {
            GameSceneBuilder.Run();
            EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }

        [MenuItem("Fragile Cargo/Demo/Open level and Play, no rebuild (then press H)", priority = 2)]
        public static void OpenAndPlay()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Amazon.unity");
            EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }

        [MenuItem("Fragile Cargo/Demo/Desert: rebuild and Play (then press H)", priority = 3)]
        public static void RebuildDesertAndPlay()
        {
            GameSceneBuilder.RunDesert();
            EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }

        [MenuItem("Fragile Cargo/Demo/Desert: open and Play, no rebuild (then press H)", priority = 4)]
        public static void OpenDesertAndPlay()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }
    }
}
