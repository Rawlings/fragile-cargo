using FragileCargo.Networking;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Ragdoll workstream: adds <see cref="NetworkedRagdoll"/> (+ the comedy-knob asset) to the on-foot player prefab. Call <c>LevelRagdoll.Build(root)</c>
    /// AFTER <c>LevelPlayer.Build(root)</c> (that one rebuilds the prefab from scratch). The limbs themselves are built at runtime from the skinned mesh's
    /// bind pose, so there is nothing else to author.
    /// </summary>
    public static class LevelRagdoll
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Vehicles/NetworkedPlayer.prefab";
        private const string ConfigDir = "Assets/_Project/ScriptableObjects/Ragdoll";
        private const string ConfigPath = ConfigDir + "/RagdollConfig_Default.asset";

        public static RagdollConfig Build(Transform root)
        {
            if (!AssetDatabase.IsValidFolder(ConfigDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/ScriptableObjects")) AssetDatabase.CreateFolder("Assets/_Project", "ScriptableObjects");
                AssetDatabase.CreateFolder("Assets/_Project/ScriptableObjects", "Ragdoll");
            }

            var config = AssetDatabase.LoadAssetAtPath<RagdollConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<RagdollConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
                AssetDatabase.SaveAssets();
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                Debug.LogWarning("[LevelRagdoll] no player prefab at " + PrefabPath + ": run LevelPlayer.Build first.");
                return config;
            }

            using (var scope = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
            {
                var ragdoll = scope.prefabContentsRoot.GetComponent<NetworkedRagdoll>();
                if (ragdoll == null) ragdoll = scope.prefabContentsRoot.AddComponent<NetworkedRagdoll>();
                var so = new SerializedObject(ragdoll);
                so.FindProperty("_config").objectReferenceValue = config;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[LevelRagdoll] ragdoll added to the player prefab");
            return config;
        }
    }
}
