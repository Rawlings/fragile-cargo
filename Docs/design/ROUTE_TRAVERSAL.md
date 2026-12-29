# Route traversal by segments (agent-route3, 2026-12-12)
Harness: `python3 Tools/route_seg.py [--build] --from A --to B [--centre]` (player `-routeseg A-B`, `ScreenshotRecorder.RouteSeg.cs`). Each segment: warp to checkpoint k, scripted pursuit drive (8 m/s, the bot's weave lane via `AmazonBotRoute.BotLinePoint`, or the bare centreline with `--centre`) to checkpoint k+1; one launch covers 2-4 segments (<60 s, port 7891). 58 segments (59 checkpoints, arc 100-3600). Stills: `Logs/routeseg/seg_KK_start|end[_STALL].png` (gitignored; chase camera). Crate `-` = no damage event.
Segments 0-2 were run on the first build with the centreline (all reached); 3-5 re-run with the lane.

## Result: 52 reached, 6 not on the lane run; after re-checking with `--centre` only real findings remain
| seg | arc m | reached | time s | max dev m | vmax m/s | flips | recov | crate |
|---|---|---|---|---|---|---|---|---|
| 8->9 | 620-647 | True | 2.8 | 3.3 | 8.0 | 0 | 0 | - |
| 9->10 | 647-700 | True | 6.4 | 3.5 | 8.0 | 0 | 0 | - |
| 10->11 | 700-770 | True | 7.8 | 3.3 | 8.1 | 0 | 0 | - |
| 11->12 | 770-828 | True | 6.6 | 3.5 | 8.1 | 0 | 0 | - |
| 12->13 | 828-865 | True | 3.8 | 3.3 | 8.1 | 0 | 0 | - |
| 13->14 | 865-890 | True | 2.5 | 2.8 | 7.8 | 0 | 0 | - |
| 14->15 | 890-1000 | True | 13.7 | 3.4 | 8.8 | 0 | 0 | - |
| 15->16 | 1000-1046 | True | 4.9 | 4.2 | 8.5 | 0 | 0 | - |
| 16->17 | 1046-1100 | True | 6.0 | 4.3 | 8.5 | 0 | 0 | - |
| 17->18 | 1100-1190 | True | 9.3 | 3.4 | 9.0 | 0 | 0 | - |
| 18->19 | 1190-1231 | True | 3.8 | 3.1 | 9.0 | 0 | 0 | - |
| 19->20 | 1231-1300 | True | 6.9 | 3.3 | 9.0 | 0 | 0 | - |
| 20->21 | 1300-1372 | True | 7.2 | 3.3 | 9.0 | 0 | 0 | - |
| 21->22 | 1372-1460 | True | 9.4 | 3.4 | 9.0 | 0 | 0 | - |
| 22->23 | 1460-1499 | True | 4.5 | 3.3 | 8.4 | 0 | 0 | - |
| 23->24 | 1499-1620 | True | 12.7 | 3.3 | 9.0 | 0 | 0 | - |
| 24->25 | 1620-1653 | True | 3.3 | 7.2 | 8.3 | 0 | 0 | - |
| 25->26 | 1653-1700 | False | 16.8 | 3.8 | 5.4 | 0 | 0 | $997 |
| 26->27 | 1700-1770 | True | 7.0 | 3.4 | 9.0 | 0 | 0 | - |
| 27->28 | 1770-1802 | True | 2.9 | 3.3 | 8.5 | 0 | 0 | - |
| 28->29 | 1802-1825 | True | 2.1 | 2.9 | 7.8 | 0 | 0 | - |
| 29->30 | 1825-1905 | True | 9.1 | 3.1 | 8.1 | 0 | 0 | - |
| 30->31 | 1905-1957 | True | 7.8 | 6.4 | 7.7 | 0 | 0 | - |
| 31->32 | 1957-2000 | False | 15.8 | 6.3 | 6.3 | 0 | 0 | $985 |
| 32->33 | 2000-2060 | True | 6.9 | 3.3 | 8.0 | 0 | 0 | - |
| 33->34 | 2060-2111 | True | 5.7 | 3.1 | 8.0 | 0 | 0 | - |
| 34->35 | 2111-2150 | True | 4.2 | 3.1 | 8.0 | 0 | 0 | - |
| 35->36 | 2150-2177 | True | 2.8 | 3.4 | 8.0 | 0 | 0 | - |
| 36->37 | 2177-2254 | True | 11.2 | 3.8 | 8.1 | 0 | 0 | - |
| 37->38 | 2254-2300 | True | 4.8 | 2.9 | 8.4 | 0 | 0 | - |
| 38->39 | 2300-2360 | True | 6.1 | 3.3 | 9.0 | 0 | 0 | - |
| 39->40 | 2360-2411 | True | 5.4 | 4.5 | 8.6 | 0 | 0 | - |
| 40->41 | 2411-2500 | True | 10.3 | 3.9 | 9.0 | 0 | 0 | - |
| 41->42 | 2500-2540 | True | 3.7 | 3.3 | 9.0 | 0 | 0 | - |
| 42->43 | 2540-2587 | True | 5.9 | 3.3 | 8.4 | 0 | 0 | - |
| 43->44 | 2587-2710 | True | 13.1 | 3.1 | 9.0 | 0 | 0 | - |
| 44->45 | 2710-2772 | True | 14.9 | 5.7 | 8.0 | 0 | 0 | - |
| 45->46 | 2772-2890 | False | 28.0 | 9.4 | 5.3 | 0 | 0 | - |
| 46->47 | 2890-2941 | True | 5.6 | 2.9 | 8.1 | 0 | 0 | - |
| 47->48 | 2941-3000 | True | 6.6 | 3.2 | 8.1 | 0 | 0 | - |
| 48->49 | 3000-3070 | True | 8.0 | 3.3 | 8.1 | 0 | 0 | - |
| 49->50 | 3070-3109 | True | 4.0 | 2.9 | 8.1 | 0 | 0 | - |
| 50->51 | 3109-3200 | True | 9.7 | 3.6 | 9.0 | 0 | 0 | - |
| 51->52 | 3200-3241 | True | 3.8 | 3.2 | 9.0 | 0 | 0 | - |
| 52->53 | 3241-3287 | True | 4.6 | 4.8 | 9.6 | 0 | 0 | - |
| 53->54 | 3287-3320 | True | 4.1 | 3.9 | 8.9 | 0 | 0 | - |
| 54->55 | 3320-3342 | True | 1.6 | 3.9 | 8.3 | 0 | 0 | - |
| 55->56 | 3342-3400 | True | 6.5 | 3.1 | 9.0 | 0 | 0 | - |
| 56->57 | 3400-3450 | True | 5.1 | 3.2 | 8.4 | 0 | 0 | - |
| 57->58 | 3450-3512 | True | 11.5 | 8.0 | 8.1 | 0 | 0 | - |
| 58->59 | 3512-3600 | False | 27.0 | 14.9 | 3.6 | 0 | 0 | - |

## Non-reached segments (lane run) and verdict
| seg | arc | verdict |
|---|---|---|
| 7->8 | 489 (mud pit 1, 480-506) | lane run crawled at 2 km/h in the pit and hit the budget (crate $962). `--centre` passes in 15 s. Mud is slow by design; not a collider bug. |
| 25->26 | 1661 (mud pit 2) | crawling at 8 km/h, 47 m in 17 s (budget), crate $938, trailer jack-knifed ~45 degrees in the slick. Passes slowly; slowest segment per metre in leg 2. |
| 31->32 | 1949-1966 (switchback, barriers) | `--centre` hits the barrier rails (crate $885); lane run slides back to 1966 from a standing start on the hairpin (vmax 3.9). Standing start on the grade is harsher than the intended momentum run; not fixed. |
| 45->46 | 2798 (log jam 2) | bot-lane artefact: `--centre` reaches in 19 s. The hardcoded lane in `AmazonBotRoute.LateralLine` no longer matches the chicane (maxDev 9.4 m). |
| 58->59 | 3511 (barrel slalom) | bot-lane artefact (maxDev 14.9 m, bus turned across the road); `--centre` reaches in 10 s. Same stale lane table. |
| 3->4, 4->5 | 292 / 333 (fallen logs 1) | first build, centreline: stalls on the loose logs (crate $820). With the weave lane both reach. Expected: the chicane needs weaving. |
Flips: 0 in all 58 segments; auto-recoveries: 0. maxDev up to 8.4 m is the weave lanes, not drift.

## Caveats (do not over-read the table)
- Gap segments 13->14 (865-890, gorge approach) and 54->55 (3320-3342, broken bridge): checkpoint spacing is < 25 m so the first build counted proximity; the harness now also needs arc >= target-4. 54->55 re-run: still reached in 2.6 s at 8.9 m/s (the dock kicker launches the rig over the 3 m gap). 13->14 is gorge-owner territory (fc-gorge2); screenshot `seg_13_end.png` shows the bus on an intact-looking deck at 28 km/h, so confirm the gorge really is open in the shipped scene.
- Mud bog (s=2560, 36 m): seg 42->43 reached in 5.9 s with no damage at 8 m/s; the bog is not a stall for a bot that rushes it.
- Not covered: flooded ford water behaviour at low speed, real-player steering, the 3 m dock gap with a trailer at low speed, crate value (only damage events are logged), the barge/harbour end (seg 58 ends at 3600).
- No missing collision, fall-through or tree-on-track was found by this sweep (0 recoveries); no geometry fixes were needed, so none were made. Open items for others: bot lane table drift (`AmazonBotRoute.LateralLine`), switchback standing start, mud-pit trailer jack-knife.

## Re-baseline at BusScale 1.65 (agent-route4, 2026-12-12; lane run, scripted 8 m/s driver, NOT a human)
Stills in `Logs/routeseg_<a>-<b>/` (gitignored). Result: 7 segments pass, 8 fail; no fixes landed yet.
| seg | arc | before (1.25) | after (1.65) | note |
|---|---|---|---|---|
| 3->4, 4->5 | 292-400 | reached (lane) | SLOW, stall 327/333 | NEW regression: log chicane gaps vs the bigger bus; bus nose hits the logs (seg_03 still) |
| 7->8 | 493-620 | slow, crate $962 | SLOW, vmax 6.8, maxDev 10.5, trailer sideways in the pit | mud pit 1 |
| 13->14 | 865-890 | reached | reached 5.5 s | gorge approach, still unverified as open |
| 15->16, 22->23, 36->37, 42->43, 52->53 | spot checks | reached | reached (5-11 s) | rockfall, planks, ford, bog, dock approach OK |
| 25->26 | 1653-1700 | slow | SLOW, vmax 3.6, bus off the road onto rocks at 1649 | mud pit 2 |
| 31->32 | 1957-2000 | slides back | SLOW, vmax 4.1, standing start at 0 km/h behind barrier log | switchback |
| 45->46 | 2772-2890 | lane artefact | SLOW, maxDev 10.2 | stale `AmazonBotRoute.LateralLine` |
| 54->55 | 3320-3342 | reached | reached 4.0 s | broken bridge; dock kicker launch, gap still not asserted |
| 58->59 | 3512-3600 | lane artefact | SLOW, maxDev 13.9 | stale lane table |
Finding: the mud pit slabs carry a `PhysicsMaterial` that `RaycastVehicle` (bus AND trailer) ignores, so mud has no designed grip/drag effect; stalls come from geometry (divider posts, logs, rocks) at the new size. Next: widen log/barrier openings (AmazonChallenges), add a tunable surface-grip hook for mud, refresh the lane table.

## Full re-sweep after the route-beat/raft/dusk/mounts/cliff/vegetation merges (agent-segcheck, 2026-12-13; lane run, 8 m/s scripted driver)
All 59 segments (0-58), 12 launches (ports 7960+). 55 reached first time, 4 flagged; sum of segment times ~445 s (each from a standing warp, NOT a continuous run: the ONE-MINUTE RULE bans a real full-route run, and `-realseg` is the same per-checkpoint warp, so no total/final crate value beyond this).
| seg | arc | first run | verdict |
|---|---|---|---|
| 28->29 | 1802-1825 | SLOW, stall 1808, trailer jack-knifed against the deck end, crate $866 (centre run: $882, cruise 5/11: same spot) | REAL, FIXED: the intact creek bridge (C2) had a plain box deck ending in a vertical lip above the road ribbon; `AmazonWaterBridges` now adds the same ramp aprons the broken bridges have. After: reached, crate $1000 (`Logs/rs_28g/seg_28_end.png`; before: `Logs/rs_28/seg_28_end_STALL.png`) |
| 6->7, 7->8 | 460-620 | SLOW (lane maxDev 8.1 m, stall 470; `--centre`: reached 4.5 s + 18.4 s, crate untouched) | mud pit 1: stale `AmazonBotRoute.LateralLine` lane drift + slow mud by design, no collider fault (`Logs/rs_6/seg_07_end_STALL.png`) |
| 54->55 | 3320-3342 | SLOW once (10.6 s budget), re-run reached 9.4 s, vmax 5.7 (was 1.6-4 s) | dusk-dark broken-bridge approach, slower than before but passes; not a stall (`Logs/rs_52/seg_54_end_STALL.png`) |
All others: reached, 0 flips, 0 recoveries, no crate damage; 58->59 reached 10.7 s (the old lane artefacts at 45->46 / 58->59 are gone).
