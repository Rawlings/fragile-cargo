using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Shared numbers for the desert's authored challenge geometry (lane PROVE, 2026-12-15): where a kicker ramp sits on a SLOPED road (it must follow the road grade or its toe becomes a
    /// 0.6 m kerb), the plank anchor height over a kicker lip, and the plank load scales. Pure; read by the Editor builders (DesertCanyon, DesertWadiBuild) and by the PhysX challenge tests,
    /// so what the tests drive is what the builders place.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure geometry helpers over the layout tables.")]
    public static class DesertChallengeKit
    {
        public const float KickerLen = 14f, KickerSkirt = 1.0f, KickerRise = 2.2f;   // the Own_Desert_Kicker_Plank_A mesh: 14 m long (9 deg), 2.2 m rise, 1 m skirt (the earlier 10 m / 2.4 m assumption left 2 m of model hanging over the pit)
        /// <summary>Chasm kicker model: the take-off side (dirn &lt; 0) is the eased-crest variant C (same 14 m / 2.4 m rise, lip slope ~7 deg instead of 14), the landing side keeps A.</summary>
        public static string ChasmKickerModel(int dirn) => dirn < 0 ? "Own_Desert_Kicker_Plank_C" : "Own_Desert_Kicker_Plank_A";

        /// <summary>The toe deck sits this far above the road (a hair, so the wheel rolls on).</summary>
        public const float ToeAboveRoad = 0.03f;
        /// <summary>Metres of the deck top above the road at the lip end (rise + the 0.05 toe thickness, minus the flush toe).</summary>
        public static float LipAboveRoad => KickerRise + 0.05f - ToeAboveRoad;

        /// <summary>A sound plank (desert anchors): the rig is 2.2 t car + trailer + crate (about 29 kN), the PlankConfig default of 20 kN was authored for a 17 kN rig.</summary>
        public const float SoundPlankScale = 2.0f;
        /// <summary>A span end counts as solid when the ground is at least road level minus this (m). The pond islet tops sit 0.2-0.4 m off the road level on the BUILT terrain; 0.15 left the pond with no anchors at all (seg 94).</summary>
        public const float AnchorSolidTolerance = 0.45f;
        /// <summary>The crumbling ledge deck: tolerates less than a sound plank but still a whole car (22 kN) crossing steadily.</summary>
        public const float CrumblePlankScale = 2.4f;

        /// <summary>Road elevation at p, interpolated along the track (the raw nearest sample is a step function: a kicker posed from it sat up to 18 cm under the real terrain and the car hit the buried toe).</summary>
        /// <summary>The ford: a short deep mud (a rig bogs in 10 m; a PushAssist crew shove still frees it), and thin logs (diameter 0.36 m: the Junker's 0.9 m wheels roll over them) laid as corduroy.</summary>
        public const float FordHalf = 8f, FordGrip = 0.2f, FordRolling = 0.55f, FordLogRadius = 0.18f, FordLogLength = 6.4f, FordLogMass = 220f;
        public const int FordLogCount = 14;

        public static float RoadY(Vector2 p)
        {
            DesertLayout.NearestTrack(p, 60f, out _, out int i);
            i = Mathf.Max(i, 0);
            float best = DesertLayout.TrackElev[i];
            for (int dir = -1; dir <= 1; dir += 2)
            {
                int j = i + dir; if (j < 0 || j >= DesertLayout.Track.Length) continue;
                Vector2 a = DesertLayout.Track[i], b = DesertLayout.Track[j], ab = b - a;
                float t = Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f);
                if (t > 0f && t <= 1f) { best = Mathf.Lerp(DesertLayout.TrackElev[i], DesertLayout.TrackElev[j], t); break; }
            }
            return best;
        }

        /// <summary>Road pitch in degrees along <paramref name="dir"/> at <paramref name="p"/> (positive = climbing along dir), from a +-5 m sample.</summary>
        public static float RoadPitchDeg(Vector2 p, Vector2 dir) => Mathf.Atan2(RoadY(p + dir * 5f) - RoadY(p - dir * 5f), 10f) * Mathf.Rad2Deg;

        /// <summary>
        /// World pose of a kicker from its toe point (where the wheel rolls on, at road level) and its lip point (the high end next to the gap), both on the road line. The model's high end is
        /// its local -z, so forward points from the lip to the toe; the base is pitched along the toe-lip chord of the road so the toe is flush even on a graded or dished road.
        /// </summary>
        public static void KickerPose(Vector2 toe, Vector2 lip, out Vector3 pos, out Quaternion rot, float drop = 0f)
        {
            Vector2 fwd = toe - lip; float len = fwd.magnitude; fwd /= len;
            float yaw = Mathf.Atan2(fwd.x, fwd.y) * Mathf.Rad2Deg;
            float yToe = RoadY(toe), yLip = RoadY(lip);
            float pitch = Mathf.Atan2(yLip - yToe, len) * Mathf.Rad2Deg;   // forward end (toe) is lower by this much: nose down = positive
            Vector2 c = (toe + lip) * 0.5f;
            pos = new Vector3(c.x, (yToe + yLip) * 0.5f - (KickerSkirt + 0.05f) + ToeAboveRoad - drop, c.y);
            rot = Quaternion.Euler(pitch, yaw, 0f);
        }

        /// <summary>Plank anchor position on a kicker lip at <paramref name="lip"/> (the plank's centre line sits half a thickness above the deck).</summary>
        public static Vector3 LipAnchor(Vector2 lip, float thickness, float drop = 0f) => new Vector3(lip.x, RoadY(lip) + LipAboveRoad + thickness - drop, lip.y);


        /// <summary>
        /// The solid rock under one side of the crumbling ledge as short road-following blocks (a single planar slab drifted 0.5-0.8 m off the curved road: the far plank end hung in the air and the rig dropped off it).
        /// <paramref name="dirn"/> -1 = near side, +1 = far side. Each block: centre (the BOX centre, so its top face passes through the road line - 0.05 m), yaw-pitch rotation, size (width, height, length).
        /// </summary>
        public static System.Collections.Generic.List<(Vector3 centre, float pitchDeg, Vector3 size, float sMid)> LedgeBlocks(CanyonSetPieces.Frame f, float g, int dirn, float floorY)
        {
            var list = new System.Collections.Generic.List<(Vector3, float, Vector3, float)>();
            const float seg = 1.6f; float from = g + 0.3f, to = g + 10.4f;
            for (float a = from; a < to - 0.01f; a += seg)
            {
                float b = Mathf.Min(a + seg, to), sa = dirn * a, sb = dirn * b, lo = Mathf.Min(sa, sb), hi = Mathf.Max(sa, sb);
                float yLo = CanyonSetPieces.YAt(f.Arc + lo) - 0.05f, yHi = CanyonSetPieces.YAt(f.Arc + hi) - 0.05f;
                float pitch = Mathf.Atan2(yLo - yHi, hi - lo) * Mathf.Rad2Deg;
                float sMid = (lo + hi) * 0.5f, top = (yLo + yHi) * 0.5f, h = top - floorY;
                Vector2 c = f.P + f.D * sMid;
                Quaternion rot = Quaternion.Euler(pitch, Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg, 0f);
                Vector3 centre = new Vector3(c.x, top, c.y) - rot * new Vector3(0f, h * 0.5f, 0f);
                list.Add((centre, pitch, new Vector3(30f, h, hi - lo + 0.06f), sMid));
            }
            return list;
        }

        /// <summary>The landing kicker sits this much lower than the take-off one (a car that sags in flight still lands on the deck instead of hitting the lip face).</summary>
        public const float LandingDrop = 0.6f;
    }
}
