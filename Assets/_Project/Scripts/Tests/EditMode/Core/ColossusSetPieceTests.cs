using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Tests
{
    /// <summary>COLOSSUS lane (2026-12-16): the Blender statue (Tools/blender/props_colossus.py, manifest_colossus.json) must agree with what DesertExtendBuild / DesertExtend place.</summary>
    public class ColossusSetPieceTests
    {
        private static string Manifest([CallerFilePath] string here = "")
        {
            string dir = Path.GetDirectoryName(here); for (int i = 0; i < 5; i++) dir = Path.GetDirectoryName(dir);
            string path = Path.Combine(Path.GetDirectoryName(dir), "Assets", "_Project", "Art", "Own", "Desert", "manifest_colossus.json");
            Assert.IsTrue(File.Exists(path), "run Tools/blender/props_colossus.py: " + path); return path;
        }

        private static float Num(string json, string piece, string key)
        {
            string scope = piece == null ? json : json.Substring(json.IndexOf("\"" + piece + "\"", System.StringComparison.Ordinal));
            Match m = Regex.Match(scope, "\"" + key + "\":\\s*(-?[0-9.]+)", RegexOptions.Singleline);
            Assert.IsTrue(m.Success, key + " missing for " + piece);
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static float[] Vec(string json, string piece, string key)
        {
            string scope = json.Substring(json.IndexOf("\"" + piece + "\"", System.StringComparison.Ordinal));
            Match m = Regex.Match(scope, "\"" + key + "\":\\s*\\[\\s*(-?[0-9.]+),\\s*(-?[0-9.]+),\\s*(-?[0-9.]+)", RegexOptions.Singleline);
            Assert.IsTrue(m.Success, key + " missing for " + piece);
            return new[] { float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) };
        }

        [Test]
        public void TriangleBudgetsAndScale()
        {
            string j = File.ReadAllText(Manifest());
            Assert.That(Num(j, DesertExtend.ColossusBody, "tris"), Is.InRange(20000, 32000), "body 20-32k tris (LOD0; LOD1 ~9k via DesertLods)");
            Assert.That(Num(j, DesertExtend.ColossusHead, "tris"), Is.InRange(12000, 20000), "hero head 12-20k tris (LOD0; LOD1 ~6k via DesertLods)");
            Assert.That(Num(j, "_placement", "statue_height_m"), Is.InRange(30f, 38f), "a 30+ m giant (old greybox ~39 m with the raised hand)");
        }

        [Test]
        public void PiecesShareTheBodyOriginAndSitOnTheGround()
        {
            string j = File.ReadAllText(Manifest());
            float[] bodyMin = Vec(j, DesertExtend.ColossusBody, "min"), bodyMax = Vec(j, DesertExtend.ColossusBody, "max"), headMin = Vec(j, DesertExtend.ColossusHead, "min"), headMax = Vec(j, DesertExtend.ColossusHead, "max");
            Assert.AreEqual(0f, bodyMin[2], 0.01f, "body lowest point on z = 0 (same pivot rule as every Own_* prop)");
            Assert.That(headMin[2], Is.GreaterThan(bodyMax[2] * 0.5f), "head floats above the torso, not beside the throne");
            Assert.That(Mathf.Abs((headMin[0] + headMax[0]) * 0.5f), Is.LessThan(1f), "head on the statue axis (x = 0)");
            Assert.That(Mathf.Abs((bodyMin[0] + bodyMax[0]) * 0.5f), Is.LessThan(8f), "body axis near x = 0 (fallen forearm may pull the bbox)");
        }

        [Test]
        public void SinkFootprintAndSandAgreeWithPlacementCode()
        {
            string j = File.ReadAllText(Manifest());
            Assert.AreEqual(DesertExtend.ColossusSink, Num(j, "_placement", "sink_m"), 1e-3f, "DesertExtend.ColossusSink == manifest sink (sand rim ground line)");
            Assert.AreEqual(DesertExtend.ColossusFootprint, Num(j, "_placement", "footprint_m"), 1e-3f);
            float height = Num(j, "_placement", "statue_height_m");
            Assert.Less(DesertExtend.ColossusSink, height * 0.2f, "half-buried look comes from the sand, not from sinking the model");
            float[] sMin = Vec(j, DesertExtend.ColossusSand, "min"), sMax = Vec(j, DesertExtend.ColossusSand, "max");
            Assert.That(sMin[2], Is.LessThan(DesertExtend.ColossusSink - 0.5f), "sand rim tucks under the terrain (no floating plate)");
            Assert.That(sMax[2], Is.GreaterThan(DesertExtend.ColossusSink + 2.5f), "a real drift against the throne");
            float sandR = Num(j, "_placement", "sand_radius_m");
            Assert.GreaterOrEqual(sandR, DesertExtend.ColossusFootprint * 1.5f, "the drift extends well beyond the 4-sample ground footprint");
            Assert.Greater(DesertExtend.ColossusSide - sandR, 20f, "the drift must not reach the road");
            float[] bMax = Vec(j, DesertExtend.ColossusBody, "max");
            Assert.LessOrEqual(Mathf.Max(bMax[0], bMax[1]), sandR + 1f, "fallen forearm lies on the sand, not beyond it");
        }

        [Test]
        public void SightCorridorKeepsTheCameraLineClear()
        {
            Vector2 road = new Vector2(0f, 0f), statue = new Vector2(DesertExtend.ColossusSide, 0f);
            Assert.IsTrue(DesertExtend.BlocksColossusView(new Vector2(30f, 12f), road, statue, true), "tall prop 12 m off the line blocks");
            Assert.IsFalse(DesertExtend.BlocksColossusView(new Vector2(30f, 12f), road, statue, false), "low rubble 12 m off the line is fine");
            Assert.IsFalse(DesertExtend.BlocksColossusView(new Vector2(30f, 20f), road, statue, true));
            Assert.IsTrue(DesertExtend.BlocksColossusView(new Vector2(0f, 14f), road, statue, true), "the avenue obelisk beside the camera (side 14 m, same arc) was the old blocker");
            Assert.AreEqual(5f, DesertExtend.DistToSegment(new Vector2(-4f, 3f), road, statue), 1e-4f, "beyond the segment end: distance to the end point");
        }
    }
}
