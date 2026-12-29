# Level 1: "Amazonas" (design + build contract)

Decided 2026-12-12 by the owner. This replaces the flat greybox harbour strip as *the* level. Audio work is paused (everything is muted by default; `M` toggles). Test/soak/bot-playtest work is paused: **build mode** until the level looks and plays like a real level end to end.

## Vibe
A humid, green, slightly absurd Amazon-river delivery run: red-brown mud tracks through dense jungle, wide brown rivers, creeks with rickety log and plank bridges, stilt villages, canoes and river barges, hanging mist, warm low sun. Readable and colourful, still low-poly-stylised, but **textured and lit like a finished indie game**, never flat untextured primitives. Reference feel: a cheerful, chaotic expedition, not a children's toy.

## Gameplay loop (the rule that matters)
1. The team starts at **Base Camp** with an empty trailer.
2. The map has **3 pickup checkpoints** (villages / camps) scattered off the main track. At each one the driver pulls into the **pickup zone** and stops briefly; **one package** is loaded onto the trailer (visible crate/box added to the load). Packages are fragile (they share the crate-integrity rules).
3. The **Goal** (delivery zone across the big river, reached by the barge, with the bridge/plank section) **only accepts the delivery when all 3 packages are loaded**. Arriving with fewer shows "Need N more packages" and does not finish the run.
4. Run ends on delivery (with grade from remaining integrity + time) or when the cargo is destroyed. Enter = play again.
5. HUD: package counter `PACKAGES 1/3`, an objective pointer/marker to the next checkpoint (then to the goal), crate integrity bar (flashes on hits).
Support players keep their job: place planks at broken bridges, ride the barge, steady the load.

## Map contract (shared by every workstream: do not change without telling the lead)
World units are metres; +y up. The run flows from **north (+z) to south (-z)**. Map extents x in [-400, 400], z in [-420, 300]. Defined in code in `Assets/_Project/Scripts/Core/Level/AmazonLayout.cs` (the single source of truth for coordinates) and `AmazonHeight.cs` (the terrain height function).
- **Base Camp / spawn:** (0, z=230) facing -z (spawn points already exist in the scene builder).
- **Checkpoints:** P1 village (-55, 170), P2 sawmill (60, 95), P3 river camp (-45, 20). Each has a flat 30 m pad.
- **Main track:** a winding dirt track Base Camp -> P1 -> P2 -> P3 -> River dock, defined by `AmazonLayout.Track` (polyline, ~10 m wide). Existing hazards (washboard around z 200-170, a weaving chicane z 140-74, a hump z 40-48) are to be re-fitted onto the track or replaced by terrain-shaped equivalents.
- **Creeks and bridges:** creek C1 crosses the track near z=125 (intact log bridge), creek C2 near z=-5 (broken bridge: plank anchors, riders place a plank). Water level for creeks sits 1.5-2.5 m below the bridge deck.
- **River ride (2026-12-12, supersedes the final crossing below):** the raft casts off from the harbour dock and floats ~160 m east along the meandering river (`Core/Level/Amazon/RiverRide`) to a landing pier on the south bank at x=150; the delivery zone is the pad there (`AmazonLayout.DeliveryZone`). Old basin text follows for history.
- **The big river / harbour:** the existing basin x in [-10,10], z in [-92,-52] with the barge, quay and delivery zone is the **final crossing** and stays where it is (networking depends on it); widen it into a river that continues east and west beyond the quay, with jungle banks. The delivery zone is on the south bank at z about -92.
- **Terrain:** a real heightfield, not a flat slab: rolling jungle hills, river valleys, a flat corridor under the track and flat pads at checkpoints/spawn/delivery. Slopes next to the track max ~25 degrees so cars can recover; steep banks and cliffs are decoration away from the track.

## Gameplay loop v2 (owner playtest 2026-12-12, supersedes the "3 packages auto-load" rule)
- **10 packages** to deliver (Village 3, Sawmill 4, River Camp 3). At each camp the packages sit in a pile. They are **physical objects**: a player on foot walks to the pile, picks a package up (E; carried in the hands, slower walk), walks to the trailer and loads it onto the deck (E near the trailer; the package sits on the deck as a real box and can fall off on rough driving). The driver does not auto-collect anything.
- The goal accepts the delivery only when all 10 packages are on the trailer/delivered; otherwise "Need N more packages".
- **Invisible checkpoints** every ~100 m along the track (`CheckpointRules`, derived from `AmazonLayout.Track`); the last one passed is where recovery puts the rig.
- **Unstick (Backspace, hold ~1 s):** driver: car + trailer are put back on the track at the last checkpoint, facing along it; on foot: the player is teleported into the car (driver seat if free, otherwise a passenger/rider spot or next to it). Everything server-authoritative; costs a small crate penalty for the vehicle; always available for every player individually.
- Players can **jump onto the car and the trailer** and stand/ride on them (moving platform), the trailer hangs a bit further behind the car and is a bit larger, and the trailer's colliders must not make the car undrivable.

## Gameplay loop v3 (owner playtest 2026-12-12 #2): build-your-own-way slapstick
- **The car and the trailer have a big shared INVENTORY** (e.g. 60 slots, stacking by item type, big stack sizes). Players stash **building materials** found along the journey (planks, logs, rope, scrap metal, tyres, barrels, tarps, nails/bolts, sandbags, gas cans, wheels...) by walking up to the open vehicle and pressing E (or tossing items into the trailer) and take them out again at the vehicle. There is **way more material than anyone needs** on the route (piles at every camp, caches beside the track, crates, fallen logs): never waste time searching.
- Materials are **used to build things**: plank bridges over gaps, ramps and jumps, log bridges, scaffolding towers, winch/tow anchors, whatever is cheap and funny. Players should **prefer building their own bridge/ramp over repairing or using the existing one**: building is fast, fun, wobbly physics, and sometimes it collapses (slapstick). Build mode: hold a piece in hand, ghost preview with snapping to the ground/other pieces, place with the interact key, rotate with a key, pieces are real physics bodies (nailed to anchors or just lying) with strength limits.
- **Ragdoll everywhere:** players, riders and (optionally) cargo handlers flop: hit by the car, thrown by bumps, falling from the trailer, wiping out on a jump, tripping: the character goes limp (ragdoll), then gets up after a moment; bonus gags: ragdoll when the car brakes hard while standing on the trailer.
- The car must not **wipe out when going fast** (flip/spin out): speed-sensitive steering, anti-roll, grip and downforce tuned so only genuinely silly stunts flip it; a bigger, chunkier car.

## Minimap (owner 2026-12-12)
No world signs anywhere (removed). Navigation is a **minimap** (always on, top-right) showing terrain, river, track, all players, the car+trailer, checkpoints (camps plus the ~100 m invisible ones, next one highlighted) and the goal. **M** opens the large map (full level, pannable/zoomable); M or Esc closes. Mute moved to F10.

## Technical approach
- Everything is built by **Editor code at scene-build time** (`FragileCargo.EditorTools`, one static `Build` per workstream, all called from `GameSceneBuilder`) plus a few runtime-built visual components in `Game/Art/` (visual only, no colliders unless stated). Regenerate with `-executeMethod FragileCargo.EditorTools.GameSceneBuilder.Run`.
- Unity `Terrain` + `TerrainCollider` for the ground (vehicle raycasts must hit it; physics layers unchanged). Terrain layers use **real textures**: Poly Haven CC0 (mud, grass, rock, sand, forest floor) fetched with `Tools/fetch_cc0_assets.py` (pre-approved), promoted deliberately into `Assets/_Project/Art/`. Binary art stays uncommitted while git-lfs is missing (see CLAUDE.md); fetched by script/`setup.py`.
- Vegetation: our own Blender-built trees, bushes and rocks (`Assets/_Project/Art/Own/`), Kenney CC0 kits, Poly Haven models (no licensed packs: D-synty-1). Use GPU instancing / terrain trees, not thousands of GameObjects.
- Water: reuse `Resources/Shaders/FragileCargoWater.shader` + `WaterReflection`.
- Visual look: URP post, fog, sky, sun via `Editor/VisualSetup.cs` (tune for a hazy jungle morning).
- Networking-safe: no NetworkObjects placed in the scene (spawn from code); static scenery only, no per-frame work; no allocations in hot paths; respect assembly boundaries (`AssemblyBoundaryTests`).
- Pickups/packages are **server-authoritative** (SyncVar count in `Networking`, events through `Core`, HUD in `Game`/`UI`).

## Workstreams (parallel, disjoint files)
| # | Workstream | Owns |
|---|---|---|
| T | Terrain: heightfield, river valleys, flat pads, texture layers, terrain collider | `Core/Level/AmazonHeight.cs`, `Editor/Amazon/AmazonTerrain.cs` |
| W | Rivers, creeks, bridges (intact + broken with plank anchors), water, the widened harbour river | `Editor/Amazon/AmazonWaterBridges.cs`, `Game/Art/Bridge*.cs`, `Game/Art/River*.cs` |
| V | Vegetation, atmosphere: trees/palms/undergrowth scatter, lighting, sky, fog, colour grade | `Editor/Amazon/AmazonVegetation.cs`, `Editor/VisualSetup.cs` |
| S | Settlements and track: dirt track, Base Camp, 3 checkpoint camps (huts, stilt houses, package piles, flags), canoes, river dock dressing, hazard re-fit | `Editor/Amazon/AmazonSettlements.cs`, `Game/Art/Track*.cs` |
| G | Gameplay: pickup zones, package state, goal gating, HUD counter + objective marker, restart reset, bot route visiting checkpoints | `Core/Level/*` events, `Networking/Pickup*`, `RunDirector` rule, `Game/`/`UI` HUD |
Only the lead edits `GameSceneBuilder.cs` (it calls each `AmazonXxx.Build(...)`) and `AmazonLayout.cs`; ask for changes.

## Definition of done for this phase
A person can open the scene, press H, drive from Base Camp through three checkpoints (packages load), cross a bridge, ride the barge, cross the broken bridge with a plank, and deliver: and the whole way it looks like a jungle river game, not a grey test track. Screenshots of every stage exist. Not human-verified until the owner has driven it.
