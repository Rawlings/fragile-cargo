using UnityEngine;

namespace FragileCargo.Core.Build
{
    /// <summary>
    /// The physical body of a hand-placed piece (rigidbody settings, board colliders with lead-in wedges, the "has it come to rest" rule) in plain Unity,
    /// so the networked piece and the EditMode drive-over test build exactly the same thing. All numbers come from <see cref="FreePieceDef"/>.
    /// </summary>
    public static class FreeBodyKit
    {
        public static void ApplyBody(Rigidbody body, FreePieceDef f, float length)
        {
            body.mass = f.MassFor(length);
            body.linearDamping = f.LinearDamping;
            body.angularDamping = f.AngularDamping;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.sleepThreshold = 0.05f;
            body.maxDepenetrationVelocity = f.MaxDepenetrationSpeed; // a wheel / bumper overlapping the piece resolves slowly instead of launching it
            body.maxAngularVelocity = 7f;
        }

        /// <summary>Tilt (up.y) below which a piece is not "level enough" to seat. Logs, barrels and tyres are stable on their side, so they have no limit.</summary>
        public static float MinUp(FreePieceDef f, bool fixedKind) => fixedKind ? 0.6f : (f.Shape == FreeShape.Log || f.Shape == FreeShape.Barrel || f.Shape == FreeShape.Tyre) ? -1f : f.SeatMinUp;

        public static PhysicsMaterial Material(FreePieceDef f, string name) => new PhysicsMaterial(name)
        {
            dynamicFriction = f.Friction, staticFriction = f.Friction + 0.1f, bounciness = f.Bounce,
            bounceCombine = f.Bounce > 0.3f ? PhysicsMaterialCombine.Maximum : PhysicsMaterialCombine.Average,
            frictionCombine = f.Friction < 0.1f ? PhysicsMaterialCombine.Minimum : PhysicsMaterialCombine.Average,
        };

        /// <summary>The collider of any hand-placed kind (boards get their lead-in wedges); also sets its physics material.</summary>
        public static Collider BuildCollider(Transform colliderRoot, GameObject holder, FreePieceDef f, float length)
        {
            Vector3 size = f.LocalSize(length);
            Collider col;
            switch (f.Shape)
            {
                case FreeShape.Log:
                {
                    var cap = holder.AddComponent<CapsuleCollider>();
                    cap.direction = 2;
                    cap.radius = f.Width * 0.5f;
                    cap.height = length;
                    col = cap;
                    break;
                }
                case FreeShape.Barrel:
                case FreeShape.Tyre:
                    col = Convex(holder, FreeColliderMesh.Cylinder(f.Width * 0.5f, f.Height, f.Shape == FreeShape.Barrel ? 16 : 14));
                    break;
                case FreeShape.Ramp:
                    col = Convex(holder, FreeColliderMesh.Wedge(size));
                    break;
                case FreeShape.Board:
                    col = BuildBoard(colliderRoot, holder, f, length);
                    break;
                default: // Pad, Sheet
                    col = holder.AddComponent<BoxCollider>();
                    ((BoxCollider)col).size = size;
                    break;
            }

            col.sharedMaterial = Material(f, "FreePiece");
            return col;
        }

        private static Collider Convex(GameObject go, Mesh mesh)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.convex = true;
            mc.sharedMesh = mesh;
            return mc;
        }

        /// <summary>A board: one box plus a gentle wedge at each end (a thin tilted box from the bottom edge up to the top face), so a tyre meets a ramp, not a wall.</summary>
        public static Collider BuildBoard(Transform colliderRoot, GameObject boxHolder, FreePieceDef f, float length)
        {
            Vector3 size = f.LocalSize(length);
            var box = boxHolder.AddComponent<BoxCollider>();
            box.size = size;
            float rampLen = Mathf.Max(0.2f, f.LeadInLength);
            float ang = Mathf.Atan2(f.Thickness, rampLen) * Mathf.Rad2Deg;
            for (int i = 0; i < 2; i++)
            {
                float end = i == 0 ? -1f : 1f;
                var rg = new GameObject("ramp");
                rg.transform.SetParent(colliderRoot, false);
                rg.transform.localPosition = new Vector3(0f, 0f, end * (length * 0.5f + rampLen * 0.5f - 0.02f));
                rg.transform.localRotation = Quaternion.Euler(end * ang, 0f, 0f);
                var rb = rg.AddComponent<BoxCollider>();
                rb.size = new Vector3(f.Width, 0.03f, rampLen);
                rb.sharedMaterial = Material(f, "FreePieceRamp");
            }

            return box;
        }

        /// <summary>
        /// True once a board lies still enough, tilted no more than <see cref="FreePieceDef.SeatMinUp"/> allows, resting on static ground and on nothing that moves
        /// (a barrel or log under it means seesaw / raft: never seat). One supported probe is enough: uneven ground rarely touches both ends, and a seated board
        /// that is kinematic cannot be shoved, rocked or thrown by a wheel. Bending / snapping is judged elsewhere.
        /// </summary>
        public static bool RestingOnStatic(Transform t, Rigidbody body, FreePieceDef f, float length, bool fixedKind)
        {
            if (t.up.y < MinUp(f, fixedKind)) return false;
            if (body.linearVelocity.sqrMagnitude > f.SeatMaxSpeed * f.SeatMaxSpeed || body.angularVelocity.sqrMagnitude > f.SeatMaxSpeed * f.SeatMaxSpeed) return false;
            float below = (f.Shape == FreeShape.Log ? f.Width : f.LocalSize(length).y) * 0.5f - 0.03f; // probe starts 3 cm INSIDE the piece
            if (fixedKind)
                return Physics.Raycast(t.TransformPoint(0f, -below, 0f), -t.up, out RaycastHit h, 0.2f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(t);
            int hits = 0;
            float inset = Mathf.Min(0.4f, length * 0.3f);
            for (int i = 0; i < 3; i++)
            {
                float z = i == 0 ? -length * 0.5f + inset : i == 1 ? length * 0.5f - inset : 0f;
                if (!Physics.Raycast(t.TransformPoint(0f, -below, z), -t.up, out RaycastHit hit, 0.2f, ~0, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(t)) continue;
                if (hit.rigidbody != null) return false;
                hits++;
            }

            return hits >= 1;
        }
    }
}
