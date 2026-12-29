using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Release (non-Development) macOS player for playtesters: no dev console, debug RPCs and dev warps reject (see Networking.DebugGate). Test harness builds stay Development.</summary>
    public static class ReleaseBuild
    {
        public const string OutputPath = "Builds/Release/FragileCargoNet.app";

        public static BuildPlayerOptions Options() => new BuildPlayerOptions
        {
            scenes = new[] { "Assets/_Project/Scenes/Game_Amazon.unity" },
            locationPathName = OutputPath,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        };

        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            BuildReport report = BuildPipeline.BuildPlayer(Options());
            Debug.Log("[FragileCargo] Release build: " + report.summary.result + " -> " + OutputPath);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
