using FragileCargo.Core.Audio;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Bakes the one-shot sounds in code (impacts, UI blips, footsteps). No audio assets; deterministic (seeded).</summary>
    public static class SynthClips
    {
        public const int Rate = 22050;

        public static AudioClip Impact(ImpactKind kind)
        {
            var rng = new System.Random(100 + (int)kind);
            // Stand-ins for the file-only clips (used only if a wav is missing).
            if (kind == ImpactKind.PlankSnap || kind == ImpactKind.CrateBreak) kind = ImpactKind.CrateHit;
            else if (kind == ImpactKind.Collapse) kind = ImpactKind.RaftBump;
            else if (kind == ImpactKind.CrateCreak) kind = ImpactKind.PlankCreak;
            switch (kind)
            {
                case ImpactKind.CrateHit: return Bake("CrateHit", 0.35f, (t, n) => 0.7f * Mathf.Sin(2 * Mathf.PI * 160 * t) * Mathf.Exp(-t * 14) + 0.5f * n * Mathf.Exp(-t * 40) + 0.35f * Mathf.Sin(2 * Mathf.PI * 410 * t) * Mathf.Exp(-t * 30), rng);
                case ImpactKind.TrailerClank: return Bake("TrailerClank", 0.5f, (t, n) => 0.28f * (Mathf.Sin(2 * Mathf.PI * 520 * t) + 0.7f * Mathf.Sin(2 * Mathf.PI * 1370 * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 2310 * t)) * Mathf.Exp(-t * 11) + 0.4f * n * Mathf.Exp(-t * 90), rng);
                case ImpactKind.PlankCreak: return Bake("PlankCreak", 0.7f, (t, n) => { float f = 190 + 70 * Mathf.Sin(2 * Mathf.PI * 7 * t) + 90 * t; return (0.45f * Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)) * 0.5f + 0.25f * n) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.7f)); }, rng);
                case ImpactKind.Splash: { float lp = 0f; return Bake("Splash", 0.6f, (t, n) => { lp += 0.18f * (n - lp); return (lp * 2.6f + 0.35f * n * Mathf.Exp(-t * 60)) * Mathf.Min(1f, t * 80f) * Mathf.Exp(-t * 7); }, rng); }
                case ImpactKind.CrateRattle: return Bake("CrateRattle", 0.45f, (t, n) => { float burst = Mathf.Max(0f, Mathf.Sin(2 * Mathf.PI * 19 * t)); return (0.5f * n + 0.4f * Mathf.Sin(2 * Mathf.PI * 310 * t)) * burst * burst * Mathf.Exp(-t * 6); }, rng);
                case ImpactKind.BuildPlace: return Bake("BuildPlace", 0.3f, (t, n) => 0.8f * Mathf.Sin(2 * Mathf.PI * 140 * t) * Mathf.Exp(-t * 22) + 0.4f * n * Mathf.Exp(-t * 90) + Tick(t - 0.1f, 1800f, 0.35f) + Tick(t - 0.18f, 2300f, 0.3f), rng);
                case ImpactKind.BuildRemove: { float lp = 0f; return Bake("BuildRemove", 0.28f, (t, n) => { lp += 0.3f * (n - lp); return (0.6f * Mathf.Sin(2 * Mathf.PI * (520 - 1100 * t) * t) + 1.2f * lp) * Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 14); }, rng); }
                case ImpactKind.RaftBump: { float lp = 0f; return Bake("RaftBump", 0.7f, (t, n) => { lp += 0.08f * (n - lp); float f = 110f - 25f * t; float saw = 2f * ((f * t) % 1f) - 1f; return (0.35f * saw * Mathf.Exp(-t * 6) + 2.2f * lp * Mathf.Exp(-t * 5) + 0.5f * Mathf.Sin(2 * Mathf.PI * 70 * t) * Mathf.Exp(-t * 12)) * Mathf.Min(1f, t * 150f); }, rng); }
                case ImpactKind.Winch: return Bake("Winch", 0.5f, (t, n) => { float ph = (t * 22f) % 1f; float click = n * Mathf.Exp(-ph * 22f) * 0.7f; float motor = 0.2f * (2f * ((95f * t) % 1f) - 1f); return (click + motor) * Mathf.Min(1f, t * 60f) * Mathf.Min(1f, (0.5f - t) * 60f); }, rng);
                case ImpactKind.Checkpoint: return Bake("Checkpoint", 0.9f, (t, n) => Bell(t, 784f, 0.3f) + Bell(t - 0.14f, 1174.7f, 0.3f), rng);
                default: return Bake("SuspThump", 0.3f, (t, n) => 0.9f * Mathf.Sin(2 * Mathf.PI * (75 - 30 * t) * t) * Mathf.Exp(-t * 12) + 0.3f * n * Mathf.Exp(-t * 70), rng);
            }
        }

        public static AudioClip Blip(UiBlipKind kind)
        {
            switch (kind)
            {
                case UiBlipKind.Confirm: return Tones("BlipConfirm", 0.18f, 660f, 990f);
                case UiBlipKind.Deny: return Tones("BlipDeny", 0.2f, 220f, 165f);
                case UiBlipKind.Hover: return Tones("BlipHover", 0.03f, 2400f, 2400f, 0.18f);
                case UiBlipKind.Tick: return Tones("BlipTick", 0.04f, 1800f, 1800f, 0.3f);
                case UiBlipKind.Pickup: return Tones("BlipPickup", 0.16f, 880f, 1320f);
                default: return Tones("BlipClick", 0.06f, 1200f, 1200f);
            }
        }

        public static AudioClip Footstep(SurfaceKind s)
        {
            var rng = new System.Random(200 + (int)s);
            float lp = 0f, cut, decay, tone;
            switch (s)
            {
                case SurfaceKind.Gravel: cut = 0.5f; decay = 30f; tone = 0f; break;
                case SurfaceKind.Mud: cut = 0.06f; decay = 18f; tone = 90f; break;
                case SurfaceKind.Grass: cut = 0.12f; decay = 22f; tone = 0f; break;
                case SurfaceKind.Wood: cut = 0.15f; decay = 25f; tone = 180f; break;
                case SurfaceKind.Water: cut = 0.3f; decay = 24f; tone = 0f; break;
                default: cut = 0.25f; decay = 45f; tone = 0f; break;
            }
            return Bake("Step_" + s, 0.22f, (t, n) =>
            {
                lp += cut * (n - lp);
                return (lp * 2.2f + (tone > 0 ? 0.5f * Mathf.Sin(2 * Mathf.PI * tone * t) : 0f)) * Mathf.Exp(-t * decay);
            }, rng);
        }

        /// <summary>Short sine tick starting at time 0 of a shifted clock (silent before it starts).</summary>
        private static float Tick(float t, float hz, float amp) => t < 0f ? 0f : amp * Mathf.Sin(2 * Mathf.PI * hz * t) * Mathf.Exp(-t * 120f);

        /// <summary>Bell note: fundamental plus a 2.76x partial, quick attack, ~0.3 s decay; silent before it starts.</summary>
        private static float Bell(float t, float hz, float amp) => t < 0f ? 0f : amp * (Mathf.Sin(2 * Mathf.PI * hz * t) + 0.35f * Mathf.Sin(2 * Mathf.PI * hz * 2.76f * t)) * Mathf.Min(1f, t * 300f) * Mathf.Exp(-t * 5f);

        /// <summary>Car horn: a minor-third pair (370 + 466 Hz) of buzzy sawtooth-ish tones, a small pitch dip on the attack, tight release. Peak about 0.5.</summary>
        public static AudioClip Horn() => Bake("Horn", 0.5f, (t, n) =>
        {
            float dip = 1f - 0.04f * Mathf.Exp(-t * 40f);
            float v = 0f;
            for (int k = 1; k <= 6; k++) v += (Mathf.Sin(2 * Mathf.PI * 370f * dip * k * t) + Mathf.Sin(2 * Mathf.PI * 466f * dip * k * t)) / k;
            return 0.19f * v * Mathf.Min(1f, t * 70f) * Mathf.Min(1f, (0.5f - t) * 30f);
        }, null);

        private static AudioClip Tones(string name, float len, float f0, float f1, float amp = 0.4f) =>
            Bake(name, len, (t, n) => amp * Mathf.Sin(2 * Mathf.PI * (t < len * 0.5f ? f0 : f1) * t) * Mathf.Min(1f, t * 300f) * Mathf.Exp(-t * (3f / len)), null);

        private static AudioClip Bake(string name, float seconds, System.Func<float, float, float> f, System.Random rng)
        {
            var data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float n = rng == null ? 0f : (float)(rng.NextDouble() * 2 - 1);
                data[i] = Mathf.Clamp(f(i / (float)Rate, n), -1f, 1f);
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            if (clip.samples > 0) clip.SetData(data, 0); // no audio device (batch/headless) yields an empty clip: SetData would log an error
            clip.hideFlags = HideFlags.HideAndDontSave;
            return clip;
        }
    }
}
