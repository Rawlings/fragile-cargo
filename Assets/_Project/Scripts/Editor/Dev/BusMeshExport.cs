using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FragileCargo.Game.Art;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Exports the runtime-built minibus art (<see cref="CarBodyArt"/>, art-local metres, before BusScale) to Logs/blender/bus_src.obj + .mtl so Blender can enhance the
    /// real shape. One OBJ object per mesh (= per material). Run: -executeMethod FragileCargo.EditorTools.BusMeshExport.Run  (see Tools/blender/export_bus.sh).
    /// </summary>
    public static class BusMeshExport
    {
        private static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

        public static void Run()
        {
            var go = new GameObject("BusExport");
            var art = go.AddComponent<CarBodyArt>();
            art.Build();
            Transform root = go.transform.Find("CarArt");
            string dir = "Logs/blender"; Directory.CreateDirectory(dir);
            var obj = new StringBuilder("mtllib bus_src.mtl\n");
            var mtl = new StringBuilder();
            var seen = new HashSet<string>();
            int baseIdx = 1, meshes = 0, tris = 0;
            Matrix4x4 toRoot = root.worldToLocalMatrix;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null || !mr.enabled) continue;
                Mesh m = mf.sharedMesh;
                Matrix4x4 xf = toRoot * mf.transform.localToWorldMatrix;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    Material mat = s < mr.sharedMaterials.Length ? mr.sharedMaterials[s] : null;
                    string mn = "m" + (mat != null ? mat.GetInstanceID().ToString().Replace('-', 'n') : "none");
                    if (seen.Add(mn))
                    {
                        Color c = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat != null && mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.gray;
                        float sm = mat != null && mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.3f;
                        float me = mat != null && mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                        mtl.Append("newmtl ").Append(mn).Append("\nKd ").Append(F(c.r)).Append(' ').Append(F(c.g)).Append(' ').Append(F(c.b)).Append("\nNs ").Append(F((1f - sm) * 500f))
                           .Append("\nPm ").Append(F(me)).Append("\n# name ").Append(mat != null ? mat.name : "none").Append('\n');
                    }
                }
                Vector3[] v = m.vertices, n = m.normals; Vector2[] uv = m.uv;
                obj.Append("o ").Append(mf.name.Replace(' ', '_')).Append('\n');
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = xf.MultiplyPoint3x4(v[i]);
                    obj.Append("v ").Append(F(-p.x)).Append(' ').Append(F(p.y)).Append(' ').Append(F(p.z)).Append('\n');
                }
                for (int i = 0; i < uv.Length; i++) obj.Append("vt ").Append(F(uv[i].x)).Append(' ').Append(F(uv[i].y)).Append('\n');
                for (int i = 0; i < n.Length; i++)
                {
                    Vector3 q = xf.MultiplyVector(n[i]).normalized;
                    obj.Append("vn ").Append(F(-q.x)).Append(' ').Append(F(q.y)).Append(' ').Append(F(q.z)).Append('\n');
                }
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    Material mat = s < mr.sharedMaterials.Length ? mr.sharedMaterials[s] : null;
                    obj.Append("usemtl m").Append(mat != null ? mat.GetInstanceID().ToString().Replace('-', 'n') : "none").Append('\n');
                    int[] t = m.GetTriangles(s);
                    for (int i = 0; i + 2 < t.Length; i += 3)   // x mirrored -> reverse winding
                    {
                        int a = t[i] + baseIdx, b = t[i + 2] + baseIdx, c = t[i + 1] + baseIdx;
                        obj.Append("f ").Append(a).Append('/').Append(a).Append('/').Append(a).Append(' ').Append(b).Append('/').Append(b).Append('/').Append(b).Append(' ').Append(c).Append('/').Append(c).Append('/').Append(c).Append('\n');
                        tris++;
                    }
                }
                baseIdx += v.Length; meshes++;
            }
            File.WriteAllText(dir + "/bus_src.obj", obj.ToString());
            File.WriteAllText(dir + "/bus_src.mtl", mtl.ToString());
            Debug.Log("BusMeshExport: " + meshes + " meshes, " + tris + " tris -> " + dir + "/bus_src.obj");
            Object.DestroyImmediate(go);
        }
    }
}
