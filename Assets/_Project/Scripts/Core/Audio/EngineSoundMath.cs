using System;

namespace FragileCargo.Core.Audio
{
    /// <summary>Pure mapping from vehicle motion to engine pitch and loudness, so it is unit-testable without an AudioSource.</summary>
    public static class EngineSoundMath
    {
        /// <summary>Engine pitch multiplier: idle at <paramref name="idlePitch"/>, rising linearly to <paramref name="topPitch"/> at <paramref name="topSpeed"/> (speed is taken as magnitude).</summary>
        public static float Pitch(float speed, float topSpeed, float idlePitch, float topPitch)
        {
            float t = Fraction(speed, topSpeed);
            return idlePitch + (topPitch - idlePitch) * t;
        }

        /// <summary>Engine loudness: <paramref name="idleVolume"/> standing still, <paramref name="topVolume"/> at top speed; throttle adds up to <paramref name="throttleBoost"/>.</summary>
        public static float Volume(float speed, float topSpeed, float throttle, float idleVolume, float topVolume, float throttleBoost)
        {
            float t = Fraction(speed, topSpeed);
            float v = idleVolume + (topVolume - idleVolume) * t + throttleBoost * Math.Min(1f, Math.Abs(throttle));
            return Math.Max(0f, Math.Min(1f, v));
        }

        /// <summary>Engine pitch from gearbox rpm (0..1): idle at 0, top at 1. A shift drops the pitch, which is what makes it read as an engine.</summary>
        public static float PitchFromRpm(float rpm01, float idlePitch, float topPitch) => idlePitch + (topPitch - idlePitch) * AudioMath.Clamp01(rpm01);

        private static float Fraction(float speed, float topSpeed)
        {
            if (!(topSpeed > 1e-4f) || float.IsNaN(speed) || float.IsInfinity(speed)) return 0f;
            return Math.Min(1f, Math.Abs(speed) / topSpeed);
        }
    }
}
