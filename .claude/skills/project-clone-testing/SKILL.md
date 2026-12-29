---
name: project-clone-testing
description: How to run Unity headless work (mesh export, tours, builds) without fighting other agents for the project lock: APFS copy-on-write project clones, resetting dirty trees, build-cache traps. Use when "another Unity instance is running with this project open" or when you need an isolated project to test in.
---

# Clone, test, copy back (learned 2026-12-13)

Many agents run Unity at once (see `ps aux | grep Unity.app` for their `-projectPath fc-*` clones). One project = one Unity process, and the main tree is usually busy or dirty.

## Make an isolated project
```bash
**Clones are the exception, not the default (cap: 10 active).** If you only need edits + `Tools/fast.py`, use `python3 Tools/agent_ws.py worktree <name>` instead (MBs, no Unity). For Unity work: `python3 Tools/agent_ws.py clone <name>` (refuses when 10 are active; `agent_ws.py status` lists them; prefer reusing one). Equivalent raw command:
cd ~/source && cp -cR fragile-cargo fc-<name>   # APFS clone of 5 GB incl. Library: ~25 s, no real copy
cd fc-<name> && rm -rf Temp && mkdir -p Logs
```
- The clone inherits whatever half-edited state the main tree was in (another agent's merge markers, signature changes). If it will not compile: `git checkout HEAD -- Assets/_Project/Scripts` then `git clean -fdq Assets/_Project/Scripts -e <your new files>`, in the CLONE only.
- Never kill other agents' Unity processes. If you must use the main project, retry in a loop, or clone (preferred; the owner said "just copy what we have").
- Put your edits in both trees (python replace; macOS `sed -i` needs `''` and chokes on complex patterns), test in the clone, copy results + `.meta` files back to main.

## Running things in the clone
- Mesh export: `Tools/blender/export_bus.sh` (headless `-executeMethod`, project must be unopened).
- Tour/screenshots: `python3 Tools/tour.py --build --poses Tools/poses/look_poses_bus.txt --out Logs/bus` (~60 s with a scene+player build, ~15 s player only, ~5 s when nothing changed).
- **The build cache (`Tools/buildcache.py`) ignores `.meta` and resource-data changes** ("build skipped (sources unchanged)"). After changing importer settings or a model, touch a `.cs` file in the clone to force a rebuild, or you will test a stale player and chase a ghost.
- Player log lines (your `Debug.Log`) end up in the clone's `Logs/*.log`: `grep -rh "YourTag:" Logs/*.log`. Use a one-line counter log (e.g. "swapped 39 of 47") to prove a runtime swap happened before squinting at screenshots.
- Screenshots land in `<clone>/Logs/<out>/`; open them with the Read tool, compare to the same pose from before.

## Then merge
Commit only your own paths in main (`git add <paths>`; never `git add -A` while others have uncommitted work), include every `.meta`, run `python3 Tools/fast.py`, commit with the Co-Authored-By trailer. Clones can be deleted when done (`Tools/clean_clones.py`).
