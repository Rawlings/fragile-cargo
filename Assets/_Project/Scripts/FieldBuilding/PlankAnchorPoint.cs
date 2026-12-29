using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Marks one edge of a gap a plank can rest on (level designers place these in pairs). Registers itself so the server can
    /// gather every anchor without a scene search.
    /// </summary>
    public sealed class PlankAnchorPoint : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Registry.Clear();
        }

        /// <summary>A plank laid on this anchor carries only this share of its normal load limit (1 = a sound plank, canyon ledge bridge: less).</summary>
        public float LoadScale = 1f;

        /// <summary>A plank laid on this anchor is this many times wider than <see cref="PlankConfig.Width"/> (1 = normal; the wadi pond is forgiving of a sloppy line). Scene data, so host and clients derive the same width from the plank position.</summary>
        public float WidthScale = 1f;

        private static readonly List<PlankAnchorPoint> Registry = new List<PlankAnchorPoint>();

        private void OnEnable() => Registry.Add(this);

        private void OnDisable() => Registry.Remove(this);

        /// <summary>Appends every live anchor to <paramref name="into"/> (cleared first). Allocation-free once the list has grown.</summary>
        public static void Collect(List<PlankAnchor> into)
        {
            into.Clear();
            for (int i = 0; i < Registry.Count; i++) into.Add(new PlankAnchor(Registry[i].transform.position));
        }

        /// <summary>Smallest <see cref="LoadScale"/> among anchors within <paramref name="radius"/> m of <paramref name="position"/> (1 when none).</summary>
        public static float LoadScaleNear(Vector3 position, float radius)
        {
            float best = float.MaxValue;   // not 1: a sound span (DesertChallengeKit.SoundPlankScale 2.0) must RAISE the limit, only a lower scale crumbles
            for (int i = 0; i < Registry.Count; i++)
                best = PlankMath.FoldLoadScale(best, Registry[i].transform.position, Registry[i].LoadScale, position, radius);
            return best == float.MaxValue ? 1f : best;
        }

        /// <summary>Largest <see cref="WidthScale"/> among anchors within <paramref name="radius"/> m of <paramref name="position"/> (1 when none).</summary>
        public static float WidthScaleNear(Vector3 position, float radius)
        {
            float best = 1f;
            for (int i = 0; i < Registry.Count; i++)
                best = PlankMath.FoldWidthScale(best, Registry[i].transform.position, Registry[i].WidthScale, position, radius);
            return best;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, 0.3f);
        }
    }
}
