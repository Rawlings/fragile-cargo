using System;

namespace FragileCargo.Core.Audio
{
    public enum SurfaceKind { Road, Gravel, Mud, Grass, Wood, Water }

    public enum ImpactKind { CrateHit, TrailerClank, PlankCreak, SuspensionThump, Splash, CrateRattle, BuildPlace, BuildRemove, RaftBump, Winch, Checkpoint, PlankSnap, Collapse, CrateBreak, CrateCreak }

    /// <summary>Pure audio mappings (no AudioSource), so they are unit-testable and shared by every module.</summary>
    public static class AudioMath
    {
        /// <summary>Engine speed 0..1 with a simple gearbox: rpm climbs through each of <paramref name="gears"/> equal speed bands and drops at each shift; throttle lifts the floor.</summary>
        public static float Rpm01(float speed, float topSpeed, float throttle, int gears = 4)
        {
            if (!(topSpeed > 1e-4f) || float.IsNaN(speed) || gears < 1) return 0f;
            float f = Math.Min(0.9999f, Math.Abs(speed) / topSpeed) * gears;
            float inGear = f - (float)Math.Floor(f);
            float floor = 0.22f + 0.1f * Math.Min(1f, Math.Abs(throttle));
            return floor + (1f - floor) * inGear;
        }

        /// <summary>Engine load 0..1: throttle held while speed is low for the gear (pulling hard) is high; coasting is low.</summary>
        public static float Load(float throttle, float rpm01) => Clamp01(Math.Abs(throttle) * (1.1f - 0.5f * rpm01));

        /// <summary>Tyre scrub loudness from the sideways fraction of velocity, ignoring creeping speeds.</summary>
        public static float Skid(float lateralSpeed, float forwardSpeed, float slipStart, float slipFull)
        {
            float lat = Math.Abs(lateralSpeed), fwd = Math.Abs(forwardSpeed);
            float speed = (float)Math.Sqrt(lat * lat + fwd * fwd);
            if (speed < 2f || float.IsNaN(speed)) return 0f;
            float slip = lat / speed;
            return Clamp01((slip - slipStart) / Math.Max(1e-3f, slipFull - slipStart)) * Clamp01((speed - 2f) / 6f);
        }

        /// <summary>Tyre roll noise: grows with speed, scaled by how loud the surface is.</summary>
        public static float Roll(float speed, float topSpeed, float surfaceLoudness) =>
            Clamp01(Math.Abs(speed) / Math.Max(1e-3f, topSpeed)) * surfaceLoudness;

        public static float SurfaceLoudness(SurfaceKind s)
        {
            switch (s)
            {
                case SurfaceKind.Gravel: return 1f;
                case SurfaceKind.Mud: return 0.7f;
                case SurfaceKind.Grass: return 0.35f;
                case SurfaceKind.Wood: return 0.6f;
                case SurfaceKind.Water: return 0.8f;
                default: return 0.45f;
            }
        }

        /// <summary>Surface from a collider/object name (lowercase contains); unknown = Road.</summary>
        public static SurfaceKind SurfaceFromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return SurfaceKind.Road;
            string n = name.ToLowerInvariant();
            if (n.Contains("mud") || n.Contains("swamp")) return SurfaceKind.Mud;
            if (n.Contains("gravel") || n.Contains("dirt") || n.Contains("sand") || n.Contains("rock")) return SurfaceKind.Gravel;
            if (n.Contains("piece") || n.Contains("plank") || n.Contains("bridge") || n.Contains("barge") || n.Contains("wood") || n.Contains("deck")) return SurfaceKind.Wood;
            if (n.Contains("water") || n.Contains("river")) return SurfaceKind.Water;
            if (n.Contains("grass") || n.Contains("terrain") || n.Contains("jungle")) return SurfaceKind.Grass;
            return SurfaceKind.Road;
        }

        /// <summary>Surface under a terrain point from its dominant terrain layer name (the Amazon layers; unknown = Grass).</summary>
        public static SurfaceKind SurfaceFromTerrainLayer(string name)
        {
            string n = (name ?? string.Empty).ToLowerInvariant();
            if (n.Contains("mud")) return SurfaceKind.Mud;
            if (n.Contains("dust") || n.Contains("rock") || n.Contains("gravel")) return SurfaceKind.Gravel;
            return SurfaceKind.Grass;
        }

        /// <summary>Gain 0..1 for an impact of <paramref name="strength"/> (m/s of closing speed, or damage) against the strength that is full volume.</summary>
        public static float ImpactGain(float strength, float full, float floor = 0.25f) =>
            strength <= 0f ? 0f : Math.Max(floor, Clamp01(strength / Math.Max(1e-3f, full)));

        /// <summary>River bed gain: 1 within <paramref name="near"/> metres of water, 0 beyond <paramref name="far"/>, smooth between.</summary>
        public static float RiverGain(float distance, float near, float far)
        {
            float t = Clamp01((far - distance) / Math.Max(1e-3f, far - near));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Seconds between footfalls: faster movement, shorter stride time. 0 when standing.</summary>
        public static float StepInterval(float speed, float stride = 1.6f) => speed < 0.4f ? 0f : stride / speed;

        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
