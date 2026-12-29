using FragileCargo.Core.Items;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// 3D models of every inventory item, for <see cref="ItemIconRenderer"/>. Planks, logs, barrels, packages and crates reuse the world's own builders
    /// (<see cref="PropArt"/>, <see cref="PackageArt"/>); the rest are small code-built shapes (<see cref="ProcMesh"/>) at roughly real size in metres.
    /// Built once under a throw-away root at load; never per frame.
    /// </summary>
    public static class ItemModels
    {
        /// <summary>Yaw (deg) and camera roll (deg) that show this model best.</summary>
        public readonly struct View { public readonly float Yaw, Roll; public View(float yaw, float roll) { Yaw = yaw; Roll = roll; } }

        public static readonly View DefaultView = new View(-35f, 0f);

        private static readonly Color Rubber = new Color(0.10f, 0.10f, 0.11f);
        private static readonly Color Steel = new Color(0.62f, 0.64f, 0.67f);

        public static View ViewOf(ItemId id)
        {
            switch (id)
            {
                case ItemId.Plank: case ItemId.LongPlank: return new View(-55f, 22f);
                case ItemId.Pipe: case ItemId.Bamboo: case ItemId.PlanksBundle: case ItemId.Log: return new View(-50f, 12f);
                case ItemId.Hammer: case ItemId.WoodenWedge: case ItemId.Chain: return new View(-30f, 10f);
                case ItemId.Package: case ItemId.Crate: return new View(-30f, 0f);
                default: return DefaultView;
            }
        }

        /// <summary>Builds the model under <paramref name="parent"/> (origin-centred, Y up). False when there is none for this id.</summary>
        public static bool Build(ItemId id, Transform parent)
        {
            var bank = new ProcMesh.Bank(parent, "Item_" + id);
            switch (id)
            {
                case ItemId.Plank: Prop(parent, PropArt.PropKind.Plank, new Vector3(0.34f, 0.07f, 1.0f)); break;
                case ItemId.LongPlank: Prop(parent, PropArt.PropKind.Plank, new Vector3(0.30f, 0.07f, 1.5f)); break;
                case ItemId.Log: Prop(parent, PropArt.PropKind.Log, new Vector3(0.44f, 0.44f, 0.9f)); break;
                case ItemId.Barrel: Prop(parent, PropArt.PropKind.Barrel, new Vector3(0.56f, 0.6f, 0.56f)); break;
                case ItemId.Crate: PackageArt.BuildCrate(parent, new Vector3(0.6f, 0.5f, 0.6f)); break;
                case ItemId.Package: PackageArt.BuildPackage(parent, 0); break;
                case ItemId.Rope: Coil(bank, new Color(0.80f, 0.68f, 0.44f), 0.24f, 0.035f, 4, 0.075f); break;
                case ItemId.VineRope: Coil(bank, new Color(0.30f, 0.52f, 0.22f), 0.24f, 0.03f, 4, 0.065f); break;
                case ItemId.Cable: Coil(bank, new Color(0.12f, 0.13f, 0.15f), 0.2f, 0.04f, 3, 0.085f); break;
                case ItemId.Chain: Chain(bank); break;
                case ItemId.Spring: Spring(bank); break;
                case ItemId.Tyre: Tyre(bank, 0.3f, 0.12f); break;
                case ItemId.Wheel: Wheel(bank); break;
                case ItemId.ScrapMetal: Scrap(bank); break;
                case ItemId.NailsAndBolts: Nails(bank); break;
                case ItemId.Pipe: Pipe(bank); break;
                case ItemId.Bamboo: Bamboo(bank); break;
                case ItemId.Tarp: Cloth(bank, new Color(0.22f, 0.50f, 0.62f)); break;
                case ItemId.Canvas: Cloth(bank, new Color(0.82f, 0.76f, 0.58f)); break;
                case ItemId.Sandbag: Sandbag(bank); break;
                case ItemId.GasCan: JerryCan(bank, new Color(0.78f, 0.16f, 0.12f)); break;
                case ItemId.Jerrycan: JerryCan(bank, new Color(0.30f, 0.42f, 0.22f)); break;
                case ItemId.ToolKit: ToolKit(bank); break;
                case ItemId.WinchHook: Hook(bank); break;
                case ItemId.WoodenWedge: Wedge(bank); break;
                case ItemId.PlanksBundle: Bundle(bank); break;
                case ItemId.BridgeKit: BridgeKit(bank); break;
                case ItemId.Hammer: Hammer(bank); break;
                case ItemId.Pulley: Pulley(bank); break;
                case ItemId.Battery: Battery(bank); break;
                case ItemId.FirstAid: FirstAid(bank); break;
                case ItemId.Banana: Banana(bank); break;
                case ItemId.Lantern: Lantern(bank); break;
                default: return false;
            }

            bank.Flush();
            return parent.GetComponentInChildren<Renderer>(true) != null;
        }

        // -------------------------------------------------------------------------------------------------- helpers

        private static void Prop(Transform parent, PropArt.PropKind kind, Vector3 size)
        {
            var holder = new GameObject("Prop");
            holder.SetActive(false);                                  // so Awake runs after Configure
            holder.transform.SetParent(parent, false);
            new GameObject("Graphics").transform.SetParent(holder.transform, false);
            holder.AddComponent<PropArt>().Configure(kind, size);
            holder.SetActive(true);
            if (kind != PropArt.PropKind.Barrel) holder.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // long axis along X like the other bars
        }

        private static Material Wood(Color tint) => ProcMesh.Flat(tint, 0.2f);

        private static Vector3[] Circle(Vector3 centre, Vector3 u, Vector3 v, float r, int n)
        {
            var p = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; p[i] = centre + u * (Mathf.Cos(a) * r) + v * (Mathf.Sin(a) * r); }
            return p;
        }

        private static void Coil(ProcMesh.Bank b, Color c, float radius, float tube, int turns, float rise)
        {
            ProcMesh m = b.Of(c, 0.15f);
            int n = turns * 24;
            var p = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, a = t * turns * Mathf.PI * 2f;
                float r = radius * (1f - 0.06f * t);
                p[i] = new Vector3(Mathf.Cos(a) * r, rise * turns * t, Mathf.Sin(a) * r);
            }

            m.Tube(tube, 8, p);
            Vector3 tip = p[n];
            m.Tube(tube, 8, tip, tip + new Vector3(0.12f, 0.02f, 0.10f), tip + new Vector3(0.28f, -0.02f, 0.14f));
            m.Tube(tube, 8, p[0], p[0] + new Vector3(0f, 0.0f, -0.10f), p[0] + new Vector3(-0.12f, -0.01f, -0.14f)); // second end hangs out too
        }

        private static void Chain(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.46f, 0.48f, 0.52f), 0.45f, 0.8f);
            const int links = 8;
            for (int i = 0; i < links; i++)
            {
                float x = (i - (links - 1) * 0.5f) * 0.105f;
                float sag = Mathf.Sin(i / (float)(links - 1) * Mathf.PI) * -0.0f;
                bool flat = (i & 1) == 0;
                Vector3 u = Vector3.right * 1.3f, v = flat ? Vector3.up : Vector3.forward;
                var pts = new Vector3[17];
                for (int k = 0; k <= 16; k++)
                {
                    float a = k * Mathf.PI * 2f / 16f;
                    pts[k] = new Vector3(x, sag, 0f) + u * (Mathf.Cos(a) * 0.075f) + v * (Mathf.Sin(a) * 0.052f);
                }

                m.Tube(0.022f, 6, pts);
            }
        }

        private static void Spring(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.55f, 0.62f, 0.78f), 0.6f, 0.9f);
            const int turns = 6, per = 20;
            var p = new Vector3[turns * per + 1];
            for (int i = 0; i < p.Length; i++)
            {
                float t = i / (float)(p.Length - 1), a = t * turns * Mathf.PI * 2f;
                p[i] = new Vector3(Mathf.Cos(a) * 0.15f, t * 0.55f, Mathf.Sin(a) * 0.15f);
            }

            m.Tube(0.026f, 8, p);
            ProcMesh plate = b.Of(new Color(0.30f, 0.32f, 0.36f), 0.5f, 0.7f);
            plate.Lathe(new Vector3(0f, -0.03f, 0f), Quaternion.identity, 20, new Vector2(0f, 0f), new Vector2(0.19f, 0f), new Vector2(0.19f, 0.03f), new Vector2(0f, 0.03f));
            plate.Lathe(new Vector3(0f, 0.55f, 0f), Quaternion.identity, 20, new Vector2(0f, 0f), new Vector2(0.19f, 0f), new Vector2(0.19f, 0.03f), new Vector2(0f, 0.03f));
        }

        private static void Tyre(ProcMesh.Bank b, float radius, float tube)
        {
            ProcMesh m = b.Of(new Color(0.26f, 0.26f, 0.28f), 0.25f);
            // a standing torus (axis Z), a flattened tube so it reads as a tyre not a doughnut
            var pts = Circle(Vector3.zero, Vector3.right, Vector3.up, radius, 40);
            m.Tube(tube, 14, pts);
            // tread blocks
            ProcMesh tread = b.Of(new Color(0.07f, 0.07f, 0.08f), 0.1f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                tread.Box(dir * (radius + tube * 0.93f), new Vector3(0.05f, 0.05f, tube * 1.45f), Quaternion.LookRotation(Vector3.forward, dir));
            }
        }

        private static void Wheel(ProcMesh.Bank b)
        {
            Tyre(b, 0.3f, 0.095f);
            ProcMesh rim = b.Of(new Color(0.60f, 0.62f, 0.66f), 0.55f, 0.85f);
            Quaternion toZ = Quaternion.Euler(90f, 0f, 0f);
            rim.Lathe(new Vector3(0f, 0f, -0.06f), toZ, 24, new Vector2(0f, 0f), new Vector2(0.30f, 0f), new Vector2(0.30f, 0.02f), new Vector2(0.24f, 0.05f), new Vector2(0.06f, 0.10f), new Vector2(0.06f, 0.12f), new Vector2(0f, 0.12f));
            ProcMesh dark = b.Of(new Color(0.2f, 0.2f, 0.22f), 0.4f, 0.7f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f;
                dark.Lathe(new Vector3(Mathf.Cos(a) * 0.13f, Mathf.Sin(a) * 0.13f, 0.06f), toZ, 6, new Vector2(0f, 0f), new Vector2(0.025f, 0f), new Vector2(0.025f, 0.03f), new Vector2(0f, 0.03f));
            }
        }

        /// <summary>Scrap metal: a heap of six bent, rusted sheet offcuts at different tilts plus a corrugated strip, a pipe stub and rivets. Was three flat pale
        /// slabs that read as one white plate from a distance (identified via the -identify tour hook: WorldItem_ScrapMetal at base camp).</summary>
        private static void Scrap(ProcMesh.Bank b)
        {
            ProcMesh gal = b.Of(new Color(0.36f, 0.35f, 0.33f), 0.5f, 0.6f);
            ProcMesh rust = b.Of(new Color(0.48f, 0.25f, 0.12f), 0.2f, 0.4f);
            ProcMesh dark = b.Of(new Color(0.20f, 0.19f, 0.19f), 0.4f, 0.6f);
            gal.RoundBox(new Vector3(0.00f, 0.02f, 0.00f), new Vector3(0.62f, 0.035f, 0.44f), 0.008f, Quaternion.Euler(0f, 8f, 0f));
            rust.RoundBox(new Vector3(0.06f, 0.07f, -0.04f), new Vector3(0.46f, 0.03f, 0.34f), 0.008f, Quaternion.Euler(6f, -22f, -9f));
            dark.RoundBox(new Vector3(-0.12f, 0.12f, 0.06f), new Vector3(0.40f, 0.03f, 0.26f), 0.008f, Quaternion.Euler(-12f, 38f, 14f));
            gal.RoundBox(new Vector3(0.14f, 0.16f, 0.10f), new Vector3(0.34f, 0.028f, 0.22f), 0.008f, Quaternion.Euler(18f, -8f, -24f));
            rust.RoundBox(new Vector3(-0.20f, 0.20f, -0.08f), new Vector3(0.28f, 0.028f, 0.20f), 0.008f, Quaternion.Euler(-26f, 60f, 10f));
            dark.RoundBox(new Vector3(0.20f, 0.24f, -0.10f), new Vector3(0.22f, 0.025f, 0.16f), 0.008f, Quaternion.Euler(30f, 100f, -16f));
            for (int i = 0; i < 6; i++) gal.Box(new Vector3(-0.22f + i * 0.085f, 0.30f, 0.0f), new Vector3(0.05f, 0.03f, 0.30f), Quaternion.Euler(0f, 4f, (i % 2 == 0 ? 8f : -8f)));
            rust.Tube(0.035f, 7, new Vector3(-0.28f, 0.08f, 0.2f), new Vector3(0.18f, 0.10f, 0.26f));
            for (int i = 0; i < 4; i++) dark.Box(new Vector3(-0.17f + (i % 2) * 0.34f, 0.10f, -0.10f + (i / 2) * 0.2f), new Vector3(0.035f, 0.03f, 0.035f));
        }

        private static void Nails(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.62f, 0.62f, 0.66f), 0.5f, 0.85f);
            var rng = new System.Random(3);
            for (int i = 0; i < 9; i++)
            {
                float x = (float)rng.NextDouble() * 0.30f - 0.15f, z = (float)rng.NextDouble() * 0.22f - 0.11f, yaw = (float)rng.NextDouble() * 180f;
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                float y = 0.012f + (i % 3) * 0.022f;
                Vector3 c = new Vector3(x, y, z);
                m.Tube(0.014f, 5, c - q * Vector3.right * 0.11f, c + q * Vector3.right * 0.11f);
                m.Box(c + q * Vector3.right * 0.115f, new Vector3(0.02f, 0.05f, 0.05f), q);
            }

            ProcMesh bolt = b.Of(new Color(0.40f, 0.42f, 0.46f), 0.45f, 0.8f);
            for (int i = 0; i < 2; i++)
            {
                Vector3 foot = new Vector3(-0.18f + i * 0.34f, 0f, 0.14f - i * 0.08f);
                Quaternion q = Quaternion.Euler(86f, 20f + i * 70f, 0f);
                bolt.Lathe(foot + Vector3.up * 0.03f, q, 6, new Vector2(0f, 0f), new Vector2(0.032f, 0f), new Vector2(0.032f, 0.03f), new Vector2(0.015f, 0.03f), new Vector2(0.015f, 0.2f), new Vector2(0f, 0.2f));
            }
        }

        private static void Pipe(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.50f, 0.54f, 0.57f), 0.4f, 0.8f);
            ProcMesh rust = b.Of(new Color(0.52f, 0.34f, 0.22f), 0.25f, 0.5f);
            Quaternion q = Quaternion.Euler(0f, 0f, 90f);
            m.Lathe(new Vector3(0.45f, 0f, 0f), q, 18, new Vector2(0f, 0f), new Vector2(0.11f, 0f), new Vector2(0.11f, 0.9f), new Vector2(0f, 0.9f));
            rust.Lathe(new Vector3(0.42f, 0f, 0f), q, 18, new Vector2(0f, 0f), new Vector2(0.135f, 0f), new Vector2(0.135f, 0.07f), new Vector2(0f, 0.05f));
            rust.Lathe(new Vector3(-0.44f, 0f, 0f), q, 18, new Vector2(0f, 0f), new Vector2(0.135f, 0f), new Vector2(0.135f, 0.07f), new Vector2(0f, 0.05f));
        }

        private static void Bamboo(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.62f, 0.72f, 0.30f), 0.3f);
            ProcMesh node = b.Of(new Color(0.46f, 0.52f, 0.20f), 0.25f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 off = new Vector3(0f, 0.05f * (i == 1 ? 1 : 0) - 0.04f, (i - 1) * 0.14f);
                Quaternion q = Quaternion.Euler(0f, 0f, 90f);
                m.Lathe(off + new Vector3(0.45f, 0f, 0f), q, 10, new Vector2(0f, 0f), new Vector2(0.065f, 0f), new Vector2(0.065f, 0.9f), new Vector2(0f, 0.9f));
                for (int k = 0; k < 4; k++)
                    node.Lathe(off + new Vector3(0.45f - 0.15f - k * 0.22f + i * 0.04f, 0f, 0f), q, 10, new Vector2(0f, 0f), new Vector2(0.077f, 0f), new Vector2(0.077f, 0.04f), new Vector2(0f, 0.03f));
            }
        }

        private static void Cloth(ProcMesh.Bank b, Color c)
        {
            ProcMesh m = b.Of(c, 0.1f);
            ProcMesh edge = b.Of(Color.Lerp(c, Color.black, 0.25f), 0.1f);
            for (int i = 0; i < 4; i++)
            {
                ProcMesh s = i % 2 == 0 ? m : edge;
                s.RoundBox(new Vector3(0.015f * (i - 1.5f), 0.05f * i, 0.01f * (i % 2)), new Vector3(0.62f - i * 0.02f, 0.05f, 0.44f), 0.02f, Quaternion.Euler(0f, (i - 1.5f) * 4f, 0f));
            }

            ProcMesh rope = b.Of(new Color(0.78f, 0.66f, 0.42f), 0.1f);
            rope.Tube(0.012f, 5, new Vector3(-0.08f, -0.03f, -0.26f), new Vector3(-0.08f, 0.22f, -0.26f), new Vector3(-0.08f, 0.22f, 0.26f), new Vector3(-0.08f, -0.03f, 0.26f), new Vector3(-0.08f, -0.03f, -0.26f));
        }

        private static void Sandbag(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.76f, 0.66f, 0.46f), 0.05f);
            m.Blob(new Vector3(-0.08f, 0.10f, 0f), new Vector3(0.30f, 0.12f, 0.17f), Quaternion.Euler(0f, 10f, 0f), 12, 8, 0.12f, 2);
            m.Blob(new Vector3(0.10f, 0.28f, 0.0f), new Vector3(0.28f, 0.12f, 0.16f), Quaternion.Euler(0f, -18f, 4f), 12, 8, 0.12f, 5);
            ProcMesh tie = b.Of(new Color(0.55f, 0.40f, 0.24f), 0.05f);
            tie.Box(new Vector3(0.36f, 0.30f, 0.0f), new Vector3(0.05f, 0.1f, 0.12f), Quaternion.Euler(0f, -18f, 20f));
        }

        private static void JerryCan(ProcMesh.Bank b, Color c)
        {
            ProcMesh m = b.Of(c, 0.5f, 0.2f);
            ProcMesh dark = b.Of(Color.Lerp(c, Color.black, 0.55f), 0.4f, 0.2f);
            m.RoundBox(Vector3.zero, new Vector3(0.36f, 0.46f, 0.16f), 0.03f);
            dark.Box(new Vector3(0f, 0f, -0.083f), new Vector3(0.22f, 0.025f, 0.012f), Quaternion.Euler(0f, 0f, 48f));
            dark.Box(new Vector3(0f, 0f, -0.083f), new Vector3(0.22f, 0.025f, 0.012f), Quaternion.Euler(0f, 0f, -48f));
            dark.Box(new Vector3(-0.06f, 0.26f, 0f), new Vector3(0.16f, 0.04f, 0.05f));
            dark.Tube(0.012f, 5, new Vector3(-0.14f, 0.23f, 0f), new Vector3(-0.14f, 0.30f, 0f), new Vector3(0.02f, 0.30f, 0f), new Vector3(0.02f, 0.23f, 0f));
            dark.Lathe(new Vector3(0.12f, 0.23f, 0f), Quaternion.Euler(0f, 0f, -30f), 10, new Vector2(0f, 0f), new Vector2(0.035f, 0f), new Vector2(0.035f, 0.09f), new Vector2(0.05f, 0.09f), new Vector2(0.05f, 0.11f), new Vector2(0f, 0.11f));
        }

        private static void ToolKit(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.88f, 0.42f, 0.12f), 0.45f, 0.1f);
            ProcMesh dark = b.Of(new Color(0.18f, 0.16f, 0.15f), 0.4f, 0.4f);
            m.RoundBox(Vector3.zero, new Vector3(0.52f, 0.22f, 0.28f), 0.025f);
            dark.Box(new Vector3(0f, 0.016f, 0f), new Vector3(0.53f, 0.016f, 0.29f));
            dark.Tube(0.016f, 6, new Vector3(-0.16f, 0.11f, 0f), new Vector3(-0.14f, 0.20f, 0f), new Vector3(0.14f, 0.20f, 0f), new Vector3(0.16f, 0.11f, 0f));
            foreach (float s in new[] { -1f, 1f }) dark.Box(new Vector3(s * 0.15f, 0.02f, -0.146f), new Vector3(0.06f, 0.06f, 0.02f));
            ProcMesh steel = b.Of(Steel, 0.6f, 0.9f);
            steel.Box(new Vector3(0f, 0.12f, -0.143f), new Vector3(0.10f, 0.03f, 0.012f));
        }

        private static void Hook(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.82f, 0.74f, 0.16f), 0.4f, 0.6f);
            var path = new System.Collections.Generic.List<Vector3>();
            path.Add(new Vector3(0f, 0.42f, 0f)); path.Add(new Vector3(0f, 0.30f, 0f)); path.Add(new Vector3(0f, 0.12f, 0f));
            for (int i = 0; i <= 14; i++)
            {
                float a = Mathf.Lerp(Mathf.PI * 0.5f, -Mathf.PI * 1.15f, i / 14f);
                path.Add(new Vector3(0.12f + Mathf.Cos(a) * 0.12f, 0.02f + Mathf.Sin(a) * 0.12f - 0.12f + 0.12f, 0f));
            }

            path.Add(new Vector3(0.06f, -0.18f, 0f));
            m.Tube(0.035f, 8, path.ToArray());
            ProcMesh steel = b.Of(Steel, 0.5f, 0.9f);
            steel.Tube(0.018f, 6, Circle(new Vector3(0f, 0.50f, 0f), Vector3.right, Vector3.up, 0.08f, 20));
        }

        private static void Wedge(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(Wood(new Color(0.9f, 0.72f, 0.5f)));
            float L = 0.5f, W = 0.2f, H = 0.14f;
            Vector3 a0 = new Vector3(-L / 2, 0, -W / 2), a1 = new Vector3(-L / 2, 0, W / 2), b0 = new Vector3(L / 2, 0, -W / 2), b1 = new Vector3(L / 2, 0, W / 2), c0 = new Vector3(L / 2, H, -W / 2), c1 = new Vector3(L / 2, H, W / 2);
            m.Quad(a0, a1, b1, b0, Vector3.down, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            m.Quad(b0, b1, c1, c0, Vector3.right, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            var n = new Vector3(-H, L, 0f).normalized;
            m.Quad(a0, a1, c1, c0, n, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            m.Quad(a0, b0, c0, c0, Vector3.back, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            m.Quad(a1, b1, c1, c1, Vector3.forward, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
        }

        private static void Bundle(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(Wood(new Color(0.95f, 0.78f, 0.55f)));
            ProcMesh dark = b.Of(Wood(new Color(0.7f, 0.55f, 0.4f)));
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                    ((row + col) % 2 == 0 ? m : dark).Box(new Vector3(0f, row * 0.055f, (col - 1) * 0.135f), new Vector3(1.3f - (row + col) * 0.02f, 0.05f, 0.125f));
            ProcMesh rope = b.Of(new Color(0.70f, 0.58f, 0.36f), 0.1f);
            foreach (float x in new[] { -0.4f, 0.4f })
                rope.Tube(0.016f, 5, new Vector3(x, -0.03f, -0.21f), new Vector3(x, 0.17f, -0.21f), new Vector3(x, 0.17f, 0.21f), new Vector3(x, -0.03f, 0.21f), new Vector3(x, -0.03f, -0.21f));
        }

        private static void BridgeKit(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.24f, 0.46f, 0.30f), 0.4f, 0.1f);
            ProcMesh wood = b.Of(Wood(new Color(0.9f, 0.74f, 0.52f)));
            ProcMesh dark = b.Of(new Color(0.15f, 0.2f, 0.17f), 0.4f, 0.4f);
            m.RoundBox(Vector3.zero, new Vector3(0.66f, 0.22f, 0.34f), 0.025f);
            dark.Box(new Vector3(0f, 0f, 0f), new Vector3(0.68f, 0.03f, 0.36f));
            for (int i = 0; i < 4; i++) wood.Box(new Vector3(-0.2f + i * 0.13f, 0.14f, 0f), new Vector3(0.1f, 0.05f, 0.5f));
            dark.Tube(0.015f, 5, new Vector3(-0.32f, 0.11f, -0.17f), new Vector3(-0.32f, 0.30f, -0.1f), new Vector3(0.32f, 0.30f, -0.1f), new Vector3(0.32f, 0.11f, -0.17f));
        }

        private static void Hammer(ProcMesh.Bank b)
        {
            ProcMesh wood = b.Of(Wood(new Color(0.85f, 0.62f, 0.4f)));
            ProcMesh head = b.Of(new Color(0.28f, 0.29f, 0.32f), 0.45f, 0.9f);
            wood.Lathe(new Vector3(-0.30f, 0f, 0f), Quaternion.Euler(0f, 0f, -90f), 10, new Vector2(0f, 0f), new Vector2(0.05f, 0f), new Vector2(0.04f, 0.5f), new Vector2(0.04f, 0.58f), new Vector2(0f, 0.58f));
            head.RoundBox(new Vector3(0.30f, 0f, 0f), new Vector3(0.12f, 0.16f, 0.12f), 0.015f);
            head.Box(new Vector3(0.33f, 0f, 0f), new Vector3(0.07f, 0.13f, 0.11f));
            head.Lathe(new Vector3(0.26f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), 10, new Vector2(0f, 0f), new Vector2(0.035f, 0f), new Vector2(0.035f, -0.1f), new Vector2(0f, -0.1f));
            head.Box(new Vector3(0.20f, 0f, 0f), new Vector3(0.14f, 0.09f, 0.09f));
        }

        private static void Pulley(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.70f, 0.60f, 0.38f), 0.45f, 0.8f);
            ProcMesh frame = b.Of(new Color(0.34f, 0.35f, 0.38f), 0.4f, 0.8f);
            Quaternion toZ = Quaternion.Euler(90f, 0f, 0f);
            m.Lathe(new Vector3(0f, 0f, -0.03f), toZ, 24, new Vector2(0f, 0f), new Vector2(0.15f, 0f), new Vector2(0.15f, 0.015f), new Vector2(0.12f, 0.03f), new Vector2(0.15f, 0.045f), new Vector2(0.15f, 0.06f), new Vector2(0f, 0.06f));
            frame.Box(new Vector3(0f, 0.01f, -0.055f), new Vector3(0.34f, 0.36f, 0.02f));
            frame.Box(new Vector3(0f, 0.01f, 0.055f), new Vector3(0.34f, 0.36f, 0.02f));
            frame.Tube(0.018f, 6, new Vector3(0f, 0.18f, 0f), new Vector3(0f, 0.26f, 0f));
            frame.Tube(0.016f, 6, Circle(new Vector3(0f, 0.31f, 0f), Vector3.right, Vector3.up, 0.05f, 16));
        }

        private static void Battery(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.20f, 0.24f, 0.28f), 0.4f, 0.1f);
            ProcMesh lead = b.Of(new Color(0.65f, 0.66f, 0.7f), 0.5f, 0.9f);
            ProcMesh label = b.Of(new Color(0.95f, 0.78f, 0.16f), 0.3f);
            m.RoundBox(Vector3.zero, new Vector3(0.34f, 0.2f, 0.18f), 0.02f);
            lead.Lathe(new Vector3(-0.1f, 0.1f, 0f), Quaternion.identity, 8, new Vector2(0f, 0f), new Vector2(0.03f, 0f), new Vector2(0.03f, 0.04f), new Vector2(0f, 0.04f));
            lead.Lathe(new Vector3(0.1f, 0.1f, 0f), Quaternion.identity, 8, new Vector2(0f, 0f), new Vector2(0.03f, 0f), new Vector2(0.03f, 0.04f), new Vector2(0f, 0.04f));
            label.Box(new Vector3(0f, 0.02f, -0.092f), new Vector3(0.26f, 0.08f, 0.008f));
            label.Box(new Vector3(0.0f, 0.02f, -0.098f), new Vector3(0.03f, 0.075f, 0.006f), Quaternion.Euler(0f, 0f, 25f));
        }

        private static void FirstAid(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.92f, 0.92f, 0.90f), 0.4f);
            ProcMesh red = b.Of(new Color(0.82f, 0.12f, 0.12f), 0.35f);
            ProcMesh grey = b.Of(new Color(0.45f, 0.46f, 0.48f), 0.4f, 0.5f);
            m.RoundBox(Vector3.zero, new Vector3(0.42f, 0.30f, 0.14f), 0.03f);
            red.Box(new Vector3(0f, 0f, -0.074f), new Vector3(0.16f, 0.05f, 0.012f));
            red.Box(new Vector3(0f, 0f, -0.074f), new Vector3(0.05f, 0.16f, 0.012f));
            grey.Tube(0.012f, 6, new Vector3(-0.10f, 0.14f, 0f), new Vector3(-0.08f, 0.21f, 0f), new Vector3(0.08f, 0.21f, 0f), new Vector3(0.10f, 0.14f, 0f));
            grey.Box(new Vector3(0f, 0.0f, 0f), new Vector3(0.43f, 0.012f, 0.145f));
        }

        private static void Banana(ProcMesh.Bank b)
        {
            ProcMesh m = b.Of(new Color(0.97f, 0.82f, 0.20f), 0.3f);
            ProcMesh tip = b.Of(new Color(0.30f, 0.22f, 0.10f), 0.2f);
            for (int k = 0; k < 3; k++)
            {
                const int n = 14;
                var p = new Vector3[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.Lerp(-0.9f, 0.9f, i / (float)n);
                    p[i] = new Vector3(Mathf.Sin(a) * 0.36f, (1f - Mathf.Cos(a)) * -0.36f + 0.14f, (k - 1) * 0.07f - Mathf.Abs(Mathf.Sin(a)) * 0.0f);
                }

                m.Tube(0.042f, 7, p);
                tip.Tube(0.03f, 6, p[0], p[0] + (p[0] - p[1]).normalized * 0.04f);
                tip.Tube(0.028f, 6, p[n], p[n] + (p[n] - p[n - 1]).normalized * 0.03f);
            }
        }

        private static void Lantern(ProcMesh.Bank b)
        {
            ProcMesh frame = b.Of(new Color(0.22f, 0.20f, 0.18f), 0.4f, 0.6f);
            ProcMesh glass = b.Of(new Color(1f, 0.82f, 0.38f), 0.9f);
            frame.Lathe(new Vector3(0f, 0f, 0f), Quaternion.identity, 14, new Vector2(0f, 0f), new Vector2(0.11f, 0f), new Vector2(0.11f, 0.04f), new Vector2(0.09f, 0.05f), new Vector2(0f, 0.05f));
            glass.Lathe(new Vector3(0f, 0.05f, 0f), Quaternion.identity, 14, new Vector2(0f, 0f), new Vector2(0.085f, 0f), new Vector2(0.095f, 0.10f), new Vector2(0.085f, 0.20f), new Vector2(0f, 0.20f));
            frame.Lathe(new Vector3(0f, 0.25f, 0f), Quaternion.identity, 14, new Vector2(0f, 0f), new Vector2(0.09f, 0f), new Vector2(0.11f, 0.02f), new Vector2(0.04f, 0.09f), new Vector2(0.03f, 0.11f), new Vector2(0f, 0.11f));
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.78f;
                frame.Tube(0.007f, 5, new Vector3(Mathf.Cos(a) * 0.095f, 0.05f, Mathf.Sin(a) * 0.095f), new Vector3(Mathf.Cos(a) * 0.10f, 0.15f, Mathf.Sin(a) * 0.10f), new Vector3(Mathf.Cos(a) * 0.09f, 0.25f, Mathf.Sin(a) * 0.09f));
            }

            var h = new Vector3[13];
            for (int i = 0; i <= 12; i++) { float a = Mathf.Lerp(Mathf.PI, 0f, i / 12f); h[i] = new Vector3(Mathf.Cos(a) * 0.10f, 0.33f + Mathf.Sin(a) * 0.09f, 0f); }
            frame.Tube(0.008f, 5, h);
        }
    }
}
