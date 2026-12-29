using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Zones along the route (pure, deterministic): each stretch of the track has its own character (open meadow, mud flats, dense climb, rocky ridge, logged hill ...)
    /// so no two segments look alike. Values are keyed at route control points and blended smoothly along the track arc length.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Deterministic table built lazily from AmazonLayout constants.")]
    public static class AmazonZones
    {
        public struct Zone { public float Canopy, Under, Grass, Rock, Wet, Dust, Moss, FogMul; public Color Tint; }

        // control index, canopy density, understory density, open grass, bare rock, wet mud / reed flats
        private static readonly float[][] Keys =
        {
            new[] { 0f, 0.35f, 0.6f, 0.85f, 0f, 0f },     // base camp meadow
            new[] { 2f, 0.30f, 0.5f, 0.9f, 0f, 0.1f },
            new[] { 3f, 0.22f, 0.35f, 0.2f, 0f, 0.85f },  // low mud flats
            new[] { 4f, 0.5f, 0.8f, 0.1f, 0.1f, 0.5f },
            new[] { 5f, 1.25f, 1.15f, 0f, 0.2f, 0f },     // dense jungle climb
            new[] { 6f, 0.4f, 0.45f, 0f, 0.85f, 0f },     // gorge ridge: wind-swept rock
            new[] { 7f, 0.5f, 0.5f, 0f, 0.9f, 0f },
            new[] { 8f, 1.2f, 1.1f, 0f, 0.3f, 0f },       // jungle descent
            new[] { 9f, 0.9f, 1f, 0.3f, 0f, 0f },         // village
            new[] { 11f, 1.25f, 1.2f, 0f, 0f, 0.2f },
            new[] { 12f, 0.9f, 1f, 0f, 0f, 0.5f },        // creek
            new[] { 14f, 0.5f, 0.6f, 0.7f, 0.2f, 0f },
            new[] { 15f, 0.3f, 0.4f, 0.9f, 0.3f, 0f },    // sawmill: logged open hilltop
            new[] { 17f, 1.25f, 1.2f, 0f, 0f, 0f },       // dense bamboo-like bottom
            new[] { 19f, 0.6f, 0.6f, 0.3f, 0.7f, 0f },
            new[] { 20f, 0.5f, 0.5f, 0.1f, 0.9f, 0f },    // rocky cliffs
            new[] { 21f, 1.0f, 1.15f, 0.2f, 0.1f, 0.3f }, // river camp
            new[] { 23f, 0.5f, 0.7f, 0.5f, 0f, 0.8f },    // river flats
            new[] { 26f, 0.5f, 0.7f, 0.5f, 0f, 0.8f },
        };

        // per key (same order): dry ochre dust ground, deep-moss jungle floor, fog density multiplier, haze/light tint (rgb multipliers)
        private static readonly float[][] Look =
        {
            new[] { 0f, 0f, 1f, 1f, 1f, 1f },
            new[] { 0f, 0f, 1f, 1f, 1f, 1f },
            new[] { 0f, 0.2f, 1.7f, 0.86f, 1f, 0.92f },     // mud flats: thick grey-green mist
            new[] { 0f, 0.6f, 1.4f, 0.82f, 1f, 0.88f },
            new[] { 0f, 1f, 1.3f, 0.78f, 0.98f, 0.8f },     // dense climb: dark green gloom
            new[] { 0.9f, 0f, 0.45f, 1.12f, 1f, 0.84f },    // ridge: clear, warm, dusty
            new[] { 0.9f, 0f, 0.45f, 1.12f, 0.98f, 0.8f },
            new[] { 0.1f, 0.9f, 1.1f, 0.86f, 1f, 0.86f },
            new[] { 0.2f, 0.4f, 1f, 1f, 1f, 1f },
            new[] { 0f, 1f, 1.3f, 0.8f, 0.98f, 0.82f },
            new[] { 0f, 0.5f, 1.4f, 0.88f, 1f, 0.95f },
            new[] { 0.5f, 0f, 0.7f, 1.1f, 1.02f, 0.88f },
            new[] { 1f, 0f, 0.5f, 1.14f, 1f, 0.8f },        // sawmill: logged, dry, orange light
            new[] { 0f, 1f, 1.5f, 0.78f, 0.98f, 0.78f },
            new[] { 0.3f, 0f, 0.8f, 0.95f, 0.98f, 1.04f },
            new[] { 0.2f, 0f, 0.8f, 0.9f, 0.96f, 1.08f },   // cliffs: cool grey-blue
            new[] { 0f, 0.6f, 1.1f, 1f, 1f, 1f },
            new[] { 0.2f, 0.5f, 1.6f, 0.92f, 1f, 1.08f },       // river flats: sandy banks: pale blue river mist
            new[] { 0.2f, 0.5f, 1.6f, 0.92f, 1f, 1.08f },
        };

        private static float[] _arc;

        private static void Prepare()
        {
            if (_arc != null) return;
            var arc = new float[Keys.Length];
            for (int i = 0; i < Keys.Length; i++)
            {
                Vector3 c = AmazonLayout.Control[(int)Keys[i][0]];
                AmazonLayout.NearestTrack(new Vector2(c.x, c.z), 60f, out _, out int idx);
                arc[i] = AmazonLayout.TrackArc[idx];
            }
            for (int i = 1; i < arc.Length; i++) if (arc[i] <= arc[i - 1]) arc[i] = arc[i - 1] + 1f;
            _arc = arc;
        }

        public static Zone AtArc(float a)
        {
            Prepare();
            int n = Keys.Length;
            if (a <= _arc[0]) return Make(0, 0, 0f);
            for (int i = 0; i < n - 1; i++)
                if (a <= _arc[i + 1])
                {
                    float t = Mathf.Clamp01((a - _arc[i]) / (_arc[i + 1] - _arc[i]));
                    t = Mathf.Clamp01((t - 0.25f) / 0.5f); t = t * t * (3f - 2f * t); // hold each zone's character for the middle of the span, blend near the keys
                    return Make(i, i + 1, t);
                }
            return Make(n - 1, n - 1, 0f);
        }

        /// <summary>Zone at a world position (uses the nearest track point; far from the track the nearest stretch still applies).</summary>
        public static Zone At(float x, float z)
        {
            Prepare();
            var p = new Vector2(x, z);
            if (!AmazonLayout.NearestTrack(p, 90f, out _, out int idx) && !AmazonLayout.NearestTrack(p, 600f, out _, out idx)) return AtArc(0f);
            return AtArc(AmazonLayout.TrackArc[idx]);
        }

        private static Zone Make(int ia, int ib, float t)
        {
            float[] a = Keys[ia], b = Keys[ib], la = Look[ia], lb = Look[ib];
            return new Zone
            {
                Canopy = Mathf.Lerp(a[1], b[1], t), Under = Mathf.Lerp(a[2], b[2], t), Grass = Mathf.Lerp(a[3], b[3], t),
                Rock = Mathf.Lerp(a[4], b[4], t), Wet = Mathf.Lerp(a[5], b[5], t),
                Dust = Mathf.Lerp(la[0], lb[0], t), Moss = Mathf.Lerp(la[1], lb[1], t), FogMul = Mathf.Lerp(la[2], lb[2], t),
                Tint = new Color(Mathf.Lerp(la[3], lb[3], t), Mathf.Lerp(la[4], lb[4], t), Mathf.Lerp(la[5], lb[5], t), 1f),
            };
        }
    }
}
