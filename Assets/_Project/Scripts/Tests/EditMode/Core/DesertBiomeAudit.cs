using System.Text;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests.Core
{
    /// <summary>Lane BIOMES: prints which terrain components touch each stretch of the route (diagnostic; writes BIOME_AUDIT.txt to the env dir FC_AUDIT_OUT when set).</summary>
    public sealed class DesertBiomeAudit
    {
        [Test]
        public void DumpFootprints()
        {
            string[] names = { "A", "R", "B", "C", "D", "W", "K", "Y", "S", "X", "V" };
            var sb = new StringBuilder();
            sb.AppendLine("arc  ctrl  | A=RegionA R=Reveals B=RegionB C=RegionC D=RegionD W=Wadi K=CanyonWall Y=CityRim S=Slapstick X=CanyonCuts V=VistaDepth  (lowercase = >1.5 m only beyond 60 m lateral)");
            float total = DesertLayout.TrackLength;
            for (float s = 0f; s < total; s += 25f)
            {
                var f = CanyonSetPieces.At(s);
                var near = new float[names.Length]; var far = new float[names.Length];
                foreach (float l in new[] { -250f, -170f, -110f, -60f, -30f, 30f, 60f, 110f, 170f, 250f })
                {
                    Vector2 p = f.P + f.R * l;
                    DesertLayout.NearestTrack(p, DesertHeight.FarRange, out float dist, out int idx);
                    float[] v =
                    {
                        DesertRegionA.Delta(p.x, p.y, idx), DesertReveals.Delta(p.x, p.y, idx), DesertRegionB.Delta(p.x, p.y, dist, idx, 10f),
                        DesertRegionC.Apply(p.x, p.y, 10f, dist, idx, true) - 10f, DesertRegionD.Apply(p.x, p.y, 10f, dist, idx, true) - 10f,
                        DesertWadi.Apply(p.x, p.y, 10f, dist, DesertHeight.CorridorHalf) - 10f, DesertHeight.CanyonWall(p.x, p.y, dist),
                        DesertHeight.CityRim(p.x, p.y), SlapstickTerrain.Delta(p.x, p.y), -CanyonSetPieces.Cut(p.x, p.y), -DesertReveals.VistaDepth(p.x, p.y),
                    };
                    var Z = DesertBiomes.Zone.Wadi; int ni = dist < DesertHeight.FarRange ? idx : -1;
                    float Mk(DesertBiomes.Zone a, DesertBiomes.Zone b) => DesertBiomes.Mask(a, b, ni, dist);
                    float[] mk = { Mk(DesertBiomes.Zone.SaltFlat, DesertBiomes.Zone.DuneSea), Mathf.Max(Mk(DesertBiomes.Zone.DuneSea, DesertBiomes.Zone.DuneSea), Mk(DesertBiomes.Zone.Badlands, DesertBiomes.Zone.Badlands)), Mk(DesertBiomes.Zone.Badlands, DesertBiomes.Zone.Badlands), 1f,
                        Mk(DesertBiomes.Zone.DuneSea, DesertBiomes.Zone.DuneSea), Mk(Z, Z), Mk(DesertBiomes.Zone.Canyon, DesertBiomes.Zone.Canyon), Mk(DesertBiomes.Zone.SunkenCity, DesertBiomes.Zone.SunkenCity), 1f, 1f, Mk(DesertBiomes.Zone.Badlands, DesertBiomes.Zone.Badlands) };
                    for (int i = 0; i < v.Length; i++)
                    {
                        float a = Mathf.Abs(v[i]) * mk[i];
                        if (Mathf.Abs(l) <= 60f) near[i] = Mathf.Max(near[i], a); else far[i] = Mathf.Max(far[i], a);
                    }
                }
                int ci = 0; for (int i = 0; i < DesertLayout.Control.Length; i++) { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[i].x, DesertLayout.Control[i].z), 80f, out _, out int k); if (DesertLayout.TrackArc[k] <= s) ci = i; }
                var line = new StringBuilder();
                for (int i = 0; i < names.Length; i++) line.Append(near[i] > 1.5f ? names[i] : far[i] > 1.5f ? names[i].ToLower() : ".");
                sb.AppendLine(s.ToString("0000") + "  c" + ci.ToString("00") + "  " + line);
            }
            string dir = System.Environment.GetEnvironmentVariable("FC_AUDIT_OUT");
            if (!string.IsNullOrEmpty(dir)) System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "BIOME_AUDIT.txt"), sb.ToString());
            Assert.Pass(sb.ToString());
        }
    }
}
