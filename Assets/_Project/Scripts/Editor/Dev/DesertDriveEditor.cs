using UnityEditor;
using UnityEditor.SceneManagement;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Runs the desert drive harness (<c>-desertdrive A-B</c>, ScreenshotRecorder.DesertDrive) inside a batch-mode Editor Play Mode: the standalone desert player's level0 fails to load ("corrupted")
    /// once the extended scene passes ~55 MB, and the Editor has no such limit. Usage: Unity -batchmode -projectPath P -executeMethod FragileCargo.EditorTools.DesertDriveEditor.Play
    /// -host -autodrive -autoboard -dev -port N -desertdrive A-B -segcruise C -logFile F (the game reads those flags from the Editor's own command line); kill the Editor when the log shows the summary.
    /// </summary>
    public static class DesertDriveEditor
    {
        public static void Play()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Desert.unity");
            EditorApplication.isPlaying = true;
        }
    }
}
