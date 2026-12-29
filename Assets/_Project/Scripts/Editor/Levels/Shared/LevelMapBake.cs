using System.IO;
using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Bakes the minimap / large-map base image (pure data from the level's ILevel via MapRaster) to
    /// Assets/_Project/Art/UI/Resources/UI/Map/MapBase.png (a Resources folder so the player can load it as "UI/Map/MapBase").
    /// The lead calls <see cref="Build"/> from the scene builder; menu: Fragile Cargo > Level > Bake Map. Binary art stays uncommitted.
    /// </summary>
    public static class LevelMapBake
    {
        public const string Path = "Assets/_Project/Art/UI/Resources/UI/Map/MapBase.png";
        public const int Width = 1200; // 1.25 m per pixel over the 1500 m wide level; height follows the aspect (1536)

        [MenuItem("Fragile Cargo/Level/Bake Map")]
        public static void Run() => Build();

        public static void Build() => Build(AmazonLevel.Instance);

        /// <summary>Amazon -> MapBase.png; any other level -> MapBase_&lt;Name&gt;.png beside it (Resources "UI/Map/MapBase_&lt;Name&gt;").</summary>
        public static void Build(ILevel level)
        {
            bool amazon = level is AmazonLevel;
            string path = amazon ? Path : System.IO.Path.GetDirectoryName(Path).Replace('\\', '/') + "/MapBase_" + level.Name + ".png";
            int h = MapRaster.HeightFor(level, Width);
            var tex = new Texture2D(Width, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(MapRaster.Render(level, Width));
            tex.Apply(false);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }

            Debug.Log("LevelMapBake: wrote " + path + " (" + Width + "x" + h + ")");
        }
    }
}
