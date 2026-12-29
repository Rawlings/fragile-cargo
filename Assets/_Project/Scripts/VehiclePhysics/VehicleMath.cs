using UnityEngine;

namespace FragileCargo.VehiclePhysics
{
    /// <summary>
    /// Pure, allocation-free vehicle formulas. No Unity scene access, so they are EditMode-testable and safe to
    /// call from prediction/re-simulation code. Forces in newtons, speeds in m/s, lengths in metres.
    /// </summary>
    public static class VehicleMath
    {
        public const float Gravity = 9.81f;

        /// <summary>Spring + damper. Returns a non-negative push (a wheel can never pull the body down).</summary>
        public static float SpringForce(float restLength, float currentLength, float previousLength, float dt,
            float stiffness, float damping)
        {
            float compression = restLength - currentLength;
            float compressionSpeed = dt > 0f ? (previousLength - currentLength) / dt : 0f;
            return Mathf.Max(0f, stiffness * compression + damping * compressionSpeed);
        }

        /// <summary>Extra stiffness when the spring is nearly bottomed out, so hard landings don't tunnel the body into the ground.</summary>
        public static float BumpStopForce(float currentLength, float bumpStopLength, float stiffness, float multiplier)
        {
            return currentLength < bumpStopLength ? (bumpStopLength - currentLength) * stiffness * multiplier : 0f;
        }

        /// <summary>Force on the LEFT wheel (add the negative to the right wheel). Moves load toward the more-compressed side's opposite, resisting body roll.</summary>
        public static float AntiRollForceLeft(float compressionLeft, float compressionRight, float stiffness)
        {
            return (compressionLeft - compressionRight) * stiffness;
        }

        public static float SteerAngleDegrees(float speed, float lowSpeedAngle, float highSpeedAngle, float highSpeedReference)
        {
            float t = highSpeedReference > 0f ? Mathf.Clamp01(Mathf.Abs(speed) / highSpeedReference) : 1f;
            return Mathf.Lerp(lowSpeedAngle, highSpeedAngle, t);
        }

        /// <summary>
        /// Signed drive force along the vehicle's forward axis for the whole vehicle. Fades to zero at top speed in
        /// the direction of travel, but gives full force when throttle opposes current motion (so you can reverse out of a roll).
        /// </summary>
        public static float DriveForce(float throttle, float forwardSpeed, float maxForce, float topSpeed, float reverseTopSpeed, float plateau = 0f)
        {
            if (Mathf.Approximately(throttle, 0f)) return 0f;
            float dir = Mathf.Sign(throttle);
            float along = forwardSpeed * dir;            // speed in the direction we are pushing
            float limit = dir > 0f ? topSpeed : reverseTopSpeed;
            // Speed-curve torque (after SergeyMakeev/ArcadeCarPhysics, MIT): full force up to plateau * limit, then a quadratic taper to zero at the limit.
            float x = Mathf.Clamp01(along / Mathf.Max(0.01f, limit));
            float p = Mathf.Clamp(plateau, 0f, 0.95f);
            float t = x <= p ? 0f : (x - p) / (1f - p);
            float fade = along <= 0f ? 1f : 1f - t * t;
            return Mathf.Clamp(throttle, -1f, 1f) * maxForce * fade;
        }

        /// <summary>Braking force opposing motion, limited so one step can never reverse the velocity (no brake chatter at a stop).</summary>
        public static float BrakeForce(float amount, float speedAlongAxis, float maxForce, float mass, float dt)
        {
            if (dt <= 0f || Mathf.Approximately(speedAlongAxis, 0f)) return 0f;
            float magnitude = Mathf.Min(Mathf.Clamp01(amount) * maxForce, mass * Mathf.Abs(speedAlongAxis) / dt);
            return -Mathf.Sign(speedAlongAxis) * magnitude;
        }

        /// <summary>Rolling resistance: constant-magnitude force opposing motion, never exceeding what stops the wheel in one step.</summary>
        public static float RollingResistance(float speedAlongAxis, float normalForce, float coefficient, float mass, float dt)
        {
            return BrakeForce(1f, speedAlongAxis, coefficient * normalForce, mass, dt);
        }

        /// <summary>Force that would cancel lateral sliding, scaled by <paramref name="response"/> (0..1) to stay stable under explicit integration.</summary>
        public static float LateralForce(float lateralSpeed, float massShare, float dt, float response)
        {
            return dt > 0f ? -lateralSpeed * massShare / dt * Mathf.Clamp01(response) : 0f;
        }

        /// <summary>Tyre friction circle: scales (longitudinal, lateral) down so their combined magnitude never exceeds maxForce.</summary>
        public static void LimitToFrictionCircle(ref float longitudinal, ref float lateral, float maxForce)
        {
            float magnitude = Mathf.Sqrt(longitudinal * longitudinal + lateral * lateral);
            if (magnitude > maxForce && magnitude > 1e-5f)
            {
                float scale = Mathf.Max(0f, maxForce) / magnitude;
                longitudinal *= scale;
                lateral *= scale;
            }
        }

        /// <summary>Grip multiplier from the slip angle: full to 10 deg, falling linearly to <paramref name="floor"/> at 35 deg (after the normalised friction curve of SergeyMakeev/ArcadeCarPhysics, MIT, re-written).</summary>
        public static float SlideGrip(float forwardSpeed, float lateralSpeed, float floor)
        {
            if (floor >= 1f) return 1f;
            float slip = Mathf.Atan2(Mathf.Abs(lateralSpeed), Mathf.Abs(forwardSpeed) + 2f) * Mathf.Rad2Deg;
            return Mathf.Lerp(1f, floor, Mathf.Clamp01((slip - 10f) / 25f));
        }

        public static Vector3 AeroDrag(Vector3 velocity, float coefficient)
        {
            return -coefficient * velocity.magnitude * velocity;
        }

        /// <summary>How far each spring compresses (m) under the car's static weight, assuming equal load.</summary>
        public static float StaticCompression(float mass, int wheelCount, float stiffness)
        {
            return wheelCount > 0 && stiffness > 0f ? mass * Gravity / (wheelCount * stiffness) : float.PositiveInfinity;
        }

        /// <summary>Damping ratio of one corner (1 = critically damped).</summary>
        public static float DampingRatio(float mass, int wheelCount, float stiffness, float damping)
        {
            float corner = mass / Mathf.Max(1, wheelCount);
            return damping / (2f * Mathf.Sqrt(Mathf.Max(1e-4f, stiffness * corner)));
        }

        public static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
    }
}
