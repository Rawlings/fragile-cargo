using System.IO;
using System.Text;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests
{
    public class RoadFitInfo
    {
        [Test]
        public void Info()
        {
            string o = System.Environment.GetEnvironmentVariable("RF_INFO");
            if (string.IsNullOrEmpty(o)) return;
            var sb = new StringBuilder();
            for (int c = 0; c < 9; c++)
            {
                DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k);
                sb.AppendLine("C" + c + " arc " + DesertLayout.TrackArc[k].ToString("0") + " idx " + k);
            }
            var t = DesertLayout.Track;
            for (int i = 0; i < t.Length; i += 6)
            {
                if (DesertLayout.TrackArc[i] < 7650f) continue;
                Vector2 d = (t[Mathf.Min(i + 4, t.Length - 1)] - t[Mathf.Max(i - 4, 0)]).normalized;
                Vector2 d2 = (t[Mathf.Min(i + 12, t.Length - 1)] - t[Mathf.Min(i + 4, t.Length - 1)]).normalized;
                float turn = Vector2.SignedAngle(d, d2);
                sb.AppendLine("arc " + DesertLayout.TrackArc[i].ToString("0") + " xz " + t[i].x.ToString("0") + "," + t[i].y.ToString("0") + " y " + DesertLayout.TrackElev[i].ToString("0.0") + " turn " + turn.ToString("0"));
                if (DesertLayout.TrackArc[i] > 9700f) break;
            }
            sb.AppendLine("RegionA Salt " + DesertRegionA.SaltA + " " + DesertRegionA.SaltB + " Volc " + DesertRegionA.VolcA + " " + DesertRegionA.VolcB + " Wall " + DesertRegionA.WallA + " " + DesertRegionA.WallB + " Crest " + DesertRegionA.CrestA + " " + DesertRegionA.CrestB + " Fin " + DesertRegionA.FinA + " " + DesertRegionA.FinB + " Arch " + DesertRegionA.ArchS + " Hood " + DesertRegionA.HoodooA + " " + DesertRegionA.HoodooB + " Wreck " + DesertRegionA.WreckS);
            for (int i = 0; i < SlapstickTerrain.Sites.Length; i++) sb.AppendLine("Slap " + SlapstickTerrain.Sites[i].Id + " arc " + SlapstickTerrain.Sites[i].Arc);
            File.WriteAllText(o, sb.ToString());
        }
    }
}
