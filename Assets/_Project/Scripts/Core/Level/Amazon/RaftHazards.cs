using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// D-raft-7: what there is to do on the river ride. Driftwood jams float where the unsteered raft's ends pass, alternately on the south side and the north, so somebody has to
    /// man a sweep oar and push the raft clear; hitting one costs a little crate integrity and the jam breaks up (no collider, so it can never stall the raft).
    /// Pure functions of position, so host, clients and tests agree.
    /// </summary>
    public static class RaftHazards
    {
        /// <summary>
        /// x, z (world) and side (+1 = north of the raft). Each sits 11.6 m off where the unsteered raft's centre passes (it lags the bends, so the
        /// centre line would be the wrong reference): the raft end overlaps it by 0.7 m unless somebody poles away.
        /// </summary>
        private static readonly Vector3[] Hazards =
        {
            new Vector3(24f, -83.7f, -1f), new Vector3(58f, -59.5f, 1f), new Vector3(94f, -61.9f, -1f),
        };

        private const float JamRadius = 1.3f;

        /// <summary>Where each sweep oar's player stands, in raft space (x across the 8 m beam, z along the 22 m length): both sides of both ends.</summary>
        private static readonly Vector2[] Stations = { new Vector2(-2.4f, 9.4f), new Vector2(2.4f, 9.4f), new Vector2(-2.4f, -9.4f), new Vector2(2.4f, -9.4f) };

        public static int Count => Hazards.Length;
        public static int StationCount => Stations.Length;

        public static Vector2 Station(int i) => Stations[i];
        public static float Radius(int i) => JamRadius;

        /// <summary>World xz of a jam (y = 0).</summary>
        public static Vector3 Position(int i) => new Vector3(Hazards[i].x, 0f, Hazards[i].y);

        /// <summary>Does the raft's deck rectangle (half extents, yaw in degrees) touch jam <paramref name="i"/>?</summary>
        public static bool Hits(int i, Vector3 raft, float yawDeg, float halfX, float halfZ)
        {
            Vector3 p = Position(i);
            float dx = p.x - raft.x, dz = p.z - raft.z, a = yawDeg * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
            float lx = dx * c - dz * s, lz = dx * s + dz * c;
            float ex = lx - Mathf.Clamp(lx, -halfX, halfX), ez = lz - Mathf.Clamp(lz, -halfZ, halfZ);
            return ex * ex + ez * ez < JamRadius * JamRadius;
        }

        /// <summary>Several pushers: opposite pushes cancel; one alone has <paramref name="soloShare"/> of the full strength.</summary>
        public static float Combine(float sum, int pushers, float soloShare) =>
            pushers <= 0 ? 0f : Mathf.Clamp(sum, -1f, 1f) * (pushers >= 2 ? 1f : soloShare);

        /// <summary>
        /// Furthest the raft's centre may go north of the centre line at x before its north end grounds on the point bar of the bend (measured on the
        /// terrain, with a little margin).
        /// </summary>
        public static float NorthLimit(float x)
        {
            if (x < 50f) return Mathf.Lerp(3.5f, 0.2f, (x - 35f) / 15f);
            if (x < 60f) return Mathf.Lerp(0.2f, -0.6f, (x - 50f) / 10f);
            return Mathf.Lerp(-0.6f, 3.5f, (x - 60f) / 20f);
        }

        /// <summary>
        /// Sideways acceleration (world, m/s^2) from the oars: <paramref name="steer"/> -1 (south) .. 1 (north). It fades out as the raft gets
        /// <paramref name="reach"/> m off the centre line (less toward the shoal, see <see cref="NorthLimit"/>), so poling cannot ground it; a raft
        /// that has strayed over the shoal is eased back off by the shelving water.
        /// </summary>
        public static Vector3 SteerAccel(Vector3 raft, float steer, float accel, float reach)
        {
            float off = raft.z - AmazonHeight.RiverCenterAt(raft.x), north = NorthLimit(raft.x);
            float a = -Mathf.Clamp(off - north, 0f, 2f) * ShoalPush;
            if (steer > 0f) a += steer * accel * Mathf.Clamp01((Mathf.Min(reach, north) - off) / 1f);
            else if (steer < 0f) a += steer * accel * Mathf.Clamp01((reach + off) / 1f);
            return new Vector3(0f, 0f, a);
        }

        private const float ShoalPush = 0.8f;

        /// <summary>
        /// The push that steers clear of the next jam ahead (autopilot for the scripted player and the tests): push away until the raft end nearest it
        /// is <see cref="DodgeMargin"/> m clear, then rest. -1, 0 or 1.
        /// </summary>
        public static float Dodge(Vector3 raft, float halfX, float halfZ)
        {
            for (int i = 0; i < Hazards.Length; i++)
            {
                if (Hazards[i].x + JamRadius + halfX <= raft.x) continue;
                float side = Hazards[i].z;
                float clear = Hazards[i].y - side * (halfZ + JamRadius + DodgeMargin);
                return (raft.z - clear) * side > 0f ? -side : 0f;
            }

            return 0f;
        }

        /// <summary>Clear water the autopilot leaves between the raft end and a jam.</summary>
        public const float DodgeMargin = 0.5f;
    }
}
