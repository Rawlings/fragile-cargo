# Roadmap

North star: a 4-player Steam co-op where a car + trailer carrying a fragile crate crosses a river barge, collapsed bridge,
mountain pass and dunes, and the *physics* — not the UI — is the fun. The biggest risk is not content, it is making
**host-authoritative, client-predicted vehicle + hitched-trailer physics feel good over a real network**. So we prove that
first, with grey boxes, before building anything pretty.

Conventions: "exit criteria" are testable and gate the next phase. Tickets are the first three to pick up.

---
## Phase 0 — Networked physics spike (go / no-go)  · target ≈ 2–3 weeks
**Question:** can FishNet prediction + host physics keep a car, a `ConfigurableJoint` trailer and a loose crate stable and
responsive for 4 players at realistic latency?

Scope: one flat test scene, grey primitives, **no art, no UI, no Steam**. FishNet's default transport on loopback/LAN with its
latency/loss simulator. Build the sim in `VehiclePhysics` / `CargoSystem` (network-agnostic) and the prediction adapters in `Networking`.
Compare two vehicle models: (A) `WheelCollider`, (B) raycast suspension + friction on a plain `Rigidbody`.

**Exit criteria (measured, logged by an automated in-editor soak harness; fill in thresholds after the first baseline run):**
1. *Stability:* 10-minute soak with driving inputs from a scripted bot — no NaN, no body speed > 60 m/s, hitch never separates unless commanded.
2. *Desync:* with 100 ms RTT, 2 % loss, 20 ms jitter, client-predicted car position error vs server ≤ 0.25 m at p95 and ≤ 1 m at p99.
3. *Rubber-banding:* ≤ 3 visible reconciliation corrections (> 0.25 m snap) per minute of steady driving at that profile.
4. *Trailer & crate:* trailer yaw/roll error ≤ 5° p95; discrete events (crate damage ticks, cargo ejected) match between host and clients 100 %.
5. *Cost:* host with 4 players and one car + trailer + 3 loose props ≤ 2 ms physics per frame on the target laptop-class machine.
6. *Decision recorded* in `DECISIONS.md`: WheelCollider vs raycast wheels, and whether the trailer is predicted or server-driven with client interpolation.

**Risks:** WheelCollider not rollback-friendly; joint chains amplify desync; prediction cost scales with the number of Rigidbodies;
passengers/ragdolls riding on a predicted vehicle. **Fallback ladder:** raycast wheels → trailer as server-only physics with interpolation
→ driver-authoritative vehicle (owner simulates, server validates) → shrink scope to host-only physics.

**First tickets**
- ~~P0-1 `VehiclePhysics`: car on a plain `Rigidbody` with a `VehicleConfig` ScriptableObject; EditMode tests for the config math, PlayMode soak scene.~~
  **Done (model B only).** Raycast-suspension + friction-circle car (`RaycastVehicle`), `VehicleConfig` SO, plain-data `VehicleInput`, `ScriptedDriver` bot,
  `SoakReport` against the Phase 0 stability limits, greybox builder, and `Sandbox_Vehicle.unity` (menu *Fragile Cargo ▸ Phase 0 ▸ Build Vehicle Spike*;
  drive with WASD/Space, `B` toggles the bot, `R` resets). 31 new EditMode tests step the real PhysX scene manually (`Physics.simulationMode = Script`):
  settle height, acceleration, top speed, braking without chatter, reverse, steering, NaN-proof input, ramp jump/landing, a 120 s bot soak
  (no NaN, max 21 m/s, never upside down) and bit-exact repeatability. **Not yet done for criterion 1:** the 10-minute soak and the model-A
  (`WheelCollider`) comparison — needed before D-011 can be closed. Handling *feel* has not been judged by a human.
- ~~P0-2 `Networking`: FishNet bootstrap (host/join on loopback), predicted car adapter, in-game network-condition presets.~~
  **Done.** `NetworkedVehicle` (FishNet prediction v2: quantised-input Replicate, Rigidbody + hidden-state Reconcile, held-input when a tick has no real
  input), `NetSession` (host/server/client, CLI args), `NetworkConditionSimulator` + six presets (Perfect/Lan/Good/Typical/Poor/Awful), `ReconcileStats`,
  scene `Game_Amazon.unity`, and `Tools/net_smoke.py` which runs a real dedicated server + client(s) as separate macOS player processes.
  Measured on loopback (50 Hz ticks, bot driving ~340 m in 40 s): Perfect and Typical (100 ms RTT, 2 % loss) p99 reconcile error 0.003–0.005 m, none above 0.25 m;
  Poor (200 ms, 5 %) p99 0.10 m with 17 corrections above 0.25 m (max 0.37 m). A second client sees the driver's car move (state forwarding works).
  **Correction bursts diagnosed (P0-3a):** the 12–16-correction bursts at 0.7–1.5 m were a *measurement* slip: the reconcile's tick label is occasionally off by one
  against `LocalTick` history, so the error equalled exactly one tick of travel at tick N and was 0.000 at N±1 (seen in `[NETDIAG]` lines). `NetworkedVehicle` now scores such
  reconciles against the matching neighbour tick and counts them as `tickSlips`; `ReconcileStats.CountEventsAbove` counts runs as single events. After that, 18 repeated
  20 s runs (Good/Typical/Poor) show p99 ≤0.015 m, max 0.38 m, nothing near 1 m; 5 of 18 runs have 1–2 isolated single-reconcile corrections of 0.26–0.38 m (client ~1 tick
  ahead while accelerating, so a genuine small input-timing mismatch), i.e. up to ~6 events/min in the worst run vs the ≤3/min target. Still open: why the tick label slips,
  whether the remaining ones are an input-timing offset, and the 10-minute soak, trailer and crate criteria.
  **10-minute soak (car only, Typical = 100 ms RTT / 2 % loss / 1 % reorder, loopback, 1 driver bot, 5.1 km):** 29 355 reconciles, p95 0.005 m, p99 0.008 m, max 0.235 m,
  0 corrections >0.25 m, 27 tick-label slips, no flip, server and client agree on distance (5143 vs 5142 m). Meets the car-only desync criteria on this profile.
  Not covered: Poor profile at 10 min, multiple clients, trailer/crate, ≤2 ms physics cost, real network/Steam.
  **Redundancy ruled out:** raising FishNet input redundancy 3→6 (`-stateinterp 5`, an experiment hook via reflection) over 8 Poor runs each gave 6 events vs 5 for the
  default and a worse p99 (0.02–0.10 vs ~0.01), so the remaining corrections are not lost inputs. Default kept. Host-with-local-client and the
  interactive scene are untested; Steam transport is not exercised (Tugboat/UDP is used).
- P0-4 Trailer + crate (offline EditMode-verified, then networked — see "P0-4b" below): `CargoSystem` now has `HitchConfig`/`Hitch` (ConfigurableJoint, locked linear, yaw/pitch/roll limits,
  damper-only drives, projection), `CrateConfig`/`Crate` (impulse-threshold damage, `Damaged` event channel, `DamageEnabled` for mirroring clients) and `CrateMath`; the trailer is a
  passive `RaycastVehicle` (`GreyboxVehicleBuilder.TrailerLayout`, no drive/steer). 120 s bot soak with car + trailer + crate: hitch gap max 3 mm, trailer roll max 1.6°, crate never left the
  deck, no NaN, max 18 m/s. Caveats: (1) trailer rigs are *not* bit-repeatable run to run (car-only is), ~0.1 m after 30 s, depends on PhysX creation history; (2) `Crate.OnCollisionEnter`
  is not exercised in EditMode (Unity does not dispatch it) — damage logic is tested via `ApplyImpact`, the collision callback still needs a PlayMode/net-smoke check; (3) trailer prediction, crate
  replication and host/client event parity (criterion 4) are the next step; (4) physics cost (criterion 5) not measured.
  **P0-4b networked (loopback, 20–30 s runs, Perfect/Typical/Poor, 1–2 clients):** trailer and crate are separate server-spawned, client-predicted NetworkObjects
  (`NetworkedTrailer`, `NetworkedCrate`) joined by a hitch created locally on every machine from a SyncVar; one FishNet physics step covers car + trailer + crate.
  Trailer position error p99 ≤0.006 m, orientation p95 0.00° / p99 ≤0.21° / max ≤0.95° (criterion: ≤5° p95); crate position p99 ≤0.008 m. **Crate damage events match host and
  clients exactly** (count and integrity, both drivers and observers; server injects 3 scripted impacts via `-crateimpacts` plus whatever real collisions occur — one real
  collision damage tick happened in every run, so `OnCollisionEnter` does fire on the server in a player). Found on the way: for server-driven predicted objects the reconcile's
  own tick is the *server* tick; history must be keyed by `PredictionManager.GetReconcileStateTick(true)` (client tick) — doing so also applies to the car.
  **5-minute Typical soak with cargo (1 driver, 1.2 km):** car p99 0.005 m / 0 events >0.25 m; trailer pos p99 0.003 m (max 0.10 m), orientation max 2.26°; crate events 8 = 8 on host and
  client. **Correction (found later):** I first wrote that the bot's driving destroyed the crate. Most of that damage was the 3 *scripted* impacts the harness injects (`-crateimpacts`, 3 × 22.4 integrity); real collisions were about one per minute of bot driving (a 90 s run saw a single 175 N·s hit; threshold 120 N·s, 0.08 integrity per N·s above it). `CrateConfig` still needs feel-tuning, but the bot does not wreck the crate.
  **Criterion 5 (cost), 4 autodriving clients + dedicated server, 12 bodies (4×car/trailer/crate), Typical and Poor, 6 runs × 30 s:** FishNet physics step p50 0.08–0.19 ms, p95 ≤0.29 ms,
  max 1.33 ms on clients / 0.44 ms on the server (limit 2 ms); parity of crate events held in all 6 runs. Caveats: Apple Silicon dev machine, all 5 processes on one box, no loose props yet
  (3 are in the criterion), client reconcile replays are not in the figure, whole-tick time on clients was ~3 ms p50 (contended machine; needs a profile before trusting).
  **Criterion 2 profile verbatim (`Spec`: 100 ms RTT, 2 % loss, ±20 ms jitter re-rolled every frame per side), 6 × 30 s with cargo:** car p99 ≤0.005 m, max ≤0.25 m, 0 events >0.25 m;
  trailer orientation max ≤1.85°. Host mode (`-host`, listen-server with local client) also runs clean (153 m, crate events consistent).
  Still open: joint under heavy impacts/jitter, visual smoothing of trailer/crate (Graphics child set, not eyeballed),
  trailer ownership/authority decision for D-0xx.
- **Phase 0 scorecard (loopback, macOS, Tugboat/UDP; measured by `Tools/net_smoke.py` + EditMode soaks):**

  | # | Criterion | Result | Status |
  |---|---|---|---|
  | 1 | 10-min soak: no NaN, speed ≤60 m/s, hitch never separates | 10 min `Spec` with car+trailer+crate, 2 371 m, max 20.4 m/s, finite, hitched throughout; 120 s EditMode soak hitch gap ≤3 mm | met (single bot, loopback) |
  | 2 | Desync ≤0.25 m p95 / ≤1 m p99 at 100 ms RTT, 2 % loss, 20 ms jitter | p95 0.003 m, p99 0.005 m (10 min, 29 684 reconciles) | met |
  | 3 | ≤3 corrections >0.25 m per minute | 1 event in 10 min (0.289 m) | met |
  | 4 | Trailer yaw/roll ≤5° p95; discrete events match host/clients 100 % | angle p95 0.00°, max 1.16°; crate damage events and integrity identical host vs clients in every run (10-min: 6 = 6) | met |
  | 5 | ≤2 ms physics, host with 4 players + car/trailer + 3 loose props | FishNet physics step p95 ≤0.30 ms; one client spike 2.26 ms in 10 min | superseded by the props row below |
  | 6 | Decisions recorded | D-014 (raycast wheels adopted without a WheelCollider comparison; trailer predicted) | met, with the caveat in D-014 |

  **Criterion 5 with the 3 loose props (`NetworkedProp`, `PropSpawner`), 4 driving clients + server, 15 bodies, `Spec`, 3 × 30 s:** FishNet physics step (client figures include reconcile replays, ~22 000 samples per client)
  p50 0.09–0.11 ms, p95 ≤0.23 ms, p99 ≤0.29 ms, max 1.2–1.6 ms, **0 samples over 2 ms**; server p99 ≤0.38 ms, max ≤0.89 ms. An earlier run right after a rebuild showed 3–26 ms spikes (cold start; not reproduced).
  Props did cause occasional corrections (1 event >0.25 m on a client in 1 of 3 runs) — expected when cars shove props; watch it. Apple Silicon dev machine, not a "laptop-class target" measurement.

  **Re-run after the visual/art/animation/PlayMode work (2026-12-12), 10 min `Spec`, 2 driving clients + dedicated server:** client 0 p50 0.001 / p95 0.003 / p99 0.016 m, max 0.283 m, **1 correction >0.25 m in 10 min**; client 1 p99 0.002 m; hitched throughout, 1 481 m, no NaN; crate events host = clients; server physics step p50 0.15 / p95 0.27 / p99 0.32 / max 0.59 ms, 0 of 30 071 over 2 ms (whole-tick max 6.42 ms once: a 5-min re-run with `[TICKSPIKE]` logging showed the dedicated server's only tick >4 ms at t=300.3 s, i.e. at shutdown as clients disconnect, with no GC collection in that window; during play its tick was p50 0.26 / p95 0.32 ms. Clients' whole tick is p50 ≈3 ms because it includes reconcile replays plus the harness). The visual changes did not move the networking numbers.

  **Not covered by Phase 0 as run:** real network or Windows, Steam transport (FishyFacepunch is vendored but never exercised), more than one *driving* bot per car type beyond 30 s runs, driving feel
  (nobody has driven it by hand), visual smoothing of trailer/crate, and crate damage tuning (real bot collisions are ~1/min and mild). A hands-on session is the biggest remaining unknown.
- P0-3 Soak/measurement harness (start from `NetSmokeRun`/`ReconcileStats`; count corrections as *events* not per-tick samples, many seeds, 10-minute runs, trailer + crate): bot driver + CSV log of error/correction/physics-ms; a CI-friendly command that prints the exit-criteria table.

---
## Phase 1 — River-barge vertical slice · target ≈ 6–8 weeks after Phase 0 passes
**Deliverable:** one playable level, greybox art, 1–4 players on LAN/loopback, start to finish:
junk car + trailer drive onto a river barge, the barge drifts, a gap/broken ramp must be bridged with a plank the support
players place, and the driver delivers the Fragile Cargo crate to the far dock with some integrity left.

**Exit criteria**
1. A full run (spawn → barge → plank bridge → delivery → results screen) completes with 1 and with 4 clients; scripted-bot regression passes in CI-able PlayMode test.
   *PlayMode:* `FullRunPlayTests` (`Tools/unity_test.py --mode PlayMode …`, see CLAUDE.md) runs the whole level inside the Editor with a hosted bot and passes (delivered, integrity 100, 61 s, ~71 s wall). One process, no lossy network, one player; the multi-client/lossy gate stays `net_smoke.py`.
   *Progress:* the whole chain now runs over loopback with **1 client** (not 4, not PlayMode): `net_smoke.py --fullrun --drivers 1 --seconds 100 --shots DIR` on Spec — a bot U-turns, boards the barge, waits while it casts off, drifts and docks against a bumper (3 m of open water to the far dock), asks the host for a plank (retrying until the barge is in reach), crosses the plank with the whole rig, parks in the `DeliveryZone`; the host's `RunDirector` (delivered when the crate settles in the zone for 1.5 s, lost at 0 integrity) broadcasts the verdict and every client raises `RunEvents.Finished` → `UI.ResultsScreen` (grade, integrity, time). Result: host and client both `delivered=True integrity=32.8 time=61s` (the 3 scripted `-crateimpacts` account for all the damage: the barge, bridge and docking added none), plank held (peak per-step load ~85 kN on the host vs 20 kN limit — absorbed by `OverloadSeconds`), crate events 3 = 3. Screenshots confirm the scene. Findings on the way: a plank 0.4 m short of the span was silently rejected, and a bot that drove into the open gap fell 900 m. **Recovery added:** the host puts a rig that drops below `RespawnConfig.KillHeight` (−15 m) back at its spawn pose, stopped, with the car/trailer hidden state cleared and a flat crate penalty (`Crate.ApplyFlatDamage`); `net_smoke.py --fullrun --noplank` verifies it (host `respawns=1`, car never below −15 m on the host and −19 m seen on the client before the correction, host and client agree on the verdict — here “cargo lost”, since the fall's impact plus the injected hits destroyed the crate). Unverified: how the correction looks on the client (a large reconcile jump, no visual smoothing choice made), and respawn at a checkpoint rather than the start. **4 clients now covered:** `net_smoke.py --fullrun --roles --clients 4 --seconds 100` on Spec — client 0 drives (one rig: car + trailer + crate), clients 1–3 are support players (`NetworkedSupport`: placed locally on the car from a SyncVar, no prediction, no network cost) and a rider asks the host for the plank (the host derives the aim from the car's pose, never from the client). Every client and the host agree on the verdict (`delivered=True integrity=32.8 61 s`), planks=1 unbroken, crate events 3 = 3 on all five processes, one HUD crate announcement per client. This also satisfies criterion 4's "usable by a non-driver while the car moves". Harness lesson: the host exits when the driver finishes, so riders now run 8 s shorter or their reports are taken after a disconnect (looked like 'no support, no verdict'). **Seen in the player:** `--shots` now also draws overlay UI (the windowless player has no back buffer, so canvases are pointed at the capture camera for the shot) and takes one shot 1.5 s after the verdict: the results screen renders (Delivered / Grade C / integrity / time) and the integrity bar tracks the crate. Looking found a real bug the unit tests missed: the bar was always drawn full width (a filled `Image` with no sprite ignores `fillAmount`); it is now sized by anchor. **Repeat sweep:** `--fullrun --roles --clients 2 --conditions Spec,Poor --repeat 2` = 4 of 4 full runs delivered (integrity 32.8, 61–62 s, plank held, no respawns, host and clients agree) — the full level is not a one-profile fluke. **Recovery restarts the crossing:** a rig recovered after a fall also puts the barge back at its mooring (at rest, moored; one reconcile correction), otherwise the cast-off barge was gone and the level unwinnable. EditMode-tested; `--fullrun --noplank` ends with the host barge `moored=True speed=0.00`. **Fast regression gate:** `FullLevelTests` (EditMode, real PhysX, ~1 s of wall time) plays the whole level offline — board, cast off, barge stops at the buffer, plank laid, cross, settle in the delivery zone — and asserts delivered, plank held, crate never off the trailer, hitch never separated, nobody fell; a weak-plank variant asserts the bridge breaks and nothing is delivered. It does not need a player build, so it runs on every `unity_test.py`. **Not covered:** a PlayMode test through FishNet (the loopback `net_smoke --fullrun` stays the networking gate), rider movement/grab/stumble (criterion 5), what a rider's HUD shows beyond the integrity bar, the results screen has been unit-tested but not seen rendered in the player, no waves, no respawn/fall recovery, the plank/anchor placement is by fixed scene anchors, not aimed.
2. Car + `ConfigurableJoint` trailer + crate behave per Phase-0 criteria on the barge (a moving, floating platform — new risk: rider physics on a moving body).
   *Progress:* barge simulation core done, offline only (not networked, not in a scene yet): `Barge` (dynamic hull on spring points under it, relaxing toward `BargeConfig.Flow`), `BargeMath`. EditMode PhysX tests: an empty barge settles level at its draft and drifts at the current speed without bobbing; a real car drives off a dock onto the moored barge, parks, and rides downstream with the deck (car/barge speeds match, 0.02 m slide); an off-centre car tilts the hull ~1.2° without capsizing; the **whole rig** (car + hitched trailer + crate) boards, parks and rides 18 s of drift with hitch gap ≤ 1 mm, 0 steps with the crate off the deck, barge tilt ≤ 1°. No code change to the car was needed: its wheels already measure velocity relative to the body they stand on and push back on it. **Networked and measured:** `NetworkedBarge` (server-spawned, client-predicted like a prop; hidden state is `Moored`, reconciled with the body; the host casts off after the deck carries ≥ `CastOffLoad` for `CastOffDelay`). The net scene now has a 20 × 120 m harbor basin, a moored barge and a `BoardingRoute`; `PursuitDriver` (pure bot, tested) U-turns, lines up with the dock and parks on the deck. `net_smoke.py --board --drivers 1 --seconds 45 --repeat 2` on Spec: both runs passed — the rig boarded and rode downstream (barge 1.50 m/s, car-vs-deck speed ≤ 0.19 m/s, tilt ≤ 0.1°), barge prediction error p99 0.008–0.011 m, max 0.042–0.050 m over ~2,200 reconciles, host/client crate events equal (3 = 3). Caveats: loopback only; one rider (more riders and a trailer swing across a boarding lip are untested over the network); the barge is flat water with no waves or flow variation; the basin has no real water mesh; the dock/deck height match (≤ 10 cm) is by water-level tuning, not a ramp. Open: waves/rocking, boarding at a lip/gap, 4 riders, a support player who casts off instead of the greybox timer.
3. Crate has shifting centre of mass (driven by a `CargoConfig` SO) and an integrity value that drops on impact above a threshold, event-driven to a HUD bar.
   *Progress (started early, during Phase 0):* integrity + threshold damage done (`Crate`, `CrateConfig`); HUD chain done and verified over loopback with 3 clients (crate → `NetworkEvents.LocalCrateStarted` → `CargoHudBinder` → `Core.CargoEvents` → `UI.IntegrityBar`, one announcement per local player, bar logic unit-tested; **not eyeballed on screen**). **Shifting load done:** `CargoSlosh` (damped spring, pure, tested) driven by crate-frame acceleration, applied as a gravity couple (moving `Rigidbody.centerOfMass` every tick made PhysX creep the crate off the deck even at 5 cm), reconciled as hidden state (`Crate.StepLoad/RestoreLoad`). Tunables live in `CrateConfig` (`Slosh*`). Findings: (1) a ~0.06 m shift already tips the crate off the *open* flatbed in the bot's hardest turn, so the greybox default is 0.04 m and a test guards it — Phase 1 needs rails/straps or a wider deck; (2) clean A/B on `Poor`, 6 runs each: slosh does not worsen prediction (trailer p99 ≤0.009 m with slosh; the occasional 0.3–1.0 m burst shows up in both arms, 1 of 6 runs each — a separate Poor-profile issue, undiagnosed); (3) slosh raises *real* crate damage under the bot (about 6 vs 4 damage ticks per 40 s run, i.e. ~28 vs ~5 integrity) — needs damage/slosh tuning.
4. Plank placement: aim, snap to anchors, a plank that holds or snaps based on a `PlankConfig` load limit; usable by a non-driver while the car moves.
   *Progress:* simulation core done and EditMode-tested (not networked, no player input yet): `PlankMath.TrySnap` (pure anchor-pair snapping; gap must fit `Length − 2·MinimumBearing`), `PlankState` (overload time → break; short spikes survive), `Plank` (kinematic until overloaded, then splits into two falling halves — a plain dynamic plank just kept lying across the gap), wheel load reporting via `Core.ISupportLoad` (`RaycastVehicle` reports each wheel's normal force to the surface it stands on). Verified with a real car: crosses a strong plank, parked car loads it with ~its weight, weak plank breaks under an axle. **Networked slice done:** `PlankPlacer` (car-owner `ServerRpc`; the host snaps to scene `PlankAnchorPoint`s, rejects far/NaN/too-fast/occupied requests, caps 3 per player), `NetworkedPlank` (static, unpredicted; the host runs `Plank.Step` after each tick and publishes the break in a SyncVar, clients mirror; local halves fall independently — cosmetic), key **P** in `PlankInput`. `net_smoke.py --plank normal|weak` on Spec, 2 drivers: host and both clients agree on planks=2 and broken count (0 for normal, 2 for weak). Caveats: (1) the net spike has no real gap — anchors sit on flat ground so the plank only exercises the pipeline; the fall is covered offline; (2) one-step wheel load spikes reach 70+ kN (6× weight) at plank edges, which is why `OverloadSeconds` exists — tune before relying on `LoadLimit`; (3) clients' accumulated load readout is inflated by reconcile replays (they never decide breaks); (4) no support-player role yet — any car can place planks; (5) a client sees the break a few ticks after the host, so a car on the plank takes a small reconcile correction (not measured separately). Still to do: a role split (driver vs support), a real gap with a respawn/fall-recovery rule, measuring the reconcile hit at break time.
5. Grab/carry + ragdoll-lite for support players (stumble on impact) — optional if it threatens the schedule; cut first.
   *Status:* **not built** (cut). What exists instead is visual only: animated Synty riders (humanoid clips) that flinch on every crate-damage event and cheer on delivery, identical on every machine and checked in `net_smoke --roles --fullrun` (flinches = crate events, one cheer). No rider physics, grab, carry or stumble.
6. All tunables in ScriptableObjects; compile check + EditMode tests green; no allocation spikes > 1 ms from the new systems.
   *Allocation, measured not attributed:* 1 driver + dedicated server, 60 s, Perfect: client 93 KB/s (largest single-frame growth 160 KB), server 69 KB/s (largest 40 KB), 15–18 gen0 collections. Includes the smoke harness's own logging and FishNet internals; no profiler pass has attributed it, and a 1 ms GC-pause criterion is not directly measured. Treat criterion 6 as *not verified*.
   *Attribution (Editor, Profiler binary log, 40 s of the level, `AllocationProfileTests`, run with `-profallocs`):* the Editor/test-runner dominate (~4 MB/s, irrelevant); of the game's own samples the only steady allocator is the smoke harness (`NetSmokeRun.Update` → `GetComponent` null-error strings, ~620 KB/40 s, Editor-only), plus two 12 KB allocations in FishNet's `TimeManager.OnPostTick` and one-off spawn costs (`NetworkedPlank.Awake`, `Instantiate`). **No allocation from the vehicle, trailer, crate, barge, plank or reconcile code showed up.** The player-build 64–96 KB/s heap growth is therefore unattributed engine/transport overhead plus the harness; it is not reproduced by the Editor profile. Main-thread samples only; the Editor differs from a player.

**Out of scope:** Steam lobbies, final art/audio, other biomes, explosives, duct-tape repair, voice.

**First tickets**
- P1-1 Barge: buoyancy-lite platform with `BargeConfig`, vehicle boards/disembarks without joint explosions.
- P1-2 `CargoSystem`: crate integrity + shifting COM + damage events (EditMode tests on the damage model).
- P1-3 `FieldBuilding`: plank placement tool (ghost preview, anchor snapping, load-based break).

---
## Phase 2 — Steam & co-op plumbing  · after Phase 1
*Progress (compiled, UNVERIFIED):* `Networking/SteamLobbyService` (create friends-only lobby publishing the host's Steam id, join by lobby id, accept a friend's join request, leave); not wired into any scene; FishyFacepunch initialises Steam itself (AppID 480). `SteamTransportSwitch` + `-steam` launch flag add FishyFacepunch to the NetworkManager GameObject before it initialises (off by default; host `-host -steam`, guest `-client -steam -address <hostSteamID64>`). Nothing here has run against a Steam client, and the default UDP path is unchanged (full-level smoke passes). Still to do: wire the lobby into a menu, hand the lobby's host id to the guest's `-address`, and the real two-machine test.
Facepunch.Steamworks init, lobby create/join, friend invites, FishyFacepunch relay transport, AppID 480 dev flow, then a real
Steam test between two machines (cannot be validated on a single dev box — needs two Steam accounts). Reconnect/host-migration policy decision.

## Phase 3 — Content & game feel
Second and third biomes (collapsed bridge, mountain pass), duct tape repairs, ramps, explosives, ragdoll slapstick polish, audio pass
(Freesound CC0 / Kenney), Cinemachine camera rig, art pass beyond greybox.

## Phase 4 — Ship prep
Windows + macOS builds and notarisation, Steamworks store/depot setup, input rebinding, settings/accessibility, perf budget, crash reporting, playtest loop.
