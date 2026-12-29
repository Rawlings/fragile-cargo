using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>Small shape and hash helpers for code-built models.</summary>
    internal static class ArtShapes
    {
        private static readonly Dictionary<(Vector3, float), Mesh> SoftBoxes = new Dictionary<(Vector3, float), Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => SoftBoxes.Clear();

        /// <summary>Destroys the meshes ProcMesh.Flush made under <paramref name="root"/> (they are per-instance and not owned by any asset); shared cached shapes are left alone.</summary>
        public static void DestroyGeneratedMeshes(Transform root)
        {
            if (root == null) return;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh != null && (mesh.name.StartsWith("CarArt") || mesh.name.StartsWith("WheelArt") || mesh.name.StartsWith("TrailerArt") || mesh.name.StartsWith("PackageArt") || mesh.name.StartsWith("CrateArt"))) Object.Destroy(mesh); // never a builtin or shared mesh
            }
        }

        public static float Hash01(int a, int b, int c)
        {
            uint h = (uint)(a * 374761393 + b * 668265263) + (uint)c * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        /// <summary>Value noise in 0..1 that tiles with period 1 in both axes: <paramref name="cells"/> lattice cells across.</summary>
        public static float TileableNoise(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int x0 = ((ix % cells) + cells) % cells, x1 = (x0 + 1) % cells, y0 = ((iy % cells) + cells) % cells, y1 = (y0 + 1) % cells;
            float a = Mathf.Lerp(Hash01(x0, y0, seed), Hash01(x1, y0, seed), fx);
            float b = Mathf.Lerp(Hash01(x0, y1, seed), Hash01(x1, y1, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        /// <summary>A box of this size in metres with rounded edges (use it at scale one), so hand-built things do not read as stacked cubes.</summary>
        public static Mesh SoftBox(Vector3 size, float radius)
        {
            if (SoftBoxes.TryGetValue((size, radius), out Mesh cached) && cached != null) return cached;
            Vector3 half = size * 0.5f;
            float r = Mathf.Min(radius, Mathf.Min(half.x, Mathf.Min(half.y, half.z)));
            Vector3 inner = half - Vector3.one * r;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();

            // Each face is a 6 x 6 grid whose outer rows wrap round the edge.
            float Step(int i, int axis) => i < 3 ? -half[axis] + r * i * 0.5f : half[axis] - r * (5 - i) * 0.5f;
            for (int axis = 0; axis < 3; axis++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3, first = verts.Count;
                    for (int i = 0; i < 6; i++)
                    {
                        for (int j = 0; j < 6; j++)
                        {
                            Vector3 p = Vector3.zero;
                            p[axis] = side * half[axis];
                            p[u] = Step(i, u);
                            p[v] = Step(j, v);
                            Vector3 core = Vector3.Max(-inner, Vector3.Min(inner, p));
                            Vector3 n = (p - core).normalized;
                            verts.Add(core + n * r);
                            normals.Add(n);
                        }
                    }

                    for (int i = 0; i < 5; i++)
                    {
                        for (int j = 0; j < 5; j++)
                        {
                            int a = first + i * 6 + j, b = a + 6, c = b + 1, e = a + 1;
                            if (side > 0)
                            {
                                tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(e);
                            }
                            else
                            {
                                tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(e); tris.Add(c);
                            }
                        }
                    }
                }
            }

            var mesh = new Mesh { name = "Soft box", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, new Vector2[verts.Count]);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            SoftBoxes[(size, radius)] = mesh;
            return mesh;
        }
    }
}
