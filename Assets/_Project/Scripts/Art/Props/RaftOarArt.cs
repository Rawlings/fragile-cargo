using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// The four sweep oars on the raft (Blender: Tools/blender/props_sweepoar.py), one post at each <see cref="RaftHazards"/> station, blade over the side.
    /// A manned oar sweeps while its crew pushes. Visual only.
    /// </summary>
    public sealed class RaftOarArt : MonoBehaviour
    {
        /// <summary>The post stands this far outboard of the player's feet.</summary>
        private const float PostOut = 0.8f;

        private readonly Transform[] _pivots = new Transform[RaftHazards.StationCount];
        private readonly float[] _yaw = new float[RaftHazards.StationCount];
        private float _phase;

        public static void Build(Transform parent, float deckTop)
        {
            var prefab = Resources.Load<GameObject>("Raft/Own_SweepOar");
            if (prefab == null) { Debug.LogWarning("[OAR] Resources/Raft/Own_SweepOar is missing"); return; }
            var root = new GameObject("RaftOars");
            root.transform.SetParent(parent, false);
            var art = root.AddComponent<RaftOarArt>();
            Material wood = ArtMaterials.Textured(ArtTextures.Planks(false), new Color(1.6f, 1.35f, 1.05f), 0.15f);
            Material dark = ArtMaterials.Textured(ArtTextures.Planks(true), new Color(1.2f, 1f, 0.8f), 0.1f);
            Material rope = ArtMaterials.Tint(new Color(0.62f, 0.52f, 0.34f));
            Material orange = ArtMaterials.Tint(new Color(0.86f, 0.4f, 0.11f));
            for (int i = 0; i < RaftHazards.StationCount; i++)
            {
                Vector2 s = RaftHazards.Station(i);
                float side = Mathf.Sign(s.x);
                var pivot = new GameObject("Oar" + i).transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = new Vector3(s.x + side * PostOut, deckTop, s.y);
                var model = Instantiate(prefab, pivot, false);
                foreach (Collider c in model.GetComponentsInChildren<Collider>()) Destroy(c);
                var renderers = model.GetComponentsInChildren<Renderer>();
                var bounds = new Bounds();
                for (int r = 0; r < renderers.Length; r++)
                {
                    Material[] m = renderers[r].sharedMaterials;
                    for (int k = 0; k < m.Length; k++)
                    {
                        string n = m[k] != null ? m[k].name : "";
                        m[k] = n.StartsWith("WoodDark") ? dark : n.StartsWith("Rope") ? rope : n.StartsWith("Orange") ? orange : wood;
                    }

                    renderers[r].sharedMaterials = m;
                    if (r == 0) bounds = renderers[r].bounds; else bounds.Encapsulate(renderers[r].bounds);
                }

                // the blade is the long end of the model: turn it outboard whichever way the importer faced it
                float blade = Mathf.Sign(pivot.InverseTransformPoint(bounds.center).x);
                art._yaw[i] = blade == side ? 0f : 180f;
                pivot.localRotation = Quaternion.Euler(0f, art._yaw[i], 0f);
                art._pivots[i] = pivot;
            }
        }

        private void Update()
        {
            _phase += Time.deltaTime * 4f;
            float steer = RiverEvents.OarSteer;
            for (int i = 0; i < _pivots.Length; i++)
            {
                if (_pivots[i] == null) continue;
                bool pushing = (RiverEvents.OarsManned & (1 << i)) != 0 && Mathf.Abs(steer) > 0.05f;
                float sweep = pushing ? Mathf.Sin(_phase) * 16f * Mathf.Abs(steer) : 0f;
                _pivots[i].localRotation = Quaternion.Euler(0f, _yaw[i] + sweep, 0f);
            }
        }
    }
}
