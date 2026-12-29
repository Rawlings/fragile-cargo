using FishNet.Object;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Package workstream (PK): builds the physical package prefab (predicted rigidbody box with a sticky physics material, art built at runtime by
    /// <c>PackageArt</c> under <c>Graphics</c>) and registers it with FishNet. Called by <see cref="LevelGameplay.Build"/>; returns the prefab's NetworkObject.
    /// </summary>
    public static class LevelPackages
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Cargo/NetworkedPackage.prefab";
        private const string MaterialPath = "Assets/_Project/ScriptableObjects/Physics/PackageBox.asset";

        public static NetworkObject Build(Transform root)
        {
            System.IO.Directory.CreateDirectory("Assets/_Project/ScriptableObjects/Physics");
            PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MaterialPath);
            if (material == null)
            {
                material = new PhysicsMaterial("PackageBox");
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            // Grippy so a box stays put on the deck in normal driving; hard bumps still throw it.
            material.dynamicFriction = 1.3f;
            material.staticFriction = 1.6f;
            material.bounciness = 0.05f;
            material.frictionCombine = PhysicsMaterialCombine.Maximum;
            material.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(material);

            var go = new GameObject("NetworkedPackage");
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = PickupTuning.BoxMass;
            rb.linearDamping = 0.15f;
            rb.angularDamping = 1.2f;
            var box = go.AddComponent<BoxCollider>();
            box.size = PickupTuning.BoxSize;
            box.sharedMaterial = material;
            var graphics = new GameObject("Graphics").transform;
            graphics.SetParent(go.transform, false);
            go.AddComponent<NetworkedPackage>();
            var nobComponent = go.GetComponent<NetworkObject>() ?? go.AddComponent<NetworkObject>();
            var so = new SerializedObject(nobComponent);
            so.FindProperty("_enablePrediction").boolValue = true;
            so.FindProperty("_predictionType").enumValueIndex = 1; // Rigidbody
            so.FindProperty("_graphicalObject").objectReferenceValue = graphics;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Utility/Refresh Default Prefabs");
            AssetDatabase.SaveAssets();
            var dpo = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            var nob = prefab.GetComponent<NetworkObject>();
            bool registered = false;
            for (int i = 0; dpo != null && i < dpo.GetObjectCount(); i++) registered |= dpo.GetObject(true, i) == nob;
            if (!registered) Debug.LogError("[LevelPackages] the package prefab is not registered in DefaultPrefabObjects; clients could not spawn it.");
            return nob;
        }
    }
}
