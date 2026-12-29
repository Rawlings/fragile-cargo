---
name: lead-loop
description: How the lead works on Fragile Cargo: the recurring improve-and-look loop, parallel clone agents, merge protocol, screenshot critique and director audits. Use when running /loop, starting a work wave, merging agent branches, or the owner says "keep improving".
---

# Lead loop (how we actually work)

Distilled from the 2026-12-12 sessions. Rules in `AGENTS.md`/`CLAUDE.md` still win (60 s verification, no soaks, text paths only, never commit binary art, generated prefabs or `Game_Amazon.unity`, commits end with the Co-Authored-By trailer).

## 1. Open-source first (owner, repeated)
Before building any system (vehicle, collisions, UI, seating, perf tooling), search for a popular permissive solution (MIT/Apache/BSD/CC0) and port it. Read `Docs/VEHICLE_OSS*.md`, `Docs/reference/OPEN_SOURCE_CANDIDATES.md`, first. Record provenance in `Docs/reference/THIRDPARTY.md` + `Docs/DECISIONS.md`. Hand-rolling is the last resort.

## 2. One tick of the loop (`/loop 5m ...`)
1. Check agent clones for commits (`git -C <clone> log --oneline <base>..HEAD`); never poll more than once per tick, never read agent output files.
2. Run `python3 Tools/go.py` (stage text paths only) and **open the PNGs** in `Logs/tour/` that the change touches. Write 2-3 honest lines: what looks wrong (flat, dark, floating, clipping, tiny, unreadable).
3. Fix the single worst thing (one polish pass), re-shoot, then `SendUserFile` the before/after shots with the critique. Mark anything feel/audio/fun as **not human-verified**.
4. Run the `director` subagent (product audit) before each commit and before ending the turn; act on its one next move or write why not in `Docs/DECISIONS.md`.
5. Commit text paths only. Report in <= 5 lines. Stop the loop (`CronDelete`) when the owner says wrap up.

## 2b. Picking work and ending a wave
- Timebox: after ~3 failed attempts or ~20 min on one problem, use a workaround or cut the feature and write one line in `Docs/DECISIONS.md`.
- Rank by the critical path (drive -> pick up -> cross -> deliver -> results) before polish: perf, settings and scenery tweaks never outrank a broken step of the loop.
- End every wave by handing the owner a playable build (`python3 Tools/go.py`, then launch `Builds/GameAmazon/FragileCargoNet.app -host`) unless they are mid-playtest, with one screenshot per loop stage (start, enter bus, cockpit, crossing, damage, goal, results).
- Working tree hygiene: generated scene/prefab/material changes and untracked binary art folders stay uncommitted on purpose (generated: regenerate with the scene builder; git-lfs is installed at ~/.local/bin, so models via LFS are fine); list them in the report instead of staging them, and never leave text sources uncommitted at the end of a wave.

## 3. Parallel agents in APFS clones
- One agent per independent workstream, each in its own workspace. Default to a git worktree: `python3 Tools/agent_ws.py worktree <name>` (source only; runs `Tools/fast.py`). Use a clone only if the agent must run Unity: `python3 Tools/agent_ws.py clone <name>` (CoW, ~5 GB; **max 10 active clones**, the script refuses beyond that; reuse an existing idle one when you can). Never open Unity on the main repo while the owner's Editor or a playtest build is running (`go.py` rebuilds `Builds/`; do not run it while the owner plays).
- Brief = goal, owner's verbatim complaint, files owned vs files other agents own, the proof required, branch name, report format (<= 6 lines). Brief sibling agents about each other so they stay in disjoint files.
- Keep agent ids straight when sending messages (a mislabelled message once sent speed instructions to the scale agent).
- Agents must show before/after PNGs; "it compiled / go.py passed" is never proof of a visual.

## 4. Merge protocol (lead is the single integrator)
- Merge order: art/scale -> physics model -> collisions -> perf/UI. `git fetch <clone> <branch>` then `git cherry-pick` (or `git merge` for a branch that already merged main).
- On conflict: resolve only if both sides are small; otherwise send the branch back to its agent to rebase onto current main (it knows both sides). Re-run `fast.py` + Critical + `go.py` after every merge, look at one tour shot.
- After merging, tell dependent agents (e.g. scale changes invalidate collider/hitch constants).

## 5. Proof the owner expects
- Scale: avatar next to the bus door + seated-driver view. Speed: a measured table (0-100 km/h) with the trailer. Collisions: hit trunk/rock/wall, drive away in < 2 s with no reset. Perf: before/after frame ms per pose from `-perfprobe` (`Tools/tour.py --perf`). Menu/UI: a screenshot of it open.
- Be explicit about what was never exercised (windowed/Windows/Steam/hand-driving).

## 6. Pitfalls we hit
- Tour poses placed in vegetation get foliage in frame after the scatter changes; fix the pose, not the scenery.
- Removing "visual only" scenery can still change physics-looking tour output; compare twice before concluding.
- Do not `git stash` with generated assets present (builds regenerate them and `pop` fails).
- Feel is only human-verifiable: do not claim "fixed" for lag, handling or fun without the owner playing.
- Disk: ~100 agent clones each hold a multi-GB Library/Builds. At the end of each wave, after merging, run `python3 Tools/clean_clones.py --apply` (dry run without `--apply`); It deletes only regenerable cache of clones whose branch is merged, idle for an hour and not in use.
