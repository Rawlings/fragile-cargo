using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Lane REGION-A (2026-12-15): the first stretch after the pyramid (Control 1..7) as a sequence of distinct landscapes with road-level reveals. Pure and deterministic; added to
    /// <see cref="DesertHeight"/> (one line) and read by the terrain painter. Everything is placed in route-local (s = arc, l = right of travel) so the road corridor (|l| &lt; ~14) is untouched.
    ///  1 salt flat: bright white crust, inselbergs standing out of it at 25-110 m, a lone wreck.
    ///  2 volcanic plain: dark cinder ground, a cinder cone on the skyline to the left.
    ///  3 sand-wall corridor: tall dune ridges either side that close in, then open.
    ///  4 knife crest: the road tops a ridge and the land falls away on both sides (the valley reveal).
    ///  5 red fin corridor: sandstone fins across the road's sides like a slotted wall.
    ///  6 the arch (Blender mesh) and its shoulders, then a hoodoo field.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure feature table built once from DesertLayout.")]
    public static class DesertRegionA
    {
        public struct Dome { public float S, L, R, H; public int Seed; public Vector2 W; }   // W = world-space centre (features far from the road must not depend on the nearest track sample's frame)

        public static readonly float SaltA, SaltB, VolcA, VolcB, WallA, WallB, CrestA, CrestB, FinA, FinB, ArchS, HoodooA, HoodooB, WreckS;
        public static readonly Dome[] Domes;
        public static readonly Dome Cone;
        private const float FinSpacing = 17f;
        /// <summary>The terrain fins are replaced by sculpted Blender ridges (DesertRegionABuild, Own_RegionA_Fin_*); 0 = flat terrain there, only the back wall remains.</summary>
        public const float FinTerrainScale = 0f;

        static DesertRegionA()
        {
            // ROADFIT 2026-12-15: re-fitted to the reshaped road (S1 = NE straight after the pyramid, crest at Control 2, plunge, leg A = straight at the foot of the dune face, hairpin legs B/C, leg D = camp straight).
            SaltA = A(1, 40f); SaltB = A(2, 110f);                    // salt flat: S1 up to the crest
            VolcA = A(2, 70f); VolcB = A(3, 60f);                     // cinder ground on the plunge, cone to the left
            WallA = WallB = 0f;                                       // the twin sand-wall corridor is retired: both flanks of the hairpin legs are the dune massif now (DesertRoadFit)
            CrestA = A(2, -40f); CrestB = A(2, 90f);                  // knife crest = the first crest (Control 2): the land falls away both sides, the cone and the salt flat show
            FinA = A(3, 15f); FinB = A(3, 185f);                      // red fin corridor along leg A, LEFT flank only (the right flank is the hairpin face)
            ArchS = A(7, -45f); HoodooA = A(7, 25f); HoodooB = A(7, 150f);   // the arch closes the camp straight; hoodoos on the climb out of the dry wash
            WreckS = A(1, 200f);
            Domes = new[]
            {
                D(1, 60f, -150f, 26f, 20f), D(1, 130f, 175f, 34f, 34f), D(1, 190f, -215f, 28f, 22f),   // inselbergs on the early flat, well clear of the slapstick walls' gates
                D(7, -45f, -29f, 15f, 17f), D(7, -45f, 29f, 15f, 14f),                              // arch shoulders
            };
            Cone = D(2, 135f, -300f, 135f, 64f);
            MakeBlobs(SaltA - 30f, SaltB + 30f, 38f, 85f, 190f, 101, out SaltPts, out SaltR);
            MakeBlobs(CrestA - 40f, CrestB + 40f, 40f, 170f, 260f, 4242, out CrestPts, out CrestR, 0f);
            MakeBlobs(VolcA - 20f, VolcB + 20f, 38f, 80f, 170f, 777, out VolcPts, out VolcR);                      // cinder cone: on the skyline left of the plunge, visible from the S-bend
        }

        private static Vector2[] SaltPts, VolcPts, CrestPts; private static float[] SaltR, VolcR, CrestR;
        private static void MakeBlobs(float a, float b, float step, float r0, float r1, int seed, out Vector2[] pts, out float[] rad, float wander = 0.6f)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt((b - a) / step) + 1); pts = new Vector2[n]; rad = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), s = Mathf.Lerp(a, b, t), h = Hash(seed + i * 17) / 65535f, h2 = Hash(seed + i * 29 + 5) / 65535f;
                var f = CanyonSetPieces.At(s);
                pts[i] = f.P + f.R * ((h2 - 0.5f) * 2f * r0 * wander);                                   // lobes wander either side of the road
                rad[i] = Mathf.Lerp(r0, r1, h) * (0.35f + 0.65f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.15f - 0.075f)));   // taper at both ends
            }
        }

        private static float Blobs(Vector2[] pts, float[] rad, float x, float z)
        {
            float wx = x + (N(x * 0.7f, z * 0.7f, 0.9f) - 0.5f) * 70f, wz = z + (N(z * 0.7f + 9f, x * 0.7f - 4f, 0.9f) - 0.5f) * 70f;   // organic, fractal-ish lobe edges
            float v = 0f;
            for (int i = 0; i < pts.Length; i++)
            {
                float dx = wx - pts[i].x, dz = wz - pts[i].y, r = rad[i]; if (Mathf.Abs(dx) > r || Mathf.Abs(dz) > r) continue;
                v = Mathf.Max(v, 1f - Sm(Mathf.Sqrt(dx * dx + dz * dz) / r));
            }
            return v;
        }

        private static float A(int c, float off)
        {
            DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k);
            return DesertLayout.TrackArc[Mathf.Max(k, 0)] + off;
        }

        private static Dome D(int c, float off, float l, float r, float h)
        {
            float s = A(c, off);
            var f = CanyonSetPieces.At(s);
            return new Dome { S = s, L = l, R = r, H = h, Seed = c * 31 + (int)off, W = f.P + f.R * l };
        }

        private static float Sm(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        private static float Ramp(float s, float a, float b, float run) => Sm((s - a) / run) * (1f - Sm((s - b) / run));
        private static float N(float x, float z, float k) => 0.5f + 0.5f * Mathf.Sin(x * 0.131f * k + 1.7f) * Mathf.Sin(z * 0.173f * k - 0.6f) * 0.7f + 0.15f * Mathf.Sin((x + z) * 0.31f * k);
        private static int Hash(int n) { unchecked { uint h = (uint)n * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (int)(h & 0xFFFF); } }

        /// <summary>Route-local coordinates of (x, z) from the nearest sample: arc s and lateral l (positive = right of travel).</summary>
        public static void Local(float x, float z, int idx, out float s, out float l)
        {
            var t = DesertLayout.Track; int n = t.Length;
            Vector2 d = (t[Mathf.Min(idx + 1, n - 1)] - t[Mathf.Max(idx - 1, 0)]).normalized, rel = new Vector2(x, z) - t[idx];
            s = DesertLayout.TrackArc[idx] + Vector2.Dot(rel, d); l = rel.x * d.y - rel.y * d.x;
        }

        /// <summary>True when route arc s is anywhere region A can matter (cheap early-out).</summary>
        public static bool Active(float s) => s > SaltA - 80f && s < HoodooB + 60f;

        /// <summary>Metres added to the terrain at (x, z). <paramref name="idx"/> is the nearest track sample (or -1).</summary>
        public static float Delta(float x, float z, int idx)
        {
            if (idx < 0) return 0f;
            Local(x, z, idx, out float s, out float l);
            if (!Active(s)) return 0f;
            float al = Mathf.Abs(l), sum = 0f;
            for (int i = 0; i < Domes.Length; i++) sum += DomeH(Domes[i], s, l, x, z);
            sum += ConeH(s, l, x, z);
            // sand-wall corridor: ridges close in either side of the road, taller on the left, with wandering crest lines
            float wall = WallB > WallA ? Ramp(s, WallA, WallB, 45f) : 0f;
            if (wall > 0f)
            {
                float side = l < 0f ? 1f : 0.78f, crest = (0.75f + 0.45f * N(s * 0.5f, l * 0.2f, 0.7f)) * (0.85f + 0.3f * Mathf.Sin(s * 0.045f + (l < 0f ? 0f : 2f)));
                sum += 31f * side * crest * wall * Sm((al - 26f) / 40f) * (1f - Sm((al - 120f) / 90f));
            }
            // knife crest: terrain falls away on both sides so the climbing road tops a ridge with a view into valleys
            // REVEAL3: world-space blob field instead of Ramp(s): s (nearest sample's arc) jumps at the bisector between hairpin legs, which cut a 26 m cliff with a ruler-straight edge into the terrain (the pale 'rectangle').
            float cr = Blobs(CrestPts, CrestR, x, z);
            if (cr > 0f) sum -= 26f * cr * Sm((al - 22f) / 55f) * (1f - 0.4f * Sm((al - 180f) / 150f)) * (0.85f + 0.3f * N(x * 0.3f, z * 0.3f, 0.5f));
            sum += Fins(s, l, al, x, z);
            return sum;
        }

        private static float DomeH(in Dome d, float s, float l, float x, float z)
        {
            float ds = x - d.W.x, dl = z - d.W.y, r = Mathf.Sqrt(ds * ds + dl * dl);
            if (r >= d.R * 1.15f) return 0f;
            float q = r / d.R * (1f + 0.18f * (N(x * 0.4f, z * 0.4f, 1f) - 0.5f));
            float top = 1f - Mathf.Clamp01(q * q * q * 0.6f);            // rounded dome with a broad shoulder
            float prof = Sm((1f - q) / 0.55f), tt = prof * 4f, fl = Mathf.Floor(tt);
            prof = Mathf.Lerp(prof, (fl + Sm((tt - fl) / 0.45f)) / 4f, 0.55f);   // caprock ledges: steep faces, flat shelves
            return d.H * prof * (0.92f + 0.16f * N(x, z, 2.3f)) * top;
        }

        private static float ConeH(float s, float l, float x, float z)
        {
            float ds = x - Cone.W.x, dl = z - Cone.W.y, r = Mathf.Sqrt(ds * ds + dl * dl);
            if (r >= Cone.R) return 0f;
            float q = r / Cone.R, h = Cone.H * Mathf.Pow(1f - q, 1.15f) * (0.94f + 0.12f * N(x * 0.2f, z * 0.2f, 1f));
            return h - Cone.H * 0.17f * Mathf.Exp(-Mathf.Pow(q / 0.1f, 2f)) * (1f - q);   // summit crater
        }

        private static float Fins(float s, float l, float al, float x, float z)
        {
            float w = Ramp(s, FinA, FinB, 18f) * (1f - Sm((l - 6f) / 14f));   // left of travel only
            if (w <= 0f) return 0f;
            float u = (s - FinA) / FinSpacing + (l < 0f ? 0.5f : 0f);
            int k = Mathf.FloorToInt(u); float f = u - k;
            float hh = 8f + 10f * (Hash(k * 7 + (l < 0f ? 3 : 5)) / 65535f);
            float along = Sm((0.5f - Mathf.Abs(f - 0.5f)) / 0.07f) * 1f;                // fin thickness ~ 0.4 spacing, softly rounded
            along = Sm((0.22f - Mathf.Abs(f - 0.5f)) / 0.12f);   // softly rounded fins (no machined edges)
            float lat = Sm((al - 16f) / 9f) * (1f - Sm((al - 58f) / 20f));
            float fin = hh * along * lat * (0.9f + 0.2f * N(x * 0.5f, z * 0.5f, 1f));
            float back = 16f * Sm((al - 52f - 14f * Mathf.Sin(s * 0.031f) - 10f * N(s * 0.2f, 0f, 0.4f)) / 26f) * (0.8f + 0.4f * N(s * 0.3f, l * 0.15f, 0.6f));
            return Mathf.Max(fin * FinTerrainScale, back) * w;
        }

        /// <summary>Surface paint weights 0..1 at (x, z): bright salt, red sandstone, dark cinder. Zero away from region A.</summary>
        public static void Paint(float x, float z, int idx, float dist, out float salt, out float red, out float cinder)
        {
            salt = red = cinder = 0f;
            if (idx < 0) return;
            Local(x, z, idx, out float s, out float l);
            if (!Active(s)) return;
            // REVEAL3: salt and cinder are world-space blob fields (round lobes along the route, domain-warped). The old Ramp(s) x lateral-distance mask used the nearest sample's arc, which
            // jumps at the bisector between road legs and along the ramp ends: that is the ruler-straight pale rectangle and the straight-edged dark patch.
            salt = Blobs(SaltPts, SaltR, x, z);
            float vc = Blobs(VolcPts, VolcR, x, z);
            float ds = x - Cone.W.x, dl = z - Cone.W.y, cr = Mathf.Sqrt(ds * ds + dl * dl) / Cone.R;
            cinder = Mathf.Max(vc, 1f - Sm((cr - 0.8f) / 0.7f));
            // ROADFIT: red sandstone only where there is sandstone (fin corridor, arch + hoodoos); the hairpin dune face stays sand
            float rdF = Ramp(s, FinA - 60f, FinB + 30f, 40f) * (1f - Sm((dist - 60f) / 200f)), rdH = Ramp(s, ArchS - 80f, HoodooB, 50f) * (1f - Sm((dist - 60f) / 200f));
            red = Mathf.Max(rdF * Mathf.Max(0.55f, Ramp(s, FinA - 30f, FinB + 30f, 25f)), rdH * 0.55f);
            for (int i = 0; i < Domes.Length; i++) red = Mathf.Max(red, Sm((DomeH(Domes[i], s, l, x, z) / Domes[i].H - 0.04f) / 0.2f));   // inselbergs are bare rock
            red *= 1f - 0.5f * salt * (1f - 0.7f * Sm((Mathf.Abs(l) - 25f) / 20f));
        }
    }
}
