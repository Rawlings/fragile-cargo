using System;
using FragileCargo.VehiclePhysics;

namespace FragileCargo.Networking
{
    /// <summary>Driver input squeezed into 4 bytes for the wire. Both server and owner simulate the DEQUANTISED value, so they stay in lock-step.</summary>
    [Serializable]
    public struct QuantizedVehicleInput
    {
        public sbyte Throttle;
        public sbyte Steer;
        public byte Brake;
        public bool Handbrake;
    }

    public static class InputQuantizer
    {
        public const float Steps = 127f;

        public static QuantizedVehicleInput Quantize(VehicleInput input)
        {
            input = input.Sanitized();
            return new QuantizedVehicleInput
            {
                Throttle = (sbyte)Math.Round(input.Throttle * Steps),
                Steer = (sbyte)Math.Round(input.Steer * Steps),
                Brake = (byte)Math.Round(input.Brake * 255f),
                Handbrake = input.Handbrake,
            };
        }

        public static VehicleInput Dequantize(QuantizedVehicleInput q)
        {
            return new VehicleInput
            {
                Throttle = q.Throttle / Steps,
                Steer = q.Steer / Steps,
                Brake = q.Brake / 255f,
                Handbrake = q.Handbrake,
            };
        }
    }
}
