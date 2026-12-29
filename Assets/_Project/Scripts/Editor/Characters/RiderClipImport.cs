using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Blender-authored rider clips (Tools/blender/make_rider_anims.py) import as Humanoid, retargeted onto the Quaternius Superhero rig. Loop flags come from the clip name list.</summary>
    public sealed class RiderClipImport : AssetPostprocessor
    {
        public const string Dir = "Assets/_Project/Art/Animation/Rider/Clips/";
        private static readonly string[] Loops = { "Fall", "StandIdle", "CarryIdle", "CarryWalk", "Push" };

        public override uint GetVersion() => 5;

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Dir)) return;
            var imp = (ModelImporter)assetImporter;
            imp.importAnimation = true;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; // same bone names as the Quaternius rig, so Humanoid retargets (copying its avatar fails: the clip FBX has no Armature root)
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        // defaultClipAnimations is empty during pre-processing on a first import, so loop flags are applied to the finished clip instead
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (!assetPath.StartsWith(Dir) || clip.name.StartsWith("__preview")) return;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath).Replace("Rider_", "");
            bool loop = System.Array.IndexOf(Loops, name) >= 0;
            AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(clip);
            st.loopTime = loop;
            // Root rotation: baked into the pose and based on the BODY orientation. "Original" kept the facing the clip was authored with, which was 180 degrees off the game's own clips (the whole rider turned round when a state played).
            st.loopBlendOrientation = true; st.keepOriginalOrientation = false; st.orientationOffsetY = 0f;
            st.loopBlendPositionY = true; st.keepOriginalPositionY = true;   // hip height changes (crouch, jump tuck) stay in the pose
            st.loopBlendPositionXZ = true; st.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, st);
        }
    }
}
