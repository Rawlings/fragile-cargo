using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>Pure buoyancy-lite maths, kept free of physics so it is unit-testable.</summary>
    public static class BargeMath
    {
        /// <summary>
        /// Upward force (N) of one buoyancy spring. Depth is how far below the water surface the point is (negative = above water -> 0).
        /// The depth is clamped to <paramref name="maxDepth"/> so a fully submerged hull stops gaining lift. Damping opposes vertical speed
        /// but never pulls the point down (water cannot suck), so the result is never negative.
        /// </summary>
        public static float SpringForce(float depth, float verticalSpeed, float stiffness, float damping, float maxDepth)
        {
            if (!(depth > 0f)) return 0f; // also rejects NaN
            float clamped = Mathf.Min(depth, maxDepth);
            return Mathf.Max(0f, stiffness * clamped - damping * verticalSpeed);
        }

        /// <summary>Per-point stiffness so that <paramref name="points"/> springs carry <paramref name="mass"/> at <paramref name="draft"/> metres of depth.</summary>
        public static float StiffnessForDraft(float mass, int points, float draft, float gravity)
        {
            return mass * gravity / (Mathf.Max(1, points) * Mathf.Max(0.001f, draft));
        }

        /// <summary>Damping coefficient giving <paramref name="fraction"/> of critical damping for a mass held by <paramref name="points"/> springs of this stiffness.</summary>
        public static float CriticalDamping(float mass, int points, float stiffness, float fraction)
        {
            float perPointMass = mass / Mathf.Max(1, points);
            return fraction * 2f * Mathf.Sqrt(stiffness * perPointMass);
        }
    }
}
