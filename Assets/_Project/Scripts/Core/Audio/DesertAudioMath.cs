using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.Core.Audio
{
    /// <summary>
    /// Pure mapping from desert device state (gust cycle time, slab sag fractions, wheel phase and speed) to audio gains and cue edges (lane AUDIO). Engine-free apart from Mathf, tested in Tools/fast.py.
    /// The Game-side DesertAudio only reads state, calls these, and sets AudioSource fields: no networking, no allocation. NOT human-verified.
    /// </summary>
    public static class DesertAudioMath
    {
        public enum WheelCue : byte { None, Start, Hit, Crumble }

        /// <summary>Rising-warning gain: follows the dust curtain marching in (0 in calm, 0..1 over the warn window, 0 once the gust blows).</summary>
        public static float WarnGain(float t, GustRules.Tune c)
        {
            float u = Mathf.Repeat(t, c.Period);
            if (u < c.Calm || u >= c.Calm + c.Warn) return 0f;
            float k = (u - c.Calm) / c.Warn; return k * k;
        }

        /// <summary>The blow loop follows gust strength (smooth bell).</summary>
        public static float BlowGain(float t, GustRules.Tune c) => GustRules.Strength(t, c);

        /// <summary>The ambient wind bed swells a little ahead of and during a gust, never silent.</summary>
        public static float BedGain(float t, GustRules.Tune c)
        {
            float warn = Mathf.Clamp01(WarnGain(t, c) * 0.6f);
            return 0.4f + 0.6f * Mathf.Max(warn, BlowGain(t, c));
        }

        /// <summary>True when the cycle clock crossed the start of the warning (curtain appearing) between two reads. Wrap-aware, rejects big jumps (a snap from the network).</summary>
        public static bool WarnStarted(float prevT, float t, GustRules.Tune c)
        {
            float a = Mathf.Repeat(prevT, c.Period), b = Mathf.Repeat(t, c.Period);
            float d = Mathf.Repeat(b - a, c.Period);
            if (d <= 0f || d > 1f) return false;
            return a < c.Calm && b >= c.Calm;
        }

        /// <summary>Closest point of the zone axis (device-local z 0..length) to the listener: the gust is heard from the road, not from the device origin. Returns the local z.</summary>
        public static float AxisZ(float listenerLocalZ, float length) => Mathf.Clamp(listenerLocalZ, 0f, length);

        /// <summary>Slab grind loudness from how fast its sag fraction changes (per second); levelling is quicker than sagging, so it is louder.</summary>
        public static float GrindGain(float prevSag, float sag, float dt) => dt <= 0f ? 0f : Mathf.Clamp01(Mathf.Abs(sag - prevSag) / dt / 0.5f);

        /// <summary>A slab dropped into its sagged rest (crossing 0.9 upward) or locked level (crossing 0.1 downward): a crumble cue.</summary>
        public static bool SlabSettled(float prevSag, float sag) => (prevSag < 0.9f && sag >= 0.9f) || (prevSag > 0.1f && sag <= 0.1f);

        /// <summary>Wheel rolling loudness (0 when not rolling) and pitch (heavier and lower when slow).</summary>
        public static float RollGain(WheelChaseRules.Phase p, float speed, float refSpeed)
        {
            if (p != WheelChaseRules.Phase.Rolling && p != WheelChaseRules.Phase.Diverting) return 0f;
            return Mathf.Clamp01(speed / Mathf.Max(0.01f, refSpeed));
        }

        public static float RollPitch(float speed, float refSpeed) => 0.7f + 0.5f * Mathf.Clamp01(speed / Mathf.Max(0.01f, refSpeed));

        public static WheelCue Cue(WheelChaseRules.Phase prev, WheelChaseRules.Phase now)
        {
            if (prev == now) return WheelCue.None;
            if (prev == WheelChaseRules.Phase.Armed && now == WheelChaseRules.Phase.Rolling) return WheelCue.Start;
            if (prev == WheelChaseRules.Phase.Rolling && now == WheelChaseRules.Phase.Diverting) return WheelCue.Hit;
            if (now == WheelChaseRules.Phase.Crumbling) return WheelCue.Crumble;
            return WheelCue.None;
        }

        /// <summary>Wind-bed ducking: other desert sounds (wheel, slabs) pull the bed down to at most 55 % so they stay readable.</summary>
        public static float Duck(float activity) => 1f - 0.45f * Mathf.Clamp01(activity);

        /// <summary>Sand landing: a hard suspension thump plays a thump scaled by its strength, a dust puff above a higher threshold. Returns (thump gain, puff gain), 0 when too soft.</summary>
        public static void Landing(float strength, out float thump, out float puff)
        {
            thump = strength < 0.3f ? 0f : Mathf.Clamp01(strength / 4f);
            puff = strength < 1.2f ? 0f : Mathf.Clamp01(strength / 6f);
        }
    }
}
