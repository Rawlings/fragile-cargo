using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Quadric edge-collapse mesh simplifier (Garland-Heckbert), own code, editor-time bake. Collapses always move one endpoint onto the other, so uv / normal / colour
    /// stay a real vertex's (no blending). Vertices are welded on position+uv for connectivity; open edges (cards, uv seams) get boundary planes so silhouettes hold;
    /// triangle flips are rejected. Typical result on a 16k-tri scan: 50 % / 18 % / 6 % chains that stay recognisable.
    /// </summary>
    public static class MeshSimplify
    {
        private struct Entry { public int A, B, VerA, VerB; public double Cost; }

        private sealed class Heap
        {
            private Entry[] _a = new Entry[1024];
            public int Count { get; private set; }

            public void Enqueue(Entry e, double cost)
            {
                e.Cost = cost;
                if (Count == _a.Length) System.Array.Resize(ref _a, Count * 2);
                int i = Count++;
                while (i > 0) { int p = (i - 1) / 2; if (_a[p].Cost <= e.Cost) break; _a[i] = _a[p]; i = p; }
                _a[i] = e;
            }

            public Entry Dequeue()
            {
                Entry top = _a[0], last = _a[--Count];
                int i = 0;
                while (true)
                {
                    int c = i * 2 + 1;
                    if (c >= Count) break;
                    if (c + 1 < Count && _a[c + 1].Cost < _a[c].Cost) c++;
                    if (_a[c].Cost >= last.Cost) break;
                    _a[i] = _a[c]; i = c;
                }

                if (Count > 0) _a[i] = last;
                return top;
            }
        }

        /// <summary>Simplifies to keep * source triangles (all submeshes together). Returns null when the mesh is already below minTris.</summary>
        public static Mesh Build(Mesh src, float keep, int minTris = 700, bool keepTrunk = false)
        {
            if (src == null) return null;
            int total = 0;
            for (int m = 0; m < src.subMeshCount; m++) total += (int)(src.GetIndexCount(m) / 3);
            if (total < minTris) return null;

            Vector3[] v, n; Vector2[] uv, uv2; Color[] col;
            var triIdx = new List<int>(); var triSub = new List<int>();
            using (var arr = Mesh.AcquireReadOnlyMeshData(src))
            {
                Mesh.MeshData d = arr[0];
                int vc = d.vertexCount;
                var t3 = new Unity.Collections.NativeArray<Vector3>(vc, Unity.Collections.Allocator.Temp);
                d.GetVertices(t3); v = t3.ToArray();
                if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal)) { d.GetNormals(t3); n = t3.ToArray(); } else n = new Vector3[0];
                var t2 = new Unity.Collections.NativeArray<Vector2>(vc, Unity.Collections.Allocator.Temp);
                if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) { d.GetUVs(0, t2); uv = t2.ToArray(); } else uv = new Vector2[0];
                if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)) { d.GetUVs(1, t2); uv2 = t2.ToArray(); } else uv2 = new Vector2[0];
                var tc = new Unity.Collections.NativeArray<Color>(vc, Unity.Collections.Allocator.Temp);
                if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)) { d.GetColors(tc); col = tc.ToArray(); } else col = new Color[0];
                for (int m = 0; m < src.subMeshCount; m++)
                {
                    var ti = new Unity.Collections.NativeArray<int>((int)d.GetSubMesh(m).indexCount, Unity.Collections.Allocator.Temp);
                    d.GetIndices(ti, m);
                    for (int i = 0; i + 2 < ti.Length; i += 3) { triIdx.Add(ti[i]); triIdx.Add(ti[i + 1]); triIdx.Add(ti[i + 2]); triSub.Add(m); }
                }
            }

            int nv = v.Length;
            // weld identical position+uv(+uv2) so scans exported with split normals still have connectivity
            var weld = new int[nv];
            var seen = new Dictionary<(long, long, long, long, long), int>();
            for (int i = 0; i < nv; i++)
            {
                var key = ((long)Mathf.Round(v[i].x * 20000f), (long)Mathf.Round(v[i].y * 20000f), (long)Mathf.Round(v[i].z * 20000f),
                    uv.Length == nv ? (long)Mathf.Round(uv[i].x * 4000f) * 100003L + (long)Mathf.Round(uv[i].y * 4000f) : 0L,
                    uv2.Length == nv ? (long)Mathf.Round(uv2[i].x * 4000f) * 100003L + (long)Mathf.Round(uv2[i].y * 4000f) : 0L);
                if (!seen.TryGetValue(key, out int r)) { seen[key] = r = i; }
                weld[i] = r;
            }

            int nt = triSub.Count;
            var tri = new int[nt * 3];
            var alive = new bool[nt];
            var sub = triSub.ToArray();
            var vt = new List<int>[nv];
            int live = 0;
            for (int t = 0; t < nt; t++)
            {
                int a = weld[triIdx[t * 3]], b = weld[triIdx[t * 3 + 1]], c = weld[triIdx[t * 3 + 2]];
                tri[t * 3] = a; tri[t * 3 + 1] = b; tri[t * 3 + 2] = c;
                if (a == b || b == c || a == c) continue;
                alive[t] = true; live++;
                (vt[a] ??= new List<int>(6)).Add(t); (vt[b] ??= new List<int>(6)).Add(t); (vt[c] ??= new List<int>(6)).Add(t);
            }

            var q = new double[nv * 10];
            // edge use counts for boundary planes
            var edgeUse = new Dictionary<long, int>();
            for (int t = 0; t < nt; t++)
            {
                if (!alive[t]) continue;
                for (int e = 0; e < 3; e++) { long k = EdgeKey(tri[t * 3 + e], tri[t * 3 + (e + 1) % 3]); edgeUse[k] = edgeUse.TryGetValue(k, out int u) ? u + 1 : 1; }
            }

            for (int t = 0; t < nt; t++)
            {
                if (!alive[t]) continue;
                Vector3 p0 = v[tri[t * 3]], p1 = v[tri[t * 3 + 1]], p2 = v[tri[t * 3 + 2]];
                Vector3 cr = Vector3.Cross(p1 - p0, p2 - p0);
                double area = cr.magnitude * 0.5;
                if (area < 1e-12) continue;
                Vector3 fn = cr.normalized;
                for (int e = 0; e < 3; e++) AddPlane(q, tri[t * 3 + e], fn, p0, area);

                for (int e = 0; e < 3; e++)
                {
                    int ia = tri[t * 3 + e], ib = tri[t * 3 + (e + 1) % 3];
                    if (edgeUse[EdgeKey(ia, ib)] != 1) continue;
                    Vector3 ev = v[ib] - v[ia];
                    Vector3 pn = Vector3.Cross(ev, fn);
                    if (pn.sqrMagnitude < 1e-16f) continue;
                    pn.Normalize();
                    double w = ev.sqrMagnitude * 4.0; // open edges (card borders, uv seams) resist collapsing sideways
                    AddPlane(q, ia, pn, v[ia], w); AddPlane(q, ib, pn, v[ia], w);
                }
            }

            bool[] locked = new bool[nv];
            int kept = keepTrunk ? LockTrunk(v, tri, alive, locked) : 0;
            var ver = new int[nv];
            var pq = new Heap();
            double Cost(int a, int b, out bool toB)
            {
                double[] qq = new double[10];
                for (int i = 0; i < 10; i++) qq[i] = q[a * 10 + i] + q[b * 10 + i];
                double ea = Err(qq, v[a]), eb = Err(qq, v[b]);
                toB = eb <= ea;
                return (toB ? eb : ea) + (v[a] - v[b]).sqrMagnitude * 1e-6;
            }

            void Push(int a, int b) { pq.Enqueue(new Entry { A = a, B = b, VerA = ver[a], VerB = ver[b] }, Cost(a, b, out _)); }

            var done = new HashSet<long>();
            for (int t = 0; t < nt; t++)
            {
                if (!alive[t]) continue;
                for (int e = 0; e < 3; e++)
                {
                    int a = tri[t * 3 + e], b = tri[t * 3 + (e + 1) % 3];
                    if (done.Add(EdgeKey(a, b))) Push(a, b);
                }
            }

            int target = Mathf.Max(60, (int)(total * keep)) + kept;
            var nbr = new HashSet<int>();
            while (live > target && pq.Count > 0)
            {
                Entry en = pq.Dequeue();
                int a = en.A, b = en.B;
                if (ver[a] != en.VerA || ver[b] != en.VerB || vt[a] == null || vt[b] == null) continue;
                Cost(a, b, out bool toB);
                int from = toB ? a : b, to = toB ? b : a;
                if (locked[from]) { from = to; to = toB ? a : b; if (locked[from]) continue; }
                if (Flips(from, to, tri, alive, vt[from], v)) continue;

                // collapse from -> to
                var list = vt[from];
                for (int i = 0; i < list.Count; i++)
                {
                    int t = list[i];
                    if (!alive[t]) continue;
                    bool hasTo = tri[t * 3] == to || tri[t * 3 + 1] == to || tri[t * 3 + 2] == to;
                    if (hasTo) { alive[t] = false; live--; continue; }
                    for (int e = 0; e < 3; e++) if (tri[t * 3 + e] == from) tri[t * 3 + e] = to;
                    vt[to].Add(t);
                }

                for (int i = 0; i < 10; i++) q[to * 10 + i] += q[from * 10 + i];
                vt[from] = null; ver[from]++; ver[to]++;
                nbr.Clear();
                var tl = vt[to];
                for (int i = tl.Count - 1; i >= 0; i--)
                {
                    int t = tl[i];
                    if (!alive[t]) { tl.RemoveAt(i); continue; }
                    for (int e = 0; e < 3; e++) { int o = tri[t * 3 + e]; if (o != to) nbr.Add(o); }
                }

                foreach (int o in nbr) Push(to, o);
            }

            // emit
            var map = new int[nv]; for (int i = 0; i < nv; i++) map[i] = -1;
            var keepV = new List<int>();
            var outSubs = new List<int>[src.subMeshCount]; for (int m = 0; m < outSubs.Length; m++) outSubs[m] = new List<int>();
            for (int t = 0; t < nt; t++)
            {
                if (!alive[t]) continue;
                for (int e = 0; e < 3; e++)
                {
                    int vi = tri[t * 3 + e];
                    if (map[vi] < 0) { map[vi] = keepV.Count; keepV.Add(vi); }
                    outSubs[sub[t]].Add(map[vi]);
                }
            }

            var lod = new Mesh { name = src.name + "_s" + Mathf.RoundToInt(keep * 100f), indexFormat = keepV.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            var ov = new Vector3[keepV.Count]; var on = n.Length == nv ? new Vector3[keepV.Count] : null;
            var ou = uv.Length == nv ? new Vector2[keepV.Count] : null; var ou2 = uv2.Length == nv ? new Vector2[keepV.Count] : null; var oc = col.Length == nv ? new Color[keepV.Count] : null;
            for (int i = 0; i < keepV.Count; i++)
            {
                int s = keepV[i];
                ov[i] = v[s]; if (on != null) on[i] = n[s]; if (ou != null) ou[i] = uv[s]; if (ou2 != null) ou2[i] = uv2[s]; if (oc != null) oc[i] = col[s];
            }

            lod.vertices = ov; if (on != null) lod.normals = on; if (ou != null) lod.uv = ou; if (ou2 != null) lod.uv2 = ou2; if (oc != null) lod.colors = oc;
            lod.subMeshCount = outSubs.Length;
            for (int m = 0; m < outSubs.Length; m++) lod.SetTriangles(outSubs[m], m, false);
            lod.bounds = src.bounds;
            lod.UploadMeshData(true);
            return lod;
        }

        /// <summary>Trees: a trunk is a thin closed tube and was the first thing to collapse (distant crowns floated). Locks every connected piece that spans
        /// most of the height (5 m+) while staying narrow; returns its triangle count. Leaf cards and clumps are far too short to match.</summary>
        private static int LockTrunk(Vector3[] v, int[] tri, bool[] alive, bool[] locked)
        {
            var parent = new int[v.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            var pos = new Dictionary<(int, int, int), int>();   // by position only: uv seams must not split the trunk
            int At(int i)
            {
                var k = (Mathf.RoundToInt(v[i].x * 500f), Mathf.RoundToInt(v[i].y * 500f), Mathf.RoundToInt(v[i].z * 500f));
                if (!pos.TryGetValue(k, out int r)) pos[k] = r = i;
                return r;
            }

            var all = new Bounds(); bool any = false;
            for (int t = 0; t < alive.Length; t++)
            {
                if (!alive[t]) continue;
                int a = Find(At(tri[t * 3]));
                for (int e = 0; e < 3; e++)
                {
                    int vi = tri[t * 3 + e];
                    if (!any) { all = new Bounds(v[vi], Vector3.zero); any = true; } else all.Encapsulate(v[vi]);
                    parent[Find(At(vi))] = a;
                }
            }

            // Mesh-space up is not always Y (imported FBX parts): take the longest axis of the whole mesh.
            Vector3 s = all.size;
            int up = s.y >= s.x && s.y >= s.z ? 1 : s.z >= s.x ? 2 : 0;
            if (s[up] < 5f) return 0;
            var box = new Dictionary<int, Bounds>();
            for (int t = 0; t < alive.Length; t++)
            {
                if (!alive[t]) continue;
                int root = Find(At(tri[t * 3]));
                for (int e = 0; e < 3; e++)
                {
                    Vector3 p = v[tri[t * 3 + e]];
                    if (!box.TryGetValue(root, out Bounds b)) b = new Bounds(p, Vector3.zero); else b.Encapsulate(p);
                    box[root] = b;
                }
            }

            int count = 0;
            for (int t = 0; t < alive.Length; t++)
            {
                if (!alive[t]) continue;
                Bounds b = box[Find(At(tri[t * 3]))];
                float wide = Mathf.Max(b.size[(up + 1) % 3], b.size[(up + 2) % 3]);
                if (b.size[up] < s[up] * 0.4f || wide > b.size[up] * 0.55f) continue;
                for (int e = 0; e < 3; e++) locked[tri[t * 3 + e]] = true;
                count++;
            }

            return count;
        }

        private static long EdgeKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        private static void AddPlane(double[] q, int vtx, Vector3 nrm, Vector3 onPlane, double w)
        {
            double a = nrm.x, b = nrm.y, c = nrm.z, d = -(a * onPlane.x + b * onPlane.y + c * onPlane.z);
            int o = vtx * 10;
            q[o] += w * a * a; q[o + 1] += w * a * b; q[o + 2] += w * a * c; q[o + 3] += w * a * d;
            q[o + 4] += w * b * b; q[o + 5] += w * b * c; q[o + 6] += w * b * d;
            q[o + 7] += w * c * c; q[o + 8] += w * c * d; q[o + 9] += w * d * d;
        }

        private static double Err(double[] q, Vector3 p)
        {
            double x = p.x, y = p.y, z = p.z;
            return q[0] * x * x + 2 * q[1] * x * y + 2 * q[2] * x * z + 2 * q[3] * x + q[4] * y * y + 2 * q[5] * y * z + 2 * q[6] * y + q[7] * z * z + 2 * q[8] * z + q[9];
        }

        private static bool Flips(int from, int to, int[] tri, bool[] alive, List<int> list, Vector3[] v)
        {
            for (int i = 0; i < list.Count; i++)
            {
                int t = list[i];
                if (!alive[t]) continue;
                int a = tri[t * 3], b = tri[t * 3 + 1], c = tri[t * 3 + 2];
                if (a == to || b == to || c == to) continue;
                Vector3 n0 = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (a == from) a = to; else if (b == from) b = to; else c = to;
                Vector3 n1 = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                float l0 = n0.magnitude, l1 = n1.magnitude;
                if (l0 < 1e-12f) continue;
                if (l1 < l0 * 0.02f) continue; // sliver: harmless (flat triangles get dropped later)
                if (Vector3.Dot(n0, n1) < 0.1f * l0 * l1) return true;
            }

            return false;
        }
    }
}
