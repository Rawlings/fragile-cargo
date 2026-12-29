using System;
using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Code-built art for the loose physics props (log, barrel, plank): lathe/box meshes plus baked procedural bark, rust and weathered-wood
    /// textures, all built at runtime and cached per kind (every instance shares one mesh and a few materials), so no binaries are committed and
    /// the colliders are untouched. Visual only. Added to the prop prefabs by GameSceneBuilder; the meshes sit under the prefab's Graphics child.
    /// </summary>
    public sealed class PropArt : MonoBehaviour
    {
        public enum PropKind { Log, Barrel, Plank, Boulder }

        [SerializeField] private PropKind _kind;
        [SerializeField] private Vector3 _size = Vector3.one; // log: (diameter, diameter, length); barrel: (diameter, height, diameter); plank: collider size

        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Meshes.Clear(); Textures.Clear(); Materials.Clear(); }

        public void Configure(PropKind kind, Vector3 size) { _kind = kind; _size = size; }

        private void Awake()
        {
            Transform parent = transform.Find("Graphics");
            if (parent == null) parent = transform;
            Vector3 p = transform.position;
            int variant = Mathf.Abs(Mathf.FloorToInt(ArtShapes.Hash01(Mathf.RoundToInt(p.x * 3f), Mathf.RoundToInt(p.z * 3f), 77) * 3f)) % 3;
            Mesh mesh; Material[] mats; Vector3 scale = Vector3.one;
            switch (_kind)
            {
                case PropKind.Log: mesh = LogMesh(_size, variant); mats = new[] { BarkMat(variant), EndMat() }; break;
                case PropKind.Barrel: mesh = BarrelMesh(_size); mats = new[] { BarrelMat(variant), SteelMat() }; break;
                case PropKind.Boulder: mesh = BoulderMesh(_size, variant); mats = new[] { BoulderMat(variant) }; break;
                default: mesh = PlankMesh(_size); mats = new[] { PlankMat(_size) }; scale = _size; break; // unit mesh: Plank.Break reuses it scaled to each half's collider
            }
            var go = new GameObject("Mesh");
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        // ------------------------------------------------------------------ materials

        private static Material Lit(string key, Texture2D tex, Color tint, float smooth, float metal)
        {
            if (Materials.TryGetValue(key, out Material m) && m != null) return m;
            m = ArtMaterials.Textured(tex, tint, smooth, metal);
            if (m != null) Materials[key] = m;
            return m;
        }

        private static Material BarkMat(int v) => Lit("bark" + v, BarkTex(), new[] { Color.white, new Color(0.82f, 0.74f, 0.66f), new Color(0.66f, 0.6f, 0.56f) }[v % 3], 0.04f, 0f);
        private static Material EndMat() => Lit("end", EndTex(), Color.white, 0.1f, 0f);
        private static Material BarrelMat(int v)
        {
            Color[] tints = { new Color(0.62f, 0.72f, 0.78f), new Color(0.72f, 0.74f, 0.5f), new Color(0.85f, 0.55f, 0.42f) };
            return Lit("barrel" + v, BarrelTex(), tints[v % 3], 0.3f, 0.25f);
        }
        private static Material BoulderMat(int v) => Lit("boulder" + v, null, new[] { new Color(0.52f, 0.29f, 0.19f), new Color(0.60f, 0.36f, 0.24f), new Color(0.44f, 0.24f, 0.16f) }[v % 3], 0.05f, 0f);

        /// <summary>Lumpy red-rock boulder (the canyon rockfall): a noise-displaced UV sphere flattened a little, radius = size.x * 0.5 (collider is a sphere of the same radius).</summary>
        private static Mesh BoulderMesh(Vector3 size, int variant) => Cached("boulder" + size + variant, () =>
        {
            const int lon = 9, lat = 6;
            float R = size.x * 0.5f;
            var g = new Vector3[(lon + 1) * (lat + 1)];
            for (int j = 0; j <= lat; j++)
                for (int i = 0; i <= lon; i++)
                {
                    float a = i / (float)lon * Mathf.PI * 2f, b = j / (float)lat * Mathf.PI;
                    int ii = i % lon;
                    float n = 1f + 0.22f * (ArtShapes.Hash01(ii, j, 91 + variant) - 0.5f) * 2f;
                    if (j == 0 || j == lat) n = 1f;
                    g[j * (lon + 1) + i] = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b) * 0.9f, Mathf.Sin(a) * Mathf.Sin(b)) * (R * n);
                }

            // unshared vertices per triangle: flat facets, the same chiselled look as the Blender canyon kit
            var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>(); var uv = new System.Collections.Generic.List<Vector2>();
            void Tri(Vector3 p0, Vector3 p1, Vector3 p2) { int k = v.Count; v.Add(p0); v.Add(p1); v.Add(p2); uv.Add(new Vector2(p0.x, p0.z)); uv.Add(new Vector2(p1.x, p1.z)); uv.Add(new Vector2(p2.x, p2.z)); t.Add(k); t.Add(k + 1); t.Add(k + 2); }
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a0 = j * (lon + 1) + i, a1 = a0 + 1, b0 = a0 + lon + 1, b1 = b0 + 1;
                    Tri(g[a0], g[b0], g[a1]); Tri(g[a1], g[b0], g[b1]);
                }

            var m = new Mesh { name = "Boulder" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        });

        private static Material SteelMat() => Lit("steel", null, new Color(0.22f, 0.22f, 0.22f), 0.4f, 0.5f);
        private static Material PlankMat(Vector3 s) => Lit("plank" + s.x.ToString("F2") + "_" + s.z.ToString("F2"), PlankTex(s), Color.white, 0.06f, 0f);

        // ------------------------------------------------------------------ textures

        private static float Fbm(float u, float v, int seed, int cells = 4)
        {
            float a = 0.5f, sum = 0f, norm = 0f;
            for (int o = 0; o < 4; o++) { sum += a * ArtShapes.TileableNoise(u, v, cells, seed + o * 17); norm += a; a *= 0.5f; cells *= 2; }
            return sum / norm;
        }

        private static Texture2D Bake(string key, int w, int h, Func<float, float, Color> f, bool clamp)
        {
            if (Textures.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Prop " + key, wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(true);
            Textures[key] = t;
            return t;
        }

        private static float Wrap(float d) { d = Mathf.Abs(d); return d > 0.5f ? 1f - d : d; }

        /// <summary>Anisotropic tileable value noise: nu cells round the trunk, nv cells along one tile.</summary>
        private static float Aniso(float u, float v, int nu, int nv, int seed)
        {
            float x = u * nu, y = v * nv;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int x0 = ((ix % nu) + nu) % nu, x1 = (x0 + 1) % nu, y0 = ((iy % nv) + nv) % nv, y1 = (y0 + 1) % nv;
            float a = Mathf.Lerp(ArtShapes.Hash01(x0, y0, seed), ArtShapes.Hash01(x1, y0, seed), fx);
            float b = Mathf.Lerp(ArtShapes.Hash01(x0, y1, seed), ArtShapes.Hash01(x1, y1, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        /// <summary>Tileable bark: deep furrows running ALONG the trunk (u = round it, once; v = along, 2.6 m per tile), dark crevices, pale ridge tops, a few scarred knots. Brown, only a hint of moss.</summary>
        private static Texture2D BarkTex() => Bake("bark2", 256, 256, (u, v) =>
        {
            float f1 = Aniso(u, v, 16, 3, 11), f2 = Aniso(u, v, 32, 6, 23), f3 = Aniso(u, v, 64, 12, 37), br = Aniso(u, v, 6, 24, 5); // long thin cells = along-trunk streaks
            float furrow = Mathf.Clamp01(f1 * 0.5f + f2 * 0.3f + f3 * 0.2f);
            float crevice = Mathf.SmoothStep(0.55f, 0.28f, furrow); // dark in the low spots
            var dark = new Color(0.10f, 0.065f, 0.045f); var mid = new Color(0.34f, 0.22f, 0.14f); var light = new Color(0.55f, 0.42f, 0.30f);
            Color c = Color.Lerp(mid, light, Mathf.SmoothStep(0.5f, 0.85f, furrow));
            c = Color.Lerp(c, dark, crevice * 0.85f);
            c *= 0.85f + 0.3f * br; // slow cross-banding of the plates
            float[,] knots = { { 0.25f, 0.3f, 0.06f }, { 0.72f, 0.66f, 0.05f }, { 0.48f, 0.9f, 0.045f } };
            for (int i = 0; i < 3; i++)
            {
                float du = Wrap(u - knots[i, 0]) * 2.64f, dv = Wrap(v - knots[i, 1]) * 2.64f;
                float r = Mathf.Sqrt(du * du + dv * dv * 0.7f) / knots[i, 2];
                if (r < 2.4f) c = Color.Lerp(c, dark, Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(r - 1.5f) / 0.9f) * 0.9f);
                if (r < 0.9f) c = Color.Lerp(c, new Color(0.45f, 0.31f, 0.18f), 0.7f);
            }
            float moss = Mathf.SmoothStep(0.72f, 0.9f, Aniso(u, v, 5, 4, 41)) * 0.28f;
            c = Color.Lerp(c, new Color(0.24f, 0.30f, 0.13f), moss * (1f - furrow));
            c.a = 1f;
            return c;
        }, false);

        /// <summary>Lighter cut end grain: growth rings, dark heart, radial cracks and a bark rim.</summary>
        private static Texture2D EndTex() => Bake("logend", 128, 128, (u, v) =>
        {
            float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y), ang = Mathf.Atan2(y, x);
            float n = Fbm(u, v, 5, 4);
            float rings = 0.5f + 0.5f * Mathf.Sin(d * 30f + n * 3.5f);
            Color wood = Color.Lerp(new Color(0.60f, 0.43f, 0.26f), new Color(0.80f, 0.63f, 0.42f), rings * 0.8f + 0.1f);
            wood = Color.Lerp(wood, new Color(0.45f, 0.28f, 0.16f), Mathf.SmoothStep(0.3f, 0f, d) * 0.7f);
            float crack = Mathf.Abs(Mathf.Sin(ang * 3f + n * 1.5f));
            if (crack < 0.035f && d > 0.12f && d < 0.9f) wood *= 0.55f;
            Color bark = new Color(0.2f, 0.13f, 0.08f);
            float rim = Mathf.SmoothStep(0.86f, 0.93f, d);
            Color c = Color.Lerp(wood, bark, rim);
            if (d > 0.97f) c = bark * 0.8f;
            c.a = 1f;
            return c;
        }, true);

        /// <summary>Near-neutral painted drum: rust patches and drips, dented blotches, dark steel hoop bands (u round, v = height 0..1; hoops at 0.08/0.24/0.76/0.92).</summary>
        private static Texture2D BarrelTex() => Bake("barrel", 128, 256, (u, v) =>
        {
            float n = Fbm(u, v, 13, 4), fine = Fbm(u, v, 29, 16);
            Color c = Color.white * (0.78f + 0.22f * n);
            float rust = Mathf.SmoothStep(0.5f, 0.72f, Fbm(u, v, 3, 3));
            float drip = ArtShapes.Hash01(Mathf.FloorToInt(u * 40f), 5, 3) > 0.8f ? Mathf.Clamp01(1.2f - Mathf.Abs(v - 0.6f) * 1.4f) * 0.7f : 0f;
            c = Color.Lerp(c, new Color(0.50f, 0.27f, 0.13f) * (0.8f + 0.5f * fine), Mathf.Clamp01(rust * 0.9f + drip * 0.5f));
            float[,] dents = { { 0.2f, 0.5f }, { 0.65f, 0.38f }, { 0.88f, 0.62f } };
            for (int i = 0; i < 3; i++)
            {
                float du = Wrap(u - dents[i, 0]) * 4f, dv = (v - dents[i, 1]) * 2.2f;
                float dd = Mathf.Sqrt(du * du + dv * dv);
                if (dd < 0.35f) c *= 1f + 0.3f * (dv > 0 ? -1f : 1f) * (0.35f - dd) / 0.35f;
            }
            foreach (float hv in new[] { 0.08f, 0.24f, 0.76f, 0.92f })
            {
                float hd = Mathf.Abs(v - hv);
                if (hd < 0.032f) c = Color.Lerp(c, new Color(0.30f, 0.29f, 0.28f) * (0.8f + 0.4f * fine), 0.92f);
                else if (hd < 0.05f) c *= 0.8f;
                if (hd < 0.04f && rust > 0.4f) c = Color.Lerp(c, new Color(0.42f, 0.22f, 0.1f), 0.5f);
            }
            c.a = 1f;
            return c;
        }, false);

        /// <summary>One weathered plank, mapped once over its whole face (u across, v along): grey-brown grain, knots, split lines, nail heads near both ends.</summary>
        private static Texture2D PlankTex(Vector3 size)
        {
            float w = Mathf.Max(0.1f, size.x), l = Mathf.Max(0.5f, size.z);
            string key = "planktex" + w.ToString("F2") + "_" + l.ToString("F2");
            return Bake(key, 128, 512, (u, v) =>
            {
                float warp = Fbm(u, v, 7, 3);
                float grain = 0.5f + 0.5f * Mathf.Sin((u * 9f + warp * 2.8f) * Mathf.PI * 2f);
                float fine = Fbm(u, v * 0.3f, 17, 16);
                float k = 0.62f + 0.22f * grain + 0.14f * fine;
                Color c = new Color(0.66f * k, 0.49f * k, 0.33f * k);
                float grey = Mathf.SmoothStep(0.45f, 0.7f, Fbm(u, v, 31, 3));
                c = Color.Lerp(c, new Color(0.46f, 0.43f, 0.39f) * (0.8f + 0.3f * fine), grey * 0.6f);
                float edge = Mathf.Min(u, 1f - u);
                c *= 0.8f + 0.2f * Mathf.SmoothStep(0f, 0.12f, edge);
                float[,] knots = { { 0.3f, 0.28f }, { 0.68f, 0.71f } };
                for (int i = 0; i < 2; i++)
                {
                    float du = (u - knots[i, 0]) * w, dv = (v - knots[i, 1]) * l;
                    float r = Mathf.Sqrt(du * du + dv * dv) / 0.035f;
                    if (r < 1.8f) c = Color.Lerp(c, new Color(0.22f, 0.15f, 0.10f), Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(r - 1.1f) / 0.8f) * 0.8f);
                }
                if (Fbm(u * 1f, v, 51, 12) > 0.66f && Mathf.Abs(u - 0.5f) < 0.5f && Fbm(u, v, 57, 5) > 0.55f) c *= 0.7f; // end splits / cracks
                float zm = v * l, xm = u * w;
                foreach (float nz in new[] { 0.14f, l - 0.14f })
                    foreach (float nx in new[] { w * 0.27f, w * 0.73f })
                    {
                        float nd = Mathf.Sqrt((xm - nx) * (xm - nx) + (zm - nz) * (zm - nz));
                        if (nd < 0.022f) c = Color.Lerp(new Color(0.17f, 0.15f, 0.14f), new Color(0.38f, 0.30f, 0.24f), Mathf.Clamp01((nd - 0.01f) * 70f)) * (nd < 0.007f ? 1.5f : 1f);
                        else if (nd < 0.04f) c = Color.Lerp(c, new Color(0.35f, 0.22f, 0.12f), 0.4f * (1f - (nd - 0.022f) / 0.018f)); // rust bleed
                    }
                c.a = 1f;
                return c;
            }, false);
        }

        // ------------------------------------------------------------------ mesh builder

        private sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> A = new List<int>(), B = new List<int>();

            public int Vert(Vector3 p, Vector3 n, Vector2 uv) { V.Add(p); N.Add(n.normalized); UV.Add(uv); return V.Count - 1; }
            public void Quad(List<int> t, int a, int b, int c, int d) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }

            public Mesh ToMesh(string name, int subs)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, UV);
                m.subMeshCount = subs;
                m.SetTriangles(A, 0);
                if (subs > 1) m.SetTriangles(B, 1);
                m.RecalculateBounds();
                return m;
            }
        }

        private static Mesh Cached(string key, Func<Mesh> make)
        {
            if (Meshes.TryGetValue(key, out Mesh m) && m != null) return m;
            m = make();
            Meshes[key] = m;
            return m;
        }

        /// <summary>A felled trunk along Z: tapered (thick butt, thinner top), flared butt, gentle bend and lumpy radius, chamfered ring-textured cut ends (submesh 1) and several knots with branch stubs. Variant picks girth, taper and stub layout.</summary>
        private static Mesh LogMesh(Vector3 size, int variant) => Cached("log2" + size + variant, () =>
        {
            float[] girth = { 1.0f, 0.86f, 0.74f }, taper = { 0.2f, 0.28f, 0.12f };
            float R = size.x * 0.5f * girth[variant % 3], L = size.z * (variant == 1 ? 0.96f : variant == 2 ? 0.9f : 1f), half = L * 0.5f;
            const int seg = 28; const int rows = 36;
            var mb = new MB();
            float seed = variant * 2.1f;
            float vOff = variant * 0.31f, uOff = variant * 0.17f;
            float bendX = 0.035f * (variant - 1), bendY = 0.025f;
            float tp = taper[variant % 3];
            float RadiusAt(float t, float th, float z)
            {
                float edge = Mathf.Min(t, 1f - t) * L;
                float chamfer = 1f - 0.07f * Mathf.Clamp01(1f - edge / 0.1f);
                float flare = 1f + 0.12f * Mathf.Clamp01(1f - t / 0.08f) * Mathf.Clamp01(1f - t / 0.08f); // butt swell
                float bumps = 1f + 0.035f * Mathf.Sin(3f * th + z * 0.9f + seed) + 0.025f * Mathf.Sin(5f * th - z * 1.9f + seed * 2f) + 0.02f * Mathf.Sin(z * 2.3f + th + seed);
                return R * Mathf.Lerp(1f, 1f - tp, t) * flare * chamfer * bumps;
            }
            Vector3 Centre(float t) => new Vector3(bendX * Mathf.Sin(t * Mathf.PI) * L * 0.5f, bendY * Mathf.Sin(t * Mathf.PI) * L * 0.5f, 0f);
            int[,] idx = new int[rows + 1, seg + 1];
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows, z = -half + t * L;
                for (int s = 0; s <= seg; s++)
                {
                    float th = s / (float)seg * Mathf.PI * 2f;
                    float rad = RadiusAt(t, th, z);
                    var n = new Vector3(Mathf.Cos(th), Mathf.Sin(th), tp * R / L);
                    idx[r, s] = mb.Vert(Centre(t) + new Vector3(Mathf.Cos(th) * rad, Mathf.Sin(th) * rad, z), n, new Vector2(s / (float)seg + uOff, z / (R * 2f * Mathf.PI) + vOff));
                }
            }
            for (int r = 0; r < rows; r++)
                for (int s = 0; s < seg; s++) mb.Quad(mb.A, idx[r, s], idx[r, s + 1], idx[r + 1, s + 1], idx[r + 1, s]);
            // end caps (fan around a centre vertex), planar UVs
            for (int end = 0; end < 2; end++)
            {
                float t = end; float z = end == 0 ? -half : half; float nz = end == 0 ? -1f : 1f;
                int c = mb.Vert(Centre(t) + new Vector3(0f, 0f, z), new Vector3(0f, 0f, nz), new Vector2(0.5f, 0.5f));
                int[] ring = new int[seg + 1];
                float capR = RadiusAt(t, 0f, z) * 0.95f;
                for (int s = 0; s <= seg; s++)
                {
                    float th = s / (float)seg * Mathf.PI * 2f;
                    float rad = RadiusAt(t, th, z) * 0.95f;
                    ring[s] = mb.Vert(Centre(t) + new Vector3(Mathf.Cos(th) * rad, Mathf.Sin(th) * rad, z), new Vector3(0f, 0f, nz), new Vector2(0.5f + 0.5f * Mathf.Cos(th) * rad / (capR * 1.06f) * (end == 0 ? -1f : 1f), 0.5f + 0.5f * Mathf.Sin(th) * rad / (capR * 1.06f)));
                }
                for (int s = 0; s < seg; s++)
                {
                    if (end == 1) { mb.B.Add(c); mb.B.Add(ring[s]); mb.B.Add(ring[s + 1]); }
                    else { mb.B.Add(c); mb.B.Add(ring[s + 1]); mb.B.Add(ring[s]); }
                }
            }
            // knots with branch stubs (root on the surface at fraction t along, angle round the trunk)
            float[,] stubs = variant == 0 ? new float[,] { { 0.18f, 30f, 0.07f }, { 0.34f, 200f, 0.05f }, { 0.55f, 120f, 0.06f }, { 0.78f, 300f, 0.045f }, { 0.9f, 60f, 0.035f } }
                           : variant == 1 ? new float[,] { { 0.25f, 80f, 0.06f }, { 0.48f, 250f, 0.07f }, { 0.7f, 10f, 0.04f } }
                           : new float[,] { { 0.3f, 160f, 0.05f }, { 0.6f, 330f, 0.055f }, { 0.82f, 100f, 0.035f }, { 0.12f, 240f, 0.04f } };
            for (int i = 0; i < stubs.GetLength(0); i++)
            {
                float t = stubs[i, 0], th = stubs[i, 1] * Mathf.Deg2Rad, z = -half + t * L;
                float rad = RadiusAt(t, th, z);
                Vector3 radial = new Vector3(Mathf.Cos(th), Mathf.Sin(th), 0f);
                Vector3 dir = (radial + new Vector3(0f, 0f, 0.55f)).normalized; // branches sweep toward the top end
                AddStub(mb, Centre(t) + radial * rad * 0.96f + new Vector3(0f, 0f, z), dir, stubs[i, 2], 0.14f + stubs[i, 2] * 4.5f);
            }
            return mb.ToMesh("PropArt Log", 2);
        });

        private static void AddStub(MB mb, Vector3 root, Vector3 dir, float r, float len)
        {
            dir.Normalize();
            Vector3 a = Vector3.Cross(dir, Vector3.up); if (a.sqrMagnitude < 1e-3f) a = Vector3.right;
            a.Normalize(); Vector3 b = Vector3.Cross(dir, a);
            const int seg = 7;
            int[] lo = new int[seg + 1], hi = new int[seg + 1];
            for (int s = 0; s <= seg; s++)
            {
                float th = s / (float)seg * Mathf.PI * 2f;
                Vector3 n = a * Mathf.Cos(th) + b * Mathf.Sin(th);
                lo[s] = mb.Vert(root - dir * 0.05f + n * r * 1.25f, n, new Vector2(s / (float)seg * 0.15f + 0.25f, 0.3f));
                hi[s] = mb.Vert(root + dir * len + n * r, n, new Vector2(s / (float)seg * 0.15f + 0.25f, 0.34f));
            }
            for (int s = 0; s < seg; s++) mb.Quad(mb.A, lo[s], hi[s], hi[s + 1], lo[s + 1]);
            int c = mb.Vert(root + dir * len, dir, new Vector2(0.5f, 0.5f));
            int[] tip = new int[seg + 1];
            for (int s = 0; s <= seg; s++)
            {
                float th = s / (float)seg * Mathf.PI * 2f;
                tip[s] = mb.Vert(root + dir * len + (a * Mathf.Cos(th) + b * Mathf.Sin(th)) * r, dir, new Vector2(0.5f + 0.4f * Mathf.Cos(th), 0.5f + 0.4f * Mathf.Sin(th)));
            }
            for (int s = 0; s < seg; s++) { mb.B.Add(c); mb.B.Add(tip[s + 1]); mb.B.Add(tip[s]); }
        }

        /// <summary>A lathe-turned steel drum (bulged body, four raised hoops, rolled rim). Submesh 0 = body (rust texture), submesh 1 = lids.</summary>
        private static Mesh BarrelMesh(Vector3 size) => Cached("barrel" + size, () =>
        {
            float H = size.y, R = size.x * 0.5f;
            const int seg = 20, rows = 36;
            var mb = new MB();
            float Rad(float y)
            {
                float f = y / H;
                float r = R * (0.9f + 0.1f * Mathf.Sin(f * Mathf.PI));
                foreach (float hv in new[] { 0.08f, 0.24f, 0.76f, 0.92f }) { float d = Mathf.Abs(f - hv); if (d < 0.032f) r += R * 0.055f * Mathf.SmoothStep(0.032f, 0.015f, d); }
                if (f < 0.02f) r -= R * 0.08f * (1f - f / 0.02f);
                if (f > 0.98f) r -= R * 0.08f * ((f - 0.98f) / 0.02f);
                return r;
            }
            int[,] idx = new int[rows + 1, seg + 1];
            for (int i = 0; i <= rows; i++)
            {
                float y = i / (float)rows * H;
                float dr = (Rad(Mathf.Min(H, y + 0.004f)) - Rad(Mathf.Max(0f, y - 0.004f))) / 0.008f;
                for (int s = 0; s <= seg; s++)
                {
                    float th = s / (float)seg * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Cos(th), -dr, Mathf.Sin(th));
                    float r = Rad(y);
                    idx[i, s] = mb.Vert(new Vector3(Mathf.Cos(th) * r, y - H * 0.5f, Mathf.Sin(th) * r), n, new Vector2(s / (float)seg, y / H));
                }
            }
            for (int i = 0; i < rows; i++)
                for (int s = 0; s < seg; s++) mb.Quad(mb.A, idx[i, s], idx[i + 1, s], idx[i + 1, s + 1], idx[i, s + 1]);
            // lids: top recessed 2 cm with a bung, bottom flat
            for (int end = 0; end < 2; end++)
            {
                float y = end == 0 ? -H * 0.5f : H * 0.5f - 0.02f; float ny = end == 0 ? -1f : 1f;
                float r = R * 0.86f;
                int c = mb.Vert(new Vector3(0f, y, 0f), new Vector3(0f, ny, 0f), new Vector2(0.5f, 0.5f));
                int[] ring = new int[seg + 1];
                for (int s = 0; s <= seg; s++)
                {
                    float th = s / (float)seg * Mathf.PI * 2f;
                    ring[s] = mb.Vert(new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r), new Vector3(0f, ny, 0f), new Vector2(0.5f + 0.5f * Mathf.Cos(th), 0.5f + 0.5f * Mathf.Sin(th)));
                }
                for (int s = 0; s < seg; s++)
                {
                    if (end == 1) { mb.B.Add(c); mb.B.Add(ring[s + 1]); mb.B.Add(ring[s]); }
                    else { mb.B.Add(c); mb.B.Add(ring[s]); mb.B.Add(ring[s + 1]); }
                }
            }
            // recessed top wall (connects the rim to the lid)
            float yt = H * 0.5f - 0.02f, rt = R * 0.86f, rr = Rad(H * 0.98f) * 0.99f;
            int[] top = new int[seg + 1], rim = new int[seg + 1];
            for (int s = 0; s <= seg; s++)
            {
                float th = s / (float)seg * Mathf.PI * 2f;
                var n = new Vector3(-Mathf.Cos(th), 0.3f, -Mathf.Sin(th));
                top[s] = mb.Vert(new Vector3(Mathf.Cos(th) * rt, yt, Mathf.Sin(th) * rt), n, new Vector2(s / (float)seg, 0.5f));
                rim[s] = mb.Vert(new Vector3(Mathf.Cos(th) * rr, H * 0.5f * 0.98f + 0.01f, Mathf.Sin(th) * rr), n, new Vector2(s / (float)seg, 0.5f));
            }
            for (int s = 0; s < seg; s++) mb.Quad(mb.B, top[s], top[s + 1], rim[s + 1], rim[s]);
            return mb.ToMesh("PropArt Barrel", 2);
        });

        /// <summary>A plank as a unit cube mesh (scaled by the collider size at the prefab): UVs map the whole top face once, sides/ends reuse the texture edge.</summary>
        private static Mesh PlankMesh(Vector3 size) => Cached("plank" + size, () =>
        {
            var mb = new MB();
            Vector3 s = new Vector3(Mathf.Max(size.x, 0.05f), Mathf.Max(size.y, 0.01f), Mathf.Max(size.z, 0.05f));
            float bev = Mathf.Min(0.012f, s.y * 0.3f);
            // unit space [-0.5, 0.5]; a top bevel on the two long edges (metres converted into unit space per axis)
            float bx = bev / s.x, by = bev / s.y;
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Vector3 nn = new Vector3(nrm.x / s.x, nrm.y / s.y, nrm.z / s.z).normalized;
                mb.Quad(mb.A, mb.Vert(a, nn, ua), mb.Vert(b, nn, ub), mb.Vert(c, nn, uc), mb.Vert(d, nn, ud));
            }
            float hx = 0.5f, hy = 0.5f, hz = 0.5f;
            // top (between the bevels), v along Z
            Face(new Vector3(-hx + bx, hy, -hz), new Vector3(-hx + bx, hy, hz), new Vector3(hx - bx, hy, hz), new Vector3(hx - bx, hy, -hz), Vector3.up,
                new Vector2(bx, 0f), new Vector2(bx, 1f), new Vector2(1f - bx, 1f), new Vector2(1f - bx, 0f));
            Face(new Vector3(-hx, hy - by, -hz), new Vector3(-hx, hy - by, hz), new Vector3(-hx + bx, hy, hz), new Vector3(-hx + bx, hy, -hz), new Vector3(-1f, 1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(bx, 1f), new Vector2(bx, 0f));
            Face(new Vector3(hx - bx, hy, -hz), new Vector3(hx - bx, hy, hz), new Vector3(hx, hy - by, hz), new Vector3(hx, hy - by, -hz), new Vector3(1f, 1f, 0f),
                new Vector2(1f - bx, 0f), new Vector2(1f - bx, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));
            // bottom
            Face(new Vector3(-hx, -hy, hz), new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz), new Vector3(hx, -hy, hz), Vector3.down,
                new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f));
            // long sides: a thin strip near the edge so the grain continues
            Face(new Vector3(-hx, -hy, hz), new Vector3(-hx, hy - by, hz), new Vector3(-hx, hy - by, -hz), new Vector3(-hx, -hy, -hz), Vector3.left,
                new Vector2(0.03f, 1f), new Vector2(0.06f, 1f), new Vector2(0.06f, 0f), new Vector2(0.03f, 0f));
            Face(new Vector3(hx, -hy, -hz), new Vector3(hx, hy - by, -hz), new Vector3(hx, hy - by, hz), new Vector3(hx, -hy, hz), Vector3.right,
                new Vector2(0.94f, 0f), new Vector2(0.97f, 0f), new Vector2(0.97f, 1f), new Vector2(0.94f, 1f));
            // ends: sample the first/last texture rows (end grain reads as a darker, plainer cut)
            Face(new Vector3(-hx, -hy, -hz), new Vector3(-hx, hy - by, -hz), new Vector3(hx, hy - by, -hz), new Vector3(hx, -hy, -hz), Vector3.back,
                new Vector2(0f, 0.005f), new Vector2(0f, 0.012f), new Vector2(1f, 0.012f), new Vector2(1f, 0.005f));
            Face(new Vector3(hx, -hy, hz), new Vector3(hx, hy - by, hz), new Vector3(-hx, hy - by, hz), new Vector3(-hx, -hy, hz), Vector3.forward,
                new Vector2(1f, 0.995f), new Vector2(1f, 0.988f), new Vector2(0f, 0.988f), new Vector2(0f, 0.995f));
            return mb.ToMesh("PropArt Plank", 1);
        });
    }
}
