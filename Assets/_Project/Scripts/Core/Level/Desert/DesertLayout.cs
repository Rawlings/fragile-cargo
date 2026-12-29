using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Single source of truth for the Desert level's coordinates (see Docs/design/LEVEL_DESERT.md). Pure data, no engine objects.
    /// SCAFFOLD (2026-12-13): every number is a DRAFT placeholder so the contract has a shape; nothing in the game reads it yet.
    /// Metres, +y up. The route runs west to east, then south and back west to the oasis.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Immutable draft route table built from constants.")]
    public static class DesertLayout
    {
        public const float MinX = -1700f, MaxX = 1150f, MinZ = -1900f, MaxZ = 1150f; // EXTEND 2026-12-15: widened west/south for the Sunken City and Salt Pan beats (terrain res 1025 -> ~2.8 m cells); the route fits in x -1420..760, z -1500..720

        /// <summary>The stretches of the route, in order. Used to key zone looks and to name set pieces.</summary>
        public enum Beat { SaltFlat, DuneSea, Wadi, RailRuins, Canyon, SunkenCity, SaltPan, Oasis }

        /// <summary>Design control points (x, elevation y, z): Base Camp first, the oasis delivery last.</summary>
        public static readonly Vector3[] Control =
        {
            new Vector3(-900f, PyramidLayout.SummitY, 700f),   // 0  Summit of the start pyramid (spawn); the track spirals down it, see PyramidLayout
            new Vector3(-690f, 5f, 590f),   // ROADFLOW 1: swings north, S-bend starts
            new Vector3(-470f, 30f, 800f),   // ROADFLOW 2: first crest, blind corner round the cinder cone
            new Vector3(-340f, 10f, 640f),   // 3  salt flat ends, road drops back south
            new Vector3(-120f, 34f, 560f),   // ROADFLOW 4: foot of the dune face, hairpin pair starts
            new Vector3(-300f, 64f, 470f),   // 5  dune sea: HAIRPIN apex high on the dune face, the road doubles back east
            new Vector3(-40f, 28f, 330f),    // 6  P1 nomad camp: basin after the plunge from the blind crest
            new Vector3(230f, 14f, 330f),    // 7  dry wash: the road dips into the wash before the wadi
            new Vector3(360f, 28f, 200f),
            new Vector3(480f, 20f, 60f),    // 9  dry wadi (broken bridge, flash flood)
            new Vector3(620f, 24f, -60f),   // ROADFLOW: ridge run, drop on one side
            new Vector3(760f, 40f, -180f),  // 11 P2 ruined railway halt
            new Vector3(790f, 50f, -320f),   // 12 ROADFLOW: swings wide east before the viaduct climb
            new Vector3(560f, 58f, -480f),  // 13 rail viaduct
            new Vector3(400f, 60f, -600f),  // 14 canyon entrance
            new Vector3(250f, 68f, -680f),  // 15 switchbacks
            new Vector3(120f, 76f, -620f),
            new Vector3(-20f, 82f, -700f),  // 17 P3 canyon-top camp
            new Vector3(-180f, 58f, -780f),
            new Vector3(-330f, 34f, -850f),
            // ---- EXTEND beats (2026-12-15): Sunken City (crater with a half-buried colossus, temple steps), Salt Pan (storm dust drifts, wrecked caravan), then the oasis
            new Vector3(-450f, 20f, -980f), // 20 canyon exit, road tips into the crater
            new Vector3(-590f, 6f, -1110f),
            new Vector3(-740f, -6f, -1240f), // 22 crater gate
            new Vector3(-880f, -12f, -1370f), // 23 plaza of the colossus (CityCentre)
            new Vector3(-1050f, -12f, -1500f),
            new Vector3(-1230f, -2f, -1480f),// 25 climbs out of the crater
            new Vector3(-1380f, 16f, -1340f),// 26 salt pan starts
            new Vector3(-1400f, 22f, -1150f),
            new Vector3(-1290f, 3f, -1010f), // 28 wrecked caravan field
            new Vector3(-1180f, 24f, -800f),
            new Vector3(-1050f, 10f, -650f),// 30 oasis delivery (finale)
        };


        /// <summary>The desert has no bridge crossings: it is open ground, so the build-to-cross moments are soft sand, steep dune faces and drops, not gaps over a trench (owner, 2026-12-13).</summary>
        public static readonly TrackCrossing[] Crossings = new TrackCrossing[0];

        public const int BaseCampIndex = 0;
        public const int DeliveryIndex = 30;
        public static readonly int[] CheckpointIndex = { 6, 11, 17 };
        public static readonly string[] CheckpointNames = { "Nomad Camp", "Railway Halt", "Canyon Camp" };

        /// <summary>First control index of each <see cref="Beat"/>, same order as the enum.</summary>
        public static readonly int[] BeatStart = { 0, 3, 9, 10, 14, 20, 26, 29 };

        /// <summary>Steepest allowed grade (rise/run) between control points: a loaded bus + trailer + fragile crate must hold a descent.</summary>
        public const float MaxGrade = 0.15f;

        public const float PadRadius = 15f;
        public const float TrackWidth = 12f;      // wider than Amazonas: open ground, the driver picks a line
        public const int PackageCount = 10;       // DRAFT: same loop as Amazonas until the owner says otherwise

        public static readonly Vector3 BaseCamp = Control[BaseCampIndex];
        public static readonly Vector3 Delivery = Control[DeliveryIndex];

        /// <summary>Dense track polyline (x = X, y = Z) every ~6 m with parallel elevation and cumulative arc length. Index 0 = Base Camp, last = oasis.</summary>
        /// <summary>Per control point: dune height (m, crest-to-trough scale) and hill height (m) around that stretch. Eased along the track.</summary>
        private static readonly float[] ControlDune = { 0, 0, 0, 3, 12, 14, 10, 14, 12, 3, 6, 6, 5, 5, 3, 3, 3, 3, 4, 4, 4, 3, 2, 2, 2, 3, 0, 0, 0, 2, 3 };
        private static readonly float[] ControlHill = { 3, 3, 18, 5, 14, 40, 8, 6, 12, 4, 20, 16, 18, 22, 40, 48, 52, 50, 26, 14, 12, 10, 8, 6, 8, 10, 3, 2, 2, 5, 8 };
        public static readonly float[] TrackDune;
        public static readonly float[] TrackHill;
        /// <summary>Arc positions (m along the route) of the open-ground beats, set from control points: drift zones (the dune wall's soft face is the last one), the wall crest start and the canyon ledge.</summary>
        public static readonly float[] DriftStart, DriftEnd;
        public static readonly float WallArc, LedgeArc, TempleLedgeArc;
        /// <summary>Salt Pan dust-drift zones (arc metres): like <see cref="DriftStart"/> but kept apart so the original three stay as tested.</summary>
        public static readonly float[] SaltDriftStart, SaltDriftEnd;
        /// <summary>Sunken City: crater centre (the colossus plaza) and the wrecked caravan field centre in the salt pan.</summary>
        public const int CityIndex = 23, WreckIndex = 28;
        /// <summary>Route arc of the wadi stream's first crossing (the ford); the stream geometry is <see cref="DesertWadi"/> (lane WADI).</summary>
        public static readonly float WadiArc;
        public static readonly Vector2[] Track;
        public static readonly float[] TrackElev;
        /// <summary>Elevation the TERRAIN follows along the track: TrackElev, except on the pyramid spiral where the ground is flat (the pyramid is its own mesh).</summary>
        public static readonly float[] TerrainElev;
        /// <summary>Number of leading track samples that are the pyramid spiral (centre of the summit .. the exit onto the ground).</summary>
        public static readonly int SpiralCount;
        public static readonly float[] TrackArc;
        /// <summary>Route arcs of the 8 zone edges (<see cref="DesertBiomes"/>): control arc + offset.</summary>
        public static readonly float[] BiomeEdge;
        public static float TrackLength => TrackArc[TrackArc.Length - 1];

        private const float CellSize = 40f;
        private static readonly Dictionary<long, List<int>> Grid = new Dictionary<long, List<int>>();

        static DesertLayout()
        {
            var pts = new List<Vector2>(); var elev = new List<float>(); var dune = new List<float>(); var hill = new List<float>();
            int n = Control.Length;
            // the pyramid spiral first (summit centre .. ground exit), then the route from the exit on to Control[1]...
            int sp = PyramidLayout.Spiral.Length - 1;
            for (int i = 0; i < sp; i++) { pts.Add(PyramidLayout.Spiral[i]); elev.Add(PyramidLayout.SpiralY[i]); dune.Add(0f); hill.Add(0f); }
            SpiralCount = sp;
            Vector3 exit = new Vector3(PyramidLayout.Spiral[sp].x, PyramidLayout.GroundY, PyramidLayout.Spiral[sp].y);
            Vector3 beforeExit = new Vector3(PyramidLayout.Spiral[sp - 6].x, PyramidLayout.GroundY, PyramidLayout.Spiral[sp - 6].y);
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = i == 0 ? beforeExit : Control[i - 1], p1 = i == 0 ? exit : Control[i], p2 = Control[i + 1], p3 = Control[Mathf.Min(i + 2, n - 1)];
                float seg = Vector2.Distance(new Vector2(p1.x, p1.z), new Vector2(p2.x, p2.z));
                int steps = Mathf.Max(4, Mathf.CeilToInt(seg / 6f));
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    pts.Add(new Vector2(CatmullRom(p0.x, p1.x, p2.x, p3.x, t), CatmullRom(p0.z, p1.z, p2.z, p3.z, t)));
                    elev.Add(CatmullRom(p0.y, p1.y, p2.y, p3.y, t));
                    float ts = t * t * (3f - 2f * t);
                    dune.Add(Mathf.Lerp(ControlDune[i], ControlDune[i + 1], ts));
                    hill.Add(Mathf.Lerp(ControlHill[i], ControlHill[i + 1], ts));
                }
            }

            pts.Add(new Vector2(Control[n - 1].x, Control[n - 1].z)); elev.Add(Control[n - 1].y); dune.Add(ControlDune[n - 1]); hill.Add(ControlHill[n - 1]);
            Track = pts.ToArray(); TrackElev = elev.ToArray(); TerrainElev = elev.ToArray();
            for (int i = 0; i < sp; i++) TerrainElev[i] = PyramidLayout.GroundY; TrackDune = dune.ToArray(); TrackHill = hill.ToArray();
            TrackArc = new float[Track.Length];
            for (int i = 1; i < Track.Length; i++) TrackArc[i] = TrackArc[i - 1] + Vector2.Distance(Track[i - 1], Track[i]);
            for (int i = 0; i < Track.Length; i++)
            {
                long key = Key(Mathf.FloorToInt(Track[i].x / CellSize), Mathf.FloorToInt(Track[i].y / CellSize));
                if (!Grid.TryGetValue(key, out List<int> list)) Grid[key] = list = new List<int>();
                list.Add(i);
            }

            // open-ground beats (see DesertBeats): arcs from control points + offsets along the route
            float ArcAt(int control, float offset) { NearestTrack(new Vector2(Control[control].x, Control[control].z), 80f, out _, out int k); return TrackArc[k] + offset; }
            WallArc = ArcAt(12, 90f);
            LedgeArc = ArcAt(15, 110f);
            TempleLedgeArc = ArcAt(22, 110f);
            SaltDriftStart = new[] { ArcAt(26, 50f), ArcAt(28, 60f) };
            SaltDriftEnd = new[] { ArcAt(26, 170f), ArcAt(28, 170f) };
            DriftStart = new[] { ArcAt(4, 40f), ArcAt(7, 30f), ArcAt(10, 40f) };
            DriftEnd = new[] { ArcAt(4, 150f), ArcAt(7, 140f), ArcAt(10, 150f) };
            WadiArc = ArcAt(8, DesertWadi.StartAfterControl8);
            for (int i = 0; i < Track.Length; i++) { float dip = DesertWadi.FordDipAt(TrackArc[i], WadiArc); TrackElev[i] -= dip; TerrainElev[i] -= dip; }   // the road dips into the ford
            BiomeEdge = new float[DesertBiomes.EdgeControl.Length];   // lane BIOMES
            for (int e = 0; e < BiomeEdge.Length; e++) BiomeEdge[e] = ArcAt(DesertBiomes.EdgeControl[e], DesertBiomes.EdgeOffset[e]);
            float rbA12 = ArcAt(12, 0f), rbA13 = ArcAt(13, 0f);   // lane REGION-B: the climb to the plateau
            for (int i = 0; i < Track.Length; i++)
            {
                float bump = DesertBeats.Wall(TrackArc[i], WallArc) + DesertBeats.Ledge(TrackArc[i], LedgeArc) + DesertBeats.TempleLedge(TrackArc[i], TempleLedgeArc) + DesertRegionB.RoadBump(TrackArc[i], rbA12, rbA13) + DesertBiomes.RoadBump(TrackArc[i], BiomeEdge);
                TrackElev[i] += bump;
                if (i >= SpiralCount) TerrainElev[i] += bump;   // the terrain reads TerrainElev: without this the canyon and temple ledges were baked into the route only and the ground stayed flat (drive: plain rig crossed the 2.4 m temple steps at 14 m/s with crate 100/100)
            }
            DesertRegionE.EaseRoad(TrackArc, TrackElev, TerrainElev, SpiralCount, BiomeEdge[1]);   // lane DUNESEA: the 34 % kink where the road climbs onto the hairpin massif is eased (grade < 0.2)
        }

        private static float CatmullRom(float a, float b, float c, float d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * b + (-a + c) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (-a + 3f * b - 3f * c + d) * t3);
        }

        private static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        /// <summary>Nearest track sample to <paramref name="p"/> (x, z) within <paramref name="maxDist"/> m; false when none is that close.</summary>
        public static bool NearestTrack(Vector2 p, float maxDist, out float dist, out int index)
        {
            dist = float.MaxValue; index = -1;
            int cx = Mathf.FloorToInt(p.x / CellSize), cz = Mathf.FloorToInt(p.y / CellSize);
            int r = Mathf.CeilToInt(maxDist / CellSize);
            for (int x = cx - r; x <= cx + r; x++)
                for (int z = cz - r; z <= cz + r; z++)
                {
                    if (!Grid.TryGetValue(Key(x, z), out List<int> list)) continue;
                    foreach (int i in list)
                    {
                        float d = Vector2.Distance(p, Track[i]);
                        if (d < dist) { dist = d; index = i; }
                    }
                }

            return index >= 0 && dist <= maxDist;
        }

        /// <summary>Elevation-aware nearest track sample (see ILevel.NearestTrack): the leg at the right height wins where the route doubles back.</summary>
        public static bool NearestTrackAt(Vector2 p, float y, float maxDist, out float dist, out int index, float yWeight)
        {
            int cx = Mathf.FloorToInt(p.x / CellSize), cz = Mathf.FloorToInt(p.y / CellSize);
            int r = Mathf.CeilToInt(maxDist / CellSize);
            float best = float.MaxValue; index = -1;
            for (int x = cx - r; x <= cx + r; x++)
                for (int z = cz - r; z <= cz + r; z++)
                {
                    if (!Grid.TryGetValue(Key(x, z), out List<int> list)) continue;
                    foreach (int i in list)
                    {
                        float h = (Track[i] - p).sqrMagnitude;
                        if (h > maxDist * maxDist) continue;
                        float dy = (TrackElev[i] - y) * yWeight;
                        float score = h + dy * dy;
                        if (score < best) { best = score; index = i; }
                    }
                }

            dist = index < 0 ? float.MaxValue : (Track[index] - p).magnitude;
            return index >= 0;
        }

        /// <summary>
        /// Route elevation at p, continuous everywhere: an inverse-distance^4 blend of every track sample within <paramref name="radius"/> m. Near the road this is
        /// the road's own height; between two legs of the route at different heights it eases from one to the other instead of stepping (a nearest-sample lookup
        /// leaves a vertical wall along the line equidistant from both legs).
        /// </summary>
        public static bool SmoothElevation(Vector2 p, float radius, out float elevation) => SmoothValue(p, radius, TerrainElev, out elevation);

        /// <summary>Same blend as <see cref="SmoothElevation"/> for any per-sample table (dune/hill amplitude).</summary>
        public static bool SmoothValue(Vector2 p, float radius, float[] table, out float elevation)
        {
            double sum = 0, wsum = 0;
            int cx = Mathf.FloorToInt(p.x / CellSize), cz = Mathf.FloorToInt(p.y / CellSize);
            int r = Mathf.CeilToInt(radius / CellSize);
            float r2 = radius * radius;
            for (int x = cx - r; x <= cx + r; x++)
                for (int z = cz - r; z <= cz + r; z++)
                {
                    if (!Grid.TryGetValue(Key(x, z), out List<int> list)) continue;
                    foreach (int i in list)
                    {
                        float d2 = (p - Track[i]).sqrMagnitude;
                        if (d2 > r2) continue;
                        double w = 1.0 / (d2 * d2 + 1.0);
                        sum += w * table[i];
                        wsum += w;
                    }
                }

            elevation = wsum > 0 ? (float)(sum / wsum) : 0f;
            return wsum > 0;
        }

        /// <summary>The beat a control index belongs to.</summary>
        public static Beat BeatOf(int controlIndex)
        {
            int b = 0;
            for (int i = 0; i < BeatStart.Length; i++)
                if (controlIndex >= BeatStart[i]) b = i;
            return (Beat)b;
        }
    }
}
