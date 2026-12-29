using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// The river ride: the raft casts off from the harbour dock (x = 0) and floats east along the meandering river centre line to a landing dock on the south bank
    /// at <see cref="LandX"/>. Pure, stateless and deterministic (a function of position only), so host and clients simulate the same current without syncing it.
    /// Level geometry lives here (like <see cref="AmazonLayout"/>); the tunables (speed, pull, spin) live in the barge config.
    /// </summary>
    public static class RiverRide
    {
        /// <summary>X of the landing dock; the ride is about 160 m of river from the start.</summary>
        public const float LandX = 150f;
        /// <summary>Rapid: the current speeds up and the water gets choppy between these x.</summary>
        public const float RapidX0 = 62f, RapidX1 = 92f;
        /// <summary>Slack pool before the landing (slow, to line up the car).</summary>
        public const float PoolX0 = 126f, PoolX1 = 142f;
        /// <summary>The whirlpool sits this far east, on the +z (north) side of the centre line.</summary>
        public const float WhirlX = 112f, WhirlSide = 9f, WhirlRadius = 15f;
        /// <summary>Half length (m) of the raft hull along z; the nose touches the pier face when docked.</summary>
        public const float HullHalfLength = 11f;
        /// <summary>The ride is over when the raft is this close (m) to its dock point.</summary>
        public const float CaptureRadius = 5f;
        /// <summary>D-raft-2: the raft (8 x 22 m, riding broadside) docks west of the ford's landing lane; the pier is 32 m wide so both land on it.</summary>
        public const float DockX = LandX - 8f, PierHalfWidth = 16f;
        /// <summary>The raft's own mooring: at the harbour quay, on the track's x = 0 line, so the bus drives straight on with equal room to both side rails (2 m off it rammed a rail end).</summary>
        public const float RaftMoorX = 0f;
        /// <summary>The bank dock is a solid timber landing jetty on the quay; the raft moors with its bank end this far off the quay edge (z), against the jetty face (the river bed shelves, so the hull cannot touch the bank itself).</summary>
        public const float JettyLength = 4.8f;
        public static float RaftMoorZ => AmazonLayout.HarborDockZ - JettyLength - 0.05f - HullHalfLength;

        private static readonly float _edgeZ = AmazonHeight.RiverCenterAt(LandX) - AmazonHeight.RiverHalfAt(LandX, -1f) / AmazonHeight.RiverCos(LandX) + 2f;
        private static readonly Vector3 _dock = new Vector3(DockX, 0f, _edgeZ + 3.5f + HullHalfLength + 0.15f);
        private static readonly Vector3 _pad = new Vector3(LandX, 0f, _edgeZ - 18f);
        private static readonly Vector3 _whirl = new Vector3(WhirlX, 0f, AmazonHeight.RiverCenterAt(WhirlX) + WhirlSide);

        /// <summary>South bank water edge z at the landing (where the carved bank meets the water).</summary>
        public static float EdgeZ => _edgeZ;

        /// <summary>Z of the pier's water-side face (the raft nose stops against it).</summary>
        public static float PierNoseZ => _edgeZ + 3.5f;

        /// <summary>Where the raft's centre sits when docked (xz; y is the barge's own).</summary>
        public static Vector3 DockPoint => _dock;

        /// <summary>Centre of the flat landing pad on the south bank (xz), where the delivery zone is.</summary>
        public static Vector3 PadCentre => _pad;

        /// <summary>Flat pad radius used by the terrain (same meaning as <see cref="AmazonLayout.PadRadius"/>).</summary>
        public const float PadRadius = 15f;

        /// <summary>
        /// The finish area once the raft has docked: the raft deck, the pier and the start of the pad. A crate that sits still anywhere in it counts as delivered,
        /// so nobody has to find a small marked square: dock, and the delivery completes (D-raft-5).
        /// </summary>
        public static bool InFinishArea(Vector3 p) =>
            Mathf.Abs(p.x - DockX) <= PierHalfWidth - 2f && p.z >= _pad.z - 8f && p.z <= _dock.z + HullHalfLength && p.y > -3f;

        /// <summary>World centre of the whirlpool.</summary>
        public static Vector3 WhirlCentre => _whirl;

        private static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Speed multiplier along the river: 1 in the run, a surge through the rapid, slack in the pool.</summary>
        public static float SpeedFactor(float x, float rapidBoost)
        {
            float rapid = Smooth(RapidX0 - 6f, RapidX0 + 4f, x) * (1f - Smooth(RapidX1 - 4f, RapidX1 + 6f, x));
            float pool = Smooth(PoolX0 - 6f, PoolX0 + 4f, x) * (1f - Smooth(PoolX1 - 2f, PoolX1 + 4f, x));
            return Mathf.Lerp(1f, rapidBoost, rapid) * Mathf.Lerp(1f, 0.55f, pool);
        }

        /// <summary>How rough the water is at x (0 calm .. 1 rapid); drives the chop.</summary>
        public static float Roughness(float x) => Smooth(RapidX0 - 6f, RapidX0 + 4f, x) * (1f - Smooth(RapidX1 - 4f, RapidX1 + 6f, x));

        /// <summary>
        /// The current (m/s, horizontal) at a position: along the centre line at <paramref name="speed"/> x the local factor, pulled back toward the centre line at
        /// <paramref name="centring"/> (1/s), swung round by the whirlpool, and finally steered into the dock for the last stretch.
        /// </summary>
        public static Vector3 Flow(Vector3 pos, float speed, float centring, float rapidBoost, float whirlSwirl)
        {
            float x = Mathf.Clamp(pos.x, 0f, LandX + 20f);
            float cz = AmazonHeight.RiverCenterAt(x);
            float slope = (AmazonHeight.RiverCenterAt(x + 2f) - AmazonHeight.RiverCenterAt(x - 2f)) * 0.25f;
            float inv = 1f / Mathf.Sqrt(1f + slope * slope);
            Vector2 tan = new Vector2(inv, slope * inv), nrm = new Vector2(-slope * inv, inv);
            float err = ((pos.z - cz) * nrm.y) + ((pos.x - x) * nrm.x);
            Vector2 v = tan * (speed * SpeedFactor(x, rapidBoost)) - nrm * (Mathf.Clamp(err, -14f, 14f) * centring);

            // whirlpool: a tangential swirl plus a pull to the eye, fading out at the rim
            Vector3 w = WhirlCentre;
            float dx = pos.x - w.x, dz = pos.z - w.z, d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < WhirlRadius && d > 0.01f)
            {
                float s = 1f - d / WhirlRadius;
                v += new Vector2(-dz, dx) / d * (whirlSwirl * s) - new Vector2(dx, dz) / d * (whirlSwirl * 0.35f * s);
            }

            // the last 45 m: head for the dock point instead of the centre line
            Vector3 dock = DockPoint;
            float approach = Smooth(LandX - 48f, LandX - 14f, pos.x);
            if (approach > 0f)
            {
                Vector2 to = new Vector2(dock.x - pos.x, dock.z - pos.z);
                float len = to.magnitude;
                Vector2 toward = len > 0.01f ? to / len * Mathf.Min(speed * 0.8f, 0.5f + len * 0.25f) : Vector2.zero;
                v = Vector2.Lerp(v, toward, approach);
            }

            return new Vector3(v.x, 0f, v.y);
        }

        /// <summary>D-raft-3: true on the quay, river and landing pad (the main track ends at the quay, so the off-track recovery must not fire while riding the raft).</summary>
        public static bool InRiverZone(Vector3 p) => p.x > -6f && p.x < LandX + 30f && p.z < 10f && p.z > -160f;

        /// <summary>Whirlpool strength 0 (outside) .. 1 (the eye) and the spin direction is always counter-clockwise seen from above.</summary>
        public static float WhirlAt(Vector3 pos)
        {
            Vector3 w = WhirlCentre;
            float dx = pos.x - w.x, dz = pos.z - w.z;
            return Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dz * dz) / WhirlRadius);
        }

        /// <summary>Vertical water-surface offset (m) at a point: chop in the rapid, a lazy swell elsewhere. A pure function of position, so it needs no synced clock.</summary>
        public static float Chop(float x, float z, float rapidAmp)
        {
            float r = Roughness(x);
            float a = Mathf.Sin(x * 0.55f + z * 0.31f) * Mathf.Sin(z * 0.47f - x * 0.21f + 1.3f);
            return a * (0.03f + rapidAmp * r);
        }
    }
}
