using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Canopy tier: a leaf-cluster atlas stamped from the REAL Poly Haven pachira leaf scans (albedo, alpha, normal), plus tree/ceiling/LOD
    /// builders that use it (buttress fins, vines, epiphytes, moss as cheap cards) and the hero-scan leaf rescale. Needs the raw scans in
    /// Assets/_RawDownloads/polyhaven/pachira_aquatica_01 (uncommitted binaries); without them the legacy procedural trees stay in use.
    /// Atlas 1536x1024: bark column (512 wide) | 2x2 tiles of 512: leaf cluster A, B | leaf cluster C, detail (vines / bromeliad / moss beard).
    /// Vertex colour: r = baked AO, g = per-card hue bias (0.5 neutral), b = moss amount.
    /// </summary>
    internal static partial class AmazonVegetationMeshes
    {
        internal const string CanopyAtlasName = "Tex_CanopyAtlas3";
        private const int AtlasW = 1536, AtlasH = 1024, TileSize = 512;
        private const string PachiraRaw = "Assets/_RawDownloads/polyhaven/pachira_aquatica_01/textures/pachira_aquatica_01_leaves_";

        private sealed class LeafSprite
        {
            public int W, H;
            public Color32[] Col;   // rgb + alpha mask
            public Color32[] Nrm;   // tangent-space normal (GL, packed)
        }

        // ---------------------------------------------------------------- atlas

        /// <summary>Returns (albedo, normal) of the canopy atlas, generating it from the raw scans on first use; (null, null) when the scans are missing.</summary>
        internal static (Texture2D albedo, Texture2D normal) CanopyAtlas()
        {
            var cachedA = Cached(CanopyAtlasName);
            var cachedN = Cached(CanopyAtlasName + "_N");
            if (cachedA != null && cachedN != null) return (cachedA, cachedN);
            List<LeafSprite> sprites = LoadLeafSprites();
            if (sprites == null || sprites.Count < 2) return (null, null);

            var col = new Color[AtlasW * AtlasH];
            var nrm = new Color[AtlasW * AtlasH];
            // Bark column: procedural furrowed bark with a height-derived normal.
            Color32[] bark = BarkPixels(TileSize, AtlasH);
            var height = new float[TileSize * AtlasH];
            for (int i = 0; i < height.Length; i++) height[i] = (bark[i].r + bark[i].g + bark[i].b) / (3f * 255f);
            for (int y = 0; y < AtlasH; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    int i = y * TileSize + x;
                    col[y * AtlasW + x] = bark[i];
                    float dx = height[y * TileSize + (x + 1) % TileSize] - height[y * TileSize + (x + TileSize - 1) % TileSize];
                    float dy = height[((y + 1) % AtlasH) * TileSize + x] - height[((y + AtlasH - 1) % AtlasH) * TileSize + x];
                    var n = new Vector3(-dx * 3.2f, -dy * 3.2f, 1f).normalized;
                    nrm[y * AtlasW + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            var tileC = new Color[TileSize * TileSize];
            var tileN = new Color[TileSize * TileSize];
            for (int t = 0; t < 4; t++)
            {
                if (t < 3) PaintLeafTile(tileC, tileN, 1000 + t * 77, 30 + t * 4, 0.20f + 0.035f * t, sprites);
                else PaintDetailTile(tileC, tileN, 4242, sprites);
                int x0 = TileSize + (t % 2) * TileSize, y0 = (t / 2) * TileSize;
                for (int y = 0; y < TileSize; y++)
                    for (int x = 0; x < TileSize; x++)
                    {
                        col[(y0 + y) * AtlasW + x0 + x] = tileC[y * TileSize + x];
                        nrm[(y0 + y) * AtlasW + x0 + x] = tileN[y * TileSize + x];
                    }
            }

            var a = new Texture2D(AtlasW, AtlasH, TextureFormat.RGBA32, false);
            a.SetPixels(col);
            var n2 = new Texture2D(AtlasW, AtlasH, TextureFormat.RGBA32, false);
            n2.SetPixels(nrm);
            return (SaveTexture(CanopyAtlasName, a, true, false, 2048), SaveTexture(CanopyAtlasName + "_N", n2, false, true, 2048, true));
        }

        private static Texture2D ReadRaw(string file)
        {
            if (!File.Exists(file)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(t, File.ReadAllBytes(file));
            return t;
        }

        /// <summary>Cuts the individual palmate leaves out of the scan sheet (connected components of the alpha mask not touching the image border).</summary>
        private static List<LeafSprite> LoadLeafSprites()
        {
            Texture2D d = ReadRaw(PachiraRaw + "diff_1k.png"), al = ReadRaw(PachiraRaw + "alpha_1k.png"), nr = ReadRaw(PachiraRaw + "nor_gl_1k.png");
            if (d == null || al == null || nr == null) return null;
            int w = d.width, h = d.height;
            Color32[] dp = d.GetPixels32(), ap = al.GetPixels32(), np = nr.GetPixels32();
            Object.DestroyImmediate(d); Object.DestroyImmediate(al); Object.DestroyImmediate(nr);
            var label = new int[w * h];
            var stack = new Stack<int>();
            var result = new List<LeafSprite>();
            int next = 0;
            for (int start = 0; start < w * h; start++)
            {
                if (ap[start].r < 128 || label[start] != 0) continue;
                next++;
                int minX = w, minY = h, maxX = 0, maxY = 0, area = 0;
                bool border = false;
                var members = new List<int>();
                stack.Push(start); label[start] = next;
                while (stack.Count > 0)
                {
                    int p = stack.Pop();
                    int x = p % w, y = p / w;
                    members.Add(p); area++;
                    if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
                    if (x == 0 || y == 0 || x == w - 1 || y == h - 1) border = true;
                    if (x > 0 && ap[p - 1].r >= 128 && label[p - 1] == 0) { label[p - 1] = next; stack.Push(p - 1); }
                    if (x < w - 1 && ap[p + 1].r >= 128 && label[p + 1] == 0) { label[p + 1] = next; stack.Push(p + 1); }
                    if (y > 0 && ap[p - w].r >= 128 && label[p - w] == 0) { label[p - w] = next; stack.Push(p - w); }
                    if (y < h - 1 && ap[p + w].r >= 128 && label[p + w] == 0) { label[p + w] = next; stack.Push(p + w); }
                }

                if (border || area < 12000 || maxX - minX < 150 || maxY - minY < 150) continue;
                const int pad = 4;
                minX = Mathf.Max(0, minX - pad); minY = Mathf.Max(0, minY - pad); maxX = Mathf.Min(w - 1, maxX + pad); maxY = Mathf.Min(h - 1, maxY + pad);
                var sp = new LeafSprite { W = maxX - minX + 1, H = maxY - minY + 1 };
                sp.Col = new Color32[sp.W * sp.H]; sp.Nrm = new Color32[sp.W * sp.H];
                for (int y = 0; y < sp.H; y++)
                {
                    for (int x = 0; x < sp.W; x++)
                    {
                        int src = (minY + y) * w + minX + x;
                        // Alpha only for pixels of THIS component (neighbouring leaves inside the box stay transparent); soft edge from the mask.
                        byte a = label[src] == next ? ap[src].r : (byte)0;
                        sp.Col[y * sp.W + x] = new Color32(dp[src].r, dp[src].g, dp[src].b, a);
                        sp.Nrm[y * sp.W + x] = np[src];
                    }
                }

                result.Add(Down(sp, SpriteDown));
            }

            Debug.Log($"[VEG] canopy atlas: {result.Count} leaf sprites cut from the pachira scan ({string.Join(", ", result.ConvertAll(s => s.W + "x" + s.H))})");
            return result;
        }

        private const int SpriteDown = 3;

        /// <summary>Box-filters a sprite by k so stamping it at ~60 % scale does not alias (the scan is 4x denser than the 512 px tiles need).</summary>
        private static LeafSprite Down(LeafSprite sp, int k)
        {
            int w = sp.W / k, h = sp.H / k;
            var o = new LeafSprite { W = w, H = h, Col = new Color32[w * h], Nrm = new Color32[w * h] };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0, nr = 0, ng = 0, nb = 0;
                    for (int j = 0; j < k; j++)
                        for (int i = 0; i < k; i++)
                        {
                            Color32 c = sp.Col[(y * k + j) * sp.W + x * k + i];
                            float ca = c.a / 255f;
                            r += c.r * ca; g += c.g * ca; b += c.b * ca; a += ca;
                            Color32 n = sp.Nrm[(y * k + j) * sp.W + x * k + i];
                            nr += n.r; ng += n.g; nb += n.b;
                        }

                    float kk = k * k;
                    float inv = a > 0f ? 1f / a : 0f;
                    o.Col[y * w + x] = new Color32((byte)(r * inv), (byte)(g * inv), (byte)(b * inv), (byte)Mathf.Clamp(a / kk * 255f, 0, 255));
                    o.Nrm[y * w + x] = new Color32((byte)(nr / kk), (byte)(ng / kk), (byte)(nb / kk), 255);
                }

            return o;
        }

        private static Color Sample(Color32[] px, int w, int h, float x, float y)
        {
            x = Mathf.Clamp(x, 0f, w - 1.001f); y = Mathf.Clamp(y, 0f, h - 1.001f);
            int ix = (int)x, iy = (int)y;
            float tx = x - ix, ty = y - iy;
            Color a = px[iy * w + ix], b = px[iy * w + ix + 1], c = px[(iy + 1) * w + ix], d = px[(iy + 1) * w + ix + 1];
            return Color.Lerp(Color.Lerp(a, b, tx), Color.Lerp(c, d, tx), ty);
        }

        /// <summary>Stamps one leaf sprite (rotated, scaled, tinted) over the tile with "over" compositing; normals are rotated with the leaf.</summary>
        private static void Stamp(Color[] tileC, Color[] tileN, LeafSprite sp, float cx, float cy, float scale, float rot, Color gain, float lift)
        {
            scale *= SpriteDown; // callers speak in scan-resolution scale
            float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
            float rad = 0.5f * Mathf.Sqrt(sp.W * sp.W + sp.H * sp.H) * scale;
            int x0 = Mathf.Max(0, (int)(cx - rad)), x1 = Mathf.Min(TileSize - 1, (int)(cx + rad) + 1);
            int y0 = Mathf.Max(0, (int)(cy - rad)), y1 = Mathf.Min(TileSize - 1, (int)(cy + rad) + 1);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f - cx) / scale, dy = (y + 0.5f - cy) / scale;
                    float sx = dx * cs + dy * sn + sp.W * 0.5f, sy = -dx * sn + dy * cs + sp.H * 0.5f;
                    if (sx < 0f || sy < 0f || sx >= sp.W - 1 || sy >= sp.H - 1) continue;
                    Color s = Sample(sp.Col, sp.W, sp.H, sx, sy);
                    if (s.a < 0.02f) continue;
                    Color c = new Color(s.r * gain.r + lift, s.g * gain.g + lift, s.b * gain.b + lift * 0.6f, 1f);
                    float cl = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    c = new Color(Mathf.Lerp(cl, c.r, 0.80f), Mathf.Lerp(cl, c.g, 0.80f), Mathf.Lerp(cl, c.b, 0.80f), 1f); // jungle greens: desaturate toward ART_BASELINE (sat 0.35-0.55)
                    int i = y * TileSize + x;
                    float a = Mathf.Clamp01(s.a);
                    tileC[i] = new Color(Mathf.Lerp(tileC[i].r, c.r, a), Mathf.Lerp(tileC[i].g, c.g, a), Mathf.Lerp(tileC[i].b, c.b, a), Mathf.Max(tileC[i].a, a));
                    Color nc = Sample(sp.Nrm, sp.W, sp.H, sx, sy);
                    float nx = nc.r * 2f - 1f, ny = nc.g * 2f - 1f, nz = nc.b * 2f - 1f;
                    // Source->tile rotation of the tangent xy (the sample rotates by -rot, so the normal rotates by +rot... inverse of the lookup).
                    float rx = nx * cs - ny * sn, ry = nx * sn + ny * cs;
                    var nn = new Vector3(rx, ry, nz).normalized;
                    tileN[i] = Color.Lerp(tileN[i], new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1f), a);
                }
            }
        }

        private static void ClearTile(Color[] tileC, Color[] tileN)
        {
            var bg = new Color(0.10f, 0.17f, 0.06f, 0f); // dark leaf green under transparent texels: no pale halos when mips blend
            for (int i = 0; i < tileC.Length; i++) { tileC[i] = bg; tileN[i] = new Color(0.5f, 0.5f, 1f, 1f); }
        }

        private static void Splat(Color[] tileC, float x, float y, float r, Color c, float alpha = 1f)
        {
            int x0 = Mathf.Max(0, (int)(x - r - 1)), x1 = Mathf.Min(TileSize - 1, (int)(x + r + 1));
            int y0 = Mathf.Max(0, (int)(y - r - 1)), y1 = Mathf.Min(TileSize - 1, (int)(y + r + 1));
            for (int yy = y0; yy <= y1; yy++)
                for (int xx = x0; xx <= x1; xx++)
                {
                    float d = Mathf.Sqrt((xx + 0.5f - x) * (xx + 0.5f - x) + (yy + 0.5f - y) * (yy + 0.5f - y));
                    float a = Mathf.Clamp01((r - d) * 1.5f + 0.5f) * alpha;
                    if (a <= 0f) continue;
                    int i = yy * TileSize + xx;
                    tileC[i] = new Color(Mathf.Lerp(tileC[i].r, c.r, a), Mathf.Lerp(tileC[i].g, c.g, a), Mathf.Lerp(tileC[i].b, c.b, a), Mathf.Max(tileC[i].a, a));
                }
        }

        private static void Line(Color[] tileC, Vector2 a, Vector2 b, float r0, float r1, Color c)
        {
            int steps = Mathf.CeilToInt((b - a).magnitude / 1.2f);
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)Mathf.Max(1, steps);
                Vector2 p = Vector2.Lerp(a, b, t);
                Splat(tileC, p.x, p.y, Mathf.Lerp(r0, r1, t), c);
            }
        }

        /// <summary>A leaf cluster card: ~30 real scanned leaves in three depth layers (back leaves dark, front leaves lit) on thin twigs.</summary>
        private static void PaintLeafTile(Color[] tileC, Color[] tileN, int seed, int leaves, float scale, List<LeafSprite> sprites)
        {
            ClearTile(tileC, tileN);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            Color twig = new Color(0.13f, 0.10f, 0.07f);
            var hubs = new List<Vector2>();
            for (int layer = 0; layer < 3; layer++)
            {
                int count = layer == 0 ? leaves * 4 / 10 : layer == 1 ? leaves * 35 / 100 : leaves * 25 / 100;
                for (int k = 0; k < count; k++)
                {
                    LeafSprite sp = sprites[rng.Next(sprites.Count)];
                    float s = scale * (0.8f + 0.45f * R()) * (layer == 2 ? 1.08f : 1f);
                    float rad = 0.5f * Mathf.Sqrt(sp.W * sp.W + sp.H * sp.H) * s * 0.78f;
                    float maxR = Mathf.Max(20f, TileSize * 0.5f - rad - 2f);
                    float ang = R() * Mathf.PI * 2f, rr = Mathf.Pow(R(), 0.65f) * maxR;
                    float cx = TileSize * 0.5f + Mathf.Cos(ang) * rr, cy = TileSize * 0.5f + Mathf.Sin(ang) * rr * 0.92f;
                    float rot = ang + (R() - 0.5f) * 2.2f + Mathf.PI * 0.5f * (rng.Next(2) == 0 ? 0f : 1f);
                    float tone = layer == 0 ? 0.42f + 0.12f * R() : layer == 1 ? 0.62f + 0.16f * R() : 0.80f + 0.20f * R();
                    tone *= (0.9f + 0.2f * (cy / TileSize)) * 1.28f; // lit top, shaded bottom of the cluster; overall lift (the first pass read near-black in shade)
                    float hue = R(); // deep blue-green .. olive, never lime
                    Color gain = new Color(tone * Mathf.Lerp(0.80f, 1.0f, hue), tone * Mathf.Lerp(0.98f, 0.95f, hue), tone * Mathf.Lerp(0.90f, 0.62f, hue), 1f);
                    if (layer == 0) hubs.Add(new Vector2(cx, cy));
                    Stamp(tileC, tileN, sp, cx, cy, s, rot, gain, 0.004f);
                }

                if (layer == 0) foreach (Vector2 h in hubs) Line(tileC, new Vector2(TileSize * 0.5f, TileSize * 0.5f), h, 2.6f, 1.2f, twig);
            }
        }

        /// <summary>Detail tile: hanging lianas (left), a bromeliad rosette (top right), a moss beard (bottom right).</summary>
        private static void PaintDetailTile(Color[] tileC, Color[] tileN, int seed, List<LeafSprite> sprites)
        {
            ClearTile(tileC, tileN);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            // Lianas: 5 strands from the top edge, sagging side to side, with small scanned leaves along them.
            for (int k = 0; k < 5; k++)
            {
                float x0 = 28f + k * 56f, len = 300f + R() * 200f, amp = 6f + R() * 10f, ph = R() * 6.28f, fr = 0.012f + R() * 0.01f;
                Vector2 prev = new Vector2(x0, TileSize - 1);
                Color stem = new Color(0.27f, 0.23f, 0.12f);
                for (float d = 4f; d <= len; d += 4f)
                {
                    Vector2 p = new Vector2(x0 + Mathf.Sin(d * fr + ph) * amp, TileSize - 1 - d);
                    float w = Mathf.Lerp(3.8f, 1.6f, d / len);
                    Line(tileC, prev, p, w, w, stem);
                    prev = p;
                    if (((int)d) % 36 == 0 && d > 20f)
                    {
                        LeafSprite sp = sprites[rng.Next(sprites.Count)];
                        float tone = 0.8f + 0.35f * R();
                        Stamp(tileC, tileN, sp, p.x + (rng.Next(2) == 0 ? -18f : 18f), p.y, 0.11f + 0.04f * R(), R() * 6.28f, new Color(tone * 0.9f, tone, tone * 0.7f, 1f), 0f);
                    }
                }
            }

            // Bromeliad rosette: curved strap leaves from a hub.
            Vector2 hub = new Vector2(412f, 330f);
            for (int k = 0; k < 16; k++)
            {
                float ang = k / 16f * Mathf.PI * 2f + R() * 0.3f, len = 70f + R() * 55f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.75f + 0.45f).normalized;
                Vector2 prev = hub;
                float tone = 0.5f + 0.4f * R();
                for (int s = 1; s <= 14; s++)
                {
                    float t = s / 14f;
                    Vector2 p = hub + dir * (len * t) + new Vector2(0f, -len * 0.42f * t * t); // arching outward, tips droop
                    float w = Mathf.Sin(Mathf.Clamp01(t * 1.1f) * Mathf.PI * 0.9f) * 8f + 0.8f;
                    Line(tileC, prev, p, w, w, new Color(0.15f * tone * 1.6f, 0.30f * tone * 1.5f, 0.10f * tone * 1.4f));
                    Line(tileC, prev, p, 0.8f, 0.8f, new Color(0.30f, 0.42f, 0.20f));
                    prev = p;
                }
            }

            // Moss beard: many fine hanging strands of grey-green.
            for (int k = 0; k < 46; k++)
            {
                float x = 306f + R() * 200f, y0 = 268f, len = 60f + R() * 190f;
                Color c = Color.Lerp(new Color(0.20f, 0.27f, 0.13f), new Color(0.36f, 0.42f, 0.29f), R());
                Vector2 prev = new Vector2(x, y0);
                for (float d = 3f; d <= len; d += 3f)
                {
                    Vector2 p = new Vector2(x + Mathf.Sin(d * 0.05f + k) * 3f, y0 - d);
                    Line(tileC, prev, p, 1.6f, 0.8f, c);
                    prev = p;
                }
            }
        }

        // ---------------------------------------------------------------- cards

        private static Vector4 TileRect(int tile)
        {
            float u0 = (TileSize + (tile % 2) * TileSize) / (float)AtlasW, u1 = u0 + TileSize / (float)AtlasW;
            float v0 = (tile / 2) * 0.5f, v1 = v0 + 0.5f;
            return new Vector4(u0, u1, v0, v1);
        }

        /// <summary>One leaf-cluster card (tile uv, per-card hue bias). Faces outward from the crown centre with scatter; vertex normals follow the crown dome.</summary>
        private static void ClusterCard(Builder b, System.Random rng, Vector3 centre, Vector3 crownCentre, Vector3 crownRadii, float half, int tile, float hue, float flatness = 0f)
        {
            float R() => (float)rng.NextDouble();
            Vector3 rel0 = centre - crownCentre;
            Vector3 outward = new Vector3(rel0.x / crownRadii.x, rel0.y / crownRadii.y, rel0.z / crownRadii.z);
            Vector3 jitter = new Vector3(R() * 2f - 1f, R() * 1.3f - 0.4f, R() * 2f - 1f);
            Vector3 n = (outward.sqrMagnitude > 1e-4f ? outward.normalized * 1.2f : Vector3.up) + jitter * 0.9f;
            if (flatness > 0f) n = Vector3.Lerp(n, Vector3.up * (R() > 0.5f ? 1f : -1f) * 1.2f + jitter * 0.4f, flatness); // ceiling sheets lie nearly horizontal
            n.Normalize();
            Vector3 u = Vector3.Cross(n, Vector3.up);
            if (u.sqrMagnitude < 0.01f) u = Vector3.right;
            u.Normalize();
            Vector3 v = Vector3.Cross(n, u);
            float roll = R() * Mathf.PI * 2f;
            Vector3 ur = u * Mathf.Cos(roll) + v * Mathf.Sin(roll), vr = Vector3.Cross(n, ur);
            ur *= half; vr *= half;
            Vector4 rect = TileRect(tile);
            int first = b.V.Count;
            for (int k = 0; k < 4; k++)
            {
                float sx = (k & 1) == 0 ? -1f : 1f, sy = (k & 2) == 0 ? -1f : 1f;
                Vector3 p = centre + ur * sx + vr * sy;
                Vector3 rel = p - crownCentre;
                Vector3 scaled = new Vector3(rel.x / crownRadii.x, rel.y / crownRadii.y, rel.z / crownRadii.z);
                float t = Mathf.Clamp01(scaled.magnitude);
                Vector3 nrm = (scaled.normalized + Vector3.up * 0.35f).normalized;
                float ao = Mathf.Clamp(0.40f + 0.60f * Mathf.Clamp01(t * 0.85f + 0.35f * scaled.normalized.y + 0.1f), 0.38f, 1f);
                b.Add(p, nrm, new Vector2(Mathf.Lerp(rect.x, rect.y, (sx + 1f) * 0.5f), Mathf.Lerp(rect.z, rect.w, (sy + 1f) * 0.5f)), ao, hue);
            }

            b.Tris.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }

        /// <summary>Quad in the detail tile (liana curtain / epiphyte / moss) with a sub-rectangle of the tile in pixels.</summary>
        private static void DetailQuad(Builder b, Vector3 top, Vector3 across, Vector3 down, Vector4 pxRect, float aoTop, float aoBottom, float moss = 0f)
        {
            Vector4 t = TileRect(3);
            float u0 = Mathf.Lerp(t.x, t.y, pxRect.x / TileSize), u1 = Mathf.Lerp(t.x, t.y, pxRect.y / TileSize);
            float v0 = Mathf.Lerp(t.z, t.w, pxRect.z / TileSize), v1 = Mathf.Lerp(t.z, t.w, pxRect.w / TileSize);
            Vector3 nrm = Vector3.Cross(across, down).normalized;
            nrm = (nrm + Vector3.up * 0.3f).normalized;
            int first = b.V.Count;
            b.Add(top - across, nrm, new Vector2(u0, v1), aoTop, 0.45f, moss);
            b.Add(top + across, nrm, new Vector2(u1, v1), aoTop, 0.45f, moss);
            b.Add(top - across + down, nrm, new Vector2(u0, v0), aoBottom, 0.45f, moss);
            b.Add(top + across + down, nrm, new Vector2(u1, v0), aoBottom, 0.45f, moss);
            b.Tris.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }

        /// <summary>A buttress root: a ridge swooping from the trunk down to the ground, textured with bark, mossy toward the toe.</summary>
        private static void Fin(Builder b, float angle, float baseR, float finHeight, float reach, float halfWidth, Vector3 trunkBase)
        {
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 side = new Vector3(-radial.z, 0f, radial.x);
            const int seg = 6;
            int first = b.V.Count;
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                float r = baseR * 0.92f + reach * Mathf.Pow(t, 1.15f);
                float y = Mathf.Max(-0.05f, finHeight * Mathf.Pow(1f - t, 2.1f));
                float w = halfWidth * Mathf.Lerp(0.35f, 1f, Mathf.Sqrt(t)) ;
                Vector3 p = trunkBase + radial * r + Vector3.up * y;
                float droop = Mathf.Min(y + 0.05f, w * 0.9f);
                Vector3 nrm = (radial * 0.3f + Vector3.up).normalized;
                float ao = Mathf.Lerp(0.85f, 0.5f, t);
                float moss = Mathf.Clamp01(0.25f + 0.7f * t);
                float vTex = t * finHeight * 0.5f;
                b.Add(p - side * w + Vector3.down * droop, (nrm - side * 0.6f).normalized, new Vector2(0.15f, vTex), ao, 0.5f, moss);
                b.Add(p, nrm, new Vector2(0.5f, vTex), ao, 0.5f, moss * 0.8f);
                b.Add(p + side * w + Vector3.down * droop, (nrm + side * 0.6f).normalized, new Vector2(0.85f, vTex), ao, 0.5f, moss);
            }

            for (int i = 0; i < seg; i++)
            {
                int r0 = first + i * 3, r1 = r0 + 3;
                for (int k = 0; k < 2; k++) b.Tris.AddRange(new[] { r0 + k, r1 + k, r0 + k + 1, r0 + k + 1, r1 + k, r1 + k + 1 });
            }
        }

        // ---------------------------------------------------------------- trees

        /// <summary>
        /// Canopy tree: buttressed mossy trunk with root fins, forked limbs, a crown of real-leaf cluster cards in layers (smaller inner cards,
        /// larger outer ones), hanging lianas, epiphyte rosettes and moss beards. lod = a coarse far version (fewer, bigger cards, plain trunk).
        /// </summary>
        internal static Mesh CanopyTree(string name, int seed, TreeSpec s, bool lod)
        {
            var rng = new System.Random(seed);
            float R(float a, float z) => a + (float)rng.NextDouble() * (z - a);
            var b = new Builder();
            b.Rect(0f, 1f / 3f);
            Vector3 top = s.TrunkHeight > 0.2f ? Trunk(b, s.TrunkHeight, s.BaseRadius, s.TopRadius, s.Lean, R(0f, 6.28f), s.Buttress, lod ? 6 : 12, lod ? 8 : 12, s.TrunkHeight / 2.2f, 0.55f) : Vector3.zero;
            b.Rect(0f, 1f / 3f);
            if (!lod && s.TrunkHeight > 3f)
            {
                int fins = Mathf.Max(0, s.Fins);
                for (int k = 0; k < fins; k++)
                {
                    float ang = (k < 4 ? (k * Mathf.PI * 0.5f - 0.125f) : R(0f, 6.28f)) + R(-0.08f, 0.08f);
                    Fin(b, ang, s.BaseRadius, s.BaseRadius * R(2.8f, 4.2f) * (0.7f + 0.5f * s.Buttress), s.BaseRadius * R(1.1f, 1.9f) * (0.6f + s.Buttress * 0.5f), s.BaseRadius * R(0.30f, 0.45f), Vector3.zero);
                }
            }

            b.Rect(0f, 1f);
            Vector3 cc = s.CrownCentre + new Vector3(top.x, 0f, top.z) * 0.6f;
            float leafHalf = s.CardHalf * (s.LeafScale > 0f ? s.LeafScale : 0.6f) * (lod ? 1.55f : 1f);
            int cardsPer = lod ? Mathf.Max(5, s.CardsPerCluster * 2 / 5) : s.CardsPerCluster;
            int clusters = lod ? Mathf.Max(8, s.Clusters * 3 / 4) : s.Clusters;
            for (int k = 0; k < clusters; k++)
            {
                float f = (k + 0.5f) / clusters;
                float ang = k * 2.39996f;
                float rad = Mathf.Sqrt(f);
                Vector3 c = cc + new Vector3(Mathf.Cos(ang) * rad * s.CrownRadii.x * 0.78f, (1f - f * 1.6f + R(-0.1f, 0.1f)) * s.CrownRadii.y * 0.9f, Mathf.Sin(ang) * rad * s.CrownRadii.z * 0.78f);
                if (!lod && s.Limbs && top != Vector3.zero)
                {
                    b.Rect(0f, 1f / 3f);
                    Vector3 from = new Vector3(top.x, Mathf.Lerp(s.TrunkHeight * 0.78f, s.TrunkHeight, f), top.z);
                    Vector3 tip = new Vector3(c.x, c.y - s.CrownRadii.y * 0.25f, c.z);
                    Vector3 elbow = Vector3.Lerp(from, tip, 0.55f) + Vector3.up * (tip - from).magnitude * 0.08f;
                    Vector3 perp = Vector3.Cross((tip - from).normalized, Vector3.up).normalized * (tip - from).magnitude * 0.16f;
                    Tube(b, from, elbow, s.TopRadius * 0.85f, s.TopRadius * 0.45f, 7, 0.6f);
                    Tube(b, elbow, tip + perp, s.TopRadius * 0.45f, s.TopRadius * 0.14f, 5, 0.7f);
                    Tube(b, elbow, tip - perp, s.TopRadius * 0.4f, s.TopRadius * 0.12f, 5, 0.7f);
                    b.Rect(0f, 1f);
                }

                float clusterR = leafHalf * 2.0f;
                // Per-cluster hue (neighbouring clusters share a family so a crown has patches, not noise).
                float clusterHue = Mathf.Clamp01(0.5f + (Noise(c.x * 0.37f + seed, c.z * 0.37f + c.y * 0.21f) - 0.5f) * 1.1f);
                for (int m = 0; m < cardsPer; m++)
                {
                    // Inner cards are smaller and sit deeper (darker via AO); outer cards are larger and lit.
                    Vector3 off = new Vector3(R(-1f, 1f), R(-0.7f, 0.9f), R(-1f, 1f)) * clusterR;
                    float depth = Mathf.Clamp01(off.magnitude / (clusterR * 1.2f));
                    float half = leafHalf * Mathf.Lerp(0.8f, 1.25f, depth) * R(0.85f, 1.15f);
                    ClusterCard(b, rng, c + off, cc, s.CrownRadii * 1.15f, half, rng.Next(3), Mathf.Clamp01(clusterHue + R(-0.12f, 0.12f)));
                }
            }

            if (top != Vector3.zero)
            {
                // Crown core: dense foliage wrapped around the trunk top so leaves always visibly grow from the trunk (no floating crown).
                b.Rect(0f, 1f);
                int core = lod ? 4 : 8;
                for (int k = 0; k < core; k++)
                {
                    float a = k * 2.39996f, rr = (k % 3) * 0.12f + 0.08f;
                    Vector3 c = new Vector3(top.x + Mathf.Cos(a) * s.CrownRadii.x * rr, s.TrunkHeight + s.CrownRadii.y * (0.05f + 0.12f * (k % 4)), top.z + Mathf.Sin(a) * s.CrownRadii.z * rr);
                    for (int m = 0; m < cardsPer; m++)
                    {
                        Vector3 off = new Vector3(R(-1f, 1f), R(-0.6f, 0.8f), R(-1f, 1f)) * leafHalf * 2.2f;
                        ClusterCard(b, rng, c + off, cc, s.CrownRadii * 1.15f, leafHalf * R(0.9f, 1.3f), rng.Next(3), Mathf.Clamp01(0.5f + R(-0.2f, 0.2f)));
                    }
                }
            }

            if (!lod && s.TrunkHeight > 3f)
            {
                // Lianas: curtains hanging from the underside of the crown.
                for (int k = 0; k < s.Vines; k++)
                {
                    float a = R(0f, 6.28f), rr = R(0.25f, 0.75f);
                    Vector3 p = cc + new Vector3(Mathf.Cos(a) * s.CrownRadii.x * rr, -s.CrownRadii.y * R(0.45f, 0.85f), Mathf.Sin(a) * s.CrownRadii.z * rr);
                    float len = R(3.5f, 7.5f) * Mathf.Clamp(s.CrownRadii.y * 0.25f, 0.8f, 1.6f);
                    Vector3 across = new Vector3(Mathf.Cos(a + 1.57f), 0f, Mathf.Sin(a + 1.57f)) * R(0.8f, 1.25f);
                    DetailQuad(b, p, across, Vector3.down * len, new Vector4(0f, 300f, 511f - 300f, 511f), 0.95f, 0.7f);
                    DetailQuad(b, p, Quaternion.Euler(0f, 90f, 0f) * across, Vector3.down * len * 0.9f, new Vector4(0f, 300f, 511f - 300f, 511f), 0.95f, 0.7f);
                }

                // Epiphytes and moss beards on the trunk / limb junction.
                for (int k = 0; k < s.Epiphytes; k++)
                {
                    float a = R(0f, 6.28f);
                    float y = s.TrunkHeight * R(0.55f, 1.0f);
                    float tt = Mathf.Clamp01(y / Mathf.Max(0.1f, s.TrunkHeight));
                    Vector3 p = new Vector3(top.x * tt * tt, y, top.z * tt * tt) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * s.TopRadius * 0.9f;
                    float size = R(0.7f, 1.2f) * Mathf.Clamp(s.TopRadius * 3.2f, 0.7f, 1.8f);
                    for (int q = 0; q < 3; q++)
                    {
                        Vector3 across = Quaternion.Euler(0f, a * Mathf.Rad2Deg + q * 60f, 0f) * Vector3.right * size * 0.5f;
                        DetailQuad(b, p + Vector3.up * size * 0.45f, across, Vector3.down * size * 0.85f, new Vector4(310f, 511f, 270f, 460f), 0.75f, 0.6f);
                    }

                    if ((k & 1) == 1)
                    {
                        Vector3 across = new Vector3(Mathf.Cos(a + 1.57f), 0f, Mathf.Sin(a + 1.57f)) * size * 0.55f;
                        DetailQuad(b, p, across, Vector3.down * size * R(1.6f, 2.6f), new Vector4(310f, 511f, 0f, 268f), 0.7f, 0.5f);
                    }
                }
            }

            return Save(b.ToMesh(name));
        }

        /// <summary>
        /// Overhead canopy ceiling: a flattened sheet of leaf clusters at a fixed height with holes between clusters (sun reaches the track as dapples),
        /// a few hanging lianas, and no trunk (it reads as the crowns of trees beside the track).
        /// </summary>
        internal static Mesh CanopyCeiling(string name, int seed, float height, float radius, int clusters)
        {
            var rng = new System.Random(seed);
            float R(float a, float z) => a + (float)rng.NextDouble() * (z - a);
            var b = new Builder();
            Vector3 cc = new Vector3(0f, height, 0f);
            Vector3 radii = new Vector3(radius, 2.4f, radius);
            float half = 1.25f;
            for (int k = 0; k < clusters; k++)
            {
                float f = (k + 0.5f) / clusters;
                float ang = k * 2.39996f, rad = Mathf.Sqrt(f);
                Vector3 c = cc + new Vector3(Mathf.Cos(ang) * rad * radius, R(-1.1f, 1.1f) * (1f - rad * 0.5f), Mathf.Sin(ang) * rad * radius);
                float clusterHue = Mathf.Clamp01(0.5f + (Noise(c.x * 0.31f + seed, c.z * 0.31f) - 0.5f));
                int cards = 5 + rng.Next(4);
                for (int m = 0; m < cards; m++)
                {
                    Vector3 off = new Vector3(R(-1f, 1f), R(-0.6f, 0.6f), R(-1f, 1f)) * half * 1.7f;
                    ClusterCard(b, rng, c + off, cc, radii * 1.1f, half * R(0.85f, 1.25f), rng.Next(3), Mathf.Clamp01(clusterHue + R(-0.1f, 0.1f)), 0.55f);
                }
            }

            for (int k = 0; k < 3; k++)
            {
                float a = R(0f, 6.28f), rr = R(0.2f, 0.7f);
                Vector3 p = cc + new Vector3(Mathf.Cos(a) * radius * rr, -R(0.8f, 1.6f), Mathf.Sin(a) * radius * rr);
                Vector3 across = new Vector3(Mathf.Cos(a + 1.57f), 0f, Mathf.Sin(a + 1.57f)) * R(0.8f, 1.2f);
                DetailQuad(b, p, across, Vector3.down * R(3f, 6f), new Vector4(0f, 300f, 511f - 300f, 511f), 0.9f, 0.65f);
            }

            return Save(b.ToMesh(name));
        }

        // ---------------------------------------------------------------- hero scan: leaf rescale

        /// <summary>
        /// The Poly Haven pachira is a 2 m plant: scaled to a 13 m tree its leaves become 1.5 m+. Splits the leaf mesh into its leaf pieces
        /// (connected triangles) and shrinks each toward its attachment point (the piece's vertex nearest the trunk axis).
        /// </summary>
        internal static Mesh ShrinkLeaves(Mesh src, string name, float factor, Vector3 trunkAxisMesh)
        {
            Vector3[] v = src.vertices;
            int[] tris = src.triangles;
            var parent = new int[v.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = Find(tris[i]), c = Find(tris[i + 1]), d = Find(tris[i + 2]);
                if (a != c) parent[c] = a;
                if (a != d) parent[d] = a;
            }

            var pivot = new Dictionary<int, Vector3>();
            var best = new Dictionary<int, float>();
            var count = new Dictionary<int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                int r = Find(i);
                float d = new Vector2(v[i].x - trunkAxisMesh.x, v[i].z - trunkAxisMesh.z).sqrMagnitude;
                count.TryGetValue(r, out int n); count[r] = n + 1;
                if (!best.TryGetValue(r, out float bd) || d < bd) { best[r] = d; pivot[r] = v[i]; }
            }

            var nv = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int r = Find(i);
                nv[i] = count[r] < 3 ? v[i] : pivot[r] + (v[i] - pivot[r]) * factor;
            }

            var m = new Mesh { name = name, indexFormat = src.indexFormat };
            m.vertices = nv;
            m.normals = src.normals;
            m.uv = src.uv;
            if (src.colors.Length == v.Length) m.colors = src.colors;
            m.triangles = tris;
            m.RecalculateBounds();
            Debug.Log($"[VEG] hero leaves {src.name}: {pivot.Count} pieces, {v.Length} verts, shrunk x{factor:F2}");
            return Save(m);
        }
    }
}
