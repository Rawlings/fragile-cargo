using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Mounts
{
    /// <summary>Pure rules of the winch, bull bar and snorkel (engine-free: tested in Tools/fast.py). All tunables come from <see cref="MountConfig"/>.</summary>
    public static class MountMath
    {
        /// <summary>
        /// Picks the winch anchor: the nearest candidate (tree trunk / post, world position at the height the cable would reach) that is inside <see cref="MountTuning.WinchRange"/>,
        /// outside the stop distance and inside the cone around <paramref name="forward"/> (flat). Returns -1 when none qualifies.
        /// </summary>
        public static int PickWinchAnchor(Vector3 fairlead, Vector3 forward, IList<Vector3> candidates, MountTuning cfg, float coneDegrees = -1f)
        {
            Vector3 f = new Vector3(forward.x, 0f, forward.z);
            if (f.sqrMagnitude < 1e-6f) return -1;
            f.Normalize();
            float cosMin = Mathf.Cos((coneDegrees > 0f ? coneDegrees : cfg.WinchCone) * Mathf.Deg2Rad), best = float.MaxValue;
            int pick = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                Vector3 d = candidates[i] - fairlead;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > cfg.WinchRange || dist <= cfg.WinchStopDistance || dist < 1e-3f) continue;
                if (Vector3.Dot(d / dist, f) < cosMin) continue;
                if (dist < best) { best = dist; pick = i; }
            }

            return pick;
        }

        /// <summary>Winch pull on the bus (world force). Zero past the range or inside the stop distance; ramps up over 2 m so it does not snap; a sideways twang that fades as the bus closes in (slapstick).</summary>
        public static Vector3 WinchPull(Vector3 fairlead, Vector3 anchor, float time, MountTuning cfg)
        {
            Vector3 d = anchor - fairlead;
            float flat = new Vector2(d.x, d.z).magnitude;
            if (flat > cfg.WinchRange * 1.25f || flat <= cfg.WinchStopDistance) return Vector3.zero;
            float ramp = Mathf.Clamp01((flat - cfg.WinchStopDistance) / 2f);
            Vector3 dir = new Vector3(d.x, 0f, d.z) / flat;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float twang = cfg.WinchTwang * Mathf.Sin(time * 9f) * Mathf.Clamp01(flat / 8f);
            return (dir + side * twang) * (cfg.WinchForce * ramp);
        }

        /// <summary>Share of the winch pull to apply: full from standstill, nothing once the bus closes on the anchor at <see cref="MountTuning.WinchReelSpeed"/>.</summary>
        public static float WinchSpeedFactor(Vector3 velocity, Vector3 fairlead, Vector3 anchor, MountTuning cfg)
        {
            Vector3 d = anchor - fairlead;
            d.y = 0f;
            float flat = d.magnitude;
            return flat < 1e-3f ? 0f : Mathf.Clamp01(cfg.WinchReelSpeed - Vector3.Dot(velocity, d / flat));
        }

        /// <summary>True when the cable has nothing left to reel (close enough) or the anchor is out of reach.</summary>
        public static bool WinchDone(Vector3 fairlead, Vector3 anchor, MountTuning cfg)
        {
            float flat = new Vector2(anchor.x - fairlead.x, anchor.z - fairlead.z).magnitude;
            return flat <= cfg.WinchStopDistance || flat > cfg.WinchRange * 1.25f;
        }

        /// <summary>Crate damage multiplier for one bus impact: <see cref="MountTuning.BullBarDamageFactor"/> if the bar is fitted, the hit is slower than the limit and frontal, else 1.</summary>
        public static float BullBarDamageScale(bool fitted, float relativeSpeed, float frontalCos, MountTuning cfg)
        {
            if (!fitted || relativeSpeed > cfg.BullBarMaxSpeed || frontalCos < cfg.BullBarFrontalCos) return 1f;
            return cfg.BullBarDamageFactor;
        }

        /// <summary>Deepest water (m over the wheel contacts) the bus drives through at full power.</summary>
        public static float WadeLimit(bool snorkel, MountTuning cfg) => cfg.StockWadeDepth + (snorkel ? cfg.SnorkelWadeBonus : 0f);

        /// <summary>Engine power share (0..1) at a given water depth: full up to <paramref name="limit"/>, then a linear fade to <see cref="MountTuning.WadeMinPower"/> over <see cref="MountTuning.WadeFade"/>.</summary>
        public static float WadePower(float depth, float limit, MountTuning cfg)
        {
            if (depth <= limit) return 1f;
            float t = Mathf.Clamp01((depth - limit) / Mathf.Max(0.01f, cfg.WadeFade));
            return Mathf.Lerp(1f, cfg.WadeMinPower, t);
        }
    }
}
