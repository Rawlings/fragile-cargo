using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Visual-only placement of our own Blender-built props (<see cref="OwnAssets"/>; old SM_Gen_* names resolve to Own_*).
    /// Every call is a no-op returning null when a model is missing, so a fresh clone still builds the greybox scene.
    /// Colliders are always stripped: these are looks, never physics, so the simulation and its tests are unchanged.
    /// </summary>
    internal static class VendorProps
    {
        internal static bool Available => OwnAssets.Any;

        /// <summary>An unpacked, collider-free copy at the origin with role materials applied, or null if we have no model of that name (old SM_Gen_* names map to Own_*).</summary>
        internal static GameObject Spawn(string name)
        {
            GameObject prefab = OwnAssets.Load(name);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Collider collider in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            OwnAssets.ApplyRoleMaterials(go);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            return go;
        }

        internal static bool Exists(string name) => OwnAssets.PathFor(name) != null;

        internal static Bounds RendererBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        /// <summary>Scales a freshly spawned prop uniformly to fit inside <paramref name="size"/> and centres it on the parent's origin.</summary>
        internal static GameObject SpawnFitted(string name, Transform parent, Vector3 size)
        {
            GameObject go = Spawn(name);
            if (go == null) return null;
            Bounds b = RendererBounds(go);
            float scale = Mathf.Min(size.x / Mathf.Max(b.size.x, 1e-4f), size.y / Mathf.Max(b.size.y, 1e-4f), size.z / Mathf.Max(b.size.z, 1e-4f));
            go.transform.localScale = Vector3.one * scale;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = -b.center * scale;
            return go;
        }

        /// <summary>Scales a prop uniformly to this height and stands it with its feet (lowest point) at the parent's origin, centred in X/Z.</summary>
        internal static GameObject SpawnStanding(string name, Transform parent, float height)
        {
            GameObject go = Spawn(name);
            if (go == null) return null;
            Bounds b = RendererBounds(go);
            float scale = height / Mathf.Max(b.size.y, 1e-4f);
            go.transform.localScale = Vector3.one * scale;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(-b.center.x * scale, -b.min.y * scale, -b.center.z * scale);
            return go;
        }

        /// <summary>Stretches a prop (turned so its long side runs along Z) to exactly <paramref name="size"/> centred at <paramref name="centre"/>.</summary>
        internal static GameObject SpawnStretched(string name, Transform parent, Vector3 centre, Vector3 size)
        {
            GameObject go = Spawn(name);
            if (go == null) return null;
            var pivot = new GameObject(name + " (stretched)").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = Vector3.zero;
            go.transform.SetParent(pivot, false);
            Bounds probe = RendererBounds(go);
            if (probe.size.x > probe.size.z) go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Bounds b = RendererBounds(go);
            var scale = new Vector3(size.x / Mathf.Max(b.size.x, 1e-4f), size.y / Mathf.Max(b.size.y, 1e-4f), size.z / Mathf.Max(b.size.z, 1e-4f));
            pivot.localScale = scale;
            pivot.localPosition = centre - Vector3.Scale(b.center, scale);
            return pivot.gameObject;
        }

        /// <summary>Fills a deck of <paramref name="size"/> (width x thickness x length, boards running along Z) with side-by-side stretched boards.</summary>
        internal static int Deck(string name, Transform parent, Vector3 size, float boardWidth, Vector3 centre = default)
        {
            if (!Available || !Exists(name)) return 0;
            int count = Mathf.Max(1, Mathf.RoundToInt(size.x / boardWidth));
            float w = size.x / count;
            for (int i = 0; i < count; i++)
            {
                float x = centre.x - size.x * 0.5f + w * (i + 0.5f);
                SpawnStretched(name, parent, new Vector3(x, centre.y, centre.z), new Vector3(w * 0.96f, size.y, size.z));
            }

            return count;
        }

        /// <summary>Stands a prop on the ground at <paramref name="position"/> (its lowest point at that height) and turns it by <paramref name="yaw"/>.</summary>
        internal static GameObject PlaceOnGround(string name, Transform parent, Vector3 position, float yaw, float scale = 1f)
        {
            GameObject go = Spawn(name);
            if (go == null) return null;
            Bounds b = RendererBounds(go);
            go.transform.localScale = Vector3.one * scale;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position + Vector3.up * (-b.min.y * scale), Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        /// <summary>Like <see cref="PlaceOnGround"/> but sized so its footprint is <paramref name="span"/> metres across (for hills and other things measured by size).</summary>
        internal static GameObject PlaceSpanning(string name, Transform parent, Vector3 position, float yaw, float span)
        {
            GameObject probe = Spawn(name);
            if (probe == null) return null;
            Bounds b = RendererBounds(probe);
            Object.DestroyImmediate(probe);
            return PlaceOnGround(name, parent, position, yaw, span / Mathf.Max(b.size.x, b.size.z, 1e-4f));
        }

        /// <summary>Marks every renderer under <paramref name="root"/> as batching-static (the scenery never moves).</summary>
        internal static void MakeStatic(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }
    }
}
