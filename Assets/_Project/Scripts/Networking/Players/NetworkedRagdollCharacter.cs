using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// A passive physics ragdoll for a humanoid skeleton (Synty POLYGON names: Hips, Spine_02, Head, UpperLeg_*, LowerLeg_*, Ankle_*, Shoulder_*, Elbow_*, Hand_*).
    /// Network-agnostic and FishNet-free. Built lazily at runtime from the skinned mesh's BIND pose (so joint limits are centred on a neutral pose no matter what
    /// the animator is doing), then parked: kinematic bodies, collisions off. <see cref="Activate"/> flings it, <see cref="Deactivate"/> parks it and
    /// <see cref="BlendTick"/> eases the skeleton from the lying pose back into the animator's pose. No allocations after <see cref="TryBuild"/>.
    /// </summary>
    public sealed class RagdollCharacter
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_material = default;
            s_find.Clear();
        }

        private struct Part
        {
            public Rigidbody Body;
            public Collider Shape;
            public float MassShare;
        }

        private static PhysicsMaterial s_material;
        private static readonly Dictionary<string, Transform> s_find = new Dictionary<string, Transform>(64);

        private readonly Transform _model;
        private readonly Part[] _parts = new Part[11];
        private int _count;
        private Transform[] _bones;       // every skinned bone, parents first
        private Vector3[] _capPos;
        private Quaternion[] _capRot;
        private Quaternion[] _animRot;
        private Vector3 _animHips;
        private int _hipsIndex;
        private float _blend, _blendTime;

        private Transform _legL, _legR, _head;

        public Rigidbody Pelvis { get; private set; }
        public Transform Hips { get; private set; }
        public bool Active { get; private set; }
        public bool Blending => _blendTime > 0f && _blend < _blendTime;
        public Transform Model => _model;

        private RagdollCharacter(Transform model) { _model = model; }

        public bool Owns(Collider c)
        {
            for (int i = 0; i < _count; i++) if (_parts[i].Shape == c) return true;
            return false;
        }

        /// <summary>Builds the ragdoll for <paramref name="model"/> (the character root, feet at its origin, facing +Z); null if the skeleton is not recognised.</summary>
        public static RagdollCharacter TryBuild(Transform model, RagdollConfig cfg)
        {
            s_find.Clear();
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) s_find[t.name] = t;
            Transform Get(string n) => s_find.TryGetValue(n, out Transform t) ? t : null;
            Transform hips = Get("Hips"), chest = Get("Spine_02") ?? Get("Spine_01"), head = Get("Head");
            Transform ulL = Get("UpperLeg_L"), ulR = Get("UpperLeg_R"), llL = Get("LowerLeg_L"), llR = Get("LowerLeg_R"), anL = Get("Ankle_L"), anR = Get("Ankle_R");
            Transform shL = Get("Shoulder_L"), shR = Get("Shoulder_R"), elL = Get("Elbow_L"), elR = Get("Elbow_R"), haL = Get("Hand_L"), haR = Get("Hand_R");
            if (hips == null || chest == null || head == null || ulL == null || ulR == null || llL == null || llR == null || anL == null || anR == null
                || shL == null || shR == null || elL == null || elR == null || haL == null || haR == null) return null;

            var rig = new RagdollCharacter(model) { Hips = hips, _legL = ulL, _legR = ulR, _head = head };
            rig.CollectBones();
            if (rig._bones.Length == 0) return null;

            // Neutral pose for the joints.
            var savedPos = new Vector3[rig._bones.Length];
            var savedRot = new Quaternion[rig._bones.Length];
            for (int i = 0; i < rig._bones.Length; i++) { savedPos[i] = rig._bones[i].localPosition; savedRot[i] = rig._bones[i].localRotation; }
            rig.ApplyBindPose();

            Vector3 right = model.right, fwd = model.forward, up = model.up;
            float m = cfg.TotalMass;
            Rigidbody pelvis = rig.Add(hips, ulL.position, ulR.position, 0.1f, 0.18f * m, null, default, default, 0, 0, 0, 0, default);
            rig.Pelvis = pelvis;
            Vector3 sMid = (shL.position + shR.position) * 0.5f;
            Vector3 lift = (chest.position - sMid) * 0.6f;
            Rigidbody chestBody = rig.Add(chest, shL.position + lift + (shR.position - shL.position) * 0.12f, shR.position + lift - (shR.position - shL.position) * 0.12f, 0.12f, 0.26f * m,
                pelvis, fwd, right, -20, 20, 25, 20, up);
            rig.AddSphere(head, head.position + up * 0.09f, 0.11f, 0.08f * m, chestBody, right, fwd, -35, 35, 35, 30);
            foreach ((Transform up_, Transform low, Transform ank, Transform sh, Transform el, Transform ha) in new[] { (ulL, llL, anL, shL, elL, haL), (ulR, llR, anR, shR, elR, haR) })
            {
                Rigidbody thigh = rig.Add(up_, up_.position, low.position, 0.085f, 0.1f * m, pelvis, fwd, right, -25, 25, 80, 25, default);
                rig.Add(low, low.position, ank.position, 0.065f, 0.05f * m, thigh, fwd, right, -6, 6, 80, 6, default);
                Rigidbody arm = rig.Add(sh, sh.position, el.position, 0.05f, 0.03f * m, chestBody, fwd, right, -50, 30, 80, 75, default);
                rig.Add(el, el.position, ha.position, 0.045f, 0.022f * m, arm, fwd, right, -25, 25, 80, 8, default);
            }

            for (int i = 0; i < rig._bones.Length; i++) rig._bones[i].SetLocalPositionAndRotation(savedPos[i], savedRot[i]);
            rig.Park();
            rig._capPos = new Vector3[rig._bones.Length];
            rig._capRot = new Quaternion[rig._bones.Length];
            rig._animRot = new Quaternion[rig._bones.Length];
            for (int i = 0; i < rig._bones.Length; i++) if (rig._bones[i] == hips) rig._hipsIndex = i;
            if (s_material == null)
            {
                s_material = new PhysicsMaterial("Ragdoll") { dynamicFriction = cfg.Friction, staticFriction = cfg.Friction + 0.1f, bounciness = cfg.Bounciness, frictionCombine = PhysicsMaterialCombine.Maximum };
            }

            for (int i = 0; i < rig._count; i++)
            {
                rig._parts[i].Shape.sharedMaterial = s_material;
                Rigidbody rb = rig._parts[i].Body;
                rb.mass = rig._parts[i].MassShare;
                rb.linearDamping = cfg.LimbDrag;
                rb.angularDamping = cfg.LimbAngularDrag;
                rb.maxAngularVelocity = 25f;
                rb.maxDepenetrationVelocity = 4f;
                rb.solverIterations = 12;
                rb.solverVelocityIterations = 4;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }

            return rig;
        }

        private void CollectBones()
        {
            var seen = new HashSet<Transform>();
            var list = new List<Transform>();
            foreach (SkinnedMeshRenderer smr in _model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                foreach (Transform b in smr.bones) if (b != null && seen.Add(b)) list.Add(b);
            }

            // parents first
            var depth = new Dictionary<Transform, int>();
            foreach (Transform b in list)
            {
                int d = 0;
                for (Transform t = b; t != null && t != _model; t = t.parent) d++;
                depth[b] = d;
            }

            list.Sort((a, b) => depth[a].CompareTo(depth[b]));
            _bones = list.ToArray();
        }

        private void ApplyBindPose()
        {
            var done = new HashSet<Transform>();
            var queue = new List<(Transform, Matrix4x4)>();
            foreach (SkinnedMeshRenderer smr in _model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = smr.sharedMesh;
                if (mesh == null) continue;
                Matrix4x4[] bind = mesh.bindposes;
                Transform[] bones = smr.bones;
                Matrix4x4 l2w = smr.transform.localToWorldMatrix;
                for (int i = 0; i < bones.Length && i < bind.Length; i++)
                {
                    if (bones[i] == null || !done.Add(bones[i])) continue;
                    queue.Add((bones[i], l2w * bind[i].inverse));
                }
            }

            queue.Sort((a, b) => Depth(a.Item1).CompareTo(Depth(b.Item1)));
            foreach ((Transform bone, Matrix4x4 world) in queue) bone.SetPositionAndRotation(world.GetPosition(), world.rotation);
        }

        private int Depth(Transform t)
        {
            int d = 0;
            for (; t != null && t != _model; t = t.parent) d++;
            return d;
        }

        private static Vector3 WorldToLocalDir(Transform t, Vector3 world) => t.InverseTransformDirection(world).normalized;

        private Rigidbody Add(Transform bone, Vector3 a, Vector3 b, float radius, float mass, Rigidbody parent, Vector3 fwd, Vector3 right,
            float lowTwist, float highTwist, float swing1, float swing2, Vector3 twistOverride)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = b - a;
            float len = dir.magnitude;
            float s = Mathf.Max(0.0001f, bone.lossyScale.x);
            var cap = bone.gameObject.AddComponent<CapsuleCollider>();
            Vector3 local = WorldToLocalDir(bone, dir);
            int axis = Mathf.Abs(local.x) > Mathf.Abs(local.y) ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2) : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
            cap.direction = axis;
            cap.center = bone.InverseTransformPoint(mid);
            cap.radius = radius / s;
            cap.height = (len + 2f * radius) / s;
            var rb = bone.gameObject.AddComponent<Rigidbody>();
            _parts[_count++] = new Part { Body = rb, Shape = cap, MassShare = mass };
            if (parent != null) AddJoint(bone, parent, twistOverride.sqrMagnitude > 0.1f ? twistOverride : dir.normalized, fwd, right, lowTwist, highTwist, swing1, swing2);
            return rb;
        }

        private void AddSphere(Transform bone, Vector3 centre, float radius, float mass, Rigidbody parent, Vector3 right, Vector3 fwd,
            float lowTwist, float highTwist, float swing1, float swing2)
        {
            var sphere = bone.gameObject.AddComponent<SphereCollider>();
            sphere.center = bone.InverseTransformPoint(centre);
            sphere.radius = radius / Mathf.Max(0.0001f, bone.lossyScale.x);
            var rb = bone.gameObject.AddComponent<Rigidbody>();
            _parts[_count++] = new Part { Body = rb, Shape = sphere, MassShare = mass };
            Vector3 twist = (centre - bone.position).sqrMagnitude > 1e-6f ? (centre - bone.position).normalized : _model.up;
            AddJoint(bone, parent, twist, fwd, right, lowTwist, highTwist, swing1, swing2);
        }

        private void AddJoint(Transform bone, Rigidbody parent, Vector3 twistWorld, Vector3 fwd, Vector3 right, float lowTwist, float highTwist, float swing1, float swing2)
        {
            Vector3 swingWorld = Vector3.Cross(twistWorld, fwd);
            if (swingWorld.sqrMagnitude < 0.05f) swingWorld = Vector3.Cross(twistWorld, right);
            var j = bone.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = parent;
            j.anchor = Vector3.zero;
            j.axis = WorldToLocalDir(bone, twistWorld);
            j.swingAxis = WorldToLocalDir(bone, swingWorld.normalized);
            j.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
            j.highTwistLimit = new SoftJointLimit { limit = highTwist };
            j.swing1Limit = new SoftJointLimit { limit = swing1 };
            j.swing2Limit = new SoftJointLimit { limit = swing2 };
            j.enableProjection = true;
            j.enablePreprocessing = false;
        }

        private void Park()
        {
            for (int i = 0; i < _count; i++)
            {
                Rigidbody rb = _parts[i].Body;
                rb.isKinematic = true;
                rb.detectCollisions = false;
                _parts[i].Shape.enabled = false;
            }

            Active = false;
        }

        /// <summary>Switches the physics on. <paramref name="velocity"/> is the character's own velocity, <paramref name="impulse"/> a velocity change; the same seed gives the same tumble.</summary>
        public void Activate(Vector3 velocity, Vector3 impulse, int seed, RagdollConfig cfg)
        {
            _blendTime = 0f;
            var rnd = new System.Random(seed);
            Vector3 v = velocity + impulse;
            for (int i = 0; i < _count; i++)
            {
                Rigidbody rb = _parts[i].Body;
                _parts[i].Shape.enabled = true;
                rb.detectCollisions = true;
                rb.isKinematic = false;
                rb.linearVelocity = v;
                rb.angularVelocity = Vector3.zero;
            }

            Vector3 spin = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * cfg.Spin;
            Pelvis.angularVelocity = spin;
            Active = true;
        }

        public void Teleport(Vector3 delta)
        {
            for (int i = 0; i < _count; i++) _parts[i].Body.position += delta;
        }

        /// <summary>Freeze/unfreeze for FishNet replays (a replay steps every body in the scene; the ragdoll must not move during it).</summary>
        public void Pause(bool paused, Vector3[] vel, Vector3[] ang)
        {
            if (!Active) return;
            for (int i = 0; i < _count; i++)
            {
                Rigidbody rb = _parts[i].Body;
                if (paused) { vel[i] = rb.linearVelocity; ang[i] = rb.angularVelocity; rb.isKinematic = true; }
                else { rb.isKinematic = false; rb.linearVelocity = vel[i]; rb.angularVelocity = ang[i]; }
            }
        }

        public int PartCount => _count;

        /// <summary>Parks the bodies and remembers the lying pose for <see cref="BlendTick"/>.</summary>
        public void Deactivate(float blendTime)
        {
            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] == null) return; // being destroyed (disconnect teardown)
                _capPos[i] = _bones[i].position; _capRot[i] = _bones[i].rotation;
            }
            Park();
            _blend = 0f;
            _blendTime = blendTime;
        }

        /// <summary>Call from LateUpdate (after the Animator): eases bones from the captured lying pose into whatever the animator produced.</summary>
        public void BlendTick(float dt)
        {
            if (!Blending) return;
            _blend += dt;
            float t = Mathf.Clamp01(_blend / _blendTime);
            t = t * t * (3f - 2f * t);
            Transform hips = _bones[_hipsIndex];
            for (int i = 0; i < _bones.Length; i++) _animRot[i] = _bones[i].rotation;
            _animHips = hips.position;
            // Pop-up hop: the hips rise from the ground along an overshoot so the get-up reads as a spring.
            Vector3 hipsPos = Vector3.Lerp(_capPos[_hipsIndex], _animHips, t);
            hips.position = hipsPos;
            for (int i = 0; i < _bones.Length; i++) _bones[i].rotation = Quaternion.Slerp(_capRot[i], _animRot[i], t);
        }

        /// <summary>Which way (yaw, degrees) the lying body faces, for standing up again; <paramref name="fallback"/> if it cannot tell.</summary>
        public float FacingYaw(float fallback)
        {
            Vector3 r = _legR.position - _legL.position;
            r.y = 0f;
            if (r.sqrMagnitude > 0.01f)
            {
                Vector3 f = Vector3.Cross(r.normalized, Vector3.up);
                return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            }

            Vector3 h = _head.position - Hips.position;
            h.y = 0f;
            return h.sqrMagnitude > 0.01f ? Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg : fallback;
        }

        public float PelvisSpeed => Pelvis != null ? Pelvis.linearVelocity.magnitude : 0f;
    }
}
