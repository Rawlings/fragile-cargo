using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>Dresses the fragile crate: hides its greybox / vendor mesh under this <c>Graphics</c> child and builds the strapped plywood crate (visual only).</summary>
    public sealed class CrateArt : MonoBehaviour
    {
        [SerializeField] private Vector3 _size = new Vector3(1.65f, 1.35f, 1.65f);

        private void OnDestroy() => ArtShapes.DestroyGeneratedMeshes(transform);

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Build();
        }

        public void Build()
        {
            if (transform.Find("CrateArt") != null) return;
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            var root = new GameObject("CrateArt").transform;
            root.SetParent(transform, false);
            // Visual only: drawn 1.22x so the cargo reads as the hero of the rig; grows up and sideways from its base (colliders unchanged).
            const float visualScale = 1.22f;
            root.localScale = Vector3.one * visualScale;
            root.localPosition = new Vector3(0f, (visualScale - 1f) * _size.y * 0.5f, 0f);
            PackageArt.BuildCrate(root, _size);
        }
    }
}
