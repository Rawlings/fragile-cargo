using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// The wadi oasis stream (lane WADI, 2026-12-15): a meandering blue stream that weaves back and forth across the road between Control 8 and 10, so the road crosses it three
    /// times: a muddy FORD (shallow, the road dips into it), a POND (the stream widens, two stepping islets, planks bridge the gaps) and a narrow broken-bridge GAP (jump it or plank it).
    /// Everywhere else the channel is deep with steep banks, so the stream is a real barrier except at those three designed crossings. A flat green valley (route elevation) surrounds
    /// the stream and eases into the barren dunes. Pure, deterministic, allocation-free height/info functions; no engine objects. Reads <see cref="DesertLayout"/> lazily (the layout's
    /// static constructor only calls <see cref="FordDip"/>, which touches no layout data).
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure stream geometry built once from the route table; read-only afterwards.")]
    public static class DesertWadi
    {
        public const float Amp = 40f, Wavelength = 250f;          // stream lateral offset from the road line, sine in route arc: crosses the road every 125 m
        public const float StartAfterControl8 = 10f;              // arc of the first crossing (the ford) after Control[8]
        public const float Deep = 1.8f, FordDepth = 1.0f, HalfBed = 2.6f, BankRun = 3.3f;
        public const float Sharp = 2.6f;                          // >0 squares the meander off: the stream crosses the road nearly at right angles and runs beside it between crossings
        public const float WaterBelow = 0.5f;                     // water surface below the valley floor
        public const float ValleyFlat = 20f, ValleyBlend = 45f, ValleyReach = ValleyFlat + ValleyBlend;
        public const float FordDip = 1.0f, FordHalf = 11f, FordBlend = 9f;   // the road dips this deep through the ford (metres), flat over +-FordHalf, easing out over FordBlend
        public const float PondA = 15f, PondB = 6.6f, PondDepth = 4.2f, PondRun = 1.1f;      // pond ellipse semi-axes (m, along / across the stream) and depth below the valley floor
        public const float GapHalfBed = 1.8f, GapRun = 0.9f, GapDepth = 4.2f;   // the narrow broken-bridge pinch
        public const float FallDrop = 2.0f, FallLength = 13f;      // the waterfall: valley floor upstream of it is this much higher
        public const float UpstreamSpan = 150f, DownstreamSpan = 140f;
        public const float IsletTop = 2.4f;                       // pond islets: flat top radius (m)

        private static bool _ready;
        private static Vector2[] _p;       // stream centreline samples
        private static float[] _arc, _v, _len;
        private static float _s0;
        private static Vector4 _bounds;    // minX, minZ, maxX, maxZ (reach included)

        /// <summary>Route arcs of the three crossings: ford, pond, gap.</summary>
        public static float FordArc => S0;
        public static float PondArc => S0 + Wavelength * 0.5f;
        public static float GapArc => S0 + Wavelength;
        public static float FallArc => S0 - 62f;                  // waterfall upstream of the ford
        public static float S0 { get { Init(); return _s0; } }
        public static int Count { get { Init(); return _p.Length; } }

        /// <summary>The road dips into the ford: depth (m) at route arc <paramref name="arc"/> for a ford centred at <paramref name="fordArc"/>. Pure, no layout access (used by the layout's constructor).</summary>
        public static float FordDipAt(float arc, float fordArc)
        {
            float a = Mathf.Abs(arc - fordArc);
            return FordDip * (1f - Mathf.SmoothStep(0f, 1f, (a - FordHalf) / FordBlend));
        }

        private static float SharpSine(float phase) => (float)(System.Math.Tanh(Sharp * Mathf.Sin(phase)) / System.Math.Tanh(Sharp));

        private static void Init()
        {
            if (_ready) return;
            _ready = true;
            _s0 = DesertLayout.WadiArc;
            float from = _s0 - UpstreamSpan, to = _s0 + Wavelength + DownstreamSpan;
            int ia = 0, ib = DesertLayout.Track.Length - 1;
            while (ia < ib && DesertLayout.TrackArc[ia] < from) ia++;
            while (ib > ia && DesertLayout.TrackArc[ib] > to) ib--;
            int n = ib - ia + 1;
            _p = new Vector2[n]; _arc = new float[n]; _v = new float[n]; _len = new float[n];
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int k = 0; k < n; k++)
            {
                int i = ia + k;
                float a = DesertLayout.TrackArc[i];
                Vector2 t = (DesertLayout.Track[Mathf.Min(i + 3, DesertLayout.Track.Length - 1)] - DesertLayout.Track[Mathf.Max(i - 3, 0)]).normalized;
                Vector2 r = new Vector2(t.y, -t.x);
                // the stream eases in from the road line at both ends so it is born at a spring and ends in the sand
                float amp = Amp * Mathf.SmoothStep(0f, 1f, (a - from) / 70f) * Mathf.SmoothStep(0f, 1f, (to - a) / 70f);
                _p[k] = DesertLayout.Track[i] + r * (amp * SharpSine(2f * Mathf.PI * (a - _s0) / Wavelength));
                _arc[k] = a;
                float v = DesertLayout.TerrainElev[i] + FordDipAt(a, _s0);
                _v[k] = v;
                if (k > 0) _len[k] = _len[k - 1] + Vector2.Distance(_p[k - 1], _p[k]);
                minX = Mathf.Min(minX, _p[k].x); maxX = Mathf.Max(maxX, _p[k].x); minZ = Mathf.Min(minZ, _p[k].y); maxZ = Mathf.Max(maxZ, _p[k].y);
            }

            // light smoothing of the valley floor along the stream (the Catmull spline is smooth already; the dip undo above is exact)
            _bounds = new Vector4(minX - ValleyReach, minZ - ValleyReach, maxX + ValleyReach, maxZ + ValleyReach);
        }

        /// <summary>Stream sample positions (centreline) for placement code, with their route arcs.</summary>
        public static Vector2 PointAt(int k) { Init(); return _p[k]; }
        public static float ArcAt(int k) { Init(); return _arc[k]; }
        public static float ValleyAt(int k) { Init(); return _v[k]; }

        /// <summary>Waterfall step added to the valley floor at route arc a (upstream of <see cref="FallArc"/> the floor is higher).</summary>
        public static float Fall(float arc) => FallDrop * (1f - Mathf.SmoothStep(0f, 1f, (arc - (FallArc - FallLength * 0.5f)) / FallLength));

        /// <summary>Nearest point on the stream centreline: distance d, interpolated route arc a, valley-floor elevation v (before the waterfall step), local flow tangent t (downstream).</summary>
        public static bool Nearest(float x, float z, out float d, out float arc, out float v, out Vector2 tangent)
        {
            Init();
            d = float.MaxValue; arc = 0f; v = 0f; tangent = Vector2.right;
            if (x < _bounds.x || x > _bounds.z || z < _bounds.y || z > _bounds.w) return false;
            var q = new Vector2(x, z);
            float best = float.MaxValue; int bk = 0; float bt = 0f;
            for (int k = 0; k < _p.Length - 1; k++)
            {
                Vector2 a = _p[k], ab = _p[k + 1] - a;
                float l2 = ab.sqrMagnitude, t = l2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2) : 0f;
                float d2 = (q - (a + ab * t)).sqrMagnitude;
                if (d2 < best) { best = d2; bk = k; bt = t; }
            }

            d = Mathf.Sqrt(best);
            arc = Mathf.Lerp(_arc[bk], _arc[bk + 1], bt);
            v = Mathf.Lerp(_v[bk], _v[bk + 1], bt);
            tangent = (_p[bk + 1] - _p[bk]).normalized;
            return d < ValleyReach;
        }

        /// <summary>Valley-floor weight 0..1 from stream distance: 1 inside <see cref="ValleyFlat"/>, easing to 0 over <see cref="ValleyBlend"/>.</summary>
        public static float ValleyWeight(float d) => 1f - Mathf.SmoothStep(0f, 1f, (d - ValleyFlat) / ValleyBlend);

        private static float Ease(float s) { s = Mathf.Clamp01(s); return 0.5f * s + 0.5f * Mathf.SmoothStep(0f, 1f, s); }

        /// <summary>Metres the channel, pond and gap cut below the valley floor at (x, z) (0 outside the water body).</summary>
        public static float Cut(float x, float z)
        {
            if (!Nearest(x, z, out float d, out float arc, out float v, out Vector2 tan)) return 0f;
            return CutAt(x, z, d, arc, tan);
        }

        public static float CutAt(float x, float z, float d, float arc, Vector2 tan)
        {
            float fordW = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(arc - FordArc) - 9f) / 9f);
            float depth = Mathf.Lerp(Deep, FordDepth, fordW);
            // the spring end and the far end taper into the sand
            depth *= Mathf.SmoothStep(0f, 1f, (arc - (S0 - UpstreamSpan)) / 40f) * Mathf.SmoothStep(0f, 1f, (S0 + Wavelength + DownstreamSpan - arc) / 60f);
            float pinch = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(arc - GapArc) - 4f) / 9f);   // the gap: the channel pinches narrow and drops deep
            depth = Mathf.Lerp(depth, GapDepth, pinch);
            float halfBed = Mathf.Lerp(HalfBed, GapHalfBed, pinch), run = Mathf.Lerp(BankRun, GapRun, pinch);
            float cut = depth * (1f - Ease((d - halfBed) / run));
            // the pond: an elliptical pit centred on the stream at its crossing
            cut = Mathf.Max(cut, PitCut(x, z, PondArc, PondA, PondB, PondDepth));
            return cut;
        }

        private static Vector2 PondCentre(float arc, out Vector2 tan)
        {
            // the stream point at this arc (the crossing: on the road line)
            int k = 0;
            while (k < _arc.Length - 2 && _arc[k + 1] < arc) k++;
            float t = Mathf.InverseLerp(_arc[k], _arc[k + 1], arc);
            tan = (_p[k + 1] - _p[k]).normalized;
            return Vector2.Lerp(_p[k], _p[k + 1], t);
        }

        /// <summary>Centre of a crossing on the stream and its local flow direction.</summary>
        public static Vector2 CrossingCentre(float arc, out Vector2 flow) { Init(); return PondCentre(arc, out flow); }

        private static float PitCut(float x, float z, float arc, float a, float b, float depth)
        {
            Vector2 c = PondCentre(arc, out Vector2 t);
            Vector2 q = new Vector2(x, z) - c;
            float u = Vector2.Dot(q, t) / a, w = (q.x * -t.y + q.y * t.x) / b;
            float e = Mathf.Sqrt(u * u + w * w);
            if (e > 1.9f) return 0f;
            return depth * (1f - Ease((e - 1f) / (PondRun / b)));
        }

        /// <summary>
        /// Terrain height with the wadi applied on top of <paramref name="res"/> (the dune/road field). <paramref name="roadDist"/> is the distance to the road centre: inside the road corridor the
        /// valley floor never replaces the road (the corridor contract), but the stream channel always cuts through it (the ford, the pond and the gap ARE the road crossing the water).
        /// </summary>
        public static float Apply(float x, float z, float res, float roadDist, float corridorHalf)
        {
            if (!Nearest(x, z, out float d, out float arc, out float v, out Vector2 tan)) return res;
            float floor = v + Fall(arc);
            float wv = ValleyWeight(d) * Mathf.SmoothStep(0f, 1f, (roadDist - corridorHalf) / 20f);
            res = Mathf.Lerp(res, floor, wv);
            float cut = CutAt(x, z, d, arc, tan);
            if (cut <= 0f) return res;
            float bed = floor - cut;
            // islets in the pond: a flat dry top at the valley floor with sloping sides
            float lift = Mathf.Max(IsletLift(x, z, floor), PillarLift(x, z, floor));
            res = Mathf.Min(res, bed);
            if (lift > res) res = lift;
            return res;
        }

        /// <summary>Height of the pond's stepping islets at (x, z) (negative infinity-ish when none).</summary>
        public static float IsletLift(float x, float z, float floor)
        {
            Vector2 c = PondCentre(PondArc, out Vector2 t);
            Vector2 rd = RoadDirAt(PondArc);
            float best = float.MinValue;
            Vector2 q = new Vector2(x, z) - c;
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 ic = rd * (i * IsletOffset);
                Vector2 e = q - ic;
                float along = Vector2.Dot(e, rd), lat = e.x * rd.y - e.y * rd.x;
                float r = Mathf.Sqrt(along * along + lat * lat * IsletLatSqueeze * IsletLatSqueeze);   // elongated ACROSS the road: a sloppy line stays on dry sand
                if (r > IsletTop + 2.4f) continue;
                float h = Mathf.Lerp(floor, floor - PondDepth, Mathf.SmoothStep(0f, 1f, (r - IsletTop) / 2.4f));
                if (h > best) best = h;
            }

            return best;
        }

        public const float IsletOffset = 4.8f;
        public const float IsletLatSqueeze = 0.5f;   // islets are 1/0.5 = 2x wider across the road than along it (flat top +-4.8 m across, was +-2.4: a +-1.5 m line with a 3 m trailer rolled off the round islet)
        public const float PillarLat = 3.0f, PillarTop = 0.05f, PillarRun = 0.05f;   // the gap's stone pillar on the plank lane (right of the road centre)

        /// <summary>Height of the broken bridge's mid pillar at (x, z): the plank lane crosses the gap in two short spans over it.</summary>
        public static float PillarLift(float x, float z, float floor)
        {
            Vector2 c = PondCentre(GapArc, out _);
            Vector2 rd = RoadDirAt(GapArc);
            Vector2 pc = c + new Vector2(rd.y, -rd.x) * PillarLat;
            float r = (new Vector2(x, z) - pc).magnitude;
            if (r > PillarTop + PillarRun) return float.MinValue;
            return Mathf.Lerp(floor, floor - GapDepth, Mathf.SmoothStep(0f, 1f, (r - PillarTop) / PillarRun));
        }                    // islets sit this far either side of the pond centre along the road

        /// <summary>Unit direction of the road at route arc a.</summary>
        public static Vector2 RoadDirAt(float arc)
        {
            int i = 0;
            while (i < DesertLayout.TrackArc.Length - 2 && DesertLayout.TrackArc[i] < arc) i++;
            int a = Mathf.Max(i - 3, 0), b = Mathf.Min(i + 3, DesertLayout.Track.Length - 1);
            return (DesertLayout.Track[b] - DesertLayout.Track[a]).normalized;
        }

        /// <summary>SLAPFIX: true inside a slapstick ravine (and its lip): the stream is dammed out of it, so the ravine bed stays dry and no water surface is built over it.</summary>
        public static bool Dammed(float x, float z) => SlapstickTerrain.Delta(x, z) < -0.25f;

        /// <summary>True where the built stream water covers the ground (within <see cref="WaterReach"/> of the stream, below the water surface, not dammed): what DesertWadiBuild.BuildWater renders.</summary>
        public static bool Wet(float x, float z)
        {
            if (Dammed(x, z) || !Nearest(x, z, out float d, out float arc, out float v, out _) || d > WaterReach) return false;
            return DesertHeight.Height(x, z) < v + Fall(arc) - WaterBelow;
        }

        public const float WaterReach = 22f;   // water surface is built within this distance of the stream centreline

        /// <summary>Water surface elevation at the stream point nearest (x, z): the valley floor (with waterfall step) minus <see cref="WaterBelow"/>.</summary>
        public static bool WaterLevel(float x, float z, out float y)
        {
            y = 0f;
            if (Dammed(x, z)) return false;
            if (!Nearest(x, z, out float d, out float arc, out float v, out _)) return false;
            y = v + Fall(arc) - WaterBelow;
            return true;
        }

        /// <summary>True on or within <paramref name="margin"/> metres of a crossing's pit (the steep banks there are deliberate: named exception to the ground-slope cap).</summary>
        public static bool NearPit(float x, float z, float margin)
        {
            Init();
            var q = new Vector2(x, z);
            foreach (float arc in new[] { PondArc, GapArc })
            {
                Vector2 c = PondCentre(arc, out _);
                if ((q - c).magnitude < (arc == PondArc ? PondA : 30f) + margin) return true;
            }
            return false;
        }
    }
}
