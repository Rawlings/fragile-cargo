using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Data for the two beats added after the canyon (EXTEND, 2026-12-15): the Sunken City (a crater with a half-buried colossus, an obelisk avenue, a temple-step ledge the bus
    /// cannot climb without a ramp) and the Salt Pan (white crust, storm dust drifts, a field of wrecked caravan wagons). Pure; the editor places props from these numbers.
    /// </summary>
    public static class DesertExtend
    {
        /// <summary>Salt Pan whiteness 0..1 at (x, z): full around the pan's road, fading out over ~120 m beside it. Read by the terrain painter.</summary>
        public static float SaltWeight(float x, float z)
        {
            if (!DesertLayout.NearestTrack(new Vector2(x, z), 400f, out float d, out int idx)) return 0f;
            float s = DesertLayout.TrackArc[idx];
            float a = DesertLayout.TrackArc[ArcIndex(DesertLayout.BeatStart[(int)DesertLayout.Beat.SaltPan])], b = DesertLayout.TrackArc[ArcIndex(DesertLayout.BeatStart[(int)DesertLayout.Beat.Oasis])];
            float along = Mathf.SmoothStep(0f, 1f, (s - a + 60f) / 120f) * (1f - Mathf.SmoothStep(0f, 1f, (s - b + 60f) / 120f));
            float pan = 1f - Mathf.SmoothStep(0f, 1f, (Vector2.Distance(new Vector2(x, z), DesertRegionC.PanCentre) - DesertRegionC.PanFloorR) / 110f);   // REGION-C: the basin itself is salt, fading out over its rim
            return Mathf.Max(along * (1f - Mathf.SmoothStep(0f, 1f, (d - 60f) / 300f)), pan);
        }

        private static int ArcIndex(int control)
        {
            DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[control].x, DesertLayout.Control[control].z), 80f, out _, out int i);
            return Mathf.Max(i, 0);
        }

        /// <summary>The colossus stands this far right of the road at the plaza (m); the obelisk avenue runs from <see cref="AvenueBefore"/> m before the plaza to its centre.</summary>
        public const float ColossusSide = 62f, AvenueBefore = 230f, AvenueStep = 34f;
        public const int WreckCount = 9;

        /// <summary>
        /// COLOSSUS (2026-12-16): the statue is three FBX pieces sharing one origin (Tools/blender/props_colossus.py, manifest_colossus.json): body (Own_Desert_Colossus_01), head (Own_Desert_Colossus_Head_01)
        /// and a sand drift (Own_Desert_Colossus_Sand_01). Placement sinks them <see cref="ColossusSink"/> m (= the manifest's ground_z, the sand rim tucks just under it) and snaps to the lowest of four
        /// terrain samples <see cref="ColossusFootprint"/> m out. The sight corridor from the road to the statue stays free of props (<see cref="SightHalfWidth"/> m each side, <see cref="SightLowHalfWidth"/> for low rubble).
        /// </summary>
        public const float ColossusSink = 3f, ColossusFootprint = 12f, SightHalfWidth = 17f, SightLowHalfWidth = 8f;
        public const string ColossusBody = "Own_Desert_Colossus_01", ColossusHead = "Own_Desert_Colossus_Head_01", ColossusSand = "Own_Desert_Colossus_Sand_01";

        /// <summary>Distance from p to the segment a-b (xz plane).</summary>
        public static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float l2 = ab.sqrMagnitude;
            float t = l2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>True when a prop at p would stand in the camera line road -> statue (the ext_colossus_face still was blocked by an avenue obelisk). Tall props use the wide corridor.</summary>
        public static bool BlocksColossusView(Vector2 p, Vector2 road, Vector2 statue, bool tall) =>
            DistToSegment(p, road, statue) < (tall ? SightHalfWidth : SightLowHalfWidth);
    }
}
