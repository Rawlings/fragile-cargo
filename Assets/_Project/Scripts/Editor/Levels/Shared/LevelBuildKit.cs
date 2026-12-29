using System.IO;
using System.Reflection;
using FishNet.Object;
using FragileCargo.Core.Build;
using FragileCargo.Networking;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Build workstream: creates the build tuning asset, the wood materials, the networked piece prefab and puts a <see cref="BuildAgent"/> on the
    /// on-foot player prefab. Call <c>LevelBuildKit.Build(root)</c> once, after <c>LevelPlayer.Build</c> (GameSceneBuilder.Run).
    /// Everything else is code-built at runtime: no scene objects. Registers the piece in DefaultPrefabObjects so clients can spawn it.
    /// </summary>
    public static class LevelBuildKit
    {
        private const string ConfigPath = "Assets/_Project/ScriptableObjects/Build/BuildConfig.asset";
        private const string PiecePrefabPath = "Assets/_Project/Prefabs/Cargo/NetworkedBuildPiece.prefab";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Vehicles/NetworkedPlayer.prefab";
        private const string ResourcesDir = "Assets/_Project/Resources/Build";
        private const string WoodDir = "Assets/_Project/Art/Bridges";

        public static void Build(Transform root)
        {
            BuildConfig config = EnsureConfig();
            EnsureMaterials();
            NetworkObject piece = EnsurePiecePrefab(config);
            AttachToPlayer(config, piece);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Utility/Refresh Default Prefabs");
            AssetDatabase.SaveAssets();
            var dpo = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            bool registered = false;
            for (int i = 0; dpo != null && i < dpo.GetObjectCount(); i++) registered |= dpo.GetObject(true, i) == piece;
            if (!registered) Debug.LogError("[LevelBuildKit] the build piece prefab is not registered in DefaultPrefabObjects; clients could not spawn it.");
            Debug.Log("[LevelBuildKit] build pieces ready (" + config.Pieces.Length + " kinds)");
        }

        private static BuildConfig EnsureConfig()
        {
            EnsureDir(Path.GetDirectoryName(ConfigPath));
            var config = AssetDatabase.LoadAssetAtPath<BuildConfig>(ConfigPath);
            if (config == null)
            {
                config = BuildConfig.CreateDefault();
                config.PlaceReach = 18f;
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            else if (config.Pieces == null || config.Pieces.Length != BuildConfig.Defaults().Length || config.Version != BuildConfig.DataVersion)
            {
                config.Pieces = BuildConfig.Defaults(); // a new piece kind was added or the tuning changed: refresh the table
                config.Gorge = BuildConfig.GorgeDefault();
                config.MaxFootprintRelief = 1.2f;
                config.Version = BuildConfig.DataVersion;
                EditorUtility.SetDirty(config);
            }

            return config;
        }

        private static void EnsureMaterials()
        {
            EnsureDir(ResourcesDir);
            Texture2D diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(WoodDir + "/BridgeWood_Diffuse.jpg");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(WoodDir + "/BridgeWood_Normal.jpg");
            if (diffuse == null) { Debug.LogWarning("[LevelBuildKit] bridge wood texture missing: pieces fall back to procedural wood"); return; }
            Wood("Build_Planks", diffuse, normal, new Color(1.5f, 1.2f, 0.9f), new Vector2(0.8f, 0.8f));
            Wood("Build_Logs", diffuse, normal, new Color(1.0f, 0.78f, 0.58f), new Vector2(0.9f, 0.9f));
        }

        private static void Wood(string name, Texture2D diffuse, Texture2D normal, Color tint, Vector2 tiling)
        {
            string path = ResourcesDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = m == null;
            if (isNew) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", diffuse);
            m.SetTextureScale("_BaseMap", tiling);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", tiling);
                m.EnableKeyword("_NORMALMAP");
            }

            m.SetFloat("_Smoothness", 0.12f);
            if (isNew) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
        }

        private static NetworkObject EnsurePiecePrefab(BuildConfig config)
        {
            EnsureDir(Path.GetDirectoryName(PiecePrefabPath));
            var go = new GameObject("NetworkedBuildPiece");
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            var piece = go.AddComponent<NetworkedBuildPiece>();
            go.AddComponent<NetworkObject>();
            var so = new SerializedObject(piece);
            so.FindProperty("_config").objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PiecePrefabPath);
            Object.DestroyImmediate(go);
            return prefab.GetComponent<NetworkObject>();
        }

        private static void AttachToPlayer(BuildConfig config, NetworkObject piece)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                Debug.LogWarning("[LevelBuildKit] no player prefab yet: run LevelPlayer.Build first");
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var agent = contents.GetComponent<BuildAgent>();
                if (agent == null) agent = contents.AddComponent<BuildAgent>();
                var so = new SerializedObject(agent);
                so.FindProperty("_config").objectReferenceValue = config;
                so.FindProperty("_piecePrefab").objectReferenceValue = piece;
                so.ApplyModifiedPropertiesWithoutUndo();
                var nob = contents.GetComponent<NetworkObject>();
                MethodInfo validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
                if (nob != null && validate != null) validate.Invoke(nob, null); // re-collects the NetworkBehaviours
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void EnsureDir(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
            EnsureDir(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
        }
    }
}
