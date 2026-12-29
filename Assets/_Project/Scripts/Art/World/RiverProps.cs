using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Bank dressing for rivers and creeks, baked by the scene builder into two combined meshes (no colliders, visual only): lumpy half-sunk boulders
    /// (textured with the rock photo) and clumps of bent reed blades (textured with the grass photo, drawn double-sided).
    /// </summary>
    public sealed class RiverProps
    {
        private readonly List<Vector3> _rv = new List<Vector3>(), _rn = new List<Vector3>();
        private readonly List<Vector2> _ru = new List<Vector2>();
        private readonly List<int> _rt = new List<int>();
        private readonly List<Vector3> _gv = new List<Vector3>(), _gn = new List<Vector3>();
        private readonly List<Vector2> _gu = new List<Vector2>();
        private readonly List<int> _gt = new List<int>();

        public int RockCount { get; private set; }
        public int ReedCount { get; private set; }

        /// <summary>A lumpy boulder of about <paramref name="radius"/> metres, sunk a third into the ground at <paramref name="pos"/>.</summary>
        public void Rock(Vector3 pos, float radius, System.Random rng)
        {
            RockCount++;
            const int lon = 10, lat = 7;
            float sx = 0.9f + (float)rng.NextDouble() * 0.5f, sy = 0.55f + (float)rng.NextDouble() * 0.3f, sz = 0.9f + (float)rng.NextDouble() * 0.5f;
            float yaw = (float)rng.NextDouble() * 360f;
            Quaternion q = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 20f, yaw, (float)(rng.NextDouble() - 0.5) * 20f);
            float[] jitter = new float[lon * (lat + 1)];
            for (int i = 0; i < jitter.Length; i++) jitter[i] = 0.82f + (float)rng.NextDouble() * 0.36f;
            int i0 = _rv.Count;
            Vector3 centre = pos + Vector3.up * (radius * sy * 0.25f);
            for (int j = 0; j <= lat; j++)
            {
                float th = Mathf.PI * j / lat;
                for (int i = 0; i <= lon; i++)
                {
                    float ph = Mathf.PI * 2f * i / lon;
                    float jt = jitter[j * lon + (i % lon)];
                    Vector3 dir = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    Vector3 local = new Vector3(dir.x * sx, dir.y * sy, dir.z * sz) * (radius * jt);
                    _rv.Add(centre + q * local);
                    _rn.Add(q * new Vector3(dir.x / sx, dir.y / sy, dir.z / sz).normalized);
                    _ru.Add(new Vector2(ph * radius * 0.45f, th * radius * 0.6f));
                }
            }

            for (int j = 0; j < lat; j++)
            {
                for (int i = 0; i < lon; i++)
                {
                    int a = i0 + j * (lon + 1) + i, b = a + 1, c = a + lon + 1, d = c + 1;
                    _rt.Add(a); _rt.Add(b); _rt.Add(c);
                    _rt.Add(b); _rt.Add(d); _rt.Add(c);
                }
            }
        }

        /// <summary>A clump of bent reed blades (about 1 to 2.4 m tall) rooted around <paramref name="pos"/>.</summary>
        public void Reeds(Vector3 pos, float spread, float height, System.Random rng)
        {
            ReedCount++;
            int blades = 12 + rng.Next(8);
            for (int k = 0; k < blades; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = (float)rng.NextDouble() * spread;
                Vector3 root = pos + new Vector3(Mathf.Cos(a) * r, -0.1f, Mathf.Sin(a) * r);
                float h = height * (0.55f + (float)rng.NextDouble() * 0.6f);
                float bend = Mathf.Lerp(0.15f, 0.6f, (float)rng.NextDouble()) * h;
                float ba = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 lean = new Vector3(Mathf.Cos(ba), 0f, Mathf.Sin(ba));
                Vector3 side = new Vector3(-lean.z, 0f, lean.x);
                float w = 0.045f + (float)rng.NextDouble() * 0.03f;
                float u0 = (float)rng.NextDouble() * 0.7f;
                const int rows = 5;
                int i0 = _gv.Count;
                for (int s = 0; s <= rows; s++)
                {
                    float t = s / (float)rows;
                    Vector3 c = root + new Vector3(0f, h * t, 0f) + lean * (bend * t * t);
                    float ww = w * (1f - t * 0.92f);
                    _gv.Add(c - side * ww); _gv.Add(c + side * ww);
                    Vector3 n = (Vector3.up * 0.8f + lean * 0.3f).normalized;
                    _gn.Add(n); _gn.Add(n);
                    _gu.Add(new Vector2(u0, t * 0.25f)); _gu.Add(new Vector2(u0 + 0.05f, t * 0.25f));
                }

                for (int s = 0; s < rows; s++)
                {
                    int a0 = i0 + s * 2;
                    _gt.Add(a0); _gt.Add(a0 + 2); _gt.Add(a0 + 1);
                    _gt.Add(a0 + 1); _gt.Add(a0 + 2); _gt.Add(a0 + 3);
                }
            }
        }

        public Mesh RockMesh() => ToMesh("RiverRocks", _rv, _rn, _ru, _rt);
        public Mesh ReedMesh() => ToMesh("RiverReeds", _gv, _gn, _gu, _gt);

        private static Mesh ToMesh(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
