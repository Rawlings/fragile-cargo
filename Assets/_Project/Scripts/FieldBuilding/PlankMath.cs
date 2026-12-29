using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>A place a plank can rest on: one edge of a gap.</summary>
    public readonly struct PlankAnchor
    {
        public readonly Vector3 Position;

        public PlankAnchor(Vector3 position)
        {
            Position = position;
        }
    }

    public readonly struct PlankPose
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly float Gap;

        public PlankPose(Vector3 position, Quaternion rotation, float gap)
        {
            Position = position;
            Rotation = rotation;
            Gap = gap;
        }
    }

    /// <summary>Pure placement and failure rules, so they are testable without physics and identical on host and clients.</summary>
    public static class PlankMath
    {
        /// <summary>Folds one anchor into the running smallest load scale (start from <see cref="float.MaxValue"/>; an anchor beyond <paramref name="radius"/> is ignored).</summary>
        public static float FoldLoadScale(float best, Vector3 anchorPos, float anchorScale, Vector3 near, float radius)
            => (anchorPos - near).sqrMagnitude < radius * radius && anchorScale < best ? anchorScale : best;

        /// <summary>Folds one anchor into the running largest width scale (start from 1: a plank is never narrower than the base width).</summary>
        public static float FoldWidthScale(float best, Vector3 anchorPos, float anchorScale, Vector3 near, float radius)
            => (anchorPos - near).sqrMagnitude < radius * radius && anchorScale > best ? anchorScale : best;

        /// <summary>
        /// Finds the pair of anchors near the aim point that a plank of this length can bridge (gap between MinimumGap and
        /// Length - 2*MinimumBearing). Of the valid pairs, picks the one whose midpoint is closest to the aim point.
        /// The plank is laid along the line between the anchors, centred on it.
        /// </summary>
        public static bool TrySnap(Vector3 aimPoint, IReadOnlyList<PlankAnchor> anchors, PlankConfig config, out PlankPose pose)
        {
            pose = default;
            if (anchors == null) return false;

            float bestScore = float.MaxValue;
            float maxGap = config.Length - 2f * config.MinimumBearing;
            for (int i = 0; i < anchors.Count; i++)
            {
                for (int j = i + 1; j < anchors.Count; j++)
                {
                    Vector3 a = anchors[i].Position, b = anchors[j].Position;
                    float gap = Vector3.Distance(a, b);
                    if (gap < config.MinimumGap || gap > maxGap) continue;

                    Vector3 mid = (a + b) * 0.5f;
                    float distance = Vector3.Distance(mid, aimPoint);
                    if (distance > config.AimRadius || distance >= bestScore) continue;

                    Vector3 along = (b - a) / gap;
                    // Keep the plank's up as close to world up as the slope allows.
                    Vector3 side = Vector3.Cross(Vector3.up, along);
                    if (side.sqrMagnitude < 1e-6f) continue; // anchors stacked vertically: nothing to span
                    Vector3 up = Vector3.Cross(along, side.normalized);
                    pose = new PlankPose(mid, Quaternion.LookRotation(along, up), gap);
                    bestScore = distance;
                }
            }

            return bestScore < float.MaxValue;
        }
    }

    /// <summary>Failure state of one plank: time spent above its load limit. Pure so it can be reconciled/replayed.</summary>
    public struct PlankState
    {
        public float OverloadSeconds;
        public bool Broken;

        /// <summary>Advances one step with the load measured during it. Returns true on the step the plank breaks.</summary>
        public bool Step(float loadNewtons, float dt, float loadLimit, float allowedOverloadSeconds)
        {
            if (Broken) return false;
            if (float.IsNaN(loadNewtons)) loadNewtons = 0f;

            if (loadNewtons > loadLimit)
            {
                OverloadSeconds += dt;
                if (OverloadSeconds >= allowedOverloadSeconds)
                {
                    Broken = true;
                    return true;
                }
            }
            else
            {
                // Recover slowly so repeated short spikes still add up.
                OverloadSeconds = Mathf.Max(0f, OverloadSeconds - dt * 0.5f);
            }

            return false;
        }
    }
}
