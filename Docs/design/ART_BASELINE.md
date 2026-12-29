# Art baseline (one look for everything)

Target: **stylised-realistic Amazon expedition game**, a "premium indie" look: chunky stylised shapes (our own Blender look, Docs/design/ART_STANDARDS.md) with REAL textures, warm hazy light, rich but not neon colour. Think a cheerful, dirty, adventurous co-op road-trip, not a toy and not photoreal. Everything (car, trailer, character, props, vegetation, terrain, UI) must look like it belongs to this one game. When in doubt: **textured, desaturated-warm, slightly weathered, with soft contact shadows**.

## Rules every asset follows
1. **No flat untextured primitives.** Every visible surface has a texture (CC0 Poly Haven / our own baked or procedural textures) or a vertex-colour gradient with detail. Cubes with a colour are only for debug.
2. **Palette:** jungle greens are *dark and olive* (HSV saturation 0.35-0.55, value 0.35-0.6), never lime. Mud/track: warm red-brown. Wood: weathered brown/grey. Accent colours (flags, banners, the car) are the only saturated things and each map has 3-4 accents max: expedition orange, teal, sun yellow, signal red.
3. **Lighting:** low warm sun (about 35-45 degrees elevation), soft shadows (distance 150 m, bias tuned so no acne), hazy exponential-squared fog tinted warm green-gold, bluer sky, a clean horizon. Mild bloom, slight vignette, warm grade. No grey murk.
4. **Scale/proportions:** a car ~4.6 m long, 1.8 m wide; character 1.8 m; trees 8-35 m, giant landmark trees 45 m; huts 4-6 m. Proportions slightly chunky (chunky), never tiny details smaller than ~5 cm.
5. **Shape language:** chunky low-poly silhouettes (500-5000 tris per hero asset, far less for scatter) but with bevels/rounding on hero props (vehicles, signs). Foliage uses alpha-cut leaf cards or our own Blender tree meshes with leaf textures, not solid lime blobs.
6. **Detail density:** hero (vehicle, character, camp props) > mid (huts, bridges, signs) > scatter (trees, plants, rocks). Spend triangles and texture where the camera is close; scatter is instanced and cheap.
7. **Surface variety:** break tiling (macro colour variation, decals, 2+ texture layers), wear (mud on the car, rust, moss on wood).
8. **Performance budget (MacBook, 60 fps):** < 2500 draw calls, < 3 M triangles in view, GPU-instanced scatter, shadows 150 m, no per-frame allocations. Check with the look tool + frame time.
9. **Everything has physical presence:** solid things collide (see docs/CONTROLS and LEVEL_AMAZON: trees, rocks, buildings, rails, bridges), cheap simplified colliders.
10. **Readability beats beauty:** the track, hazards, checkpoints and the objective must read instantly from the driver's camera (value contrast, bright poles/banners at checkpoints, warning signs before hazards).

## Hero vehicle
The player car is an **old expedition station wagon** (long roof with roof rack, rounded boxy body, round headlights, chrome bumpers, side windows, spare wheel on the back or roof, mud splatter, expedition orange or faded teal with a cream roof). The trailer is a **sturdy flatbed expedition trailer** (wood deck with rails, steel frame, mudguards, tail lights, tie-down hooks, tarp roll) that matches the car's colours. Both use real textures, normal-ish detail, and visible suspension/wheels with proper tyres.

## Character
A human expedition worker: stylised body (Quaternius base character), hat/helmet or bandana, backpack, clear silhouette in orange/khaki; visible on foot, sitting in the driver's seat when driving (visible through the windows from third person), riders on the trailer.

## How to check
`python3 Tools/look.py` poses + real in-game screenshots; compare against this list; if it looks "toy", fix texture/palette/lighting before adding more stuff.
