using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Dresses the river barge: hides the greybox slab under this <c>Graphics</c> child and builds a weathered timber barge (planked deck with cross-beams,
    /// tarred hull with rub strakes, low side coamings, iron bollards and rope). Visual only: the collider and physics stay on the root; deck top = size.y / 2.
    /// </summary>
    public sealed class BargeArt : MonoBehaviour
    {
        [SerializeField] private Vector3 _size = new Vector3(7f, 1f, 14f);

        private void OnDestroy() => ArtShapes.DestroyGeneratedMeshes(transform);

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Build();
        }

        public void Build()
        {
            if (transform.Find("BargeArt") != null) return;
            var hullBox = GetComponentInParent<BoxCollider>();
            if (hullBox != null) _size = hullBox.size; // D-raft-2: the raft is 8 x 1.4 x 22, the art follows the collider
            Transform raftModel = transform.Find("RaftModel");
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true)) if (raftModel == null || !renderer.transform.IsChildOf(raftModel)) renderer.enabled = false;
            var root = new GameObject("BargeArt").transform;
            root.SetParent(transform, false);
            var bank = new ProcMesh.Bank(root, "BargeArt");
            RaftOarArt.Build(transform, _size.y * 0.5f);

            float hx = _size.x * 0.5f, hz = _size.z * 0.5f, top = _size.y * 0.5f, bottom = -_size.y * 0.5f;
            Material deckMat = ArtMaterials.Textured(ArtTextures.Planks(false), new Color(1.6f, 1.45f, 1.25f), 0.15f);
            Material hullMat = ArtMaterials.Textured(ArtTextures.Planks(true), new Color(1.3f, 1.1f, 0.9f), 0.15f);
            Material beamMat = ArtMaterials.Textured(ArtTextures.Planks(false), new Color(1.4f, 1.15f, 0.9f), 0.15f);
            ProcMesh deck = bank.Of(deckMat), hull = bank.Of(hullMat), beam = bank.Of(beamMat);
            ProcMesh iron = bank.Of(new Color(0.10f, 0.10f, 0.11f), 0.4f, 0.7f);
            ProcMesh rope = bank.Of(new Color(0.62f, 0.52f, 0.34f), 0.1f, 0f);

            if (raftModel != null) { BuildPoleOnly(bank, hx, hz, top, bottom); return; }
            // Hull: a hair inside the collider, so the visual never pokes through the dock.
            hull.Box(new Vector3(0f, (top + bottom) * 0.5f - 0.03f, 0f), new Vector3(_size.x * 0.985f, _size.y - 0.04f, _size.z * 0.99f));
            // Deck boards in three bands (a different tint each so the planks read as separate boards).
            deck.Box(new Vector3(0f, top - 0.02f, 0f), new Vector3(_size.x - 0.5f, 0.07f, _size.z - 0.1f));
            // Coamings along both long sides (the ends stay open for cars) and rub strakes down the hull.
            foreach (float side in new[] { -1f, 1f })
            {
                beam.Box(new Vector3(side * (hx - 0.12f), top + 0.1f, 0f), new Vector3(0.24f, 0.2f, _size.z - 0.3f));
                beam.Box(new Vector3(side * (hx - 0.02f), top - 0.25f, 0f), new Vector3(0.14f, 0.16f, _size.z));
                beam.Box(new Vector3(side * (hx - 0.02f), bottom + 0.2f, 0f), new Vector3(0.14f, 0.16f, _size.z));
            }
            // Side rails (the colliders are on the prefab): top rail and posts every 2.75 m
            foreach (float side in new[] { -1f, 1f })
            {
                beam.Box(new Vector3(side * (hx - 0.2f), top + 0.66f, 0f), new Vector3(0.22f, 0.12f, _size.z - 0.6f));
                for (float pz = -hz + 0.5f; pz <= hz - 0.4f; pz += 2.75f) beam.Box(new Vector3(side * (hx - 0.2f), top + 0.35f, pz), new Vector3(0.2f, 0.7f, 0.2f));
            }
            // Cross-beams over the deck every 2 m, and end bumpers.
            for (float z = -hz + 1f; z < hz; z += 2f) beam.Box(new Vector3(0f, top + 0.045f, z), new Vector3(_size.x - 0.5f, 0.05f, 0.22f));
            foreach (float end in new[] { -1f, 1f }) beam.Box(new Vector3(0f, top - 0.2f, end * (hz - 0.05f)), new Vector3(_size.x, 0.22f, 0.16f));

            // Bollards and the rope between them along each side.
            float[] bz = { -hz + 1.6f, -hz * 0.35f, hz * 0.35f, hz - 1.6f };
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (hx - 0.4f);
                foreach (float z in bz)
                    iron.Lathe(new Vector3(x, top, z), Quaternion.identity, 10, new Vector2(0f, 0f), new Vector2(0.2f, 0f), new Vector2(0.2f, 0.34f), new Vector2(0.14f, 0.38f),
                        new Vector2(0.25f, 0.46f), new Vector2(0.25f, 0.56f), new Vector2(0f, 0.56f));
                for (int i = 0; i + 1 < bz.Length; i++)
                {
                    Vector3 a = new Vector3(x, top + 0.42f, bz[i]), b = new Vector3(x, top + 0.42f, bz[i + 1]);
                    var path = new Vector3[7];
                    for (int k = 0; k < path.Length; k++)
                    {
                        float t = k / 6f;
                        path[k] = Vector3.Lerp(a, b, t) + Vector3.down * (0.18f * Mathf.Sin(t * Mathf.PI));
                    }
                    rope.Tube(0.04f, 6, path);
                }
                // A mooring line thrown over the side from the nearest end bollard.
                Vector3 s = new Vector3(x, top + 0.42f, bz[0]);
                rope.Tube(0.05f, 6, s, s + new Vector3(side * 0.35f, 0.05f, -0.25f), s + new Vector3(side * 0.6f, -0.35f, -0.4f), s + new Vector3(side * 0.7f, -0.9f, -0.5f));
            }
            // D-raft-4: chunky log edges lashed down, and a punt pole over the stern side.
            ProcMesh log = bank.Of(ArtMaterials.Textured(ArtTextures.Planks(true), new Color(1.15f, 0.95f, 0.75f), 0.1f));
            foreach (float side in new[] { -1f, 1f })
            {
                float lx = side * (hx - 0.02f), ly = top - 0.12f;
                log.Tube(0.27f, 9, new Vector3(lx, ly, -hz + 0.1f), new Vector3(lx, ly, hz - 0.1f));
                for (float z = -hz + 1.2f; z < hz - 0.5f; z += 2f) // rope lashings round the log (octagon ring)
                {
                    var ring = new Vector3[9];
                    for (int k = 0; k < 9; k++) { float a = k / 8f * Mathf.PI * 2f; ring[k] = new Vector3(lx + Mathf.Cos(a) * 0.3f, ly + Mathf.Sin(a) * 0.3f, z); }
                    rope.Tube(0.045f, 5, ring);
                }
            }
            foreach (float end in new[] { -1f, 1f }) log.Tube(0.22f, 8, new Vector3(-hx + 0.3f, top - 0.2f, end * (hz - 0.08f)), new Vector3(hx - 0.3f, top - 0.2f, end * (hz - 0.08f)));
            Vector3 poleTop = new Vector3(-(hx - 0.35f), top + 0.75f, -hz + 3.2f), poleFoot = new Vector3(-(hx + 0.9f), bottom - 0.9f, -hz + 3.9f);
            beam.Tube(0.05f, 6, poleTop, poleFoot);
            _poleFoot = Vector3.Lerp(poleTop, poleFoot, 0.93f);
            // A coil of rope on the deck by the front bollards.
            rope.Arc(new Vector3(-hx + 1.3f, top + 0.06f, hz - 1.2f), 0.35f, 0.1f, 0f, 6.2f, 16, 0.12f);

            bank.Flush();
            var body = GetComponentInParent<Rigidbody>();
            if (body != null && GetComponent<FragileCargo.Game.RaftFx>() == null) gameObject.AddComponent<FragileCargo.Game.RaftFx>().Configure(body, new Vector2(hx, hz), _poleFoot, top);
        }

        private void BuildPoleOnly(ProcMesh.Bank bank, float hx, float hz, float top, float bottom)
        {
            ProcMesh beam = bank.Of(ArtMaterials.Textured(ArtTextures.Planks(false), new Color(1.4f, 1.15f, 0.9f), 0.15f));
            Vector3 poleTop = new Vector3(-(hx - 0.35f), top + 0.75f, -hz + 3.2f), poleFoot = new Vector3(-(hx + 0.9f), bottom - 0.9f, -hz + 3.9f);
            beam.Tube(0.05f, 6, poleTop, poleFoot);
            _poleFoot = Vector3.Lerp(poleTop, poleFoot, 0.93f);
            bank.Flush();
            var body = GetComponentInParent<Rigidbody>();
            if (body != null && GetComponent<FragileCargo.Game.RaftFx>() == null) gameObject.AddComponent<FragileCargo.Game.RaftFx>().Configure(body, new Vector2(hx, hz), _poleFoot, top);
        }

        private Vector3 _poleFoot;
    }
}
