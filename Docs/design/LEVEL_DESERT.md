# Level 2: "Desert" (design + build contract) — SCAFFOLD ONLY

Started 2026-12-13 (owner: next map is the desert). **Status: scaffolding.** This file, `Core/Level/Desert/DesertLayout.cs` and
`Core/Level/Desert/SandRules.cs` exist. No scene, no terrain, no props, no new art, nothing placed yet. All numbers below are
DRAFT and unverified; the owner's rule is no assets until the scaffold is agreed.

## One-line pitch
Amazonas is about getting *over* things (water gaps). The desert is about **not getting stuck**: the ground is the enemy, and
players build to keep momentum (traction boards, run-up ramps, winch anchors) with bridges as the secondary beat.

## Core rule: soft sand severely slows the bus (owner decision 2026-12-13)
- Sand is not a drag-lite surface: deep sand cuts grip and adds heavy speed-dependent resistance so the loaded rig crawls at walking pace, but a stopped bus
  can always pull away (no soft-lock, no sinking, no fail state). Boards and tyre chains make it better.
- Firm ground (road corridor, camp pads, salt flat crust, dune crests) is readable from the terrain colour, so choosing a line is a skill.
- Wired (2026-12-13): `DesertSoftness.At(x, z)` (0 firm .. 1 deep; pure, position-only so host and prediction agree) -> `RaycastVehicle.SoftnessAt`
  (set to it only when `LevelContext.IsDesert`; null = Amazon unchanged). Per wheel each step, only when the wheel stands on a Terrain (a laid plank/bridge is firm):
  grip x `SandRules.GripMultiplier`, extra rolling resistance `SandRules.RollingResistanceAt(softness, wheelSpeed)` = softness x (0.12 + 0.03 x |v|) x wheel load.
  Tyre chains / mud kit give back `MountReliefShare` (0.6) of their mud relief. `SandBoardCover` (0..1) scales softness down (reserved for the build system).
- Why a speed term: bus drive force is ~constant at walking speed (9000 N), so a constant drag is a knife edge (creeps or dead-stops). Drag 0.75 (the old draft) left no net force: soft-lock.
- Measured (EditMode PhysX, `SandDriveTests`, junker 2200 kg + trailer 1027 kg with crate, full throttle from rest on 100 % deep sand, drag/grip as above):
  rig 2.8 m/s after 40 s (105 m); bus alone 5.1 m/s; firm road 14 m/s (119 m in 12 s, identical with field 0). 15 s distance: bare sand 34 m, half boards 83 m,
  full boards 161 m (= firm), tyre chains 47 m, road 161 m. Walking pace is the floor, not the average: partial softness is faster, crests and road are normal.
- Dead-stretch risk: the dune sea route is road-borne (road corridor firm); deep sand is only where the driver chooses a line off-road or the road ends. Riders' jobs on sand
  (lay boards, dig/winch anchors) are still to be built.

## What players build (all reuse the Amazonas build system / inventory)
| Build | Answers | Notes |
|---|---|---|
| Traction boards (planks/scrap laid flat) | soft-sand patches | cheap, fast, wearable; the signature build |
| Run-up ramps / kickers | steep dune faces | need speed, not just a bridge |
| Wadi / canyon bridges + scaffold towers | broken spans, long drops | the Amazonas plank gameplay, bigger |
| Winch anchors (dug-in tyres/barrels/logs) | slopes, bogged bus | support-player job |
| Tarps / water barrel (optional) | heat on engine/cargo | only if heat is added; undecided |

## Route beats (draft order, `DesertLayout.Control`)
1. **Salt flat start** (Base Camp): fast, flat, cracked crust; teaches speed.
2. **Dune sea**: soft sand with firm crest lines; pickup camp P1 (nomad camp).
3. **Dry wadi** with a flash-flood event: broken bridge; the flood is the pressure, not a timer.
4. **Ruined railway / viaduct**: half-broken free structure to ride or reuse; pickup camp P2.
5. **Canyon switchbacks**: steep, narrow, no dodging; needs ramp or winch; pickup camp P3.
   Canyon team beats (lane CANYON, see D-canyon in DECISIONS): **chasm jump** (kicker or plank bridge over a sand pit, return ramp) -> **rockfall squeeze** (boulder plug; riders shove the bench boulders down the slot chute, or the driver rams) -> **cliff-edge switchback** (17 m drop on the bend's outside) -> **crumbling ledge** (7.2 m break, central pier, two weak plank spans).
6. **Sunken City** (EXTEND 2026-12-15, Control 20-25, `Beat.SunkenCity`): the canyon opens into a crater (`DesertHeight.CityRim`, road cuts through the rim). A collapsed gate, an
   obelisk avenue (some toppled), rubble, and the half-buried seated **Colossus** (`Own_Desert_Colossus_01` + `_Head_01` + `_Sand_01`, ~33 m tall, sunk 3 m into a sand drift; one arm snapped, hands on knees; D-colossus) beside the plaza. Build-to-cross: the
   **temple steps**, a 2.4 m terrain ledge across the street (`DesertLayout.TempleLedgeArc`) that needs a plank/log ramp (big supply stacks before it). Crash-friendly: the avenue is
   a slalom of static obelisks.
7. **Salt Pan** (Control 26-28, `Beat.SaltPan`): blinding white firm crust (`DesertExtend.SaltWeight` painted by the terrain), fast, but two **storm dust drifts**
   (`DesertLayout.SaltDriftStart/End`, deep soft sand like the dune sea drifts) cut the road; a field of wrecked caravan wagons (`Own_Desert_Wagon_01`), bones and gravestone obelisks.
8. **Oasis delivery** (Control 30, moved from the canyon exit out to (-1050, -650)): final obstacle (bog or rope ferry) echoing the Amazonas barge.

Route is ~7 km now (was ~3.6 km). Map widened to x -1700..1150, z -1900..1150 (terrain 1025 samples, ~2.8 m cells). The four extension camps are decor-free: the package
split (3+4+3, `PackageRules.PerCamp`) is shared with the Amazon, so the new beats have no extra package camp (open item: a 4th camp needs PerCamp per level).

## Reuse vs new
Reuse: inventory, build pieces, planks/ramps, `SurfaceGripZone`, mounts (tyre chains -> sand tyres), ragdoll, checkpoints,
recovery, minimap. New: soft-sand drag tuning, winch/anchor system, flood event, a reusable level-builder shape (Amazonas is
hardcoded to its own layout; extract only what the second map proves it needs).

## Open questions (do not decide silently)
- Does the package/pickup loop stay "10 packages, 3 camps"? Draft assumes yes.
- Heat/overheat hazard: in or out?
- Sandstorm visibility windows: pure atmosphere or a gameplay hazard?
- Shared level builder: extract now, or build the desert by copying the Amazonas pattern first and extracting after.

## Scaffold checklist (nothing below exists yet)
- [x] Design doc, layout contract, sand math + tests
- [x] `DesertHeight` stub (corridor + pads + low dunes, tested; no wadi/canyon/dune faces yet)
- [x] Softness field `DesertSoftness` (tested)
- [ ] `DesertZones` (look per stretch)
- [ ] Scene builder under `Editor/Levels/Desert/`, new scene
- [x] Sand surface wired into the vehicle (RaycastVehicle.SoftnessAt)
- [ ] Camps, loot plan, crossings, delivery pad (needs the owner's go-ahead on assets)

## Start pyramid (2026-12-15)
The run starts on the summit of a stepped helical ziggurat at Base Camp's old spot (centre -900, 700). One continuous road spirals down 7 laps (about 4.7 km, 10 m drop per lap, ~1.5 % grade, 18 m terraces, 12 m road band, 3 m breakable parapet strip on every outer edge) and exits on the ground at the east foot, then joins `Control[1]`. Driving off a terrace edge drops `TierH` = 10 m onto the lap below (the crash shortcut). Each terrace has a 6 m landing bank at its inner foot (up to 1.9 m, eases to the surface) so a falling rig lands tangentially.

API (all pure, `Core/Level/Desert/PyramidLayout.cs`, summary at the top of the file): `Height`, `IsOn`, `Terrace(x,z,out k,out u)`, `InParapet`, `InRoad`, `LandingY`, `RoadPoint(s)`, `ParapetSamples(spacing)` (position, outward, tangent, lap), `Spiral`/`SpiralY`/`SpiralArc`, `PointAt(r, th)`. `DesertHeight.Height` is the terrain (sunk 1 m under the pyramid, exactly ground level at its foot); `DesertHeight.SurfaceHeight` / `ILevel.HeightAt` is what you stand on: use it to place things. `DesertLayout.SpiralCount` = leading track samples that are the spiral; `TerrainElev` = track elevation the terrain follows (ground along the spiral). The pyramid is a generated mesh + MeshCollider (`Editor/Levels/Desert/DesertPyramid.cs`, assets in `Assets/_Project/Art/Desert/`, uncommitted). Scatter keeps off the footprint; `DesertSoftness` is 0 on and around it.


## Wadi oasis (lane WADI, 2026-12-15)
Geometry `Core/Level/Desert/DesertWadi.cs` (pure, tested in `DesertWadiTests`), builder `Editor/Levels/Desert/DesertWadiBuild.cs` (stream water meshes with `FragileCargo/Water`, `FragileCargo/Grass` carpet, palm groves, reeds, rocks). The stream weaves across the road between Control 8 and 10 and crosses it three times, in order:
1. **Ford** (arc `WadiArc`): the road dips 1 m into shallow water over a mud grip zone (`SurfaceGrip_Sink`). Boulders slalom the banks. Riders roll the eight loose logs from the approach banks into the mud lane to lay a corduroy road; the funny failure is the bus bogging down and the crate sloshing.
2. **Stepping-stone pond**: three 3-4 m gaps between the banks and two terrain islets with plank anchors in each gap (the build kit lays planks; the host breaks overloaded ones, dropping the rig into a 3 m pit of water = recovery).
3. **Broken bridge**: an 8.8 m pinch. Left lane: kicker + landing ramp (jump it, mistime it and splash). Right lane: a stone pillar and two plank spans.
Elsewhere the channel is 1.8 m deep with steep banks, so crossing at a non-designed spot is a swim. A waterfall (2 m step) feeds the stream upstream of the ford. Pits are the named exception to the 0.8 slope cap (`DesertWadi.NearPit`).


## Slapstick sites as forcing terrain (lane FORCE, 2026-12-15)
| Site | Arc (m from) | Barrier | Team action (rider job) | Driver alone? |
|---|---|---|---|---|
| Salt Ledge gate | Control 3 + 44 | 6 m rampart, gate corridor, portcullis | ACROBAT: tarp-bounce onto the 3 m ledge, stand on the plate: gate lifts for 24 s | No (long way round > 400 m is walled; the plate is only reachable by bounce) |
| Crank Gap | Control 3 + 130 | 4.4 m ravine across 9.5 m of road | WINCH HAND: hold the crank until the deck locks; driver crosses before the pawl slips | No |
| Plank Flinger gate | Control 4 + 155 | 4.2 m rampart + portcullis | STOMPER + PASSENGER: slam the board, the passenger flies over the wall onto the wall-top plate | No (walking the ridge from its tapered end is a ~150 m trek) |
| Millstone gate | Control 7 - 105 | 7 m rampart + portcullis + stone chute | PLATE RUNNER: step on the plate: gate lifts and the 1.5 m carved stone rolls across the corridor; driver times the dash | Yes, by driving over the plate (left edge, deliberately) and timing the stone |
| Big Jump | Control 12 - 30 | 4.4 m ravine across 6 m of road | DRIVER: kicker jump. Falling short = pit (sand floor), turning bay + lane back to the near side, costs time and crate integrity | Yes (it is the driver's skill beat) |
Tested in `SlapstickTerrainTests` (barrier depth/length, road corridor intact, no short detour, recovery path + turning bay) and `GateLatchTests`.

## Salt Gusts (lane BEAT2, 2026-12-16)
Beat-gap audit (`GustRulesTests.TheBeatGapAudit...`): before this lane the longest stretch without a rider beat was the run after the temple steps to the oasis (1.49 km: the salt pan between its two drifts, the wagon field, the gorge). New slapstick site `SiteId.SaltGust` (id 8, `Flat`) at Control 27 + 40 in the Salt Pan zone: see `Docs/design/CHALLENGES.md` and D-beat2. Next-longest gaps, still open: Crank Gap to Flinger (dune sea start, 1.18 km, driver kickers and tarps only) and temple steps to the gusts (0.93 km: crater rim, pan descent).
