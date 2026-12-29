using UnityEngine;

namespace FragileCargo.Core.Slapstick
{
    /// <summary>Pure rules of the lane-SLAP3 sites: the see-saw plank bridge (tilt follows the load torque) and the swinging log gate (phase clock, hoist, clearance). Tested in Tools/fast.py.</summary>
    [global::FragileCargo.Core.AllowStatic("Pure maths, no state.")]
    public static class BalanceRules
    {
        // ------------------------------------------------------------ see-saw
        /// <summary>Torque of one load about the pivot: positive = on the far arm.</summary>
        public static float Torque(float mass, float alongPlank) => mass * alongPlank;

        /// <summary>Target tilt (deg, positive = far end down). Empty plank rests at -max (near end down, a ramp up); level at torque == bias; full far-down at bias + stiffness.</summary>
        public static float SeeSawTarget(float torque, SlapstickConfig c) => Mathf.Clamp((torque - c.SeeSawBias) / c.SeeSawStiffness, -1f, 1f) * c.SeeSawMaxTilt;

        public static float SeeSawStep(float angle, float target, float dt, SlapstickConfig c) => Mathf.MoveTowards(angle, target, c.SeeSawRate * dt);

        /// <summary>Height (m) of the plank point <paramref name="along"/> m from the pivot, relative to the pivot, at tilt <paramref name="angleDeg"/> (positive = far end down).</summary>
        public static float PointHeight(float along, float angleDeg) => -along * Mathf.Sin(angleDeg * Mathf.Deg2Rad);

        /// <summary>Seconds a full flip from rest to full far-down takes.</summary>
        public static float FlipSeconds(SlapstickConfig c) => 2f * c.SeeSawMaxTilt / c.SeeSawRate;

        // ------------------------------------------------------------ swinging log
        /// <summary>Log angle (deg) for a phase: +amp at phase pi/2 (the forward extreme).</summary>
        public static float SwingAngle(float phase, float ampDeg) => ampDeg * Mathf.Sin(phase);

        /// <summary>Advance the phase. Hoisted: ease to the nearest forward extreme (phase = pi/2 + 2 pi k) at twice the swing speed and stay there; released it simply carries on from the extreme.</summary>
        public static float SwingPhaseStep(float phase, bool hoisted, float dt, float omega)
        {
            if (!hoisted) return phase + omega * dt;
            float target = Mathf.PI * 0.5f + 2f * Mathf.PI * Mathf.Round((phase - Mathf.PI * 0.5f) / (2f * Mathf.PI));
            return Mathf.MoveTowards(phase, target, 2f * omega * dt);
        }

        /// <summary>Log centre position along the route (m, +forward) and height of its underside above the road, for a hanging angle.</summary>
        public static float LogAlong(float angleDeg, float rope) => rope * Mathf.Sin(angleDeg * Mathf.Deg2Rad);
        public static float LogUnderside(float angleDeg, float rope, float radius, float roadToBeamCentre) => roadToBeamCentre - rope * Mathf.Cos(angleDeg * Mathf.Deg2Rad) - radius;

        /// <summary>Speed of the log along the route (m/s) at a phase.</summary>
        public static float LogSpeed(float phase, float omega, float ampDeg, float rope) => rope * omega * ampDeg * Mathf.Deg2Rad * Mathf.Cos(phase) * Mathf.Cos(ampDeg * Mathf.Deg2Rad * Mathf.Sin(phase));

        /// <summary>Fraction of one full swing during which the underside is higher than <paramref name="clearance"/> (a rig can pass under).</summary>
        public static float ClearFraction(SlapstickConfig c, float radius, float roadToBeamCentre, float clearance)
        {
            const int n = 720; int ok = 0;
            for (int i = 0; i < n; i++)
                if (LogUnderside(SwingAngle(i * 2f * Mathf.PI / n, c.SwingAmp), c.SwingRope, radius, roadToBeamCentre) >= clearance) ok++;
            return ok / (float)n;
        }
    }
}
