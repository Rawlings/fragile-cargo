using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Build
{
    /// <summary>
    /// The geometry of every buildable as a list of <see cref="BuildPart"/>s in the piece's local frame (z = travel direction, x = right, y = up).
    /// Pure and deterministic: the host builds colliders from it, every machine builds the same visuals from it, and tests check the numbers.
    /// Bridges: origin at the deck top, centre of the span. Everything else: origin on the ground at the footprint centre.
    /// Seesaw: parts in group 1 are expressed relative to <see cref="SeesawPivot"/> (the tilting board turns about local X there).
    /// </summary>
    public static class BuildLayout
    {
        public static readonly Vector3 SeesawPivot = new Vector3(0f, 0.95f, 0f);
        public const float SeesawMaxTilt = 18f;
        public const float BoardPitch = 0.31f;

        /// <summary>The finished piece length for a request: bridges are as long as the gap plus two bearings (quarter-metre steps); the rest are fixed.</summary>
        public static float PieceLength(BuildPieceDef def, float requested)
        {
            if (BuildConfig.IsBridge(def.Kind))
            {
                float min = def.MinSpan + 2f * def.Bearing, max = def.MaxSpan + 2f * def.Bearing;
                return Mathf.Clamp(Mathf.Round(requested * 4f) / 4f, min, max);
            }

            return def.Kind == BuildKind.BarrelStack ? def.MaxSpan : def.MaxSpan;
        }

        public static float RampAngle(BuildPieceDef def, int variant)
        {
            if (def.Kind == BuildKind.BigJump) return 22f;
            if (def.VariantAngles == null || def.VariantAngles.Length == 0) return 20f;
            return def.VariantAngles[Mathf.Abs(variant) % def.VariantAngles.Length];
        }

        /// <summary>Height (m) the piece rises above its base (used for the HUD hint and snapping).</summary>
        public static float Height(BuildPieceDef def, int variant, float length)
        {
            switch (def.Kind)
            {
                case BuildKind.Ramp: case BuildKind.BigJump: return length * Mathf.Tan(RampAngle(def, variant) * Mathf.Deg2Rad);
                case BuildKind.Stairs: return StairRise * StairSteps;
                case BuildKind.BarrelStack: return BarrelHeight * 3f;
                case BuildKind.Seesaw: return SeesawPivot.y + 1f;
                default: return 0f;
            }
        }

        public static void Generate(BuildPieceDef def, float length, int variant, List<BuildPart> parts)
        {
            parts.Clear();
            if (FreePieceDef.IsFree(def.Kind)) return; // hand-placed pieces build their parts from FreePieceDef.Generate
            length = PieceLength(def, length);
            switch (def.Kind)
            {
                case BuildKind.PlankBridge: case BuildKind.GorgeBridge: PlankBridge(def, length, parts); break;
                case BuildKind.LogBridge: LogBridge(def, length, parts); break;
                case BuildKind.Ramp: Ramp(def, length, RampAngle(def, variant), false, parts); break;
                case BuildKind.BigJump: Ramp(def, length, RampAngle(def, variant), true, parts); break;
                case BuildKind.Stairs: Stairs(def, parts); break;
                case BuildKind.BarrelStack: Barrels(parts); break;
                case BuildKind.Seesaw: Seesaw(def, length, parts); break;
            }
        }

        // ---- helpers -----------------------------------------------------------------------------------------------------

        private static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private static void Box(List<BuildPart> parts, BuildPart.MaterialKind mat, Vector3 center, Vector3 size, Quaternion rot, bool collide, bool render, int group = 0)
        {
            parts.Add(new BuildPart { Shape = BuildPart.ShapeKind.Box, Material = mat, Center = center, Size = size, Rotation = rot, Collide = collide, Render = render, Group = group });
        }

        /// <summary>A cylinder from a to b (axis along the segment).</summary>
        private static void Bar(List<BuildPart> parts, BuildPart.MaterialKind mat, Vector3 a, Vector3 b, float diameter, bool collide = false, int group = 0)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            parts.Add(new BuildPart
            {
                Shape = BuildPart.ShapeKind.Cylinder, Material = mat, Center = (a + b) * 0.5f, Size = new Vector3(diameter, diameter, len),
                Rotation = Quaternion.LookRotation(d / len, Mathf.Abs(d.y / len) > 0.95f ? Vector3.forward : Vector3.up), Collide = collide, Render = true, Group = group,
            });
        }

        // ---- bridges -----------------------------------------------------------------------------------------------------

        private static void PlankBridge(BuildPieceDef def, float length, List<BuildPart> parts)
        {
            float w = def.Width, hl = length * 0.5f;
            Box(parts, BuildPart.MaterialKind.Plank, new Vector3(0f, -0.11f, 0f), new Vector3(w, 0.22f, length), Quaternion.identity, true, false); // walkable slab
            for (int s = -1; s <= 1; s++) Box(parts, BuildPart.MaterialKind.Plank, new Vector3(s * (w * 0.5f - 0.35f), -0.12f, 0f), new Vector3(0.24f, 0.13f, length - 0.1f), Quaternion.identity, false, true);
            int boards = Mathf.FloorToInt(length / BoardPitch);
            for (int i = 0; i < boards; i++)
            {
                float z = -hl + 0.2f + (length - 0.4f) * (i + 0.5f) / boards;
                float jx = (Hash01(i, 1) - 0.5f) * 0.12f, jy = (Hash01(i, 2) - 0.5f) * 5f, jr = (Hash01(i, 3) - 0.5f) * 0.012f;
                Box(parts, BuildPart.MaterialKind.Plank, new Vector3(jx, -0.03f + jr, z), new Vector3(w - 0.06f - Hash01(i, 4) * 0.1f, 0.06f, 0.26f), Quaternion.Euler(0f, jy, 0f), false, true);
            }

            Rails(parts, def, length, 0.95f, 2.0f, BuildPart.MaterialKind.Rope, 0.05f, true);
        }

        private static void LogBridge(BuildPieceDef def, float length, List<BuildPart> parts)
        {
            float w = def.Width, hl = length * 0.5f;
            Box(parts, BuildPart.MaterialKind.Log, new Vector3(0f, -0.25f, 0f), new Vector3(w, 0.5f, length), Quaternion.identity, true, false);
            for (int s = -1; s <= 1; s++) Bar(parts, BuildPart.MaterialKind.Log, new Vector3(s * (w * 0.5f - 0.4f), -0.5f, -hl - 0.1f + Hash01(s, 7) * 0.2f), new Vector3(s * (w * 0.5f - 0.4f), -0.5f, hl + 0.1f - Hash01(s, 8) * 0.2f), 0.58f);
            int logs = Mathf.FloorToInt(length / 0.36f);
            for (int i = 0; i < logs; i++)
            {
                float z = -hl + 0.2f + (length - 0.4f) * (i + 0.5f) / logs;
                float cut = (Hash01(i, 11) - 0.5f) * 0.3f;
                Bar(parts, BuildPart.MaterialKind.Log, new Vector3(-w * 0.5f + cut, -0.15f + (Hash01(i, 12) - 0.5f) * 0.03f, z), new Vector3(w * 0.5f + cut, -0.15f, z), 0.34f - Hash01(i, 13) * 0.04f);
            }

            Rails(parts, def, length, 0.85f, 2.6f, BuildPart.MaterialKind.Log, 0.2f, false);
        }

        /// <summary>Posts every <paramref name="postSpacing"/> m on both sides, a hand line between them (sagging rope, or a log rail) and a rope lashing across the deck at every post.</summary>
        private static void Rails(List<BuildPart> parts, BuildPieceDef def, float length, float railHeight, float postSpacing, BuildPart.MaterialKind railMaterial, float railDiameter, bool sagging)
        {
            float hl = length * 0.5f, x = def.Width * 0.5f - 0.08f;
            int spans = Mathf.Max(1, Mathf.CeilToInt((length - 0.4f) / postSpacing));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 prev = default;
                for (int p = 0; p <= spans; p++)
                {
                    float z = Mathf.Lerp(-hl + 0.2f, hl - 0.2f, p / (float)spans);
                    float lean = (Hash01(p, side + 5) - 0.5f) * 0.12f;
                    Vector3 foot = new Vector3(side * x, -0.05f, z), head = new Vector3(side * x + lean, railHeight + (Hash01(p, side + 9) - 0.5f) * 0.1f, z);
                    Bar(parts, BuildPart.MaterialKind.Log, foot, head, 0.11f);
                    if (p > 0)
                    {
                        if (sagging)
                        {
                            Vector3 mid = (prev + head) * 0.5f + Vector3.down * 0.16f;
                            Bar(parts, railMaterial, prev, mid, railDiameter);
                            Bar(parts, railMaterial, mid, head, railDiameter);
                        }
                        else Bar(parts, railMaterial, prev, head, railDiameter);
                    }

                    prev = head;
                }
            }

            // Rope lashings across the deck (and round the stringers) at every post.
            for (int p = 0; p <= spans; p++)
            {
                float z = Mathf.Lerp(-hl + 0.2f, hl - 0.2f, p / (float)spans);
                Bar(parts, BuildPart.MaterialKind.Rope, new Vector3(-def.Width * 0.5f + 0.02f, 0.045f, z + 0.1f), new Vector3(def.Width * 0.5f - 0.02f, 0.045f, z + 0.1f), 0.07f);
                Bar(parts, BuildPart.MaterialKind.Rope, new Vector3(-def.Width * 0.5f + 0.02f, 0.045f, z - 0.1f), new Vector3(def.Width * 0.5f - 0.02f, 0.045f, z - 0.1f), 0.07f);
            }
        }

        // ---- ramps -------------------------------------------------------------------------------------------------------

        private static void Ramp(BuildPieceDef def, float length, float angle, bool tyres, List<BuildPart> parts)
        {
            float w = def.Width, a = angle * Mathf.Deg2Rad, h = length * Mathf.Tan(a), ls = length / Mathf.Cos(a);
            Quaternion tilt = Quaternion.Euler(-angle, 0f, 0f);
            Vector3 up = tilt * Vector3.up, dir = tilt * Vector3.forward;
            Vector3 top = new Vector3(0f, h * 0.5f, 0f); // centre of the driving surface
            Box(parts, BuildPart.MaterialKind.Plank, top - up * 0.14f, new Vector3(w, 0.28f, ls + 0.1f), tilt, true, false);
            Box(parts, BuildPart.MaterialKind.Plank, new Vector3(0f, h * 0.5f - 0.05f, length * 0.5f - 0.12f), new Vector3(w, h - 0.1f, 0.24f), Quaternion.identity, true, false); // back wall (nobody drives under it)

            int boards = Mathf.FloorToInt(ls / 0.34f);
            for (int i = 0; i < boards; i++)
            {
                float t = ((i + 0.5f) / boards - 0.5f) * ls;
                float jr = (Hash01(i, 21) - 0.5f) * 0.012f;
                Box(parts, BuildPart.MaterialKind.Plank, top + dir * t + up * (-0.03f + jr), new Vector3(w - 0.04f - Hash01(i, 22) * 0.12f, 0.06f, 0.31f), tilt * Quaternion.Euler(0f, (Hash01(i, 23) - 0.5f) * 3f, 0f), false, true);
            }

            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (w * 0.5f - 0.2f);
                Bar(parts, BuildPart.MaterialKind.Log, new Vector3(x, 0.05f, -length * 0.5f), new Vector3(x, h - 0.2f, length * 0.5f), 0.3f); // side stringer log under the deck
            }

            // Support frames: pairs of leaning posts and a cross beam, every ~1.8 m.
            int frames = Mathf.Max(2, Mathf.RoundToInt(length / 1.8f));
            for (int f = 0; f < frames; f++)
            {
                float z = Mathf.Lerp(-length * 0.5f + 0.7f, length * 0.5f - 0.5f, (f + 0.5f) / frames);
                float y = (z + length * 0.5f) * Mathf.Tan(a) - 0.35f;
                if (y < 0.25f) continue;
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * (w * 0.5f - 0.15f);
                    Bar(parts, BuildPart.MaterialKind.Log, new Vector3(x + s * 0.12f, 0f, z - 0.2f), new Vector3(x, y, z), 0.2f);
                }

                Bar(parts, BuildPart.MaterialKind.Log, new Vector3(-w * 0.5f + 0.1f, y * 0.55f, z), new Vector3(w * 0.5f - 0.1f, y * 0.55f, z), 0.14f);
            }

            // Cross-lashed rope at each frame, a toe board at the bottom.
            for (int f = 0; f < frames; f++)
            {
                float z = Mathf.Lerp(-length * 0.5f + 0.7f, length * 0.5f - 0.5f, (f + 0.5f) / frames);
                float y = (z + length * 0.5f) * Mathf.Tan(a);
                Bar(parts, BuildPart.MaterialKind.Rope, new Vector3(-w * 0.5f + 0.02f, y + 0.05f, z), new Vector3(w * 0.5f - 0.02f, y + 0.05f, z), 0.06f);
            }

            if (tyres)
            {
                // Tyre bumpers beside the lower half of the ramp: flat stacks, plus a stack at the crest corners.
                float[] zs = { -length * 0.25f, length * 0.2f };
                foreach (float z in zs)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        for (int k = 0; k < 1 + (z > 0f ? 1 : 0); k++)
                        {
                            Vector3 c = new Vector3(s * (w * 0.5f + 0.5f), 0.17f + k * 0.34f, z);
                            parts.Add(new BuildPart { Shape = BuildPart.ShapeKind.Torus, Material = BuildPart.MaterialKind.Rubber, Center = c, Size = new Vector3(0.95f, 0.95f, 0.34f), Rotation = Quaternion.Euler(90f, k * 37f, 0f), Collide = true, Render = true });
                        }
                    }
                }
            }
        }

        // ---- stairs ------------------------------------------------------------------------------------------------------

        public const int StairSteps = 8;
        public const float StairRise = 0.3f, StairRun = 0.42f;

        private static void Stairs(BuildPieceDef def, List<BuildPart> parts)
        {
            float w = def.Width, run = StairRun, total = run * StairSteps, landing = 0.8f, len = total + landing, z0 = -len * 0.5f;
            for (int i = 0; i < StairSteps; i++)
            {
                float top = StairRise * (i + 1), z = z0 + run * (i + 0.5f);
                Box(parts, BuildPart.MaterialKind.Plank, new Vector3(0f, top * 0.5f, z), new Vector3(w, top, run), Quaternion.identity, true, false);
                Box(parts, BuildPart.MaterialKind.Plank, new Vector3(0f, top - 0.025f, z + 0.02f), new Vector3(w - 0.08f, 0.05f, run + 0.05f), Quaternion.Euler(0f, (Hash01(i, 31) - 0.5f) * 2f, 0f), false, true);
                Box(parts, BuildPart.MaterialKind.Plank, new Vector3(0f, top - StairRise * 0.5f, z - run * 0.5f + 0.02f), new Vector3(w - 0.08f, StairRise - 0.02f, 0.04f), Quaternion.identity, false, true);
            }

            float h = StairRise * StairSteps;
            Box(parts, BuildPart.MaterialKind.Plank, new Vector3(0f, h * 0.5f, z0 + total + landing * 0.5f), new Vector3(w, h, landing), Quaternion.identity, true, false);
            Box(parts, BuildPart.MaterialKind.Plank, new Vector3(0f, h - 0.025f, z0 + total + landing * 0.5f), new Vector3(w - 0.08f, 0.05f, landing), Quaternion.identity, false, true);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (w * 0.5f - 0.04f);
                Bar(parts, BuildPart.MaterialKind.Log, new Vector3(x, -0.05f, z0), new Vector3(x, h - 0.1f, z0 + total + 0.1f), 0.2f);
                Bar(parts, BuildPart.MaterialKind.Log, new Vector3(x, 0.1f, z0 + total + landing - 0.15f), new Vector3(x, h + 1.0f, z0 + total + landing - 0.15f), 0.13f); // corner post
                Bar(parts, BuildPart.MaterialKind.Log, new Vector3(x, 0.5f, z0 + 0.1f), new Vector3(x, h + 1.0f, z0 + total + landing - 0.15f), 0.09f); // hand rail
                Bar(parts, BuildPart.MaterialKind.Rope, new Vector3(x, h + 0.2f, z0 + total), new Vector3(x, h + 0.25f, z0 + total + landing - 0.15f), 0.05f);
            }
        }

        // ---- barrels -----------------------------------------------------------------------------------------------------

        public const float BarrelHeight = 0.95f, BarrelDiameter = 0.66f;

        private static void Barrels(List<BuildPart> parts)
        {
            // 3 - 2 - 1 pyramid, standing barrels. Rows are stacked straight up (the lower row carries the upper one).
            float d = BarrelDiameter, step = d + 0.03f;
            int[] rows = { 3, 2, 1 };
            for (int r = 0; r < rows.Length; r++)
            {
                for (int i = 0; i < rows[r]; i++)
                {
                    float x = (i - (rows[r] - 1) * 0.5f) * step;
                    parts.Add(new BuildPart
                    {
                        Shape = BuildPart.ShapeKind.Cylinder, Material = BuildPart.MaterialKind.Barrel, Center = new Vector3(x, BarrelHeight * (r + 0.5f), (Hash01(r, i) - 0.5f) * 0.04f),
                        Size = new Vector3(d, d, BarrelHeight), Rotation = Quaternion.Euler(90f, 0f, 0f), Collide = true, Render = true,
                    });
                }
            }

            Bar(parts, BuildPart.MaterialKind.Rope, new Vector3(-step - 0.2f, 0.6f, -d * 0.5f - 0.02f), new Vector3(step + 0.2f, 0.6f, -d * 0.5f - 0.02f), 0.06f);
        }

        // ---- seesaw ------------------------------------------------------------------------------------------------------

        private static void Seesaw(BuildPieceDef def, float length, List<BuildPart> parts)
        {
            float w = def.Width, pivotY = SeesawPivot.y;
            parts.Add(new BuildPart
            {
                Shape = BuildPart.ShapeKind.Cylinder, Material = BuildPart.MaterialKind.Barrel, Center = new Vector3(0f, (pivotY - 0.1f) * 0.5f, 0f),
                Size = new Vector3(BarrelDiameter, BarrelDiameter, pivotY - 0.1f), Rotation = Quaternion.Euler(90f, 0f, 0f), Collide = true, Render = true,
            });
            // Tilting board (group 1, relative to the pivot): a thick slab plus visible planks, a rope lashing and end cleats.
            Box(parts, BuildPart.MaterialKind.Plank, new Vector3(0f, 0.04f, 0f), new Vector3(w, 0.2f, length), Quaternion.identity, true, false, 1);
            for (int s = -1; s <= 1; s += 2) Box(parts, BuildPart.MaterialKind.Plank, new Vector3(s * (w * 0.5f - 0.2f), -0.04f, 0f), new Vector3(0.28f, 0.14f, length), Quaternion.identity, false, true, 1);
            int boards = Mathf.FloorToInt(length / 0.4f);
            for (int i = 0; i < boards; i++)
            {
                float z = -length * 0.5f + 0.2f + (length - 0.4f) * (i + 0.5f) / boards;
                Box(parts, BuildPart.MaterialKind.Plank, new Vector3((Hash01(i, 41) - 0.5f) * 0.08f, 0.1f, z), new Vector3(w - 0.04f, 0.06f, 0.36f), Quaternion.Euler(0f, (Hash01(i, 42) - 0.5f) * 3f, 0f), false, true, 1);
            }

            for (int s = -1; s <= 1; s += 2) Bar(parts, BuildPart.MaterialKind.Rope, new Vector3(-w * 0.5f, 0.15f, s * 0.35f), new Vector3(w * 0.5f, 0.15f, s * 0.35f), 0.07f, false, 1);
            for (int s = -1; s <= 1; s += 2)
                Box(parts, BuildPart.MaterialKind.Log, new Vector3(0f, 0.28f, s * (length * 0.5f - 0.15f)), new Vector3(w, 0.16f, 0.14f), Quaternion.identity, false, true, 1);
        }
    }
}
