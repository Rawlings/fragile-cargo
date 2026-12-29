using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// The terrain height function (pure, deterministic, thread-safe after <see cref="Prepare"/>). The Terrain builder bakes it into a heightmap and gameplay/scatter code can query it.
    /// Contract (v2, elevated route): along the Track (+/- <see cref="CorridorHalf"/>) Height equals the interpolated AmazonLayout.TrackElev (cross-slope zero); pads of
    /// radius PadRadius around Base Camp / each checkpoint are flat at their own control-point elevation; the harbour quay aprons are y = BaseY; the river band
    /// (z in [FarDockZ, HarborDockZ]) is carved to <see cref="RiverFloorY"/> across ALL x with sloped banks; each crossing is a ravine perpendicular to the track
    /// (floor at DeckY - Depth, banks reach the deck level at <see cref="CrossingLipHalf"/> from the crossing centre along the track).
    /// Beside the track the ground may rise or fall by at most ~0.5 m per metre of distance (about 27 degrees), so a car can always recover.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Deterministic height field built lazily from constants; identical every session.")]
    public static class AmazonHeight
    {
        public const float RiverCenterZ = (AmazonLayout.HarborDockZ + AmazonLayout.FarDockZ) * 0.5f; // -72
        public const float RiverHalfBand = (AmazonLayout.HarborDockZ - AmazonLayout.FarDockZ) * 0.5f; // 20
        public const float RiverFloorY = -3f;
        public const float QuayHalfX = 30f;       // flat aprons north and south of the river around the basin
        public const float CorridorHalf = 6f;     // flat half-width of the track corridor (road is TrackWidth = 10)
        public const float SideSlope = 0.5f;      // max rise/fall per metre beside the corridor
        public const float MinHeight = -8f, MaxHeight = 140f; // terrain object range used by the builder

        /// <summary>Water surface of crossing i (about 0.7 m above its ravine floor).</summary>
        public static float CrossingWaterY(int i) => AmazonLayout.Crossings[i].DeckY - AmazonLayout.Crossings[i].Depth + 0.7f;

        /// <summary>Half distance along the track (from the crossing centre) at which the ravine bank meets the deck level again.</summary>
        public static float CrossingLipHalf(int i)
        {
            AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[i];
            return c.Width * 0.5f + c.Depth * (c.Depth > 8f ? 0.45f : 0.8f);
        }

        /// <summary>Unit direction the crossing's creek flows along (perpendicular to the track, towards lower land).</summary>
        public static Vector2 CrossingFlow(int i) { Prepare(); return _flow[i]; }

        // ---- cached spatial data (built once) ----
        private const float CellS = 10f;
        private const float EnvCell = 25f;
        private const float MaxInfluence = 330f;
        private static readonly object Lock = new object();
        private static volatile bool _ready;
        private static int _nx, _nz, _ex, _ez;
        private static int[] _nearIdx;
        private static float[] _nearDist;
        private static float[] _env;
        private static Vector2[] _flow;
        private static readonly Vector2 RidgeCentre = new Vector2(665f, 860f);

        public static void Prepare()
        {
            if (_ready) return;
            lock (Lock)
            {
                if (_ready) return;
                Vector2[] tr = AmazonLayout.Track;
                _nx = Mathf.CeilToInt((AmazonLayout.MaxX - AmazonLayout.MinX) / CellS) + 1;
                _nz = Mathf.CeilToInt((AmazonLayout.MaxZ - AmazonLayout.MinZ) / CellS) + 1;
                _nearIdx = new int[_nx * _nz]; _nearDist = new float[_nx * _nz];
                for (int cz = 0; cz < _nz; cz++)
                    for (int cx = 0; cx < _nx; cx++)
                    {
                        float px = AmazonLayout.MinX + (cx + 0.5f) * CellS, pz = AmazonLayout.MinZ + (cz + 0.5f) * CellS;
                        float best = float.MaxValue; int bi = 0;
                        for (int i = 0; i < tr.Length; i++)
                        {
                            float dx = tr[i].x - px, dz = tr[i].y - pz, d = dx * dx + dz * dz;
                            if (d < best) { best = d; bi = i; }
                        }
                        _nearIdx[cz * _nx + cx] = bi; _nearDist[cz * _nx + cx] = Mathf.Sqrt(best);
                    }
                // Envelope: inverse-distance weighted track elevation (every 3rd point), sampled on a coarse grid.
                _ex = Mathf.CeilToInt((AmazonLayout.MaxX - AmazonLayout.MinX) / EnvCell) + 1;
                _ez = Mathf.CeilToInt((AmazonLayout.MaxZ - AmazonLayout.MinZ) / EnvCell) + 1;
                _env = new float[_ex * _ez];
                for (int gz = 0; gz < _ez; gz++)
                    for (int gx = 0; gx < _ex; gx++)
                    {
                        float px = AmazonLayout.MinX + gx * EnvCell, pz = AmazonLayout.MinZ + gz * EnvCell;
                        float sw = 0f, se = 0f;
                        for (int i = 0; i < tr.Length; i += 3)
                        {
                            float dx = tr[i].x - px, dz = tr[i].y - pz, q = dx * dx + dz * dz + 900f;
                            float w = 1f / (q * Mathf.Sqrt(q));
                            sw += w; se += w * AmazonLayout.TrackElev[i];
                        }
                        _env[gz * _ex + gx] = se / sw;
                    }
                var flow = new Vector2[AmazonLayout.Crossings.Length];
                for (int i = 0; i < flow.Length; i++)
                {
                    AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[i];
                    Vector2 perp = new Vector2(-c.Dir.y, c.Dir.x);
                    Vector2 a = c.Center + perp * 150f, b = c.Center - perp * 150f;
                    flow[i] = Land(a.x, a.y, 200f) <= Land(b.x, b.y, 200f) ? perp : -perp;
                }
                _flow = flow;
                _ready = true;
            }
        }

        public static float Height(float x, float z)
        {
            if (_flow == null) Prepare();
            // 1. anchors: the distance to the nearest flat feature and the elevation it holds
            float dT = 1e9f, e = 0f;
            bool has = Near(x, z, out float nd, out float ne);
            if (has) { dT = Mathf.Max(0f, nd - CorridorHalf); e = ne; }
            float padD = PadInfo(x, z, out float padY);
            float wPad = 1f - Smooth(0f, 14f, padD);
            if (wPad > 0f) e = has ? Mathf.Lerp(e, padY, wPad) : padY;
            float d = Mathf.Min(dT, Mathf.Max(0f, padD));
            float qd = QuayDistance(x, z);
            float wQ = 1f - Smooth(0f, 14f, qd);
            if (wQ > 0f) e = has || wPad > 0f ? Mathf.Lerp(e, AmazonLayout.BaseY, wQ) : AmazonLayout.BaseY;
            d = Mathf.Min(d, qd);

            // 2. natural land, limited so the ground never rises/falls faster than SideSlope away from the flat features
            float land = Land(x, z, d);
            float ground = land;
            if (d < 1e8f)
            {
                float a = SideSlope * d, delta = land - e;
                ground = e + delta * a / Mathf.Sqrt(a * a + delta * delta + 1e-6f);
            }

            // 3. crossing ravines (perpendicular to the track; never cut the corridor away from their own crossing)
            for (int i = 0; i < AmazonLayout.Crossings.Length; i++)
            {
                AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[i];
                float rx = x - c.Center.x, rz = z - c.Center.y;
                float cd2 = rx * rx + rz * rz;
                if (cd2 > 110f * 110f) continue;
                float trench = RavineProfile(i, c, rx, rz);
                float near = 1f - Smooth(55f, 110f, Mathf.Sqrt(cd2));
                float allow = Mathf.Max(near, Smooth(40f, 70f, has ? nd : 1000f));
                if (trench < ground) ground = Mathf.Lerp(ground, SmoothMin(ground, trench, 1.2f), allow);
            }

            // 4. the big river: a meandering band (centre line RiverCenterAt(x), width varies); identical to the old straight band near the crossing
            float rc = RiverCenterAt(x);
            float sz = (z - rc) * RiverCos(x);      // signed distance across the river (slope-corrected so bends keep their width)
            float rh = RiverHalfAt(x, sz);
            float dz = Mathf.Abs(sz);
            // inside of a bend (f > 0): long shallow point bar; outside (f < 0): short steep cut bank
            float f = RiverBendSide(x, sz);
            float bankW = (8f + 5f * RiverTaper(x) * (0.5f + 0.5f * Mathf.Sin(x * 0.021f + 1.3f))) * (1f + 0.9f * f);
            float river;
            if (dz <= rh - bankW) river = RiverFloorY;
            else if (dz <= rh) river = Mathf.Lerp(RiverFloorY, AmazonLayout.BaseY, Smooth(rh - bankW, rh, dz));
            else { float b = dz - rh; river = AmazonLayout.BaseY + Mathf.Min(b, 40f) * (f < 0f ? 0.32f - 0.2f * f : 0.32f) + Mathf.Max(0f, b - 40f) * 0.5f; }
            if (dz <= rh && f > 0.15f)
            {
                float g = f * (0.55f + 0.9f * Noise(x * 0.045f, 3.1f, 53));   // bar width varies along the bend and tapers out at its ends
                river = Mathf.Max(river, Mathf.Lerp(RiverFloorY, AmazonLayout.WaterY + 0.3f, Smooth(rh - 0.85f * bankW * g - 2f, rh - 0.35f * bankW * g, dz)));
            }

            float kk = 4f * Smooth(60f, 160f, Mathf.Abs(x)) * Smooth(0f, 20f, d);
            float wR = Smooth(0f, 25f, d);       // pads / corridor / quay are never cut by the river
            float cut = kk > 0.01f ? SmoothMin(ground, river, kk) : Mathf.Min(ground, river);
            return Mathf.Lerp(ground, cut, dz <= rh ? 1f : wR);
        }

        // ---- the meandering river (pure functions of x) ----

        /// <summary>Largest distance (m) the river centre can stray from RiverCenterZ plus its half width; the water cube and keep-outs use the scanned <see cref="RiverExtent"/>.</summary>
        public const float RiverReach = 170f;

        /// <summary>0 near the crossing (|x| &lt; 45: the basin, quay and barge stay put) rising smoothly to 1 beyond ~125 m (width variation).</summary>
        public static float RiverTaper(float x) => Smooth(45f, 125f, Mathf.Abs(x));

        /// <summary>Z of the river centre line at x: RiverCenterZ at the crossing (|x| &lt; 45), then big meanders of three wavelengths. West of the crossing it may not bulge north (the road runs there).</summary>
        public static float RiverCenterAt(float x)
        {
            float u = Mathf.Max(0f, Mathf.Abs(x) - 45f);
            float ramp = Smooth(0f, 110f, u);
            float off, cap;
            if (x >= 0f) { off = 82f * Mathf.Sin(0.0072f * u) + 28f * Mathf.Sin(0.0185f * u + 0.8f) + 6f * Mathf.Sin(0.05f * u + 0.3f); cap = 70f; }
            else { off = -78f * Mathf.Sin(0.0066f * u) + 26f * Mathf.Sin(0.0172f * u + 1.1f) + 6f * Mathf.Sin(0.047f * u + 2.0f); cap = 16f; }
            off *= ramp;
            if (off > cap - 8f) off = cap - 8f * Mathf.Exp(-(off - cap + 8f) / 8f);   // soft ceiling
            return RiverCenterZ + off;
        }

        /// <summary>cos of the centre line's slope angle (corrects the z-distance into a true across-river distance).</summary>
        public static float RiverCos(float x)
        {
            float s = (RiverCenterAt(x + 1f) - RiverCenterAt(x - 1f)) * 0.5f;
            return 1f / Mathf.Sqrt(1f + s * s);
        }

        /// <summary>+1 on the inside of the bend at x for the side of sz (shallow point bar), -1 on the outside (cut bank), 0 on straights.</summary>
        public static float RiverBendSide(float x, float sz)
        {
            float k = (RiverCenterAt(x + 12f) + RiverCenterAt(x - 12f) - 2f * RiverCenterAt(x)) / 144f;   // d2z/dx2: the bend's centre is on the +z side when positive
            return Mathf.Clamp(k * 45f, -1f, 1f) * Mathf.Sign(sz) * Smooth(0f, 5f, Mathf.Abs(sz));
        }

        /// <summary>z range [min,max] of the whole river band (banks included) across the map; scanned once.</summary>
        public static void RiverExtent(out float zMin, out float zMax)
        {
            zMin = 1e9f; zMax = -1e9f;
            for (float x = AmazonLayout.MinX; x <= AmazonLayout.MaxX; x += 5f)
            {
                float c = RiverCenterAt(x);
                zMin = Mathf.Min(zMin, c - RiverHalfAt(x, -1f)); zMax = Mathf.Max(zMax, c + RiverHalfAt(x, 1f));
            }

            zMin -= 6f; zMax += 6f;
        }

        /// <summary>Half width (m) of the river at x on the given side (sz &gt; 0 = north); 20 at the crossing, 13-31 elsewhere, banks wobble independently.</summary>
        public static float RiverHalfAt(float x, float sz)
        {
            float t = RiverTaper(x);
            float n = 3f + 5f * Mathf.Sin(x * 0.0125f + 0.2f) + 2f * Mathf.Sin(x * 0.041f + 1.7f);
            float hS = RiverHalfBand + t * (n + 2.5f * Mathf.Sin(x * 0.09f + 0.5f));
            float hN = RiverHalfBand + t * (n * 0.8f - 2f * Mathf.Sin(x * 0.0275f + 3.3f) + 2.5f * Mathf.Sin(x * 0.077f + 2.2f));
            return Mathf.Lerp(hS, hN, Smooth(-6f, 6f, sz));
        }

        private static float RavineProfile(int i, AmazonLayout.CreekCrossing c, float rx, float rz)
        {
            Vector2 perp = _flow[i];
            float u = Mathf.Abs(rx * c.Dir.x + rz * c.Dir.y);       // across the ravine (along the track)
            float v = rx * perp.x + rz * perp.y;                    // along the creek, + = downstream
            float floor = c.DeckY - c.Depth;
            if (v >= 0f) floor -= 0.03f * Mathf.Max(0f, v - 30f) + 0.09f * Mathf.Max(0f, v - 90f);
            else floor += 0.12f * Mathf.Max(0f, -v - 30f);
            float fh = c.Width * 0.35f, lip = CrossingLipHalf(i);
            float t = u - fh;
            float slope = c.Depth / Mathf.Max(0.5f, lip - fh) * 1.08f;
            const float ease = 2.5f;
            float wall = t <= 0f ? 0f : t < ease ? slope * t * t / (2f * ease) : slope * (t - ease * 0.5f);
            return floor + wall;
        }

        // ---- natural land ----

        /// <summary>Un-limited natural terrain: envelope of the track elevation + hills, ridges, valleys, terraces; <paramref name="d"/> = distance to the nearest flat feature (masks wild features near the road).</summary>
        private static float Land(float x, float z, float d)
        {
            float cx = Mathf.Clamp(x, AmazonLayout.MinX, AmazonLayout.MaxX), cz = Mathf.Clamp(z, AmazonLayout.MinZ, AmazonLayout.MaxZ);
            float env = EnvAt(cx, cz);
            // The high ridge around controls 5-8 falls away to both sides of the route.
            float rd = Mathf.Sqrt((x - RidgeCentre.x) * (x - RidgeCentre.x) + (z - RidgeCentre.y) * (z - RidgeCentre.y));
            float dd = Mathf.Min(d, 300f);
            float r = -42f * Smooth(25f, 200f, dd) * (1f - Smooth(180f, 380f, rd));
            // Broad rolling hills + sharp-ish ridge lines.
            r += (Fbm(x * 0.0042f + 3f, z * 0.0042f - 9f, 4) - 0.5f) * 28f;
            float rn = Noise(x * 0.0075f + 50f, z * 0.0075f + 20f, 5);
            r += (1f - Smooth(0f, 1f, Mathf.Abs(2f * rn - 1f)) - 0.3f) * 14f;
            // Creek valleys: winding low channels away from the road.
            float vn = Mathf.Abs(2f * Noise(x * 0.0052f - 70f, z * 0.0052f + 40f, 9) - 1f);
            r -= (1f - Smooth(0f, 0.35f, vn)) * 12f * Smooth(30f, 80f, dd);
            r += (Fbm(x * 0.03f + 31f, z * 0.03f, 3) - 0.5f) * 2.5f;
            // Rock bands and plateaus, only well away from the road.
            float tm = Smooth(0.58f, 0.7f, Noise(x * 0.0035f + 200f, z * 0.0035f + 90f, 3)) * Smooth(70f, 120f, dd);
            if (tm > 0f)
            {
                const float step = 9f;
                float s = r / step, f = s - Mathf.Floor(s);
                r = Mathf.Lerp(r, (Mathf.Floor(s) + Smooth(0.46f, 0.54f, f)) * step, tm);
            }
            // Rim rising around the world edge so the horizon is hills, not void.
            float edge = Mathf.Min(Mathf.Min(x - AmazonLayout.MinX, AmazonLayout.MaxX - x), Mathf.Min(z - AmazonLayout.MinZ, AmazonLayout.MaxZ - z));
            float h = env + r + 45f * (1f - Smooth(0f, 220f, edge)) * Smooth(30f, 100f, dd);
            if (h < 1.5f) h = 1.5f - 0.1f * (1.5f - h);   // land never dips to water level by accident
            return h;
        }

        private static float EnvAt(float x, float z)
        {
            float fx = (x - AmazonLayout.MinX) / EnvCell, fz = (z - AmazonLayout.MinZ) / EnvCell;
            int ix = Mathf.Clamp((int)fx, 0, _ex - 2), iz = Mathf.Clamp((int)fz, 0, _ez - 2);
            float u = Mathf.Clamp01(fx - ix), v = Mathf.Clamp01(fz - iz);
            u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
            float a = _env[iz * _ex + ix], b = _env[iz * _ex + ix + 1], c = _env[(iz + 1) * _ex + ix], dd = _env[(iz + 1) * _ex + ix + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, dd, u), v);
        }

        // ---- distances ----

        /// <summary>Exact distance to the track polyline and the interpolated elevation of the nearest point; false when the track is far (> ~300 m).</summary>
        public static bool Near(float x, float z, out float dist, out float elev)
        {
            dist = 1e9f; elev = 0f;
            if (_flow == null) Prepare();
            int cx = (int)((x - AmazonLayout.MinX) / CellS), cz = (int)((z - AmazonLayout.MinZ) / CellS);
            if (cx < 0 || cz < 0 || cx >= _nx || cz >= _nz) return false;
            int cell = cz * _nx + cx;
            if (_nearDist[cell] > MaxInfluence) return false;
            Vector2[] t = AmazonLayout.Track; float[] te = AmazonLayout.TrackElev;
            int idx = _nearIdx[cell];
            int lo = Mathf.Max(0, idx - 8), hi = Mathf.Min(t.Length - 2, idx + 7);
            float best = float.MaxValue;
            for (int i = lo; i <= hi; i++)
            {
                float ax = t[i].x, az = t[i].y, vx = t[i + 1].x - ax, vz = t[i + 1].y - az;
                float len2 = vx * vx + vz * vz;
                float u = len2 > 1e-6f ? Mathf.Clamp01(((x - ax) * vx + (z - az) * vz) / len2) : 0f;
                float dx = x - (ax + vx * u), dz = z - (az + vz * u), d2 = dx * dx + dz * dz;
                if (d2 < best) { best = d2; elev = te[i] + (te[i + 1] - te[i]) * u; }
            }
            dist = Mathf.Sqrt(best);
            return true;
        }

        /// <summary>Distance from (x,z) to the track polyline centre line (300 when the track is further away than that).</summary>
        public static float TrackDistance(float x, float z) => Near(x, z, out float d, out _) ? d : 300f;

        /// <summary>Distance to the nearest pad edge (negative inside a pad).</summary>
        public static float PadDistance(float x, float z) => PadInfo(x, z, out _);

        private static float PadInfo(float x, float z, out float padY)
        {
            Vector3 b = AmazonLayout.BaseCamp;
            float best = Dist(x, z, b.x, b.z); padY = b.y;
            for (int i = 0; i < AmazonLayout.Checkpoints.Length; i++)
            {
                Vector3 p = AmazonLayout.Checkpoints[i];
                float d = Dist(x, z, p.x, p.z);
                if (d < best) { best = d; padY = p.y; }
            }
            Vector3 lp = RiverRide.PadCentre;
            float ld = Dist(x, z, lp.x, lp.z);
            if (ld - RiverRide.PadRadius < best - AmazonLayout.PadRadius) { padY = AmazonLayout.BaseY; return ld - RiverRide.PadRadius; }
            return best - AmazonLayout.PadRadius;
        }

        /// <summary>Distance to the flat harbour aprons (0 inside).</summary>
        public static float QuayDistance(float x, float z)
        {
            float qx = Mathf.Max(0f, Mathf.Abs(x) - QuayHalfX);
            float qz = Mathf.Max(0f, Mathf.Max(AmazonLayout.FarDockZ - 22f - z, z - (AmazonLayout.HarborDockZ + 4f)));
            return Mathf.Sqrt(qx * qx + qz * qz);
        }

        private static float Dist(float x, float z, float px, float pz)
        {
            float dx = x - px, dz = z - pz;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        private static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // ---- deterministic value noise (identical on every platform and in plain tests) ----

        private static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Noise(x, y, i * 17);
                norm += amp;
                x = x * 2.03f + 11.7f; y = y * 2.03f - 7.3f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        /// <summary>Public deterministic value noise 0..1 (thread-safe) for the terrain painter.</summary>
        public static float ValueNoise(float x, float y, int seed) => Noise(x, y, seed);

        private static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            float u = fx * fx * (3f - 2f * fx), v = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177 + 1013904223);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
