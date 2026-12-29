using System;
using UnityEngine;

namespace FragileCargo.Core.Build
{
    public struct BuildPlacementResult
    {
        public bool Valid;
        public string Reason;
        public BuildKind Kind;
        public int Variant;
        public Vector3 Position;
        public Quaternion Rotation;
        public float YawDegrees;
        /// <summary>Piece length (m), already quantised: what the host spawns.</summary>
        public float Length;
        /// <summary>Bridges: the bare gap between the banks (m).</summary>
        public float Span;
        /// <summary>Footprint half extents (m) in the piece's own frame (x across, z along).</summary>
        public Vector2 HalfExtents;
    }

    /// <summary>
    /// Works out where a piece ends up and whether it may go there: the same code runs for the green/red ghost on the client and for the host's
    /// decision (the client only says "this kind, from this point, facing this way"; the host re-solves and ignores anything else it claimed).
    /// </summary>
    public static class BuildPlacement
    {
        public const float StepMeters = 0.25f;
        public const float MaxScan = 16f;
        public const float MaxBridgePitch = 18f;
        /// <summary>A bank edge is where the ground falls this far (m) below the level the builder stands on.</summary>
        public const float EdgeDrop = 0.4f;

        private static readonly RaycastHit[] RayBuffer = new RaycastHit[24];
        private static readonly Collider[] OverlapBuffer = new Collider[16];

        /// <summary>Set by Networking: is a built piece already standing on this footprint? (centre, yawDegrees, halfWidth, halfLength)</summary>
        public static Func<Vector3, float, float, float, bool> Occupied;

        /// <summary>Set by Networking: true for colliders belonging to built pieces (so a new ramp does not block itself).</summary>
        public static Func<Collider, bool> IsPieceCollider;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Occupied = null;
            IsPieceCollider = null;
        }

        private static bool Counts(RaycastHit hit)
        {
            Collider c = hit.collider;
            if (c == null || c.isTrigger || c is CharacterController) return false;
            Rigidbody rb = c.attachedRigidbody;
            return rb == null || rb.isKinematic; // not a car, a crate, a loose barrel or a falling plank
        }

        /// <summary>Highest solid, static surface under (x, z) looking down from <paramref name="fromY"/>.</summary>
        public static bool GroundAt(float x, float z, float fromY, out float y)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(x, fromY, z), Vector3.down, RayBuffer, 120f, ~0, QueryTriggerInteraction.Ignore);
            y = float.NegativeInfinity;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                if (!Counts(RayBuffer[i])) continue;
                if (RayBuffer[i].point.y > y) y = RayBuffer[i].point.y;
                found = true;
            }

            return found;
        }

        public static BuildPlacementResult Solve(BuildConfig config, BuildKind kind, int variant, Vector3 origin, float yawDegrees)
        {
            var result = new BuildPlacementResult { Kind = kind, Variant = variant, YawDegrees = yawDegrees, Rotation = Quaternion.Euler(0f, yawDegrees, 0f), Position = origin };
            BuildPieceDef def = config != null ? config.Get(kind) : null;
            if (def == null) { result.Reason = "Unknown piece"; return result; }
            if (float.IsNaN(origin.x + origin.y + origin.z + yawDegrees)) { result.Reason = "Bad placement"; return result; }
            return BuildConfig.IsBridge(kind) ? SolveBridge(config, def, result, origin) : SolveGround(config, def, result, origin);
        }

        private static BuildPlacementResult SolveBridge(BuildConfig config, BuildPieceDef def, BuildPlacementResult r, Vector3 origin)
        {
            Vector3 dir = Quaternion.Euler(0f, r.YawDegrees, 0f) * Vector3.forward;
            float top = origin.y + 2.5f;
            if (!GroundAt(origin.x, origin.z, top, out float lastY)) { r.Reason = "Stand on solid ground at the gap"; return r; }

            // The near lip: the last point still within EdgeDrop of the highest ground seen so far on the way (a ravine wall is a slope, not a cliff,
            // so a per-step drop test never fires on the gorge); the far lip: the first point that is back up level with it.
            Vector3 edge1 = default;
            float edge1Y = lastY;
            bool gap = false;
            Vector3 prev = origin;
            float startY = lastY, topY = lastY;
            for (float d = StepMeters; d <= MaxScan; d += StepMeters)
            {
                Vector3 p = origin + dir * d;
                bool hit = GroundAt(p.x, p.z, Mathf.Max(top, lastY + 2.5f), out float y);
                if (!hit || y < topY - EdgeDrop || y < lastY - 0.9f) { edge1 = prev; edge1Y = lastY; gap = true; break; }
                lastY = y;
                topY = Mathf.Max(topY, y);
                prev = p;
            }

            if (!gap) { r.Reason = "No gap ahead: walk up to the edge"; return r; }
            if (Mathf.Abs(edge1Y - startY) > 4f) { r.Reason = "Stand level with the gap"; return r; }

            float maxReach = def.MaxSpan + 1.0f;
            bool far = false, dipped = false;
            Vector3 edge2 = default;
            float edge2Y = 0f;
            for (float d = StepMeters; d <= maxReach + 2f; d += StepMeters)
            {
                Vector3 p = edge1 + dir * d;
                bool hit = GroundAt(p.x, p.z, edge1Y + 3f, out float y);
                if (!hit || y < edge1Y - 1.5f) { dipped = true; continue; } // only ground beyond a real drop counts as the far bank
                if (dipped && y >= edge1Y - 0.45f && y <= edge1Y + 3f)
                {
                    edge2 = p;
                    edge2Y = y;
                    far = true;
                    break;
                }
            }

            if (!far) { r.Reason = "Gap too wide (max " + def.MaxSpan.ToString("0") + " m)"; return r; }
            float span = Vector3.Distance(edge1, edge2);
            r.Span = span;
            if (span > def.MaxSpan) { r.Reason = "Gap too wide: " + span.ToString("0.0") + " m (max " + def.MaxSpan.ToString("0") + " m)"; return r; }
            if (span < def.MinSpan) { r.Reason = "Too small to need a bridge"; return r; }

            // The far bank keeps climbing past the lip point: lift the far end so the deck runs up onto it instead of burying its tip (a car cannot climb a buried slab end).
            Vector3 beyond = edge2 + dir * def.Bearing;
            if (GroundAt(beyond.x, beyond.z, edge2Y + 3f, out float beyondY) && beyondY > edge2Y) edge2Y = Mathf.Min(beyondY, edge2Y + 1.2f);
            float rise = edge2Y - edge1Y;
            float pitch = Mathf.Atan2(rise, span) * Mathf.Rad2Deg;
            if (Mathf.Abs(pitch) > MaxBridgePitch) { r.Reason = "The banks are too uneven"; return r; }

            float length = BuildLayout.PieceLength(def, Mathf.Ceil((span + 2f * def.Bearing) * 4f) / 4f);
            r.Length = length;
            r.Rotation = Quaternion.Euler(-pitch, r.YawDegrees, 0f);
            r.Position = new Vector3((edge1.x + edge2.x) * 0.5f, (edge1Y + edge2Y) * 0.5f + 0.04f, (edge1.z + edge2.z) * 0.5f);
            r.HalfExtents = new Vector2(def.Width * 0.5f, length * 0.5f);
            if (Occupied != null && Occupied(r.Position, r.YawDegrees, r.HalfExtents.x, r.HalfExtents.y)) { r.Reason = "Something is already built here"; return r; }
            r.Valid = true;
            return r;
        }

        private static BuildPlacementResult SolveGround(BuildConfig config, BuildPieceDef def, BuildPlacementResult r, Vector3 origin)
        {
            float length = BuildLayout.PieceLength(def, def.MaxSpan);
            r.Length = length;
            float halfW = def.Width * 0.5f, halfL = length * 0.5f;
            r.HalfExtents = new Vector2(halfW, halfL);
            Quaternion yaw = Quaternion.Euler(0f, r.YawDegrees, 0f);
            Vector3 fwd = yaw * Vector3.forward, right = yaw * Vector3.right;
            float sum = 0f, min = float.PositiveInfinity, max = float.NegativeInfinity;
            int count = 0;
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = i == 4 ? origin : origin + right * ((i & 1) == 0 ? -halfW : halfW) + fwd * ((i & 2) == 0 ? -halfL : halfL);
                if (!GroundAt(p.x, p.z, origin.y + 3f, out float y)) { r.Reason = "No ground here"; return r; }
                sum += y;
                min = Mathf.Min(min, y);
                max = Mathf.Max(max, y);
                count++;
            }

            if (max - min > config.MaxFootprintRelief) { r.Reason = "Too uneven: find flatter ground"; return r; }
            r.Position = new Vector3(origin.x, sum / count - 0.02f, origin.z);
            if (Occupied != null && Occupied(r.Position, r.YawDegrees, halfW, halfL)) { r.Reason = "Something is already built here"; return r; }

            // Cars, crates, trees and rocks block it (anything above ankle height); the ground itself and people do not.
            float height = Mathf.Max(0.5f, BuildLayout.Height(def, r.Variant, length));
            Vector3 boxCenter = r.Position + Vector3.up * (0.5f + (height - 0.3f) * 0.5f);
            Vector3 half = new Vector3(halfW * 0.9f, Mathf.Max(0.1f, (height - 0.3f) * 0.5f), halfL * 0.9f);
            int n = Physics.OverlapBoxNonAlloc(boxCenter, half, OverlapBuffer, yaw, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = OverlapBuffer[i];
                if (c == null || c is TerrainCollider || c is CharacterController) continue;
                if (IsPieceCollider != null && IsPieceCollider(c)) continue;
                r.Reason = "Something is in the way";
                return r;
            }

            r.Valid = true;
            return r;
        }

        /// <summary>Do two oriented footprints (centre, yaw deg, half width, half length) overlap by more than a hand's width? Separating-axis test in the plane.</summary>
        public static bool FootprintsOverlap(Vector3 ca, float yawA, Vector2 ha, Vector3 cb, float yawB, Vector2 hb, float shrink = 0.15f)
        {
            Vector2 a = new Vector2(ca.x, ca.z), b = new Vector2(cb.x, cb.z);
            ha -= Vector2.one * shrink;
            hb -= Vector2.one * shrink;
            Vector2[] axes = { Axis(yawA), Perp(Axis(yawA)), Axis(yawB), Perp(Axis(yawB)) };
            Vector2 d = b - a;
            for (int i = 0; i < 4; i++)
            {
                Vector2 ax = axes[i];
                float ra = Radius(ha, yawA, ax), rb = Radius(hb, yawB, ax);
                if (Mathf.Abs(Vector2.Dot(d, ax)) > ra + rb) return false;
            }

            return true;
        }

        private static Vector2 Axis(float yawDeg)
        {
            float r = yawDeg * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(r), Mathf.Cos(r)); // forward in (x, z)
        }

        private static Vector2 Perp(Vector2 v) => new Vector2(v.y, -v.x);

        private static float Radius(Vector2 half, float yawDeg, Vector2 axis)
        {
            Vector2 f = Axis(yawDeg), rgt = Perp(f);
            return half.y * Mathf.Abs(Vector2.Dot(f, axis)) + half.x * Mathf.Abs(Vector2.Dot(rgt, axis));
        }
    }
}
