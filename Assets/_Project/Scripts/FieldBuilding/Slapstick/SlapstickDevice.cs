using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Base of the slapstick kit. The scene builder gives every device a stable <see cref="Id"/> (identical on all peers). On the host / offline <see cref="Step"/> runs the rules each physics tick;
    /// on a client <see cref="Follow"/> eases the visuals toward the last state the host sent. Subclasses never read input: riders and bodies are found by overlap queries, so the same code runs in tests.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Scratch buffers, overwritten before every use.")]
    public abstract class SlapstickDevice : MonoBehaviour
    {
        [SerializeField] private int _id = -1;
        [SerializeField] protected SlapstickConfig Config;

        protected float Clock;
        private static readonly Collider[] s_hits = new Collider[96];
        private static readonly List<Transform> s_riderBuf = new List<Transform>();

        /// <summary>Multiplier the crash ledger applies to contact impulses with this (kinematic, infinite-mass) device. 1 = unscaled.</summary>
        public virtual float CrashImpulseScale => 1f;
        public int Id { get => _id; set => _id = value; }
        public SlapstickConfig Cfg { get => Config; set => Config = value; }

        protected virtual void OnEnable() => SlapstickWorld.Register(this);
        protected virtual void OnDisable() => SlapstickWorld.Unregister(this);

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (SlapstickWorld.Authoritative) Step(dt); else Follow(dt);
        }

        /// <summary>One simulation tick (host / offline / tests call this directly).</summary>
        public void Step(float dt) { Clock += dt; HostStep(dt); }

        protected abstract void HostStep(float dt);
        protected virtual void Follow(float dt) { }
        public abstract SlapState Capture();
        public virtual void Apply(in SlapState s) { }

        /// <summary>Dynamic bodies (not the vehicle-less kinematic ones) whose collider overlaps the oriented box, each once, at least <paramref name="minMass"/>.</summary>
        protected static void Bodies(Vector3 centre, Vector3 half, Quaternion rot, float minMass, List<Rigidbody> into)
        {
            into.Clear();
            int n = Physics.OverlapBoxNonAlloc(centre, half, s_hits, rot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody rb = s_hits[i].attachedRigidbody;
                if (rb == null || rb.isKinematic || rb.mass < minMass || into.Contains(rb)) continue;
                into.Add(rb);
            }
        }

        /// <summary>Orientation of the device's local frame for the overlap boxes. The transform's own rotation unless a subclass moves its own transform (the drawbridge deck IS its device).</summary>
        protected virtual Quaternion FrameRotation => transform.rotation;

        /// <summary>On-foot riders whose feet are inside the oriented box (box described in this transform's local space).</summary>
        protected void Riders(Vector3 localCentre, Vector3 half, List<Transform> into)
        {
            into.Clear();
            if (SlapstickWorld.FillRiders == null) return;
            s_riderBuf.Clear();
            SlapstickWorld.FillRiders(s_riderBuf);
            for (int i = 0; i < s_riderBuf.Count; i++)
            {
                Transform r = s_riderBuf[i];
                if (r == null) continue;
                Vector3 l = Quaternion.Inverse(FrameRotation) * (r.position - transform.position) - localCentre;
                if (Mathf.Abs(l.x) <= half.x && Mathf.Abs(l.y) <= half.y && Mathf.Abs(l.z) <= half.z) into.Add(r);
            }
        }

        protected static bool LaunchRider(Transform rider, Vector3 dv) => SlapstickWorld.LaunchRider != null && SlapstickWorld.LaunchRider(rider, dv);

        protected void DrawBox(Vector3 localCentre, Vector3 half, Color c)
        {
            Gizmos.color = c; Gizmos.matrix = transform.localToWorldMatrix; Gizmos.DrawWireCube(localCentre, half * 2f); Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
