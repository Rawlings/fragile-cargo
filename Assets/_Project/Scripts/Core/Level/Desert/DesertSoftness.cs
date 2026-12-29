using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// How soft the ground is at world (x, z): 0 = firm, 1 = deep sand. Pure, deterministic, continuous, allocation-free, a function of position only, so the host and
    /// every client's prediction agree. Firm on the road corridor, camp pads, the salt flat crust and dune crests; deep in dune troughs and the open dune sea;
    /// partial in between. Read-only consumer of <see cref="DesertHeight.Dunes"/> and <see cref="DesertLayout"/>; <see cref="SandRules"/> turns it into grip and drag.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure softness field; no state beyond constants and a table built once.")]
    public static class DesertSoftness
    {
        public const float RoadFirm = 9f;        // within this of the track centre the ground is packed (corridor half 8 + margin)
        public const float RoadBlend = 35f;      // then eases into the dune-driven softness over this distance
        public const float PadBlendOut = 22f;    // pad edge (radius + 4) to full softness
        public const float NearSearch = 45f;     // cheap first search (9 grid cells)
        public const float FarSearch = 150f;     // fallback search; past it the stretch factor is the open-desert value
        public const float OpenDesert = 0.9f;    // sand factor with no road nearby

        /// <summary>Sand factor per control point (how sandy that stretch is): salt flat crust 0, dune sea 1, wadi bed sandy, railway/canyon stony.</summary>
        private static readonly float[] ControlSand = { 0, 0, 0, 0.3f, 0.9f, 1, 1, 1, 0.9f, 0.6f, 0.5f, 0.5f, 0.4f, 0.4f, 0.35f, 0.35f, 0.35f, 0.3f, 0.4f, 0.5f, 0.5f, 0.5f, 0.45f, 0.4f, 0.4f, 0.3f, 0.05f, 0f, 0f, 0.1f, 0.6f };
        private static readonly float[] TrackSand;

        static DesertSoftness()
        {
            int n = DesertLayout.Track.Length;
            var at = new int[DesertLayout.Control.Length];
            for (int c = 0; c < at.Length; c++)
            {
                Vector2 cp = new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z);
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    float d = Vector2.SqrMagnitude(DesertLayout.Track[i] - cp);
                    if (d < best) { best = d; at[c] = i; }
                }
            }

            TrackSand = new float[n];
            for (int c = 0; c < at.Length - 1; c++)
            {
                int a = at[c], b = Mathf.Max(at[c + 1], a + 1);
                for (int i = a; i <= b && i < n; i++)
                    TrackSand[i] = Mathf.Lerp(ControlSand[c], ControlSand[c + 1], Mathf.SmoothStep(0f, 1f, (i - a) / (float)(b - a)));
            }

            for (int i = at[at.Length - 1]; i < n; i++) TrackSand[i] = ControlSand[ControlSand.Length - 1];
        }

        /// <summary>Softness 0 (firm) .. 1 (deep) at world (x, z).</summary>
        public static float At(float x, float z)
        {
            if (PyramidLayout.Metric(x, z) < PyramidLayout.OuterR + 4f) return 0f; // stone: the whole pyramid and its foot are firm
            var p = new Vector2(x, z);
            bool near = DesertLayout.NearestTrack(p, NearSearch, out float dist, out int idx)
                        || DesertLayout.NearestTrack(p, FarSearch, out dist, out idx);
            if (!near) { dist = FarSearch * 2f; idx = -1; }

            float drift = DesertBeats.DriftSoftnessAt(idx, dist); // authored sand traps on the route (drift zones and the dune wall's soft face)
            if (drift > DesertBeats.StripFirm) { float strip = DesertBeats.StripCover(p, idx); if (strip > 0f) drift = Mathf.Lerp(drift, DesertBeats.StripFirm, strip); }   // the pre-laid board strip of drift zone 0 (D-solo-2)
            return Mathf.Max(Mathf.Max(drift, Mathf.Max(CanyonSetPieces.PitSoftness(x, z), SlapstickTerrain.PitSoftness(x, z))), Natural(p, x, z, dist, idx)); // + the canyon chasm's sand floor
        }

        private static float Natural(Vector2 p, float x, float z, float dist, int idx)
        {

            float road = Mathf.SmoothStep(0f, 1f, (dist - RoadFirm) / RoadBlend);
            if (road <= 0f) return 0f;

            float pad = DesertHeight.PadInfo(p, out _);
            float padK = Mathf.SmoothStep(0f, 1f, (pad - (DesertLayout.PadRadius + 4f)) / PadBlendOut);
            if (padK <= 0f) return 0f;

            float stretch = idx >= 0 ? TrackSand[idx] : OpenDesert;
            stretch = Mathf.Lerp(stretch, OpenDesert, Mathf.SmoothStep(0f, 1f, (dist - 60f) / 90f));
            if (stretch <= 0f) return 0f;

            // dune profile (about -0.7..+0.7, scaled by local strength): the upper quarter is firm crest, the rest softens to deep trough
            float t = Mathf.Clamp01(0.5f + DesertHeight.Dunes(x, z) / 0.6f);
            float dune = Mathf.Lerp(1f, 0.1f, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.35f));
            return Mathf.Clamp01(road * padK * stretch * dune);
        }
    }
}
