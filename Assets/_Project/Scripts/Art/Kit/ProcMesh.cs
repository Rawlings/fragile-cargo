using System.Collections.Generic;

using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Collects hand-built geometry for one material into combined meshes (no colliders, so physics is never touched): sharp and rounded boxes,
    /// turned shapes, lumpy ellipsoids and tubes along a path. All coordinates are world space under an unmoved parent; UVs count metres.
    /// Use a <see cref="Bank"/> to keep one builder per material and flush them together.
    /// </summary>
    internal sealed class ProcMesh
    {
        /// <summary>One builder per material under one parent; <see cref="Flush"/> writes them all.</summary>
        public sealed class Bank
        {
            private readonly Transform parent;
            private readonly string name;
            private readonly Dictionary<(Material, bool), ProcMesh> all = new Dictionary<(Material, bool), ProcMesh>();
            private readonly List<ProcMesh> order = new List<ProcMesh>();

            public Bank(Transform parent, string name) { this.parent = parent; this.name = name; }

            public ProcMesh Of(Material material, bool shadows = true)
            {
                if (all.TryGetValue((material, shadows), out var mesh)) return mesh;
                mesh = new ProcMesh(parent, name + " " + order.Count, material, shadows);
                all[(material, shadows)] = mesh; order.Add(mesh);
                return mesh;
            }

            /// <summary>The builder of a flat colour (see <see cref="ProcMesh.Flat"/>).</summary>
            public ProcMesh Of(Color colour, float smooth = 0.3f, float metal = 0f, bool shadows = true) => Of(Flat(colour, smooth, metal), shadows);

            public void Flush() { foreach (var mesh in order) mesh.Flush(); }

            /// <summary>A separate bank under its own child object (so it can be toggled as a whole). Flush it yourself.</summary>
            public Bank Detached(string childName)
            {
                var go = new GameObject(childName);
                go.transform.SetParent(parent, false);
                return new Bank(go.transform, childName);
            }
        }

        private static readonly Dictionary<(Color, float, float), Material> flats = new Dictionary<(Color, float, float), Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => flats.Clear();

        /// <summary>A shared lit material of one colour with this smoothness and metalness.</summary>
        public static Material Flat(Color colour, float smooth = 0.3f, float metal = 0f)
        {
            if (flats.TryGetValue((colour, smooth, metal), out var cached) && cached != null) return cached;
            Material tint = ArtMaterials.Tint(colour);
            if (tint == null) return null; // no URP Lit shader (stripped build): the caller draws nothing rather than throwing
            var m = new Material(tint) { name = "Store flat" };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
            m.color = colour;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            flats[(colour, smooth, metal)] = m;
            return m;
        }

        private readonly Transform parent;
        private readonly string name;
        private readonly Material material;
        private readonly bool shadows;
        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<Vector3> n = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> t = new List<int>();

        public ProcMesh(Transform parent, string name, Material material, bool shadows = true)
        {
            this.parent = parent; this.name = name; this.material = material; this.shadows = shadows;
        }

        /// <summary>Unity's == on quaternions compares by dot product, so a zero quaternion (the default) never equals itself: test the parts.</summary>
        private static Quaternion Fix(Quaternion q) => q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f ? Quaternion.identity : q;

        private void Room(int verts) { if (v.Count + verts > 60000) Flush(); }

        public void Flush()
        {
            if (material == null) { v.Clear(); n.Clear(); uv.Clear(); t.Clear(); return; } // no shader was available: draw nothing
            if (v.Count == 0) return;
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            v.Clear(); n.Clear(); uv.Clear(); t.Clear();
        }

        private int Vert(Vector3 position, Vector3 normal, Vector2 texture)
        {
            v.Add(position); n.Add(normal); uv.Add(texture);
            return v.Count - 1;
        }

        // Winds the triangle so it faces the way its corners' normals point; degenerate ones are dropped.
        private void Tri(int a, int b, int c)
        {
            var face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (face.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(face, n[a] + n[b] + n[c]) < 0f) { int s = b; b = c; c = s; }
            t.Add(a); t.Add(b); t.Add(c);
        }

        /// <summary>A flat quad (corners in order round it) facing <paramref name="normal"/>, with these UVs.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Room(4);
            int i = Vert(a, normal, ua), j = Vert(b, normal, ub), k = Vert(c, normal, uc), l = Vert(d, normal, ud);
            Tri(i, j, k); Tri(i, k, l);
        }

        public void Box(Vector3 centre, Vector3 size, Quaternion rotation = default)
        {
            rotation = Fix(rotation);
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int a = axis == 0 ? 2 : 0, b = axis == 1 ? 2 : 1;
                    var normal = Vector3.zero; normal[axis] = side;
                    var corner = Vector3.zero; corner[axis] = side * size[axis] * 0.5f;
                    Vector3 du = Vector3.zero, dv = Vector3.zero; du[a] = size[a] * 0.5f; dv[b] = size[b] * 0.5f;
                    var w = rotation * normal;
                    Quad(centre + rotation * (corner - du - dv), centre + rotation * (corner - du + dv), centre + rotation * (corner + du + dv), centre + rotation * (corner + du - dv), w,
                        Vector2.zero, new Vector2(0f, size[b]), new Vector2(size[a], size[b]), new Vector2(size[a], 0f));
                }
        }

        /// <summary>A box with rounded edges (216 vertices: use it where the edge is seen, <see cref="Box"/> elsewhere).</summary>
        public void RoundBox(Vector3 centre, Vector3 size, float radius, Quaternion rotation = default)
        {
            rotation = Fix(rotation);
            Add(ArtShapes.SoftBox(size, radius), Matrix4x4.TRS(centre, rotation, Vector3.one), true);
        }

        /// <summary>
        /// A smooth skin through <paramref name="rings"/> (each a closed loop of the same point count, consecutive rings are neighbours along the body): vertex normals are averaged,
        /// the two end rings get flat caps. Used for curved body panels (crowned roof, bonnet, fender blends).
        /// </summary>
        public void Loft(Vector3[][] rings, bool capEnds = true)
        {
            int m = rings.Length, k = rings[0].Length;
            Room(m * k + 2 * (k + 1));
            int first = v.Count;
            for (int i = 0; i < m; i++)
            {
                Vector3 centre = Vector3.zero;
                for (int j = 0; j < k; j++) centre += rings[i][j];
                centre /= k;
                for (int j = 0; j < k; j++)
                {
                    Vector3 p = rings[i][j];
                    Vector3 dz = rings[Mathf.Min(i + 1, m - 1)][j] - rings[Mathf.Max(i - 1, 0)][j];
                    Vector3 dr = rings[i][(j + 1) % k] - rings[i][(j + k - 1) % k];
                    Vector3 nm = Vector3.Cross(dr, dz);
                    Vector3 outward = p - centre;
                    outward.z = 0f;
                    if (nm.sqrMagnitude < 1e-10f) nm = outward;
                    nm.Normalize();
                    if (Vector3.Dot(nm, outward) < 0f) nm = -nm;
                    Vector2 uvm = Mathf.Abs(nm.y) > 0.7f ? new Vector2(p.x, p.z) : Mathf.Abs(nm.x) > Mathf.Abs(nm.z) ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    Vert(p, nm, uvm);
                }
            }
            for (int i = 0; i < m - 1; i++)
                for (int j = 0; j < k; j++)
                {
                    int a = first + i * k + j, b = first + i * k + (j + 1) % k, c = first + (i + 1) * k + (j + 1) % k, d = first + (i + 1) * k + j;
                    Tri(a, b, c); Tri(a, c, d);
                }
            if (!capEnds) return;
            for (int end = 0; end < 2; end++)
            {
                var ring = rings[end == 0 ? 0 : m - 1];
                Vector3 centre = Vector3.zero;
                for (int j = 0; j < k; j++) centre += ring[j];
                centre /= k;
                Vector3 nm = end == 0 ? Vector3.back : Vector3.forward;
                int c0 = Vert(centre, nm, new Vector2(centre.x, centre.y));
                int r0 = v.Count;
                for (int j = 0; j < k; j++) Vert(ring[j], nm, new Vector2(ring[j].x, ring[j].y));
                for (int j = 0; j < k; j++) Tri(c0, r0 + j, r0 + (j + 1) % k);
            }
        }

        /// <summary>A rounded-rectangle-ish loop (superellipse, <paramref name="pow"/> 2 = ellipse, 4+ = boxy) in the XY plane at depth z; the top half bulges by <paramref name="crown"/> toward the middle.</summary>
        public static Vector3[] Ring(float cx, float cy, float z, float hw, float hh, float crown, int n = 28, float pow = 4f)
        {
            var r = new Vector3[n];
            for (int j = 0; j < n; j++)
            {
                float a = j * Mathf.PI * 2f / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
                float x = hw * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / pow);
                float y = hh * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / pow);
                if (y > 0f) y += crown * (1f - (x / hw) * (x / hw));
                r[j] = new Vector3(cx + x, cy + y, z);
            }
            return r;
        }

        /// <summary>A smooth rounded body block from z0 to z1 (rear to front): cross-section <see cref="Ring"/>, both plan ends rounded by <paramref name="endPow"/> (higher = squarer), the front shrinking by <paramref name="noseShrink"/>.</summary>
        public void Pod(float cx, float cy, float z0, float z1, float hw, float hh, float crown, float endPow, float rearRound, float frontRound, int sections = 16, float pow = 4f)
        {
            var rings = new Vector3[sections + 1][];
            for (int i = 0; i <= sections; i++)
            {
                float t = i / (float)sections;                          // 0 rear .. 1 front
                float round = t < 0.5f ? rearRound : frontRound;
                float e = Mathf.Abs(t * 2f - 1f);                       // 0 mid .. 1 end
                float s = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(e, endPow)), 0.5f);
                s = Mathf.Lerp(1f, Mathf.Max(0.05f, s), round);
                float sh = Mathf.Lerp(1f, 0.55f + 0.45f * s, round);
                rings[i] = Ring(cx, cy, Mathf.Lerp(z0, z1, t), hw * s, hh * sh, crown * s, 28, pow);
            }
            Loft(rings);
        }

        /// <summary>Appends a mesh moved by <paramref name="move"/> (no mirroring). <paramref name="metreUv"/> replaces its UVs with box-projected metres.</summary>
        public void Add(Mesh mesh, Matrix4x4 move, bool metreUv = false)
        {
            var verts = mesh.vertices; var normals = mesh.normals; var source = mesh.uv; var tris = mesh.triangles;
            Room(verts.Length);
            int first = v.Count;
            var turn = move.inverse.transpose;
            for (int i = 0; i < verts.Length; i++)
            {
                var p = move.MultiplyPoint3x4(verts[i]);
                var nm = turn.MultiplyVector(normals[i]).normalized;
                Vector2 m;
                if (!metreUv && source.Length == verts.Length) m = source[i];
                else if (Mathf.Abs(nm.y) > 0.7f) m = new Vector2(p.x, p.z);
                else if (Mathf.Abs(nm.x) > Mathf.Abs(nm.z)) m = new Vector2(p.z, p.y);
                else m = new Vector2(p.x, p.y);
                Vert(p, nm, m);
            }
            for (int i = 0; i < tris.Length; i += 3) { t.Add(first + tris[i]); t.Add(first + tris[i + 1]); t.Add(first + tris[i + 2]); }
        }

        /// <summary>
        /// A shape turned about its local +Y from <paramref name="foot"/>: <paramref name="profile"/> is (radius, height) from the bottom up over the
        /// outside, smooth shaded. Start and end at radius 0 to close it; a flat end otherwise gets a cap.
        /// </summary>
        public void Lathe(Vector3 foot, Quaternion rotation, int sides, params Vector2[] profile)
        {
            rotation = Fix(rotation);
            int rings = profile.Length, row = sides + 1;
            Room(rings * row + 2 * (row + 1));
            int first = v.Count;
            for (int r = 0; r < rings; r++)
            {
                Vector2 along = profile[Mathf.Min(r + 1, rings - 1)] - profile[Mathf.Max(r - 1, 0)];
                var side = new Vector2(along.y, -along.x).normalized;
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    var out0 = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    Vert(foot + rotation * (out0 * profile[r].x + Vector3.up * profile[r].y), rotation * (out0 * side.x + Vector3.up * side.y),
                        new Vector2((float)s / sides * Mathf.PI * 2f * Mathf.Max(0.01f, profile[r].x), profile[r].y));
                }
            }
            for (int r = 0; r + 1 < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = first + r * row + s, b = a + 1, c = a + row, d = c + 1;
                    Tri(a, c, b); Tri(b, c, d);
                }
            Cap(foot, rotation, sides, profile[0], -1f);
            Cap(foot, rotation, sides, profile[rings - 1], 1f);
        }

        private void Cap(Vector3 foot, Quaternion rotation, int sides, Vector2 ring, float side)
        {
            if (ring.x < 1e-4f) return;
            var normal = rotation * (Vector3.up * side);
            int centre = Vert(foot + rotation * (Vector3.up * ring.y), normal, Vector2.zero);
            int first = v.Count;
            for (int s = 0; s <= sides; s++)
            {
                float angle = s * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Sin(angle) * ring.x, ring.y, Mathf.Cos(angle) * ring.x);
                Vert(foot + rotation * p, normal, new Vector2(p.x, p.z));
            }
            for (int s = 0; s < sides; s++) Tri(centre, first + s, first + s + 1);
        }

        /// <summary>An ellipsoid with these radii; <paramref name="lump"/> (0..0.3) roughens it by <paramref name="seed"/> (fruit, vegetables, bread, sacks).</summary>
        public void Blob(Vector3 centre, Vector3 radii, Quaternion rotation = default, int sides = 10, int rings = 7, float lump = 0f, int seed = 0)
        {
            rotation = Fix(rotation);
            int row = sides + 1;
            Room((rings + 1) * row);
            int first = v.Count;
            for (int r = 0; r <= rings; r++)
            {
                float up = -Mathf.PI * 0.5f + Mathf.PI * r / rings;
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    var unit = new Vector3(Mathf.Cos(up) * Mathf.Sin(angle), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Cos(angle));
                    float k = lump <= 0f || r == 0 || r == rings ? 1f : 1f + lump * (ArtShapes.Hash01(s % sides, r, seed) - 0.5f) * 2f;
                    var p = Vector3.Scale(unit, radii) * k;
                    var normal = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized;
                    Vert(centre + rotation * p, rotation * normal, new Vector2((float)s / sides, (float)r / rings));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = first + r * row + s, b = a + 1, c = a + row, d = c + 1;
                    Tri(a, c, b); Tri(b, c, d);
                }
        }

        /// <summary>
        /// A curved plate (mudguard, fender flare): a ribbon of <paramref name="width"/> along X swept round the X axis through <paramref name="centre"/>
        /// from <paramref name="a0"/> to <paramref name="a1"/> degrees (0 = +Y, 90 = +Z), with thickness, both faces drawn.
        /// </summary>
        public void Arc(Vector3 centre, float radius, float width, float a0, float a1, int segs, float thick)
        {
            Room((segs + 1) * 8);
            for (int pass = 0; pass < 2; pass++)
            {
                float r = pass == 0 ? radius + thick : radius;
                float sgn = pass == 0 ? 1f : -1f;
                int first = v.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (float)segs) * Mathf.Deg2Rad;
                    var dir = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                    for (int s = 0; s < 2; s++)
                        Vert(centre + dir * r + new Vector3((s - 0.5f) * width, 0f, 0f), dir * sgn, new Vector2(s * width, i / (float)segs * Mathf.Abs(a1 - a0) * Mathf.Deg2Rad * r));
                }
                for (int i = 0; i < segs; i++)
                {
                    int a = first + i * 2;
                    Tri(a, a + 2, a + 1); Tri(a + 1, a + 2, a + 3);
                }
            }
            for (int s = 0; s < 2; s++)
            {
                float x = (s - 0.5f) * width;
                int first = v.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (float)segs) * Mathf.Deg2Rad;
                    var dir = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                    var n = new Vector3(s == 0 ? -1f : 1f, 0f, 0f);
                    Vert(centre + dir * radius + new Vector3(x, 0f, 0f), n, new Vector2(0f, i));
                    Vert(centre + dir * (radius + thick) + new Vector3(x, 0f, 0f), n, new Vector2(thick, i));
                }
                for (int i = 0; i < segs; i++)
                {
                    int a = first + i * 2;
                    Tri(a, a + 2, a + 1); Tri(a + 1, a + 2, a + 3);
                }
            }
        }

        /// <summary>A round tube through these points (wire frames, rails, pipes, stalks).</summary>
        public void Tube(float radius, int sides, params Vector3[] path)
        {
            if (path.Length < 2) return;
            int row = sides + 1;
            Room(path.Length * row);
            int first = v.Count;
            var side = Vector3.zero;
            float run = 0f;
            for (int i = 0; i < path.Length; i++)
            {
                if (i > 0) run += Vector3.Distance(path[i], path[i - 1]);
                var along = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                if (side == Vector3.zero) side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                side = (side - along * Vector3.Dot(side, along)).normalized;
                var other = Vector3.Cross(along, side);
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    var normal = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                    Vert(path[i] + normal * radius, normal, new Vector2((float)s / sides, run));
                }
            }
            for (int i = 0; i + 1 < path.Length; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = first + i * row + s, b = a + 1, c = a + row, d = c + 1;
                    Tri(a, c, b); Tri(b, c, d);
                }
        }
    }
}
