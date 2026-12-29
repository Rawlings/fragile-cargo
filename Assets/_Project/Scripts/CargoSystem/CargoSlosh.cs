using UnityEngine;

namespace FragileCargo.CargoSystem
{
    /// <summary>
    /// A damped spring that models a loose load sliding around inside the crate: the load's offset (local X/Z) is pushed opposite to the
    /// crate's acceleration and pulled back to the middle. Pure and deterministic — state in, state out — so it can be predicted and reconciled.
    /// Hidden state for prediction: <see cref="Offset"/>, <see cref="Velocity"/> and the crate's previous velocity (kept by the caller).
    /// </summary>
    public struct CargoSlosh
    {
        public Vector2 Offset;
        public Vector2 Velocity;

        /// <summary>Advances one fixed step. <paramref name="localAcceleration"/> is the crate's acceleration in its own frame (x = right, y = forward).</summary>
        public void Step(Vector2 localAcceleration, float dt, float stiffness, float damping, float gain, float maxOffset)
        {
            if (maxOffset <= 0f || dt <= 0f)
            {
                Offset = Velocity = Vector2.zero;
                return;
            }

            if (float.IsNaN(localAcceleration.x) || float.IsNaN(localAcceleration.y)) localAcceleration = Vector2.zero;

            // offset'' = -k*offset - c*offset' - gain*a   (the load lags behind the crate's acceleration)
            Vector2 accel = -stiffness * Offset - damping * Velocity - gain * localAcceleration;
            Velocity += accel * dt;
            Offset += Velocity * dt;

            float length = Offset.magnitude;
            if (length > maxOffset)
            {
                // Hit the wall of the crate: stop the outward part of the motion.
                Vector2 direction = Offset / length;
                Offset = direction * maxOffset;
                float outward = Vector2.Dot(Velocity, direction);
                if (outward > 0f) Velocity -= direction * outward;
            }
        }
    }
}
