using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FragileCargo.Core.Build;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Build workstream proof stills without a network run: builds every piece with the real layout + art in a scratch scene (ground, a gap, light)
    /// and renders PNGs into Logs/buildstills. Headless: <c>Unity -batchmode -quit -projectPath . -executeMethod FragileCargo.EditorTools.AmazonBuildStills.Run</c>
    /// (needs the GPU, no -nographics). The collapse still runs the real debris code under scripted physics.
    /// </summary>
    public static class AmazonBuildStills
    {
        private static BuildConfig _cfg;
        private static readonly List<BuildPart> Parts = new List<BuildPart>();

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _cfg = AssetDatabase.LoadAssetAtPath<BuildConfig>("Assets/_Project/ScriptableObjects/Build/BuildConfig.asset") ?? BuildConfig.CreateDefault();
            typeof(BuildPiecesArt).GetMethod("Register", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "buildstills");
            Directory.CreateDirectory(dir);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            sun.color = new Color(1f, 0.93f, 0.8f);
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.62f);
            RenderSettings.fog = false;

            Material dirt = Tint(new Color(0.42f, 0.27f, 0.17f)), water = Tint(new Color(0.16f, 0.28f, 0.22f));
            Block("Bed", new Vector3(0f, -3.2f, 0f), new Vector3(80f, 0.5f, 80f), water);
            Block("Ground", new Vector3(0f, -0.25f, -30f), new Vector3(80f, 0.5f, 40f), dirt); // z in [-50,-10]
            Block("GroundB", new Vector3(0f, -0.25f, 30f), new Vector3(80f, 0.5f, 40f), dirt);  // z in [10, 50]

            // Row of ground pieces on the near bank; bridges across the gap z in [-10, 10] would be 20 m: use narrower gap pads.
            var visuals = new Dictionary<string, IBuildVisual>();
            Place(visuals, "plank", BuildKind.PlankBridge, 0, new Vector3(-9f, 0.04f, 0f), 7f, 0f);
            Place(visuals, "log", BuildKind.LogBridge, 0, new Vector3(9f, 0.04f, 0f), 9f, 0f);
            // gap pads: carve the gap by covering the bed ends: two slabs per bridge
            Pads(-9f, 3.5f);
            Pads(9f, 4.5f);
            float z = -22f;
            Place(visuals, "ramp", BuildKind.Ramp, 1, new Vector3(-16f, 0f, z), 5.5f, 0f);
            Place(visuals, "jump", BuildKind.BigJump, 0, new Vector3(-8f, 0f, z), 7f, 0f);
            Place(visuals, "stairs", BuildKind.Stairs, 0, new Vector3(0f, 0f, z), 4.2f, 0f);
            Place(visuals, "barrels", BuildKind.BarrelStack, 0, new Vector3(7f, 0f, z), 2.2f, 0f);
            Place(visuals, "seesaw", BuildKind.Seesaw, 0, new Vector3(14f, 0f, z), 5f, 90f);

            visuals["plank"].SetSag(0.14f);
            Shot(dir, "01_plank_bridge", new Vector3(-9f, 0.5f, 0f), new Vector3(7f, 4f, -10f));
            Shot(dir, "02_log_bridge", new Vector3(9f, 0.5f, 0f), new Vector3(7f, 4.5f, -12f));
            Shot(dir, "03_ramps", new Vector3(-12f, 1.2f, z), new Vector3(-12f, 5f, z - 12f));
            Shot(dir, "04_stairs_barrels_seesaw", new Vector3(7f, 1.2f, z), new Vector3(7f, 5f, z - 14f));
            Shot(dir, "05_overview", new Vector3(0f, 1f, -8f), new Vector3(2f, 16f, -42f));

            // Collapse: the real debris code, then a second of scripted physics.
            Transform plankRoot = GameObject.Find("plank").transform;
            visuals["plank"].Collapse(plankRoot, 20f, 7);
            Physics.simulationMode = SimulationMode.Script;
            for (int i = 0; i < 45; i++) Physics.Simulate(0.02f);
            Shot(dir, "06_plank_bridge_collapsing", new Vector3(-9f, -0.5f, 0f), new Vector3(7f, 4f, -10f));
            for (int i = 0; i < 100; i++) Physics.Simulate(0.02f);
            Shot(dir, "07_plank_bridge_collapsed", new Vector3(-9f, -1f, 0f), new Vector3(5f, 5f, -9f));
            Physics.simulationMode = SimulationMode.FixedUpdate;
            Debug.Log("[BUILDSTILLS] done: " + dir);
        }

        private static void Pads(float x, float halfGap)
        {
            Material dirt = Tint(new Color(0.42f, 0.27f, 0.17f));
            Block("Cover1", new Vector3(x, -0.25f, -halfGap - 12f), new Vector3(10f, 0.5f, 24f), dirt);
            Block("Cover2", new Vector3(x, -0.25f, halfGap + 12f), new Vector3(10f, 0.5f, 24f), dirt);
        }

        private static void Place(Dictionary<string, IBuildVisual> visuals, string name, BuildKind kind, int variant, Vector3 pos, float span, float yaw)
        {
            BuildPieceDef def = _cfg.Get(kind);
            float length = BuildConfig.IsBridge(kind) ? BuildLayout.PieceLength(def, span + 2f * def.Bearing) : def.MaxSpan;
            BuildLayout.Generate(def, length, variant, Parts);
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            foreach (BuildPart p in Parts)
            {
                if (!p.Collide || p.Group != 0) continue;
                var c = new GameObject("c");
                c.transform.SetParent(root.transform, false);
                c.transform.SetLocalPositionAndRotation(p.Center, p.Rotation);
                c.AddComponent<BoxCollider>().size = p.Size;
            }

            visuals[name] = BuildVisuals.Create(kind, Parts, length, root.transform);
        }

        private static void Block(string name, Vector3 centre, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.position = centre;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        private static Material Tint(Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.05f);
            return m;
        }

        private static void Shot(string dir, string name, Vector3 target, Vector3 camPos)
        {
            var go = new GameObject("Cam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.76f, 0.86f);
            cam.nearClipPlane = 0.1f;
            go.transform.position = camPos;
            go.transform.LookAt(target);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }
    }
}
