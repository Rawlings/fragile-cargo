using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Tunables of the invisible checkpoints.</summary>
    public static class CheckpointTuning
    {
        /// <summary>Spacing (m of track arc) between regular checkpoints.</summary>
        public const float SpacingMetres = 100f;
        /// <summary>A car this close (m, horizontally) to a checkpoint pose reaches it.</summary>
        public const float ReachRadius = 12f;
        /// <summary>...and within this height (m) of it (the route switchbacks over itself on the ridge).</summary>
        public const float ReachHeight = 6f;
        /// <summary>...or this far above it on a set piece (the winch hill's summit is ~8 m over the road), else its progress markers are never reached.</summary>
        public const float SetPieceReachHeight = 12f;
        /// <summary>Only the next few unreached checkpoints can be reached (no cutting across the map to a distant one).</summary>
        public const int Lookahead = 3;
        /// <summary>Regular checkpoints closer than this (m of arc) to a forced one are dropped.</summary>
        public const float MergeMetres = 35f;
        /// <summary>A set piece has a checkpoint this far past its end (m): where a rig that got through is put back.</summary>
        public const float ZoneExitMetres = 8f;
        /// <summary>Forced checkpoints for a bridge sit this far before its deck (m), so the rig is put on solid ground on the approach.</summary>
        public const float BridgeApproachMetres = 18f;
        /// <summary>Height above the track surface a rig is placed at.</summary>
        public const float Lift = 1.0f;
        /// <summary>No checkpoints in the last stretch to the dock (the barge ride starts there).</summary>
        public const float EndMarginMetres = 40f;
        /// <summary>Forced gate pose this far before every challenge / bridge zone start (m): recovery inside a zone puts the rig here.</summary>
        public const float ZoneGateMetres = 20f;
    }

    /// <summary>One checkpoint: where the rig is put back (on the track, facing along it).</summary>
    public readonly struct CheckpointPose
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly float Arc;
        public readonly bool Forced;

        public CheckpointPose(Vector3 position, Quaternion rotation, float arc, bool forced)
        {
            Position = position;
            Rotation = rotation;
            Arc = arc;
            Forced = forced;
        }
    }

    /// <summary>Pure rules for the invisible checkpoints derived from the level track: the pose list, and the forwards-only progress.</summary>
    [global::FragileCargo.Core.AllowStatic("Deterministic table built lazily from constants.")]
    public static class CheckpointRules
    {
        private static CheckpointPose[] _poses;
        private static bool[] _barrier;
        private static ILevel _cacheLevel;

        public static int Count => Poses.Length;

        public static CheckpointPose At(int index) => Poses[index];

        public static CheckpointPose At(ILevel level, int index) => PosesOf(level)[index];

        private static CheckpointPose[] Poses => PosesOf(LevelContext.Current);

        /// <summary>Poses and barrier flags are computed once per level; switching level rebuilds them.</summary>
        private static CheckpointPose[] PosesOf(ILevel level)
        {
            if (_poses == null || !ReferenceEquals(_cacheLevel, level))
            {
                _poses = Generate(level);
                _barrier = null;
                _cacheLevel = level;
            }

            return _poses;
        }

        public static bool IsBarrier(int index) => IsBarrier(LevelContext.Current, index);

        /// <summary>
        /// Barrier poses sit between a zone's gate (<see cref="CheckpointTuning.ZoneGateMetres"/> before its start) and its middle: progress cannot reach anything
        /// past the first unreached barrier, so a car that jumped a challenge or a gorge does not count the checkpoints beyond it.
        /// </summary>
        public static bool IsBarrier(ILevel level, int index)
        {
            CheckpointPose[] poses = PosesOf(level);
            if (_barrier == null)
            {
                ChallengeZone[] zones = ChallengeZones.For(level);
                var b = new bool[poses.Length];
                for (int i = 0; i < poses.Length; i++)
                    for (int z = 0; z < zones.Length; z++)
                        if (poses[i].Arc >= zones[z].Start - CheckpointTuning.ZoneGateMetres - 0.05f && poses[i].Arc <= zones[z].Mid + 0.05f) { b[i] = true; break; }
                _barrier = b;
            }

            return _barrier[index];
        }

        public static int LastIndexAtOrBefore(float arc) => LastIndexAtOrBefore(LevelContext.Current, arc);

        /// <summary>Index of the last pose at or before <paramref name="arc"/> (+ a little slack), -1 when none.</summary>
        public static int LastIndexAtOrBefore(ILevel level, float arc)
        {
            CheckpointPose[] poses = PosesOf(level);
            int found = -1;
            for (int i = 0; i < poses.Length && poses[i].Arc <= arc + 0.05f; i++) found = i;
            return found;
        }

        /// <summary>
        /// Is this arc on a challenge set piece or a bridge deck? Nothing may be put down there: the track height is under the ramps / walls / gap,
        /// so a rig dropped on it is inside solid geometry and gets flung.
        /// </summary>
        public static bool IsObstructed(ILevel level, float arc)
        {
            ChallengeZone[] zones = ChallengeZones.For(level);
            for (int z = 0; z < zones.Length; z++)
            {
                ChallengeZone c = zones[z];
                if (c.Bridge ? Mathf.Abs(arc - c.Mid) < (c.End - c.Start) * 0.5f - ChallengeZones.BridgeMargin + 2f : ChallengeZones.IsRaised(c.Name) && arc > c.Start - 6f && arc < c.End + 6f) return true;
            }

            return false;
        }

        public static int PlaceableAtOrBefore(int index) => PlaceableAtOrBefore(LevelContext.Current, index);

        /// <summary>The last checkpoint at or before <paramref name="index"/> where a rig can safely be put (progress markers inside a set piece are not).</summary>
        public static int PlaceableAtOrBefore(ILevel level, int index)
        {
            CheckpointPose[] poses = PosesOf(level);
            for (int i = index; i > 0; i--) if (!IsObstructed(level, poses[i].Arc)) return i;
            return 0;
        }

        public static CheckpointPose[] Generate() => Generate(LevelContext.Current);

        /// <summary>Checkpoint poses along the track: every <see cref="CheckpointTuning.SpacingMetres"/> of arc, plus the camps and the bridge approaches (forced).</summary>
        public static CheckpointPose[] Generate(ILevel level)
        {
            float length = level.TrackLength;
            var forced = new List<float>();
            Vector3[] camps = level.Checkpoints;
            for (int i = 0; i < camps.Length; i++)
            {
                Vector3 c = camps[i];
                if (level.NearestTrack(new Vector2(c.x, c.z), c.y, 40f, out _, out int idx)) forced.Add(level.TrackArc[idx]);
            }

            TrackCrossing[] crossings = level.Crossings;
            for (int i = 0; i < crossings.Length; i++)
            {
                TrackCrossing x = crossings[i];
                if (!level.NearestTrack(x.Center, x.DeckY, 40f, out _, out int idx)) continue;
                forced.Add(Mathf.Max(0f, level.TrackArc[idx] - x.Width * 0.5f - CheckpointTuning.BridgeApproachMetres));
            }

            ChallengeZone[] zones = ChallengeZones.For(level);
            for (int z = 0; z < zones.Length; z++)
            {
                forced.Add(Mathf.Max(1.5f, zones[z].Start - CheckpointTuning.ZoneGateMetres));
                forced.Add(zones[z].Mid);
                if (!zones[z].Bridge) forced.Add(zones[z].End + CheckpointTuning.ZoneExitMetres);
            }

            var arcs = new List<KeyValuePair<float, bool>>();
            for (float a = CheckpointTuning.SpacingMetres; a < length - CheckpointTuning.EndMarginMetres; a += CheckpointTuning.SpacingMetres)
            {
                bool near = false;
                for (int k = 0; k < forced.Count; k++) if (Mathf.Abs(forced[k] - a) < CheckpointTuning.MergeMetres) { near = true; break; }
                if (!near) arcs.Add(new KeyValuePair<float, bool>(a, false));
            }

            forced.Sort();
            float lastForced = -100f;
            for (int k = 0; k < forced.Count; k++)
            {
                if (forced[k] <= 1f || forced[k] >= length - CheckpointTuning.EndMarginMetres || forced[k] - lastForced < 4f) continue;
                arcs.Add(new KeyValuePair<float, bool>(forced[k], true));
                lastForced = forced[k];
            }

            arcs.Sort((p, q) => p.Key.CompareTo(q.Key));

            var result = new CheckpointPose[arcs.Count];
            for (int i = 0; i < arcs.Count; i++) result[i] = PoseAtArc(level, arcs[i].Key, arcs[i].Value);
            return result;
        }

        /// <summary>The pose on the track at an arc length (interpolated between polyline points; yaw along the tangent, level).</summary>
        public static CheckpointPose PoseAtArc(float arc, bool forced) => PoseAtArc(LevelContext.Current, arc, forced);

        public static CheckpointPose PoseAtArc(ILevel level, float arc, bool forced)
        {
            Vector2[] t = level.Track;
            float[] a = level.TrackArc;
            int hi = 1;
            while (hi < a.Length - 1 && a[hi] < arc) hi++;
            int lo = hi - 1;
            float span = Mathf.Max(a[hi] - a[lo], 1e-4f);
            float f = Mathf.Clamp01((arc - a[lo]) / span);
            Vector2 p = Vector2.Lerp(t[lo], t[hi], f);
            float y = Mathf.Lerp(level.TrackElev[lo], level.TrackElev[hi], f);
            int s = Mathf.Max(lo - 1, 0), e = Mathf.Min(hi + 1, t.Length - 1);
            Vector2 d = t[e] - t[s];
            if (d.sqrMagnitude < 1e-6f) d = Vector2.up;
            Quaternion rot = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y).normalized, Vector3.up);
            return new CheckpointPose(new Vector3(p.x, y + CheckpointTuning.Lift, p.y), rot, arc, forced);
        }

        /// <summary>Is <paramref name="position"/> at checkpoint <paramref name="index"/>?</summary>
        public static bool IsAt(int index, Vector3 position) => IsAt(LevelContext.Current, index, position);

        public static bool IsAt(ILevel level, int index, Vector3 position)
        {
            Vector3 c = PosesOf(level)[index].Position;
            float dx = position.x - c.x, dz = position.z - c.z;
            return dx * dx + dz * dz <= CheckpointTuning.ReachRadius * CheckpointTuning.ReachRadius
                && position.y - c.y >= -CheckpointTuning.ReachHeight
                && position.y - c.y <= (IsObstructed(level, PosesOf(level)[index].Arc) ? CheckpointTuning.SetPieceReachHeight : CheckpointTuning.ReachHeight);
        }
    }

    /// <summary>Forwards-only checkpoint progress (a plain struct: the server keeps one per run).</summary>
    public struct CheckpointProgress
    {
        private int _reached; // stored +1 so default = nothing reached

        /// <summary>Highest checkpoint reached, -1 before the first.</summary>
        public int Reached => _reached - 1;

        public bool HasPose => _reached > 0;

        /// <summary>Pose to put a rig back at (only valid when <see cref="HasPose"/>).</summary>
        public CheckpointPose LastReachedPose => CheckpointRules.At(CheckpointRules.PlaceableAtOrBefore(Mathf.Max(_reached - 1, 0)));

        public void Reset() => _reached = 0;

        /// <summary>Dev warp: progress becomes exactly this checkpoint (may go backwards).</summary>
        public void SetReached(int index) => _reached = Mathf.Clamp(index, -1, CheckpointRules.Count - 1) + 1;

        /// <summary>Feed a car position; reaches the furthest of the next few unreached checkpoints it stands at. Returns true when progress advanced.</summary>
        public bool Update(Vector3 position)
        {
            int count = CheckpointRules.Count;
            int last = Mathf.Min(_reached + CheckpointTuning.Lookahead, count) ; // exclusive upper bound; _reached = index of the next unreached
            int best = -1;
            for (int i = _reached; i < last; i++)
            {
                if (CheckpointRules.IsAt(i, position)) best = i;
                if (CheckpointRules.IsBarrier(i)) break; // nothing past an unreached gate / zone middle counts (no skipping a challenge by jumping it)
            }

            if (best < 0) return false;
            _reached = best + 1;
            return true;
        }
    }
}
