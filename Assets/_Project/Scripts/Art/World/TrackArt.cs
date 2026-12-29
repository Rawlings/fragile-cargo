using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// The dirt track as a textured ribbon: follows <see cref="TrackPath"/> conformed to <see cref="AmazonHeight"/>, a few cm above the terrain,
    /// with a soft alpha edge baked into the material's texture (so it melts into the ground). Visual only, no collider. Skips the creek crossings
    /// (the bridges carry the car there). Built once at runtime so it always matches the live height function.
    /// </summary>
    public sealed class TrackArt : MonoBehaviour
    {
        [SerializeField] private Material _material;
        [SerializeField] private float _ribbonWidth = 14f;   // track 10 m + soft edge each side
        // The wheels roll on the terrain collider, so every cm the ribbon sits above it buries the tyre bottoms in the drawn road (was 7 cm: owner saw wheels sunk on the ridge).
        // A const, not a serialized field: the built scene still carries the old 0.07.
        public const float Lift = 0.012f; // was 0.025: measured road drawn up to 4.6 cm above the collider, burying tyre bottoms
        [SerializeField] private float _tileLength = 14f;
        [SerializeField] private float _step = 1.5f;

        private Mesh _mesh;
        private readonly List<Object> _owned = new List<Object>();

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || _material == null) return;
            _mesh = Build(_ribbonWidth, Lift, _tileLength, _step);
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = _material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if ((System.Environment.GetEnvironmentVariable("FC_ABL") ?? "").Contains("ribbon")) r.enabled = false;   // dev ablation: is something hidden under the road ribbon?
            try { BuildDetail(); }
            catch (System.Exception e) { Debug.LogWarning("[TrackArt] detail layers skipped: " + e.Message); }
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            foreach (Object o in _owned) if (o != null) Destroy(o);
        }

        // ---- road detail layers (all procedural, in memory: no binary assets) ----
        // wet strip (darker road near water) < wheel ruts < verge litter (leaves/grass creeping onto the road edge) < puddles in dips.
        private void BuildDetail()
        {
            Material wet = DetailMaterial("TrackWet", WetTexture(), 1f, 0.4f, 3001);
            Material ruts = DetailMaterial("TrackRuts", RutTexture(), 1f, 0.45f, 3002);
            Material litter = DetailMaterial("TrackLitter", LitterTexture(), 1f, 0.05f, 3003);
            string abl = System.Environment.GetEnvironmentVariable("FC_ABL") ?? "";
            if (!abl.Contains("wet")) AddLayer("TrackWetStrip", Build(9f, Lift + 0.004f, 12f, _step, Wetness), wet);
            if (!abl.Contains("ruts")) AddLayer("TrackRuts", Build(6f, Lift + 0.008f, 11f, _step, null), ruts);
            if (!abl.Contains("litter")) AddLayer("TrackLitter", Build(20f, Lift + 0.012f, 17f, _step, null), litter);
            Material sink = DetailMaterial("TrackSink", SinkTexture(), 1f, 0.92f, 3005);
            AddLayer("TrackSinkMud", Build(11.5f, Lift + 0.03f, 6f, _step, RouteBeats.SinkMask), sink);
            Mesh puddles = BuildPuddles();
            if (puddles != null)
            {
                Material pm = DetailMaterial("TrackPuddles", PuddleTexture(), 1f, 0.95f, 3004);
                AddLayer("TrackPuddles", puddles, pm);
            }
        }

        private void AddLayer(string name, Mesh mesh, Material m)
        {
            _owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        private Material DetailMaterial(string name, Texture2D tex, float tint, float smooth, int queue)
        {
            var m = new Material(_material) { name = name };
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetColor("_BaseColor", new Color(tint, tint, tint, 1f));
            m.SetFloat("_Smoothness", smooth);
            m.renderQueue = queue;
            _owned.Add(tex);
            _owned.Add(m);
            return m;
        }

        private static float Ss(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3f - 2f * t); }

        private static float Hash(int x, int y)
        {
            unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f; }
        }

        /// <summary>Value noise periodic in x (period px cells): tileable along the road.</summary>
        private static float PNoise(float x, float y, int px)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int a = ((x0 % px) + px) % px, b = (a + 1) % px;
            return Mathf.Lerp(Mathf.Lerp(Hash(a, y0), Hash(b, y0), fx), Mathf.Lerp(Hash(a, y0 + 1), Hash(b, y0 + 1), fx), fy);
        }

        private static float Fbm(float u, float y, int period)
        {
            return PNoise(u * period, y, period) * 0.55f + PNoise(u * period * 2f, y * 2f, period * 2) * 0.3f + PNoise(u * period * 4f, y * 4f, period * 4) * 0.15f;
        }

        private static Texture2D MakeTex(string name, int w, int h, System.Func<float, float, Color> f)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = f(x / (float)w, y / (float)(h - 1));
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = name, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(px);
                        t.Apply(true, true);
            return t;
        }

        private static Texture2D RutTexture()
        {
            const float W = 6f;
            return MakeTex("TrackRutsTex", 64, 192, (u, v) =>
            {
                float lat = (v - 0.5f) * W, al = Mathf.Abs(lat);
                float rut = Mathf.Exp(-Mathf.Pow((al - 0.85f) / 0.3f, 2f));                 // two wheel lines, 1.7 m gauge
                rut *= Mathf.Lerp(0.55f, 1f, Fbm(u, v * 6f, 8)) * Ss(0.15f, 0.4f, Fbm(u + 0.3f, v * 2f + 5f, 4) + 0.25f);
                float shine = Mathf.Exp(-Mathf.Pow((al - 0.85f) / 0.12f, 2f)) * 0.25f;     // slightly darker core
                float hump = Mathf.Exp(-Mathf.Pow(lat / 0.45f, 2f)) * Ss(0.5f, 0.75f, Fbm(u, v * 9f + 11f, 8)) * 0.35f; // grass/dry leaf strip between the wheels
                float edge = 1f - Ss(2.2f, 3f, al);
                float a = Mathf.Clamp01(rut * (0.55f + shine) + hump) * edge;
                Color c = Color.Lerp(new Color(0.07f, 0.045f, 0.03f), new Color(0.2f, 0.22f, 0.09f), Mathf.Clamp01(hump * 2f / (a + 1e-3f) * 0.5f));
                c.a = a;
                return c;
            });
        }

        private static Texture2D LitterTexture()
        {
            const float W = 20f;
            return MakeTex("TrackLitterTex", 128, 256, (u, v) =>
            {
                float lat = (v - 0.5f) * W, al = Mathf.Abs(lat);
                float band = Ss(4.6f, 6.6f, al) * (1f - Ss(7.8f, 9.8f, al));
                float n = Fbm(u, v * 9f, 10);
                float blot = Ss(0.44f, 0.64f, n + (band - 0.5f) * 0.3f);
                float a = band * blot * 0.7f;
                float k = Fbm(u + 0.5f, v * 14f + 3f, 12);
                Color leaf = Color.Lerp(new Color(0.34f, 0.19f, 0.09f), new Color(0.46f, 0.3f, 0.14f), k);
                Color moss = Color.Lerp(new Color(0.17f, 0.2f, 0.07f), new Color(0.26f, 0.3f, 0.1f), k);
                Color c = Color.Lerp(leaf, moss, Ss(0.5f, 0.7f, Fbm(u + 0.2f, v * 4f + 9f, 5)));
                c.a = a;
                return c;
            });
        }

        private static Texture2D SinkTexture()
        {
            return MakeTex("TrackSinkTex", 16, 64, (u, v) =>
            {
                float d = 1f - Mathf.Abs(v - 0.5f) * 2f;
                float n = PNoise(u * 3f, v * 5f, 4) - 0.5f;
                return new Color(0.07f + n * 0.05f, 0.045f + n * 0.03f, 0.03f, 0.96f * Ss(0f, 0.2f, d + n * 0.15f));
            });
        }

        private static Texture2D WetTexture()
        {
            return MakeTex("TrackWetTex", 4, 64, (u, v) =>
            {
                float d = 1f - Mathf.Abs(v - 0.5f) * 2f;
                return new Color(0.05f, 0.035f, 0.025f, 0.5f * Ss(0f, 0.55f, d));
            });
        }

        private static Texture2D PuddleTexture()
        {
            return MakeTex("TrackPuddleTex", 64, 64, (u, v) =>
            {
                float x = u * 2f - 1f, y = v * 2f - 1f;
                float r = Mathf.Sqrt(x * x + y * y) + (PNoise(u * 6f + v * 3f, v * 6f, 6) - 0.5f) * 0.35f;
                return new Color(0.14f, 0.15f, 0.13f, 0.85f * (1f - Ss(0.55f, 0.85f, r)));
            });
        }

        /// <summary>0..1: how wet the road is at path distance s (low road next to the sea, ramps beside creek crossings).</summary>
        private static float Wetness(float s)
        {
            Vector2 p = TrackPath.At(s);
            float w = 1f - Ss(AmazonLayout.WaterY + 0.4f, AmazonLayout.WaterY + 2.6f, AmazonHeight.Height(p.x, p.y));
            foreach (AmazonLayout.CreekCrossing c in AmazonLayout.Crossings)
            {
                float d = (p - c.Center).magnitude - c.Width * 0.5f;
                w = Mathf.Max(w, 1f - Ss(4f, 30f, d));
            }
            return w;
        }

        /// <summary>Small dark water patches where the road dips below its surroundings (rain collects there).</summary>
        private static Mesh BuildPuddles()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float total = TrackPath.Length, lastS = -100f;
            const float Span = 9f;
            for (float s = 12f; s < total - 12f; s += 1.5f)
            {
                Vector2 p = TrackPath.At(s);
                float h = AmazonHeight.Height(p.x, p.y);
                Vector2 a = TrackPath.At(s - Span), b = TrackPath.At(s + Span);
                float avg = (AmazonHeight.Height(a.x, a.y) + AmazonHeight.Height(b.x, b.y)) * 0.5f;
                if (avg - h < 0.1f || s - lastS < 22f || Wetness(s) > 0.9f) continue;
                bool masked = false;
                foreach (AmazonLayout.CreekCrossing c in AmazonLayout.Crossings) if ((p - c.Center).sqrMagnitude < (c.Width * 0.5f + 6f) * (c.Width * 0.5f + 6f)) masked = true;
                if (masked) continue;
                lastS = s;
                Vector2 t = TrackPath.Tangent(s), l = new Vector2(-t.y, t.x);
                float ph = Hash((int)(s * 10f), 7);
                Vector2 c0 = p + l * (ph - 0.5f) * 2.4f;
                float len = 2.5f + (avg - h) * 14f, wid = 1.6f + ph * 1.2f, y = AmazonHeight.Height(c0.x, c0.y) + Lift + 0.016f;
                int i0 = verts.Count;
                for (int j = 0; j < 2; j++)
                    for (int k = 0; k < 2; k++)
                    {
                        Vector2 q = c0 + t * (j == 0 ? -len : len) * 0.5f + l * (k == 0 ? -wid : wid) * 0.5f;
                        float qy = AmazonHeight.Height(q.x, q.y) + Lift + 0.016f;
                        verts.Add(new Vector3(q.x, Mathf.Max(qy, y - 0.02f), q.y));
                        uvs.Add(new Vector2(j, k));
                    }
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2); tris.Add(i0 + 2); tris.Add(i0 + 1); tris.Add(i0 + 3);
            }

            if (verts.Count == 0) return null;
            var m = new Mesh { name = "TrackPuddles" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private const int Cols = 9;

        private static bool InRavine(Vector2 q, float y)
        {
            for (int i = 0; i < AmazonLayout.Crossings.Length; i++)
            {
                AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[i];
                float reach = AmazonHeight.CrossingLipHalf(i) + 6f;
                if ((q - c.Center).sqrMagnitude < reach * reach && y < c.DeckY - 0.8f) return true;
            }

            return false;
        }

        public static Mesh Build(float width, float lift, float tileLength, float step) => Build(width, lift, tileLength, step, null);

        /// <param name="widthScale">optional 0..1 per path distance: tapers the strip (used for wet patches); null = full width.</param>
        public static Mesh Build(float width, float lift, float tileLength, float step, System.Func<float, float> widthScale)
        {
            float total = TrackPath.Length;
            int n = Mathf.CeilToInt(total / step);
            var verts = new List<Vector3>((n + 1) * Cols);
            var uvs = new List<Vector2>((n + 1) * Cols);
            var skip = new List<bool>(n + 1);
            var sunk = new List<bool>((n + 1) * Cols);   // vertex draped into a crossing ravine: the ribbon there was a hard-edged dark red sheet on the gorge wall
            for (int i = 0; i <= n; i++)
            {
                float s = Mathf.Min(total, i * step);
                Vector2 p = TrackPath.At(s), t = TrackPath.Tangent(s), left = new Vector2(-t.y, t.x);
                float ws = widthScale != null ? widthScale(s) : 1f;
                float w = width * Mathf.Max(0.02f, ws);
                // On a tight bend the inner edge would cross the centre of curvature and fold the ribbon over itself: pull it in.
                Vector2 t0 = TrackPath.Tangent(s - 2.5f), t1 = TrackPath.Tangent(s + 2.5f);
                float turn = Mathf.Abs(Mathf.Asin(Mathf.Clamp(t0.x * t1.y - t0.y * t1.x, -1f, 1f)));
                float inner = turn > 1e-3f ? Mathf.Min(w * 0.5f, 5f / turn * 0.8f) : w * 0.5f;
                bool leftInner = t0.x * t1.y - t0.y * t1.x > 0f;
                Vector2 a = p + left * (leftInner ? inner : w * 0.5f), b = p - left * (leftInner ? w * 0.5f : inner);
                // Cols vertices across (was 2): a two-vertex chord floated above the centre of a road in a cutting/dip and buried every log, post and bump on it (the colliders stayed).
                for (int j = 0; j < Cols; j++)
                {
                    float u = j / (float)(Cols - 1);
                    Vector2 q = Vector2.Lerp(a, b, u);
                    verts.Add(new Vector3(q.x, AmazonHeight.Height(q.x, q.y) + lift, q.y));
                    uvs.Add(new Vector2(s / tileLength, u));
                    sunk.Add(InRavine(q, verts[verts.Count - 1].y));
                }
                bool masked = ws < 0.05f;
                foreach (AmazonLayout.CreekCrossing c in AmazonLayout.Crossings)
                {
                    if ((p - c.Center).sqrMagnitude < (c.Width * 0.5f + 3f) * (c.Width * 0.5f + 3f)) masked = true;
                }

                skip.Add(masked);
            }

            var tris = new List<int>(n * 6);
            for (int i = 0; i < n; i++)
            {
                if (skip[i] && skip[i + 1]) continue;
                for (int j = 0; j < Cols - 1; j++)
                {
                    int a = i * Cols + j, b = a + 1, c = a + Cols, d = c + 1;
                    if (sunk[a] || sunk[b] || sunk[c] || sunk[d]) continue;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            var mesh = new Mesh { name = "TrackArt" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
