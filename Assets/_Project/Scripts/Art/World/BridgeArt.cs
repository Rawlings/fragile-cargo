using System;
using System.Collections.Generic;
using UnityEngine;
using FragileCargo.Core;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Builds a rickety jungle bridge mesh from boxes and prisms with real (tiled) wood textures (called by the scene builder, which bakes the result as a
    /// mesh asset so it shows in stills too). Local frame: z runs along the travel direction, x across, y up, origin at the bridge centre at deck level.
    /// Visual only: the colliders are made by the scene builder. GapHalf &gt; 0 = broken bridge (the middle of the deck is missing, ragged edges, boards hang
    /// down). Suspension = a rope-and-plank suspension bridge (towers, sagging main cables, hanger ropes) with no trestles: the gorge set piece.
    /// </summary>
    public static class BridgeArt
    {
        public struct Spec
        {
            public float Length, DeckWidth, DeckTop, GapHalf, BedDepth;
            public bool Suspension;
            public int Seed;
            /// <summary>Optional: local (x, z) -> local y of the real ground; the suspension back-stays land and footing there (else the deck line).</summary>
            public System.Func<float, float, float> GroundY;
        }
        private static System.Func<float, float, float> _groundY;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _groundY = null;

        private const float Tile = 1.1f;
        private static float RailH => RouteClearance.RailHeight;   // hand rails / posts: tall enough to read against the bus (was 1.05 m beside a 4.7 m minibus)

        /// <summary>Submesh 0 = planks, submesh 1 = logs/ropes, submesh 2 = iron (bolts, washers), 3 = freshly splintered wood (broken bridges only).</summary>
        public static Mesh Build(Spec spec)
        {
            float _length = spec.Length, _deckWidth = spec.DeckWidth, _deckTop = spec.DeckTop, _gapHalf = spec.GapHalf, _bedY = _deckTop - spec.BedDepth;
            bool suspension = spec.Suspension;
            _groundY = spec.GroundY;
            var rng = new System.Random(spec.Seed);
            var planks = new MeshBuf();
            var logs = new MeshBuf();
            var iron = new MeshBuf();
            var fresh = new MeshBuf();
            float hl = _length * 0.5f, hw = _deckWidth * 0.5f, top = _deckTop;
            bool broken = _gapHalf > 0f;
            var pieces = new List<Vector2>();
            if (broken) { pieces.Add(new Vector2(-hl, -_gapHalf)); pieces.Add(new Vector2(_gapHalf, hl)); }
            else pieces.Add(new Vector2(-hl, hl));

            for (int pi = 0; pi < pieces.Count; pi++)
            {
                float z0 = pieces[pi].x, z1 = pieces[pi].y, len = z1 - z0, zc = (z0 + z1) * 0.5f;
                planks.Box(new Vector3(0f, top - 0.08f, zc), new Vector3(_deckWidth, 0.16f, len), Quaternion.identity, 0, Tile);
                // Raised and slightly twisted boards on top: a deck that was nailed together by hand.
                int boards = Mathf.RoundToInt(len / 0.7f);
                for (int b = 0; b < boards; b++)
                {
                    float z = z0 + 0.3f + (len - 0.6f) * (b + (float)rng.NextDouble() * 0.6f) / boards;
                    float width = (float)(0.2 + rng.NextDouble() * 0.1);
                    Quaternion tilt = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 3f, (float)(rng.NextDouble() - 0.5) * 3f, (float)(rng.NextDouble() - 0.5) * 2f);
                    planks.Box(new Vector3((float)(rng.NextDouble() - 0.5) * 0.3f, top + 0.012f, z), new Vector3(_deckWidth - 0.1f, 0.024f, width), tilt, 0, Tile);
                }

                // Three stringer logs under the deck; at a broken edge they end ragged and uneven.
                for (int s = 0; s < 3; s++)
                {
                    float x = (s - 1) * (hw - 0.45f);
                    float a = z0 - (z0 <= -hl + 0.01f ? 1.2f : 0f);
                    float b = z1 + (z1 >= hl - 0.01f ? 1.2f : 0f);
                    if (broken && pi == 0) b += 0.15f + (float)rng.NextDouble() * 0.5f;
                    if (broken && pi == 1) a -= 0.15f + (float)rng.NextDouble() * 0.2f - (s == 1 ? 1.0f : 0f);
                    logs.Prism(new Vector3(x, top - 0.34f, a), new Vector3(x, top - 0.34f, b), 0.17f, 8);
                }

                // Trestles: a pair of leaning posts with a cross beam and a brace, down to the creek bed.
                int bents = suspension ? 0 : Mathf.Max(2, Mathf.RoundToInt(len / 3.4f));
                for (int k = 0; k < bents; k++)
                {
                    float z = Mathf.Lerp(z0 + 0.5f, z1 - 0.5f, bents == 1 ? 0.5f : k / (float)(bents - 1));
                    float xo = hw - 0.55f;
                    float lean = (float)(rng.NextDouble() - 0.5) * 0.25f;
                    float yTop = top - 0.62f;
                    logs.Prism(new Vector3(-xo - lean, _bedY, z), new Vector3(-xo, yTop, z), 0.21f, 7);
                    logs.Prism(new Vector3(xo + lean, _bedY, z), new Vector3(xo, yTop, z), 0.21f, 7);
                    logs.Prism(new Vector3(-xo - 0.3f, yTop - 0.1f, z + 0.02f), new Vector3(xo + 0.3f, yTop - 0.1f, z + 0.02f), 0.13f, 6);
                    logs.Prism(new Vector3(-xo - lean * 2f, yTop - 1.7f, z + 0.12f), new Vector3(xo, yTop - 0.15f, z + 0.12f), 0.08f, 6);
                }

                // Hand rails: leaning posts and two rope-like rails that sag between them.
                int posts = suspension ? 0 : Mathf.Max(2, Mathf.RoundToInt(len / 2.2f) + 1);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (hw - 0.14f);
                    Vector3 prev = default;
                    bool havePrev = false;
                    for (int p = 0; p < posts; p++)
                    {
                        float z = Mathf.Lerp(z0 + 0.18f, z1 - 0.18f, p / (float)(posts - 1));
                        float lean = (float)(rng.NextDouble() - 0.5) * 0.18f;
                        Vector3 foot = new Vector3(x, top, z), head = new Vector3(x + lean, top + RailH - (float)rng.NextDouble() * 0.12f, z);
                        logs.Prism(foot, head, 0.075f * Mathf.Sqrt(RailH), 6);
                        if (havePrev && !(broken && pi == 0 && p == posts - 1 && side > 0)) // a missing rail span at one broken edge
                        {
                            for (int r = 0; r < 2; r++)
                            {
                                float h = r == 0 ? 0.5f : 0.93f;   // fraction of the post height
                                Vector3 a = new Vector3(prev.x, top + h * (prev.y - top), prev.z);
                                Vector3 bb = new Vector3(head.x, top + h * (head.y - top) - 0.03f, head.z);
                                logs.Prism(a, bb, 0.035f, 5);
                            }
                        }

                        prev = head;
                        havePrev = true;
                    }
                }
            }

            if (broken) TornEdges(planks, logs, fresh, rng, _deckWidth, hw, top, _gapHalf);

            if (broken) TimberAbutments(logs, iron, hw, top, _gapHalf);

            if (suspension) Suspension(logs, rng, hl, hw, top, _gapHalf);

            var mesh = new Mesh { name = "BridgeArt" };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            planks.Flush(v, n, uv, out int[] t0);
            int baseLogs = v.Count;
            logs.Flush(v, n, uv, out int[] t1);
            for (int i = 0; i < t1.Length; i++) t1[i] += baseLogs;
            int baseIron = v.Count;
            iron.Flush(v, n, uv, out int[] t2);
            for (int i = 0; i < t2.Length; i++) t2[i] += baseIron;
            int baseFresh = v.Count;
            fresh.Flush(v, n, uv, out int[] t3);
            for (int i = 0; i < t3.Length; i++) t3[i] += baseFresh;
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 4;
            mesh.SetTriangles(t0, 0); mesh.SetTriangles(t1, 1); mesh.SetTriangles(t2, 2); mesh.SetTriangles(t3, 3);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// The "this snapped" read at both lips: every deck board ends at its own ragged length with pale splinters, a few individual boards dangle from the
        /// underside at odd angles, and frayed ropes trail from the rail lines. Nothing sticks up above the deck.
        /// </summary>
        private static void TornEdges(MeshBuf planks, MeshBuf logs, MeshBuf fresh, System.Random rng, float deckWidth, float hw, float top, float gapHalf)
        {
            float R() => (float)rng.NextDouble();
            for (int e = -1; e <= 1; e += 2)
            {
                float edge = e * gapHalf, x = -deckWidth * 0.5f;
                while (x < deckWidth * 0.5f - 0.1f)
                {
                    float w = Mathf.Min(0.28f + R() * 0.3f, deckWidth * 0.5f - x);
                    float len = R() < 0.3f ? 0.05f + R() * 0.1f : 0.2f + R() * 0.5f;
                    var q = Quaternion.Euler(-e * (3f + R() * 14f), (R() - 0.5f) * 8f, (R() - 0.5f) * 8f);
                    Vector3 root = new Vector3(x + w * 0.5f, top - 0.07f, edge), dir = q * new Vector3(0f, 0f, -e);
                    planks.Box(root + dir * (len * 0.5f - 0.05f), new Vector3(w - 0.04f, 0.13f, len + 0.1f), q, 2, Tile);
                    for (int sp = 0; sp < 3; sp++) // splinters: tapering pale slivers of fresh wood off the broken end
                    {
                        float sl = 0.08f + R() * 0.26f, sw = (w - 0.06f) / 3f;
                        Vector3 at = root + dir * len + new Vector3((sp - 1) * sw, (R() - 0.5f) * 0.08f, 0f);
                        var qs = q * Quaternion.Euler((R() - 0.5f) * 16f, (R() - 0.5f) * 14f, 0f);
                        fresh.Box(at + qs * new Vector3(0f, 0f, -e * sl * 0.2f), new Vector3(sw * 0.7f, 0.07f, sl * 0.4f), qs, 2, Tile);
                        fresh.Box(at + qs * new Vector3(0f, 0f, -e * sl * 0.6f), new Vector3(sw * 0.3f, 0.04f, sl * 0.5f), qs, 2, Tile);
                    }

                    x += w;
                }

                for (int h = 0; h < 6; h++) // boards hanging by one nail
                {
                    float bx = Mathf.Lerp(-hw + 0.5f, hw - 0.5f, (h + R() * 0.7f) / 6f), len = 0.6f + R() * R() * 2.2f;
                    float tilt = (8f + R() * 30f) * Mathf.Deg2Rad;
                    Vector3 d = new Vector3((R() - 0.5f) * 0.5f, -Mathf.Cos(tilt), -e * Mathf.Sin(tilt)).normalized;
                    var q = Quaternion.LookRotation(d, Vector3.Cross(Vector3.right, d));
                    Vector3 pivot = new Vector3(bx, top - 0.2f, edge);
                    planks.Box(pivot + d * (len * 0.5f), new Vector3(0.2f + R() * 0.14f, 0.05f, len), q, 2, Tile);
                    fresh.Box(pivot + d * (len + 0.07f), new Vector3(0.07f, 0.035f, 0.16f), q, 2, Tile);
                }

                for (int side = -1; side <= 1; side += 2)
                    DanglingCable(logs, rng, new Vector3(side * (hw - 0.14f), top + 0.55f, e * (gapHalf + 0.25f)), -e * 0.5f, 0.05f, (gapHalf > 2f ? 6.5f : 4.5f) + R());
            }
        }

        /// <summary>The torn stubs of a broken bridge rest on timber abutments: a pair of posts under each stub end, X cross-bracing, a ledger and raking struts to the stringers, all held with iron bolts and washers.</summary>
        private static void TimberAbutments(MeshBuf logs, MeshBuf iron, float hw, float top, float gapHalf)
        {
            float xo = hw - 0.7f;
            for (int e = -1; e <= 1; e += 2)
            {
                float z = e * (gapHalf + 1.1f);
                float yLow = top - 6.4f;
                foreach (float sx in new[] { -1f, 1f })
                {
                    logs.Prism(new Vector3(sx * (xo + 0.15f), yLow, z), new Vector3(sx * xo, top - 0.35f, z), 0.2f, 8);
                    // raking strut from the post back to the stringer under the deck, bolted at both ends
                    Vector3 a = new Vector3(sx * xo, top - 3.6f, z), b = new Vector3(sx * (xo - 0.2f), top - 0.75f, z + e * 2.3f);
                    logs.Prism(a, b, 0.1f, 6);
                    Bolt(iron, a, Vector3.right * sx); Bolt(iron, b, Vector3.right * sx);
                }

                Vector3 p0 = new Vector3(-xo, top - 1.3f, z), p1 = new Vector3(xo, top - 4.6f, z), p2 = new Vector3(xo, top - 1.3f, z), p3 = new Vector3(-xo, top - 4.6f, z);
                logs.Prism(p0, p1, 0.09f, 6); logs.Prism(p2, p3, 0.09f, 6);
                logs.Prism(new Vector3(-xo - 0.2f, top - 4.7f, z), new Vector3(xo + 0.2f, top - 4.7f, z), 0.13f, 7);
                logs.Prism(new Vector3(-xo - 0.2f, top - 1.15f, z), new Vector3(xo + 0.2f, top - 1.15f, z), 0.13f, 7);
                foreach (Vector3 q in new[] { p0, p1, p2, p3 }) Bolt(iron, q, Vector3.forward * e);
                Bolt(iron, new Vector3(0f, top - 2.95f, z), Vector3.forward * e);
                foreach (float sx in new[] { -1f, 1f }) { Bolt(iron, new Vector3(sx * xo, top - 1.15f, z), Vector3.forward * e); Bolt(iron, new Vector3(sx * xo, top - 4.7f, z), Vector3.forward * e); }
            }
        }

        /// <summary>A bolt head with a washer, standing proud of a timber face (dir = outward normal).</summary>
        private static void Bolt(MeshBuf iron, Vector3 at, Vector3 dir)
        {
            iron.Prism(at + dir * 0.06f, at + dir * 0.11f, 0.11f, 8);   // washer
            iron.Prism(at + dir * 0.11f, at + dir * 0.19f, 0.06f, 6);   // head
        }

        /// <summary>Rope-and-plank suspension: two timber towers at each end, main cables sagging to rail height at mid span, hanger ropes down to the deck edge and two rope rails.</summary>
        private static float AnchorY(float x, float z, float top) => _groundY != null ? _groundY(x, z) + 0.1f : top - 0.1f;

        private static void Suspension(MeshBuf logs, System.Random rng, float hl, float hw, float top, float gapHalf)
        {
            bool wrecked = gapHalf > 0f;
            float snapZ = gapHalf + 1.8f;   // wreck: main cables snap here and hang from the tower side
            float towerZ = hl - 3.2f, towerH = Mathf.Max(5.2f, RouteClearance.MinClearHeight + 0.35f + 0.17f + 0.3f), sag = 1.5f, cx = hw - 0.12f;
            float anchorZ = hl + 5f;
            for (int end = -1; end <= 1; end += 2)
            {
                float tz = end * towerZ;
                for (int side = -1; side <= 1; side += 2)
                {
                    float xo = side * (hw + 0.1f);
                    logs.Prism(new Vector3(xo + side * 0.25f, top - 0.9f, tz - 0.25f), new Vector3(xo, top + towerH, tz - 0.1f), 0.24f, 8);
                    logs.Prism(new Vector3(xo + side * 0.25f, top - 0.9f, tz + 0.25f), new Vector3(xo, top + towerH, tz + 0.1f), 0.24f, 8);
                    logs.Prism(new Vector3(xo, top + 1.4f, tz - 0.3f), new Vector3(xo, top + 1.4f, tz + 0.3f), 0.1f, 6);
                }

                logs.Prism(new Vector3(-hw - 0.45f, top + towerH - 0.35f, tz), new Vector3(hw + 0.45f, top + towerH - 0.35f, tz), 0.17f, 7);
                // knee braces at the corners only (an X across the deck would hang in the bus's lane)
                logs.Prism(new Vector3(-hw - 0.2f, top + towerH - 2.6f, tz), new Vector3(-hw + 1.4f, top + towerH - 0.4f, tz), 0.09f, 6);
                logs.Prism(new Vector3(hw + 0.2f, top + towerH - 2.6f, tz), new Vector3(hw - 1.4f, top + towerH - 0.4f, tz), 0.09f, 6);
            }

            for (int end = -1; end <= 1; end += 2) // back-stay footings: a buried log deadman + stake at the real ground under each cable end
                for (int side = -1; side <= 1; side += 2)
                {
                    float ay = AnchorY(side * cx, end * anchorZ, top);
                    logs.Prism(new Vector3(side * cx, ay + 0.15f, end * anchorZ), new Vector3(side * cx, ay - 0.8f, end * anchorZ), 0.14f, 6);
                    logs.Prism(new Vector3(side * cx - 0.5f, ay - 0.1f, end * anchorZ), new Vector3(side * cx + 0.5f, ay - 0.1f, end * anchorZ), 0.16f, 6);
                }

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * cx;
                // main cable: anchor (ground, behind tower) -> tower top -> parabola down to rail height at mid span -> tower top -> anchor
                int seg = 28;
                Vector3 prev = default;
                bool snapped = false;
                for (int i = 0; i <= seg; i++)
                {
                    float u = i / (float)seg;                                     // 0..1 over the whole run
                    float z = Mathf.Lerp(-anchorZ, anchorZ, u);
                    float y;
                    if (Mathf.Abs(z) >= towerZ) y = Mathf.Lerp(top + towerH, AnchorY(x, Mathf.Sign(z) * anchorZ, top), (Mathf.Abs(z) - towerZ) / (anchorZ - towerZ));
                    else y = Mathf.Lerp(top + towerH - sag - 2.4f, top + towerH, Mathf.Pow(Mathf.Abs(z) / towerZ, 2f));
                    var p = new Vector3(Mathf.Lerp(side * (hw + 0.1f), x, Mathf.Clamp01(1f - Mathf.Abs(z) / towerZ)), y, z);
                    if (wrecked && Mathf.Abs(z) < snapZ)
                    {
                        if (!snapped) { snapped = true; DanglingCable(logs, rng, prev, -Mathf.Sign(prev.z), 0.06f, 3.6f); }
                        continue;
                    }

                    if (wrecked && snapped) { snapped = false; prev = p; DanglingCable(logs, rng, p, -1f * Mathf.Sign(p.z), 0.06f, 4.2f); continue; }
                    if (i > 0) logs.Prism(prev, p, 0.06f, 6);
                    prev = p;
                }

                // hanger ropes + two rope rails + a post at each hanger
                int nh = Mathf.FloorToInt(towerZ * 2f / 1.8f);
                Vector3 prevTop = default, prevMid = default;
                bool hasPrev = false;
                for (int i = 0; i <= nh; i++)
                {
                    float z = Mathf.Lerp(-towerZ, towerZ, i / (float)nh);
                    float cy = Mathf.Lerp(top + towerH - sag - 2.4f, top + towerH, Mathf.Pow(Mathf.Abs(z) / towerZ, 2f));
                    float lean = (float)(rng.NextDouble() - 0.5) * 0.06f;
                    if (wrecked && Mathf.Abs(z) < gapHalf + 0.4f) { prevMid = prevTop = default; hasPrev = false; continue; } // no deck here: no posts, rails or hangers
                    if (wrecked && Mathf.Abs(z) < snapZ) logs.Prism(new Vector3(x + lean, top, z), new Vector3(x, top + 1.4f, z), 0.025f, 4);   // hanger whose cable is gone
                    else logs.Prism(new Vector3(x + lean, top, z), new Vector3(x, cy, z), 0.025f, 4);
                    if (wrecked && hasPrev && Mathf.Sign(prevMid.z) != Mathf.Sign(z)) hasPrev = false;
                    var low = new Vector3(x, top + 0.48f * RailH, z);
                    var high = new Vector3(x, top + 0.95f * RailH, z);
                    if (hasPrev) { logs.Prism(prevMid, low, 0.04f, 5); logs.Prism(prevTop, high, 0.04f, 5); }
                    else if (wrecked && i > 0) { DanglingCable(logs, rng, low, -Mathf.Sign(z), 0.04f, 1.2f); DanglingCable(logs, rng, high, -Mathf.Sign(z), 0.04f, 1.6f); }
                    prevMid = low; prevTop = high; hasPrev = true;
                    logs.Prism(new Vector3(x, top, z), new Vector3(x, top + RailH, z), 0.07f, 6);
                }
            }

            // cross beams under the deck every 3 m, strung on the cables by ropes
            for (float z = -towerZ; z <= towerZ + 0.01f; z += 3f)
                if (!wrecked || Mathf.Abs(z) > gapHalf + 0.3f) logs.Prism(new Vector3(-hw - 0.2f, top - 0.5f, z), new Vector3(hw + 0.2f, top - 0.5f, z), 0.11f, 6);
        }

        /// <summary>A snapped rope/cable end hanging from <paramref name="from"/>: falls toward the gap (dir = sign of z to travel along) in a few sagging segments.</summary>
        private static void DanglingCable(MeshBuf logs, System.Random rng, Vector3 from, float dirZ, float radius, float drop)
        {
            Vector3 p = from;
            int n = 4;
            for (int k = 1; k <= n; k++)
            {
                float u = k / (float)n;
                Vector3 q = new Vector3(from.x + (float)(rng.NextDouble() - 0.5) * 0.15f, from.y - drop * u * (0.6f + 0.4f * u), from.z + dirZ * 0.9f * Mathf.Sin(u * 1.2f));
                logs.Prism(p, q, radius, 5);
                p = q;
            }
        }

        /// <summary>
        /// "Bridge out" dressing for one approach side (side = -1 near, +1 far), no colliders and no signs: a lashed lantern post with red rags on each lip corner
        /// (this is where you stand and build), a low crossed-timber rail closing the side strip outside the lane, and a rag-tied stake on each verge 11 m back.
        /// The verge parts are named Pole / SignRag so the builder can seat them on the real ground. Local frame as <see cref="Build"/>.
        /// </summary>
        public static GameObject BuildWarning(Transform parent, float side, float gapHalf, float deckWidth, float deckTop, Material wood, Material rag, Func<GameObject> makeLantern = null)
        {
            var root = new GameObject(side < 0f ? "HazardWarning_Near" : "HazardWarning_Far");
            root.transform.SetParent(parent, false);
            float hw = deckWidth * 0.5f;
            float zLip = side * (gapHalf + 0.55f), zBack = side * (gapHalf + 11f);
            float lane = RouteClearance.MinClearWidth * 0.5f + 0.1f; // half-width of the open lane: the whole bus envelope + margins fits
            var rng = new System.Random(side < 0f ? 5 : 9);

            void Rag(string name, Vector3 at, float len, float yaw, float lean) { } // owner rule: no flags / rag markers on the rails (kept as a no-op so the call sites stay)
            void Pole(string name, Vector3 from, Vector3 to, float r) =>
                Part(root.transform, PrimitiveType.Cylinder, name, (from + to) * 0.5f, new Vector3(r * 2f, Vector3.Distance(from, to) * 0.5f, r * 2f), Quaternion.FromToRotation(Vector3.up, to - from), wood);

            foreach (float w in new[] { -1f, 1f })
            {
                float xPost = w * Mathf.Max(lane + 0.2f, hw - 0.42f);
                Vector3 foot = new Vector3(xPost, deckTop, zLip), head = new Vector3(xPost + w * 0.08f, deckTop + 2.5f, zLip - side * 0.1f);
                Pole("LipPost", foot, head, 0.12f);
                Vector3 arm = head + new Vector3(-w * 0.55f, -0.12f, 0f);
                Pole("LipArm", head + new Vector3(w * 0.1f, -0.2f, 0f), arm, 0.05f);
                for (int k = 0; k < 4; k++) // rope lashing turns
                    Part(root.transform, PrimitiveType.Cylinder, "Lashing", Vector3.Lerp(foot, head, 0.86f + k * 0.025f), new Vector3(0.29f, 0.012f, 0.29f), Quaternion.identity, wood);
                for (int k = 0; k < 3; k++)
                    Rag("Rag", Vector3.Lerp(foot, head, 0.84f) + new Vector3((k - 1) * 0.1f, 0f, side * -0.12f), 0.5f + (float)rng.NextDouble() * 0.45f, (float)rng.NextDouble() * 50f - 25f, (k - 1) * 14f);
                GameObject lantern = makeLantern != null ? makeLantern() : null;
                if (lantern != null)
                {
                    lantern.name = "Lantern";
                    lantern.transform.SetParent(root.transform, false);
                    Bounds bb = default; bool has = false;
                    foreach (Renderer r in lantern.GetComponentsInChildren<Renderer>())
                    {
                        if (!has) { bb = r.bounds; has = true; } else bb.Encapsulate(r.bounds);
                    }

                    float height = has ? Mathf.Max(0.1f, bb.size.y) : 0.5f;
                    float k = 0.42f / height; // ~0.42 m storm lantern
                    Vector3 hang = arm + Vector3.down * 0.62f;
                    lantern.transform.localScale = Vector3.one * k;
                    lantern.transform.localPosition = hang;
                    Pole("LanternCord", arm, hang + Vector3.up * 0.5f, 0.012f);
                }

                // crossed-timber rail over the side strip just behind the post
                float x0 = w * (lane + 0.05f), x1 = w * (hw - 0.12f), z = zLip + side * 0.45f;
                if (Mathf.Abs(x1) - Mathf.Abs(x0) > 0.2f)
                {
                    Pole("Cross", new Vector3(x0, deckTop, z), new Vector3(x1, deckTop + 1.1f, z), 0.07f);
                    Pole("Cross", new Vector3(x1, deckTop, z + 0.08f), new Vector3(x0, deckTop + 1.1f, z + 0.08f), 0.07f);
                    Rag("Rag", new Vector3((x0 + x1) * 0.5f, deckTop + 0.62f, z - side * 0.1f), 0.45f, 0f, w * 12f);
                }

                // verge stake 11 m back ("Pole" is stretched to the ground by the builder)
                float px = w * (hw + 0.7f);
                Part(root.transform, PrimitiveType.Cube, "Pole", new Vector3(px, deckTop + 0.1f, zBack), new Vector3(0.14f, 3.4f, 0.14f), Quaternion.Euler(0f, 45f, 0f), wood);
                for (int k = 0; k < 3; k++)
                    Rag("SignRag", new Vector3(px + (k - 1) * 0.004f, deckTop + 1.85f - k * 0.04f, zBack), 0.55f + k * 0.18f, k * 60f, (k - 1) * 22f);
            }

            return root;
        }

        private static void Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
        }

        /// <summary>Accumulates boxes and prisms with metre-based UVs (grain along the member's length).</summary>
        private sealed class MeshBuf
        {
            private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int> _t = new List<int>();

            public void Flush(List<Vector3> v, List<Vector3> n, List<Vector2> uv, out int[] tris)
            {
                v.AddRange(_v); n.AddRange(_n); uv.AddRange(_uv);
                tris = _t.ToArray();
            }

            /// <summary>Box of <paramref name="size"/> (x,y,z) at <paramref name="c"/>, rotated; wood grain runs along local axis <paramref name="lengthAxis"/> (0 x, 1 y, 2 z).</summary>
            public void Box(Vector3 c, Vector3 size, Quaternion rot, int lengthAxis, float tile)
            {
                // Local axes 0..2; every face spans the two axes other than its normal.
                for (int axis = 0; axis < 3; axis++)
                {
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        int a = (axis + 1) % 3, b = (axis + 2) % 3;
                        Vector3 na = Axis(a), nb = Axis(b), nn = Axis(axis) * sign;
                        int vAxis = lengthAxis == axis ? a : lengthAxis; // the axis whose coordinate becomes v
                        int uAxis = vAxis == a ? b : a;
                        Vector3 half = size * 0.5f;
                        Vector3 centre = nn * Comp(half, axis);
                        Vector3 ea = na * Comp(half, a), eb = nb * Comp(half, b);
                        int i0 = _v.Count;
                        Vector3[] corners = { centre - ea - eb, centre + ea - eb, centre + ea + eb, centre - ea + eb };
                        for (int k = 0; k < 4; k++)
                        {
                            Vector3 lp = corners[k];
                            _v.Add(c + rot * lp);
                            _n.Add(rot * nn);
                            _uv.Add(new Vector2(Comp(lp, uAxis) / tile, Comp(lp, vAxis) / tile));
                        }

                        bool flip = sign < 0;
                        if (flip) { _t.Add(i0); _t.Add(i0 + 2); _t.Add(i0 + 1); _t.Add(i0); _t.Add(i0 + 3); _t.Add(i0 + 2); }
                        else { _t.Add(i0); _t.Add(i0 + 1); _t.Add(i0 + 2); _t.Add(i0); _t.Add(i0 + 2); _t.Add(i0 + 3); }
                    }
                }
            }

            /// <summary>Round log from <paramref name="p0"/> to <paramref name="p1"/> (open ended: the ends are buried or hidden).</summary>
            public void Prism(Vector3 p0, Vector3 p1, float radius, int sides)
            {
                Vector3 axis = p1 - p0;
                float len = axis.magnitude;
                if (len < 1e-3f) return;
                Vector3 f = axis / len;
                Vector3 r = Vector3.Cross(f, Mathf.Abs(f.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 u = Vector3.Cross(f, r);
                int i0 = _v.Count;
                for (int s = 0; s <= sides; s++)
                {
                    float ang = s / (float)sides * Mathf.PI * 2f;
                    Vector3 nrm = r * Mathf.Cos(ang) + u * Mathf.Sin(ang);
                    float uu = s / (float)sides * (Mathf.PI * 2f * radius) / Tile * 2f;
                    _v.Add(p0 + nrm * radius); _n.Add(nrm); _uv.Add(new Vector2(uu, 0f));
                    _v.Add(p1 + nrm * radius); _n.Add(nrm); _uv.Add(new Vector2(uu, len / Tile));
                }

                for (int s = 0; s < sides; s++)
                {
                    int a = i0 + s * 2, b = a + 1, c = a + 2, d = a + 3;
                    _t.Add(a); _t.Add(c); _t.Add(b); _t.Add(b); _t.Add(c); _t.Add(d);
                }
            }

            private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
            private static float Comp(Vector3 v, int i) => i == 0 ? v.x : i == 1 ? v.y : v.z;
        }
    }
}
