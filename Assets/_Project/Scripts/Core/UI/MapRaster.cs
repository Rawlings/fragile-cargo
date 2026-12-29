using System.Threading.Tasks;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Core.UI
{
    /// <summary>
    /// Pure-data top-down map of a level (<see cref="LevelContext.Current"/>): hill-shaded relief, water, the track and the bridges, rendered from its
    /// <see cref="ILevel"/> (no scene needed). The editor bakes it once to Resources/UI/Map/MapBase.png; the game falls back to a small runtime render when that file is missing.
    /// World mapping: pixel (0,0) = (MinX, MinZ), x to the right, z up.
    /// </summary>
    public static class MapRaster
    {
        public static float WorldW => LevelContext.Current.MaxX - LevelContext.Current.MinX; // Amazon 1500 m
        public static float WorldH => LevelContext.Current.MaxZ - LevelContext.Current.MinZ; // Amazon 1920 m

        public static int HeightFor(int width) => HeightFor(LevelContext.Current, width);

        public static int HeightFor(ILevel level, int width) => Mathf.RoundToInt(width * (level.MaxZ - level.MinZ) / (level.MaxX - level.MinX));

        public static Vector2 WorldToUv(float x, float z) => WorldToUv(LevelContext.Current, x, z);

        public static Vector2 WorldToUv(ILevel level, float x, float z) => new Vector2((x - level.MinX) / (level.MaxX - level.MinX), (z - level.MinZ) / (level.MaxZ - level.MinZ));

        private static readonly Color32 Outline = new Color32(70, 48, 30, 255);
        private static readonly Color32 TrackFill = new Color32(236, 207, 150, 255);
        private static readonly Color32 BridgeFill = new Color32(250, 244, 226, 255);
        private static readonly Color32 BridgeBroken = new Color32(217, 80, 56, 255);

        public static Color32[] Render(int width) => Render(LevelContext.Current, width);

        public static Color32[] Render(ILevel level, int width)
        {
            int w = width, h = HeightFor(level, width);
            float worldW = level.MaxX - level.MinX;
            float mpp = worldW / w;
            bool amazon = ReferenceEquals(level, AmazonLevel.Instance); // the Amazon keeps its hand-tuned river and jungle palette
            if (amazon) AmazonHeight.Prepare();
            float minX = level.MinX, minZ = level.MinZ;
            var hgt = new float[w * h];
            Parallel.For(0, h, row =>
            {
                float z = minZ + (row + 0.5f) * mpp;
                for (int col = 0; col < w; col++) hgt[row * w + col] = level.HeightAt(minX + (col + 0.5f) * mpp, z);
            });

            float lo = -2f, hi = 96f; // Amazon relief range
            if (!amazon)
            {
                lo = float.MaxValue; hi = float.MinValue;
                for (int i = 0; i < hgt.Length; i++) { if (hgt[i] < lo) lo = hgt[i]; if (hgt[i] > hi) hi = hgt[i]; }
                if (hi - lo < 1f) hi = lo + 1f;
            }

            float waterY = level.WaterY;
            TrackCrossing[] crossings = level.Crossings;

            var smooth = new float[w * h]; // 5x5 box blur: the terrain's 10 m cells would otherwise show as a hatch in the shading
            Parallel.For(0, h, row =>
            {
                for (int col = 0; col < w; col++)
                {
                    float sum = 0f; int cnt = 0;
                    for (int oy = -2; oy <= 2; oy++)
                        for (int ox = -2; ox <= 2; ox++)
                        {
                            int yy = row + oy, xx = col + ox;
                            if (yy < 0 || yy >= h || xx < 0 || xx >= w) continue;
                            sum += hgt[yy * w + xx]; cnt++;
                        }

                    smooth[row * w + col] = sum / cnt;
                }
            });

            var px = new Color32[w * h];
            var water = new bool[w * h];
            Parallel.For(0, h, row =>
            {
                float z = minZ + (row + 0.5f) * mpp;
                for (int col = 0; col < w; col++)
                {
                    int i = row * w + col;
                    float x = minX + (col + 0.5f) * mpp;
                    float e = hgt[i];
                    int cl = col > 0 ? i - 1 : i, cr = col < w - 1 ? i + 1 : i, rd = row > 0 ? i - w : i, ru = row < h - 1 ? i + w : i;
                    float gx = (smooth[cr] - smooth[cl]) / (2f * mpp), gz = (smooth[ru] - smooth[rd]) / (2f * mpp);
                    float shade = Mathf.Clamp(0.5f + (gx * 0.7f - gz * 0.7f) * 1.8f, 0.18f, 0.95f); // light from the north-west

                    bool isWater;
                    if (amazon) isWater = e < -0.15f && Mathf.Abs(z - AmazonHeight.RiverCenterAt(x)) < AmazonHeight.RiverHalfAt(x, z - AmazonHeight.RiverCenterAt(x)) + 6f;
                    else isWater = !float.IsNegativeInfinity(waterY) && e < waterY - 0.15f && level.InWaterZone(new Vector3(x, e, z));
                    for (int c = 0; c < crossings.Length && !isWater; c++)
                    {
                        TrackCrossing cr0 = crossings[c];
                        float dx = x - cr0.Center.x, dz = z - cr0.Center.y;
                        float across = Mathf.Abs(dx * cr0.Dir.x + dz * cr0.Dir.y); // distance from the creek's centre line, measured along the track
                        if (dx * dx + dz * dz < 170f * 170f && across < cr0.Width * 0.5f + 1.5f && e <= cr0.DeckY - cr0.Depth + 0.7f + 0.5f) isWater = true;
                    }

                    water[i] = isWater;
                    Color rgb;
                    if (isWater)
                    {
                        float depth = Mathf.Clamp01((-e + 1f) / 4f);
                        rgb = Color.Lerp(new Color(0.34f, 0.60f, 0.68f), new Color(0.16f, 0.36f, 0.50f), depth) * (0.8f + 0.2f * shade);
                    }
                    else
                    {
                        float t = Mathf.Clamp01((e - lo) / (hi - lo));
                        float n = AmazonHeight.ValueNoise(x * 0.035f, z * 0.035f, 7) * 0.6f + AmazonHeight.ValueNoise(x * 0.12f, z * 0.12f, 11) * 0.4f;
                        Color low = new Color(0.20f, 0.36f, 0.17f), mid = new Color(0.34f, 0.47f, 0.22f), high = new Color(0.62f, 0.56f, 0.38f);
                        if (!amazon) { low = new Color(0.72f, 0.60f, 0.40f); mid = new Color(0.80f, 0.66f, 0.42f); high = new Color(0.62f, 0.44f, 0.30f); } // sand to rock
                        Color baseC = t < 0.45f ? Color.Lerp(low, mid, t / 0.45f) : Color.Lerp(mid, high, (t - 0.45f) / 0.55f);
                        baseC *= 0.86f + 0.22f * n; // canopy mottling
                        rgb = baseC * (0.45f + 0.85f * shade);
                        if (amazon && e < 0.6f && e > -0.2f && Mathf.Abs(z - AmazonHeight.RiverCenterAt(x)) < AmazonHeight.RiverHalfAt(x, z - AmazonHeight.RiverCenterAt(x)) + 10f) rgb = Color.Lerp(rgb, new Color(0.72f, 0.64f, 0.46f), 0.5f); // quay / bank sand
                    }

                    px[i] = new Color32((byte)(Mathf.Clamp01(rgb.r) * 255f), (byte)(Mathf.Clamp01(rgb.g) * 255f), (byte)(Mathf.Clamp01(rgb.b) * 255f), 255);
                }
            });

            // coast-line: a lighter rim where water meets land
            var rim = new Color32(214, 226, 200, 255);
            for (int row = 1; row < h - 1; row++)
                for (int col = 1; col < w - 1; col++)
                {
                    int i = row * w + col;
                    if (water[i] || !(water[i - 1] || water[i + 1] || water[i - w] || water[i + w])) continue;
                    px[i] = Color32.Lerp(px[i], rim, 0.55f);
                }

            // track: dark casing, then the tan ribbon
            Vector2[] tr = level.Track;
            for (int i = 0; i < tr.Length; i++) Stamp(level, px, w, h, tr[i].x, tr[i].y, 7.5f, Outline);
            for (int i = 0; i < tr.Length; i++) Stamp(level, px, w, h, tr[i].x, tr[i].y, 5.2f, TrackFill);

            // bridges: cream bars across the track (red broken one with a gap)
            for (int c = 0; c < crossings.Length; c++)
            {
                TrackCrossing cr = crossings[c];
                float half = cr.Width * 0.5f + 5f, step = mpp * 0.5f;
                for (float s = -half; s <= half; s += step) Stamp(level, px, w, h, cr.Center.x + cr.Dir.x * s, cr.Center.y + cr.Dir.y * s, 8.5f, Outline);
                for (float s = -half; s <= half; s += step)
                {
                    bool gap = cr.Broken && Mathf.Abs(s) < cr.Width * 0.25f;
                    Stamp(level, px, w, h, cr.Center.x + cr.Dir.x * s, cr.Center.y + cr.Dir.y * s, 6.2f, gap ? BridgeBroken : BridgeFill);
                }
            }

            return px;
        }

        private static void Stamp(ILevel level, Color32[] px, int w, int h, float wx, float wz, float radiusM, Color32 colour)
        {
            float mpp = (level.MaxX - level.MinX) / w, cx = (wx - level.MinX) / mpp - 0.5f, cy = (wz - level.MinZ) / mpp - 0.5f, r = radiusM / mpp;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 1));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0f) continue;
                    px[y * w + x] = a >= 1f ? colour : Color32.Lerp(px[y * w + x], colour, a);
                }
        }
    }
}
