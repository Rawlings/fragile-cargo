using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Lane REVEAL3 (2026-12-16): two authored "what is around the corner" reveals, pure and deterministic, added to <see cref="DesertHeight"/> (one line, faded out inside the road corridor).
    ///  1 SLOT: a 100 m slot-canyon passage right after the nomad camp: two sandstone walls close to ~9.5 m either side of the road, stratified ledges, a bent crest line, then the walls open out.
    ///  2 VISTA: the road runs a low berm that hides everything on its left, then the berm ends and the land falls ~75 m into a vast stratified canyon (union of wandering discs, world-space so no
    ///    nearest-sample seams) with a mesa island: the road is left on a rim shelf.
    /// All numbers live here (data-driven constants); the Editor only paints/decorates by reading <see cref="SlotWeight"/> / <see cref="VistaDepth"/>.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure feature table built once from DesertLayout.")]
    public static class DesertReveals
    {
        public const float SlotHalfFloor = 10.5f, SlotWallH = 26f, SlotRamp = 34f;
        public const float VistaDepth0 = 78f;
        public const float RadMin = 95f, RadMax = 150f;   // REVEAL5: far rim at most 19+2*150 m out, inside the map (it used to run off the east edge: the empty fogged plain beyond read as a flat grey slab)
        public const float RimLat = 11f;            // REVEAL5: lip ~13 m from the road centre (was 19; DesertHeight eases the cut in over 8-16 m): from the 2.8 m eye the lip sits ~12 deg below the horizon, so the canyon floor fills the band under it
        public const float BermH = 0f;   // RIMMESH: the berm is now smooth Blender mounds (DesertRevealDress.Berm); the terrain Gaussian ended in a faceted wedge. Old value 3.4 m, mound heights below.
        public const float BermMoundH = 3.4f;            // REVEAL4: the screening berm only just clears the driver's eye, then ends in one frame

        public static bool Coarse;                  // REVEAL4: true while the terrain heightmap is baked: no ledge steps (they alias into big triangles); the visual skin keeps them
        public static readonly float SlotA, SlotB, VistaA, VistaB, BermA;
        private static readonly Vector2[] VistaPts; private static readonly float[] VistaR;
        public static readonly Vector2 Mesa; public const float MesaR = 58f, MesaH = 46f;

        static DesertReveals()
        {
            SlotA = A(6, 105f); SlotB = A(6, 215f);
            VistaA = A(10, 105f); VistaB = A(10, 250f); BermA = VistaA - 95f;   // REVEAL4: vista moved 80 m on, past the end of the wadi stream (it used to end at the lip)
            int n = 9; VistaPts = new Vector2[n]; VistaR = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), s = Mathf.Lerp(VistaA, VistaB + 90f, t);
                var f = CanyonSetPieces.At(s);
                float rad = Mathf.Lerp(RadMin, RadMax, Mathf.Sqrt(t)) * (0.9f + 0.2f * (Hash(i * 13 + 3) / 65535f));
                VistaR[i] = rad;
                VistaPts[i] = f.P - f.R * (RimLat + rad + 5f * Mathf.Sin(i * 1.9f));   // left of travel; centre = rim + radius, so the lip stays ~RimLat m from the road
            }
            Mesa = VistaPts[6] + (VistaPts[6] - CanyonSetPieces.At(Mathf.Lerp(VistaA, VistaB + 90f, 6 / 8f)).P).normalized * 0.12f * VistaR[6];   // REVEAL5: the mesa stands on the middle of a canyon disc (it used to sit past the far wall)
        }

        private static float A(int c, float off)
        {
            DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k);
            return DesertLayout.TrackArc[Mathf.Max(k, 0)] + off;
        }

        private static float Sm(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        private static float N(float x, float z, float k) => 0.5f + 0.5f * Mathf.Sin(x * 0.131f * k + 1.7f) * Mathf.Sin(z * 0.173f * k - 0.6f) * 0.7f + 0.15f * Mathf.Sin((x + z) * 0.31f * k);
        private static int Hash(int n) { unchecked { uint h = (uint)n * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (int)(h & 0xFFFF); } }

        /// <summary>Half width of the slot floor at route arc s (m); the same figure <see cref="Delta"/> uses (the editor clads the walls from it).</summary>
        public static float SlotHalf(float s) { float w = SlotWeight(s); return SlotHalfFloor + 3.5f * Mathf.Sin(s * 0.06f) * w + (1f - w) * 40f; }

        public static bool Active(float s) => (s > SlotA - 60f && s < SlotB + 60f) || (s > BermA - 40f && s < VistaB + 140f);

        /// <summary>Slot walls 0..1 at route-local (s, al): how far the walls have closed in (peaks mid-passage).</summary>
        public static float SlotWeight(float s) => Sm((s - SlotA) / SlotRamp) * (1f - Sm((s - SlotB) / SlotRamp));

        /// <summary>Metres the vista canyon is cut below the natural ground at world (x, z) (0 outside). Positive = depth.</summary>
        public static float VistaDepth(float x, float z)
        {
            float wx = x + (N(x * 0.6f, z * 0.6f, 0.8f) - 0.5f) * 22f, wz = z + (N(z * 0.6f + 9f, x * 0.6f - 4f, 0.8f) - 0.5f) * 22f, v = 0f;
            for (int i = 0; i < VistaPts.Length; i++)
            {
                float dx = wx - VistaPts[i].x, dz = wz - VistaPts[i].y, r = VistaR[i]; if (Mathf.Abs(dx) > r || Mathf.Abs(dz) > r) continue;
                v = Mathf.Max(v, 1f - Mathf.Sqrt(dx * dx + dz * dz) / r);
            }
            if (v <= 0f) return 0f;
            // the wadi pool/stream (lane WADI) must not end up on the canyon floor: no cut within its valley
            float wadiFree = 1f;
            if (DesertWadi.Nearest(x, z, out float wd, out _, out _, out _)) wadiFree = Sm((wd - 70f) / 40f);
            if (wadiFree <= 0f) return 0f;
            // stratified walls: a steep rim, then flat shelves (caprock ledges) down to a floor
            float t = Sm(v / 0.27f), tt = t * 6f, fl = Mathf.Floor(tt);
            t = Mathf.Lerp(t, (fl + Sm((tt - fl) / 0.4f)) / 6f, Coarse ? 0.12f : 0.7f);
            float depth = VistaDepth0 * t * (0.92f + 0.16f * N(x * 0.5f, z * 0.5f, 1f)) * wadiFree;
            // a mesa island stands out of the canyon floor
            float md = Vector2.Distance(new Vector2(x, z), Mesa) / MesaR;
            if (md < 1f) { float q = Sm((1f - md) / 0.45f); float lt = q * 3f, lf = Mathf.Floor(lt); q = Mathf.Lerp(q, (lf + Sm((lt - lf) / 0.45f)) / 3f, 0.6f); depth -= Mathf.Min(depth, MesaH * q); }
            return depth;
        }

        /// <summary>Metres added to the terrain at (x, z); <paramref name="idx"/> is the nearest track sample (or -1). Caller fades this out inside the road corridor.</summary>
        public static float Delta(float x, float z, int idx)
        {
            float sum = -VistaDepth(x, z);
            if (idx < 0) return sum;
            DesertRegionA.Local(x, z, idx, out float s, out float l);
            if (!Active(s)) return sum;
            float al = Mathf.Abs(l);
            // 1 slot canyon
            float w = SlotWeight(s);
            if (w > 0f)
            {
                float half = SlotHalf(s);                                                                  // narrowest mid-passage, bent
                float crest = (0.78f + 0.4f * N(s * 0.45f, l * 0.2f, 0.7f)) * (0.88f + 0.24f * Mathf.Sin(s * 0.05f + (l < 0f ? 0f : 2f)));
                float face = Sm((al - half) / 10f);                                                      // near-vertical face
                float lt = face * 4f, lf = Mathf.Floor(lt); face = Mathf.Lerp(face, (lf + Sm((lt - lf) / 0.5f)) / 4f, Coarse ? 0.05f : 0.45f);   // sandstone ledges
                sum += SlotWallH * crest * w * face * (1f - Sm((al - 62f) / 60f) * 0.85f);
            }
            // 2 berm that hides the vista until the road reaches the lip
            if (s > BermA - 40f && s < VistaA + 30f)
            {
                float side = l < 0f ? 1f : 0.25f, ramp = Sm((s - (BermA - 40f)) / 45f) * (1f - Sm((s - (VistaA - 2f)) / 9f));   // REVEAL4: ends abruptly at the crest
                sum += BermH * side * ramp * Mathf.Exp(-Mathf.Pow((al - 15f) / 7f, 2f)) * (0.9f + 0.2f * N(s * 0.2f, l * 0.2f, 0.6f));
            }
            return sum;
        }
    }
}
