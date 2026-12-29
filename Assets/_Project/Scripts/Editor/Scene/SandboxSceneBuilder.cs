using System.IO;
using FragileCargo.Game;
using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Greybox;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Generates the Phase 0 vehicle spike: config asset, greybox materials, car prefab and a test-track scene.
    /// Idempotent (rebuilds the scene, keeps existing assets so hand-tuned configs survive).
    /// Menu: Fragile Cargo/Phase 0/Build Vehicle Spike.  Headless: -executeMethod FragileCargo.EditorTools.SandboxSceneBuilder.Run
    /// </summary>
    public static class SandboxSceneBuilder
    {
        private const string ConfigPath = "Assets/_Project/ScriptableObjects/Vehicles/VehicleConfig_Junker.asset";
        private const string PrefabPath = "Assets/_Project/Prefabs/Vehicles/GreyboxCar.prefab";
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox_Vehicle.unity";
        private const string MaterialDir = "Assets/_Project/Art/Materials";

        [MenuItem("Fragile Cargo/Phase 0/Build Vehicle Spike")]
        public static void Run()
        {
            EnsureDirectories();

            VehicleConfig config = LoadOrCreateConfig();
            GreyboxMaterials m = EnsureMaterials();
            Material body = m.Body, wheel = m.Wheel, ground = m.Ground, obstacle = m.Obstacle;

            GameObject prefab = BuildPrefab(config, body, wheel);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildLight();
            BuildTrack(ground, obstacle);

            var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            car.transform.SetPositionAndRotation(new Vector3(0f, 0.9f, -20f), Quaternion.identity);
            RaycastVehicle vehicle = car.GetComponent<RaycastVehicle>();

            var driver = new GameObject("Driver");
            var input = driver.AddComponent<PlayerVehicleInput>();
            SetRef(input, "_vehicle", vehicle);
            var hud = driver.AddComponent<VehicleHud>();
            SetRef(hud, "_vehicle", vehicle);
            SetRef(hud, "_input", input);

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraGo.AddComponent<Camera>().clearFlags = CameraClearFlags.Skybox;
            cameraGo.AddComponent<AudioListener>();
            var chase = cameraGo.AddComponent<ChaseCamera>();
            SetRef(chase, "_target", car.transform);
            cameraGo.transform.position = new Vector3(0f, 4f, -30f);
            VisualSetup.RetuneMaterials();
            VisualSetup.ApplyToScene(cameraGo.GetComponent<Camera>());

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[FragileCargo] Phase 0 vehicle spike built: " + ScenePath);
        }

        internal struct GreyboxMaterials
        {
            public Material Body, Wheel, Ground, Obstacle;
        }

        internal static void EnsureDirectories()
        {
            foreach (string dir in new[] { "Assets/_Project/ScriptableObjects/Vehicles", "Assets/_Project/Prefabs/Vehicles", MaterialDir, "Assets/_Project/Scenes" })
            {
                Directory.CreateDirectory(dir);
            }
        }

        internal static GreyboxMaterials EnsureMaterials()
        {
            return new GreyboxMaterials
            {
                Body = Mat("Greybox_Body", new Color(0.93f, 0.45f, 0.12f)),
                Wheel = Mat("Greybox_Wheel", new Color(0.08f, 0.08f, 0.09f)),
                Ground = Mat("Greybox_Ground", new Color(0.36f, 0.4f, 0.36f)),
                Obstacle = Mat("Greybox_Obstacle", new Color(0.9f, 0.8f, 0.2f)),
            };
        }

        internal static VehicleConfig LoadOrCreateConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<VehicleConfig>(ConfigPath);
            if (config != null) return config;
            config = ScriptableObject.CreateInstance<VehicleConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            return config;
        }

        internal static Material Mat(string name, Color color) => SceneKit.Mat(name, color);

        private static GameObject BuildPrefab(VehicleConfig config, Material body, Material wheel)
        {
            RaycastVehicle temp = GreyboxVehicleBuilder.Build(config, Vector3.zero, Quaternion.identity, body, wheel);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp.gameObject, PrefabPath);
            Object.DestroyImmediate(temp.gameObject);
            return prefab;
        }

        internal static void BuildLight()
        {
            var go = new GameObject("Directional Light");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        internal static void BuildTrack(Material groundMat, Material obstacleMat)
        {
            var root = new GameObject("Track").transform;
            Box(root, "Ground", new Vector3(0f, -0.5f, 0f), Vector3.zero, new Vector3(600f, 1f, 600f), groundMat);

            // Speed bumps across the road.
            for (int i = 0; i < 3; i++)
            {
                Box(root, "Bump" + i, new Vector3(0f, -0.05f, 5f + i * 8f), new Vector3(0f, 0f, 0f), new Vector3(12f, 0.3f, 0.8f), obstacleMat);
            }

            // Jump ramp (12 degrees, rises toward +Z).
            Box(root, "Ramp", new Vector3(0f, 0f, 60f), new Vector3(-12f, 0f, 0f), new Vector3(8f, 0.5f, 14f), obstacleMat);

            // Slalom pillars.
            for (int i = 0; i < 8; i++)
            {
                float x = i % 2 == 0 ? -4f : 4f;
                Box(root, "Pillar" + i, new Vector3(x, 1f, 100f + i * 14f), Vector3.zero, new Vector3(1.2f, 2f, 1.2f), obstacleMat);
            }

            // Banked corner wall to test lateral hits.
            Box(root, "Wall", new Vector3(-20f, 1f, 30f), new Vector3(0f, 20f, 0f), new Vector3(0.6f, 2f, 30f), obstacleMat);
        }

        private static void Box(Transform parent, string name, Vector3 position, Vector3 euler, Vector3 size, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.SetPositionAndRotation(position, Quaternion.Euler(euler));
            cube.transform.localScale = size;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            cube.isStatic = true;
        }

        internal static void SetRef(Object target, string field, Object value) => SceneKit.SetRef(target, field, value);
    }
}
