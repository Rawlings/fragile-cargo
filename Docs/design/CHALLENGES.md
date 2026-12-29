# Route challenges (Amazon, base camp to harbour, ~3.6 km)

Design rule: every challenge is a *situation*, never a lock. No required item, no single answer. A challenge may be driven, bridged, jumped, detoured, towed, carried or ragdolled through. Cargo damage only lowers its value; there is no fail state; money buys slapstick gear.
Existing systems: `ItemCatalog` (Plank, Log, Rope, Cable, Spring, Tyre, Barrel, Tarp, Sandbag, WinchHook, Pulley, Chain, Wedge, Bridge Kit, Banana...), `BuildKind` (PlankBridge, LogBridge, Ramp, BigJump, Stairs, BarrelStack, Seesaw, GorgeBridge), `Hitch`, ragdoll riders, support riders, `Barge`, `LootPlan`, `ChallengeZones` (18 pieces + 3 bridges), `DamageFeedbackConfig`.
Cost: S = under a day, M = 2-3 days, L = a week+. "Missing" lists only what is not already in the repo.

## Active beats (as built; audited by `Tools/challenge_audit.py`)
One row per beat the player meets: danger, solutions (never one lock), crew roles (D = driver, S = supporters), funny recoverable failure. Columns Arc/Zone match `ChallengeZones`; the audit fails if a row has no zone, no builder with solid pieces, or an arc over 15 m from its zone.
| Beat | Arc | Danger | Solutions | Crew | Failure (funny, recoverable) |
|---|---|---|---|---|---|
| Timber barricade | 300 | 1.75 m log wall across the road | haul logs/planks from the stack and build a ramp; or stack logs into stairs | D lines up and revs; S haul and place | bus bonks the wall and bounces back, crate rattles; reverse and retry |
| Mud pit 1 | 480 | 24 m glue pit with a churned dark surface | rush it; planks/tyres as mats; detour lane | D keeps throttle; S lay mats ahead, get sprayed | wheels spin and flick mud on riders; slide out the far side |
| Culvert gap | 640 | washed-out ditch 1.7 m deep, raw earth lips, exposed pipe | lay 2-3 planks across; or ramp the lips and jump | S carry planks from both stacks; D waits for the green light | bus nose-dives into the ditch, climb-out slope lets it crawl out |
| Cliff edge 1 | 790 | narrow shoulder beside a drop | hug the wall; rail posts help | D drives; S spot from the side | a wheel hangs over, trailer swings; reverse off |
| Winch hill | 1020 | slick 21 deg slope, anchor trees on top | Tow Line to a tree and reel; riders pull | D feathers throttle; S carry the rope up, pull | bus slides back down the slope; try again |
| Narrow ledge | 1210 | ledge one car wide | precise driving; widen with planks | D steers; S ride the trailer to keep it centred | trailer wheel off the edge, hitch drags the car sideways |
| Rickety planks | 1480 | deck with rotten boards | drive fast; add own planks on top; carry crate | S walk first and test boards | a rider's weight snaps a board, they fall and respawn |
| Slick bend | 1640 | oil slick over the road | skate through; gravel lane; brake early | D fishtails; S lean | bus pirouettes onto the verge |
| Tow pull-out | 1700 | soft mud sink with anchor trees past it | Tow Line to a tree; winch; firm lane | S rig the line and pull | bus sinks to the axles; rope pulls it free |
| Steep switchback | 1925 | hairpin climb, trailer drags back | momentum; ballast riders; Wedge chocks | S lean on the hood, one chocks | donkey wheelie |
| Sidehill | 2080 | banked deck tilting to a log-rail drop | lean riders to the high side; flat verge | S move to the high side | bus slides into the rail, bounces |
| Whoops | 2170 | four dirt humps, a rhythm section | skim or hit for air | D rhythm; S lean back for pitch | trailer airborne, crate cartwheels |
| Mine tunnel | 2380 | dark, pillars | slow; headlights | S call the line | clip a pillar, crate pings |
| Mud bog | 2560 | 36 m slick mud, no clean lane | stacked traction mats; fast run | S build mat road ahead of the bus | bus wallows, everyone pushes |
| Zip drop | 2636 | mound and a stilt platform with a bonus crate | Zipline from bus roof to platform | S tie it and ride | rider dangles and swings; optional |
| Two-hop ford | 2730 | two flooded gaps with an island | relay planks across both | S haul planks onto the island | bus drops into the shallow water and wades out |
| Cliff edge 3 | 2910 | shelf | hug the wall | D drives; S spot | as cliff 1 |
| Flooded ford | 3090 | fast knee-deep water | drive; barrels; planks | D drives; S bail | barrels float off |

## Desert slapstick kit (multiplayer; 2026-12-15, replaces the barrel pinball, washboard logs and tyre chicane)
Owner: "stop wasting time with barrels, build more, jumping, multiplayer slapstick fun". Five reusable mechanics, each a first-class idea with a job for every role, readable by shape and colour (no flags). Code: rules `Core/Slapstick/SlapstickRules.cs` + `SlapstickConfig` (tunables in `ScriptableObjects/Level/SlapstickConfig.asset`), devices `FieldBuilding/Slapstick/*`, host/client bridge `Networking/Vehicle/SlapstickNet.cs`, placement `Editor/Levels/Desert/DesertSlapstick.cs`, meshes `Tools/blender/props_slapstick.py` (`Own_Desert_Slap_*`). Every site keeps open desert beside it as a bypass (never a lock). PhysX tests: `SlapstickDeviceTests`; pure rules: `SlapstickRulesTests`.
| Piece | Where | Danger / dare | Driver | Riders | Funny failure |
|---|---|---|---|---|---|
| Trampoline tarps | salt flat (Control 2) + one at the foot of the Crank Gap + a Bounce lap beat on the pyramid | 5 m sprung canvas on the shoulder | take a hop (the bus flies about 4 m) | stand on it and get tumbled up; bounce onto the Crank Gap ledge | the bus lands on its roof; on the pyramid a bounce off the parapet window is the crash shortcut |
| Crank Gap (winch drawbridge) | dune sea start (Control 3) | raised deck walls off a 9.5 m broken causeway | wait at the foot, then cross inside the 14 s window | one rider holds the winch key at the tower (about 7 s) and must then run for the trailer | let go and the counterweight hauls it up; stay too long and the pawl slips and the deck whips up (flings whoever is still on it); a loaded deck never snaps |
| Plank Flinger | dune sea (Control 5) | a pivoting board, a 3.8 m ruined wall and a ledge with a gold bullseye | drives or drops something heavy on the stomp end (2+ m/s into it) | stand on the cradle end and are flung 12 m over the wall | a light bump does nothing, the bus is too heavy to fly, the rider overshoots the ledge |
| Millstone Dare | dune sea (Control 7) | pressure plate on the road, a 2.6 t carved stone waits in a chute on the shoulder | outrun the stone, hop it as a ramp, or take the dare | a rider steps on the plate (40 kg) while the bus is in the crossing | the stone arrives with the bus; riders in its path are tossed; it is craned back after 25 s |
| Big Jump | railway (Control 12) | sandstone kicker, 6 m gap in the viaduct, lower far deck | commit at 9 m/s or more (the real bus reaches about 11.8 at the lip) | hold on to the trailer | too slow and the rig drops into the gap and drives out sideways |
| Salt Gusts (lane BEAT2, id 8) | salt pan (Control 27 + 40, 108 m, Flat site) | a cross-wind from the pan side on an 11 s cycle: 3 s calm, 2.5 s dust sheets slide across the crust (the warning), a 4 s gust, a lull | steer into it and drive on: a gust pushes the rig (and trailer) up to 3.4 m/s sideways toward the left, capped, never past ~6 m left of the road centre | each of riders 2-4 takes a SAIL: stand on its striped lashing plate on the right verge, the canvas goes taut (stays up 5 s after you step off) and the 20 m of road behind it gets ~8 % of the wind; one hand covers ~1/3 of the zone, three cover ~70 % | an unlashed rider on foot in a full gust is knocked flying (once per gust); the sails billow, a plate under a rig also holds its sail (cheeky, allowed); a gust on the downhill (14 %) fishtails the trailer and sloshes the crate |
Authority: the host steps every device and broadcasts a 40 byte state (progress, angle, stone pose) at up to 20 Hz; a client only sends "holding the crank" (host checks the rider stands within reach). Launches use the existing `Ragdoll.Hit`. UNVERIFIED over a real network (loopback and Steam relay not run); predicted bodies launched by the host are corrected by the usual reconcile and may visibly rubber-band.

Stale: the sections below this table (12 challenges, route table) predate the team-beat pass; Log jam, Rockfall, Barrel slalom, Washboard, Bowling alley and Log jump were removed (no static-rock dodging) and are not in the world.

## The 12 challenges (ordered by route position; rank/priority table at the end)

**1. Washboard Hill** (Washboard 1, s=120 / Washboard 2, s=2560)
- Situation: 20 m of closely spaced ridges; the crate rattles and the trailer bucks.
- Funny: the crate drums like a maraca, floating -$N numbers pop on every bump.
- Solutions: (a) crawl slowly; (b) floor it and skim the crests; (c) riders lay planks/tarp flat over the ridges; (d) drive the ditch; (e) riders carry the crate and the car goes empty.
- Systems: planks/Build, hitch, crate slosh, damage feedback. Missing: "smooth ride" patch build (flat deck over bumps), could reuse Ramp with 0 slope.
- Cost S. MP: supports ride the trailer and hold the crate down (ballast: more bodies, less bounce).

**2. Log Jam** (Fallen logs 1/2, s=300 / 2730)
- Situation: trunks across the track, some pinned, some loose and rollable.
- Funny: shoving a log with the bull bar sends it rolling down the slope after you.
- Solutions: (a) ram the loose ones; (b) Ramp over the log and hop it; (c) winch/tow a log aside; (d) detour through the bush; (e) saw/chop to planks and keep them (loot).
- Systems: Build Ramp, hitch, Log item, rigidbody props. Missing: winch/tow line to the car (see tools), pinned vs loose log variant. Cost M.
- MP: two supports push a log by hand while the driver revs; one stands on the lever end.

**3. Mud Wallow** (Mud pit 1/2, s=480 / 1640)
- Situation: a 26 m glue pit; wheels spin, the car sinks to its axles.
- Funny: wheelspin sprays brown on everyone riding; riders get flung off one by one.
- Solutions: (a) ram it at full speed; (b) planks/tyres as traction mats; (c) tow the car out with a winch to a tree; (d) everyone pushes; (e) go around via the bank (longer, steeper).
- Systems: Build, Plank/Tyre items, ragdoll, riders. Missing: a mud surface friction patch (`MudPit` builder exists, check whether it changes friction), a push-vehicle verb for riders, towing. Cost M.
- MP: three riders push from behind (push force sums); one lays mats ahead.

**4. Log Hop** (Log jump 1/2, s=640 / 2170)
- Situation: a big log across the road with a convenient bump of dirt just before it.
- Funny: the trailer clips the log mid-air and the crate does a cartwheel.
- Solutions: (a) hit the dirt kicker at speed and fly; (b) build a Ramp/BigJump; (c) Spring pad or Tyre cushion launcher; (d) tow the log away; (e) bridge over it with planks; (f) detour left.
- Systems: BuildKind.Ramp/BigJump, Spring, Tyre, hitch. Missing: bounce pad entity (Spring/Tyre build: `BuildKind` has no Bounce), jump landing score. Cost S.
- MP: a rider on the trailer leans back for pitch control (counterweight); another throws a Sandbag to tip the car mid-air.

**5. Cliff Shelf** (Cliff edge 1/2/3, s=790 / 2080 / 2910)
- Situation: the track narrows beside a drop; the outer shoulder crumbles.
- Funny: a wheel hangs over nothing; the trailer swings out like a pendulum.
- Solutions: (a) hug the wall; (b) build a bridge/ledge platform over the drop (planks, Barrel scaffold); (c) tie the car to a tree with a rope and creep; (d) lighten: riders step off and walk; (e) drive the whole thing in reverse (trailer first).
- Systems: Build planks, Rope, ragdoll, hitch, kill height + `RecoveryRules`. Missing: crumbling shoulder (breakable ledge piece), rope-to-anchor lashing, "respawn near ledge" tuning. Cost M.
- MP: spotters walk ahead and call lines; one lies on the downhill side as a sandbag.

**6. Rockfall Alley** (Rockfall 1/2, s=1020 / 2380)
- Situation: boulder field; some move when hit, some are pinned.
- Funny: a boulder tumbles back into the trailer; crate pings off it.
- Solutions: (a) slalom; (b) bash through the soft ones; (c) pull one out with a winch line; (d) ramp over a flat slab; (e) hand-roll small ones aside.
- Systems: props, Build Ramp, hitch. Missing: grabbable-heavy props (two-player carry), winch. Cost M.
- MP: two riders carry a small boulder to build a stepping chock; pairs grab a rock at once.

**7. Narrow Ledge** (s=1210, 42 m)
- Situation: a ledge about the car's width; a long fall on both sides.
- Funny: the trailer's wheel is half off; the hitch drags the car sideways.
- Solutions: (a) precise driving; (b) widen it with planks/logs on posts; (c) unhitch, drive the car, then winch/tow the trailer across; (d) walk the crate over while riders push the trailer; (e) go around over the ridge.
- Systems: hitch detach (`Hitch`), planks, ragdoll. Missing: re-hitch verb at runtime, tow line. Cost M.
- MP: split the party; 2 riders on the trailer keep it centred, 1 on the car, 1 spots from the side.

**8. Rickety Planks** (s=1480, 38 m)
- Situation: a wooden deck over a ravine; some boards are rotten and will snap.
- Funny: a rider's weight alone breaks a plank; cheers and falling.
- Solutions: (a) drive fast to spread load; (b) add own planks on top; (c) carry the crate across by hand; (d) unload, cross empty, reload; (e) build a detour log bridge.
- Systems: `Plank` + `PlankConfig` strength, `PlankAnchorPoint`, Build, inventory. Missing: weak-board variant, "carry crate" interaction (is it hand-carriable?). Cost S.
- MP: riders walk first and test boards (and fall); the driver watches their ragdolls for the safe line.

**9. Switchback Climb** (Steep switchback, s=1925, 64 m)
- Situation: a hairpin with a steep slope that the trailer drags back down.
- Funny: the trailer pulls the car into a donkey wheelie.
- Solutions: (a) go slowly with momentum; (b) riders ride the front as ballast; (c) cut straight up the face with Ramp stairs; (d) tow the trailer up with a winch to a high anchor; (e) offload props to lighten.
- Systems: hitch, Build Stairs/Ramp, support riders (`ISupportLoad`). Missing: winch to a world anchor. Cost S-M.
- MP: all three lean forward on the hood; one carries a wheel chock (Wedge) behind the wheels.

**10. Flooded Ford** (s=3090, 38 m)
- Situation: knee-deep fast water and a floating log raft sits on the near bank.
- Funny: barrels float away with your build materials; the crate sits in the current.
- Solutions: (a) drive straight through; (b) Barrel float bridge; (c) ride the raft/barge-style platform; (d) planks to stones; (e) tow the car across with a cable.
- Systems: Barge/water (`Barge` physics), Barrel item, Build. Missing: current force, raft prop, buoyancy for loose props. Cost L.
- MP: one rider poles the raft; others paddle with planks; one bails.

**11. Barrel Slalom** (s=3470, 84 m)
- Situation: barrels of unknown contents (explosive, bouncy, or empty) are scattered along the road.
- Funny: gas cans go boom (maybe), banana peels, a barrel rolls away with the dog.
- Solutions: (a) weave; (b) smash through for fun; (c) kick them aside as riders; (d) stack them as a ramp (`BarrelStack`); (e) roll one ahead as a bumper.
- Systems: Barrel/GasCan/Banana items, `BarrelStack`, ragdoll. Missing: explosive/bouncy barrel variants, kick verb. Cost S.
- MP: riders throw bananas ahead or kick barrels aside; one rolls a barrel as a battering ram.

**12. Broken Bridge Dock** (3rd bridge near the river camp, then harbour)
- Situation: a gap with no deck, a barge hull tied nearby, and a long jump if you dare.
- Funny: the car hangs halfway over the hole on its bumper.
- Solutions: (a) plank bridge (existing); (b) rope/cable zip line for supplies, crate by hand; (c) Ramp + BigJump across; (d) barge or raft as a pontoon; (e) drive around via the long route.
- Systems: `PlankBridge`/`GorgeBridge`, `Barge`, `DeliveryZone`, `Plank`. Missing: zip line, cargo-handoff verb (throw crate to catchers). Cost M.
- MP: two supports throw the crate across to a third; the driver jumps the car.

## Route table (as built, arc length in metres from Base Camp; walk poses: `Tools/poses/look_poses_world.txt`)
Difficulty 1-5. Every row is open-ended; "expected" is the intended default, never the only answer. Landmarks are visible above the canopy from the road.
| Leg | Arc | Segment | Challenge | Diff | Expected solution (alternatives) |
|---|---|---|---|---|---|
| Base Camp -> Village (1368 m) | 0 | Base Camp | spawn, loading, first package | 1 | landmark: ridge lookout (red beacon) + hop gantry (tarps) |
| | 100-205 | Gantry, early hop | Log hop (kicker + loose log) | 1 | hit the kicker at speed (ramp, push log) |
| | 120 | Washboard 1 | rattle the crate | 1 | slow (skim, planks flat) |
| | 300 | Fallen logs 1 | alternating chicane | 2 | weave (ram, ramp) |
| | 480 | Mud pit 1 | slick pit + detour lane (+side) | 2 | detour lane (planks, rush); bonus crate + toolkit on the lane |
| | 640 | Log jump 1 | kicker + loose log | 2 | jump (bridge, push) |
| | 790-866 | Cliff edge 1 | narrow shoulder, rail posts | 3 | hug the wall |
| | 887 | GORGE (broken, 7 m) | main set piece: build to cross | 4 | planks/long planks/logs laid by hand, or ramp + speed |
| | 1020 | BOWLING ALLEY (new, replaces Rockfall 1) | loose-barrel 4-3-2-1 pin triangle behind a foul line, low kerb logs, open verges | 2 | plough a strike (clip the edge, hop a kerb and go round, stack barrels as a ramp) |
| | 1210 | Narrow ledge | precision | 3 | precise driving, plank widen |
| | 1368 | VILLAGE (checkpoint) | stilt huts, boats, fish racks | - | landmark: orange-roofed bell tower (~23 m) |
| Village -> Sawmill (882 m) | 1480 | Rickety planks | weak boards | 3 | fast over, or own planks on top |
| | 1640 | SLICK BEND (new, replaces Mud pit 2) | oil slick over most of the road (`SurfaceGrip_Slick`: grip x0.3, no extra drag), dry gravel lane on the right, loose-barrel bumper at the far end | 2 | skate through and fishtail (gravel lane, brake early; chains from fc-mounts bite) |
| | 1821 | Creek (intact bridge) | breather, load test | 1 | drive over |
| | 1700 | TOW PULL-OUT (new beat, tool: Tow Line / winch) | 11 m soft mud sink (grip x0.4, +0.3 roll) with a firm lane at its edge, two red-banded anchor trees 5 m past it, rope laid at the mouth, hint "Stuck? Tow Line to a tree (or winch)" only when near | 2 | build a Tow Line from the bus nose to a tree (or winch, or take the firm lane / a run-up) |
| | 1925 | Steep switchback | drag-back climb | 3 | momentum, ballast riders |
| | 2080 | SIDEHILL (new, replaces Cliff edge 2) | 62 m banked deck (11 deg camber) tilting toward a log-rail drop | 3 | lean riders to the high side (ballast), keep the wheels high, or take the flat verge |
| | 2170 | WHOOPS (new, replaces Log jump 2) | four 0.9 m dirt humps, 11 m apart: a rhythm section | 2 | skim slowly, or hit them at speed for air (verges are open) |
| | 2250 | SAWMILL (checkpoint) | log piles, saw shed, plank stacks | - | landmark: blue-pennant A-frame log derrick (~27 m) |
| Sawmill -> River Camp (987 m) | 2380 | Rockfall 2 | wider field | 3 | slalom, bash |
| | 2560 | MUD BOG (new, replaces Washboard 2) | 36 m full-width slick mud, no clean lane | 4 | lay planks/tyres as traction mats (stocked at both verges), or hit it fast |
| | 2636 | ZIP DROP (new optional beat, tool: Zipline) | log-and-earth mound beside the road (3.2 m) and a stilt platform 19 m on holding a bonus crate (4); hint prompts a Zipline from the bus roof to the platform post; rope laid nearby | 2 | drive up the mound, tie the zipline (high end bus roof, low end platform post), ride across; skipping costs nothing |
| | 2730 | Fallen logs 2 (Log jam) | loose logs piled across | 4 | shove, ramp, bridge over |
| | 2910 | Cliff edge 3 | shelf | 3 | hug |
| | 3090 | Flooded ford | water crossing | 4 | drive, barrels, planks |
| | 3237 | RIVER CAMP (checkpoint) | tents, boats | - | landmark: pink-lantern mast (~30 m) |
| River Camp -> Harbour (430 m) | 3286 | Dock kicker (new) | log-and-earth ramp aimed at the gap | 4 | jump the 3 m gap at speed |
| | 3338 | Broken bridge | 3 m gap, anchored planks | 4 | planks (jump via kicker, barge) |
| | 3470 | Barrel slalom | finale | 3 | weave, smash |
| | 3665 | Harbour | delivery | 1 | park in the zone |
Variety pass (agent-variety): every beat now asks a different verb: rattle (washboard), weave (chicane), slick mud (pit 1), hop (kicker), hug (cliff 1), BUILD (gorge), plough (bowling), precision (ledge); leg 2 break planks, SLIDE, climb, LEAN (sidehill), AIR (whoops); leg 3 DARK (mine), traction (bog), shove (log jam), hug (cliff 3), wade (ford). Rockfalls (no static-rock dodging) and the second mud pit/cliff/log hop are gone. Not human-verified: how the slick, camber and whoops feel at a real driver's speed, tunnel darkness.
| | 3665 | RIVER RIDE (new, replaces the 40 m barge crossing) | drive onto the raft; ~75 s float east down the meandering river: snags, rocks, low branch, rapid (current x1.9 + chop that sloshes the crate), whirlpool that spins the raft, slack pool | 2-3 | stay aboard, ride it out; the raft drifts, driving on the deck and bumping banks/rocks steers it; ramp-off landing dock = delivery |
| | ~3740 | Landing dock (delivery) | pier + flat pad on the south bank at x=150 | 1 | drive off, park in the zone |
Pacing: leg 1 teaches (washboard, hop, chicane, mud, kicker) then peaks at the gorge; leg 2 is a breather that re-asks with different shapes (weak planks, switchback); leg 3 escalates (bog, log jam, ford); leg 4 is short and sharp (jump-or-plank, slalom). Checkpoints (`CheckpointRules`) sit before every zone gate, at every zone middle and at each camp, so a retry never replays more than one piece.
Notes: the gorge bridge now starts broken, so "intact gorge bridge not respawning on restart" no longer applies (restart/recovery rebuilds it via `BuildAgent.ServerResetGorge`, fe10f16); the spline has no overlapping ridge legs (no two legs closer than 107 m horizontally outside the river camp bend), so the wrong-arc risk is limited to that bend, covered by the elevation-aware `NearestTrack`. Not human-verified: kicker jump feel, bog traction, landmark visibility in a real drive.

## Ranking by fun per cost (top 4 to build first marked)
| # | Challenge | Fun | Cost | Priority |
|---|---|---|---|---|
| 4 | Log Hop | high | S | **BUILD 1** |
| 8 | Rickety Planks | high | S | **BUILD 2** |
| 11 | Barrel Slalom | high | S | **BUILD 3** |
| 3 | Mud Wallow | high | M | **BUILD 4** |
| 9 | Switchback | med-high | S-M | next |
| 1 | Washboard | med | S | next |
| 5 | Cliff Shelf | high | M | next |
| 2 | Log Jam | high | M | next |
| 7 | Narrow Ledge | med | M | later |
| 6 | Rockfall | med | M | later |
| 12 | Broken Bridge | high | M | later |
| 10 | Flooded Ford | high | L | last |
Rationale: 4, 8 and 11 reuse existing items/builds and only need a variant prop; 3 needs a friction patch plus a rider push, which also unlocks 2 and 6.

## Generic physics-toy tools (buyable, never required)
| Tool | What it does | Needs | Cost |
|---|---|---|---|
| Tow rope / chain | Rope joint between two bodies (car-trailer, car-log, rider-car) | joint pair + hit verb | S |
| Winch | Reels a Cable to a world anchor (Winch Hook, Pulley, Battery) | anchor placement, motor joint | M |
| Spring plank | Plank with Spring: bounces anything on it | new `BuildKind.Bounce` | S |
| Ramp kit (exists: Ramp, BigJump) | Pre-packed ramp, one use | recipe in BuildConfig | S |
| Balloon / sail (Tarp) | Reduces mass or adds drag to the trailer/crate | buoyant force component | M |
| Wheel chocks (Wedge) | Stops roll-back on hills | static friction block | S |
| Banana peel / oil | Slippery patch (throwable) | friction patch + throw | S |
| Cannon / rocket seat | Launches a rider (ragdoll) | impulse + cooldown | M |
| Zip line (Cable) | Rider or small crate slides between anchors | two-anchor build | M |
| Pontoon (Barrel) | Floats a platform | buoyancy | L |

## Missing across several challenges (build once)
1. Towing and winch verb. 2. Friction/surface patches (mud, banana, oil). 3. Hand-carry/throw crate. 4. Weak/breakable world pieces. 5. Bounce pad.

## Team beats (owner playtest 2026-12-13: road clutter is boring, make it a team job that needs building)
Removed: Washboard 1, Fallen logs 1/2, Log jump 1, Bowling alley, Barrel slalom, the opening log hint and the early loose-log hop; scattered caches, loose planks and gap-fill piles. Materials now live in camp stockpiles plus one big stack (3 piles of 14-36) before each team beat (`AmazonLoot.TeamStacks`).
New beats (`AmazonChallenges.Team.cs`, all static colliders, each has a climb-out/no lock): **Timber barricade** (s=300, 1.75 m log wall: haul logs, build a ramp), **Culvert gap** (s=640, 1.7 m ditch: bridge with planks, second stack on the far side), **Winch hill** (s=1020, slick 21 deg slope, two anchor trees on top: Tow Line, riders pull), **Two-hop ford** (s=2730, two flooded gaps and an island: relay planks). Plus the existing Tow pull-out, Zip drop and Mud bog (stacked traction mats).
Heavy carry (`Core/Build/HeavyCarry`, host check in `BuildAgent.ServerPlaceFreeCore`): a Long Plank or Log of 6 m or more only goes down when a second player is within 7 m ("Too heavy: a mate has to take the other end"); solo games are exempt. Not human-verified; no avatar-carry screenshot yet (hand-carry of planks is not built, this is a placement gate). Poses: `Tools/poses/look_poses_team.txt`.

## Salt Gusts: art brief for the Blender lane (D-beat2)
The device is code-built primitives today (masts, boom, canvas slab, plate slab, dust sheets). Models wanted (Mid tier, `Tools/blender/props_gusts.py`, `Own_Gust_*`, RedRock/Dark/Pale + Canvas slots, same conventions as `props_avenue.py`; site-local +Z along the route, +X toward the wind):
1. `Own_Gust_Sail_01`: a two-mast sail (masts 4.8 m, boom 9.4 m, canvas 9 x 4.4 m with 3 seams, rope lacing, hem stripe). PIVOT at the base of the canvas centre; the device scales Y (0.14 lowered .. 1 taut) and leans Z up to 16 deg, so model the canvas as its own child object "Canvas" and the masts + boom as "Masts" (the builder will parent them separately).
2. `Own_Gust_Plate_01`: 3 x 3 m flagstone lashing plate, bevelled, with a bright striped band across it and a bronze ring bolt 1.2 m to the windward side (must read as "stand here, hold the rope"); top at y = 0.16 (collider stays the 3 x 0.18 x 3 box).
3. `Own_Gust_DustSheet_01` (optional): a 4 m thin wisp strip (alpha-cut) for the warning streaks; better still a particle prefab for the dust curtain marching in from the pan (a VFX lane, not Blender).
4. `Own_Gust_Cairn_01`: 3 low wind-scoured cairns for the lee limit of the pan verge (decor, no collider).
In-engine verification (needs a clone with Unity, not done here): see D-beat2 UNVERIFIED list.
## Crumbling causeway (lane BEAT3, D-beat3) - ENGINE-pass criteria
Site `SiteId.Causeway` (arc = TempleLedgeArc + 420, the crater-rim climb). Slabs at s 8 / 36 / 64 (22 m each), sag sides left / right / left, ballast plates on the high side 3.4 m off the road line, gauges 3.2 m outside them.
Roles: driver crosses; riders 2-4 each stand on one ballast plate (gauge shows the drop; plate sinks 0.12 m when held; slab rights itself in ~1.4 s, sags again ~4.5 s after the weight leaves). Solo: a rig is slid <= 4.2 m (+slide) toward the low edge, 0 s lost, no one is needed.
ENGINE pass (no Unity ran in this lane), in order:
1. Build the desert scene; log `[DesertSlapstick] placed N devices` (N = previous + 1). Open `Logs/look` shots `causeway_driver`, `causeway_side`, `causeway_plate`: slabs lie on the road, tilted at rest, gauge bob hangs toward the low side, nothing floats or sinks more than ~0.4 m, models imported (no primitive fallback boxes), slab yaw follows the road.
2. `net_smoke.py --slapsite Causeway` style run (`-autodrive -slapsite Causeway -slapspeed 8`): the SLAPSITE line shows `cwPushes` > 0, `sag=1.00:1.00:1.00`, crateD < 0.5 m of the deck and crateInt loss < 5 %, and the rig exits the zone (no soft-lock) at 4, 8 and 12 m/s.
3. Two players: second player on plate 0 as the rig passes: sag 0 -> ~0.17, `cwPushes` stays flat on slab 0. Release: sag climbs back in ~4.5 s.
4. Rider walks across a sagged slab: slips once per 5 s (LaunchRider), never on a plate.
5. Client sees slabs roll (Follow eases 0.6/s) and prediction error stays at Typical-profile levels.
6. Scatter: no props inside `CausewayBlocks` (road +-~25 m, s -10..104); float_gate clean; slab vs road z-fight at the kerbs (skin sits 0.04 m up).
7. Tune `CwAccel` / `CwMaxTiltDeg` in SlapstickConfig if the push feels mushy or the roll clips wheels.
