using System;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Where a carried package may be put down, in preference order: the drawn carry point (no pop), behind the carrier, then just ahead of the carrier at foot height. Pure, so it is unit-tested.</summary>
    public static class DropSpots
    {
        public const int Count = 3;

        /// <summary>Index returned by a forced choice when every spot is blocked: just above the carrier's head (<see cref="AboveHead"/>).</summary>
        public const int AboveHeadIndex = 3;

        /// <summary>Last-resort spot, a box height over the carrier's head: the box falls clear of walls and trailer sides.</summary>
        public static Vector3 AboveHead(Vector3 feet) => feet + Vector3.up * (PickupTuning.BoxSize.y * 0.5f + 1.7f);

        /// <summary>Centre of candidate <paramref name="index"/> for a carrier standing at <paramref name="feet"/> facing <paramref name="yawDegrees"/>.</summary>
        public static Vector3 Candidate(int index, Vector3 feet, float yawDegrees)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
            float halfY = PickupTuning.BoxSize.y * 0.5f;
            switch (index)
            {
                case AboveHeadIndex: return AboveHead(feet);
                case 0: return feet + rot * PickupTuning.CarryOffset;
                case 1: return feet + rot * new Vector3(0f, PickupTuning.CarryOffset.y, -(PickupTuning.BoxSize.z * 0.5f + 0.45f));
                default: return feet + rot * new Vector3(0f, halfY + 0.05f, PickupTuning.BoxSize.z * 0.5f + 0.4f);
            }
        }

        /// <summary>Index of the first unblocked candidate, or -1 when every spot is blocked (the drop is refused and the player keeps the box).</summary>
        public static int Choose(Vector3 feet, float yawDegrees, Func<Vector3, bool> isBlocked, bool force = false)
        {
            for (int i = 0; i < Count; i++)
                if (!isBlocked(Candidate(i, feet, yawDegrees))) return i;
            return force ? AboveHeadIndex : -1; // forced (the carrier is leaving): never refuse, never inside geometry
        }
    }
}
