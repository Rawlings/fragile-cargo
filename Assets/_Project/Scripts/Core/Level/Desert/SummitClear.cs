using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Owner 2026-12-18: the start plateau of the desert pyramid shows only the rig (bus, trailer, crate), the players and the floor. This is the single data-driven zone
    /// every desert builder asks before placing anything decorative or loose near the spawn, and the zone the post-build sweep (DesertSummitClear) empties.
    /// The zone is the summit plateau plus the first terrace below it, within <see cref="Radius"/> metres of the plateau centre.
    /// </summary>
    public static class SummitClear
    {
        public const float Radius = 45f;
        /// <summary>Metres below the plateau that still count (the first terrace is one tier lower).</summary>
        public const float DepthBelow = PyramidLayout.TierH + 0.7f;

        public static bool Contains(float x, float y, float z)
        {
            float dx = x - PyramidLayout.Center.x, dz = z - PyramidLayout.Center.y;
            return dx * dx + dz * dz <= Radius * Radius && y >= PyramidLayout.SummitY - DepthBelow;
        }

        public static bool Contains(Vector3 p) => Contains(p.x, p.y, p.z);

        /// <summary>First index along the level's track that lies outside the zone (the first roadside spot clear of the plaza), or 0 when none does.</summary>
        public static int FirstTrackIndexOutside(ILevel level)
        {
            for (int i = 0; i < level.Track.Length; i++)
                if (!Contains(level.Track[i].x, level.TrackElev[i], level.Track[i].y)) return i;
            return 0;
        }
    }
}
