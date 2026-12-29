using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Idempotent one-shot project configuration that cannot live in package manifests:
    /// URP assets, input handling, player defaults. Safe to re-run.
    /// Menu: Fragile Cargo/Bootstrap Project.  Headless: -executeMethod FragileCargo.EditorTools.ProjectBootstrap.Run
    /// </summary>
    public static class ProjectBootstrap
    {
        private const string SettingsDir = "Assets/_Project/Settings";
        private const string RendererPath = SettingsDir + "/FragileCargo_URP_Renderer.asset";
        private const string PipelinePath = SettingsDir + "/FragileCargo_URP.asset";

        [MenuItem("Fragile Cargo/Bootstrap Project")]
        public static void Run()
        {
            Directory.CreateDirectory(SettingsDir);
            ConfigureUrp();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[FragileCargo] Project bootstrap complete.");
        }

        private static void ConfigureUrp()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                }

                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Fragile Cargo";
            PlayerSettings.productName = "Fragile Cargo";
            PlayerSettings.runInBackground = true; // co-op: a tabbed-out host must keep simulating
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);

            // Use only the new Input System (activeInputHandler: 0 old, 1 new, 2 both). Takes effect after an Editor restart.
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings.Length > 0)
            {
                var so = new SerializedObject(settings[0]);
                SerializedProperty prop = so.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue != 1)
                {
                    prop.intValue = 1;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }
    }
}
