using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game
{
    /// <summary>
    /// GPU-instanced draw of the static desert scatter (tufts, shrubs, cacti, far boulders...). The scene keeps one transform list per (64 m cell, mesh, materials) instead of ten thousand
    /// GameObjects, so the scene file stays small and no merged mesh copies are stored. Batches are frustum- and distance-culled per camera; shadows are cast like normal renderers.
    /// Visual only (no colliders). Built by <c>DesertScatter.Combine</c>.
    /// </summary>
    [ExecuteAlways]
    public sealed class ScatterInstancer : MonoBehaviour
    {
        [Serializable]
        public sealed class Batch
        {
            public Mesh Mesh;
            public Material[] Materials;
            public Bounds Bounds;
            public Matrix4x4[] Matrices;
            [Tooltip("Optional Blender LOD1..LOD3 meshes (same submeshes/materials as Mesh). Null/empty = no LOD (the old single-mesh draw).")] public Mesh[] Lods;
            [Tooltip("Per instance: distance in metres at which it switches LOD0->1, 1->2 and 2->3 (3 floats per matrix), from the mesh size x instance scale and a screen-height fraction.")] public float[] LodSwitch;
        }

        public Batch[] Batches = Array.Empty<Batch>();
        [Tooltip("Metres from the camera beyond which a batch is not drawn.")] public float DrawDistance = 520f;

        private readonly Plane[] _planes = new Plane[6];
        private Matrix4x4[][] _bucket;   // reused per-LOD instance lists (no per-frame allocation)
        private readonly int[] _count = new int[4];
        private const int MaxBatch = 900;

        private void OnEnable() { RenderPipelineManager.beginCameraRendering += OnBeginCamera; }
        private void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnBeginCamera; }

        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam == null || cam.cameraType == CameraType.Preview || Batches == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            Vector3 cp = cam.transform.position;
            float maxD = Mathf.Min(DrawDistance, cam.farClipPlane);
            for (int i = 0; i < Batches.Length; i++)
            {
                Batch b = Batches[i];
                if (b.Mesh == null || b.Matrices == null || b.Matrices.Length == 0) continue;
                float reach = maxD + b.Bounds.extents.magnitude;
                if ((b.Bounds.center - cp).sqrMagnitude > reach * reach) continue;
                if (!GeometryUtility.TestPlanesAABB(_planes, b.Bounds)) continue;
                bool lod = b.Lods != null && b.Lods.Length == 3 && b.LodSwitch != null && b.LodSwitch.Length == b.Matrices.Length * 3 && b.Matrices.Length <= MaxBatch && LodBias > 0f;
                if (!lod) { Draw(b, b.Mesh, b.Matrices, b.Matrices.Length, cam); continue; }
                if (_bucket == null) { _bucket = new Matrix4x4[4][]; for (int k = 0; k < 4; k++) _bucket[k] = new Matrix4x4[MaxBatch]; }
                _count[0] = _count[1] = _count[2] = _count[3] = 0;
                float inv = 1f / LodBias;
                for (int k = 0; k < b.Matrices.Length; k++)
                {
                    Matrix4x4 m = b.Matrices[k];
                    float dx = m.m03 - cp.x, dy = m.m13 - cp.y, dz = m.m23 - cp.z, d2 = (dx * dx + dy * dy + dz * dz) * inv * inv;
                    int l = 0, o = k * 3;
                    if (d2 > b.LodSwitch[o] * b.LodSwitch[o]) l = d2 > b.LodSwitch[o + 1] * b.LodSwitch[o + 1] ? (d2 > b.LodSwitch[o + 2] * b.LodSwitch[o + 2] ? 3 : 2) : 1;
                    _bucket[l][_count[l]++] = m;
                }

                for (int l = 0; l < 4; l++)
                    if (_count[l] > 0) Draw(b, l == 0 ? b.Mesh : b.Lods[l - 1] != null ? b.Lods[l - 1] : b.Mesh, _bucket[l], _count[l], cam);
            }
        }

        [Tooltip("Scales every LOD switch distance (2 = switch twice as far away = better quality; 0 = LODs off).")] public float LodBias = 1f;

        private void Draw(Batch b, Mesh mesh, Matrix4x4[] matrices, int count, Camera cam)
        {
            int subs = Mathf.Min(mesh.subMeshCount, b.Materials.Length);
            for (int s = 0; s < subs; s++)
            {
                if (b.Materials[s] == null) continue;
                if (!b.Materials[s].enableInstancing) b.Materials[s].enableInstancing = true; // RenderMeshInstanced throws (and aborts the whole camera render: black screen) on a material without instancing
                var rp = new RenderParams(b.Materials[s])
                {
                    camera = cam, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, worldBounds = b.Bounds, layer = gameObject.layer,
                };
                Graphics.RenderMeshInstanced(rp, mesh, s, matrices, count);
            }
        }
    }
}
