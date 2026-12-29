using UnityEngine;

namespace FragileCargo.Core.Build
{
    /// <summary>Team rule (owner 2026-12-13): a long plank is too heavy for one pair of hands, so laying it needs a second player at the other end. Pure and host-checked.</summary>
    public static class HeavyCarry
    {
        /// <summary>Planks at least this long (m) need a helper.</summary>
        public const float HeavyLength = 6f;
        /// <summary>The helper must be within this many metres of the plank's middle (the far end of an 8 m plank is 4 m away).</summary>
        public const float HelperReach = 7f;

        public static bool NeedsHelper(BuildKind kind, float length) => (kind == BuildKind.FreeLongPlank || kind == BuildKind.FreeLog) && length >= HeavyLength;

        /// <summary>True when the placement may go ahead: not heavy, or a game of one (nobody to ask), or a mate is in reach.</summary>
        public static bool Allowed(BuildKind kind, float length, int playersInGame, bool helperInReach) => !NeedsHelper(kind, length) || playersInGame <= 1 || helperInReach;
    }
}
