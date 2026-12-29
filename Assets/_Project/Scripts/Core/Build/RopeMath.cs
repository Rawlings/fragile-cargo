using UnityEngine;

namespace FragileCargo.Core.Build
{
    public enum RopeKind : byte { Zipline = 0, TowLine = 1 }

    /// <summary>Why a two-anchor rope cannot go there (None = it can).</summary>
    public enum RopeVerdict : byte { None, TooShort, TooLong, TooFlat, TooSteep, Blocked, NoRope, TooFar, NoBusEnd, TwoBusEnds }

    /// <summary>One placed rope as the host replicates it. Ends flagged "on the bus" store a bus-local offset instead of a world point.</summary>
    [System.Serializable]
    public struct RopeRec
    {
        public int Id;
        public byte Kind;
        public Vector3 A, B;
        /// <summary>Bit 0: A is on the bus, bit 1: B is on the bus.</summary>
        public byte BusMask;
    }

    /// <summary>Engine-free rope maths: sag, validity, cost, the zipline carriage and the tow pull. Pure, so Tools/fast.py tests it.</summary>
    public static class RopeMath
    {
        public const float MinSpan = 3f, MaxSpan = 45f, MinDropRatio = 0.04f, MaxDropRatio = 0.9f;
        public const float ZipGravity = 9.81f, ZipDrag = 0.05f, ZipMaxSpeed = 10f, ZipStartSpeed = 0.5f, ZipHang = 2.1f;
        public const float TowSlack = 2.5f, TowStiffness = 2200f, TowMaxForce = 14000f;

        /// <summary>How far (m) the rope dips in the middle: a loaded zipline sags, a tow line is hauled almost straight.</summary>
        public static float Sag(RopeKind kind, float span) => span * (kind == RopeKind.Zipline ? 0.035f : 0.008f);

        /// <summary>Point on the rope at 0..1 from A to B (parabola, a good enough catenary at these sags).</summary>
        public static Vector3 Point(Vector3 a, Vector3 b, float sag, float t)
        {
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y -= 4f * sag * t * (1f - t);
            return p;
        }

        public static float Length(Vector3 a, Vector3 b, float sag)
        {
            float span = (b - a).magnitude;
            return span + 8f * sag * sag / (3f * Mathf.Max(span, 0.01f));
        }

        /// <summary>Rope items used: a zipline eats more (rope plus a lashing hitch each end), a tow line is cheap.</summary>
        public static int Cost(RopeKind kind, float span) => kind == RopeKind.Zipline ? Mathf.Max(2, Mathf.CeilToInt(span / 5f)) : Mathf.Max(1, Mathf.CeilToInt(span / 8f));

        /// <summary>Geometry-only check. Ordering of A and B does not matter: the zipline always runs from its higher end.</summary>
        public static RopeVerdict CheckSpan(RopeKind kind, Vector3 a, Vector3 b)
        {
            float span = (b - a).magnitude;
            if (span < MinSpan) return RopeVerdict.TooShort;
            if (span > MaxSpan) return RopeVerdict.TooLong;
            if (kind == RopeKind.Zipline)
            {
                float ratio = Mathf.Abs(b.y - a.y) / span;
                if (ratio < MinDropRatio) return RopeVerdict.TooFlat;
                if (ratio > MaxDropRatio) return RopeVerdict.TooSteep;
            }

            return RopeVerdict.None;
        }

        public static string Reason(RopeVerdict v)
        {
            switch (v)
            {
                case RopeVerdict.TooShort: return "Too short: pick anchors further apart";
                case RopeVerdict.TooLong: return "Too long: the rope reaches " + MaxSpan.ToString("0") + " m";
                case RopeVerdict.TooFlat: return "Too flat: one end has to be higher so riders slide";
                case RopeVerdict.TooSteep: return "Too steep: that is a rope ladder";
                case RopeVerdict.Blocked: return "Something is in the way of the rope";
                case RopeVerdict.NoRope: return "Not enough rope in the car";
                case RopeVerdict.TooFar: return "Too far away to tie that off";
                case RopeVerdict.NoBusEnd: return "Tie one end to the bus";
                case RopeVerdict.TwoBusEnds: return "Tie the other end to a tree or post, not the bus";
                default: return null;
            }
        }

        public static string Status(RopeKind kind, float span, float drop) => kind == RopeKind.Zipline
            ? "Zipline " + span.ToString("0.0") + " m, drop " + drop.ToString("0.0") + " m: ready"
            : "Tow line " + span.ToString("0.0") + " m: ready";

        /// <summary>Which end the zipline starts from (the higher one).</summary>
        public static void Order(Vector3 a, Vector3 b, out Vector3 high, out Vector3 low)
        {
            if (a.y >= b.y) { high = a; low = b; } else { high = b; low = a; }
        }

        public struct Carriage
        {
            /// <summary>Metres travelled along the rope from the high end.</summary>
            public float S;
            public float Speed;
            public bool Done;
        }

        /// <summary>Advance a rider one step: gravity along the slope, a little drag, a speed cap. Done = reached the low end.</summary>
        public static void Step(ref Carriage c, float length, float slopeSin, float dt)
        {
            if (c.Done) return;
            c.Speed += (ZipGravity * slopeSin - ZipDrag * c.Speed) * dt;
            c.Speed = Mathf.Clamp(c.Speed, ZipStartSpeed, ZipMaxSpeed);
            c.S += c.Speed * dt;
            if (c.S >= length) { c.S = length; c.Done = true; }
        }

        /// <summary>World point of a carriage s metres from the high end (chord fraction; the rope is nearly straight).</summary>
        public static Vector3 CarriagePoint(Vector3 high, Vector3 low, float sag, float length, float s) => Point(high, low, sag, Mathf.Clamp01(s / Mathf.Max(length, 0.01f)));

        /// <summary>The gentle release at the low end: keeps part of the speed along the rope and pops the rider up a little.</summary>
        public static Vector3 ReleaseVelocity(Vector3 high, Vector3 low, float speed)
        {
            Vector3 d = (low - high).normalized;
            Vector3 flat = new Vector3(d.x, 0f, d.z).normalized;
            return flat * (speed * 0.55f) + Vector3.up * (2.2f + speed * 0.12f);
        }

        /// <summary>Winch pull on the bus toward its fixed anchor: nothing while slack, a firm tug beyond the slack, capped.</summary>
        public static float TowForce(float distance) => Mathf.Clamp((distance - TowSlack) * TowStiffness, 0f, TowMaxForce);

        /// <summary>Tow pull with the tunables from <see cref="BuildConfig"/>.</summary>
        public static float TowForce(float distance, float slack, float stiffness, float maxForce) => Mathf.Clamp((distance - slack) * stiffness, 0f, maxForce);

        /// <summary>Carriage metres from the high end as the host's last report plus the time since it (capped at the rope length): what a peer shows between updates.</summary>
        public static float Extrapolate(float s, float speed, float age, float length) => Mathf.Min(length, s + speed * Mathf.Max(0f, age));

        /// <summary>Closest approach of a point to the rope (chord approximation): fraction 0..1 along it and the distance.</summary>
        public static float Nearest(Vector3 a, Vector3 b, Vector3 p, out float distance)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
            distance = (a + ab * t - p).magnitude;
            return t;
        }
    }

    /// <summary>Hook for the Game layer's rope art material (Networking draws the line, Game owns the look).</summary>
    public static class RopeVisuals
    {
        public static System.Func<bool, Material> GhostMaterial;
        public static System.Func<Material> RopeMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { GhostMaterial = null; RopeMaterial = null; }
    }
}
