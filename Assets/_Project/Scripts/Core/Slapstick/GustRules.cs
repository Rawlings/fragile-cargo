using UnityEngine;

namespace FragileCargo.Core.Slapstick
{
    /// <summary>
    /// Pure rules of the SALT GUSTS (lane BEAT2, D-beat2): a cross-wind that rolls across the salt pan in a fixed cycle (calm, a dust curtain visibly marching in, a ~4 s gust, a short lull).
    /// The wind blows from the right (the pan side) toward the left of the route and shoves every rig and every rider on foot inside the zone. Three canvas SAILS stand on the windward verge: a rider who
    /// stands on a sail's lashing plate keeps it taut (it stays up for a few seconds after they step off) and the stretch of road behind it is sheltered. Nothing waits for anybody: the cycle runs by the clock,
    /// the push is capped (lateral speed cap, leeward limit) so a solo driver is nudged, never pinned or blown off the pan, and costs zero time. Tested in Tools/fast.py.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure maths, no state.")]
    public static class GustRules
    {
        public const int Panels = 3;

        /// <summary>Plain-data tunables (so the rules run in the engine-free fast loop). <see cref="SlapstickConfig"/> exposes the same numbers for the designer.</summary>
        public struct Tune
        {
            public float Length, Period, Calm, Warn, Blow, Accel, LatCap, MaxLee, LeeFade, EdgeFade;
            public float Panel0, Panel1, Panel2, ShadowCore, ShadowFade, ShelterFloor, PlateLat, Linger, Raise, Lower;
            public float RiderMin, RiderDv, RiderUp, MinMass;

            public static Tune Default => new Tune
            {
                Length = 108f, Period = 11f, Calm = 3f, Warn = 2.5f, Blow = 4f, Accel = 2.2f, LatCap = 3.4f, MaxLee = 6f, LeeFade = 3f, EdgeFade = 8f,
                Panel0 = 20f, Panel1 = 54f, Panel2 = 88f, ShadowCore = 10f, ShadowFade = 7f, ShelterFloor = 0.08f, PlateLat = 8.4f, Linger = 5f, Raise = 1.6f, Lower = 0.7f,
                RiderMin = 0.45f, RiderDv = 4.5f, RiderUp = 3.6f, MinMass = 400f,
            };

            public float PanelS(int i) => i == 0 ? Panel0 : i == 1 ? Panel1 : Panel2;

            public static Tune From(SlapstickConfig c) => new Tune
            {
                Length = c.GustLength, Period = c.GustPeriod, Calm = c.GustCalm, Warn = c.GustWarn, Blow = c.GustBlow, Accel = c.GustAccel, LatCap = c.GustLatCap, MaxLee = c.GustMaxLee,
                LeeFade = c.GustLeeFade, EdgeFade = c.GustEdgeFade, Panel0 = c.GustPanel0, Panel1 = c.GustPanel1, Panel2 = c.GustPanel2, ShadowCore = c.GustShadowCore, ShadowFade = c.GustShadowFade,
                ShelterFloor = c.GustShelterFloor, PlateLat = c.GustPlateLat, Linger = c.GustLinger, Raise = c.GustRaise, Lower = c.GustLower, RiderMin = c.GustRiderMin, RiderDv = c.GustRiderDv,
                RiderUp = c.GustRiderUp, MinMass = c.WaitMinMass,
            };
        }

        public static float Sm(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

        /// <summary>Advance the cycle clock (wraps at the period).</summary>
        public static float Advance(float t, float dt, Tune c) => Mathf.Repeat(t + dt, c.Period);

        /// <summary>Gust strength 0..1 at cycle time t: a smooth bell over the Blow window, zero otherwise.</summary>
        public static float Strength(float t, Tune c)
        {
            float x = (Mathf.Repeat(t, c.Period) - c.Calm - c.Warn) / c.Blow;
            if (x <= 0f || x >= 1f) return 0f;
            float s = Mathf.Sin(Mathf.PI * x);
            return s * s;
        }

        /// <summary>The visible dust curtain: 0 = still at the windward edge of the pan, 1 = has reached the road. Marches in over the Warn window, then holds 1 through the gust and falls away in the lull.</summary>
        public static float Curtain(float t, Tune c)
        {
            float u = Mathf.Repeat(t, c.Period);
            if (u < c.Calm) return 0f;
            if (u < c.Calm + c.Warn) return (u - c.Calm) / c.Warn;
            return u < c.Calm + c.Warn + c.Blow ? 1f : 0f;
        }

        /// <summary>Seconds until the next gust starts (0 while one is blowing).</summary>
        public static float SecondsToGust(float t, Tune c)
        {
            float u = Mathf.Repeat(t, c.Period), start = c.Calm + c.Warn;
            if (u >= start && u < start + c.Blow) return 0f;
            return u < start ? start - u : c.Period - u + start;
        }

        /// <summary>Index of the gust a time belongs to (rises by one each period): lets a device remember "already blown this rider in this gust".</summary>
        public static int CycleIndex(float totalSeconds, Tune c) => Mathf.FloorToInt(totalSeconds / c.Period);

        /// <summary>One sail: fraction up (0 lowered .. 1 taut) and the linger timer left after the last hand left the plate.</summary>
        public static void StepSail(ref float up, ref float hold, bool held, float dt, Tune c)
        {
            if (held) { hold = c.Linger; up = Mathf.MoveTowards(up, 1f, c.Raise * dt); return; }
            hold = Mathf.Max(0f, hold - dt);
            if (hold <= 0f) up = Mathf.MoveTowards(up, 0f, c.Lower * dt);
        }

        /// <summary>Wind shadow 0..1 of ONE sail at route position s: 1 within ShadowCore of its centre, easing to 0 over ShadowFade, scaled by how far up it is.</summary>
        public static float Shadow(float s, float centre, float up, Tune c) => Mathf.Clamp01(up) * (1f - Sm((Mathf.Abs(s - centre) - c.ShadowCore) / Mathf.Max(0.01f, c.ShadowFade)));

        /// <summary>Wind left at route position s after the sails (1 = full gust, ShelterFloor behind a taut sail). Uses the strongest shadow.</summary>
        public static float Shelter(float s, float up0, float up1, float up2, Tune c)
        {
            float sh = Mathf.Max(Shadow(s, c.Panel0, up0, c), Mathf.Max(Shadow(s, c.Panel1, up1, c), Shadow(s, c.Panel2, up2, c)));
            return Mathf.Lerp(1f, c.ShelterFloor, sh);
        }

        /// <summary>0 outside the zone (fading over EdgeFade at both ends), 1 inside: the gust never reaches the road beyond the site.</summary>
        public static float ZoneWeight(float s, Tune c) => Sm(s / Mathf.Max(0.01f, c.EdgeFade)) * Sm((c.Length - s) / Mathf.Max(0.01f, c.EdgeFade));

        /// <summary>The bounded leeward room: 1 while the body is within MaxLee - LeeFade of the road centre line (lateral offset l, + = right, wind blows toward -l), 0 once it is MaxLee left. A rig is never blown off the pan.</summary>
        public static float LeeRoom(float lateral) => lateral > 0f ? 1f : 1f - Sm((-lateral - (Tune.Default.MaxLee - Tune.Default.LeeFade)) / Tune.Default.LeeFade);

        public static float LeeRoom(float lateral, Tune c) => lateral > 0f ? 1f : 1f - Sm((-lateral - (c.MaxLee - c.LeeFade)) / Mathf.Max(0.01f, c.LeeFade));

        /// <summary>Effective wind 0..1 on a body at (s, lateral): the gust x the sails' shelter x the zone weight x the leeward room.</summary>
        public static float WindAt(float s, float lateral, float t, float up0, float up1, float up2, Tune c) => Strength(t, c) * Shelter(s, up0, up1, up2, c) * ZoneWeight(s, c) * LeeRoom(lateral, c);

        /// <summary>Speed change (m/s, along the wind) to give a body this tick: Accel x wind x dt, never past the lateral speed cap (LatCap x wind). <paramref name="vAlongWind"/> is its current speed toward the lee.</summary>
        public static float PushDv(float vAlongWind, float wind, float dt, Tune c)
        {
            if (wind <= 0f) return 0f;
            return Mathf.Clamp(c.LatCap * wind - vAlongWind, 0f, c.Accel * wind * dt);
        }

        /// <summary>True when a rider on foot standing in this wind is knocked off their feet (a sail hand lashed to a taut sail never is).</summary>
        public static bool RiderBlown(float wind) => wind >= 0.45f;

        public static bool RiderBlown(float wind, Tune c) => wind >= c.RiderMin;

        /// <summary>Best-case distance a rig drifts toward the lee passing the whole zone at <paramref name="speed"/> m/s with no sail and no steering, starting at the worst moment of the cycle: the solo bound.</summary>
        public static float WorstDrift(float speed, Tune c, float dt = 0.02f)
        {
            float worst = 0f;
            for (float phase = 0f; phase < c.Period; phase += 0.5f)
            {
                float t = phase, s = 0f, lat = 0f, v = 0f;
                int guard = 0;
                while (s < c.Length && guard++ < 100000)
                {
                    float w = WindAt(s, lat, t, 0f, 0f, 0f, c);
                    v += PushDv(v, w, dt, c);
                    // a driver is steered back by nothing here: tyre grip drains lateral speed at 3 m/s^2 only after the gust
                    if (w <= 0f) v = Mathf.MoveTowards(v, 0f, 3f * dt);
                    lat -= v * dt;
                    s += Mathf.Max(speed, 0.5f) * dt; t = Advance(t, dt, c);
                }

                worst = Mathf.Max(worst, -lat);
            }

            return worst;
        }
    }
}
