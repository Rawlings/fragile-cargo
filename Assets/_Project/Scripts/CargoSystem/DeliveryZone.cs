using UnityEngine;

namespace FragileCargo.CargoSystem
{
    /// <summary>
    /// Pure delivery rule: the crate counts as delivered once it has stayed inside the zone, nearly still, for a while.
    /// Requiring it to settle stops a crate flung through the zone at speed (or merely driven past) from counting.
    /// </summary>
    public struct DeliveryRule
    {
        public float SettledSeconds;
        public bool Delivered;

        /// <summary>Advances one step. Returns true on the step the delivery completes.</summary>
        public bool Step(bool inside, float speed, float dt, float requiredSeconds, float maxSpeed)
        {
            if (Delivered) return false;
            if (inside && speed <= maxSpeed)
            {
                SettledSeconds += dt;
                if (SettledSeconds >= requiredSeconds)
                {
                    Delivered = true;
                    return true;
                }
            }
            else
            {
                SettledSeconds = 0f;
            }

            return false;
        }
    }

    /// <summary>A box-shaped delivery area (scene data). Network-agnostic: the host evaluates crates against it.</summary>
    public sealed class DeliveryZone : MonoBehaviour
    {
        [Tooltip("Zone size in metres (local X/Y/Z).")]
        public Vector3 Size = new Vector3(8f, 4f, 8f);
        [Tooltip("The crate must stay inside for this long (s)...")]
        [Min(0f)] public float SettleSeconds = 1.5f;
        [Tooltip("...moving no faster than this (m/s).")]
        [Min(0f)] public float MaxSpeed = 0.75f;

        public bool Contains(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            Vector3 half = Size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, Size);
        }
    }
}
