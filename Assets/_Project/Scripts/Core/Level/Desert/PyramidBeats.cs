using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>What the crew meets on one pyramid lap (owner/director 2026-12-15: the 11 laps must not be 11 identical empty circles).</summary>
    public enum PyramidBeatType
    {
        None,       // a breather lap: just the view
        Drums,      // fallen column drums (loose logs) across the road: riders shove them aside, the driver can plough through
        Drift,      // a sand drift over the road (slow, never a stop): boards, a run-up or patience
        Bounce,     // a trampoline tarp on the inner shoulder: riders bounce, the bus can take a hop (and fly off the parapet if it dares)
        Squeeze,    // a ruined-wall chicane with a tight gap: a rider on foot guides the trailer through
        Gauntlet,   // the finale: drift, then drums
    }

    /// <summary>One lap's beat. <see cref="Fraction"/> = where along the lap (0 = the lap's start at the east side, 1 = its end) the centre sits; <see cref="Length"/> = metres along the road it spans.</summary>
    public readonly struct PyramidBeat
    {
        public readonly int Lap; public readonly PyramidBeatType Type; public readonly float Fraction, Length;
        public PyramidBeat(int lap, PyramidBeatType type, float fraction, float length) { Lap = lap; Type = type; Fraction = fraction; Length = length; }
    }

    /// <summary>
    /// The pyramid's team beats as pure data: lap index -> beat type and position, plus where each lap's breakable-parapet weak window sits (so the crash shortcut moves from lap to lap
    /// instead of lining up in one predictable column). Placed by <c>DesertPyramidBeats</c> (Editor). Never a dead end: every beat keeps a clear drivable line of at least
    /// <see cref="MinClearLane"/> m, loose pieces can always be shoved, the drift is slow but not a stop (grip/drag from the SurfaceGrip config, below the drive force).
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure beat table built from constants.")]
    public static class PyramidBeats
    {
        /// <summary>The narrowest clear lane any beat leaves in the road (bus about 2.4 m wide + trailer swing margin).</summary>
        public const float MinClearLane = 3.6f;
        public const float DriftGrip = 0.45f, DriftRolling = 0.16f;   // data for the sand-drift SurfaceGripConfig (SandRules.DeepRollingResistance is 0.14; the bus drive force is far above)
        public const float DriftHalfLength = 14f;
        public const float SqueezeSpacing = 14f, SqueezeWallInner = -6.4f, SqueezeWallGapEdge = -1.4f, SqueezeStubInner = 1.2f, SqueezeStubOuter = 3.5f;   // lateral t of the chicane walls (m outward from the road centre); the gap beside the tall walls is 4.9 m; the real rig with boards and steps is ~3.2 m wide, so a straight line never clears both (no centre-lane shortcut) but a +-1.2 m slalom does
        public const float SqueezeWallLane = 1.2f, SqueezeStubLane = -1.2f;   // the line a rig of ~2.4 m threads: lateral t beside the tall walls (needs > 0.2 with the 1.6 m half width incl. boards) and beside the stub (needs < -0.4)
        public const float SqueezeSwapIn0 = -12f, SqueezeSwapIn1 = -4f, SqueezeSwapOut0 = 5f, SqueezeSwapOut1 = 11f;   // metres from the stub: wall lane -> stub lane over [In0, In1], back over [Out0, Out1] (the ~10 m rig needs the swaps done well before each wall: the nose is 2.5 m ahead of the car point, the trailer 7 m behind it; same waypoints as PyramidBeatsDriveTests.Path)

        /// <summary>Lateral t (m outward from the road centre) of the slalom line through a Squeeze chicane, <paramref name="along"/> metres from the stub (negative = before it, walls at +-<see cref="SqueezeSpacing"/>). Cosine blends.</summary>
        public static float SqueezeLaneT(float along)
        {
            float k = along < 0f ? 1f - Mathf.Clamp01((along - SqueezeSwapIn0) / (SqueezeSwapIn1 - SqueezeSwapIn0)) : Mathf.Clamp01((along - SqueezeSwapOut0) / (SqueezeSwapOut1 - SqueezeSwapOut0));   // 0 = stub lane, 1 = wall lane
            return Mathf.Lerp(SqueezeStubLane, SqueezeWallLane, 0.5f - 0.5f * Mathf.Cos(k * Mathf.PI));
        }

        public const float DrumSpacing = 4.6f, DrumLatInner = -3.0f, DrumLatOuter = 3.3f;
        public const float WeakWindowLength = 15f;   // metres of parapet that is made brittle on each lap
        private const float TwoPi = 6.2831853f;

        // fractions keep clear of the temple gates (lap 0 start; even laps >= 2 at 0.5) and of the lap ends
        private static readonly PyramidBeat[] Table =
        {
            new PyramidBeat(0, PyramidBeatType.None, 0.50f, 0f),
            new PyramidBeat(1, PyramidBeatType.Drums, 0.30f, 14f),
            new PyramidBeat(2, PyramidBeatType.Drift, 0.78f, 28f),
            new PyramidBeat(3, PyramidBeatType.Bounce, 0.42f, 18f),
            new PyramidBeat(4, PyramidBeatType.Squeeze, 0.22f, 34f),
            new PyramidBeat(5, PyramidBeatType.Drums, 0.68f, 14f),
            new PyramidBeat(6, PyramidBeatType.Bounce, 0.85f, 18f),
            new PyramidBeat(7, PyramidBeatType.Drift, 0.30f, 32f),
            new PyramidBeat(8, PyramidBeatType.Squeeze, 0.72f, 34f),
            new PyramidBeat(9, PyramidBeatType.Bounce, 0.55f, 20f),
            new PyramidBeat(10, PyramidBeatType.Gauntlet, 0.25f, 40f),
        };

        // where on each lap the brittle parapet window starts, as a fraction of the lap (golden-ratio stagger so no two laps line up)
        private static readonly float[] WeakAt = { 0.62f, 0.12f, 0.45f, 0.83f, 0.28f, 0.95f, 0.38f, 0.70f, 0.05f, 0.55f, 0.20f };


        /// <summary>Surface point on lap <paramref name="lap"/> at lap fraction f and lateral t (m outward from the road centre). y is the walkable surface height.</summary>
        public static Vector3 Point(int lap, float f, float t)
        {
            float th = f * TwoPi;
            Vector2 p = PyramidLayout.PointAt(PyramidLayout.RTop + PyramidLayout.Step * (lap + f + 0.5f) + t, th);
            return new Vector3(p.x, PyramidLayout.Height(p.x, p.y), p.y);
        }

        public static float FracAlong(int lap, float f, float metres) => f + metres / LapLength(lap);

        /// <summary>Surface positions + yaw offsets (deg, relative to across-the-road) of the three weave logs of a Drums beat centred at fraction f.</summary>
        public static void DrumPoints(int lap, float f, Vector3[] pos, float[] yawOffset)
        {
            for (int i = 0; i < 3; i++)
            {
                pos[i] = Point(lap, FracAlong(lap, f, (i - 1) * DrumSpacing), i % 2 == 0 ? DrumLatInner : DrumLatOuter);
                yawOffset[i] = i % 2 == 0 ? 14f : -14f;
            }
        }

        /// <summary>Surface point at the centre of a Bounce beat's tarp (inner shoulder, so a 4.4 m lane stays clear on the outer side).</summary>
        public static Vector3 BouncePoint(int lap, float f) => Point(lap, f, BounceLat);
        public const float BounceLat = -3.4f, BounceSize = 5f;   // tarp centre lateral t and side length (m)

        public static int Count => Table.Length;
        public static PyramidBeat For(int lap) => lap >= 0 && lap < Table.Length ? Table[lap] : new PyramidBeat(lap, PyramidBeatType.None, 0.5f, 0f);

        /// <summary>Distinct non-None types used.</summary>
        public static int DistinctTypes()
        {
            int mask = 0;
            for (int i = 0; i < Table.Length; i++) if (Table[i].Type != PyramidBeatType.None) mask |= 1 << (int)Table[i].Type;
            int n = 0; for (; mask != 0; mask >>= 1) n += mask & 1;
            return n;
        }

        /// <summary>Clear drivable lane (m) the beat leaves in the road: drift 7 (all of it, just slow), drums/barrels loose pieces, the squeeze the narrowest.</summary>
        public static float ClearLane(PyramidBeatType t)
        {
            switch (t)
            {
                case PyramidBeatType.Squeeze: return 4.8f;
                case PyramidBeatType.Drums: return 4.6f;
                case PyramidBeatType.Gauntlet: return 4.6f;
                case PyramidBeatType.Bounce: return 4.4f;
                default: return 7f;
            }
        }

        /// <summary>Approximate road length (m) of lap k (rounded-square metric, road radius RTop + Step * (k + 0.5)).</summary>
        public static float LapLength(int lap) => 7.4f * (PyramidLayout.RTop + PyramidLayout.Step * (lap + 0.5f));

        /// <summary>Lap fraction in [0,1) of a terrace point (its travel angle / 2pi).</summary>
        public static float LapFraction(float x, float z) => PyramidLayout.Angle(x, z) / TwoPi;

        /// <summary>True when the parapet at (x, z) on terrace <paramref name="lap"/> lies in that lap's brittle window (the obvious crash-through spot).</summary>
        public static bool IsWeak(int lap, float fraction)
        {
            if (lap < 0 || lap >= WeakAt.Length) return false;
            float half = 0.5f * WeakWindowLength / LapLength(lap);
            float d = fraction - (WeakAt[lap] + half);
            d -= Mathf.Round(d);   // wrap
            return Mathf.Abs(d) <= half;
        }

        public static float WeakWindowStart(int lap) => lap >= 0 && lap < WeakAt.Length ? WeakAt[lap] : 0f;

        /// <summary>Signed distance (m) along the road from beat <paramref name="b"/>'s centre to lap fraction f (wrapped to +-half a lap).</summary>
        public static float AlongFrom(PyramidBeat b, float fraction)
        {
            float d = fraction - b.Fraction; d -= Mathf.Round(d);
            return d * LapLength(b.Lap);
        }

        /// <summary>True when lap fraction <paramref name="f"/> of lap <paramref name="lap"/> is inside a drift stretch (the Drift beat's whole length; the Gauntlet's first half).</summary>
        public static bool InDrift(int lap, float f)
        {
            PyramidBeat b = For(lap);
            if (b.Type != PyramidBeatType.Drift && b.Type != PyramidBeatType.Gauntlet) return false;
            float a = AlongFrom(b, f);
            return b.Type == PyramidBeatType.Drift ? Mathf.Abs(a) <= b.Length * 0.5f : a >= -b.Length * 0.5f && a <= 0f;
        }
    }
}
