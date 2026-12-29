using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Windows 64-bit player build. UNVERIFIED: the development machine has no Windows build support module installed, so this only has to compile here.
    /// Run: <c>-batchmode -executeMethod FragileCargo.EditorTools.WindowsBuild.Run</c> (or <c>python3 Tools/make_playtest.py --windows</c>).
    /// </summary>
    public static class WindowsBuild
    {
        public const string OutputPath = "Builds/GameAmazonWin/FragileCargoNet.exe";
        private const string ScenePath = "Assets/_Project/Scenes/Game_Amazon.unity";

        public static BuildPlayerOptions Options() => new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = OutputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development,
        };

        public static void Run()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                Debug.LogError("[FragileCargo] Windows build support module is not installed (Unity Hub > Add modules > Windows Build Support (Mono)). UNVERIFIED path.");
                EditorApplication.Exit(2);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            BuildReport report = BuildPipeline.BuildPlayer(Options());
            Debug.Log("[FragileCargo] Windows build: " + report.summary.result + " -> " + OutputPath);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
