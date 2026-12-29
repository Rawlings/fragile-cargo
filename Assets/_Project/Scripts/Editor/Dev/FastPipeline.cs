using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Batch entry points for Tools/buildcache.py / Tools/go.py: scene build and player build in ONE Unity start-up (saves ~10 s),
    /// and a scripts-only player rebuild when only code changed (the data is already in the previous player).
    /// -executeMethod FragileCargo.EditorTools.FastPipeline.{Scene|Player|SceneAndPlayer}   [-scriptsonly]
    /// </summary>
    public static class FastPipeline
    {
        public static void Scene() { GameSceneBuilder.Run(); }

        public static void SceneAndPlayer()
        {
            GameSceneBuilder.Run();
            AssetDatabase.Refresh();
            GameSceneBuilder.BuildPlayer();
        }

        public static void Player()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-scriptsonly") < 0) { GameSceneBuilder.BuildPlayer(); return; }
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/_Project/Scenes/Game_Amazon.unity" },
                locationPathName = "Builds/GameAmazon/FragileCargoNet.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development | BuildOptions.BuildScriptsOnly,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[FragileCargo] Player build: " + report.summary.result + " (" + report.summary.totalErrors + " errors, scripts only)");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
