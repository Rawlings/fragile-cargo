using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Visual-only props from the Kenney Car Kit and Watercraft Kit (CC0, see <c>Assets/_RawDownloads/ledger.json</c>), copied under
    /// <c>Assets/_Project/Art/Kenney/</c>. Binary art stays out of git until git-lfs is installed, so every call is a no-op returning null when the
    /// folder is missing and a fresh clone still builds. Colliders are stripped: these are looks, never physics.
    /// </summary>
    internal static class KenneyProps
    {
        private const string Root = "Assets/_Project/Art/Kenney/";

        internal static bool Available => AssetDatabase.IsValidFolder(Root + "Watercraft") && AssetDatabase.IsValidFolder(Root + "Cars");

        /// <summary>The pack's shared material: URP Lit over its colormap atlas (every Kenney model UVs into one palette texture).</summary>
        private static Material MaterialFor(string pack)
        {
            string path = Root + pack + "/Kenney_" + pack + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + pack + "/Textures/colormap.png");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (texture == null || shader == null) return null;
            var material = new Material(shader) { name = "Kenney_" + pack };
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", pack == "Watercraft" ? new Color(0.62f, 0.58f, 0.52f) : Color.white); // white hulls read self-lit at night
            material.SetFloat("_Smoothness", 0.15f);
            material.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>
        /// Stands the model on the ground at <paramref name="position"/> (lowest point at that height), turned by <paramref name="yaw"/>, uniformly scaled so its
        /// longest horizontal extent is <paramref name="length"/> metres.
        /// </summary>
        internal static GameObject Place(string pack, string name, Transform parent, Vector3 position, float yaw, float length)
        {
            if (!Available) return null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + pack + "/" + name + ".fbx");
            Material material = MaterialFor(pack);
            if (prefab == null || material == null) return null;

            var go = (GameObject)Object.Instantiate(prefab);
            go.name = name;
            foreach (Collider collider in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                var shared = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < shared.Length; i++) shared[i] = material;
                renderer.sharedMaterials = shared;
            }

            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Bounds b = Bounds(go);
            float scale = length / Mathf.Max(Mathf.Max(b.size.x, b.size.z), 1e-4f);
            go.transform.localScale = Vector3.one * scale;
            b = Bounds(go);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position + new Vector3(-b.center.x, -b.min.y, -b.center.z), Quaternion.identity);
            // Turn about the model's own footprint centre.
            go.transform.RotateAround(position, Vector3.up, yaw);
            return go;
        }

        /// <summary>Height of the placed model after scaling (to stack a second one on top).</summary>
        internal static float Height(GameObject go) => Bounds(go).size.y;

        private static Bounds Bounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
