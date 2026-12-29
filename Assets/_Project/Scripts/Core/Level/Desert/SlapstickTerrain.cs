using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Forcing terrain of the five slapstick sites (lane FORCE, 2026-12-15). Every site is a BARRIER LINE across the route that runs far to both sides, so the team action is the only way across:
    ///  - Trench sites (Crank Gap, Big Jump): a ravine <see cref="TrenchDepth"/> m deep across the road, <see cref="Lh"/> m to each side with a closed end, then a rock ridge that keeps going another ~140 m;
    ///    a recovery lane on the near side's right shoulder climbs back to road level (a rig that falls in drives out, no soft-lock).
    ///  - Rampart sites (Salt Ledge, Flinger, Millstone): a sandstone wall across the road with a gate corridor (the road stays flat inside it); the wall runs <see cref="Lh"/> + 60 m, then tapers away.
    /// Pure: <see cref="Delta"/> is added to the base terrain by <see cref="DesertHeight"/>. Local coordinates: s along the route, l to the right of travel (as <see cref="CanyonSetPieces"/>).
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure site table built once from DesertLayout.")]
    public static class SlapstickTerrain
    {
        public enum SiteId { SaltLedge, CrankGap, Flinger, Millstone, BigJump, SeeSaw, SwingLog, AvenueWheel, SaltGust, Causeway }
        public const int Count = 10;

        public const float Lh = 100f;                // barrier half-length before the end taper (m, either side of the road)
        public const float TrenchDepth = 4.4f;
        public const float RidgeHeight = 10f;
        public const float CorridorHalf = 7.5f;      // free road width through a rampart
        public const float LaneLength = 36f, LaneCentre = 11.5f, LaneHalf = 3.3f;
        public const float FollowLaneCentre = 14f;   // FollowRoad lane centre, metres right of the real road
        public const float BayLength = 16f, BayCentre = 15.3f, BayHalf = 6.7f;   // flat turning bay beside the road corridor (road corridor is flat to 8 m)
        public const float LedgeHeight = 3.0f;       // salt ledge (tarp reach)

        public struct Site
        {
            public SiteId Id; public bool Trench;
            public float Arc, G0, G1;                 // trench: gap s-range; rampart: unused (wall centred on s = 0)
            public float TopHalf, Run, Height;        // rampart wall: flat-top half thickness, side run, height
            public bool Flat;                         // D-avenue-1: a road device with NO terrain footprint (Delta ignores it; barrier/detour tests skip it)
            public bool FollowRoad;                   // D-bigjump-1: the route swings right behind the site (l = 24 m at s = -57): the recovery lane runs parallel to the REAL road, not the site frame's straight line
            public float[] RoadS, RoadL;              // FollowRoad only: route lateral offset l (m) sampled at increasing s behind the lip
            public float Depth, Blend, Edge;          // trench overrides (0 = default): pit depth, lip blend width, bay/lane side-wall blend (SLAPFIX: gentler walls = no triangular heightmap facets)
            public CanyonSetPieces.Frame F;
        }

        public static readonly Site[] Sites;

        static SlapstickTerrain()
        {
            float A(int c, float off) { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k); return DesertLayout.TrackArc[Mathf.Max(k, 0)] + off; }
            // ROADFIT 2026-12-15: SaltLedge/CrankGap moved to Control 1 + 75 / 165 (the NE straight after the pyramid): their 100 m side walls cut across the new hairpin legs at Control 3+. Original note: arcs chosen on the straightest, flattest stretches (tools/scout, see Docs/design/LEVEL_DESERT.md): Control 3 + 44 / 3 + 130 / 4 + 155 / 7 - 105 / 12 - 30
            var s = new Site[Count];   // SLAPFIX 2026-12-16: SeeSaw moved from Control 8 + 26 (on the wadi ford: approach road and ravine under water) to Control 8 + 71, the first flat dry road past the ford and before the pond crossing (every other flat dry stretch is taken by the arch at Control 7 - 45, the dry-riverbed kicker, the Millstone gate or the Railway Halt); the stream is dammed out of the ravine (DesertWadi.Dammed). [5],[6] = lane SLAP3 (see-saw plank bridge over a 15 m ravine, swinging log gate), scouted 2026-12-16 on the 5 m/90 m flat stretches after Control 8 / 9
            s[0] = new Site { Id = SiteId.SaltLedge, Arc = A(1, 75f), TopHalf = 8f, Run = 5f, Height = 6f };
            s[1] = new Site { Id = SiteId.CrankGap, Trench = true, Arc = A(1, 165f), G0 = 0f, G1 = 9.5f };
            s[2] = new Site { Id = SiteId.Flinger, Arc = A(6, 70f), TopHalf = 7f, Run = 2.6f, Height = 4.2f };
            s[3] = new Site { Id = SiteId.Millstone, Arc = A(7, -105f), TopHalf = 9f, Run = 6f, Height = 7f };
            s[4] = new Site { Id = SiteId.BigJump, Trench = true, Arc = A(12, -30f), G0 = BigJumpGeometry.PitNearS, G1 = BigJumpGeometry.FarDeckNearS, Blend = 2.4f, FollowRoad = true };
            s[5] = new Site { Id = SiteId.SeeSaw, Trench = true, Arc = A(8, 71f), G0 = 0f, G1 = 15f, Depth = 3.8f, Blend = 4.6f, Edge = 3.2f };
            s[6] = new Site { Id = SiteId.SwingLog, Arc = A(9, -8f), TopHalf = 6f, Run = 6f, Height = 5f };
            s[7] = new Site { Id = SiteId.AvenueWheel, Flat = true, Arc = DesertLayout.TempleLedgeArc - 129f };   // D-avenue-1: the sunken-city avenue between the collapsed gate (ledge - 150) and the temple-steps ledge: straight to 2.4 m over the 84 m run (AvenueWheelTests)
            s[8] = new Site { Id = SiteId.SaltGust, Flat = true, Arc = A(27, 40f) };   // D-beat2: the salt-pan run between the two storm dust drifts (Control 26 + 170 .. 28 + 60; Control 27 + 40 = the straight after the bend), the pan basin to the RIGHT so the wind blows away from it
            s[9] = new Site { Id = SiteId.Causeway, Flat = true, Arc = DesertLayout.TempleLedgeArc + 420f };   // D-beat3: the crater-rim climb (+420..+514 m past the temple-steps ledge, grade 6-9 %, a gentle 20 deg right-hand sweep), 490 m from the temple steps and 430 m from the gusts
            for (int i = 0; i < Count; i++) { s[i].F = CanyonSetPieces.At(s[i].Arc); if (s[i].FollowRoad) SampleRoad(ref s[i]); }
            Sites = s;
        }

        /// <summary>Route lateral offset behind the lip, at ~4 m spacing in s from the far end (-100) to the lip (0). Never negative (the left side is the vista canyon).</summary>
        private static void SampleRoad(ref Site st)
        {
            var ss = new System.Collections.Generic.List<float>(); var ll = new System.Collections.Generic.List<float>();
            float[] ta = DesertLayout.TrackArc; int hi = 1;
            for (float d = -140f; d <= 0f; d += 4f)
            {
                float arc = st.Arc + d; hi = 1;
                while (hi < ta.Length - 1 && ta[hi] < arc) hi++;
                Vector2 p = Vector2.Lerp(DesertLayout.Track[hi - 1], DesertLayout.Track[hi], Mathf.Clamp01((arc - ta[hi - 1]) / Mathf.Max(ta[hi] - ta[hi - 1], 1e-4f))) - st.F.P;
                float s = Vector2.Dot(p, st.F.D), l = Vector2.Dot(p, st.F.R);
                if (ss.Count > 0 && s <= ss[ss.Count - 1]) continue;
                ss.Add(s); ll.Add(Mathf.Max(0f, l));
            }

            st.RoadS = ss.ToArray(); st.RoadL = ll.ToArray();
        }

        /// <summary>Lateral position of the real road at site coordinate s (FollowRoad sites; 0 elsewhere or past the sampled range).</summary>
        public static float RoadLateral(in Site st, float s)
        {
            float[] xs = st.RoadS;
            if (xs == null || xs.Length < 2 || s >= xs[xs.Length - 1]) return xs == null || xs.Length == 0 ? 0f : s >= xs[xs.Length - 1] ? st.RoadL[xs.Length - 1] : 0f;
            if (s <= xs[0]) return st.RoadL[0];
            int i = 1; while (xs[i] < s) i++;
            return Mathf.Lerp(st.RoadL[i - 1], st.RoadL[i], (s - xs[i - 1]) / (xs[i] - xs[i - 1]));
        }

        /// <summary>Why a ravine is exempt from the "drivable way round" rule (null = not exempt). Pinned by SlapstickTerrainTests.</summary>
        public static string SoloExemption(SiteId id) => id == SiteId.BigJump
            ? "no way round (vista canyon left, Region B walls right); the jump is the solo path (lip ~11.8 m/s, 9 m/s needed) with a 45 s wait-at-lip ViaductPlank fallback (D-bigjump-1)" : null;

        public static Site Get(SiteId id) => Sites[(int)id];

        public static Vector2 World(in Site st, float s, float l) => st.F.P + st.F.D * s + st.F.R * l;

        /// <summary>Smooth deterministic wobble in -1..1 along l (sum of three incommensurate sines).</summary>
        private static float Wob(float l, float phase) => (Mathf.Sin(l * 0.11f + phase) * 0.5f + Mathf.Sin(l * 0.27f + phase * 1.7f + 2.1f) * 0.3f + Mathf.Sin(l * 0.61f + phase * 0.6f + 4.2f) * 0.2f);

        private static float Sm(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

        /// <summary>1 inside |l| &lt; lh with an <paramref name="edge"/> m shoulder.</summary>
        private static float Within(float al, float lh, float edge) => 1f - Sm((al - lh) / edge);

        /// <summary>0..1 ridge/rampart lateral weight: 1 for |l| &lt; Lh + 60, tapering to 0 over the next 110 m.</summary>
        private static float Outer(float al) => 1f - Sm((al - (Lh + 60f)) / 110f);

        /// <summary>Metres to ADD to the terrain at (x, z) (negative = ravine). Zero away from the sites.</summary>
        public static float Delta(float x, float z)
        {
            float sum = 0f;
            for (int i = 0; i < Count; i++)
            {
                Site st = Sites[i];
                if (st.Flat) continue;
                float dx = x - st.F.P.x, dz = z - st.F.P.y;
                if (dx > 330f || dx < -330f || dz > 330f || dz < -330f) continue;
                float s = dx * st.F.D.x + dz * st.F.D.y, l = dx * st.F.R.x + dz * st.F.R.y, al = Mathf.Abs(l);
                if (al > Lh + 175f || s < -80f || s > 80f) continue;
                sum += st.Trench ? TrenchDelta(st, s, l, al) : RampartDelta(st, s, l, al);
            }

            return sum;
        }

        private static float TrenchDelta(in Site st, float s, float l, float al)
        {
            float d = 0f;
            // the lip blend is 3.2 m (1.3 terrain cells) wide and shifted 0.8 m outward so the pit floor keeps its width: a 1.6 m blend on a diagonal rim aliased into a sawtooth stair on the 2.4 m heightmap (director defect 2026-12-15)
            float blend = st.Blend > 0f ? st.Blend : 3.2f, depth = st.Depth > 0f ? st.Depth : TrenchDepth, edge = st.Edge > 0f ? st.Edge : 1.6f;
            float along = Sm((s - (st.G0 - 2.4f)) / blend) * Sm(((st.G1 + 2.4f) - s) / blend);
            float cut = depth * along * Within(al, Lh, 2.4f);
            // the recovery bay + lane: behind the near lip, right of the road corridor, a flat turning bay (a 10 m rig must be able to turn round on the pit floor), then a lane whose floor climbs back to road level
            float back = st.G0 - s;   // metres behind the near lip
            if (back > -2f && back < BayLength + LaneLength + 3f)
            {
                float ramp = back <= BayLength ? 1f : Mathf.Clamp01(1f - (back - BayLength) / LaneLength);
                float k = Sm((back - BayLength) / 10f);
                // a FollowRoad lane runs parallel to the real road (14 m off its centre line: outside the 8 m flat corridor + shoulder) so it never digs the road up
                float centre = Mathf.Lerp(BayCentre, st.FollowRoad ? FollowLaneCentre : LaneCentre, k) + (st.FollowRoad ? k * RoadLateral(st, s) : 0f), lhalf = Mathf.Lerp(BayHalf, LaneHalf, k);
                float lat = 1f - Sm((Mathf.Abs(l - centre) - lhalf) / edge);
                cut = Mathf.Max(cut, depth * ramp * lat * (1f - Sm((s - (st.G0 + 2.4f)) / 2f)));
            }

            d -= cut;
            // the ridge that continues the barrier past the trench's closed ends
            float mid = 0.5f * (st.G0 + st.G1), half = 0.5f * (st.G1 - st.G0) + 6f;
            float ridge = 1f - Sm((Mathf.Abs(s - mid) - half) / 9f);
            d += RidgeHeight * ridge * Sm((al - Lh) / 3f) * Outer(al);
            return d;
        }

        private static float RampartDelta(in Site st, float s, float l, float al)
        {
            // DRESSING 2026-12-19: the swing-log berm was a razor-straight flat-topped slab (constant height, straight parallel edges). Wobble the crest outline (+-1.4 m) and height (+-10 %, never below 4.5 m) along the wall so it reads as a weathered dune ridge; the gate corridor and the free road width are untouched.
            float outer = Sm((al - 20f) / 14f);   // bisect: the wobble fades in only beyond 20 m from the road line, so the gate corridor, pylons, plate and approach keep the original straight profile
            float wob = st.Id == SiteId.SwingLog ? Wob(l, 0f) * outer : 0f, wobH = st.Id == SiteId.SwingLog ? Wob(l, 7.7f) * outer : 0f;
            float wall = 1f - Sm((Mathf.Abs(s) - st.TopHalf - 1.4f * wob) / st.Run);
            if (wall <= 0f && st.Id != SiteId.SaltLedge) return 0f;
            float h = 0f;
            if (wall > 0f)
            {
                float corridor = Sm((al - CorridorHalf) / 2.4f);
                h = st.Height * (1f + 0.1f * wobH) * wall * corridor * Outer(al);
                if (st.Id == SiteId.SwingLog && outer > 0f) h = BankWeather(h, st.Height, wall, l, outer);
                if (st.Id == SiteId.Millstone && l > 0f) h = Mathf.Min(h, ChuteNotch(s, l));
            }

            if (st.Id == SiteId.SaltLedge) h = Mathf.Max(h, LedgeDelta(s, l));
            return h;
        }

        /// <summary>DRESSING 2026-12-19: natural bank on the swing-log berm, OUTER part only (<paramref name="outer"/> is 0 within 20 m of the road line so the corridor, pylons and plate keep the original profile): rain gullies cut into the face, then soft sandstone benches (strata steps) so the flat slab reads as a weathered bank.</summary>
        private static float BankWeather(float h, float top, float wall, float l, float outer)
        {
            float face = 4f * wall * (1f - wall);   // 0 at crest and foot, 1 mid-face
            float g = Mathf.Sin(l * 0.83f + 1.3f + 2.2f * Mathf.Sin(l * 0.21f)) * 0.5f + Mathf.Sin(l * 1.9f + 0.4f) * 0.18f;
            float gully = Sm((g - 0.25f) / 0.35f);   // narrow channels, wide bare ribs between
            h *= 1f - 0.4f * gully * face * outer;
            // the bank sags into the dunes with distance and its crest rises and falls (a long outcrop, not a constant-height slab): beyond 20 m only, the same fade-in as the rest
            h *= 1f - outer * (0.25f * Sm((Mathf.Abs(l) - 40f) / 90f) - 0.14f * Wob(l, 3.3f));
            const float step = 1.3f;
            float t = h / step, fl = Mathf.Floor(t), fr = t - fl;
            float stepped = (fl + Sm((fr - 0.35f) / 0.5f)) * step;   // flat bench then a short riser
            return Mathf.Lerp(h, Mathf.Min(stepped, top * 1.05f), 0.55f * outer);
        }

        // ---- the salt ledge: a free-standing sandstone block left of the road, in front of the gate wall; only a tarp bounce (or a long walk round) gets on it
        public const float LedgeS0 = -44f, LedgeS1 = -24f, LedgeL0 = -36f, LedgeL1 = -17f;   // SALTGATE 2026-12-18: moved 4 m off the road: the tarp (5 m wide, 3.4 m in front of the ledge face) sat with its inner edge 2 m inside the free road width and a human line trapped the rig on it
        private static float LedgeDelta(float s, float l) => LedgeHeight * Sm((s - LedgeS0) / 2.4f) * Sm((LedgeS1 - s) / 2.4f) * Sm((l - LedgeL0) / 2.4f) * Sm((LedgeL1 - l) / 2.4f);

        // ---- the millstone chute notch: the right wall is lowered along the chute's 11 degree slope so the stone's run sits in it
        public const float ChuteSlopeDeg = 11f, ChuteLow = 7f, ChuteHalf = 2.4f;
        /// <summary>Wall height allowed at (s, l) inside the chute notch (above ground): the chute floor line minus a little (a plinth block fills the rest); the full wall elsewhere.</summary>
        private static float ChuteNotch(float s, float l)
        {
            float floor = Mathf.Max(0f, (l - ChuteLow) * Mathf.Tan(ChuteSlopeDeg * Mathf.Deg2Rad) - 0.2f);
            float inNotch = 1f - Sm((Mathf.Abs(s) - ChuteHalf) / 1.2f);
            return Mathf.Lerp(1000f, floor, inNotch);
        }

        /// <summary>True within the barrier footprint of any site (steep on purpose: ravines, gate walls, ridge ends): named exception for the global slope tests.</summary>
        public static bool NearSite(float x, float z)
        {
            for (int i = 0; i < Count; i++)
            {
                Site st = Sites[i];
                float dx = x - st.F.P.x, dz = z - st.F.P.y;
                float s = dx * st.F.D.x + dz * st.F.D.y, l = dx * st.F.R.x + dz * st.F.R.y;
                if (Mathf.Abs(s) < 60f && Mathf.Abs(l) < Lh + 180f) return true;
            }

            return false;
        }

        /// <summary>1 on a ravine floor (soft sand: a rig that fell in digs in a little but can always drive out), else 0.</summary>
        public static float PitSoftness(float x, float z)
        {
            for (int i = 0; i < Count; i++)
            {
                if (!Sites[i].Trench) continue;
                Site st = Sites[i];
                float dx = x - st.F.P.x, dz = z - st.F.P.y;
                float s = dx * st.F.D.x + dz * st.F.D.y, l = dx * st.F.R.x + dz * st.F.R.y;
                if (s > st.G0 && s < st.G1 && Mathf.Abs(l) < Lh) return 1f;
                if (s > st.G0 - BayLength && s <= st.G0 && l > BayCentre - BayHalf && l < BayCentre + BayHalf) return 1f;   // the turning bay is soft sand too
            }

            return 0f;
        }
    }
}
