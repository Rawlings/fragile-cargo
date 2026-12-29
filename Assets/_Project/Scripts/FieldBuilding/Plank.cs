using FragileCargo.Core;
using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// A bridging plank. Static (kinematic) while it holds; wheels resting on it report their weight through <see cref="ISupportLoad"/>;
    /// if the load stays over the limit for too long it snaps and becomes a falling dynamic body. Network-agnostic: the networking layer
    /// calls <see cref="Step"/> from the same tick on every machine and replicates <see cref="State"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Plank : MonoBehaviour, ISupportLoad
    {
        public PlankConfig Config { get; private set; }
        public Rigidbody Body { get; private set; }
        public PlankState State;

        /// <summary>True where this machine decides breaks (the server/host). Everywhere else the plank only mirrors the host's decision.</summary>
        public bool Authoritative = true;

        /// <summary>Scales <see cref="PlankConfig.LoadLimit"/> for this plank (host only): below 1 for a crumbling span (set from <see cref="PlankAnchorPoint.LoadScale"/> at placement).</summary>
        public float LoadScale = 1f;

        /// <summary>Total weight carried during the most recent step (N).</summary>
        public float LastLoad { get; private set; }

        public readonly EventChannel<Plank> Broke = new EventChannel<Plank>();

        private float _accumulated;

        public void Configure(PlankConfig config)
        {
            Config = config;
            Body = GetComponent<Rigidbody>();
            Body.mass = config.Mass;
            Body.isKinematic = true;
            Body.interpolation = RigidbodyInterpolation.None;
            GhostScenery.Register(Body);   // a kinematic plank is road, like static scenery: the bus's low side boards/steps must not catch its end face (wadi pond, seg 94: StandBoardL held the rig at 0 m/s)
            var box = GetComponent<BoxCollider>();
            if (box != null) box.size = new Vector3(config.Width, config.Thickness, config.Length);
            State = default;
            _accumulated = 0f;
            AddEndBevels(config);
        }

        /// <summary>Slope length / angle of the lead-in wedges at both plank ends: a plank that overlaps a lower neighbour (wadi pond: three planks 3.7 m apart, pitched differently) presents a vertical end face to the bus's front skid; the wedge turns it into a ramp.</summary>
        public const float BevelLength = 1.8f, BevelAngle = 12f;
        private readonly System.Collections.Generic.List<BoxCollider> _bevels = new System.Collections.Generic.List<BoxCollider>(2);

        private void AddEndBevels(PlankConfig config)
        {
            if (_bevels.Count > 0) return;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var g = new GameObject("EndBevel" + (i == 0 ? "A" : "B")); g.transform.SetParent(transform, false);
                // thin box tilted so its top edge starts at the plank's top end edge and slopes DOWN away from the plank
                float a = BevelAngle * Mathf.Deg2Rad;
                float z = side * (config.Length * 0.5f + BevelLength * 0.5f * Mathf.Cos(a));
                float y = config.Thickness * 0.5f - BevelLength * 0.5f * Mathf.Sin(a) - 0.04f;
                g.transform.localPosition = new Vector3(0f, y, z);
                g.transform.localRotation = Quaternion.Euler(side * BevelAngle, 0f, 0f);
                var bc = g.AddComponent<BoxCollider>();
                bc.size = new Vector3(config.Width, 0.08f, BevelLength);
                _bevels.Add(bc);
            }
        }

        /// <summary>Re-fits the bevel wedges to a widened deck (see <see cref="ApplyWidthScale"/>).</summary>
        private void FitBevelWidth(float width) { for (int i = 0; i < _bevels.Count; i++) _bevels[i].size = new Vector3(width, 0.08f, BevelLength); }

        /// <summary>Widens the deck (collider and drawn graphics) by <paramref name="scale"/> across its width; call before the plank can break. Every machine calls it with the same scene-derived value.</summary>
        public void ApplyWidthScale(float scale)
        {
            if (scale <= 1.0001f) return;
            var box = GetComponent<BoxCollider>();
            if (box != null) box.size = new Vector3(Config.Width * scale, box.size.y, box.size.z);
            FitBevelWidth(Config.Width * scale);
            Transform g = transform.Find("Graphics");
            if (g != null) g.localScale = new Vector3(g.localScale.x * scale, g.localScale.y, g.localScale.z);
        }

        public void AddSupportLoad(float newtons)
        {
            if (newtons > 0f) _accumulated += newtons;
        }

        /// <summary>Closes out one physics step: evaluates the load gathered since the last call and breaks the plank if it was overloaded too long.</summary>
        public void Step(float dt)
        {
            LastLoad = _accumulated;
            _accumulated = 0f;
            if (Config == null || !Authoritative) return;
            if (State.Step(LastLoad, dt, Config.LoadLimit * LoadScale, Config.OverloadSeconds)) Snap();
        }

        /// <summary>Applies a broken state received from the host (clients mirror the host's decision).</summary>
        public void ForceBroken()
        {
            if (State.Broken) return;
            State.Broken = true;
            Snap();
        }

        /// <summary>The two free-falling halves a broken plank turns into (empty until it breaks).</summary>
        public Rigidbody[] Halves { get; private set; } = System.Array.Empty<Rigidbody>();

        private void Snap()
        {
            // A plank that just goes dynamic would keep lying across the gap, so it breaks in the middle into two cantilevered halves that
            // fall away. The original body stays as a kinematic anchor with its collider off.
            var box = GetComponent<BoxCollider>();
            Vector3 size = box != null ? box.size : new Vector3(Config.Width, Config.Thickness, Config.Length);
            if (box != null) box.enabled = false;
            for (int i = 0; i < _bevels.Count; i++) _bevels[i].enabled = false;

            // Reuse the plank's own mesh/material (a child called "Graphics/Mesh" or any child renderer) for the halves.
            var sourceFilter = GetComponentInChildren<MeshFilter>();
            var sourceRenderer = GetComponentInChildren<MeshRenderer>();
            if (sourceRenderer != null) sourceRenderer.enabled = false;

            Halves = new Rigidbody[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var half = new GameObject(name + (i == 0 ? "_HalfA" : "_HalfB"));
                half.transform.SetPositionAndRotation(transform.TransformPoint(new Vector3(0f, 0f, side * size.z * 0.25f)), transform.rotation);
                var collider = half.AddComponent<BoxCollider>();
                collider.size = new Vector3(size.x, size.y, size.z * 0.5f - 0.02f); // a hair shorter so the halves do not jam on each other
                var rb = half.AddComponent<Rigidbody>();
                rb.mass = Config.Mass * 0.5f;
                Halves[i] = rb;
                if (sourceFilter != null && sourceRenderer != null)
                {
                    var visual = new GameObject("Mesh");
                    visual.transform.SetParent(half.transform, false);
                    visual.AddComponent<MeshFilter>().sharedMesh = sourceFilter.sharedMesh;
                    visual.AddComponent<MeshRenderer>().sharedMaterials = sourceRenderer.sharedMaterials;
                    // PropArt's plank mesh is a unit cube scaled to the collider; the Blender deck model is built at full size (slab 0.15 m thick, battens/straps proud of it),
                    // so scale each axis by collider size / mesh size, with the thickness measured on the slab (ModelSlabThickness), not the whole mesh with its battens.
                    visual.transform.localScale = HalfVisualScale(sourceFilter.sharedMesh.bounds.size, collider.size);
                }
            }

            Debug.Log(string.Format("[PONDDBG] plank SNAP at {0} load={1:F0} limit={2:F0} t={3:F2}", transform.position.ToString("F1"), LastLoad, Config.LoadLimit * LoadScale, Time.time));
            Broke.Raise(this);
        }

        /// <summary>The Blender deck model's slab thickness (Tools/blender/props_hazards.py plank(): T = 0.15).</summary>
        public const float ModelSlabThickness = 0.15f;

        /// <summary>Local scale for a broken half's visual: a unit mesh scales to the collider; the deck model scales width/length by size/mesh and thickness by collider.y / slab thickness.</summary>
        public static Vector3 HalfVisualScale(Vector3 meshSize, Vector3 colliderSize)
        {
            bool unit = Mathf.Abs(meshSize.x - 1f) < 0.01f && Mathf.Abs(meshSize.y - 1f) < 0.01f && Mathf.Abs(meshSize.z - 1f) < 0.01f;
            if (unit) return colliderSize;
            return new Vector3(colliderSize.x / Mathf.Max(meshSize.x, 1e-3f), colliderSize.y / ModelSlabThickness, colliderSize.z / Mathf.Max(meshSize.z, 1e-3f));
        }

        private void OnDestroy()
        {
            foreach (Rigidbody half in Halves)
            {
                if (half == null) continue;
                if (Application.isPlaying) Destroy(half.gameObject);
                else DestroyImmediate(half.gameObject);
            }
        }
    }
}
