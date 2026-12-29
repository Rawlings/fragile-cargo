using System;
using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Build
{
    /// <summary>What a hand-placed piece is shaped like (drives its collider, art and which rules apply).</summary>
    public enum FreeShape : byte { Board, Log, Barrel, Tyre, Ramp, Pad, Sheet }

    /// <summary>
    /// A loose building piece the player carries and puts down by hand (plank, log, ramp, barrel, tyre, spring pad, tarp). No slots, no solver: it lands as a real rigid body
    /// and physics decides whether it holds. Strength is a bending limit (<see cref="BendCapacity"/>, N*m) checked against the weight on it and the
    /// span between the places it actually rests on (<see cref="FreePlaceMath.BendingMoment"/>). All tunables live here (BuildConfig asset).
    /// </summary>
    [Serializable]
    public sealed class FreePieceDef
    {
        public BuildKind Kind;
        public string Name;
        [Tooltip("Inventory item taken from the car's stock when the piece is put down.")]
        public string ItemId;
        [Tooltip("How many of the item one piece costs.")]
        [Min(1)] public int ItemCount = 1;
        [Min(0.5f)] public float Length = 3f;
        [Min(0.05f)] public float Width = 0.4f;
        [Min(0.02f)] public float Thickness = 0.06f;
        [Tooltip("Barrel / tyre / ramp / spring pad: the height (m).")]
        [Min(0.02f)] public float Height = 0.5f;
        [Tooltip("kg per cubic metre (wet pine ~ 600). Ignored when Mass Kg is set.")]
        public float Density = 600f;
        [Tooltip("Fixed mass (kg); 0 = density x volume.")]
        public float MassKg;
        [Tooltip("Bending moment (N*m) the piece takes before it snaps: weight on it x unsupported span / 4. 0 = cannot snap.")]
        public float BendCapacity = 6000f;
        [Range(0f, 1.5f)] public float Friction = 0.7f;
        [Tooltip("Physics-material bounciness (tyres, pads): things dropped on it rebound.")]
        [Range(0f, 1f)] public float Bounce;
        [Tooltip("Spring pad: anything heavy that lands on it is thrown up at this speed (m/s); 0 = none.")]
        [Min(0f)] public float LaunchSpeed;
        public bool Round;

        [Header("Staying put (hand-placed pieces settle and hold)")]
        [Tooltip("Rigidbody drag while it moves: high so a nudged board creeps to rest instead of skating.")]
        [Min(0f)] public float LinearDamping = 0.6f;
        [Tooltip("Rigidbody angular drag: high so it does not rock or spin on a wheel.")]
        [Min(0f)] public float AngularDamping = 3f;
        [Tooltip("Cap (m/s) on how fast overlapping colliders push it apart: no pop-out when a wheel lands on it.")]
        [Min(0.1f)] public float MaxDepenetrationSpeed = 1f;
        [Tooltip("Boards/ramps/pads go kinematic (rock solid) once lying still at least this level (up.y) on static ground.")]
        [Range(0.3f, 1f)] public float SeatMinUp = 0.85f;
        [Tooltip("Speed (m/s, rad/s) under which a piece counts as lying still.")]
        [Min(0.01f)] public float SeatMaxSpeed = 0.15f;
        [Tooltip("Seconds it must lie still before it is seated.")]
        [Min(0.1f)] public float SeatDelay = 0.5f;
        [Tooltip("Seated loose pieces (logs, barrels, tyres, tarps) are freed again by a collision harder than this impulse (N*s).")]
        [Min(100f)] public float WakeImpulse = 3500f;
        [Tooltip("Length (m) of the gentle approach wedge at each end of a board.")]
        [Min(0.2f)] public float LeadInLength = 0.8f;

        public FreeShape Shape => ShapeOf(Kind);

        public static FreeShape ShapeOf(BuildKind kind)
        {
            switch (kind)
            {
                case BuildKind.FreeLog: return FreeShape.Log;
                case BuildKind.FreeRamp: return FreeShape.Ramp;
                case BuildKind.FreeBarrel: return FreeShape.Barrel;
                case BuildKind.FreeTyre: return FreeShape.Tyre;
                case BuildKind.FreeSpring: return FreeShape.Pad;
                case BuildKind.FreeTarp: return FreeShape.Sheet;
                default: return FreeShape.Board;
            }
        }

        /// <summary>Planks, logs, ramps and sheets can be made shorter or longer when placed (Shift + wheel).</summary>
        public bool Scalable => Shape == FreeShape.Board || Shape == FreeShape.Log || Shape == FreeShape.Ramp || Shape == FreeShape.Sheet;

        /// <summary>Boards and logs snap under load (a bending limit); everything else is only hit-damaged.</summary>
        public bool Bends => BendCapacity > 0f && (Shape == FreeShape.Board || Shape == FreeShape.Log);

        /// <summary>Wood and sealed drums float (rafts, pontoons).</summary>
        public bool Floats => Shape == FreeShape.Log || Shape == FreeShape.Barrel || Shape == FreeShape.Board;

        /// <summary>Length (m) clamp when scaling: half to one and a half times the standard.</summary>
        public float ClampLength(float length) => Scalable ? Mathf.Clamp(length, Length * 0.5f, Length * 1.5f) : Length;

        /// <summary>The piece's bounding box in its own space (x = width, y = up, z = length / along the slope).</summary>
        public Vector3 LocalSize(float length)
        {
            switch (Shape)
            {
                case FreeShape.Log: return new Vector3(Width, Width, length);
                case FreeShape.Barrel: return new Vector3(Width, Height, Width);
                case FreeShape.Tyre: return new Vector3(Width, Height, Width);
                case FreeShape.Pad: return new Vector3(Width, Height, Width);
                case FreeShape.Ramp: return new Vector3(Width, Height, length);
                default: return new Vector3(Width, Thickness, length);
            }
        }

        public float MassFor(float length)
        {
            if (MassKg > 0f) return Mathf.Max(1f, MassKg * (Scalable ? length / Length : 1f));
            Vector3 s = LocalSize(length);
            float volume = Shape == FreeShape.Log ? Mathf.PI * 0.25f * Width * Width * length : Shape == FreeShape.Ramp ? 0.5f * s.x * s.y * s.z : s.x * s.y * s.z;
            return Mathf.Max(2f, volume * Density);
        }

        public float Mass => MassFor(Length);

        public static FreePieceDef[] Defaults() => new[]
        {
            new FreePieceDef { Kind = BuildKind.FreePlank, Name = "Plank", ItemId = BuildItems.Plank, Length = 3.0f, Width = 0.45f, Thickness = 0.07f, BendCapacity = 5500f },
            new FreePieceDef { Kind = BuildKind.FreeLongPlank, Name = "Long Plank", ItemId = BuildItems.LongPlank, Length = 8.0f, Width = 0.6f, Thickness = 0.1f, BendCapacity = 80000f },
            new FreePieceDef { Kind = BuildKind.FreeLog, Name = "Log", ItemId = BuildItems.Log, Length = 4.5f, Width = 0.55f, Thickness = 0.55f, BendCapacity = 26000f, Friction = 0.8f, Round = true },
            new FreePieceDef { Kind = BuildKind.FreeRamp, Name = "Ramp", ItemId = BuildItems.Plank, ItemCount = 4, Length = 3.2f, Width = 1.9f, Height = 0.85f, MassKg = 380f, BendCapacity = 0f, Friction = 0.9f },
            new FreePieceDef { Kind = BuildKind.FreeBarrel, Name = "Barrel", ItemId = BuildItems.Barrel, Length = 0.62f, Width = 0.62f, Height = 0.9f, MassKg = 45f, BendCapacity = 0f, Friction = 0.6f, Bounce = 0.1f },
            new FreePieceDef { Kind = BuildKind.FreeTyre, Name = "Tyre", ItemId = BuildItems.Tyre, Length = 0.78f, Width = 0.78f, Height = 0.3f, MassKg = 14f, BendCapacity = 0f, Friction = 1.1f, Bounce = 0.6f },
            new FreePieceDef { Kind = BuildKind.FreeSpring, Name = "Spring", ItemId = BuildItems.Spring, Length = 1.5f, Width = 1.5f, Height = 0.4f, MassKg = 90f, BendCapacity = 0f, Friction = 0.9f, LaunchSpeed = 9f },
            new FreePieceDef { Kind = BuildKind.FreeTarp, Name = "Tarp", ItemId = BuildItems.Tarp, Length = 3.0f, Width = 2.4f, Thickness = 0.03f, MassKg = 4f, BendCapacity = 0f, Friction = 0.04f },
        };

        /// <summary>The generic definition the rest of the build code (hit points, width, name) reads.</summary>
        public BuildPieceDef AsPieceDef() => new BuildPieceDef
        {
            Kind = Kind, Name = Name, Hp = 100f, Width = Width, MaxSpan = Length, MinSpan = Length, LoadLimit = 1e9f,
            OverloadDamagePerSecond = 0f, ImpactDamagePerNs = 0f, ImpactFreeNs = 1e9f,
            Cost = new[] { new BuildCost(ItemId, ItemCount) }, FreeThickness = Round ? Width : Thickness,
        };

        public static bool IsFree(BuildKind kind) => kind >= BuildKind.FreePlank && kind <= BuildKind.FreeTarp;

        /// <summary>The visible (and, in the physics, collidable) parts of the piece at the given length.</summary>
        public void Generate(List<BuildPart> parts, float length)
        {
            parts.Clear();
            Vector3 s = LocalSize(length);
            var up = Quaternion.Euler(90f, 0f, 0f); // cylinders and tyres are built along Z: stand them up
            switch (Shape)
            {
                case FreeShape.Log:
                    parts.Add(Part(BuildPart.ShapeKind.Cylinder, BuildPart.MaterialKind.Log, new Vector3(Width, Width, length), Vector3.zero, Quaternion.identity, true));
                    break;
                case FreeShape.Barrel:
                    parts.Add(Part(BuildPart.ShapeKind.Cylinder, BuildPart.MaterialKind.Barrel, new Vector3(Width, Width, Height), Vector3.zero, up, true));
                    break;
                case FreeShape.Tyre:
                    parts.Add(Part(BuildPart.ShapeKind.Torus, BuildPart.MaterialKind.Rubber, new Vector3(Width, Width, Height), Vector3.zero, up, true));
                    break;
                case FreeShape.Ramp:
                    parts.Add(Part(BuildPart.ShapeKind.Wedge, BuildPart.MaterialKind.Plank, s, Vector3.zero, Quaternion.identity, true));
                    break;
                case FreeShape.Pad:
                {
                    float plate = 0.07f, coil = Height - 2f * plate;
                    parts.Add(Part(BuildPart.ShapeKind.Box, BuildPart.MaterialKind.Metal, new Vector3(Width, plate, Width), new Vector3(0f, -Height * 0.5f + plate * 0.5f, 0f), Quaternion.identity, false));
                    parts.Add(Part(BuildPart.ShapeKind.Box, BuildPart.MaterialKind.Plank, new Vector3(Width, plate, Width), new Vector3(0f, Height * 0.5f - plate * 0.5f, 0f), Quaternion.identity, false));
                    const int rings = 5;
                    for (int i = 0; i < rings; i++)
                    {
                        float y = -coil * 0.5f + (i + 0.5f) * coil / rings;
                        parts.Add(Part(BuildPart.ShapeKind.Torus, BuildPart.MaterialKind.Metal, new Vector3(Width * 0.55f, Width * 0.55f, coil / rings * 0.9f), new Vector3(0f, y, 0f), up, false));
                    }

                    parts.Add(Part(BuildPart.ShapeKind.Box, BuildPart.MaterialKind.Metal, s, Vector3.zero, Quaternion.identity, true, false)); // the collider: one solid slab
                    break;
                }
                default:
                    parts.Add(Part(BuildPart.ShapeKind.Box, Shape == FreeShape.Sheet ? BuildPart.MaterialKind.Tarp : BuildPart.MaterialKind.Plank, s, Vector3.zero, Quaternion.identity, true));
                    break;
            }
        }

        private static BuildPart Part(BuildPart.ShapeKind shape, BuildPart.MaterialKind material, Vector3 size, Vector3 centre, Quaternion rot, bool collide, bool render = true) => new BuildPart
        {
            Shape = shape, Material = material, Size = size, Center = centre, Rotation = rot, Collide = collide, Render = render,
        };
    }

    /// <summary>Pure numbers for hand placement (testable without the engine running).</summary>
    public static class FreePlaceMath
    {
        /// <summary>Peak bending moment (N*m) of a point load in the middle of an unsupported span (simply supported beam).</summary>
        public static float BendingMoment(float loadNewtons, float unsupportedSpan) => Mathf.Max(0f, loadNewtons) * Mathf.Max(0f, unsupportedSpan) * 0.25f;

        /// <summary>
        /// Where the carried piece is held: <paramref name="distance"/> metres along the view ray, orientation = view yaw plus the player's own
        /// yaw / pitch / roll offsets (degrees). Nothing here looks at the world: the player decides.
        /// </summary>
        public static void CarryPose(Vector3 eye, Vector3 viewForward, float viewYaw, float distance, float yawOffset, float pitch, float roll, out Vector3 position, out Quaternion rotation)
        {
            position = eye + viewForward * distance;
            rotation = Quaternion.Euler(0f, viewYaw + yawOffset, 0f) * Quaternion.Euler(pitch, 0f, roll);
        }

        /// <summary>
        /// Distance from a box's centre to its lowest point measured along <paramref name="normal"/> (so a piece resting on a surface with that normal
        /// sits exactly this far off it): sum of the half extents projected on the normal, for any orientation.
        /// </summary>
        public static float RestOffset(Quaternion rotation, Vector3 halfExtents, Vector3 normal)
        {
            Vector3 n = normal.normalized;
            return Mathf.Abs(Vector3.Dot(rotation * Vector3.right, n)) * halfExtents.x
                 + Mathf.Abs(Vector3.Dot(rotation * Vector3.up, n)) * halfExtents.y
                 + Mathf.Abs(Vector3.Dot(rotation * Vector3.forward, n)) * halfExtents.z;
        }

        /// <summary>The standing orientation for a piece set on a surface: yaw from the player, tilted to the surface normal when it is gentle (a ramp on a hillside), else upright.</summary>
        public static Quaternion Orient(float yawDegrees, float pitch, float roll, Vector3 surfaceNormal, bool alignToSurface)
        {
            Quaternion q = Quaternion.Euler(0f, yawDegrees, 0f);
            if (alignToSurface && surfaceNormal.y > 0.8f) q = Quaternion.FromToRotation(Vector3.up, surfaceNormal) * q;
            return q * Quaternion.Euler(pitch, 0f, roll);
        }
    }

    /// <summary>One thing a new piece can snap to: an existing piece's pose and half extents.</summary>
    public struct SnapTarget
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Half;
    }

    /// <summary>Piece-to-piece snapping (Valheim / Scrap Mechanic style): end to end (extends a span or a ramp) and side by side (widens a deck). Pure maths.</summary>
    public static class BuildSnap
    {
        /// <summary>
        /// Tries to snap a piece of half extents <paramref name="half"/> at (<paramref name="position"/>, <paramref name="rotation"/>) onto the closest face of any target within
        /// <paramref name="radius"/> metres. Turns the piece to the target's axes when it is within 30 degrees of them (multiples of 90), then butts it up to the face,
        /// centring it on the face when it is within 0.4 m. Returns true when it snapped.
        /// </summary>
        public static bool Snap(ref Vector3 position, ref Quaternion rotation, Vector3 half, IList<SnapTarget> targets, float radius)
        {
            float best = radius;
            Vector3 bestPos = position;
            Quaternion bestRot = rotation;
            bool found = false;
            for (int i = 0; i < targets.Count; i++)
            {
                SnapTarget t = targets[i];
                float yawDiff = Mathf.DeltaAngle(t.Rotation.eulerAngles.y, rotation.eulerAngles.y);
                float step = Mathf.Round(yawDiff / 90f) * 90f;
                if (Mathf.Abs(yawDiff - step) > 30f) continue;
                Quaternion q = Quaternion.AngleAxis(step - yawDiff, Vector3.up) * rotation;
                bool swap = Mathf.Abs(Mathf.Repeat(step, 180f) - 90f) < 1f;
                float hx = swap ? half.z : half.x, hz = swap ? half.x : half.z;
                Vector3 d = Quaternion.Inverse(t.Rotation) * (position - t.Position);
                float turn = Mathf.Abs(step - yawDiff);

                float gapZ = Mathf.Abs(d.z) - (t.Half.z + hz);
                if (Mathf.Abs(gapZ) < best && Mathf.Abs(d.x) < t.Half.x + hx && Mathf.Abs(d.y) < t.Half.y + half.y + 0.6f)
                {
                    Vector3 s = d;
                    s.z = Mathf.Sign(d.z) * (t.Half.z + hz);
                    if (Mathf.Abs(d.x) < 0.4f) s.x = 0f;
                    best = Mathf.Abs(gapZ) + turn * 0.002f;
                    bestPos = t.Position + t.Rotation * s;
                    bestRot = q;
                    found = true;
                }

                float gapX = Mathf.Abs(d.x) - (t.Half.x + hx);
                // A piece resting ON TOP of something tall (a plank over a barrel / log / tyre: seesaw, raft deck) must stay there, not be shoved to its side.
                bool onTopOfTall = t.Half.y > 0.15f && d.y > t.Half.y * 0.5f;
                if (!onTopOfTall && Mathf.Abs(gapX) < best && Mathf.Abs(d.z) < t.Half.z + hz && Mathf.Abs(d.y) < t.Half.y + half.y + 0.6f)
                {
                    Vector3 s = d;
                    s.x = Mathf.Sign(d.x) * (t.Half.x + hx + 0.01f);
                    if (Mathf.Abs(d.z) < 0.4f) s.z = 0f;
                    best = Mathf.Abs(gapX) + turn * 0.002f;
                    bestPos = t.Position + t.Rotation * s;
                    bestRot = q;
                    found = true;
                }
            }

            if (found) { position = bestPos; rotation = bestRot; }
            return found;
        }
    }
}