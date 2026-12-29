using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.Game.Tests
{
    /// <summary>GROUNDFIX: a terrain layer with a missing albedo or normal renders as Unity's grey checkerboard (the crater-gate blocker). Every desert layer must resolve both textures.</summary>
    public class DesertTerrainLayerTests
    {
        private static readonly string[] Names = { "SandBase", "SandPale", "Rock", "Road", "Salt", "Cinder", "CrackedMud", "Gravel" };

        [Test]
        public void EveryDesertTerrainLayerHasAlbedoAndNormal()
        {
            foreach (string n in Names)
            {
                string path = "Assets/_Project/Art/Terrain/Layers/Desert_" + n + ".terrainlayer";
                var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                Assert.IsNotNull(l, path + " missing");
                Assert.IsNotNull(l.diffuseTexture, n + " albedo is null (grey checkerboard)");
                Assert.IsNotNull(l.normalMapTexture, n + " normal is null");
            }
        }
    }
}
