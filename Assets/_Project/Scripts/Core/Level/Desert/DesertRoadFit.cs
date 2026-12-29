using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Lane ROADFIT (2026-12-15): re-shapes the terrain around the hairpin/dune-face stretch (Control 3..6) so the road traverses ONE smooth big dune massif instead of stacked terraces.
    /// Pure and deterministic. <see cref="Apply"/> is hooked into <see cref="DesertHeight.Height"/> with one line.
    ///  - a smooth "massif" surface S = Gaussian average of the road elevations (sigma ~60 m) plus a ridge spine between the two long legs (the spur the hairpin wraps round, apex at its west nose);
    ///  - the road is a BENCH on that surface: its own elevation across the corridor, easing to the massif over a soft shoulder whose width grows with the cut/fill depth (slope stays under ~0.45: cut-and-fill,
    ///    never a vertical wall); the shoulder edge wobbles so it reads slumped, not machined;
    ///  - the whole thing fades into the original land beyond ~200 m from the road stretch.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure sample tables built once from DesertLayout.")]
    public static class DesertRoadFit
    {
        public const float SigmaS = 58f;          // massif smoothing radius (m)
        public const float FootMin = 14f, FootPerM = 2.5f, ShoulderBlend = 18f;   // cut/fill footprint sigma = min + perM * |cut or fill depth|; bench-to-massif blend width
        public const float FadeNear = 55f, FadeFar = 210f;           // zone fade: full effect within FadeNear of the stretch, none beyond FadeFar
        public const float RidgeHeight = 17f, RidgeWidth = 54f;      // spine between the legs: height at the west nose, half-width
        public const float ApexBoost = 0f;

        public static readonly float ArcA, ArcB;
        private static readonly Vector2[] P;
        private static readonly float[] Y, Base, Cut, Sigma;
        private static readonly Vector2 Lo, Hi;
        private static readonly Vector2 SpineA, SpineB;   // ridge spine: west nose -> east end

        static DesertRoadFit()
        {
            ArcA = ArcOf(3) - 70f; ArcB = ArcOf(6) - 30f;
            var c5 = new Vector2(DesertLayout.Control[5].x, DesertLayout.Control[5].z);
            SpineA = c5 + new Vector2(28f, -8f); SpineB = c5 + new Vector2(230f, -10f);
            var p = new System.Collections.Generic.List<Vector2>(); var y = new System.Collections.Generic.List<float>();
            for (int i = 0; i < DesertLayout.Track.Length; i++)
            {
                float a = DesertLayout.TrackArc[i];
                if (a < ArcA || a > ArcB) continue;
                p.Add(DesertLayout.Track[i]); y.Add(DesertLayout.TrackElev[i]);
            }

            P = p.ToArray(); Y = y.ToArray(); Base = new float[P.Length]; Cut = new float[P.Length]; Sigma = new float[P.Length];
            Lo = new Vector2(float.MaxValue, float.MaxValue); Hi = -Lo;
            foreach (Vector2 q in P) { Lo = Vector2.Min(Lo, q); Hi = Vector2.Max(Hi, q); }
            Lo -= Vector2.one * FadeFar; Hi += Vector2.one * FadeFar;
            for (int i = 0; i < P.Length; i++)
            {
                Base[i] = Massif(P[i], 0f);
                Cut[i] = Y[i] - Base[i]; Sigma[i] = FootMin + FootPerM * Mathf.Abs(Cut[i]);
            }
        }

        private static float ArcOf(int control)
        {
            DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[control].x, DesertLayout.Control[control].z), 80f, out _, out int k);
            return DesertLayout.TrackArc[Mathf.Max(k, 0)];
        }

        private static float Sm(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>The smooth big-dune surface at p: Gaussian average of the road elevations + the ridge spine + (away from the road) gentle dune and hill relief. <paramref name="off"/> = distance from the road.</summary>
        private static float Massif(Vector2 p, float off)
        {
            float dmin2 = float.MaxValue;
            for (int i = 0; i < P.Length; i++) { float d2 = (p - P[i]).sqrMagnitude; if (d2 < dmin2) dmin2 = d2; }
            float s = 0f, n = 0f, k = -0.5f / (SigmaS * SigmaS);
            for (int i = 0; i < P.Length; i++)
            {
                float rel = (p - P[i]).sqrMagnitude - dmin2;
                if (rel > 36f * SigmaS * SigmaS * 0.25f) continue;
                float w = Mathf.Exp(rel * k); s += w * Y[i]; n += w;
            }

            float h = s / n + Ridge(p);
            h += (DesertHeight.Dunes(p.x, p.y) * 5f + DesertHeight.Hills(p.x, p.y) * 9f) * Sm((off - 8f) / 60f);
            return h;
        }

        /// <summary>The spine the hairpin wraps round: a long soft ridge from the apex nose east between the two legs, tallest at the nose.</summary>
        private static float Ridge(Vector2 p)
        {
            Vector2 ab = SpineB - SpineA; float t = Mathf.Clamp01(Vector2.Dot(p - SpineA, ab) / ab.sqrMagnitude);
            float d = Vector2.Distance(p, SpineA + ab * t);
            float h = RidgeHeight * Mathf.Lerp(1f, 0.35f, Sm(t));
            float rw = RidgeWidth * (0.9f + 0.3f * Sm(t));
            float nose = 1f - Sm((Vector2.Dot(p - SpineA, ab) / ab.magnitude + 30f) / 90f) * 0f;   // (the ridge simply ends in the Gaussian: no extra taper)
            return h * Mathf.Exp(-(d * d) / (rw * rw)) * nose;
        }

        /// <summary>Blends the original terrain height <paramref name="res"/> toward the dune-face fit around the stretch; unchanged far away.</summary>
        public static float Apply(float x, float z, float res)
        {
            if (x < Lo.x || x > Hi.x || z < Lo.y || z > Hi.y) return res;
            var p = new Vector2(x, z);
            int ni = 0; float dmin2 = float.MaxValue;
            for (int i = 0; i < P.Length; i++) { float d2 = (p - P[i]).sqrMagnitude; if (d2 < dmin2) { dmin2 = d2; ni = i; } }
            float dn = Mathf.Sqrt(dmin2);
            float m = 1f - Sm((dn - FadeNear) / (FadeFar - FadeNear));
            if (m <= 0f) return res;

            // distance to the polyline (nearest sample's two segments), so the corridor edge does not ripple at the 6 m sample spacing
            float d = dn;
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                int j = ni + sgn; if (j < 0 || j >= P.Length) continue;
                Vector2 a = P[ni], ab = P[j] - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                d = Mathf.Min(d, Vector2.Distance(p, a + ab * t));
            }

            // road elevation under p (nearest few samples only: this is the exact bench level inside the corridor)
            float y = 0f, yn = 0f;
            for (int i = Mathf.Max(0, ni - 8); i <= Mathf.Min(P.Length - 1, ni + 8); i++)
            {
                float w = Mathf.Exp(-((p - P[i]).sqrMagnitude - dmin2) / 72f);
                y += w * Y[i]; yn += w;
            }

            y /= yn;

            // cut/fill offset C: every road sample pulls the surface by (road - massif) with a Gaussian footprint whose width grows with the depth, so there is no nearest-leg seam between the hairpin legs
            float num = 0f, den = 0f, sig = 0f;
            for (int i = 0; i < P.Length; i++)
            {
                float di = Mathf.Sqrt((p - P[i]).sqrMagnitude) - 9f;
                if (di < 0f) di = 0f;
                float sg = Sigma[i];
                if (di > 3.2f * sg) continue;
                float k = Mathf.Exp(-0.5f * di * di / (sg * sg));
                num += k * Cut[i]; den += k; sig += k * sg;
            }

            float c = 0f;
            if (den > 1e-5f)
            {
                float den0 = sig / den * 2.507f / 6f;            // sum of K at the road centre for this footprint width (samples are ~6 m apart)
                c = num / den * Sm(den / den0);
            }

            float fit = Mathf.Lerp(y, Massif(p, dn) + c, Sm((d - 6f) / ShoulderBlend));   // bench: exact road level in the corridor, easing to the shifted massif over a soft shoulder
            float r = Mathf.Lerp(res, fit, m);

            // Past either end of the stretch the nearest fitted sample is still the end sample, so the bench would hold that end's level as a plateau while the road keeps climbing/falling
            // (camp 1 sat 7 m above its control elevation, the road 12 m high, checkpoint unreachable): where the nearest road is OUTSIDE the stretch, the corridor keeps the unfitted road-following ground.
            if (DesertLayout.NearestTrack(p, FadeFar, out float dg, out int gi))
            {
                float ga = DesertLayout.TrackArc[gi];
                if (ga > ArcB + 1f || ga < ArcA - 1f) r = Mathf.Lerp(r, res, 1f - Sm((dg - DesertHeight.CorridorHalf) / (ShoulderBlend + 12f)));
            }

            return r;
        }
    }
}
