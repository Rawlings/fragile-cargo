using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Test pose only: lays the ruin kit on a flat ground in an empty scene and writes Logs/look/ruinkit_*.png. -executeMethod FragileCargo.EditorTools.DesertRuinKitTestPose.Run</summary>
    internal static class DesertRuinKitTestPose
    {
        public static void Run()
        {
            AssetDatabase.Refresh();
            OwnAssets.Refresh();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f; sun.transform.rotation = Quaternion.Euler(40, -30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.5f, 0.45f);
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.position = new Vector3(0, -0.5f, 0); g.transform.localScale = new Vector3(200, 1, 120);
            g.GetComponent<Renderer>().sharedMaterial = OwnAssets.RoleMaterial("Scrub");
            string[] row1 = { "Colossus", "Gate", "Obelisk", "ObeliskSmall", "Jackal" };
            float[] x1 = { -36, 0, 22, 30, 40 };
            for (int i = 0; i < row1.Length; i++) { var go = DesertRuinKit.Make(row1[i], true); if (go) go.transform.position = new Vector3(x1[i], 0, 20); }
            string[] row2 = { "Pillar", "PillarBroken", "Brazier", "Banner", "Stairs", "WallBlock", "Parapet", "Parapet1", "Parapet2" };
            float[] x2 = { -20, -15, -10, -6, 0, 8, 16, 20, 24 };
            for (int i = 0; i < row2.Length; i++) { var go = DesertRuinKit.Make(row2[i], true); if (go) go.transform.position = new Vector3(x2[i], 0, 0); }
            Shot("ruinkit_a", new Vector3(0, 22, -42), new Vector3(0, 6, 15));
            Shot("ruinkit_b", new Vector3(5, 5, -18), new Vector3(5, 1.5f, 0));
            Shot("ruinkit_c", new Vector3(-30, 8, -4), new Vector3(-36, 6, 20));
        }

        private static void Shot(string n, Vector3 pos, Vector3 look)
        {
            var cam = new GameObject("cam").AddComponent<Camera>(); cam.fieldOfView = 50; cam.transform.position = pos; cam.transform.LookAt(look);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
            var rt = new RenderTexture(1600, 800, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var t = new Texture2D(1600, 800); t.ReadPixels(new Rect(0, 0, 1600, 800), 0, 0); t.Apply(); RenderTexture.active = null;
            Directory.CreateDirectory("Logs/look"); File.WriteAllBytes("Logs/look/" + n + ".png", t.EncodeToPNG());
            Object.DestroyImmediate(cam.gameObject);
        }
    }
}
