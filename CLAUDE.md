# Fragile Cargo — agent guide

Co-op (1–4 players) physics-slapstick game for Steam (Windows + macOS). One driver + up to three
support players haul a junk car and a physics trailer carrying a fragile crate across hazardous
biomes. Greybox/prototype stage. **This file is the single source of truth for AI agents; keep it
under ~150 lines.** Rationale for every choice lives in `Docs/DECISIONS.md`; plan in `Docs/ROADMAP.md`.

**Read `AGENTS.md` first: it states the outcome we want and that agents make every decision themselves (no stopping to ask, no idling).** Consult the `director` subagent (`.claude/agents/director.md`) before picking a task, committing, or ending a turn that changed files; a Stop hook enforces it.

## First thing on a fresh clone
```bash
python3 Tools/setup.py          # fetches pinned third-party code (+ CC0 Kenney props), checks git/git-lfs/Unity
python3 Tools/unity_compile_check.py   # first run imports packages: several minutes
```

## Locked stack (new dependencies: the owner opened the door on 2026-12-12 to permissive open-source code/assets that clearly save time (MIT/Apache-2.0/BSD/CC0/Unlicense/0BSD only, no GPL/CC-BY-NC); evaluate, record in Docs/reference/THIRDPARTY.md + Tools/thirdparty.lock.json, vendor under Assets/ThirdParty via Tools/setup.py, never hand-edit; the networking/Steam rows stay locked)
| Concern | Choice |
|---|---|
| Engine | Unity **6000.3.22f1** (6.3 LTS), URP. Pinned in `ProjectSettings/ProjectVersion.txt` |
| Networking | **FishNet 4.7.5** (UPM git URL in `Packages/manifest.json`), host-authoritative, client prediction |
| Steam transport | **FishyFacepunch 4.1.0** (vendored by `Tools/setup.py` into `Assets/ThirdParty/`) |
| Steam API | **Facepunch.Steamworks 2.5.2** — the ONLY Steam wrapper. Never add Steamworks.NET / FishySteamworks |
| Unity packages | Input System, Cinemachine 3, uGUI 2.0 (**contains TextMeshPro**; the `com.unity.textmeshpro` package is an obsolete shim), Test Framework |
| Banned | UniTask, DOTween, PrimeTween, voice/chat SDKs, any other gameplay/utility library. Unity-required transitive packages are fine |
Code: pure C# + stock Unity APIs (coroutines, `Mathf.Lerp`, `ScriptableObject`). Steam dev AppID is 480; `steam_appid.txt` is gitignored. No secrets in the repo.

## Assembly boundaries (`Assets/_Project/Scripts/<Module>/`)
```
Core  <-  VehiclePhysics, CargoSystem, FieldBuilding, UI
Core + VehiclePhysics + CargoSystem + FieldBuilding  <-  Networking  (only module allowed to use FishNet / Steam)
Core + VehiclePhysics + CargoSystem + FieldBuilding + Networking + UI  <-  Art  (code-built visuals; internals visible to Game/DevTools/Editor)
everything above  <-  Game  (composition root: scenes, bootstrap, wiring)
Game + Art + Networking + ...  <-  DevTools  (dev-only: screenshot recorder, bots, benches, net smoke; nothing but Editor references it; internals visible)
```
- Simulation modules (VehiclePhysics, CargoSystem, FieldBuilding) are **network-agnostic**: plain Unity + `Core`. `Networking` wraps them with `NetworkBehaviour` adapters/prediction. This keeps them unit-testable and fast to recompile.
- `UI` depends on `Core` (+ TMP/uGUI) and reacts to `Core` events; it never reaches into simulation modules.
- No cycles, no upward references. `Editor/` (`FragileCargo.EditorTools`) is editor-only.
- `Tests/EditMode/Architecture/AssemblyBoundaryTests.cs` **fails the build** if these rules are broken. If you change a boundary deliberately, update that table, this section and `Docs/DECISIONS.md` in one commit.
- New module code → new `*.asmdef` with `autoReferenced: false`, namespace `FragileCargo.<Module>`, and a sibling test asmdef under `Tests/EditMode/<Module>/` once it has logic.

Folder map and where-to-put-X recipes: **`Docs/ARCHITECTURE.md`** (feature folders inside each module; never rename module folders, tools key off them).

## Coding rules
- **Data-driven:** tunables (suspension, hitch limits, crate fragility, plank strength…) live in `ScriptableObject` configs under `Assets/_Project/ScriptableObjects/`, never as magic numbers in MonoBehaviours.
- **No `FindObjectOfType` / `FindObjectsOfType` / `GameObject.Find` / `GetComponent` in `Update`/`FixedUpdate`/`LateUpdate`.** Cache in `Awake`/`OnEnable`, or inject.
- **Event-driven state:** announce changes via `Core.Events.EventChannel<T>` (or C# events); don't poll state each frame. Physics logic in `FixedUpdate`, input/visuals in `Update`.
- Physics gameplay code must be deterministic-friendly: no `Time.deltaTime` inside `FixedUpdate` logic (use `Time.fixedDeltaTime`), no `Random` without a seeded instance, no reliance on `Update` ordering.
- Networking: server owns truth. Never trust client-reported physics state. Keep serialized payloads small.
- Style per `.editorconfig` (`_camelCase` private fields, braces on new lines). No allocations in hot paths.
- Never edit `Library/`, `Temp/`, `Logs/`, `Assets/ThirdParty/`, or `.meta` files by hand (Unity manages `.meta`; **always commit them with their asset**).

## Verify your work (do this before saying "done")
**ONE-MINUTE RULE (owner, absolute): no verification command may take more than 60 s. Soaks, `--fullrun`, PlayMode full-level gates are banned unless the owner explicitly asks (`net_smoke.py --soak`).**
```bash
python3 Tools/fc.py check [--changed]         # NEW front door: doclint + fast.py; --changed adds go.py/unity_test.py only when Tools/lanes.json says changed paths need them. Verbs: go test look net tour lint status reset-noise prune ws doctor (`status` hides the ~120 builder-owned asset rewrites a build causes); verdicts land in Logs/last/<verb>.json
python3 Tools/go.py                           # THE front door (<= ~60 s): fast.py -> scene/player build only if sources changed (Tools/buildcache.py) -> 12-pose tour to Logs/tour/*.png + Critical tests (only if engine-bound code changed); prints a per-step time table
python3 Tools/dev.py --serve                # OPTIONAL resident Editor (clone only): then compile 1-4 s, Critical tests ~2 s, Play-Mode tour ~17 s (no player build); unity_compile_check/unity_test/go use it automatically; `dev.py --stop` when done
python3 Tools/fast.py                         # engine-free compile + pure tests (works with the Editor open; ~0.3-0.5 s per edit, `--serve` starts a warm daemon, `--stop` ends it). New game rules/maths go in engine-free Core code + a pure test run here (Docs/ARCHITECTURE.md "Core first")
python3 Tools/unity_test.py                   # Critical tier (~20 s, mostly Unity start-up). --all = every test; --filter NAME
python3 Tools/look.py [--project .]           # scene stills (Logs/look); scene rebuilt only when its inputs changed
python3 Tools/tour.py [--build]               # real-player tour (~10 s; --build only rebuilds what changed)
python3 Tools/perf_gate.py --level amazon|desert [--log FILE] [--same-session-control LOG]   # perf gate vs Tools/perf_baseline_<level>.json: HARD = exact counters (median tris > +2 %, draws > +5 %, pose tris > +10 %); ms ADVISORY unless a same-session control log is given (then median > +0.7 / pose > +1.5 fail); first pose excluded; --record [--session L] re-baselines; run after render/vegetation/shader changes
python3 Tools/net_smoke.py [--build]          # one Typical run, 30 s, ~40 s total; refuses anything estimated > 60 s without --soak
python3 Tools/rig_audit.py [--shots]        # ~25 s, bus/trailer collider vs drawn model, on-foot capsule sweeps (Logs/rigcollision.txt, stills Logs/rigshots/); Tools/collision_audit.py = same idea over the built scenes (Docs/reports/collision_audit.md)
python3 Tools/float_gate.py                   # ~45 s, after `look.py --build`: no prop floats > 0.15 m (allowlist Tools/float_allowlist.txt) + every solid renderer within 6 m of the route has a collider; run before committing placement/scatter/prop changes (Docs/reference/FLOAT_AUDIT.md)
python3 Tools/unity_compile_check.py          # authoritative compile (exit 0 clean | 1 errors | 2 tooling | 3 project open in Editor)
```
Equivalent raw commands (what the scripts run; the editor path comes from `ProjectVersion.txt`):
```bash
UNITY="/Applications/Unity/Hub/Editor/6000.3.22f1/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -nographics -quit -projectPath "$PWD" -logFile -                       # compile check
"$UNITY" -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode \
         -testResults Logs/test-results.xml -logFile -                                      # tests (no -quit)
```
- A project can only be opened by **one** Unity process. If the Editor has it open, the scripts exit 3 — ask the user to close it or compile inside the Editor. A *different* project open elsewhere is fine.
- First run after a clone/package change re-imports everything (minutes). Later runs are fast; keep `Library/`.
- Compile errors in `Assets/ThirdParty/` or `Packages/` usually mean `Tools/setup.py` was not run or a package version changed.
- Slash commands: `/compile-check`, `/test`, `/fetch-asset` (see `.claude/commands/`).

## Testing physics code
- EditMode tests can run real PhysX: set `Physics.simulationMode = SimulationMode.Script` in `SetUp` (restore in `TearDown`), then loop `vehicle.Step(dt); Physics.Simulate(dt);`. A 120 s soak takes ~1 s. See `Tests/EditMode/VehiclePhysics/VehicleSimulationTests.cs`.
- `Awake`/`OnEnable` do **not** run for objects created in EditMode tests. Build objects active, then call the component's explicit `Configure`/`Reinitialize`.
- Keep test ground big (4000 m) and read results from `Logs/test-results.xml` (`TestContext.WriteLine` output lands there).
- Phase 0 sandbox: scene `Assets/_Project/Scenes/Sandbox_Vehicle.unity`, regenerate with menu *Fragile Cargo ▸ Phase 0 ▸ Build Vehicle Spike* or headless `-executeMethod FragileCargo.EditorTools.SandboxSceneBuilder.Run`. Tune the car in `ScriptableObjects/Vehicles/VehicleConfig_Junker.asset` (never in code).

## Networking (Phase 0)
- Only `FragileCargo.Networking` may touch FishNet/Steam. Other modules use its facade (`NetworkEvents`, `LocalVehicle`, `NetSession`). Predicted physics objects: FishNet `PhysicsMode.TimeManager`, 50 Hz, `AutoStep=false`, Rigidbody interpolation off, visuals under a `Graphics` child.
- `python3 Tools/net_smoke.py [--build] [--conditions Perfect,Typical,Spec,Poor] [--clients N] [--drivers N] [--repeat N] [--seconds S]` runs a dedicated server + clients as real macOS player processes on loopback and prints per-profile prediction error, trailer angle error, crate-event parity (host vs clients), and physics ms. Exit 0 = all PASS (a sanity bar, not the Phase 0 criteria; see the scorecard in `Docs/ROADMAP.md`). `Spec` = 100 ms RTT, 2 % loss, ±20 ms jitter. `--build` rebuilds the player (~1 min); `Builds/` is gitignored. Run one sweep at a time and keep the machine idle while it runs (timings are contention-sensitive).
- Server-spawned predicted rig: `NetworkedVehicle` (owner input) spawns `NetworkedTrailer` + `NetworkedCrate` (no input; hitch joint built locally from a SyncVar); `PropSpawner` spawns `NetworkedProp`s. Planks: `PlankPlacer` (on the car) asks the host to spawn a static `NetworkedPlank` at scene `PlankAnchorPoint` pairs; the host decides breaks (SyncVar). `net_smoke.py --plank normal|weak` checks host/client parity. Barge: `NetworkedBarge` is predicted like a prop (riders push on it); `net_smoke.py --board --drivers 1 --seconds 45` boards and rides it. `--fullrun --drivers 1 --seconds 100` plays the whole level (board, plank, deliver; `RunDirector` → `RunEvents.Finished`). `--shots DIR` makes clients write PNGs (GPU on) — look at them. (The old offline `FullLevelTests` gate was deleted: it guarded the 280 m greybox route.) `--roles --clients 4` = one driver + 3 support riders (`RoleSpawner`, `NetworkedSupport`); without `--roles` every client gets its own car (the older multi-car prediction tests). Score client prediction against history with `PredictionManager.GetReconcileStateTick(true)`, never `rd.GetTick()`. Only the server applies crate damage; clients mirror via `Crate.MirrorState`.
- **PlayMode full-level gate** (single process, host + bot, real time ~70 s, needs the Game_Amazon scene built): `python3 Tools/unity_test.py --mode PlayMode --assembly FragileCargo.PlayModeTests --unity-args="-host -autodrive -autoboard -placeplank -plankdelay 40 -smoke 300"` (skipped without those options). `-smoke` is required: the plank request lives in `NetSmokeRun`.
- Scene NetworkObjects need FishNet's editor scene-id pass, which generated scenes lack: spawn from code instead of placing NetworkObjects in the scene.
- Regenerate prefab + scene + FishNet prefab registry with `-executeMethod FragileCargo.EditorTools.GameSceneBuilder.Run` (or menu *Fragile Cargo ▸ Phase 0 ▸ Build Net Spike*). Interactive: open `Game_Amazon.unity`, press **H** host / **J** join / **K** server, **F1–F6** network presets, **Esc** disconnect.
- When you add a networked prefab, it must be in `Assets/DefaultPrefabObjects.asset` (the builder refreshes it) or clients cannot spawn it; `NetSpikeAssetTests` guards this.

## Visuals (reuse first — see D-015/D-016)
**3D assets are made/changed/polished in headless Blender (`Tools/blender/`, `~/Applications/Blender.app`); standards in `Docs/design/ART_STANDARDS.md`, how-to in skill `blender-assets`.**
Reuse before building: the look, car model and water are code already in this repo; props/landscape are our own Blender-built models (`Assets/_Project/Art/Own/`, scripts in `Tools/blender/`) plus CC0 packs (Poly Haven, Kenney, Quaternius characters). **No licensed packs (Synty etc.).** Code-built art lives in `Art/` (`CarBodyArt`, `TrailerBodyArt`, `GroundDetail`, `ProcMesh`, `CarModels`) and is built at runtime into the `Graphics` child; all art is visual only (no colliders). `Editor/VisualSetup.cs` (grade, sky, SSAO), `Editor/VendorProps.cs` (spawns vendor props) run inside the scene builder. Builder-generated assets (the ~600 meshes/materials/prefabs under `Art/Camps|Loot|Own|Vegetation|Water|Bridges…`, `Prefabs/`) are **gitignored** (see the block in `.gitignore`); a fresh checkout gets them from `python3 Tools/go.py` (scene build, ~70 s). Never hand-author an asset in those paths. `Sandbox_Vehicle.unity` and `Atmosphere.mat` stay tracked (referenced by `EditorBuildSettings` / the URP renderer); `Game_Amazon.unity` and `Game_Desert.unity` are generated and gitignored (too big for git: GitHub rejects files > 100 MB), one grade asset per level. A batch-mode player draws no frames of its own: `ScreenshotRecorder` renders by hand (and renders `WaterReflection` mirrors first). `-waterdebug` logs the mirror camera.

## Assets
`python3 Tools/fetch_cc0_assets.py …` — Poly Haven (textures/HDRIs/models; **no audio**), Freesound (CC0 only, needs `FREESOUND_API_KEY`), or any URL with an explicit license. Downloads land in `Assets/_RawDownloads/` (gitignored) with `import.json` provenance; `ledger.json` there **is** tracked. Promote an asset into `Assets/_Project/Art|Audio/` deliberately, then commit it. Only CC0/MIT/Apache-2.0/Unlicense/0BSD. Binary art/audio is Git-LFS-tracked (`.gitattributes`); **do not commit binaries while `git lfs version` fails** — tell the user to install git-lfs.

## Agent workspaces
Parallel agents: `python3 Tools/agent_ws.py worktree NAME` by default (source only, runs `fast.py`); `agent_ws.py acquire NAME` for Unity work (reusable pool `../fc-slot-1..6`, warm Library; `release SLOT` after); `clone NAME` only for one-offs, **max 10 active clones**; `agent_ws.py audit` lists every `../fc-*` (read-only). Never delete clones other sessions may use.

## Git
Default branch `main`. Small logical commits. Unity text assets (`.unity .prefab .asset .mat .shadergraph`) are plain text on purpose — merge with UnityYAMLMerge (registered by `Tools/setup.py`) and avoid two people editing the same scene/prefab; prefer prefab variants and additive scenes. Don't commit `Library/ Temp/ Logs/ UserSettings/` or fetched third-party code.

## Known limits of this environment
Only the macOS (Apple Silicon) editor is installed with Mac build support: Windows builds and Steam-client behaviour (lobbies, invites, relay) can't be verified here — flag them as unverified instead of implying they work.
