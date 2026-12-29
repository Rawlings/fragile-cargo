using System.IO;
using System.Text;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests
{
    public class RoadFitProbe
    {
        [Test]
        public void Probe()
        {
            string o = System.Environment.GetEnvironmentVariable("RF_PROBE");
            if (string.IsNullOrEmpty(o)) return;
            var sb = new StringBuilder();
            for (float z = 540f; z <= 580f; z += 2f)
            {
                float x = -200f;
                DesertLayout.NearestTrack(new Vector2(x, z), 400f, out float dist, out int ni);
                sb.AppendLine("z " + z + " H " + DesertHeight.Height(x, z).ToString("0.00") + " dist " + dist.ToString("0.0") + " ni " + ni + " regionA " + DesertRegionA.Delta(x, z, ni).ToString("0.00") + " slap " + SlapstickTerrain.Delta(x, z).ToString("0.00") + " cut " + CanyonSetPieces.Cut(x, z).ToString("0.00") + " regB " + DesertRegionB.Delta(x, z, dist, ni, 0f).ToString("0.00") + " beats " + DesertBeats.Ripple(x, z).ToString("0.00") + " drift " + DesertBeats.DriftWeight(ni, dist).ToString("0.00"));
            }
            File.WriteAllText(o, sb.ToString());
        }
    }
}
