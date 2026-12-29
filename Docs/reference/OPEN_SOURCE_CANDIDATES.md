# Open-source code candidates (research 2026-12-12; nothing vendored)

Code/tools, not art (art is in `OPENSOURCE_SURVEY.md`). Licences read from GitHub API `license.spdx_id`; Unity 6.3/URP fit is my reading of the repo, **not tested**. Hours = one agent. Adopt route = `Tools/setup.py` + `Tools/thirdparty.lock.json` + row in `THIRDPARTY.md`. Banned list and locked networking/Steam rows untouched. Anything touching physics stays server-owned.

| # | Candidate | Licence / activity | Replaces in our code | Cost | Risk | Verdict |
|---|---|---|---|---|---|---|
| 1 | **Unity Splines** `com.unity.splines` (Unity first-party UPM package; Unity Companion Licence, not on our list: owner OK needed) + MIT road-mesh refs below | Unity-maintained | Hand-placed `TrackPath.cs` points; gives editable curves, nearest-point and sampling for roads, rivers, bridges, camera rails, bot routes | 4-6 h | Low (first-party, Unity-required class of dep). Licence wording needs owner OK | **ADOPT** (ask owner) |
| 2 | rmguney/active-ragdolls (MIT, pushed 2026-11) | MIT | Own ~400 LOC `NetworkedRagdoll*`. Prior call: skipped (needs get-up clips, active not passive) | 8-14 h | Medium (4 stars, Mixamo demo assets) | **SKIP** (stands; revisit only if passive flop looks bad) |
| 3 | adrenak/Tork (MIT, 445 stars, last push 2020) | MIT | Port 4 tiny add-ons only: anti-roll, downforce-vs-speed, steer-vs-speed, mid-air stabiliser into `VehiclePhysics` + `VehicleConfig` SO | 2-4 h | Low (copy formulas, keep attribution) | **ADOPT** (port, no package) |
| 4 | eviltwo/InputGlyphs (MIT, 50 stars, pushed 2026-10) | MIT | Hand-rolled prompt text in `BuildHud`/`HudDirector` ("press E"); shows the right Xbox/PS/keyboard glyph per bound key, follows rebinding. Needs glyph sprites (Kenney Input Prompts is CC0) | 3-5 h | Low-Medium (UI wiring; UI module must not reach simulation) | **ADOPT** |
| 5 | Youssef-Afella/UnityURP-InfiniteGrass (MIT, 462 stars, 2026-02) | MIT | Part of `VegInstancer` grass; GPU-instanced wind grass over the whole terrain | 6-10 h | Medium (URP renderer-feature + RenderGraph on 6000.3; test in scratch clone first) | **MAYBE** (trial only) |
| 6 | elrod/Unity-SplineRoadUtils (MIT, 33 stars, 2025-05, needs Unity 6000+) | MIT | `RoadArt.cs` ribbon mesh + junctions if #1 adopted; read first, copy only mesh/UV extrusion | 3-5 h | Medium (small repo, we already extrude roads ourselves) | **MAYBE** (reference after #1) |
| 7 | nicholas-maltbie/OpenKCC (MIT, 805 stars, last push 2023) | MIT | Rider on-foot movement if our capsule controller keeps snagging (steps, slopes, moving platforms like barge/minibus) | 6-10 h | Medium-High: kinematic motion on a moving deck + FishNet prediction is hard; stale | **SKIP** (revisit if rider walking is a top bug) |
| 8 | daniel-ilett/water-urp (MIT, 189 stars, 2020) and aniruddhahar/URP-WaterShaders (MIT, 2023) | MIT | `RiverWater.cs` / existing water; only shore-foam / depth-fade shader ideas | 4-6 h | High (Shader Graph from URP 7-12, stale; ours already works) | **SKIP** |
| 9 | bilal-arikan/UnitySimpleMiniMap (MIT, 2026-09) / DMeville/DMMap (MIT, 2022) | MIT | `MapMarkerFeeder` + existing map (check our UI first; ours reacts to Core events, which is the rule) | 3-5 h | Low value (we have a map) | **SKIP** |
| 10 | TLabAltoh/TLabVehiclePhysics (MIT, 15 stars, 2026-10) | MIT | Fresh WheelCollider-free vehicle model; would replace the car the net is predicting | 20 h+ | High (rewrites predicted car, tiny community) | **SKIP** (only a reference read for suspension formulas) |

Nothing permissive and maintained found for: bridge/rope destruction (use built-in `ConfigurableJoint` chains + `breakForce`, as `Plank`/`Barge` already do), wind foliage shaders beyond #5, tyre-track decals, camera (Cinemachine 3 already in stack), audio (stock `AudioSource` + our `EngineAudio`), UI tweens (banned; coroutines + `Mathf.Lerp`).

## Ranked by time saved
1. Splines (#1): biggest leverage, every future biome needs paths for track, river and bridges.
2. InputGlyphs (#4): rebinding/controller prompts we will otherwise hand-build for Steam; Steam Deck/controller users see wrong prompts without it.
3. Tork formulas (#3): cheapest tuning win for the "slapstick" handling feel, no new dependency.
4. InfiniteGrass trial (#5): only worth it if grass density is the visible weakness after the art pass.

## First steps (top 3)
- **Splines:** add `"com.unity.splines"` to `Packages/manifest.json` (owner OK first), run `python3 Tools/unity_compile_check.py`, then port `TrackPath.cs` to sample a `SplineContainer` behind the same API so `RoadArt` and bots do not change.
- **InputGlyphs:** add it as a pinned entry in `Tools/thirdparty.lock.json` (MIT, sha256 via `setup.py --pin`) vendored under `Assets/ThirdParty/InputGlyphs`, reference it from `FragileCargo.Game` only (a UI-layer binder in Game, not UI/Core), and swap one prompt in `HudDirector` as the proof.
- **Tork:** `curl` the raw `AntiRoll.cs`, `DownForceVsSpeed.cs`, `MaxSteerAngleVsSpeed.cs`, add matching fields (default 0 = off) to `VehicleConfig_Junker.asset`, port the formulas in `VehiclePhysics` with an MIT attribution comment and one `VehicleSimulationTests` soak.

## Notes
- Unverified: Unity 6000.3/URP 17 compile for all; GitHub licence field only (LICENSE text not read for #1, #6-#10). Verify the LICENSE file before vendoring.
- Windows/Steam-client behaviour of anything adopted is unverifiable here.
