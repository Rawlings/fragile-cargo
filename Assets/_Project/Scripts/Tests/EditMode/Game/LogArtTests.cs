using FragileCargo.Game.Art;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Game.Tests
{
    /// <summary>The runtime log prop (PropArt.Log) must face outward (triangle winding agrees with the vertex normals) and carry lit materials: an inside-out log renders black.</summary>
    public class LogArtTests
    {
        [TestCase(0.84f), TestCase(0.36f)]
        public void LogMeshWindingMatchesItsNormals(float diameter)
        {
            var go = new GameObject("Log"); new GameObject("Graphics").transform.SetParent(go.transform, false);
            var art = go.AddComponent<PropArt>(); art.Configure(PropArt.PropKind.Log, new Vector3(diameter, diameter, 6.4f));
            typeof(PropArt).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(art, null);
            MeshFilter mf = go.GetComponentInChildren<MeshFilter>(); MeshRenderer mr = go.GetComponentInChildren<MeshRenderer>();
            Mesh m = mf.sharedMesh; Vector3[] v = m.vertices, n = m.normals; int agree = 0, disagree = 0;
            for (int sub = 0; sub < m.subMeshCount; sub++)
            {
                int[] t = m.GetTriangles(sub);
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    Vector3 vn = n[t[i]] + n[t[i + 1]] + n[t[i + 2]];
                    if (Vector3.Dot(face, vn) >= 0f) agree++; else disagree++;
                }
            }
            string mats = ""; foreach (Material mat in mr.sharedMaterials) { var tx = mat.GetTexture("_BaseMap") as Texture2D; if (tx == null) continue; Color[] px = tx.GetPixels(); Color sum = Color.black; foreach (Color c in px) sum += c; mats += "AVG(" + mat.name + " " + tx.width + "x" + tx.height + ")=" + (sum / px.Length) + " smooth=" + mat.GetFloat("_Smoothness") + " metal=" + mat.GetFloat("_Metallic") + " | "; } foreach (Material mat in mr.sharedMaterials) mats += (mat != null ? mat.name + "/" + (mat.shader != null ? mat.shader.name : "noshader") + "/" + (mat.HasProperty("_BaseMap") ? (mat.GetTexture("_BaseMap") != null).ToString() : "nomap") + "/" + mat.GetColor("_BaseColor") : "NULL") + " | ";
            System.IO.File.AppendAllText("Logs/logart.txt", string.Format("d={0}: tris agree={1} disagree={2} subMeshes={3} mats={4}\n", diameter, agree, disagree, m.subMeshCount, mats));
            if (diameter > 0.5f)
            {
                var lightGo = new GameObject("L"); var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2f; lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                var camGo = new GameObject("C"); var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.7f, 0.9f);
                go.transform.position = new Vector3(0f, 0f, 0f); camGo.transform.position = new Vector3(3.2f, 1.6f, 3.2f); camGo.transform.LookAt(Vector3.zero);
                var rt = new RenderTexture(768, 512, 24); cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(768, 512, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 768, 512), 0, 0); tex.Apply(); RenderTexture.active = null;
                System.IO.File.WriteAllBytes("Logs/logart.png", tex.EncodeToPNG());
                Object.DestroyImmediate(lightGo); Object.DestroyImmediate(camGo); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            Object.DestroyImmediate(go);
            Assert.Greater(agree, disagree * 15, "log faces point inward (renders black)");
        }
    }
}
