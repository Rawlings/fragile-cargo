using UnityEngine;

namespace FragileCargo.Core.Slapstick
{
    /// <summary>Pure rules of the slapstick kit (no scene objects): launch maths, the winch state machine, the plank flinger slam test, the jump-gap ballistics. Tested in Tools/fast.py.</summary>
    [global::FragileCargo.Core.AllowStatic("Pure maths, no state.")]
    public static class SlapstickRules
    {
        /// <summary>Bounce tarp: upward speed out for a body landing at <paramref name="downSpeed"/> m/s (positive = falling). Always at least the kick, never above the cap.</summary>
        public static float TarpLaunch(float downSpeed, SlapstickConfig c) => Mathf.Min(c.TarpKick + Mathf.Max(0f, downSpeed) * c.TarpRestitution, c.TarpMaxUp);

        /// <summary>True when the load that just arrived on the loaded end counts as a slam (heavy enough and falling fast enough).</summary>
        public static bool IsSlam(float arrivedMass, float downSpeed, SlapstickConfig c) => arrivedMass >= c.FlingerSlamMass && downSpeed >= c.FlingerSlamSpeed;

        /// <summary>Plank flinger launch speed for a slam of <paramref name="slamMass"/> at <paramref name="slamSpeed"/> onto a payload of <paramref name="payloadMass"/>: light riders fly, a crate barely hops.</summary>
        public static float FlingSpeed(float slamMass, float slamSpeed, float payloadMass, SlapstickConfig c)
        {
            float v = c.FlingerGain * slamMass * Mathf.Max(slamSpeed, 0.1f) / Mathf.Max(payloadMass, 1f) * 1.8f;
            return Mathf.Clamp(v, c.FlingerMinLaunch, c.FlingerMaxLaunch);
        }

        /// <summary>Unit launch direction: <paramref name="forward"/> flat, raised <paramref name="angleDeg"/> above the horizon.</summary>
        public static Vector3 FlingDirection(Vector3 forward, float angleDeg)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            forward.Normalize();
            float a = angleDeg * Mathf.Deg2Rad;
            return forward * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
        }

        /// <summary>Furthest a launched body travels on the flat from the launch point to the same height: v^2 sin(2a) / g.</summary>
        public static float FlingRange(float speed, float angleDeg) => speed * speed * Mathf.Sin(2f * angleDeg * Mathf.Deg2Rad) / 9.81f;

        /// <summary>Millstone catch: lateral position (m from the plate, + toward the road side the stone came from) past which the stone is damped, and the damping. The plate stands 4.9 m left of the road centre, the far verge is ~1.4 m beyond it.</summary>
        public const float MillStoneCatchLat = -0.3f, MillStoneCatchDamping = 3f;

        /// <summary>Limb drag of the rider ragdoll (mirrors RagdollConfig_Default LimbDrag; Core cannot read the Networking config).</summary>
        public const float RagdollDrag = 0.15f;

        /// <summary>
        /// Horizontal distance a body launched at <paramref name="speed"/> / <paramref name="angleDeg"/> from <paramref name="launchY"/> travels before it descends through <paramref name="landY"/> (m, same datum), with linear drag
        /// <paramref name="drag"/> (Unity style, v *= 1/(1+drag*dt)). Returns -1 when the apex never reaches <paramref name="landY"/> (the body falls short against the wall).
        /// </summary>
        public static float FlingReach(float speed, float angleDeg, float drag, float launchY, float landY)
        {
            const float dt = 0.005f;
            float a = angleDeg * Mathf.Deg2Rad, vx = speed * Mathf.Cos(a), vy = speed * Mathf.Sin(a), x = 0f, y = launchY;
            for (int i = 0; i < 2000; i++)
            {
                float k = 1f / (1f + drag * dt); vx *= k; vy *= k; vy -= 9.81f * dt;
                x += vx * dt; y += vy * dt;
                if (vy < 0f && y <= landY) return x;
            }
            return -1f;
        }

        /// <summary>SOLO FALLBACK countdown: grows while a rig waits (<paramref name="waiting"/>), drains at twice the speed when it leaves. <paramref name="seconds"/> already includes any test scale.</summary>
        public static float WaitStep(float t, bool waiting, float dt, float seconds) => waiting ? Mathf.Min(seconds, t + dt) : Mathf.Max(0f, t - 2f * dt);

        /// <summary>Anything (a rig, a prop above the occupant mass, or an on-foot rider) standing in a gate corridor holds the gate up; the gate never trusts mass alone.</summary>
        public static bool GateOccupied(int bodiesInCorridor, int ridersInCorridor) => bodiesInCorridor > 0 || ridersInCorridor > 0;

        /// <summary>A gate that is already closing (open fraction above a hair, so a gate that is fully shut and merely stood beside never opens for free) stops and reopens when its corridor is occupied.</summary>
        public static bool GateMustReopen(float openFraction, bool occupied) => occupied && openFraction > 0.02f;

        /// <summary>0..1 share of the countdown that has run.</summary>
        public static float WaitFraction(float t, float seconds) => seconds <= 0f ? 0f : Mathf.Clamp01(t / seconds);

        /// <summary>Seconds a lone driver needs to get through a gate or over the winch bridge with nobody helping: countdown + open travel (+ full crank for the bridge).</summary>
        public static float SoloGateSeconds(float autoSeconds, SlapstickConfig c) => autoSeconds + c.GateOpenSeconds + 6f;
        public static float SoloBridgeSeconds(SlapstickConfig c) => c.WinchAutoSeconds + FullCrankSeconds(c) + 6f;

        public enum WinchPhase { Raised, Cranking, Locked, Snapping }

        /// <summary>Winch drawbridge state: progress 0 = deck up (blocks the gap), 1 = deck down and flush.</summary>
        public struct Winch
        {
            public float Progress, LockTimer;
            public WinchPhase Phase;
            public bool Passable => Progress >= 0.9f;
        }

        /// <summary>One step. Cranking lowers the deck; letting go lets the counterweight haul it back up unless the deck is carrying something. At full lock the pawl holds for a while and then slips: the deck whips up.</summary>
        public static Winch WinchStep(Winch w, bool cranking, bool loaded, float dt, SlapstickConfig c)
        {
            switch (w.Phase)
            {
                case WinchPhase.Locked:
                    w.LockTimer -= dt;
                    if (w.LockTimer <= 0f && !loaded) w.Phase = WinchPhase.Snapping;   // a deck carrying the bus holds a little longer, never traps it
                    break;
                case WinchPhase.Snapping:
                    w.Progress = Mathf.Max(0f, w.Progress - c.WinchSnapRate * dt);
                    if (w.Progress <= 0f) w.Phase = WinchPhase.Raised;
                    break;
                default:
                    if (cranking) { w.Progress = Mathf.Min(1f, w.Progress + c.WinchCrankRate * dt); w.Phase = WinchPhase.Cranking; }
                    else if (!loaded && w.Progress > 0f) { w.Progress = Mathf.Max(0f, w.Progress - c.WinchUnwindRate * dt); if (w.Progress <= 0f) w.Phase = WinchPhase.Raised; }
                    if (w.Progress >= c.WinchLockAt) { w.Progress = 1f; w.Phase = WinchPhase.Locked; w.LockTimer = c.WinchLockSeconds; }
                    break;
            }

            return w;
        }

        /// <summary>Deck angle (deg above flat, 0 = down) for a progress value: raised stands near-vertical, with an ease so the last part drops fast.</summary>
        public static float DeckAngle(float progress, float raisedAngle = 80f) => raisedAngle * (1f - Mathf.SmoothStep(0f, 1f, progress));

        /// <summary>Seconds of a full crank from raised to locked, then the driver's window before the pawl slips.</summary>
        public static float FullCrankSeconds(SlapstickConfig c) => c.WinchLockAt / c.WinchCrankRate;

        /// <summary>Millstone trap plate: pressed by a body of at least the minimum mass.</summary>
        public static bool PlatePressed(float massOnPlate, SlapstickConfig c) => massOnPlate >= c.PlateMinMass;

        /// <summary>Minimum take-off speed (m/s) to clear a gap of <paramref name="gap"/> m with a launch ramp of <paramref name="rampDeg"/> degrees when the landing is <paramref name="drop"/> m lower (drop negative = higher).</summary>
        public static float MinJumpSpeed(float gap, float rampDeg, float drop)
        {
            float a = rampDeg * Mathf.Deg2Rad, g = 9.81f, cos = Mathf.Cos(a), tan = Mathf.Tan(a);
            float denom = 2f * cos * cos * (gap * tan + drop);
            return denom <= 0f ? float.PositiveInfinity : Mathf.Sqrt(g * gap * gap / denom);
        }
    }
}
