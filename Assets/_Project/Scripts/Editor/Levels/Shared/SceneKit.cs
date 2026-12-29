using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Scene-building helpers the level builders need from the scene builders. They live below both (in the Levels assembly) so the
    /// scene builders can call the levels without the levels calling back up. <c>SandboxSceneBuilder.Mat/SetRef</c> delegate here.
    /// </summary>
    internal static class SceneKit
    {
        private const string MaterialDir = "Assets/_Project/Art/Materials";

        internal static Material Mat(string name, Color color)
        {
            string path = MaterialDir + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        internal static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Harness entry points in Levels (Desert shoot/ranges) rebuild the desert scene first. The scene builder sits above this assembly, so it is reached by name.</summary>
        internal static void RunDesertScene()
        {
            Type t = Type.GetType("FragileCargo.EditorTools.GameSceneBuilder, FragileCargo.EditorTools", true);
            t.GetMethod("RunDesert", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        }
    }
}
