using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Is there room for a hand-placed piece here? Used by the owner's ghost (red / green) and, with the same numbers, by the host before it accepts a put-down.</summary>
    public static class BuildProbe
    {
        private static readonly Collider[] Hits = new Collider[24];

        /// <summary>Fraction of the half extents that counts as "inside": resting ON things is fine, burying the piece in them is not.</summary>
        public const float Shrink = 0.8f;

        /// <summary>True when nothing solid (except a player's own character) overlaps the shrunk box.</summary>
        public static bool IsClear(Vector3 centre, Quaternion rotation, Vector3 half, float shrink = Shrink) => Blocker(centre, rotation, half, shrink) == null;

        /// <summary>The first solid thing inside the shrunk box, or null when clear.</summary>
        public static Collider Blocker(Vector3 centre, Quaternion rotation, Vector3 half, float shrink = Shrink)
        {
            int n = Physics.OverlapBoxNonAlloc(centre, half * shrink, Hits, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Hits[i] is CharacterController) continue;
                return Hits[i];
            }

            return null;
        }

        /// <summary>Short player-facing name of what is in the way ("the bus", "the trailer", "the crate", "another piece", "the ground"), for the refusal reason.</summary>
        public static string Describe(Collider c)
        {
            if (c == null) return "something";
            if (c.GetComponentInParent<NetworkedVehicle>() != null) return "the bus";
            if (c.GetComponentInParent<NetworkedTrailer>() != null) return "the trailer";
            if (c.GetComponentInParent<NetworkedCrate>() != null) return "the crate";
            if (c.GetComponentInParent<NetworkedBuildPiece>() != null) return "another piece";
            if (c is TerrainCollider) return "the ground";
            return "a solid object";
        }

        /// <summary>"No room: the bus is in the way", or null when clear.</summary>
        public static string BlockedReason(Vector3 centre, Quaternion rotation, Vector3 half)
        {
            Collider b = Blocker(centre, rotation, half);
            return b == null ? null : "No room: " + Describe(b) + " is in the way";
        }

        /// <summary>
        /// Lifts the pose straight up (steps of 5 cm, up to <paramref name="maxLift"/>) until it is clear; this is how a plank laid on lumpy ground ends up resting on the highest bump
        /// instead of inside it. Returns false when even the highest try is blocked.
        /// </summary>
        public static bool LiftUntilClear(ref Vector3 centre, Quaternion rotation, Vector3 half, float maxLift = 1.5f)
        {
            for (float lift = 0f; lift <= maxLift + 0.001f; lift += 0.05f)
            {
                Vector3 c = centre + Vector3.up * lift;
                if (!IsClear(c, rotation, half)) continue;
                centre = c;
                return true;
            }

            return false;
        }
    }
}
