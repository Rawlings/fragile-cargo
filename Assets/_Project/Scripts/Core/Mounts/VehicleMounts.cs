using System;
using UnityEngine;

namespace FragileCargo.Core.Mounts
{
    /// <summary>
    /// The installed mounts of one vehicle as plain state (no networking): the networking layer writes <see cref="Mask"/> (host truth, replicated), art, lights and anything else
    /// listens to <see cref="Changed"/>. Lives on the vehicle root; <see cref="Of"/> finds it from any child.
    /// </summary>
    public sealed class VehicleMounts : MonoBehaviour
    {
        public byte Mask { get; private set; }

        public event Action<byte> Changed;

        public static VehicleMounts Of(Component c) => c != null ? c.GetComponentInParent<VehicleMounts>() : null;

        public bool Has(MountId id) => Mask.Has(id);

        /// <summary>The winch cable: true while reeling, with the world position of the tree/post it is hooked to (set by the networking layer from replicated state).</summary>
        public bool WinchOn { get; private set; }

        public Vector3 WinchAnchor { get; private set; }

        public void SetWinch(bool on, Vector3 anchor)
        {
            WinchOn = on;
            WinchAnchor = anchor;
        }

        public void Set(byte mask)
        {
            if (mask == Mask) return;
            Mask = mask;
            Changed?.Invoke(mask);
        }
    }
}
