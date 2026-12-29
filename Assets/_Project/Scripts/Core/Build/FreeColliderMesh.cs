using UnityEngine;

namespace FragileCargo.Core.Build
{
    /// <summary>Small convex meshes for hand-placed pieces' colliders (a dynamic body needs a convex collider; Unity has no cylinder or wedge primitive).</summary>
    public static class FreeColliderMesh
    {
        /// <summary>An upright prism around Y: radius, full height, centred on the origin.</summary>
        public static Mesh Cylinder(float radius, float height, int sides)
        {
            var v = new Vector3[sides * 2];
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * radius, z = Mathf.Sin(a) * radius;
                v[i] = new Vector3(x, -height * 0.5f, z);
                v[sides + i] = new Vector3(x, height * 0.5f, z);
            }

            return Hull("FreeCylinder", v);
        }

        /// <summary>A ramp: width x, height y, length z (bounding box), rising toward +Z.</summary>
        public static Mesh Wedge(Vector3 size)
        {
            Vector3 h = size * 0.5f;
            return Hull("FreeWedge", new[]
            {
                new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(-h.x, -h.y, h.z),
                new Vector3(h.x, -h.y, h.z), new Vector3(-h.x, h.y, h.z), new Vector3(h.x, h.y, h.z),
            });
        }

        // The vertices alone are enough: a convex MeshCollider cooks its hull from them (the triangle list only has to exist).
        private static Mesh Hull(string name, Vector3[] vertices)
        {
            var mesh = new Mesh { name = name, vertices = vertices };
            var tris = new int[vertices.Length * 3];
            for (int i = 0; i < vertices.Length - 2; i++) { tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2; }
            mesh.triangles = tris;
            return mesh;
        }
    }
}
