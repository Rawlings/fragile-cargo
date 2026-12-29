using System.IO;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests
{
    /// <summary>Dev aid (lane ROADFIT): writes a hillshade PPM of the first road stretch to .local/roadfit.ppm when env RF_DUMP is set.</summary>
    public class RoadFitDump
    {
        [Test]
        public void Dump()
        {
            string o = System.Environment.GetEnvironmentVariable("RF_DUMP");
            if (string.IsNullOrEmpty(o)) return;
            float x0 = -560f, x1 = 320f, z0 = 180f, z1 = 900f, cs = 4f;
            string box = System.Environment.GetEnvironmentVariable("RF_BOX");
            if (!string.IsNullOrEmpty(box)) { var q = box.Split(','); x0 = float.Parse(q[0]); x1 = float.Parse(q[1]); z0 = float.Parse(q[2]); z1 = float.Parse(q[3]); cs = float.Parse(q[4]); }
            int w = (int)((x1 - x0) / cs), h = (int)((z1 - z0) / cs);
            var H = new float[w, h];
            for (int i = 0; i < w; i++) for (int j = 0; j < h; j++) H[i, j] = DesertHeight.Height(x0 + i * cs, z0 + j * cs);
            var worst = new System.Collections.Generic.List<string>(); int steep = 0, cells = 0;
            for (int i = 1; i < w - 1; i++) for (int j = 1; j < h - 1; j++)
            {
                float dx = (H[i + 1, j] - H[i - 1, j]) / (2 * cs), dz = (H[i, j + 1] - H[i, j - 1]) / (2 * cs), sl = Mathf.Sqrt(dx * dx + dz * dz);
                DesertLayout.NearestTrack(new Vector2(x0 + i * cs, z0 + j * cs), 60f, out float dd, out int ti);
                if (dd > 45f || DesertLayout.TrackArc[ti] < 8100f || DesertLayout.TrackArc[ti] > 9000f) continue;
                cells++; if (sl > 0.55f) { steep++; if (steep % 25 == 1) worst.Add((x0 + i * cs).ToString("0") + "," + (z0 + j * cs).ToString("0") + " slope " + sl.ToString("0.00") + " dRoad " + dd.ToString("0") + " arc " + DesertLayout.TrackArc[ti].ToString("0")); }
            }
            File.WriteAllText(o + ".txt", "steep>0.55 cells within 45 m of road (arc 8100-9000): " + steep + " / " + cells + "\n" + string.Join("\n", worst));
            var px = new byte[w * h * 3];
            for (int i = 1; i < w - 1; i++) for (int j = 1; j < h - 1; j++)
            {
                float dx = (H[i + 1, j] - H[i - 1, j]) / (2 * cs), dz = (H[i, j + 1] - H[i, j - 1]) / (2 * cs);
                float sh = Mathf.Clamp01(0.55f + (-dx * 0.7f + dz * 0.7f) * 0.9f);
                float slope = Mathf.Sqrt(dx * dx + dz * dz);
                float t = Mathf.Clamp01(H[i, j] / 90f);
                float r = Mathf.Lerp(0.55f, 0.95f, t) * sh, g = Mathf.Lerp(0.45f, 0.85f, t) * sh, b = Mathf.Lerp(0.3f, 0.8f, t) * sh;
                if (slope > 0.6f) { r = 1f; g *= 0.3f; b *= 0.3f; } else if (slope > 0.4f) { r = Mathf.Min(1f, r + 0.3f); g *= 0.6f; }
                int k = ((h - 1 - j) * w + i) * 3; px[k] = (byte)(r * 255); px[k + 1] = (byte)(g * 255); px[k + 2] = (byte)(b * 255);
            }
            foreach (var p in DesertLayout.Track)
            {
                int i = (int)((p.x - x0) / cs), j = (int)((p.y - z0) / cs);
                if (i < 1 || j < 1 || i >= w - 1 || j >= h - 1) continue;
                int k = ((h - 1 - j) * w + i) * 3; px[k] = 0; px[k + 1] = 80; px[k + 2] = 255;
            }
            using (var f = File.Create(o)) { var hd = System.Text.Encoding.ASCII.GetBytes("P6\n" + w + " " + h + "\n255\n"); f.Write(hd, 0, hd.Length); f.Write(px, 0, px.Length); }
        }
    }
}
