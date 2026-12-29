using UnityEngine;

namespace FragileCargo.Core.Slapstick
{
    /// <summary>
    /// Pure rules of the RUNAWAY WHEEL (lane AVENUE, D-avenue-1): a carved stone wheel sleeps in an alcove beside the Sunken City avenue. When a rig drives past the trigger it rolls out and CHASES it down the road,
    /// weaving. Riders on foot can stamp one of two points-lever plates on the verges: a lever thrown in time sends the wheel into a side channel where it crumbles. Nothing here waits for anybody:
    /// the run ends by itself (<see cref="MaxCycleSeconds"/>), so a solo driver is never held up; being caught only bowls the rig onward. Tested in Tools/fast.py.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure maths, no state.")]
    public static class WheelChaseRules
    {
        public enum Phase : byte { Armed, Rolling, Diverting, Crumbling, Cooldown }

        public struct Wheel
        {
            public Phase Phase;
            public float S, V;          // distance rolled along the route from the alcove (m), speed (m/s)
            public float Div;           // 0..1 how far it has left the road into a channel
            public float Sink;          // 0..1 crumble progress
            public float Timer;         // seconds in Cooldown / Diverting
            public sbyte Side;          // 0 = on the road, -1 = left channel, +1 = right channel
            public bool LatchL, LatchR; // a plate was stamped inside the lever window
        }

        /// <summary>Plain-data tunables (so the rules run in the engine-free fast loop). <see cref="SlapstickConfig"/> exposes the same numbers for the designer; <see cref="From"/> copies them.</summary>
        public struct Tune
        {
            public float Radius, Width, Speed, Accel, Length, EntryRun, AlcoveLat, Weave, WeaveK, SwitchS, SwitchS2, LeverReach, ChannelLat, DivertRun, Brake, CrumbleSeconds, RearmSeconds, BowlRig, BowlUp, BowlMinMass;

            public static Tune Default => new Tune
            {
                Radius = 2.6f, Width = 2.4f, Speed = 11f, Accel = 3.2f, Length = 84f, EntryRun = 14f, AlcoveLat = -10.5f, Weave = 2.6f, WeaveK = 0.19f, SwitchS = 50f, SwitchS2 = 74f, LeverReach = 30f,
                ChannelLat = 10.5f, DivertRun = 12f, Brake = 7f, CrumbleSeconds = 2.5f, RearmSeconds = 12f, BowlRig = 4.5f, BowlUp = 2.2f, BowlMinMass = 150f,
            };

            public static Tune From(SlapstickConfig c) => new Tune
            {
                Radius = c.WheelRadius,
                Width = c.WheelWidth,
                Speed = c.WheelSpeed,
                Accel = c.WheelAccel,
                Length = c.WheelLength,
                EntryRun = c.WheelEntryRun,
                AlcoveLat = c.WheelAlcoveLat,
                Weave = c.WheelWeave,
                WeaveK = c.WheelWeaveK,
                SwitchS2 = c.WheelSwitchS2,
                SwitchS = c.WheelSwitchS,
                LeverReach = c.WheelLeverReach,
                ChannelLat = c.WheelChannelLat,
                DivertRun = c.WheelDivertRun,
                Brake = c.WheelBrake,
                CrumbleSeconds = c.WheelCrumbleSeconds,
                RearmSeconds = c.WheelRearmSeconds,
                BowlRig = c.WheelBowlRig,
                BowlUp = c.WheelBowlUp,
                BowlMinMass = c.WheelBowlMinMass,
            };
        }

        public static float Sm(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

        /// <summary>Worst-case seconds from release to the wheel being armed again with nobody pressing anything: the solo guarantee.</summary>
        public static float MaxCycleSeconds(Tune c) => c.Speed / c.Accel + c.Length / c.Speed + c.CrumbleSeconds + c.RearmSeconds + 2f;

        public static Wheel Release(Wheel w) { if (w.Phase != Phase.Armed) return w; w.Phase = Phase.Rolling; w.S = 0f; w.V = 0f; return w; }

        /// <summary>One tick. <paramref name="leverL"/>/<paramref name="leverR"/>: a rider is standing on that plate. <paramref name="triggerBusy"/>: a rig is inside the trigger zone (blocks re-arming).</summary>
        public static Wheel Step(Wheel w, float dt, bool leverL, bool leverR, bool triggerBusy, Tune c)
        {
            switch (w.Phase)
            {
                case Phase.Rolling:
                    if (leverL && w.S >= c.SwitchS - c.LeverReach && w.S <= c.SwitchS) w.LatchL = true;
                    if (leverR && w.S >= c.SwitchS2 - c.LeverReach && w.S <= c.SwitchS2) w.LatchR = true;
                    w.V = Mathf.MoveTowards(w.V, c.Speed, c.Accel * dt);
                    w.S += w.V * dt;
                    if (w.LatchL && w.S >= c.SwitchS) { w.Side = -1; w.Phase = Phase.Diverting; w.Timer = 0f; }
                    else if (w.LatchR && w.S >= c.SwitchS2) { w.Side = 1; w.Phase = Phase.Diverting; w.Timer = 0f; }
                    else if (w.S >= c.Length) { w.S = c.Length; w.V = 0f; w.Phase = Phase.Crumbling; }
                    break;
                case Phase.Diverting:
                    w.Timer += dt;
                    w.Div = Mathf.Clamp01(w.Div + Mathf.Max(w.V, 1f) * dt / c.DivertRun);
                    if (w.Div >= 1f) w.V = Mathf.MoveTowards(w.V, 0f, c.Brake * dt);
                    w.S += w.V * dt;
                    if ((w.Div >= 1f && w.V < 0.3f) || w.Timer > 12f || w.S >= c.Length + 8f) { w.V = 0f; w.Phase = Phase.Crumbling; }
                    break;
                case Phase.Crumbling:
                    w.Sink = Mathf.Clamp01(w.Sink + dt / Mathf.Max(0.1f, c.CrumbleSeconds));
                    if (w.Sink >= 1f) { w.Phase = Phase.Cooldown; w.Timer = 0f; }
                    break;
                case Phase.Cooldown:
                    w.Timer += dt;
                    if (w.Timer >= c.RearmSeconds && !triggerBusy) w = new Wheel();
                    break;
            }

            return w;
        }

        /// <summary>Lateral position (m, + right) of the wheel centre: sleeps in the alcove, rolls onto the road weaving, then (if diverted) into its channel.</summary>
        public static float Lateral(in Wheel w, Tune c)
        {
            float entry = Sm(w.S / Mathf.Max(0.1f, c.EntryRun));
            float onRoad = Mathf.Lerp(c.AlcoveLat, c.Weave * Mathf.Sin(w.S * c.WeaveK), entry);
            return w.Side == 0 ? onRoad : Mathf.Lerp(onRoad, w.Side * c.ChannelLat, Sm(w.Div));
        }

        /// <summary>Does the wheel threaten the road? Only while it is rolling on it (not in the alcove, not once it has left into a channel or begun to crumble).</summary>
        public static bool Dangerous(in Wheel w) => (w.Phase == Phase.Rolling || (w.Phase == Phase.Diverting && w.Div < 0.6f)) && w.V > 1f;

        /// <summary>Forward speed change (m/s) given to a rig the wheel catches: it is bowled onward, never held or crushed, and never faster than the wheel.</summary>
        public static float BowlForward(float wheelV, float rigForwardV, Tune c) => Mathf.Clamp(wheelV - rigForwardV, 0f, c.BowlRig);

        /// <summary>True when a rig that starts <paramref name="headStart"/> m ahead of the wheel's release point at constant <paramref name="rigSpeed"/> is caught before the wheel crumbles (no levers).</summary>
        public static bool RigIsCaught(float headStart, float rigSpeed, Tune c, float dt = 0.02f)
        {
            var w = Release(new Wheel());
            float rig = headStart; int guard = 0;
            while (w.Phase == Phase.Rolling && guard++ < 20000)
            {
                w = Step(w, dt, false, false, true, c);
                rig += rigSpeed * dt;
                if (w.S + c.Radius >= rig && rig < c.Length + 20f) return true;
            }

            return false;
        }

        /// <summary>Route positions of the two lever plates (on the verges, mid-window) and their sides: left verge for the left points, right verge for the second chance.</summary>
        public static float PlateS(bool right, Tune c) => (right ? c.SwitchS2 : c.SwitchS) - 0.5f * c.LeverReach;
    }
}
