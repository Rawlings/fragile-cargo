using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane RIMMESH: a rounded, noise-displaced rock box with world-scale box-projected UVs (so the CC0 sandstone texture reads at its real size on every face).
    /// Replaces the flat-coloured Unity cube primitive of the desert causeway slabs (the "untextured brown box on the road"). The collider stays an exact box of the same size.
    /// </summary>
    internal static class DesertRockBox
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        internal static Mesh Make(Vector3 size, float round, float bump, int seed, float tile = 5f)
        {
            string key = size.ToString("F2") + round + bump + seed;
            if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Vector3 h = size * 0.5f, inner = h - Vector3.one * round;
            for (int face = 0; face < 6; face++)
            {
                int ax = face / 2; float sg = (face % 2 == 0) ? 1f : -1f; int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                int n1 = Mathf.Max(2, Mathf.CeilToInt(size[a1] / 0.55f)), n2 = Mathf.Max(2, Mathf.CeilToInt(size[a2] / 0.55f));
                int b = verts.Count;
                for (int i = 0; i <= n1; i++)
                    for (int j = 0; j <= n2; j++)
                    {
                        Vector3 p = Vector3.zero; p[ax] = sg * h[ax]; p[a1] = (i / (float)n1 * 2f - 1f) * h[a1]; p[a2] = (j / (float)n2 * 2f - 1f) * h[a2];
                        Vector3 c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                        Vector3 d = p - c; Vector3 nrm = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up;
                        Vector3 q = c + nrm * round;
                        float nz = Mathf.PerlinNoise(q.x * 0.35f + seed * 3.1f, q.z * 0.35f + q.y * 0.5f) - 0.5f, nf = Mathf.PerlinNoise(q.x * 1.3f + 7f, q.z * 1.3f + q.y * 1.1f + seed) - 0.5f;
                        q += nrm * (nz * bump + nf * bump * 0.35f);
                        verts.Add(q);
                        uvs.Add(Vector2.zero);
                    }
                int row = n2 + 1;
                for (int i = 0; i < n1; i++)
                    for (int j = 0; j < n2; j++)
                    {
                        int v0 = b + i * row + j, v1 = v0 + 1, v2 = v0 + row, v3 = v2 + 1;
                        bool flip = (face % 2 == 0) == (ax != 1);
                        if (flip) tris.AddRange(new[] { v0, v2, v1, v1, v2, v3 }); else tris.AddRange(new[] { v0, v1, v2, v1, v3, v2 });
                    }
            }
            // box-projected UVs by dominant normal axis, computed per triangle on unshared verts so seams stay clean
            var mv = new List<Vector3>(); var mu = new List<Vector2>(); var mt = new List<int>();
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 p0 = verts[tris[t]], p1 = verts[tris[t + 1]], p2 = verts[tris[t + 2]]; Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                foreach (Vector3 p in new[] { p0, p1, p2 })
                {
                    mt.Add(mv.Count); mv.Add(p);
                    mu.Add(ay >= ax && ay >= az ? new Vector2(p.x, p.z) / tile : ax >= az ? new Vector2(p.z, p.y) / tile : new Vector2(p.x, p.y) / tile);
                }
            }
            var m = new Mesh { name = "RockBox", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(mv); m.SetUVs(0, mu); m.SetTriangles(mt, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            Cache[key] = m; return m;
        }
    }
}
