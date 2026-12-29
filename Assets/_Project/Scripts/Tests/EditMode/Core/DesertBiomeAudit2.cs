using System.Text;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests.Core
{
    public sealed class DesertBiomeArcs
    {
        [Test]
        public void DumpArcs()
        {
            var sb = new StringBuilder();
            sb.AppendLine("spiralExit arc " + DesertLayout.TrackArc[DesertLayout.SpiralCount] + " total " + DesertLayout.TrackLength);
            for (int i = 0; i < DesertLayout.Control.Length; i++) sb.AppendLine("ctrl " + i + " arc " + DesertRegionC.ArcAt(i).ToString("0") + " " + DesertLayout.Control[i]);
            sb.AppendLine("A salt " + DesertRegionA.SaltA + ".." + DesertRegionA.SaltB + " volc " + DesertRegionA.VolcA + ".." + DesertRegionA.VolcB + " crest " + DesertRegionA.CrestA + ".." + DesertRegionA.CrestB + " fin " + DesertRegionA.FinA + ".." + DesertRegionA.FinB + " arch " + DesertRegionA.ArchS + " hoodoo " + DesertRegionA.HoodooA + ".." + DesertRegionA.HoodooB);
            sb.AppendLine("Reveals slot " + DesertReveals.SlotA + ".." + DesertReveals.SlotB + " berm " + DesertReveals.BermA + " vista " + DesertReveals.VistaA + ".." + DesertReveals.VistaB);
            sb.AppendLine("Wadi S0 " + DesertWadi.S0 + " fordArc " + DesertLayout.WadiArc + " count " + DesertWadi.Count + " lastArc " + DesertWadi.ArcAt(DesertWadi.Count - 1));
            sb.AppendLine("Canyon chasm " + CanyonSetPieces.ChasmArc + " squeeze " + CanyonSetPieces.SqueezeArc + " drop " + CanyonSetPieces.DropArc0 + ".." + CanyonSetPieces.DropArc1 + " bridge " + CanyonSetPieces.BridgeArc);
            sb.AppendLine("Gorge " + DesertRegionC.GorgeStart + ".." + DesertRegionC.GorgeEnd);
            sb.AppendLine("Beats driftA " + string.Join(",", DesertLayout.DriftStart) + " wall " + DesertLayout.WallArc + " ledge " + DesertLayout.LedgeArc + " temple " + DesertLayout.TempleLedgeArc + " salt " + string.Join(",", DesertLayout.SaltDriftStart));
            foreach (float s in new[] { 7700f, 7760f, 7800f, 7850f, 7900f, 10350f, 10450f, 10500f, 11500f, 11650f, 11700f, 11750f, 11800f, 12650f, 12750f, 12850f, 12950f })
            {
                var f = CanyonSetPieces.At(s);
                sb.AppendLine("arc " + s + " P=" + f.P + " D=" + f.D + " Y=" + f.Y + " ground=" + DesertHeight.Height(f.P.x, f.P.y).ToString("0.0"));
            }
            string dir = System.Environment.GetEnvironmentVariable("FC_AUDIT_OUT");
            if (!string.IsNullOrEmpty(dir)) System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "ARCS.txt"), sb.ToString());
            Assert.Pass(sb.ToString());
        }
    }
}
