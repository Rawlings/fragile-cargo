using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FragileCargo.EditorTools
{
    /// <summary>Renders every Blender-made rider clip on the REAL in-game character (Humanoid retarget, same as the player) to Logs/clip_preview/<Clip>_<side|front>_<i>.png so it can be compared with Blender's own render.
    /// Run: Unity -batchmode -projectPath . -executeMethod FragileCargo.EditorTools.RiderClipPreview.Run (graphics on, no -nographics).</summary>
    public static class RiderClipPreview
    {
        private static readonly string[] Names = { "JumpUp", "Fall", "Land", "CarryIdle", "CarryWalk", "Push", "Pickup", "Stumble" };
        private static readonly string[] Loops = { "Fall", "CarryIdle", "CarryWalk", "Push" };

        public static void Run()
        {
            string outDir = Path.GetFullPath("Logs/clip_preview");
            Directory.CreateDirectory(outDir);
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var root = new GameObject("Preview").transform;
            GameObject character = QuaterniusCharacters.Spawn(0, root, 1.8f);
            if (character == null) { Debug.LogError("[ClipPreview] character not available"); EditorApplication.Exit(2); return; }
            Animator animator = character.GetComponent<Animator>() ?? character.GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true; animator.Rebind();
            Debug.Log("[ClipPreview] animator avatar=" + (animator.avatar != null ? animator.avatar.name + " human=" + animator.avatar.isHuman : "NONE") + " valid=" + (animator.avatar != null && animator.avatar.isValid));
            foreach (SkinnedMeshRenderer smr in character.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { smr.updateWhenOffscreen = true; smr.forceMatrixRecalculationPerRender = true; }
            var lightGo = new GameObject("Light"); var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.3f; lightGo.transform.rotation = Quaternion.Euler(40, -30, 0);
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 1.25f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.44f, 0.47f, 0.5f);
            var rt = new RenderTexture(320, 420, 24); cam.targetTexture = rt;
            var tex = new Texture2D(320, 420, TextureFormat.RGB24, false);
            foreach (string n in Names)
            {
                AnimationClip clip = null;
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(RiderClipImport.Dir + "Rider_" + n + ".fbx")) if (o is AnimationClip c && !c.name.StartsWith("__preview")) clip = c;
                if (clip == null) { Debug.LogError("[ClipPreview] missing clip " + n); continue; }
                bool loop = System.Array.IndexOf(Loops, n) >= 0;
                AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(clip);
                Debug.Log("[ClipPreview] settings " + n + " keepOrient=" + st.keepOriginalOrientation + " keepY=" + st.keepOriginalPositionY + " keepXZ=" + st.keepOriginalPositionXZ + " loop=" + st.loopTime + " orientOffsetY=" + st.orientationOffsetY);
                float[] phases = loop ? new[] { 0f, 0.25f, 0.5f } : new[] { 0f, 0.34f, 0.67f };
                var graph = PlayableGraph.Create("preview");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "o", animator);
                var cp = AnimationClipPlayable.Create(graph, clip);
                output.SetSourcePlayable(cp);
                for (int i = 0; i < phases.Length; i++)
                {
                    cp.SetTime(phases[i] * (loop ? clip.length : clip.length * 0.999f));
                    graph.Play(); graph.Evaluate(0.0001f); animator.Update(0f);
                    if (i == 0) Debug.Log("[ClipPreview] " + n + " clip.isHuman=" + clip.isHumanMotion + " len=" + clip.length + " upperarm_l localRot=" + animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).localEulerAngles);
                    for (int view = 0; view < 2; view++)
                    {
                        // character faces +Z in Unity: side camera on +X looking -X (same as Blender sheet), rear camera behind (-Z) looking +Z
                        if (view == 0) { camGo.transform.position = new Vector3(7, 0.95f, 0); camGo.transform.rotation = Quaternion.Euler(0, -90, 0); }
                        else { camGo.transform.position = new Vector3(-4.5f, 1.1f, 5f); camGo.transform.rotation = Quaternion.Euler(4, 138, 0); } // front three-quarter: hands, box and chest visible
                        cam.Render(); cam.Render();
                        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 320, 420), 0, 0); tex.Apply(); RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(outDir, n + (view == 0 ? "_side_" : "_front_") + i + ".png"), tex.EncodeToPNG());
                    }
                }
                graph.Destroy();
            }
            // ---- second pass: the REAL controller, driven with the parameters the game sets (NetworkedPlayer.LateUpdate), stepped like a running game ----
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Art/Animation/Rider/PlayerAnimator.controller");
            animator.runtimeAnimatorController = controller; animator.Rebind();
            if (animator.GetComponent<FragileCargo.Game.Art.DriverPoseIK>() == null) animator.gameObject.AddComponent<FragileCargo.Game.Art.DriverPoseIK>();
            float Facing()
            {
                Vector3 across = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position - animator.GetBoneTransform(HumanBodyBones.RightUpperLeg).position;
                Vector3 fwd = Vector3.Cross(Vector3.up, across); // character faces its own forward
                Vector3 chest = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position - animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
                Vector3 cf = Vector3.Cross(Vector3.up, chest);
                return Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg + 1000f * 0f + 0f * Mathf.Atan2(cf.x, cf.z);
            }
            void Shot(string tag)
            {
                Vector3 chestAcross = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position - animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
                Debug.Log("[ClipPreview] state " + tag + " hipsFacingYaw=" + Facing().ToString("F0") + " shouldersFacingYaw=" + (Mathf.Atan2(Vector3.Cross(Vector3.up, chestAcross).x, Vector3.Cross(Vector3.up, chestAcross).z) * Mathf.Rad2Deg).ToString("F0") + " rootYaw=" + animator.transform.eulerAngles.y.ToString("F0") + " rootPos=" + animator.transform.localPosition.ToString("F2"));
                for (int view = 0; view < 2; view++)
                {
                    if (view == 0) { camGo.transform.position = new Vector3(7, 0.95f, 0); camGo.transform.rotation = Quaternion.Euler(0, -90, 0); }
                    else { camGo.transform.position = new Vector3(-4.5f, 1.1f, 5f); camGo.transform.rotation = Quaternion.Euler(4, 138, 0); }
                    cam.Render(); cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 320, 420), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, "ctl_" + tag + (view == 0 ? "_side" : "_front") + ".png"), tex.EncodeToPNG());
                }
            }
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = "CarryBox"; box.transform.localScale = FragileCargo.Core.Level.PickupTuning.BoxSize;
            box.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.6f, 0.45f, 0.25f) };
            box.SetActive(false);
            void Run(string tag, float seconds, System.Action<Animator> set)
            {
                // the real crate-sized box (0.5 m) against the belly, in front of the rider (the animated character faces +Z), so hands vs box are visible
                box.SetActive(tag.StartsWith("Carry")); box.transform.position = FragileCargo.Core.Level.PickupTuning.CarryOffset; // the game's carry point
                set(animator);
                for (int f = 0; f < (int)(seconds * 30); f++) animator.Update(1f / 30f);
                Shot(tag);
            }
            void Reset() { animator.SetFloat("Speed", 0); animator.SetBool("Grounded", true); animator.SetFloat("VSpeed", 0); animator.SetBool("Carrying", false); animator.SetBool("Pushing", false); animator.SetBool("Seated", false); }
            Reset(); Run("Idle", 1.0f, a => { });
            Run("Walk", 1.3f, a => a.SetFloat("Speed", 3.2f));
            Reset(); Run("CarryIdle", 1.5f, a => a.SetBool("Carrying", true));
            Run("CarryWalk", 1.2f, a => a.SetFloat("Speed", 3.2f));
            Reset(); Run("Push", 1.2f, a => { a.SetBool("Pushing", true); });
            Reset(); Run("Jump", 0.32f, a => { a.SetBool("Grounded", false); a.SetFloat("VSpeed", 6f); });
            Run("Fall", 0.7f, a => { a.SetFloat("VSpeed", -4f); });
            Run("Land", 0.12f, a => { a.SetBool("Grounded", true); a.SetFloat("VSpeed", 0f); });
            Debug.Log("[ClipPreview] done: " + outDir);
            EditorApplication.Exit(0);
        }
    }
}
