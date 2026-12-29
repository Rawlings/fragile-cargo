---
name: rider-animations
description: How to author, import and wire character animation clips (jump, fall, carry, push, pickup, stumble, new gestures) for the Quaternius rider in Fragile Cargo with headless Blender and the Unity Humanoid controller, including the pitfalls that cost hours. Use for any new or changed player animation.
---

# Rider animation pipeline (learned 2026-12-13)

Clips are authored procedurally in headless Blender on the real Quaternius Superhero rig, exported as one FBX per clip, imported as Humanoid, and wired into `PlayerAnimator.controller` by the editor builder. Never hand-edit `.anim`, `.controller` or `.meta` files.

## Files
| What | Where |
|---|---|
| Clip definitions + solver + sheet render + FBX export | `Tools/blender/make_rider_anims.py` |
| Contact-sheet stitcher | `Tools/blender/stitch_sheet.py` |
| Exported clips (committed with their `.meta`) | `Assets/_Project/Art/Animation/Rider/Clips/Rider_<Name>.fbx` |
| Import settings (Humanoid, loop flags) | `Assets/_Project/Scripts/Editor/Characters/RiderClipImport.cs` |
| States, params, transitions | `AmazonPlayerSetup.BuildController` / `AddMovementStates` |
| Runtime parameters | `NetworkedPlayer.cs` LateUpdate (`Grounded`, `VSpeed`, `Carrying`, `Pushing`, triggers `Pickup`, `Stumble`) |
| Import test | `Tests/EditMode/Game/RiderClipTests.cs` (engine test: `fast.py --learn` once) |

## Workflow (do it in this order)
1. **Add the clip** to `CLIPS` in `make_rider_anims.py`: `name: (frames, loop, fn(t))`. `fn` returns `{bone: [(axis, degrees), ...], "move": (x, y, z)}`. Axes are ARMATURE axes: Z up, character faces **-Y**, left arm is **+X**. Steps apply first-to-last. Children inherit the parent's carried frame, so an elbow bend is the same `("z", -side*deg)` whatever the upper arm is doing.
2. **Do not guess hand/foot positions. Solve them**: `solve_carry()` grid-searches arm angles so the wrist lands on a target (error < 0.1 m, printed as `INSPECT carry`). Reuse that pattern for anything that touches a prop, a rail or the wheel.
3. **Look before you export**:
   ```bash
   BL=~/Applications/Blender.app/Contents/MacOS/Blender
   $BL -b -P Tools/blender/make_rider_anims.py -- --sheet Logs/blender/anims
   $BL -b -P Tools/blender/stitch_sheet.py -- Logs/blender/anims Logs/blender/anim_sheet.png
   ```
   Read `anim_sheet.png`. Rows are stacked bottom-to-top (list order), 3 frames per clip. Judge silhouette, hands vs the prop, feet vs ground. The side view hides left/right errors: render a front view too for anything symmetric.
4. **Export**: `$BL -b -P Tools/blender/make_rider_anims.py -- --export Assets/_Project/Art/Animation/Rider/Clips`.
5. **Wire it**: add the state/params in `AddMovementStates`, set the parameter in `NetworkedPlayer.LateUpdate`, add the name (and loop flag) to `RiderClipImport.Loops` and `RiderClipTests`.
6. **Verify**: `python3 Tools/fast.py`, then `python3 Tools/unity_test.py --filter RiderClip`, then `python3 Tools/go.py` (rebuilds player + scene, ~5 min on a changed controller; runs the tour). Then get an **in-game** screenshot of the new clip. A Blender sheet is not proof.

## Gotchas (each one cost us time)
- **Do not copy the character's avatar** (`CopyFromOther` + `sourceAvatar`): the clip FBX has no `Armature` root and Unity logs `Rig Error: Copied Avatar Rig Configuration mis-match` and imports ZERO clips, silently. Use `CreateFromThisModel`; same bone names retarget fine.
- **`defaultClipAnimations` is empty on a first import**, so setting loop flags in `OnPreprocessModel` does nothing. Set them in `OnPostprocessAnimation` with `AnimationUtility.SetAnimationClipSettings`.
- The imported armature object has its own rotation. Objects you add to the Blender scene for reference (like the hold box) must be parented to the armature, or they render in the wrong place.
- Pose-bone `.head` is armature-space; use it for solving.
- Loop clips must repeat frame 0 as the last frame (the script does; keep that).
- macOS `sed -i` needs `''`; prefer a Python edit or the Edit tool, or the `&&` chain stops silently.
- Only one Unity process per project. Another agent's batch run can hold the main project for minutes; wait for it (don't kill it) or work in a clone (`agent_ws.py clone`, max 10 active).
- The Quaternius FBX is git-ignored (local only): clips import and the test is skipped without it. Don't commit binaries while `git lfs version` fails.
- `go.py` can exceed 60 s when the controller or scene changed (scene+player build ~260 s). That is the build, not a hang.

- Committed clip FBXs are **read-only after a Git LFS checkout**: `chmod u+w Assets/_Project/Art/Animation/Rider/Clips/Rider_*.fbx` before re-exporting, or Blender fails with `PermissionError`.
- The sheet render also writes `<Clip>_front_<i>.png` for Carry*/Push (camera is behind the rider, so you see left/right clipping). Always look at these: side-on hid forearms going into the box.
- Carry: the solver targets the wrist on the SIDE of a 0.5 m box (`BOX_C`, `BOX_H`) and penalises elbow/mid-forearm inside the box volume. Change the box there, not by tweaking angles.
- Push: arms forward with ~30 deg bent elbows and a ~20 deg torso lean; locked straight arms read as a zombie.

- **Root rotation must be "Based upon: Body Orientation" and baked** (`keepOriginalOrientation=false`, `loopBlendOrientation=true`). With "Original" the rider turned 180 degrees round whenever a new state played, because the clip FBX is authored facing the opposite way to the game's own clips. The Blender sheet cannot show this; only Unity can.
- **Do not add hand-bone rotations in the clips**: the Humanoid retarget flexes the wrist badly (fingers pointing at the floor). Let the hand follow the forearm.
- **Blender's sheet is not the game.** After every clip change run the in-Unity preview (below) and compare against the Blender frames side by side.

## In-Unity preview (do this before claiming a clip looks right)
```bash
U=/Applications/Unity/Hub/Editor/6000.3.22f1/Unity.app/Contents/MacOS/Unity
"$U" -batchmode -projectPath "$PWD" -executeMethod FragileCargo.EditorTools.RiderClipPreview.Run -logFile Logs/clip-preview.log   # no -nographics; needs the project not open elsewhere
grep "\[ClipPreview\]" Logs/clip-preview.log
```
It writes `Logs/clip_preview/<Clip>_side|front_<i>.png` (each clip on the real character) and `ctl_<State>_side|front.png` (the real `PlayerAnimator.controller` driven with the parameters `NetworkedPlayer` sets). The log prints each clip's root settings and each state's `hipsFacingYaw`: every state must be within ~20 degrees of Idle (about 0). A value near 180 means the rider turns round.

## Runtime rules
- Vertical speed is measured from position for every player; owners also use `CharacterController.isGrounded`. Remote players count as airborne only above 4.5 m/s, to avoid flicker on bumpy surfaces, platforms and teleports.
- `Pushing`: host = live intent; owner = own sent intent (ends at once on release, timer safety net); remote players = a one-bit SyncVar the host writes.
- Nothing sets the `Stumble` trigger yet.
- Keep triggers one-shot with a return-to-locomotion transition; `Seated` and ragdoll states must win over movement states.
