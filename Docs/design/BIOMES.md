# Desert biomes: zones, boundaries, transitions (lane BIOMES, 2026-12-16)

Owner request: keep the geotopes APART, respect their boundaries, and make every change of landscape a transition where the next zone is hidden until you are in it (not a tunnel).
Code: `Core/Level/Desert/DesertBiomes.cs` (pure, tested in `DesertBiomesTests`), `Editor/Levels/Desert/DesertBiomeBuild.cs` (dressing), `Tools/blender/props_biomes.py` (assets `Own_Biome_*`),
`Editor/Dev/BiomeShots.cs` (`-lookdesert -lookbiomes`). Everything is keyed on ROUTE ARC (metres along the track, `DesertLayout.TrackArc`), never world coordinates, so the zones move with the road.

## The map (route arc in m, route length 13 641 m)
| # | Zone (`DesertBiomes.Zone`) | Arc range | Terrain owners (Core) | Edge to next zone and what hides it |
|---|---|---|---|---|
| 0 | Pyramid | 0 - 7 745 | `PyramidLayout` (spiral to the east foot at 7 586) | E0 = Control 1 + 26 m: **FIN CUT** (rock fin pair + low spur + road crest) |
| 1 | Salt flat | 7 745 - 8 470 | `DesertRegionA` (salt, cinder cone, knife crest, red fin corridor) | E1 = Control 4 - 10: the hairpin dune massif face (existing `DesertRoadFit`) |
| 2 | Dune sea | 8 470 - 9 420 | `DesertRoadFit` massif, `DesertRegionD` (escarpment, barchans, dry riverbed jump), slot canyon (`DesertReveals`, 9 095-9 205), arch + hoodoos (`DesertRegionA`) | E2 = Control 8 - 29: hoodoo field and the arch (existing), then the wadi valley |
| 3 | Wadi | 9 420 - 9 760 | `DesertWadi` (valley, three stream crossings) | E3 = Control 10 - 58: the berm (`DesertReveals`) hides the vista; the road tops it |
| 4 | Badlands | 9 760 - 10 560 | `DesertRegionB` (walls, buttes, rail embankment), vista canyon (`DesertReveals`) | E4 = Control 14 - 79: **ARCH GATE** (cleft in a ridge, collapsed arch) |
| 5 | Canyon | 10 560 - 11 890 | `DesertHeight.CanyonWall`, `CanyonSetPieces` (chasm, squeeze, drop, ledge), `DesertRegionC` red cut at the exit | E5 = Control 21 + 57: **DUST BANK** (road crest, then the descent vanishes into dust) |
| 6 | Sunken city | 11 890 - 12 800 | `DesertHeight.CityRim`, `DesertRegionC` crater | E6 = Control 26 - 31: **RIM CREST** (spur across the road; the pan is below) |
| 7 | Salt pan | 12 800 - 13 340 | `DesertRegionC` pan basin, `DesertExtend` salt + drifts | E7 = Control 28 + 134: the gorge mouth (existing `DesertRegionC`) |
| 8 | Oasis gorge | 13 340 - end | `DesertRegionC` gorge, river, amphitheatre | - |

## Audit: where zones overlapped or bled (before this lane, from `Tests/EditMode/Core/DesertBiomeAudit.cs`)
The audit samples each terrain component separately every 25 m of route at 10 lateral offsets (+-30..250 m) and prints which letters exceed 1.5 m.
- **Wadi bled 9 275-9 875**: its 150 m upstream span ran back into the dune sea (slot/hoodoos/jump) and its 140 m downstream tail into the badlands vista berm and the Region B walls (9 700-9 875).
- **Vista + Region B inside the wadi**: the REVEAL3 berm started at 9 708 while the stream was still in the valley; Region B walls started at 9 700.
- **Region B vs canyon**: B walls ran to 10 650 while `CanyonWall` already rose from 10 400 (250 m of mixed cliffs and badland gullies).
- **City rim into the pan**: `CityRim` (radius-based, 400 m) still added up to 18 m in the pan basin (12 850-13 300).
- **Region A / D / reveals**: the slot canyon sat on top of Region D's barchans; Region A hoodoos were not part of any zone.
- Not changed on purpose: `DesertRegionC` (one owner for canyon exit red cut, crater, pan, gorge: its own windows are already clean), `SlapstickTerrain` (gameplay footprints keep their shape).

## Boundary rules
1. A zone's terrain feature is multiplied by `DesertBiomes.Keep(zone, s)`: 1 inside the zone, eased to 0 over `GateRun` (45 m) outside it. `DesertHeight` applies it as `Mask(...)` to Wadi, DesertRegionD, DesertRegionB, `CanyonWall`, `CityRim`, DesertRegionA and DesertReveals (slot = dune sea, vista = badlands).
2. The mask never touches the road corridor (it ramps in from 14 m to 24 m off the road), so each lane's road crossings (ford dip, pond, chasm, ledge, jump) keep their exact shape.
3. Two neighbours therefore overlap only inside +-45 m of their shared edge. Every transition occluder has half length >= 50 m (tested), so that window is always hidden.
4. New zone edges are expressed as (control index, metres) in `EdgeControl/EdgeOffset`; `DesertLayout.BiomeEdge` resolves them. Never hard-code world positions for a boundary.
5. A transition may add terrain only through `DesertBiomes.Ridge` (zero inside the 8.5-9.5 m cleft, follows the road wherever it bends) and may raise the road only through `RoadBump` (a Gaussian crest, grade tested < 20 %).
6. `FC_BIOMES_OFF=1` turns masks, ridges and crests off (before/after screenshots only).

## Transitions
| Name | Edge | Hides | How |
|---|---|---|---|
| fincut | pyramid -> salt flat (7 745) | the salt flat and inselbergs | a 100 m low spur across the road, two sculpted Blender fins (`Own_RegionA_Fin_*`) flank a 17 m cleft, 4 m road crest |
| archgate | badlands -> canyon (10 560) | the canyon walls and red rock | 36 m ridge with a cleft clad in `Own_CanyonWall_*` segments, a pier with the cantilever of a collapsed arch (`Own_Biome_ArchPier`), a snapped stub and the fallen lintel on the road side |
| dustbank | canyon -> sunken city (11 890) | the crater and plaza | 4 m crest at the end of the red cut, the road descends into 64 layered dust sheets (soft alpha, 110 m deep) |
| rimcrest | sunken city -> salt pan (12 800) | the pan | 15 m spur with cliff blocks and boulders, 4 m crest, the pan opens below the rim |

Existing transitions kept as they are: the knife crest and red fin corridor (salt flat), slot canyon and arch + hoodoo field (dune sea -> wadi), the vista berm (wadi -> badlands), the canyon squeeze, the gorge mouth.

## BIOMES3 (2026-12-16)
- **Dust bank was invisible** because the old sheets were alpha-BLENDED (no depth write): the Atmosphere haze pass repainted every far pixel behind them, so the crater gate showed through, and the texture's mean alpha was 0.12 anyway. Now ~340 alpha-CUTOUT cards (`DustBank.mat`: opaque + alpha clip + DepthOnly enabled, queue 2450, billowy baked shading) stand 32..160 m past the crest, 20-50 m tall: the road is clear for 30 m, then vanishes into dust; gate hidden at -70 and -22, bank hides the crater until `4_inside`.
- Hard diagonal light band: the dust-bank ridge no longer has a left (sun side) wall (`DesertBiomes.Ridge`, left side x0.12) and the canyon's left wall eases down over the last 190 m (`LeftEase`, left wall segments skipped there).
- fincut: the pyramid avenue (gates, sphinxes, braziers) stops 75 m before the fin edge (`DesertPyramidPrecinct.AvenueEndArc`). The SaltLedgeGate slapstick site (lane SLAPFIX) still shows 51 m past the fin edge down the cleft.
- rimcrest: road crest 7.5 m / sigma 44 and a soft pan-side sink (`PanSink`, 28 m, 150-700 m past the edge, never near the road) hide the white dune. Tests: `SkylineOverTheGateIsMadeByTheSpurNotByTheNextZone`, landmark check (9 m points) from gate-60 (asserted for fincut).
- Blender saguaro arms: rounded quarter-circle elbows instead of right angles (`props_cacti.py`).

## DUNESEA: Region E "Singing Dunes" (2026-12-16)
Code: `Core/Level/Desert/DesertRegionE.cs` (pure, tested in `DesertRegionETests`), dressing `Editor/Levels/Desert/DesertRegionEBuild.cs`, assets `Tools/blender/props_dunesea.py` (`Own_DuneSea_*`), shots `Editor/Levels/Desert/DesertRegionELook.cs` (`-lookdesert -lookregione`).
Zone: the first stretch of the DuneSea zone, route arc `BiomeEdge[1]` (Control 4 - 10, 8 470) to Control 6 - 30 (8 960), i.e. the hairpin massif, before region D takes over at 9 080. It is hooked into `DesertHeight.Height` with ONE line (`DesertRegionE.Apply`, after region D) and, for the road profile, one line in `DesertLayout` (`EaseRoad`).
- **Megadunes**: crescent dunes (windward ramp 0.25 slope, knife crest, steep slip face under the 0.8 cap, horns trailing downwind, wind ripples) from a hashed grid, each admitted at build time only if its whole body lies in the zone (`InZone`/`BodyInZone`: nearest road sample inside the arc window, whole footprint inside the 400 m `near` range) and clear of the road (no rise on the road or 32 m beside it; if not, a smaller one is tried). Evaluation is POSITION-based, never keyed on the nearest sample's arc: an arc-keyed window cut ruler-straight cliffs where the hairpin legs meet (first attempt).
- **Knife crest**: the massif's spine (the line `DesertRoadFit` ridge follows) gets a +20 m crest line, gentle (70 m) windward north flank, steep (36 m) lee south flank, meandering; faded in from 22 m off the road.
- **Entry wall**: smooth sand ridge across the road at the zone edge, cleft that follows the road (zero within 9 m, full height 16 m only 65 m out), hides the sea behind its shoulders.
- **Interdune pan**: dug (never raised) flat clay pan with a dry lake (cracked clay centre, salt crust rim) 235 m right of the road at the foot of the slip face; lone grove of 15 dead trees on mounds on its lee shore; hero Blender rock island (`Own_DuneSea_RockIsland_01`) on its windward shore. Generic scatter is removed from the pan.
- **Paint** (`DesertRegionE.Paint`, 5 lines in `DesertTerrain`): windward ripple streaks, leeward shadow sand, pale knife-crest edge, clay and salt.
- **Road**: the profile already climbs (windward), crests at the hairpin apex and drops (slip face); the only change is `EaseRoad`, one cubic Hermite across the entry (Control 4 - 130 .. + 170) that removes a 34 % kink (grade now <= 0.2).
- `FC_DUNESEA_OFF=1` (or `-regioneoff`) turns the terrain features and the road easing off for before/after builds.

### DUNESEA2 (2026-12-16): the zone is widened and the dunes are scaled up
- Region E now runs from the salt-flat edge (`BiomeEdge[1]`) to `Control 6 + 50` (was `- 30`), i.e. up to Region D's window (D.ArcLo = Control 6 + 90, D fades in over 70 m): `ArcHi` 8 960 -> 9 040. Entry wall and the other transition set pieces are untouched.
- Megadunes 40..80 m (north 56..80, south 40..60; wider 70..130 m, longer windward ramps, slip faces under the 0.8 cap), satellite barchans 12..26 m, dune rows 24..50 m on a 270 m wavelength (was 175 m, 10..24 m), knife crest 26 m.
- `BodyInZone` only checks the 'near road' range where a dune actually has height (> 0.6 m); `Apply` no longer drops out beyond the 400 m 'near' range (that cut a circular cliff into the tails of the big dunes).
