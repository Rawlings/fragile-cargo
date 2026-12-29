# Code layout (where things live)

Module = one asmdef under `Assets/_Project/Scripts/<Module>/` (boundaries: see CLAUDE.md). Inside a module, **group by feature, not by type**. Tools (`go.py`, `buildcache.py`, `fast.py`) key off the module folders, so never rename a module folder; add subfolders freely.

| Module | Feature folders |
|---|---|
| Core | `Events/` `Inventory/` `Build/` `Audio/` `Economy/` `Settings/` `Rendering/` `UI/` (contracts+map math) `Configs/` (SO types) `Contracts/` (small interfaces) `Level/` (generic rules: checkpoints, packages, recovery, loot plan) `Level/Amazon/` (that level's height+layout data) |
| VehiclePhysics, CargoSystem, FieldBuilding | flat, small, network-agnostic |
| Networking | `Session/` (lobby, transport, run flow, conditions) `Vehicle/` (rig, prediction, props, planks) `Players/` (player, ragdoll, support) `Items/` (pickup, loot, inventory, packages) `Building/` `Diagnostics/` (net smoke) |
| UI | `Hud/` `Map/` `Menus/` `Inventory/` |
| Game | `Input/` `Camera/` `Audio/` `Hud/` (binders feeding UI) `Graphics/` `Flow/` (menus, bootstrap) `Diagnostics/` (only `BoardingRoute`/`AmazonBotRoute`, which gameplay input needs) |
| Art | `Vehicles/` `World/` `Props/` `Kit/` `Atmosphere/` `Graphics/` (code-built visuals + the FX they own: `WaterSplash`, `RaftFx`, `WaterDepthRequest`) |
| DevTools | `Game/` (ScreenshotRecorder partials, benches, key tests) `Networking/` (NetSmoke*, PickupTestRun, CollisionCensus). Dev-only; nothing runtime references it |
| Editor | `Scene/` (scene builder, visual setup, vendor props) `Dev/` (look shots, checks, menus) `Levels/<Name>/` (one folder per level builder) |
| Tests/EditMode | mirrors the module it tests |

## Where do I put X?
- New tunable → a `ScriptableObject` type in `Core/Configs/`, asset under `ScriptableObjects/`.
- New pure rule (no engine/network) → `Core/<feature>/` + a test in `Tests/EditMode/Core/`.
- New synced thing → `Networking/<feature>/`, simulation half in a network-agnostic module.
- New visual built in code → `Art/<group>/`; new HUD widget → `UI/Hud/`, fed by a binder in `Game/Hud/`.
- New key binding → `Game/Input/` (and `Docs/design/CONTROLS.md`).

## Core first (fast loop)
New game rules and maths go in engine-free `Core` code (plain structs/classes, no `UnityEngine` objects, no FishNet) with a pure NUnit test in `Tests/EditMode/Core/`.
`python3 Tools/fast.py` compiles and runs it in ~0.3-0.5 s with no Unity start-up (a Core edit re-runs only what depends on it; `fast.py --serve` keeps a warm daemon, `--stop` ends it).
MonoBehaviours / `NetworkBehaviour`s only read inputs, call the rule and apply the result; a test that needs a scene, physics or `GameObject` is 30+ s slower and goes in `editor-only.txt`.
Extract next (not done yet), by size and test value:
1. `Networking/Building/BuildAgent.cs` `ServerBuildCore`: placement validation chain, cost-vs-stock check and the `MaxPieces` oldest-first eviction (about 60 lines of rules around 5 engine calls).
2. `Networking/Players/NetworkedPlayer.Carry.cs` `CarryOwnerUpdate` + `ScanPackages`: pick-up / load / drop prompt state machine and nearest-reachable-package choice (flat distance + height gate).
3. `Networking/Building/NetworkedBuildPiece.cs` `TrySnap` / `Nearest` / `IsOccupied`: end-to-end socket snapping and footprint targeting over a list of piece poses (pure geometry).

## Adding a level (target shape; Amazon is the only one so far)
1. Data: `Core/Level/<Name>/<Name>Layout.cs` (+ height/zones), rules stay generic in `Core/Level/`.
2. Builder: `Editor/Levels/<Name>/` mirrors `Editor/Levels/Amazon/` (terrain, vegetation, camps, challenges, loot…), called from the scene builder.
3. Runtime art specific to it: `Art/World/`; bots/looks: `Tools/poses/look_poses_<name>.txt`.
4. Known debt (2026-12-17): the generic rules already read `ILevel`/`LevelContext.Current`, not `AmazonLayout`. Still Amazon-specific in shared folders: `Art/World/TrackArt` + `TrackPath` (jungle track, creek crossings); `DevTools` bots/tests read `AmazonLayout`. A `LevelDefinition` ScriptableObject is only needed once a 3rd level exists.

## Change -> verify (what to run after editing X)
Path-to-lane rules live in `Tools/lanes.json` (read by `buildcache.py`, `go.py`, `fc.py`); `python3 Tools/fc.py check --changed` picks the lanes for you.
| You edited | Run | Look at |
|---|---|---|
| `Core` rules / maths, `Tests/` | `fc.py check` (pure lane, seconds) | verdict line |
| `Core`/`VehiclePhysics`/`CargoSystem`/`FieldBuilding`/`Networking`/`Prefabs` | `fc.py check --changed` -> Critical tests | `Logs/last/test.json` |
| `Editor/**`, `Art/**`, `ScriptableObjects/**`, `Art/**` (scene inputs) | `fc.py go` (scene build + tour) | `Logs/tour/*.png`, critique 2-3 lines |
| `Game/**`, `UI/**` only | `fc.py go` (DLL swap, no scene build) | tour PNGs |
| Networking behaviour | `Tools/net_smoke.py` (40 s) | PASS table |
| Docs / CLAUDE.md / skills | `fc.py lint` | `doclint: ok` |
| Props/placement | `Tools/float_gate.py` | allowlist diff |
