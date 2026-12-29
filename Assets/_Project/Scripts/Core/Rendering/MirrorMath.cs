using UnityEngine;

namespace FragileCargo.Core.Rendering
{
    /// <summary>
    /// The geometry of a flat mirror (a water surface here): where the reflection camera stands and the clip plane that keeps everything
    /// under the surface out of the picture. Pure so it is testable.
    /// </summary>
    public static class MirrorMath
    {
        public static Vector3 ReflectPoint(Vector3 point, Vector3 planePoint, Vector3 normal) => point - 2f * Vector3.Dot(point - planePoint, normal) * normal;

        public static Vector3 ReflectDirection(Vector3 direction, Vector3 normal) => direction - 2f * Vector3.Dot(direction, normal) * normal;

        /// <summary>The mirror plane as a clip plane in the reflection camera's space (for an oblique near plane). The normal points to the kept side.</summary>
        public static Vector4 CameraSpacePlane(Matrix4x4 worldToCamera, Vector3 planePoint, Vector3 normal, float offset = 0.01f)
        {
            Vector3 p = worldToCamera.MultiplyPoint(planePoint + normal * offset);
            Vector3 n = worldToCamera.MultiplyVector(normal).normalized;
            return new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n));
        }
    }
}
