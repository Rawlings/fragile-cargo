using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Tunables of the fall / stuck recovery (the route is elevated 0..90 m, so falling is judged relative to what is below, never by an absolute height alone).</summary>
    public static class RecoveryTuning
    {
        /// <summary>Recover when this far below the last safe grounded position (m).</summary>
        public const float FallBelowSafe = 25f;
        /// <summary>...or this far below the terrain surface under the car (m).</summary>
        public const float FallBelowTerrain = 20f;
        /// <summary>Upside down: up.y below this for FlippedSeconds recovers.</summary>
        public const float FlippedUpDot = 0.2f;
        public const float FlippedSeconds = 3f;
        /// <summary>Trying to drive (forward or reverse) but within StuckMoveMetres of one spot for this long recovers.</summary>
        public const float StuckSeconds = 12f;
        public const float StuckMoveMetres = 6f; // wider than one rock back and forth
        public const float ThrottlePressed = 0.3f;
        /// <summary>Throttle counts as 'held' for this long after the last press (a driver pumping the pedal is still trying).</summary>
        public const float ThrottleMemorySeconds = 2f;
        /// <summary>Further than this from the track polyline (m) recovers.</summary>
        public const float OffTrackMetres = 80f;
        /// <summary>A grounded, upright car this close to the track (m, horizontally) and within SafeYTolerance of its elevation is a safe place.</summary>
        public const float SafeNearTrack = 6f;
        public const float SafeYTolerance = 4f;
        public const float SafeMinUpDot = 0.85f;
        public const int SafeMinWheels = 3;
        /// <summary>Recovery puts the rig this many polyline points (~6 m each) behind the last safe point.</summary>
        public const int RecoverBackPoints = 3;
        /// <summary>A car this close (m of arc) before / after a challenge or bridge zone still counts as inside it for recovery.</summary>
        public const float ZoneSlackMetres = 15f;
        /// <summary>Extra height (m) above the track surface when placing the rig.</summary>
        public const float RecoverLift = 0.4f;
        /// <summary>Crate integrity lost to a stuck / flip recovery (a fall costs RespawnConfig.CratePenalty).</summary>
        public const float StuckCratePenalty = 5f;
    }

    /// <summary>Pure rules for recovery: where the safe track point is, whether a body has fallen out of the level, and where to put the rig back.</summary>
    public static class RecoveryRules
    {
        /// <summary>Is this a safe place to come back to? (On the track layer, upright, wheels on something.)</summary>
        public static bool IsSafeSpot(Vector3 position, float upDot, int groundedWheels, out int trackIndex) => IsSafeSpot(LevelContext.Current, position, upDot, groundedWheels, out trackIndex);

        public static bool IsSafeSpot(ILevel level, Vector3 position, float upDot, int groundedWheels, out int trackIndex)
        {
            trackIndex = -1;
            if (groundedWheels < RecoveryTuning.SafeMinWheels || upDot < RecoveryTuning.SafeMinUpDot) return false;
            if (!level.NearestTrack(new Vector2(position.x, position.z), position.y, RecoveryTuning.SafeNearTrack, out _, out int idx)) return false;
            if (Mathf.Abs(position.y - level.TrackElev[idx]) > RecoveryTuning.SafeYTolerance) return false;
            trackIndex = idx;
            return true;
        }

        /// <summary>True when a person on foot is in the river (feet below the surface within the river zone): they respawn aboard instead of swimming.</summary>
        public static bool IsInRiver(Vector3 feet, float waterY) => IsInRiver(LevelContext.Current, feet, waterY);

        public static bool IsInRiver(ILevel level, Vector3 feet, float waterY) => level.InWaterZone(feet) && feet.y < waterY - 0.5f;

        /// <summary>Has the body fallen out of the level? <paramref name="safeY"/> is the last safe position's height (NaN when none yet); <paramref name="terrainY"/> the terrain height below (NaN to skip).</summary>
        public static bool HasFallen(Vector3 position, float absoluteKillHeight, float safeY, float terrainY)
        {
            if (float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsNaN(position.z)) return true;
            if (float.IsInfinity(position.x) || float.IsInfinity(position.y) || float.IsInfinity(position.z)) return true;
            if (position.y < absoluteKillHeight) return true;
            if (!float.IsNaN(safeY) && position.y < safeY - RecoveryTuning.FallBelowSafe) return true;
            if (!float.IsNaN(terrainY) && position.y < terrainY - RecoveryTuning.FallBelowTerrain) return true;
            return false;
        }

        /// <summary>
        /// Is the body at the bottom of a deep ravine (the gorge)? The generic fall rules need 20-25 m, more than the gorge is deep, so a rig that fell through a
        /// collapsed bridge would sit at the bottom forever. True when it is between the lips of a crossing deeper than 8 m (along the track), within 110 m of
        /// it, and more than 60 % of the depth below the deck.
        /// </summary>
        public static bool IsInDeepRavine(Vector3 position) => IsInDeepRavine(LevelContext.Current, position);

        public static bool IsInDeepRavine(ILevel level, Vector3 position)
        {
            TrackCrossing[] crossings = level.Crossings;
            for (int i = 0; i < crossings.Length; i++)
            {
                TrackCrossing c = crossings[i];
                if (c.Depth < 8f) continue;
                float rx = position.x - c.Center.x, rz = position.z - c.Center.y;
                if (rx * rx + rz * rz > 110f * 110f) continue;
                float along = Mathf.Abs(rx * c.Dir.x + rz * c.Dir.y);
                if (along < c.LipHalf + 1f && position.y < c.DeckY - c.Depth * 0.6f) return true;
            }

            return false;
        }

        /// <summary>Arc length of the track point nearest to <paramref name="position"/> (within <see cref="RecoveryTuning.OffTrackMetres"/>), false when too far.</summary>
        public static bool TryArcOf(Vector3 position, out float arc) => TryArcOf(LevelContext.Current, position, out arc);

        public static bool TryArcOf(ILevel level, Vector3 position, out float arc)
        {
            arc = 0f;
            if (!level.NearestTrack(new Vector2(position.x, position.z), position.y, RecoveryTuning.OffTrackMetres, out _, out int idx)) return false;
            arc = level.TrackArc[idx];
            return true;
        }

        /// <summary>
        /// A car inside (or within <see cref="RecoveryTuning.ZoneSlackMetres"/> of) a challenge / bridge zone is put back BEFORE it so it must redo it: the last
        /// checkpoint pose at least <see cref="CheckpointTuning.ZoneGateMetres"/> before the zone start. False outside every zone (caller keeps its usual pose).
        /// </summary>
        public static bool PoseBeforeZone(float carArc, out ChallengeZone zone, out CheckpointPose pose) => PoseBeforeZone(LevelContext.Current, carArc, out zone, out pose);

        public static bool PoseBeforeZone(ILevel level, float carArc, out ChallengeZone zone, out CheckpointPose pose)
        {
            ChallengeZone[] zones = ChallengeZones.For(level);
            for (int i = 0; i < zones.Length; i++)
            {
                zone = zones[i];
                if (carArc < zone.Start - RecoveryTuning.ZoneSlackMetres || carArc > zone.End + RecoveryTuning.ZoneSlackMetres) continue;
                int idx = CheckpointRules.LastIndexAtOrBefore(level, zone.Start - CheckpointTuning.ZoneGateMetres);
                if (idx < 0) continue;
                pose = CheckpointRules.At(level, CheckpointRules.PlaceableAtOrBefore(level, idx));
                return true;
            }

            zone = default;
            pose = default;
            return false;
        }

        /// <summary>Is this the gorge bridge zone (the one whose bridge is restored when the rig is put back before it)?</summary>
        public static bool IsGorgeZone(ChallengeZone zone) => zone.Bridge && zone.Name == "gorge";

        /// <summary>The track point to put the rig on for a safe index: a few points back so the car can re-approach. Pose looks along the track.</summary>
        public static void RecoverPose(int safeIndex, out Vector3 position, out Quaternion rotation) => RecoverPose(LevelContext.Current, safeIndex, out position, out rotation);

        public static void RecoverPose(ILevel level, int safeIndex, out Vector3 position, out Quaternion rotation)
        {
            Vector2[] track = level.Track;
            int idx = Mathf.Clamp(safeIndex - RecoveryTuning.RecoverBackPoints, 0, track.Length - 1);
            Vector2 p = track[idx];
            position = new Vector3(p.x, level.TrackElev[idx] + RecoveryTuning.RecoverLift, p.y);
            int a = Mathf.Max(idx - 1, 0), b = Mathf.Min(idx + 2, track.Length - 1);
            Vector2 d = track[b] - track[a];
            if (d.sqrMagnitude < 1e-6f) d = Vector2.up;
            // Level with the road: yaw only (the car settles onto the slope; a pitched spawn buried the trailer in the hill).
            rotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y).normalized, Vector3.up);
        }
    }

    /// <summary>Per-car stuck / flipped watch (server). Feed it every step; it returns the reason once, then rearms after <see cref="Reset"/>.</summary>
    public struct StuckDetector
    {
        private float _flipped, _still, _sinceThrottle;
        private Vector3 _anchor;
        private bool _hasAnchor;

        public RecoveryReason Step(float dt, float upDot, float throttle, Vector3 position)
        {
            _flipped = upDot < RecoveryTuning.FlippedUpDot ? _flipped + dt : 0f;
            if (_flipped >= RecoveryTuning.FlippedSeconds) return RecoveryReason.Flipped;

            if (!_hasAnchor || (position - _anchor).sqrMagnitude > RecoveryTuning.StuckMoveMetres * RecoveryTuning.StuckMoveMetres)
            {
                _anchor = position;
                _hasAnchor = true;
                _still = 0f;
                _sinceThrottle = 99f;
            }

            _sinceThrottle = Mathf.Abs(throttle) > RecoveryTuning.ThrottlePressed ? 0f : _sinceThrottle + dt;
            if (_sinceThrottle > RecoveryTuning.ThrottleMemorySeconds) _still = 0f;
            else _still += dt;
            return _still >= RecoveryTuning.StuckSeconds ? RecoveryReason.Stuck : RecoveryReason.None;
        }

        public void Reset()
        {
            _flipped = _still = 0f;
            _sinceThrottle = 99f;
            _hasAnchor = false;
        }
    }
}
