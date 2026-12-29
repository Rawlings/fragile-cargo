using System;
using System.Globalization;
using System.IO;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Beauty-shot harness for the hero vehicles (clone/dev tool): builds a tiny scene with the game's light and grade, the car and trailer prefabs dressed by their
    /// Art components, a fragile crate and packages, and renders poses (file lines: name x y z lookX lookY lookZ [fov]) to PNGs.
    /// Usage: Unity -batchmode -projectPath P -executeMethod FragileCargo.EditorTools.CarBeauty.Run -carposes FILE -carout DIR
    /// </summary>
    public static class CarBeauty
    {
        private const string GlassPath = "Assets/_Project/Art/Vehicles/Resources/Car_Glass.mat";

        /// <summary>Creates the transparent window glass material that the runtime loads from Resources (keeps the shader variant in player builds).</summary>
        [MenuItem("Fragile Cargo/Art/Make Car Glass Material")]
        public static void MakeGlass()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(GlassPath) != null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(GlassPath));
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Car_Glass" };
            var c = new Color(0.12f, 0.17f, 0.20f, 0.38f);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Smoothness", 0.95f); m.SetFloat("_Metallic", 0.2f); m.SetColor("_BaseColor", c); m.color = c;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = 3000;
            AssetDatabase.CreateAsset(m, GlassPath);
            AssetDatabase.SaveAssets();
        }

        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            string poses = Arg(args, "-carposes"), outDir = Arg(args, "-carout") ?? "Logs/car";
            Directory.CreateDirectory(outDir);
            MakeGlass();
            if (Array.IndexOf(args, "-rebuild") >= 0) GameSceneBuilder.Run(); // regenerate the prefabs (the car prefab bakes layout numbers)
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SandboxSceneBuilder.BuildLight();

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            ground.GetComponent<Renderer>().sharedMaterial = SandboxSceneBuilder.Mat("Look_Ground", new Color(0.42f, 0.30f, 0.20f));

            var carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxCar.prefab");
            var trailerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/NetworkedGreyboxTrailer.prefab");
            var cratePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Cargo/NetworkedCrate.prefab");

            GameObject car = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
            car.transform.SetPositionAndRotation(new Vector3(0f, 0.65f, 0f), Quaternion.Euler(0f, Arg(args, "-caryaw") != null ? float.Parse(Arg(args, "-caryaw"), CultureInfo.InvariantCulture) : 0f, 0f));
            var carArt = car.GetComponentInChildren<CarBodyArt>();
            carArt.Build();
            GameObject trailer = (GameObject)PrefabUtility.InstantiatePrefab(trailerPrefab);
            trailer.transform.SetPositionAndRotation(new Vector3(0f, 0.75f, -6.68f), Quaternion.identity);
            trailer.GetComponentInChildren<TrailerBodyArt>().Build();
            var crate = (GameObject)PrefabUtility.InstantiatePrefab(cratePrefab);
            crate.transform.SetPositionAndRotation(new Vector3(0f, 0.75f + 0.52f, -6.68f + 0.9f), Quaternion.identity);
            Transform crateGfx = crate.transform.Find("Graphics");
            crateGfx.gameObject.AddComponent<CrateArt>().Build();
            for (int i = 0; i < 3; i++)
            {
                var box = new GameObject("Package" + i).transform;
                box.SetParent(trailer.transform.Find("Graphics"), false);
                box.localPosition = new Vector3(-0.5f + 0.5f * i, 0.27f + 0.1f, -1.05f);
                box.localRotation = Quaternion.Euler(0f, i * 9f - 9f, 0f);
                PackageArt.BuildPackage(box, i);
            }

            SeatWheels(car.transform.Find("Graphics"), GroundY(carArt), 0.45f, car.GetComponent<FragileCargo.VehiclePhysics.RaycastVehicle>() != null ? car.GetComponent<FragileCargo.VehiclePhysics.RaycastVehicle>().WheelVisualOffset : Vector3.zero);
            SeatWheels(trailer.transform.Find("Graphics"), GroundY(trailer.GetComponentInChildren<TrailerBodyArt>()), 0.3f);
            foreach (var c in new[] { car, trailer, crate }) foreach (var rb in c.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;

            var camGo = new GameObject("BeautyCam");
            var cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 600f;
            VisualSetup.ApplyToScene(cam);
            cam.clearFlags = CameraClearFlags.Skybox;
            if (poses != null && File.Exists(poses))
                foreach (string raw in File.ReadAllLines(poses))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (t.Length < 7) continue;
                    Shoot(cam, outDir, t[0], new Vector3(F(t[1]), F(t[2]), F(t[3])), new Vector3(F(t[4]), F(t[5]), F(t[6])), t.Length > 7 ? F(t[7]) : 50f);
                }

            // Cockpit shot from the exposed DriverEye.
            if (carArt.DriverEye != null)
            {
                Shoot(cam, outDir, "cockpit", carArt.DriverEye.position, carArt.DriverEye.position + car.transform.forward * 5f + Vector3.down * 0.6f, 75f);
                Shoot(cam, outDir, "cockpit_left", carArt.DriverEye.position, carArt.DriverEye.position + car.transform.forward * 2f - car.transform.right * 3f, 75f);
            }

            Debug.Log("[CARBEAUTY] done");
        }

        private static float GroundY(Component art) => new SerializedObject(art).FindProperty("_groundY").floatValue;

        // The vehicle's own step puts each wheel visual a spring length below its mount; in the still scene set them to rest on the ground.
        private static void SeatWheels(Transform graphics, float groundY, float radius, Vector3 shift = default)
        {
            for (int i = 0; i < graphics.childCount; i++)
            {
                Transform w = graphics.GetChild(i);
                if (!w.name.EndsWith("Wheel")) continue;
                Vector3 p = w.localPosition;
                p.y = groundY + radius + shift.y;
                p.x += w.name.Contains("Left") ? -shift.x : shift.x;
                w.localPosition = p;
            }
        }

        private static void Shoot(Camera cam, string dir, string name, Vector3 pos, Vector3 look, float fov)
        {
            cam.fieldOfView = fov;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log("[CARBEAUTY] shot " + name);
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static string Arg(string[] args, string key)
        {
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == key) return args[i + 1];
            return null;
        }
    }
}
