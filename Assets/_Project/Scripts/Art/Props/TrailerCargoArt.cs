using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// The fragile crate the whole run is about: a strapped plywood crate (FRAGILE labels) chained to the front of the trailer deck, ahead of the 12 package slots
    /// (z 1.27 and beyond in <c>LoadDeck</c> space). Visual only (no collider): damage lives in the invisible <c>NetworkedCrate</c> ledger. Put it on the trailer's Graphics child.
    /// </summary>
    public sealed class TrailerCargoArt : MonoBehaviour
    {
        [SerializeField] private Vector3 _size = new Vector3(1.5f, 0.95f, 0.66f);
        [SerializeField] private float _deckZ = 1.62f;
        private bool _built;

        private void OnDestroy() => ArtShapes.DestroyGeneratedMeshes(transform);

        private void Start()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Build();
        }

        public void Build()
        {
            if (_built) return;
            _built = true;
            Transform trailer = transform.parent != null ? transform.parent : transform;
            Transform deck = trailer.Find("LoadDeck"); // surface of the deck in metres; NetworkedTrailer creates it
            var root = new GameObject("FragileCrate").transform;
            root.SetParent(deck != null ? deck : transform, false);
            root.localPosition = new Vector3(0f, _size.y * 0.5f + 0.01f, _deckZ);
            PackageArt.BuildCrate(root, _size);
            if (OwnCargoModels.CrateAvailable) return;   // the Blender crate carries its own straps
            // Two ratchet straps over the lid and down to deck rings, so it reads as tied on.
            var bank = new ProcMesh.Bank(root, "CrateStraps");
            var strap = bank.Of(ArtMaterials.Textured(ArtTextures.Canvas(), new Color(1.3f, 0.75f, 0.35f), 0.15f, 0f), true);
            foreach (float sx in new[] { -0.45f, 0.45f })
                strap.RoundBox(new Vector3(sx, 0f, 0f), new Vector3(0.07f, _size.y + 0.04f, _size.z + 0.04f), 0.008f);
            bank.Flush();
        }
    }
}
