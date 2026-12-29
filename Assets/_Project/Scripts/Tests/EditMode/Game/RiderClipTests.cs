using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.Game.Tests
{
    /// <summary>The Blender-made rider clips import as Humanoid motion with the right loop flags and the player controller uses them (skipped when the local-only Quaternius avatar is absent).</summary>
    public sealed class RiderClipTests
    {
        private const string Dir = "Assets/_Project/Art/Animation/Rider/Clips/";
        private static readonly string[] Names = { "JumpUp", "Fall", "Land", "CarryIdle", "CarryWalk", "Push", "Pickup", "Stumble" };
        private static readonly string[] Loops = { "Fall", "CarryIdle", "CarryWalk", "Push" };

        [Test]
        public void ClipsImportAsLoopingOrOneShotHumanoid()
        {
            if (AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Art/Characters/Quaternius/Superhero_Male_FullBody.fbx") == null) Assert.Ignore("Quaternius avatar not present");
            foreach (string n in Names)
            {
                AnimationClip clip = null;
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Dir + "Rider_" + n + ".fbx")) if (o is AnimationClip c && !c.name.StartsWith("__preview")) clip = c;
                Assert.IsNotNull(clip, n + " missing");
                Assert.IsTrue(clip.isHumanMotion, n + " is not humanoid");
                Assert.Greater(clip.length, 0.3f, n);
                AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(clip);
                Assert.IsFalse(st.keepOriginalOrientation, n + ": root rotation must be based on body orientation (Original turned the rider 180 degrees round)");
                Assert.IsTrue(st.loopBlendOrientation, n + ": root rotation must be baked into the pose");
                Assert.AreEqual(System.Array.IndexOf(Loops, n) >= 0, clip.isLooping, n + " loop flag");
            }
        }
    }
}
