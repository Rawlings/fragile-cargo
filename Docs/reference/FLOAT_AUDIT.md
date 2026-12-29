# Float / collision audit (2026-12-13, branch w-floatsweep)

Gate: `python3 Tools/float_gate.py` (~45 s, one headless Unity launch on the BUILT scene; run `python3 Tools/look.py --build` first after changing placement). Exit 0 = pass.
Not in `go.py` (the scene must be built and Unity launched, so it would break the 60 s rule); run it before committing any placement/scatter/prop change.

## What it checks (FloatAudit.Gate)
- FLOATING: a prop renderer whose lowest vertices are > 0.15 m above terrain, river/creek water, a collider (deck/plank) or another renderer it touches. By-design cases live in `Tools/float_allowlist.txt` (path fragment | reason).
- Corridor: every solid-looking renderer within 6 m of the route has a collider (`ColliderAudit.MissingColliders`; foliage/FX/decal names exempt).

## Findings before the fix (clip_audit.py --floating, collider_audit.py)
- FLOATING 173 -> 0 (94 allowlisted with reasons, 36 props lowered by `PropSnap`, crate stacks re-spaced, bridge drums moved off the rail). 463 props sink > 0.2 m into slopes (by design: bases are buried).
- Real defects fixed: bridge warning drums touching the gorge railing (BridgeArt `drumX`); fern/plants growing through ramps, decks and walls (1135 plants now rejected by `AmazonVegetation.IndexStructures`); crate stacks with a 0.16 m air gap (AmazonSettlements.PackagePile); fire-pit seats, tent poles, island/wall/bank/mud rocks hanging on slopes (`PropSnap`, runs after `AmazonGroundPass`).
- False positives explained: dock bollards/cleats/planks sit on the jetty/pier deck that `RiverRideArt` builds at runtime (not in the edit scene).
- collider_audit: 1366 solid colliders within 6 m of the route, 17 flagged (4 BURIED culvert CheekRails, 8 DARK material albedo, 5 VEGCOL boulder colliders 5-6 m off the road); NOCOL (renderer without collider near route) = 0. The flagged ones are visible-and-solid, not invisible walls; DARK/VEGCOL are for the art/readability owners.
