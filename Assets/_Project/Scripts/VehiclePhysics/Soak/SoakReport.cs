using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.VehiclePhysics.Soak
{
    /// <summary>Limits a soak run must stay within (Phase 0 exit criterion 1).</summary>
    public struct SoakThresholds
    {
        public float MaxSpeed;
        public float MaxAngularSpeed;
        public float MaxSecondsUpsideDown;

        public static SoakThresholds Default => new SoakThresholds { MaxSpeed = 60f, MaxAngularSpeed = 15f, MaxSecondsUpsideDown = 0f };
    }

    /// <summary>Accumulates telemetry over a run and judges it against <see cref="SoakThresholds"/>.</summary>
    public sealed class SoakReport
    {
        public int Steps { get; private set; }
        public float Seconds { get; private set; }
        public float MaxSpeed { get; private set; }
        public float MaxAngularSpeed { get; private set; }
        public float SecondsUpsideDown { get; private set; }
        public float SecondsAirborne { get; private set; }
        public float Distance { get; private set; }
        public bool NonFiniteState { get; private set; }
        public Vector3 FinalPosition { get; private set; }

        private Vector3 _lastPosition;
        private bool _hasLast;

        public void Record(in VehicleTelemetry t, float dt)
        {
            Steps++;
            Seconds += dt;
            if (!t.IsFinite)
            {
                NonFiniteState = true;
                return;
            }

            MaxSpeed = Mathf.Max(MaxSpeed, t.Speed);
            MaxAngularSpeed = Mathf.Max(MaxAngularSpeed, t.AngularSpeed);
            if (t.UpDot < 0f) SecondsUpsideDown += dt;
            if (t.GroundedWheels == 0) SecondsAirborne += dt;
            if (_hasLast) Distance += Vector3.Distance(_lastPosition, t.Position);
            _lastPosition = t.Position;
            _hasLast = true;
            FinalPosition = t.Position;
        }

        /// <summary>Returns human-readable failures; empty means the run passed.</summary>
        public List<string> Evaluate(SoakThresholds limits)
        {
            var failures = new List<string>();
            if (Steps == 0) failures.Add("no steps recorded");
            if (NonFiniteState) failures.Add("NaN/Infinity in vehicle state");
            if (MaxSpeed > limits.MaxSpeed) failures.Add(string.Format("speed {0:F1} m/s exceeds {1:F1}", MaxSpeed, limits.MaxSpeed));
            if (MaxAngularSpeed > limits.MaxAngularSpeed)
                failures.Add(string.Format("angular speed {0:F1} rad/s exceeds {1:F1}", MaxAngularSpeed, limits.MaxAngularSpeed));
            if (SecondsUpsideDown > limits.MaxSecondsUpsideDown)
                failures.Add(string.Format("upside down for {0:F1}s (limit {1:F1}s)", SecondsUpsideDown, limits.MaxSecondsUpsideDown));
            return failures;
        }

        public override string ToString()
        {
            return string.Format("steps={0} t={1:F0}s dist={2:F0}m maxV={3:F1}m/s maxW={4:F1}rad/s upsideDown={5:F1}s airborne={6:F1}s finite={7}",
                Steps, Seconds, Distance, MaxSpeed, MaxAngularSpeed, SecondsUpsideDown, SecondsAirborne, !NonFiniteState);
        }
    }
}
