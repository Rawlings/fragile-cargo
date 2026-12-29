using UnityEngine;

namespace FragileCargo.VehiclePhysics.Soak
{
    /// <summary>
    /// Deterministic bot: a pure function of (time, forward speed). 30 s loop of full throttle, slalom, hard brake,
    /// reverse, and a handbrake stab. No randomness, so soak runs are reproducible and comparable.
    /// </summary>
    public sealed class ScriptedDriver
    {
        public const float LoopSeconds = 36f;

        public VehicleInput Sample(float time, float forwardSpeed)
        {
            float t = Mathf.Repeat(time, LoopSeconds);
            if (t < 8f) return VehicleInput.FromDriveAxis(1f, 0f, forwardSpeed, false);
            if (t < 20f)
            {
                float steer = 0.6f * Mathf.Sin((t - 8f) * Mathf.PI * 2f / 5f);
                return VehicleInput.FromDriveAxis(0.7f, steer, forwardSpeed, false);
            }

            if (t < 24f) return VehicleInput.FromDriveAxis(-1f, 0f, forwardSpeed, false);       // brakes, then reverses
            if (t < 28f) return VehicleInput.FromDriveAxis(-0.6f, 0.3f, forwardSpeed, false);   // reverse, turning
            if (t < 31f) return VehicleInput.FromDriveAxis(1f, 0.8f, forwardSpeed, false);      // pull away, hard left/right
            if (t < 32f) return VehicleInput.FromDriveAxis(0.5f, 1f, forwardSpeed, true);       // handbrake stab
            return VehicleInput.FromDriveAxis(-1f, 0f, forwardSpeed, false);                    // stop
        }
    }
}
