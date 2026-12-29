using System;
using UnityEngine;

namespace FragileCargo.VehiclePhysics
{
    /// <summary>
    /// One tick of driver intent. Plain data (no Unity input types) so it can be recorded, replayed, scripted,
    /// or sent over the network and re-simulated identically.
    /// </summary>
    [Serializable]
    public struct VehicleInput
    {
        /// <summary>-1 (reverse) .. 1 (forward).</summary>
        public float Throttle;
        /// <summary>-1 (left) .. 1 (right).</summary>
        public float Steer;
        /// <summary>0 .. 1.</summary>
        public float Brake;
        public bool Handbrake;

        /// <summary>Clamps to legal ranges and replaces NaN/Infinity with 0. Always call on input from outside the simulation.</summary>
        public VehicleInput Sanitized()
        {
            return new VehicleInput
            {
                Throttle = Clean(Throttle, -1f, 1f),
                Steer = Clean(Steer, -1f, 1f),
                Brake = Clean(Brake, 0f, 1f),
                Handbrake = Handbrake,
            };
        }

        /// <summary>
        /// Maps a single drive axis (W/S, stick Y) to throttle/brake the way a car should feel: pushing against
        /// the direction of travel brakes first, then reverses once nearly stopped.
        /// </summary>
        public static VehicleInput FromDriveAxis(float driveAxis, float steer, float forwardSpeed, bool handbrake,
            float reverseThreshold = 0.5f)
        {
            var input = new VehicleInput { Steer = steer, Handbrake = handbrake };
            if (driveAxis > 0f)
            {
                if (forwardSpeed < -reverseThreshold) input.Brake = driveAxis;
                else input.Throttle = driveAxis;
            }
            else if (driveAxis < 0f)
            {
                if (forwardSpeed > reverseThreshold) input.Brake = -driveAxis;
                else input.Throttle = driveAxis;
            }

            return input.Sanitized();
        }

        private static float Clean(float v, float min, float max)
        {
            return float.IsNaN(v) || float.IsInfinity(v) ? 0f : Mathf.Clamp(v, min, max);
        }
    }
}
