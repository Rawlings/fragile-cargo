# Art standards (Blender-first; extends `Docs/design/ART_BASELINE.md`, which still sets the look)

Everything we build, change or polish as a 3D asset goes through **headless Blender** (`~/Applications/Blender.app`, scripts in `Tools/blender/`). Code-built meshes (`ProcMesh`, `CarModels`) stay as the source of the *shape*; Blender is where it is finished. Workflow and gotchas: skill `blender-assets`. Cloned-project testing: skill `project-clone-testing`.

## Process (every asset, no exceptions)
1. **Spec first** from the real game: dimensions, pivots, anchors (e.g. `CarModels.Minibus.cs`, `VehicleConfig_*.asset`), never from memory.
2. **Script, not clicks:** one deterministic `Tools/blender/<asset>.py` (seeded, named parts, no GUI state). Commit the script and the exported model, never a `.blend`.
3. **Contact sheet** every pass (`render_sheet`: front 3/4, side, rear 3/4, front, top) plus the numeric `inspect` report (tris, bounds). Open the images and write two honest lines on what is wrong.
4. **In-game proof:** `Tools/tour.py` before/after of the same pose (see `Tools/poses/look_poses_*.txt`). A Blender render is not evidence the asset looks right in the game.
5. Log one line in `Docs/DECISIONS.md`.

## Budgets (MacBook, 60 fps; scatter is instanced)
| Tier | Examples | Triangles | Materials | Detail |
|---|---|---|---|---|
| Hero | bus, trailer, crate, player | <= 60k incl. interior (bus is ~99k today: known debt, decimate the interior/rack kit first) | <= 12 | bevels, panel lines, wear, readable from 3 m |
| Mid | huts, bridges, barge, signs | <= 8k | <= 4 | bevels on big edges, one wear layer |
| Prop / scatter | planks, barrels, rocks, plants | <= 1.5k (scatter <= 500) | 1-2 | silhouette only, no sub-5 cm detail |
One draw per material per asset; merge static parts; no per-asset textures above 1024 px (hero 2048); shared atlas/tiling textures where possible.

## Uniform look (so all assets sit together)
- **Units/axes:** 1 unit = 1 m. Unity space: +Y up, nose/forward +Z, origin on the ground under the middle of the asset. Blender is Z-up/Y-forward; convert only in the export step.
- **Shape language:** chunky, slightly rounded. Bevel 10-15 mm on body panels (2 segments, angle-limited 40 degrees), 30-50 mm on props. Smooth shading by angle (30-40 degrees), never flat-shaded hero parts, never face-level faceting on curves.
- **Palette (the car's own colours are the key):** teal paint `(0.21,0.47,0.43)`, cream `(0.90,0.85,0.68)`, expedition orange `(0.86,0.40,0.11)`; everything else desaturated warm (weathered wood, rusty steel `(0.40,0.19,0.08)`, black powder-coat). Max 3-4 saturated accents per asset.
- **Wear:** light and deliberate (a mud skirt, a rust edge, a dent), never noise over every panel. "Neater" beats "dirtier".
- **UVs are sacred:** never weld by position, merge or re-unwrap a mesh that is textured in game; paint/canvas/rubber textures depend on the exported UVs.
- **Naming:** parts named for what they are (`Door_L`, `Wheel_FR`, `Arch_RR`); materials named by role (`Paint`, `Cream`, `Glass`, `Rubber`), not `Material.001`.
- **Visual only:** no colliders in the art; physics stays in `ScriptableObjects` and the physics modules.

## Done when
Contact sheet and tour shot both opened and critiqued, tris within the tier, `inspect` bounds match the spec, no UV/normal artefacts in the in-game shot, files committed (models via Git-LFS: `git lfs ls-files` shows them), `Tools/go.py` still passes.
