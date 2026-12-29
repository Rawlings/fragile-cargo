using System;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Builds the look of one loot pile (item x size tier) under a parent at the origin: real props (Synty planks/logs/barrels/crates/sacks/rope, handed in
    /// through <c>prop</c>) where the pack has them, hand-built textured shapes (tyres, scrap sheets, pipes, bamboo, tarps, cans...) otherwise. Pivot = the ground
    /// under the pile centre, the pile lies inside a ~1.5 / 2.6 / 3.8 m footprint for tiers 0/1/2. Editor-time only: the level builder bakes the result into prefabs.
    /// Item order is <c>LootCatalog.Ids</c>. Materials come from <c>mat(key)</c> (keys: wood, bark, iron, ironGrey, orange, tan, green, rubber, black, red, yellow, bamboo, steel).
    /// </summary>
    public static class LootArt
    {
        public const int TierCount = 3;

        private sealed class Ctx
        {
            public Transform Root;
            public Func<string, Material> Mat;
            public Func<string, GameObject> Prop;
            public ProcMesh.Bank Bank;
            public System.Random Rng;
            public float R() => (float)Rng.NextDouble();
            public float Jit(float a) => (R() * 2f - 1f) * a;
        }

        public static void Build(int item, int tier, Transform parent, Func<string, Material> mat, Func<string, GameObject> prop)
        {
            var c = new Ctx { Root = parent, Mat = mat, Prop = prop, Bank = new ProcMesh.Bank(parent, "Pile"), Rng = new System.Random(item * 97 + tier * 13 + 5) };
            switch (item)
            {
                case 0: Planks(c, tier, 2.4f, false); break;
                case 1: Planks(c, tier, 4.2f, true); break;
                case 2: Logs(c, tier); break;
                case 3: Coils(c, tier, "rope", "orange_none", 0.5f, false); break;
                case 4: Scrap(c, tier); break;
                case 5: NailsBolts(c, tier); break;
                case 6: Tyres(c, tier, false); break;
                case 7: Barrels(c, tier); break;
                case 8: Cloth(c, tier, "orange"); break;
                case 9: Sacks(c, tier); break;
                case 10: GasCans(c, tier); break;
                case 11: Tyres(c, tier, true); break;
                case 12: Coils(c, tier, null, "black", 0.38f, true); break;
                case 13: Rods(c, tier, 3.2f, 0.17f, "ironGrey", false); break;
                case 14: Rods(c, tier, 3.6f, 0.09f, "bamboo", true); break;
                case 15: Coils(c, tier, null, "green", 0.55f, false); break;
                case 16: Cloth(c, tier, "tan"); break;
                case 17: Crates(c, tier); break;
                default: ToolKits(c, tier); break;
            }

            c.Bank.Flush();
        }

        // ------------------------------------------------------------ helpers

        private static Material M(Ctx c, string key, Color fallback)
        {
            Material m = c.Mat != null ? c.Mat(key) : null;
            return m != null ? m : ProcMesh.Flat(fallback, 0.2f);
        }

        private static Bounds BoundsOf(GameObject g)
        {
            Renderer[] rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>A prop scaled so its longest horizontal side (after turning it to run along Z) is <paramref name="length"/>, centred on <paramref name="centre"/>.</summary>
        private static GameObject Along(Ctx c, string name, Vector3 centre, float length, Quaternion rot, float thickScale = 1f)
        {
            GameObject g = c.Prop != null ? c.Prop(name) : null;
            if (g == null) return null;
            var wrap = new GameObject(name).transform;
            wrap.SetParent(c.Root, false);
            g.transform.SetParent(wrap, false);
            Bounds b = BoundsOf(g);
            if (b.size.x > b.size.z) { g.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); b = BoundsOf(g); }
            float s = length / Mathf.Max(b.size.z, 1e-3f);
            g.transform.localScale = new Vector3(s * thickScale, s * thickScale, s);
            b = BoundsOf(g);
            g.transform.localPosition = -b.center;
            wrap.localPosition = centre;
            wrap.localRotation = rot;
            return wrap.gameObject;
        }

        /// <summary>A prop scaled to this height, standing with its base at (x, y, z).</summary>
        private static GameObject Standing(Ctx c, string name, Vector3 foot, float height, float yaw, float widthScale = 1f)
        {
            GameObject g = c.Prop != null ? c.Prop(name) : null;
            if (g == null) return null;
            var wrap = new GameObject(name).transform;
            wrap.SetParent(c.Root, false);
            g.transform.SetParent(wrap, false);
            Bounds b = BoundsOf(g);
            float s = height / Mathf.Max(b.size.y, 1e-3f);
            g.transform.localScale = new Vector3(s * widthScale, s, s * widthScale);
            b = BoundsOf(g);
            g.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            wrap.localPosition = foot;
            wrap.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return wrap.gameObject;
        }

        private static void Ring(ProcMesh pm, Vector3 centre, float radius, float tube, int segs = 20, int sides = 8, float squash = 1f)
        {
            var path = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                path[i] = centre + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }

            pm.Tube(tube, sides, path);
        }

        private static string Pick(Ctx c, params string[] names) => names[c.Rng.Next(names.Length)];

        // ------------------------------------------------------------ item piles

        private static void Planks(Ctx c, int tier, float len, bool heavy)
        {
            int wide = tier == 0 ? 3 : tier == 1 ? 4 : 5, layers = tier == 0 ? 2 : tier == 1 ? 5 : 8;
            float w = heavy ? 0.42f : 0.3f, h = heavy ? 0.12f : 0.075f;
            ProcMesh wood = c.Bank.Of(M(c, "wood", new Color(0.45f, 0.34f, 0.22f)));
            ProcMesh dark = c.Bank.Of(M(c, "black", new Color(0.12f, 0.1f, 0.08f)));
            for (int l = 0; l < layers; l++)
            {
                float y = 0.12f + l * h;
                for (int k = 0; k < wide; k++)
                {
                    float x = (k - (wide - 1) * 0.5f) * (w + 0.015f);
                    float shift = c.Jit(0.18f);
                    wood.RoundBox(new Vector3(x, y, shift), new Vector3(w, h, len + c.Jit(0.15f)), 0.018f, Quaternion.Euler(0f, c.Jit(1.5f), 0f));
                }
            }

            for (int sp = 0; sp < 3; sp++)
                dark.Box(new Vector3(0f, 0.06f, (sp - 1) * len * 0.36f), new Vector3(wide * (w + 0.015f), 0.12f, 0.12f));
            if (tier >= 1) dark.Box(new Vector3(0f, 0.12f + layers * h * 0.5f, len * 0.22f), new Vector3(wide * (w + 0.015f) + 0.03f, layers * h + 0.03f, 0.04f));
        }

        private static void Logs(Ctx c, int tier)
        {
            int baseN = tier == 0 ? 2 : tier == 1 ? 3 : 4;
            float r = 0.27f, len = 3.6f;
            ProcMesh bark = c.Bank.Of(M(c, "bark", new Color(0.34f, 0.25f, 0.17f)));
            ProcMesh cut = c.Bank.Of(M(c, "wood", new Color(0.7f, 0.55f, 0.35f)));
            for (int row = 0; row < baseN; row++)
            {
                int n = baseN - row;
                for (int k = 0; k < n; k++)
                {
                    var pos = new Vector3((k - (n - 1) * 0.5f) * r * 2.05f, r + row * r * 1.75f, c.Jit(0.2f));
                    float l = len + c.Jit(0.4f);
                    var a = pos - Vector3.forward * l * 0.5f;
                    var b = pos + Vector3.forward * l * 0.5f;
                    bark.Tube(r * (1f + c.Jit(0.06f)), 11, a, pos + Vector3.forward * c.Jit(0.05f), b);
                    cut.Lathe(a, Quaternion.Euler(-90f, 0f, 0f), 11, new Vector2(0f, 0f), new Vector2(r * 0.98f, 0f), new Vector2(r * 0.98f, 0.02f), new Vector2(0f, 0.02f));
                    cut.Lathe(b + Vector3.forward * 0.02f, Quaternion.Euler(90f, 0f, 0f), 11, new Vector2(0f, 0f), new Vector2(r * 0.98f, 0f), new Vector2(r * 0.98f, 0.02f), new Vector2(0f, 0.02f));
                }
            }
        }

        private static void Coils(Ctx c, int tier, string synty, string matKey, float radius, bool thin)
        {
            int n = tier == 0 ? 1 : tier == 1 ? 3 : 6;
            ProcMesh pm = c.Bank.Of(M(c, matKey == "orange_none" ? "tan" : matKey, new Color(0.5f, 0.4f, 0.25f)));
            ProcMesh tan = c.Bank.Of(M(c, "tan", new Color(0.55f, 0.45f, 0.3f)));
            float tube = thin ? 0.05f : 0.09f;
            for (int i = 0; i < n; i++)
            {
                int row = i < 3 ? 0 : 1;
                int idx = row == 0 ? i : i - 3;
                var centre = row == 0 ? new Vector3((idx - (Mathf.Min(n, 3) - 1) * 0.5f) * radius * 2.1f, 0f, c.Jit(0.15f)) : new Vector3((idx - 1) * radius * 1.1f + radius * 1.05f, 0f, c.Jit(0.1f));
                int turns = thin ? 4 : 3;
                for (int t = 0; t < turns; t++)
                {
                    float y = tube + t * tube * 1.9f + row * (turns * tube * 1.9f);
                    Ring(pm, centre + Vector3.up * y, radius - t * 0.012f, tube, 22, 7);
                }

                if (!thin) tan.Tube(0.03f, 5, centre + new Vector3(radius, 0.1f, 0f), centre + new Vector3(radius * 1.5f, 0.05f, 0.25f));
            }
        }

        /// <summary>Scrap metal: rusty corrugated sheets stacked on two timber bearers. It used to be up to twenty flat slabs thrown about, and their kit metal
        /// mirrored the sky: from the track that read as a heap of blue litter. Flat matte rust colours, ribs, and a squared-off stack read as stored material.</summary>
        private static void Scrap(Ctx c, int tier)
        {
            int n = tier == 0 ? 2 : tier == 1 ? 4 : 6;
            ProcMesh rust = c.Bank.Of(ProcMesh.Flat(new Color(0.46f, 0.22f, 0.10f), 0.1f));
            ProcMesh old = c.Bank.Of(ProcMesh.Flat(new Color(0.30f, 0.18f, 0.12f), 0.1f));
            ProcMesh wood = c.Bank.Of(M(c, "wood", new Color(0.45f, 0.34f, 0.22f)));
            const float w = 1.1f, l = 1.7f, step = 0.075f;
            foreach (float z in new[] { -0.55f, 0.55f }) wood.Box(new Vector3(0f, 0.07f, z), new Vector3(1.4f, 0.14f, 0.16f));
            for (int i = 0; i < n; i++)
            {
                ProcMesh sheet = i % 2 == 0 ? rust : old;
                var pos = new Vector3(c.Jit(0.06f), 0.155f + i * step, c.Jit(0.08f));
                Quaternion rot = Quaternion.Euler(0f, c.Jit(5f), 0f);
                sheet.Box(pos, new Vector3(w, 0.02f, l), rot);
                for (int r = 0; r < 6; r++) sheet.Box(pos + rot * new Vector3((r - 2.5f) * w / 6f, 0.022f, 0f), new Vector3(0.07f, 0.03f, l), rot);
            }

            // one sheet leaning on the stack so the silhouette is not a plain block
            if (tier >= 1) old.Box(new Vector3(w * 0.5f + 0.22f, 0.36f, 0f), new Vector3(0.82f, 0.03f, l * 0.8f), Quaternion.Euler(0f, 0f, -58f));
        }

        private static void NailsBolts(Ctx c, int tier)
        {
            int n = tier == 0 ? 1 : tier == 1 ? 3 : 7;
            ProcMesh steel = c.Bank.Of(M(c, "ironGrey", new Color(0.35f, 0.37f, 0.38f)));
            ProcMesh yellow = c.Bank.Of(M(c, "yellow", new Color(0.9f, 0.7f, 0.12f)));
            ProcMesh wood = c.Bank.Of(M(c, "wood", new Color(0.45f, 0.34f, 0.22f)));
            if (tier >= 2) wood.Box(new Vector3(0f, 0.08f, 0f), new Vector3(1.7f, 0.12f, 1.2f));
            for (int i = 0; i < n; i++)
            {
                int row = i < 4 ? 0 : 1;
                int idx = row == 0 ? i : i - 4;
                var pos = tier >= 2
                    ? new Vector3((row == 0 ? (idx % 2) - 0.5f : 0f) * 0.78f, 0.2f + row * 0.35f + (row == 0 ? 0f : 0f), (row == 0 ? idx / 2 - 0.5f : 0f) * 0.5f)
                    : new Vector3((i - (n - 1) * 0.5f) * 0.65f, 0.18f, c.Jit(0.1f));
                float yaw = c.Jit(8f);
                steel.RoundBox(pos + Vector3.up * 0.02f, new Vector3(0.62f, 0.34f, 0.4f), 0.04f, Quaternion.Euler(0f, yaw, 0f));
                yellow.Box(pos + new Vector3(0f, 0.2f, 0f), new Vector3(0.64f, 0.02f, 0.1f), Quaternion.Euler(0f, yaw, 0f));
                yellow.Box(pos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.04f, -0.205f), new Vector3(0.3f, 0.12f, 0.01f), Quaternion.Euler(0f, yaw, 0f));
            }

            // spilled bolts
            for (int i = 0; i < 6 + tier * 6; i++)
                steel.Tube(0.012f, 5, new Vector3(c.Jit(0.9f + tier * 0.4f), 0.015f, c.Jit(0.6f + tier * 0.4f)), new Vector3(c.Jit(1.1f + tier * 0.4f), 0.015f, c.Jit(0.7f + tier * 0.4f)) * 0.98f);
        }

        /// <summary>A kit tyre lying flat (its thinnest axis turned to Y), outer diameter <paramref name="diameter"/>, base at <paramref name="foot"/>.</summary>
        private static bool LayTyre(Ctx c, Vector3 foot, float diameter, float yaw)
        {
            GameObject g = c.Prop != null ? c.Prop("PH_old_tyre") : null;
            if (g == null) return false;
            var wrap = new GameObject("Tyre").transform;
            wrap.SetParent(c.Root, false);
            g.transform.SetParent(wrap, false);
            Bounds b = BoundsOf(g);
            if (b.size.y > b.size.x * 1.2f && b.size.z > b.size.x * 1.2f) g.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            else if (b.size.y > b.size.z * 1.2f && b.size.x > b.size.z * 1.2f) g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            b = BoundsOf(g);
            float k = diameter / Mathf.Max(b.size.x, b.size.z, 1e-3f);
            g.transform.localScale = Vector3.one * k;
            b = BoundsOf(g);
            g.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            wrap.localPosition = foot;
            wrap.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return true;
        }

        private static void Tyres(Ctx c, int tier, bool wheels)
        {
            int n = tier == 0 ? 3 : tier == 1 ? 6 : 12;
            ProcMesh rubber = c.Bank.Of(M(c, "rubber", new Color(0.09f, 0.09f, 0.09f)));
            ProcMesh rim = c.Bank.Of(M(c, "ironGrey", new Color(0.55f, 0.56f, 0.55f)));
            float R = 0.33f, r = 0.16f;
            int stacks = tier == 0 ? 1 : tier == 1 ? 2 : 4;
            int perStack = (n + stacks - 1) / stacks;
            for (int s = 0; s < stacks; s++)
            {
                float ang = s * Mathf.PI * 2f / stacks + 0.4f;
                var origin = stacks == 1 ? Vector3.zero : new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (tier == 1 ? 0.5f : 0.85f);
                for (int i = 0; i < perStack && s * perStack + i < n; i++)
                {
                    var pos = origin + new Vector3(c.Jit(0.04f), r + i * r * 1.9f, c.Jit(0.04f));
                    if (!LayTyre(c, new Vector3(pos.x, pos.y - r, pos.z), R * 2f + 0.2f, c.R() * 360f))
                        Ring(rubber, pos, R, r, 20, 9);
                    if (wheels)
                    {
                        rim.Lathe(pos + Vector3.down * 0.05f, Quaternion.identity, 14, new Vector2(0f, 0f), new Vector2(R - 0.02f, 0f), new Vector2(R - 0.02f, 0.08f), new Vector2(0.1f, 0.12f), new Vector2(0.0f, 0.12f));
                    }
                }
            }
        }

        private static void Barrels(Ctx c, int tier)
        {
            int[] rows = tier == 0 ? new[] { 2 } : tier == 1 ? new[] { 3, 2 } : new[] { 4, 3, 2 };
            float h = 0.95f, spacing = 0.66f;
            ProcMesh steel = c.Bank.Of(M(c, "red", new Color(0.55f, 0.2f, 0.12f)));
            for (int row = 0; row < rows.Length; row++)
            {
                for (int k = 0; k < rows[row]; k++)
                {
                    var pos = new Vector3((k - (rows[row] - 1) * 0.5f) * spacing, row == 0 ? 0f : 0f, row * 0.55f - 0.2f + c.Jit(0.06f));
                    string name = Pick(c, "SM_Gen_Prop_Barrel_Metal_01", "SM_Gen_Prop_Barrel_Metal_02", "SM_Gen_Prop_Barrel_Wood_01", "SM_Gen_Prop_Barrel_Wood_02", "SM_Gen_Prop_Barrel_Metal_03", "SM_Gen_Prop_Barrel_Wood_03");
                    pos.z = (row - (rows.Length - 1) * 0.5f) * spacing * 1.05f;
                    if (Standing(c, name, pos, h, c.R() * 360f, 1f) == null)
                        steel.Lathe(pos, Quaternion.identity, 12, new Vector2(0f, 0f), new Vector2(0.3f, 0f), new Vector2(0.34f, h * 0.5f), new Vector2(0.3f, h), new Vector2(0f, h));
                }
            }

            if (tier == 2 && Along(c, "SM_Gen_Prop_Barrel_Metal_02", new Vector3(0f, 0.9f, 0f), 0.95f, Quaternion.Euler(0f, 90f, 90f)) == null)
                steel.Tube(0.3f, 12, new Vector3(-0.5f, 1.05f, 0f), new Vector3(0.5f, 1.05f, 0f));
        }

        private static void Cloth(Ctx c, int tier, string colour)
        {
            int n = tier == 0 ? 2 : tier == 1 ? 5 : 9;
            ProcMesh cloth = c.Bank.Of(M(c, colour, colour == "orange" ? new Color(0.85f, 0.4f, 0.1f) : new Color(0.6f, 0.52f, 0.36f)));
            ProcMesh dark = c.Bank.Of(M(c, "black", new Color(0.12f, 0.1f, 0.08f)));
            for (int i = 0; i < n; i++)
            {
                float w = 1.5f - i * 0.05f, d = 1.1f - i * 0.03f;
                cloth.RoundBox(new Vector3(c.Jit(0.06f), 0.07f + i * 0.13f, c.Jit(0.06f)), new Vector3(w, 0.11f, d), 0.045f, Quaternion.Euler(0f, c.Jit(6f), 0f));
            }

            float top = 0.07f + n * 0.13f;
            if (tier >= 1)
            {
                // a rolled tarp lying across the pile, tied with two straps
                cloth.Tube(0.2f, 12, new Vector3(-0.7f, top + 0.18f, 0.05f), new Vector3(0.7f, top + 0.18f, 0.05f));
                dark.Tube(0.215f, 12, new Vector3(-0.3f, top + 0.18f, 0.05f), new Vector3(-0.26f, top + 0.18f, 0.05f));
                dark.Tube(0.215f, 12, new Vector3(0.3f, top + 0.18f, 0.05f), new Vector3(0.34f, top + 0.18f, 0.05f));
            }
        }

        private static void Sacks(Ctx c, int tier)
        {
            int n = tier == 0 ? 3 : tier == 1 ? 8 : 18;
            ProcMesh sack = c.Bank.Of(M(c, "tan", new Color(0.6f, 0.52f, 0.36f)));
            int perRow = tier == 0 ? 3 : tier == 1 ? 4 : 6;
            for (int i = 0; i < n; i++)
            {
                int row = i / perRow, k = i % perRow;
                int inRow = Mathf.Min(perRow, n - row * perRow);
                var pos = new Vector3((k - (inRow - 1) * 0.5f) * 0.86f + (row % 2) * 0.2f, row * 0.27f, c.Jit(0.15f) + (row % 2 == 0 ? 0.25f : -0.25f));
                float yaw = 90f + c.Jit(15f);
                GameObject g = Along(c, Pick(c, "SM_Gen_Prop_Sack_01", "SM_Gen_Prop_Sack_02", "SM_Gen_Prop_Sack_03"), pos + Vector3.up * 0.18f, 0.85f, Quaternion.Euler(0f, yaw, 0f));
                if (g == null) sack.Blob(pos + Vector3.up * 0.18f, new Vector3(0.42f, 0.17f, 0.28f), Quaternion.Euler(0f, yaw, 0f), 10, 6, 0.04f, i);
            }
        }

        private static void GasCans(Ctx c, int tier)
        {
            int n = tier == 0 ? 2 : tier == 1 ? 5 : 10;
            ProcMesh red = c.Bank.Of(M(c, "red", new Color(0.72f, 0.12f, 0.08f)));
            ProcMesh black = c.Bank.Of(M(c, "black", new Color(0.1f, 0.1f, 0.1f)));
            int perRow = tier == 0 ? 2 : tier == 1 ? 3 : 4;
            for (int i = 0; i < n; i++)
            {
                int row = i / perRow, k = i % perRow;
                int inRow = Mathf.Min(perRow, n - row * perRow);
                float x = (k - (inRow - 1) * 0.5f) * 0.6f, y = row * 0.62f + 0.31f;
                float yaw = c.Jit(10f);
                var q = Quaternion.Euler(0f, yaw, 0f);
                var p = new Vector3(x, y, c.Jit(0.05f));
                if (Standing(c, "PH_metal_jerrycan_green", new Vector3(p.x, y - 0.31f, p.z), 0.6f, yaw + 90f, 1f) != null) continue;
                red.RoundBox(p, new Vector3(0.5f, 0.6f, 0.3f), 0.04f, q);
                black.RoundBox(p + q * new Vector3(0.12f, 0.33f, 0f), new Vector3(0.13f, 0.1f, 0.13f), 0.02f, q);
                black.Tube(0.018f, 5, p + q * new Vector3(-0.2f, 0.3f, 0f), p + q * new Vector3(-0.1f, 0.4f, 0f), p + q * new Vector3(0.0f, 0.3f, 0f));
                red.Box(p + q * new Vector3(0f, 0f, 0.152f), new Vector3(0.36f, 0.4f, 0.004f), q);
            }
        }

        private static void Rods(Ctx c, int tier, float len, float r, string matKey, bool nodes)
        {
            int baseN = tier == 0 ? 3 : tier == 1 ? 4 : 6;
            ProcMesh rod = c.Bank.Of(M(c, matKey, new Color(0.5f, 0.55f, 0.3f)));
            ProcMesh rope = c.Bank.Of(M(c, "tan", new Color(0.55f, 0.45f, 0.3f)));
            for (int row = 0; row < baseN; row++)
            {
                int n = baseN - row;
                for (int k = 0; k < n; k++)
                {
                    float x = (k - (n - 1) * 0.5f) * r * 2.1f * (nodes ? 1.0f : 1f);
                    float y = r + row * r * 1.75f;
                    float shift = c.Jit(0.25f);
                    float l = len + c.Jit(0.3f);
                    rod.Tube(r, 9, new Vector3(x, y, shift - l * 0.5f), new Vector3(x, y, shift + l * 0.5f));
                    if (nodes)
                        for (int nd = -2; nd <= 2; nd++)
                            Ring2(rod, new Vector3(x, y, shift + nd * 0.7f), r * 1.12f);
                }
            }

            rope.Tube(0.03f, 5, new Vector3(-baseN * r * 1.1f, 0.01f, 0.5f), new Vector3(0f, baseN * r * 1.9f, 0.5f), new Vector3(baseN * r * 1.1f, 0.01f, 0.5f));
        }

        private static void Ring2(ProcMesh pm, Vector3 centre, float r)
        {
            // a thin ring around the rod axis (Z): the bamboo node
            const int segs = 9;
            var path = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                path[i] = centre + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
            }

            pm.Tube(r * 0.22f, 5, path);
        }

        private static void Crates(Ctx c, int tier)
        {
            int[] rows = tier == 0 ? new[] { 1 } : tier == 1 ? new[] { 2, 1 } : new[] { 3, 2, 1 };
            ProcMesh wood = c.Bank.Of(M(c, "wood", new Color(0.5f, 0.38f, 0.22f)));
            float s = tier == 0 ? 1.0f : 0.95f;
            for (int row = 0; row < rows.Length; row++)
            {
                for (int k = 0; k < rows[row]; k++)
                {
                    var pos = new Vector3((k - (rows[row] - 1) * 0.5f) * s * 1.02f, row * s, c.Jit(0.08f));
                    if (Standing(c, Pick(c, "SM_Gen_Prop_Crate_01", "SM_Gen_Prop_Crate_02"), pos, s, c.Jit(10f), 1f) == null)
                        wood.RoundBox(pos + Vector3.up * s * 0.5f, new Vector3(s, s, s), 0.03f, Quaternion.Euler(0f, c.Jit(10f), 0f));
                }
            }
        }

        private static void ToolKits(Ctx c, int tier)
        {
            int n = tier == 0 ? 1 : tier == 1 ? 3 : 6;
            ProcMesh red = c.Bank.Of(M(c, "red", new Color(0.7f, 0.12f, 0.08f)));
            ProcMesh steel = c.Bank.Of(M(c, "ironGrey", new Color(0.55f, 0.56f, 0.55f)));
            ProcMesh black = c.Bank.Of(M(c, "black", new Color(0.1f, 0.1f, 0.1f)));
            for (int i = 0; i < n; i++)
            {
                int row = i < 3 ? 0 : 1, idx = row == 0 ? i : i - 3;
                var p = new Vector3((idx - (Mathf.Min(n, 3) - 1) * 0.5f) * 0.85f + row * 0.4f, row * 0.4f, c.Jit(0.08f) + row * 0.1f);
                var q = Quaternion.Euler(0f, c.Jit(12f), 0f);
                red.RoundBox(p + Vector3.up * 0.14f, new Vector3(0.7f, 0.28f, 0.3f), 0.035f, q);
                red.RoundBox(p + q * new Vector3(0f, 0.31f, 0f), new Vector3(0.7f, 0.07f, 0.31f), 0.03f, q);
                steel.Tube(0.022f, 6, p + q * new Vector3(-0.2f, 0.35f, 0f), p + q * new Vector3(-0.15f, 0.5f, 0f), p + q * new Vector3(0.15f, 0.5f, 0f), p + q * new Vector3(0.2f, 0.35f, 0f));
                steel.Box(p + q * new Vector3(0f, 0.2f, 0.152f), new Vector3(0.12f, 0.05f, 0.01f), q);
                black.Box(p + q * new Vector3(0.28f, 0.2f, 0.153f), new Vector3(0.06f, 0.08f, 0.01f), q);
            }

            // a spanner and a hammer lying beside the kits
            steel.Tube(0.025f, 6, new Vector3(-0.8f, 0.03f, 0.55f), new Vector3(-0.3f, 0.03f, 0.7f));
            black.Tube(0.03f, 6, new Vector3(0.3f, 0.03f, 0.6f), new Vector3(0.75f, 0.03f, 0.5f));
            steel.RoundBox(new Vector3(0.78f, 0.05f, 0.5f), new Vector3(0.14f, 0.1f, 0.07f), 0.02f);
        }
    }
}
