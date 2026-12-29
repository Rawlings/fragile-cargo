using System.IO;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests.Core
{
    public sealed class DuneSeaProbe
    {
        [Test]
        public void Probe()
        {
            string cfg = "/private/tmp/claude-501/ds2/probe.cfg";
            if (!File.Exists(cfg)) return;
            string[] cl = File.ReadAllLines(cfg); string o = cl[0];
            DesertRegionE.Prepare();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("megas " + DesertRegionE.Megas.Length + " arc " + DesertRegionE.ArcLo + ".." + DesertRegionE.ArcHi + " lake " + DesertRegionE.LakeC + " island " + DesertRegionE.IslandC + " floor " + DesertRegionE.PanFloor());
            foreach (var m in DesertRegionE.Megas) sb.AppendLine("mega " + m.X.ToString("F0") + "," + m.Z.ToString("F0") + " H" + m.H.ToString("F0") + " Wd" + m.Wd.ToString("F0") + " N" + m.North);
            for (int i = 1; i < DesertLayout.Track.Length; i++) { float a = DesertLayout.TrackArc[i]; if (a < DesertRegionE.ArcLo || a > DesertRegionE.ArcHi) continue; float g = Mathf.Abs(DesertLayout.TrackElev[i] - DesertLayout.TrackElev[i - 1]) / Mathf.Max(a - DesertLayout.TrackArc[i - 1], 0.1f); if (g > 0.14f) sb.AppendLine("grade " + g.ToString("F2") + " at arc " + a.ToString("F0") + " y " + DesertLayout.TrackElev[i].ToString("F1")); }
            for (int i = 1; i < DesertLayout.Track.Length; i++) { float a = DesertLayout.TrackArc[i]; if (a > 8380f && a < 8660f && i % 2 == 0) sb.AppendLine("prof " + a.ToString("F0") + " " + DesertLayout.TrackElev[i].ToString("F2") + " g " + (Mathf.Abs(DesertLayout.TrackElev[i] - DesertLayout.TrackElev[i - 1]) / Mathf.Max(a - DesertLayout.TrackArc[i - 1], 0.1f)).ToString("F2")); }
            foreach (var q in new[] { new Vector2(-424f, 60f), new Vector2(-418f, 66f) })
            {
                bool nr = DesertLayout.NearestTrack(q, 400f, out float dd, out int ni);
                float mh = 0f; foreach (var m in DesertRegionE.Megas) mh = Mathf.Max(mh, DesertRegionE.MegaH(m, q.x, q.y));
                sb.AppendLine("pt " + q + " near " + nr + " dist " + dd + " megaH " + mh + " entry " + DesertRegionE.EntryWall(q.x, q.y, dd, DesertLayout.TrackArc[Mathf.Max(ni, 0)]) + " apply(10)=" + DesertRegionE.Apply(q.x, q.y, 10f, dd, ni, nr));
            }
            File.WriteAllText(o + ".txt", sb.ToString());
            float x0 = -900f, x1 = 300f, z0 = 50f, z1 = 800f, st = 3f;
            string bx = cl.Length > 1 ? cl[1] : null; if (!string.IsNullOrEmpty(bx)) { var q = bx.Split(','); x0 = float.Parse(q[0]); x1 = float.Parse(q[1]); z0 = float.Parse(q[2]); z1 = float.Parse(q[3]); st = float.Parse(q[4]); }
            int nx = (int)((x1 - x0) / st), nz = (int)((z1 - z0) / st);
            var buf = new byte[nx * nz * 4];
            var fl = new float[nx * nz];
            System.Threading.Tasks.Parallel.For(0, nz, j => { for (int i = 0; i < nx; i++) fl[j * nx + i] = DesertHeight.Height(x0 + i * st, z1 - j * st); });
            System.Buffer.BlockCopy(fl, 0, buf, 0, buf.Length);
            File.WriteAllBytes(o + ".f32", buf);
            bool was = DesertRegionE.Enabled; DesertRegionE.Enabled = false;
            var f0 = new float[nx * nz];
            System.Threading.Tasks.Parallel.For(0, nz, j => { for (int i = 0; i < nx; i++) f0[j * nx + i] = DesertHeight.Height(x0 + i * st, z1 - j * st); });
            DesertRegionE.Enabled = was;
            var b0 = new byte[nx * nz * 4]; System.Buffer.BlockCopy(f0, 0, b0, 0, b0.Length); File.WriteAllBytes(o + ".off.f32", b0);
            // road track overlay
            var sr = new System.Text.StringBuilder(); sr.AppendLine(nx + " " + nz + " " + x0 + " " + z1 + " " + st);
            for (int i = 0; i < DesertLayout.Track.Length; i++) if (DesertLayout.TrackArc[i] > 8300f && DesertLayout.TrackArc[i] < 9150f) sr.AppendLine(DesertLayout.Track[i].x + " " + DesertLayout.Track[i].y + " " + DesertLayout.TrackArc[i]);
            File.WriteAllText(o + ".road", sr.ToString());
            // worst slopes
            float worst = 0f; Vector2 wp = Vector2.zero; float worstNear = 0f;
            for (int j = 1; j < nz - 1; j++) for (int i = 1; i < nx - 1; i++)
            {
                float gx = (fl[j * nx + i + 1] - fl[j * nx + i - 1]) / (2 * st), gz = (fl[(j + 1) * nx + i] - fl[(j - 1) * nx + i]) / (2 * st);
                float sl = Mathf.Sqrt(gx * gx + gz * gz); if (sl > worst) { worst = sl; wp = new Vector2(x0 + i * st, z1 - j * st); }
            }
            File.AppendAllText(o + ".txt", "worst slope " + worst + " at " + wp + "\n");
        }
    }
}
