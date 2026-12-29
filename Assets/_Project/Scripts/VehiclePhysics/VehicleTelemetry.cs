using UnityEngine;

namespace FragileCargo.VehiclePhysics
{
    /// <summary>Read-only snapshot of vehicle state for HUDs, soak recording, and later netcode diagnostics.</summary>
    public struct VehicleTelemetry
    {
        public Vector3 Position;
        public float Speed;
        /// <summary>Signed speed along the body's forward axis (negative = reversing).</summary>
        public float ForwardSpeed;
        public float LateralSpeed;
        public float AngularSpeed;
        /// <summary>Dot(body up, world up): 1 upright, 0 on its side, -1 upside down.</summary>
        public float UpDot;
        public int GroundedWheels;
        public float SteerAngle;

        public bool IsFinite => VehicleMath.IsFinite(Position) && VehicleMath.IsFinite(Speed) && VehicleMath.IsFinite(AngularSpeed)
                                && VehicleMath.IsFinite(UpDot);
    }

    /// <summary>Per-wheel runtime state (suspension, contact).</summary>
    public struct WheelState
    {
        public bool Grounded;
        public float SpringLength;
        public float NormalForce;
        public Vector3 ContactPoint;
        public Vector3 ContactNormal;
        public float RollDegrees;
    }
}
