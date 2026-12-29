using FishNet.Object;
using FragileCargo.Networking;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Player workstream (P): builds the on-foot human prefab (Synty character + capsule controller + NetworkedPlayer, which also carries a
    /// NetworkedSupport for the existing gesture/plank-ahead/smoke hooks), registers it with FishNet and hands it to the scene's RoleSpawner.
    /// Call <c>LevelPlayer.Build(root)</c> once, after the RoleSpawner exists in the scene (GameSceneBuilder.Run, after <c>spawner.Spawns = spawns;</c>).
    /// Without it the game keeps the old roles (driver bound to the car, riders on the car).
    /// </summary>
    public static class LevelPlayer
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Vehicles/NetworkedPlayer.prefab";
        private const string ControllerPath = "Assets/_Project/Art/Animation/Rider/PlayerAnimator.controller";
        private const string ClipDir = "Assets/_Project/Art/Animation/Rider/";

        public static NetworkObject Build(Transform root)
        {
            var go = new GameObject("NetworkedPlayer");
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.4f;
            cc.skinWidth = 0.05f;
            cc.slopeLimit = 55f;
            go.AddComponent<NetworkedPlayer>();
            var support = go.AddComponent<NetworkedSupport>();
            go.AddComponent<NetworkObject>();
            var graphics = new GameObject("Graphics").transform;
            graphics.SetParent(go.transform, false);

            string[] looks = { "SM_Gen_Chr_Jumpsuit_Male_01", "SM_Gen_Chr_Street_Male_01", "SM_Gen_Chr_Jumpsuit_Female_01", "SM_Gen_Chr_Peasent_Female_01" };
            var shown = new System.Collections.Generic.List<GameObject>();
            RuntimeAnimatorController controller = BuildController();
            bool realistic = QuaterniusCharacters.Available; // CC0 Quaternius humanoids (local only); falls back to the Synty looks
            if (realistic) looks = new string[QuaterniusCharacters.LookCount];
            for (int li = 0; li < looks.Length; li++)
            {
                string look = looks[li];
                GameObject character = realistic ? QuaterniusCharacters.Spawn(li, graphics, 1.78f) : VendorProps.SpawnStanding(look, graphics, 1.75f);
                if (character == null) continue;
                shown.Add(character);
                var animator = character.GetComponentInChildren<Animator>();
                if (animator != null && controller != null)
                {
                    animator.runtimeAnimatorController = controller;
                    animator.applyRootMotion = false;
                    if (animator.GetComponent<FragileCargo.Game.Art.RiderDress>() == null) animator.gameObject.AddComponent<FragileCargo.Game.Art.RiderDress>();
                    if (animator.GetComponent<FragileCargo.Game.Art.DriverPoseIK>() == null) animator.gameObject.AddComponent<FragileCargo.Game.Art.DriverPoseIK>();
                }
            }

            if (shown.Count == 0)
            {
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Capsule";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(graphics, false);
                body.transform.localPosition = new Vector3(0f, 0.875f, 0f);
                body.transform.localScale = new Vector3(0.6f, 0.875f, 0.6f);
                body.GetComponent<Renderer>().sharedMaterial = SceneKit.Mat("Greybox_Support", new Color(0.2f, 0.75f, 0.9f));
            }
            else
            {
                var so = new SerializedObject(support);
                SerializedProperty list = so.FindProperty("_looks");
                list.arraySize = shown.Count;
                for (int i = 0; i < shown.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = shown[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Utility/Refresh Default Prefabs");
            AssetDatabase.SaveAssets();
            var dpo = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            var nob = prefab.GetComponent<NetworkObject>();
            bool registered = false;
            for (int i = 0; dpo != null && i < dpo.GetObjectCount(); i++) registered |= dpo.GetObject(true, i) == nob;
            if (!registered) Debug.LogError("[LevelPlayer] the player prefab is not registered in DefaultPrefabObjects; clients could not spawn it.");

            var spawner = Object.FindFirstObjectByType<RoleSpawner>();
            if (spawner != null)
            {
                spawner.SetPlayerPrefab(nob);
                EditorUtility.SetDirty(spawner);
            }
            else Debug.LogWarning("[LevelPlayer] no RoleSpawner in the scene: build it first.");

            return nob;
        }

        /// <summary>Locomotion blend (idle/walk/run on "Speed"), a seated state ("Seated" bool) and the rider's one-shot gestures (Point, Cheer, Flinch triggers).</summary>
        private static RuntimeAnimatorController BuildController()
        {
            AnimationClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipDir + n + ".anim");
            AnimationClip idle = Clip("Idle"), walk = Clip("Walk"), run = Clip("Run");
            if (idle == null) return null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(ClipDir + "Clips/Rider_StandIdle.fbx")) if (o is AnimationClip sc && !sc.name.StartsWith("__preview")) { idle = sc; break; } // calm Blender idle: the Quaternius one has a hand-to-head fidget
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null) AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Seated", AnimatorControllerParameterType.Bool);
            foreach (string t in new[] { "Point", "Cheer", "Flinch", "Pickup", "Stumble" }) controller.AddParameter(t, AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Carrying", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Pushing", AnimatorControllerParameterType.Bool);
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = true; // DriverPoseIK: hands on the wheel, head follows steering
            controller.layers = layers;
            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            AnimatorState loco = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            if (walk != null)
            {
                tree.AddChild(walk, 1.4f); // slow walk (same clip at ~half pace) so the first steps do not skate in a mostly-idle pose
                tree.AddChild(walk, 3.2f);
            }
            if (run != null) tree.AddChild(run, 6.2f);
            ChildMotion[] kids = tree.children;
            for (int k = 0; k < kids.Length; k++) if (kids[k].threshold == 1.4f) kids[k].timeScale = 0.55f;
            tree.children = kids;
            machine.defaultState = loco;

            AnimationClip sit = Clip("SitLounge") != null ? Clip("SitLounge") : Clip("SitDesk");
            if (sit != null)
            {
                AnimatorState seated = machine.AddState("Seated");
                seated.motion = sit;
                AnimatorStateTransition sitDown = machine.AddAnyStateTransition(seated);
                sitDown.AddCondition(AnimatorConditionMode.If, 0f, "Seated");
                sitDown.duration = 0.15f;
                sitDown.canTransitionToSelf = false;
                AnimatorStateTransition standUp = seated.AddTransition(loco);
                standUp.AddCondition(AnimatorConditionMode.IfNot, 0f, "Seated");
                standUp.hasExitTime = false;
                standUp.duration = 0.15f;
            }

            foreach ((string trigger, string clipName) in new[] { ("Point", "Point"), ("Cheer", "ThumbsUp"), ("Flinch", "Facepalm") })
            {
                AnimationClip clip = Clip(clipName);
                if (clip == null) continue;
                AnimatorState state = machine.AddState(trigger);
                state.motion = clip;
                AnimatorStateTransition into = machine.AddAnyStateTransition(state);
                into.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                into.duration = 0.1f;
                into.canTransitionToSelf = false;
                AnimatorStateTransition back = state.AddTransition(loco);
                back.hasExitTime = true;
                back.exitTime = 0.95f;
                back.duration = 0.15f;
            }

            AddMovementStates(controller, machine, loco, Clip);
            return controller;
        }

        /// <summary>Blender-made clips (Tools/blender/make_rider_anims.py): jump/fall/land, carry idle+walk (hands on a held crate), push, pickup, stumble.</summary>
        private static void AddMovementStates(AnimatorController controller, AnimatorStateMachine machine, AnimatorState loco, System.Func<string, AnimationClip> clip)
        {
            AnimationClip C(string n) { foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(ClipDir + "Clips/Rider_" + n + ".fbx")) if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c; return null; }
            AnimationClip jump = C("JumpUp"), fall = C("Fall"), land = C("Land"), cIdle = C("CarryIdle"), cWalk = C("CarryWalk"), push = C("Push"), pick = C("Pickup"), stumble = C("Stumble");
            AnimatorStateTransition T(AnimatorState from, AnimatorState to, float dur, bool exit, params (string p, AnimatorConditionMode m, float v)[] conds)
            {
                AnimatorStateTransition t = from == null ? machine.AddAnyStateTransition(to) : from.AddTransition(to);
                t.hasExitTime = exit; t.exitTime = 0.9f; t.duration = dur; if (from == null) t.canTransitionToSelf = false;
                foreach (var c in conds) t.AddCondition(c.m, c.v, c.p);
                return t;
            }
            AnimatorState carry = null;
            if (cIdle != null && cWalk != null)
            {
                carry = controller.CreateBlendTreeInController("CarryLocomotion", out BlendTree ct);
                ct.blendParameter = "Speed"; ct.useAutomaticThresholds = false;
                ct.AddChild(cIdle, 0f); ct.AddChild(cWalk, 1.6f); ct.AddChild(cWalk, 5.5f);
                ChildMotion[] ck = ct.children; ck[2].timeScale = 1.7f; ct.children = ck; // fast carry: same clip played quicker so feet do not slide
            }
            AnimatorState fallS = null, jumpS = null, landS = null;
            if (fall != null)
            {
                fallS = machine.AddState("Fall"); fallS.motion = fall;
                T(null, fallS, 0.12f, false, ("Grounded", AnimatorConditionMode.IfNot, 0f), ("VSpeed", AnimatorConditionMode.Less, 1.5f));
            }
            if (jump != null && fallS != null)
            {
                jumpS = machine.AddState("JumpUp"); jumpS.motion = jump;
                T(null, jumpS, 0.06f, false, ("Grounded", AnimatorConditionMode.IfNot, 0f), ("VSpeed", AnimatorConditionMode.Greater, 1.5f));
                T(jumpS, fallS, 0.15f, false, ("VSpeed", AnimatorConditionMode.Less, 1.5f));
            }
            if (land != null && fallS != null)
            {
                landS = machine.AddState("Land"); landS.motion = land;
                T(fallS, landS, 0.05f, false, ("Grounded", AnimatorConditionMode.If, 0f));
                if (jumpS != null) T(jumpS, landS, 0.05f, false, ("Grounded", AnimatorConditionMode.If, 0f));
                T(landS, loco, 0.2f, true);
            }
            if (carry != null)
            {
                T(loco, carry, 0.2f, false, ("Carrying", AnimatorConditionMode.If, 0f));
                T(carry, loco, 0.2f, false, ("Carrying", AnimatorConditionMode.IfNot, 0f));
                if (landS != null) T(landS, carry, 0.15f, false, ("Carrying", AnimatorConditionMode.If, 0f), ("Grounded", AnimatorConditionMode.If, 0f));
            }
            if (push != null)
            {
                AnimatorState pushS = machine.AddState("Push"); pushS.motion = push;
                T(loco, pushS, 0.2f, false, ("Pushing", AnimatorConditionMode.If, 0f));
                T(pushS, loco, 0.2f, false, ("Pushing", AnimatorConditionMode.IfNot, 0f));
            }
            if (pick != null)
            {
                AnimatorState pickS = machine.AddState("Pickup"); pickS.motion = pick;
                T(null, pickS, 0.1f, false, ("Pickup", AnimatorConditionMode.If, 0f));
                T(pickS, carry != null ? carry : loco, 0.2f, true);
            }
            if (stumble != null)
            {
                AnimatorState stS = machine.AddState("Stumble"); stS.motion = stumble;
                T(null, stS, 0.1f, false, ("Stumble", AnimatorConditionMode.If, 0f));
                T(stS, loco, 0.2f, true);
            }
        }
    }
}
