using System.Text;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    public static class QuaterniusInspect
    {
        public static void Run()
        {
            foreach (string p in new[] { "Superhero_Male_FullBody", "Superhero_Female_FullBody", "Hair/Hair_Beard", "Hair/Hair_Buzzed", "Hair/Eyebrows_Regular" })
            {
                string path = QuaterniusImport.Root + p + ".fbx";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var sb = new StringBuilder("[QI] " + p + " ");
                if (go == null) { Debug.Log(sb + "MISSING"); continue; }
                var av = AssetDatabase.LoadAssetAtPath<Avatar>(path);
                sb.Append("avatar=" + (av != null ? av.name + " human=" + av.isHuman + " valid=" + av.isValid : "none"));
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Bounds b = r.bounds;
                    sb.Append("\n   SMR " + r.name + " tris=" + r.sharedMesh.triangles.Length / 3 + " subs=" + r.sharedMesh.subMeshCount + " bones=" + r.bones.Length + " h=" + b.size.y.ToString("F2") + " blend=" + r.sharedMesh.blendShapeCount + " rootBone=" + (r.rootBone ? r.rootBone.name : "-"));
                }
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) sb.Append("\n   MR " + r.name);
                Debug.Log(sb);
            }
            string hier = "";
            void Walk(Transform t, int d) { if (d < 4) hier += new string(' ', d * 2) + t.name + "\n"; foreach (Transform c in t) Walk(c, d + 1); }
            Walk(AssetDatabase.LoadAssetAtPath<GameObject>(QuaterniusImport.Root + "Superhero_Male_FullBody.fbx").transform, 0);
            var body = AssetDatabase.LoadAssetAtPath<GameObject>(QuaterniusImport.Root + "Superhero_Male_FullBody.fbx").GetComponentInChildren<SkinnedMeshRenderer>(true);
            var names = new System.Collections.Generic.List<string>(); foreach (var bt in body.bones) names.Add(bt.name);
            Debug.Log("[QI] bones " + string.Join(",", names) + " readable=" + body.sharedMesh.isReadable);
        }
    }
}
