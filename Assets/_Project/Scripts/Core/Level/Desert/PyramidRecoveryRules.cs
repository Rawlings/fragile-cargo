using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Tunables for falling through the pyramid (data, not magic numbers).</summary>
    public static class PyramidRecoveryTuning
    {
        /// <summary>A body this far (m) under the surface is NOT in the descent (it fell through something): normal fall rules apply.</summary>
        public const float BelowSurfaceSlack = 2f;
        /// <summary>A body this far (m) above the surface is airborne past the pyramid (a launch): the fall watch keeps its old baseline.</summary>
        public const float AboveSurfaceSlack = 30f;
        /// <summary>A player on foot more than this many metres above/below the rig (on the pyramid) counts as cut off from it.</summary>
        public const float FootCutOffHeight = 8f;
        /// <summary>...or this far horizontally.</summary>
        public const float FootCutOffDistance = 70f;
        /// <summary>Seconds a player must stay cut off (after any ragdoll ended) before the host carries them to the rig.</summary>
        public const float FootCutOffSeconds = 2.5f;
    }

    /// <summary>
    /// Pure rules for the pyramid descent. The footprint IS the legitimate way down (the owner removed the railings: drive or walk off any edge), so a fall that stays
    /// inside it must never be judged a "Fell" / "OffTrack" recovery, and on-foot players who end up on a different terrace than the rig are carried to it.
    /// </summary>
    public static class PyramidRecoveryRules
    {
        /// <summary>Is this body inside the pyramid footprint, resting on or flying just over its surface (so a drop here is part of the descent)?</summary>
        public static bool InDescent(Vector3 p)
        {
            if (float.IsNaN(p.x + p.y + p.z)) return false;
            if (!PyramidLayout.IsOn(p.x, p.z)) return false;
            float surface = PyramidLayout.Height(p.x, p.z);
            return p.y >= surface - PyramidRecoveryTuning.BelowSurfaceSlack && p.y <= surface + PyramidRecoveryTuning.AboveSurfaceSlack;
        }

        /// <summary>The fall-watch baseline: inside the descent it follows the body down (never stale from a terrace several drops above); elsewhere it is unchanged.</summary>
        public static float SafeY(Vector3 p, float currentSafeY) => InDescent(p) ? p.y : currentSafeY;

        /// <summary>Should the host carry this on-foot player to the rig? True when either end is on the pyramid and the player is cut off by height or distance.</summary>
        public static bool IsCutOffOnFoot(Vector3 player, Vector3 rig)
        {
            if (!PyramidLayout.IsOn(player.x, player.z) && !PyramidLayout.IsOn(rig.x, rig.z)) return false;
            if (Mathf.Abs(player.y - rig.y) > PyramidRecoveryTuning.FootCutOffHeight) return true;
            float dx = player.x - rig.x, dz = player.z - rig.z;
            return dx * dx + dz * dz > PyramidRecoveryTuning.FootCutOffDistance * PyramidRecoveryTuning.FootCutOffDistance;
        }

        /// <summary>Accumulates cut-off time; returns true once it has lasted long enough (and the player is standing, not limp). Pass <paramref name="blocked"/> true while ragdolled / seated.</summary>
        public static bool Tick(ref float cutOffFor, float dt, bool cutOff, bool blocked)
        {
            if (!cutOff) { cutOffFor = 0f; return false; }
            if (blocked) return false;   // the ragdoll plays out and the timer keeps its value: the carry comes right after the get-up
            cutOffFor += dt;
            if (cutOffFor < PyramidRecoveryTuning.FootCutOffSeconds) return false;
            cutOffFor = 0f;
            return true;
        }
    }
}
