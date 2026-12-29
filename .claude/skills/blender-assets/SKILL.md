---
name: blender-assets
description: How to create, modify or polish any 3D asset for Fragile Cargo with headless Blender: install without Homebrew, export the real runtime mesh from Unity, enhance in Blender, import back, and the gotchas that cost us hours (OBJ groups, isReadable, UVs, mirroring, name matching). Use for any vehicle/prop/trailer/crate model work.
---

# Blender-first asset pipeline (learned 2026-12-13 on the minibus)

Rules live in `Docs/design/ART_STANDARDS.md` (budgets, palette, naming, done-when) and `AGENTS.md`. This is the how-to.

## Setup (done once per machine; no Homebrew needed)
- Blender: `~/Applications/Blender.app/Contents/MacOS/Blender` (5.3.1 arm64). Download the `.dmg` from download.blender.org/release/Blender<ver>/, verify `shasum -a 256` against the `.sha256` file there, `hdiutil attach`, copy `Blender.app` to `~/Applications`, `hdiutil detach`. No sudo.
- git-lfs: official GitHub release `git-lfs-darwin-arm64-v<ver>.zip`, check the hash in the release notes, put the binary in `~/.local/bin` (on PATH), `git lfs install` (this writes the global filter, so any shell WITHOUT `~/.local/bin` on PATH fails `git status`/commit with "git-lfs: command not found": run `export PATH=$HOME/.local/bin:$PATH` first, or add it to `~/.zprofile`; agents' shells need it too). `*.obj`/`*.fbx` are LFS-tracked (`.gitattributes`).
- Downloads are untrusted: use a scratch dir, verify hashes, never run from inside it.
- Headless check: `Blender -b --python-expr "import bpy;print(bpy.app.version_string)"` (~3 s warm; the first run is ~35 s).

## The loop (about 10 s per iteration)
1. **Export the real shape from Unity** (not a from-scratch blockout: our from-scratch `make_bus.py` looked worse than the existing procedural car). `Tools/blender/export_bus.sh` runs `BusMeshExport` headless and writes `Logs/blender/bus_src.obj/.mtl` in art-root space (one OBJ object per runtime mesh, UVs and normals included, X mirrored + winding flipped for Blender).
2. **Enhance** with `Tools/blender/enhance_bus.py` (`--enhance --render sheet.png`, `--obj path`, `--export path.fbx`): imports with `forward_axis='Z', up_axis='Y'`, smooths by angle, bevels bodywork, recolours, drops parts. Edit this script for the next asset; it is the template.
3. **Look:** `render_sheet` (Workbench, ~3 s) writes a 5-view contact sheet; open it. `inspect()` prints tris/bounds/object names. Material identity: parse the `# name` comment in the `.mtl` or match by diffuse colour (instance ids change between exports).
4. **Export back:** `bpy.ops.wm.obj_export(... forward_axis='Z', up_axis='Y', export_object_groups=True, export_uv=True, export_normals=True, apply_modifiers=True, export_triangulated_mesh=True)` to `Assets/_Project/Resources/<Name>.obj`.
5. **Runtime swap:** `BusEnhancedMeshes.Apply` (called in `CarBodyArt.Build` after `bank.Flush()`) replaces matching meshes by name, skipping any whose bounds no longer match (so code edits never break it). Copy that pattern for new assets.
6. **Prove it in game:** `python3 Tools/tour.py --build --poses Tools/poses/look_poses_bus.txt --out Logs/bus`, open the shots (see skill `project-clone-testing`).

## Gotchas (each one cost a rebuild)
- **Unity's OBJ importer splits on `g` groups, not `o` objects.** Without `export_object_groups=True` you get ONE mesh named `default`. With it, child names look like `CarArt_7_CarArt_7`: normalise (`KeyOf`).
- **Model meshes import non-readable (`isReadable: 0` in the `.obj.meta`); `Object.Instantiate` of one renders NOTHING** (the whole bus vanished). Set `isReadable: 1` in the meta and commit it.
- **UVs:** the first export had none; welding vertices by distance collapses UV seams. Export `vt`, never `remove_doubles`.
- **Handedness:** the exporter writes `-x` and reverses winding; Blender re-export with the same axes round-trips; Unity's importer undoes it. Symmetric parts hide mistakes: check an asymmetric one (rack luggage, spare wheel).
- **Destroy:** `CarBodyArt.OnDestroy` frees any mesh named `CarArt*`; never assign an asset mesh directly: instantiate a copy and give it the original name.
- **Unmatched/dropped meshes are never hidden at runtime** (hiding on a name mismatch made the whole body vanish). To really remove a part, remove it in C# source and re-export.
- The 677-line procedural `CarModels.Minibus.cs` mixes exterior, interior and kit in the same per-material meshes: you cannot swap "the exterior" alone; swap per mesh and guard with bounds.
- Headless Unity may exit 132 (illegal instruction) at shutdown after finishing; check the output file, not the exit code.
- Removing a part for real (e.g. the sliding door) is a C# edit in `CarModels.Minibus.cs`, then re-export; Blender cannot know which triangles were "the door".
