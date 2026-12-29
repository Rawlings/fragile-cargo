using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Imports the Quaternius Universal Base Characters (CC0, git-ignored) as Humanoid rigs so the existing humanoid clips (Idle/Walk/Run/Sit...) retarget onto them. No imported materials: <see cref="QuaterniusCharacters"/> builds URP ones.</summary>
    public sealed class QuaterniusImport : AssetPostprocessor
    {
        public const string Root = "Assets/_Project/Art/Characters/Quaternius/";

        public override uint GetVersion() => 2;

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            var imp = (ModelImporter)assetImporter;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importCameras = false; imp.importLights = false;
            imp.globalScale = 1f;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.importBlendShapes = true; imp.isReadable = true;
            imp.animationType = assetPath.Contains("/Hair/") ? ModelImporterAnimationType.None : ModelImporterAnimationType.Human;
            if (imp.animationType == ModelImporterAnimationType.Human) imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var ti = (TextureImporter)assetImporter;
            string n = System.IO.Path.GetFileName(assetPath);
            if (n.Contains("Normal")) ti.textureType = TextureImporterType.NormalMap;
            else if (n.Contains("Roughness")) ti.sRGBTexture = false;
            ti.maxTextureSize = 2048; ti.anisoLevel = 4; ti.mipmapEnabled = true;
        }
    }
}
