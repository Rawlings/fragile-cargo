using System.IO;
using System.Reflection;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Renders the four dressed rider looks side by side, front and back (the view other players get), to <c>Logs/clip_preview/lineup_*.png</c>.
    /// Run: Unity -batchmode -quit -projectPath . -executeMethod FragileCargo.EditorTools.RiderLineupPreview.Run (graphics on).</summary>
    public static class RiderLineupPreview
    {
        public static void Run()
        {
            string outDir = Path.GetFullPath("Logs/clip_preview");
            Directory.CreateDirectory(outDir);
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            AnimationClip idle = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(RiderClipImport.Dir + "Rider_StandIdle.fbx")) if (o is AnimationClip c && !c.name.StartsWith("__preview")) idle = c;
            for (int i = 0; i < QuaterniusCharacters.LookCount; i++)
            {
                var root = new GameObject("P" + i).transform;
                root.position = new Vector3((i - 1.5f) * 1.05f, 0f, 0f);
                GameObject character = QuaterniusCharacters.Spawn(i, root, 1.78f);
                if (character == null) { Debug.LogError("[Lineup] character not available"); EditorApplication.Exit(2); return; }
                var dress = character.GetComponent<RealisticRider>();
                typeof(RealisticRider).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(dress, null);
                if (idle != null) idle.SampleAnimation(character, 0f);
            }
            var lightGo = new GameObject("Light"); var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.3f; lightGo.transform.rotation = Quaternion.Euler(40, -30, 0);
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 1.15f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.30f, 0.38f, 0.22f);
            var rt = new RenderTexture(1200, 620, 24); cam.targetTexture = rt;
            var tex = new Texture2D(1200, 620, TextureFormat.RGB24, false);
            foreach ((string name, float yaw) in new[] { ("front", 0f), ("back", 180f), ("threequarter", 145f), ("feet", 30f) })
            {
                cam.transform.rotation = Quaternion.Euler(8, yaw, 0);
                cam.orthographicSize = name == "feet" ? 0.35f : 1.15f;
                cam.transform.position = new Vector3(0, name == "feet" ? 0.15f : 0.95f, 0) - cam.transform.forward * 8f;
                light.transform.rotation = Quaternion.Euler(35, yaw - 25, 0);
                cam.Render(); cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1200, 620), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(outDir, "lineup_" + name + ".png"), tex.EncodeToPNG());
            }
        }
    }
}
