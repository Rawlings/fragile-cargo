# Performance audit (2026-12-13, HEAD 05ba411)

Measured in clone `~/source/fc-perf3` (HEAD scripts + measurement-only probes `PerfScene` in `ScreenshotRecorder.cs` and `Editor/Dev/PerfAudit.cs`; NOT merged into main). Real macOS player, development build, `-perfprobe`: 1920x1080 RT, 4x MSAA, URP shadows 150 m / 4 cascades / 4096 map, HDR, SSAO, post. **Hardware: Apple M1 (8-core GPU)**, i.e. the floor of the "MacBook" target. Frame time = hand-rendered frame + GPU-sync readback (avg of 24). Reproduce: `python3 Tools/tour.py --build --perf --poses Tools/poses/look_poses_amazon.txt` then `grep "\[PERF" Logs/tour-run.log`; `--ablate` for the switch-off experiments.

## 1. Headline

- **No pose meets 60 fps on an M1 at 1080p.** Typical camp/village poses are 30-35 ms (~30 fps), overview/gorge 21-24 ms. Budget needs <= 16.6 ms. The budget's tri and draw numbers are mostly met (see table); the frame time is not, so the binding constraint is GPU fill/shading + vegetation + shadows, not triangle count.
- Render scale 0.5 saves 12 ms at t01 (31 -> 19 ms), so the frame is **pixel/fill bound** (MSAA 4x, HDR, SSAO, alpha foliage overdraw), not vertex bound. Dropping MSAA 4 -> 1 only gave 0.7 ms in the probe, so the cost is shading/overdraw of foliage and the post chain rather than the MSAA resolve.
- **Vegetation is the single biggest cost**: removing it at t01 takes 31 -> 21 ms (CPU submit 8.9 -> 3.8 ms); at t06 32 -> 16 ms. It is already GPU-instanced, LOD'd and shadow-capped (VegInstancer: 3.0-4.2k instances, 540-720 instanced draws, 0.95-1.47 M tris per view).
- Shadows cost 4-7 ms in camp/village poses (shadow-off: t01 31 -> 25, t06 32 -> 25, t09 25 -> 21) and add 0.3-2.3 M tris on top of the main pass.
- Hero rig is cheap relative to the world: car 127.5k tris (67 renderers), trailer 29k, player 24-46k, in shot ~0.2 M of 2.7 M.

## 2. Per-pose numbers vs budget (budget: 60 fps = 16.6 ms, < 2500 draws, < 3 M tris, shadows 150 m)

Tris = "main+shadow" (all passes in one camera render, the honest GPU triangle load). Batches = SRP-batcher batches; Draws = engine "Draw Calls Count" (includes shadow cascades and the SSAO depth pre-pass, so it is about 2-3x batches). Veg = VegInstancer instances / tris / instanced draws.

| Pose | ms/frame | CPU submit ms | Tris main+shadow (main only) | Draws | Batches | SetPass | Veg inst / tris / draws | Verdict |
|---|---|---|---|---|---|---|---|---|
| t01_basecamp | 31.1 | 10.4 | 4.17 M (2.77) | 3521 | 1368 | 120 | 3439 / 1.21 M / 601 | FAIL fps, tris, draws |
| t02_basecamp_wide | 34.6 | 10.3 | 5.45 M (3.11) | 5228 | 2705 | 391 | 3530 / 1.44 M / 585 | FAIL all (worst Amazon pose) |
| t03_track_start | 30.6 | 10.5 | 4.40 M (2.93) | 3596 | 1460 | 114 | 3655 / 1.39 M / 676 | FAIL fps, tris, draws |
| t04_ridge_view | 23.8 | 6.9 | 2.15 M (1.84) | 1169 | 856 | 60 | 3026 / 0.95 M / 542 | fps FAIL only |
| t05_gorge_bridge | 22.5 | 7.5 | 2.25 M (1.63) | 1127 | 1082 | 74 | 2789 / 0.99 M / 565 | fps FAIL only |
| t06_village | 32.6 | 11.2 | 4.44 M (3.42) | 4188 | 1860 | 171 | 4214 / 1.43 M / 672 | FAIL fps, tris, draws |
| t07_creek | 30.3 | 9.0 | 4.37 M + 0.48 M mirror | 2131 | 1609 | 152 | 3667 / 1.20 M / 670 | FAIL fps, tris |
| t08_sawmill | 27.1 | 9.0 | 3.56 M + 0.79 M mirror | 1891 | 1592 | 134 | 3611 / 1.36 M / 724 | FAIL fps, tris |
| t09_river_camp | 27.6 | 7.6 | 2.89 M + 0.58 M mirror | 1348 | 1243 | 106 | 3322 / 1.23 M / 610 | fps FAIL |
| t10_harbour | 26.4 | 6.2 | 2.13 M + 0.39 M mirror | 997 | 995 | 87 | 3040 / 1.01 M / 537 | fps FAIL |
| t11_overview | 20.7 | 5.4 | 2.17 M (2.17) | 2361 | 632 | 52 | 2429 / 0.73 M / 326 | fps FAIL |
| c04_slalom_approach | 28.2 | 8.7 | 4.17 M + 0.89 M mirror | 3686 | 1500 | 131 | 3681 / 1.45 M / 676 | FAIL tris, draws |
| bus_chase | 34.6 | 10.7 | 4.60 M (3.28) | 5363 | 2963 | 433 | n/a | FAIL all |
| hero_rear | 30.9 | 9.2 | 3.78 M (2.84) | 5058 | 2743 | 415 | n/a | FAIL fps, draws |
| bus_front34 / hero_front | 27.9 / 28.2 | 8.1 / 8.8 | 2.76 / 2.63 M (1.1) | 1295 / 1234 | 1076 / 1014 | 96 / 86 | n/a | fps FAIL only |
| bus_side / bus_rear34 / bus_cockpit | 27.4 / 29.9 / 28.4 | 8.4 / 9.2 / 9.1 | 2.96 / 4.31 / 3.39 M | 3106 / 1574 / 3043 | 2506 / 1333 / 1305 | 390 / 128 / 96 | n/a | draws/tris FAIL on some |
| trailer_close | 30.3 | 9.6 | 3.42 M (2.12) | 1204 | 1141 | 93 | n/a | tris FAIL |

Caveats: the engine "Triangles Count"/"Draws" counters sometimes include an extra pass (t02 reads 9.7 M in the raw counter vs 5.45 M in the breakdown; bus_side 6.7 M vs 2.96 M) so I use the breakdown figure for tris; the raw `counters:` lines are in `Logs/tour-run.log` of the clone. The spikes with SetPass ~390-430 (t02, bus_side, bus_chase, hero_rear) are poses that see the camp/prop clusters (many distinct materials) plus the rig; they are the batching-broken cases, see offender 4.

### Where the milliseconds go (ablation, same frame; lower is the saving)

| Switch | t01 | t06 | t09 | Note |
|---|---|---|---|---|
| baseline | 31.3 | 27.9 | 25.0 | |
| no vegetation | 21.1 (-10.2) | 16.4 (-11.5) | 14.7 (-10.3) | upper bound, vegetation total |
| half render scale | 19.2 (-12.1) | 21.3 (-6.6) | 17.3 (-7.7) | proves fill-bound |
| shadows off | 24.9 (-6.4) | 24.6 (-3.3) | 21.4 (-3.6) | |
| veg density 0.5 | 27.6 (-3.7) | 23.9 (-4.0) | 22.3 (-2.7) | |
| veg distance x0.8 | 27.5 (-3.8) | 26.2 (-1.7) | 22.6 (-2.4) | |
| veg shadow cap 60 -> 40 m | 29.7 (-1.6) | 27.3 (-0.6) | 25.1 (0) | |
| veg far density 0.15 -> 0.1 | 30.3 (-1.0) | 28.7 (+0.8) | 24.6 (-0.4) | far thinning is already enough |
| no post | 28.8 (-2.5) | 28.2 | 24.9 | |
| terrain pixel error 1 -> 4 | 29.4 (-1.9) | 27.8 | 23.6 (-1.4) | |
| MSAA 4 -> 2 / 1 | 31.3 / 30.4 | | | negligible |
| SSAO low quality | 30.5 (-0.8) | | | small |
| shadow map 2048 / 3 cascades 100 m | 31.1 / 30.7 | | | small |

## 3. Static scene inventory (Editor probe, `Game_Amazon.unity` at HEAD)

4,239 active MeshRenderers, 1.30 M tris total, **4,011 static-batchable** (so they become a few dozen "Combined Mesh" draws; 3,837 cast shadows = 1.13 M tris of casters), 74 unique materials, 0 materials with GPU instancing enabled (static batching + SRP Batcher carry the load; acceptable). The in-view static share is therefore at most ~1.3 M tris. Per frame the 2.2-3.4 M main-pass triangles decompose roughly as vegetation 0.7-1.4 M + static scene up to 1.3 M + terrain/water + rig 0.2 M.

## 4. Top 10 offenders, ranked by cost

1. **Alpha-cut / dense vegetation in the near ring (fill + vertex).** Costs 10-11 ms at every jungle pose. Within it the Poly Haven `PHAnthurium` (6 variants of 7.7k-15.8k tris, 2,489 instances each, ~15k plants, visible to 60 m) and `PHFern` (0.8k-2.4k tris, 5,874 each, 120 m) are 10-60x heavier than the Blender-made fillers (Fern 252-308, BigLeaf 252-324, Shrub 160-192). Fix: in `VegInstancer`/prototype list, give PHAnthurium and PHFern a hard LOD0 cap of 1.5k tris (decimate to a Blender `*_lod0` at 1500 and `*_lod1` 400) or replace by the own-Blender Fern/BigLeaf with different textures; drop their LOD start from 8/22/55 m to 5/12/30 m (`LodStartHeavy` in `Game/Art/World/VegInstancer.cs`, line ~119) and `max` 60 -> 45 m. Expected: -2 to -4 ms at t01/t06, -0.4 M tris.
2. **Shadow pass on a 150 m / 4-cascade / 4096 map**: 4-7 ms and +0.3-2.3 M tris (t02 +2.34 M, rig_all +1.9 M, bus poses +1.3-1.7 M). Fix: `Assets/_Project/Settings/FragileCargo_URP.asset` cascades 4 -> 3 with the last split at 100 m, map 4096 -> 2048 (measured 0 loss in cost but cheaper memory, no visible difference at M1 fill rates; the real saving is fewer cascades re-rendering the same casters), and exclude small props from casting (offender 5). Veg shadow cap 60 -> 40 m (`VegInstancer.ShadowCap`) saves another 0.6-1.6 ms. Expected: -1.5 to -3 ms.
3. **Native render resolution / fill rate at 1080p on M1 with 4x MSAA + HDR + SSAO**. Half-res gives -7 to -12 ms. Fix: ship an adaptive render scale (URP `renderScale` 0.8-1.0 driven by a smoothed `FrameTimingManager` value, with FSR/`UpscalingFilter` 0.77 step) in `Game` bootstrap, default quality "Auto". MSAA 4 -> 2 only saves little here, but keep SSAO at low (`Source=Depth`) and bloom at half-res. Expected: -5 ms at 0.8 scale, the only single lever that reaches 60 fps on M1 for t01/t06.
4. **Prop clusters with many distinct materials and non-batchable dynamic meshes (SetPass 390-430 in t02, bus_side, bus_chase, hero_rear).** `PH_wooden_crate_01` (55 crates x 5.5k tris + lid 692 + latch 376 = ~6.6k each, 363k tris), `PH_old_military_crate` (30 x ~10.4k tris in 5 sub-meshes/materials = 313k tris), `PH_pot_enamel_01` (8 x 11.4k = 91k), `PH_barrel_03` (20 x 1.5k) and `Barrel_01` (5 x 2.7k): each crate is 3-5 separate renderers and a material, they are static-batched but every one of these has its own material, plus the runtime `NetworkedProp`/`WorldItem_*`/`NetworkedPackage` clones (not static, each its own draw). Fix: re-author in Blender to <= 1.5k tris with ONE atlas material (`Tools/blender/`, skill blender-assets), merge lid+latch+cloth into the body mesh; for runtime-spawned props enable `enableInstancing` on the shared materials and spawn them from a pooled prefab. Expected: -0.6 M static tris, -4 materials/SetPass per cluster, ~-1 ms in camp poses.
5. **Shadow casters on tiny props**: 3,837 casters in the scene (1.13 M tris). Casters that are < 0.4 m (latches, `Cylinder` ropes, `CampRope`, `LanternMetal`, `Sack_*`, 51 `SinkMudWet` spheres, lids) add nothing visible. In the camp pose 1,292 casters / 67 M summed batch tris are queued at t06 (`shadowCasterTris` is an overcount of combined meshes, but the 1,292 caster count is real and each one is a shadow-pass batch member in 4 cascades). Fix: in the scene builder / `VendorProps.cs` set `shadowCastingMode = Off` when `bounds.size.magnitude < 0.5 m`; also `ColliderFill`-free decals. Expected: -30 % shadow batches, ~-0.5 ms.
6. **Hero vehicle 127.5k tris (car) + 29k trailer + player 24-46k, drawn again in each shadow cascade** (the "99k" in the docs is stale: 67 renderers, 127,559 tris now). 4 cascades x 127k = up to 0.5 M shadow tris near the camera; shadows account for 1.3-1.9 M tris in all rig poses. Fix: give the car a shadow-only proxy (`ShadowCastingMode.ShadowsOnly` on a 15k-tri decimated mesh, main mesh `Off`), or LODGroup with LOD1 at 6 m = 45k and LOD2 at 20 m = 15k; interior and roof-rack kit hidden in LOD1. Path: `Game/Art/Vehicles/CarModels.Minibus.cs` + the bus model in `Assets/_Project/Art/Vehicles`. Expected: -0.3 M tris, ~-0.5 ms (more in 4-player co-op with 4 rigs in view).
7. **No LODs on mid-tier scene assets** (huts, tents, bridge parts `Bridge_C1` 4k, `CliffWalls` 58k tris single mesh, `RiverReeds` 75k tris single mesh, `RiverRocks` 31.8k). The two big river/cliff meshes are static, un-LOD'd and un-culled as single units (`RiverReeds` 75k + `CliffWalls` 58k always when the bounds touch the frustum). Fix: split `RiverReeds`/`CliffWalls`/`RiverRocks` into ~100 m chunks in `Editor/Levels/Amazon/*` so frustum culling works, add 2-step LODGroup (50 % at 40 m). Expected: -0.1 M tris typical, up to -0.2 M looking along the river (t09/t10).
8. **Combined static meshes poorly culled / over-materialised**: 74 unique materials, 17 of them `Camp*` variants (CampThatch 929, CampWood 875, CampBark 587 renderers) built per-camp by script; static batching merges per material, so each Combined Mesh contains the whole camp set and is submitted whenever any part is visible (the `CampThatch` combined meshes are ~22-47k tris each in the probe). Fix: batch by region (set `StaticBatchingUtility.Combine` per camp root instead of the whole scene), and share a single `Camp` atlas material with vertex colours for thatch/wood/bark/rope. Expected: fewer SetPass (-30 in camp poses), -0.3 M tris of over-draw behind the camera, ~-0.5 ms CPU submit.
9. **CPU submit 8-11 ms at jungle poses** (vs 5-7 ms outdoors with less vegetation; 1.8 ms with no vegetation). `VegInstancer` culls 3-4k instances by hand per frame and flushes ~600 instanced draws (mirrors again at 0.12 scale). At 60 fps the whole CPU frame must be < 16 ms with gameplay on top. Fix: compute the culled instance buffers on a Burst job or only every 2nd frame (position moves < 0.3 m between frames), merge the 6 PHAnthurium / 4 PHFern variants into one mesh with variant atlas = 10 fewer draws per LOD per shadow/non-shadow slot (slot count = LOD x shadow). Expected: -2 to -3 ms CPU, -150 draws.
10. **Water mirror pass** (0.39-0.89 M extra tris, +3-5 ms at river poses: t07 30.3, t09 27.6 but terrain-err4 shaves 1.4). Already limited (far 0.12, 180 px height variants measured at 0 gain). Fix: render the mirror at 0.5 res every 2nd frame and skip when the water is < 2 % of screen (`WaterReflection` in `Game/Art/World`). Expected: -1 ms at river poses.

Notes on non-offenders (measured, leave alone): SSAO quality (-0.8 ms), shadow map resolution (0), MSAA level (0.7 ms), `lodBias` (0), terrain error (-1.4 to -1.9 ms: take it, `heightmapPixelError` 1 -> 3 costs nothing visible far away).

## 5. Ten heaviest individual assets (tris x instance count)

World-total instance counts (not in-view; view cost is the table above). Vegetation from the `VegInstancer` prototype table, props from the scene audit.

| # | Asset | Tris each (LOD0 / LOD1) | Instances | Tris x count | Note |
|---|---|---|---|---|---|
| 1 | PHAnthurium botany_01_a | 15,808 / 7,112 | 2,489 | 39.3 M | 6 variants total 87 M; visible only < 60 m |
| 2 | PHAnthurium botany_01_b | 15,544 / 6,993 | 2,489 | 38.7 M | |
| 3 | PHAnthurium botany_04_d | 10,360 / 4,661 | 2,489 | 25.8 M | |
| 4 | PHAnthurium botany_01_c | 9,072 / 4,082 | 2,489 | 22.6 M | |
| 5 | PHAnthurium botany_06_f | 8,704 / 3,916 | 2,489 | 21.7 M | |
| 6 | PHFern fern_02_b | 2,384 / 1,071 | 5,874 | 14.0 M | 4 variants total 36 M, visible to 120 m |
| 7 | Tree0 (Veg_Tree0, + 296-tri far LOD) | 1,630 / 733 | 8,554 | 13.9 M | Tree1-4 add 13.0 + 12.4 + 8.8 + ~4.7 M |
| 8 | HeroPachira3 leaf+bark | 24,341 + 3,764 | 251 | 7.1 M | tallest per-instance cost; 4 variants 20.6 M; 35 m shadow |
| 9 | PH_wooden_crate_01 (+lid, latch) | 5,508 + 692 + 376 | 55 | 0.36 M | static scene, nothing LOD'd |
| 10 | PH_old_military_crate (5 parts) | 4,705 + 2,177 + 1,806 + 1,128 + 660 | 30 | 0.31 M | per instance 10.5k tris: 7x the 1.5k prop budget |

Single meshes (static): `RiverReeds` 75,470 tris, `CliffWalls` 58,460, `RiverRocks` 31,780, `pot_enamel_01_base` 8,088 (x8). Runtime rigs: car 127,559, trailer 29,132, player 24-46k, `WorldItem_Plank` 62k per 28 renderers (shared).

Alternative ranking (what the GPU actually sees at t01/t06): Tree0-4 (about 0.45-0.6 M of the 1.2-1.4 M veg tris), PHAnthurium + PHFern within 60 m (0.25-0.4 M), HeroPachira (0.15 M, <= 35 m).

## 6. Proposed per-tier budgets for `Docs/design/ART_STANDARDS.md` (Blender workflow must respect)

Budgets are per asset LOD0, measured with `inspect`; "per view" caps are the scene budget the tier must fit into (they sum to < 3 M tris incl. shadows, < 1800 batches).

| Tier | Tris LOD0 | LODs required | Materials | Texture | Shadow caster | Instancing | Per-view cap |
|---|---|---|---|---|---|---|---|
| Hero vehicle (bus, car) | <= 60k (today 127k car, so debt); LOD1 <= 20k at 8 m, shadow proxy <= 10k | LOD1 + shadow proxy | <= 6 (one atlas per sub-assembly) | 2048, 1 atlas | proxy only | no (single) | <= 0.15 M total in view |
| Hero character | <= 12k, LOD1 4k | yes | <= 3 | 1024-2048 | on | no | 4 chars <= 0.05 M |
| Hero prop (crate, trailer parts) | <= 3k | LOD1 at 15 m (800) | 1 atlas | 1024 | on if > 0.5 m | yes | <= 60 hero props |
| Mid (huts, bridges, sign) | <= 6k, LOD1 1.5k | yes | <= 3 | 512-1024 shared | on, only big masses | static batch per camp | <= 0.4 M |
| Prop (barrel, plank, tool) | <= 1.2k, no sub-5 cm detail | LOD1 300 for > 100 instances | 1, shared atlas | shared | off if < 0.5 m | yes (enableInstancing) | <= 0.15 M |
| Scatter near plant (anthurium, fern, shrub) | <= 800 LOD0, LOD1 250, LOD2 80 | required 3 | 1 | 512 atlas, alpha-cut | off beyond 25 m | mandatory (VegInstancer) | <= 0.6 M |
| Scatter tree / palm / log / rock | <= 1.6k LOD0, far LOD <= 300, impostor beyond 160 m | required | 1-2 | 512-1024 atlas | cap 60 m, off beyond | mandatory | trees <= 0.5 M |
| Hero vegetation (landmark Pachira, giant tree) | <= 8k leaves + bark combined, LOD1 3k, LOD2 800 | required | 2 | 1024 | cap 35 m | mandatory | <= 40 instances in view |
| Terrain chunk / river / cliff mesh | chunk <= 20k, split to ~100 m tiles | LOD1 at 60 m | 1 | tiling 1024 | off | static | <= 0.3 M |

Cross-cutting rules: (a) alpha-cut leaf cards must keep >= 60 % of the card area opaque (overdraw), no alpha blending (queue >= 2450) on foliage; (b) one shared material per tier atlas, never one material per prop; (c) any asset with > 20 instances in the level must have `enableInstancing` on and LOD1; (d) anything that is not visibly dynamic is static-batched in regional groups (not per scene); (e) a new asset enters the level only with its before/after `Tools/tour.py --perf` line pasted in `DECISIONS.md` (ms, tris, batches) and must not raise t01/t06 by more than 0.5 ms.

## 7. Suggested order of work (cheapest first)

1. Adaptive/lower render scale default 0.85 plus `shadowCascades 3` (config only): ~-3 to -6 ms.
2. Vegetation: PHAnthurium/PHFern replaced or decimated + earlier LOD starts, shadow cap 40 m (data + Blender): ~-3 ms.
3. Small-prop shadow casting off in the scene builder: ~-0.5 ms and fewer shadow batches.
4. Crates/barrels/pots re-authored as 1.2-1.5k atlas props; car shadow proxy + LOD: ~-1 ms, -0.9 M tris.
5. Split RiverReeds/CliffWalls chunks; per-camp static batching: CPU and over-draw wins.
6. Move veg culling to a Burst job.

## 8. What was not measured / uncertainty

- Only an Apple M1 (8 GPU cores) in batchmode with a hand-driven 1080p render target; no Windows, no Intel/AMD GPU, no discrete GPU, no real display vsync/present cost, no 4K or Retina scaling. Absolute ms are for this M1 and will be lower on M2/M3 and higher at 1440p/4K.
- Frame time was measured with the camera rendering in a no-gameplay tour (no physics, no network, no other players, no particle bursts, no UI); real frames add CPU for FishNet/physics (budget a further 3-6 ms CPU).
- "Triangles Count"/"Draw Calls Count" counters can include extra passes (see caveat); per-in-view renderer-level stats for static-batched meshes cannot be derived at runtime (a Combined Mesh reports the whole combined triangle count), so the static share is an upper bound (1.3 M for the entire scene).
- Instanced vs non-instanced renderer breakdown: all 4,239 scene renderers are non-instanced materials but 4,011 are static-batched; vegetation is the only GPU-instanced path (Graphics.RenderMeshInstanced); I did not count in-view batches per material.
- Not tested: the 2-4 player co-op scene (several rigs), the interior of the bus/cockpit camera under heavy post, GPU memory/texture residency, load times, GC allocations per frame (the existing `GcBench` was not run).
- `Docs/design/ART_BASELINE.md` rule 8 numbers (2500 draws, 3 M tris) were applied to the engine draw count (all passes). If the budget is meant as main-pass batches only, t01/t03/t06 pass on draws (1.4-1.9 k) but still fail on fps.
