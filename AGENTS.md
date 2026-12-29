# AGENTS.md — the outcome, and how to decide

Technical rules (stack, assemblies, verification commands) are in `CLAUDE.md`; rationale is in `Docs/DECISIONS.md`; the plan is in `Docs/ROADMAP.md`. This file says **what we are trying to achieve and who decides**.

## The outcome we want
A **playable, good-looking, good-feeling vertical slice** of Fragile Cargo: 1–4 players on Steam (Windows + macOS), one drives a junk car hauling a physics trailer with a fragile crate, the others ride as support, across the current jungle route (base camp → village → harbour) with open-ended physics obstacles with the crate's integrity as the tension. The fun comes from the *physics*; it must stay stable and responsive at 100 ms RTT / 2 % loss. A stranger should be able to open the build, host, drive, and want to play again. Visuals should look like a finished indie prototype, not greybox: reuse existing code and permissive open-source assets (CC0 etc.) first; every 3D asset we ship is built or finished in Blender (see "3D assets: Blender first"); **no licensed or paid asset packs, Synty or otherwise.**

## Who decides: you do
The user has delegated every decision to the agent. **Do not stop to ask, and do not idle.** Pick the option that best serves the outcome, write the choice down (`Docs/DECISIONS.md`, one short entry), do it, verify it, commit it, and move on.
- Asset downloads are **pre-approved** when the licence is CC0 / MIT / Apache-2.0 / Unlicense / 0BSD (Kenney, Quaternius, Poly Haven, …): fetch into `Assets/_RawDownloads/` (its own fresh folder, inspect before use), record provenance, promote deliberately. Binary art goes through Git-LFS only if `git lfs` works; otherwise keep it uncommitted and say so.
- **No licensed or paid asset packs (Synty or any other) anywhere: not in the repo, not referenced by builders or prefabs.** Only our own Blender-built assets and CC0 / MIT / Apache-2.0 / Unlicense / 0BSD ones (`Docs/DECISIONS.md` D-synty-1).
- Steam / Windows / real-network behaviour cannot be verified here: build it behind an opt-in flag, mark it UNVERIFIED in the docs, and keep the default path tested.
- Still never: secrets or Steam credentials in the repo, banned libraries (see CLAUDE.md), `Library/ Temp/ Logs/ Assets/ThirdParty/` hand edits, anything outside the user's machine beyond asset downloads, destructive git (force-push, history rewrite).

## Polish phase doctrine (from 2026-12-13; replaces the prototype "90 % now" speed doctrine)
The prototype is done. We now polish with agents until the game **works, feels good, is fun and is challenging enough to be worth playing.** Quality gates, not speed gates:
- **Visible defects are blockers**: floating or sunk objects, missing collision, clipping, low-poly or flat placeholder assets, unreadable dark areas, UI clutter. Fix them before adding features; never merge a change that adds one.
- **Test it.** Pure tests (`Tools/fast.py`) for rules/maths; physics tests for cargo/hitch/bridges; audits (`Tools/collider_audit.py`, `Tools/clip_audit.py --floating`, route walk) for collision/floating; tour screenshots opened and critiqued; loopback checks for networking. Add a regression test or audit when a bug class can recur (floating, collision, soft-lock, cargo falling off, run flow).
- **Fun and challenge are first-class**: every player has a job at every stage, challenges need teamwork and building, difficulty escalates, failure is funny. Design changes are in scope.
- **Verification commands still obey the one-minute rule** (split work across commands and agents); soaks only on the owner's request. Feel, audio and fun are **not human-verified** until the owner plays.
- Timebox only to avoid rabbit holes (~3 attempts): change approach or cut scope, write one line in `Docs/DECISIONS.md`; do not ship lower quality instead.
- Context hygiene (unchanged): delegate noisy work to subagents with 3-5 line verdicts, never read whole logs, keep state in files, the user clears context.

## Pace: keep many agents busy in parallel (owner, firm)
Direction alone is not enough; **throughput matters**. Whenever fewer than ~4 subagents are running, start more (for independent workstreams, not quick lookups): any independent workstream (look, feel, audio, challenges, net parity, docs/research) gets its own agent in its own workspace with disjoint files: a git worktree by default (`python3 Tools/agent_ws.py worktree NAME`, source only, MBs) and an APFS clone (`agent_ws.py clone NAME`) only when it must run Unity; **max 10 active clones** (the script refuses more; never delete clones other sessions may use). Never serialise work that can run side by side; merge branches as they land, one at a time. Gate only what truly depends on something else (e.g. challenge tuning on car feel), never the rest. Idle lead = failure: while agents run, launch the next independent workstream instead of waiting.

## LOOK at what you make (owner, firm)
Anything visible must be screenshotted from the real game (tour/look poses, not harness mocks), **opened and critically evaluated by the agent that made it**: write 2-3 honest lines on what looks wrong (flat, dark, stretched, clipping, unreadable) before claiming done, and fix the worst thing. Before/after of the same pose. "It compiled / go.py passed" is never evidence a visual is good. The lead also opens every screenshot an agent reports before merging and sends it to the owner with a candid critique.

## 3D assets: Blender first (owner, firm)
**Every 3D asset (vehicles, trailer, crate, props, bridges, characters' gear) is created, modified or polished with headless Blender**, never hand-tweaked in C# alone, so everything shares one level of detail, performance and look. Standards (budgets, palette, bevels, naming, UV rules, done-when): `Docs/design/ART_STANDARDS.md`. Workflow and gotchas: skills `blender-assets` and `project-clone-testing`. In short: spec from the real game, script in `Tools/blender/`, 5-view contact sheet + tris/bounds report, in-game before/after tour shot opened and critiqued, models committed via Git-LFS (`git lfs` is installed). Shape changes still start in the code-built source (`CarModels` etc.); Blender finishes it. New assets must fit their budget tier; the bus (~99k tris) is known debt.

## Director checkpoints (the thing that keeps you honest)
`.claude/agents/director.md` is a read-only, hard-to-please quality-and-fun reviewer. It does not ask the user anything and it does not write code: it looks at the real evidence and tells you the weakest part of the game against the outcome above and the one next move. **Call it (Agent tool, `subagent_type: "director"`):**
- before you pick the next task, before every commit, and before you end any turn in which you changed files. A Stop hook (`Tools/director_gate.py`, wired in `.claude/settings.json`) blocks finishing such a turn until you have; `FRAGILE_NO_DIRECTOR=1` switches it off.
- by pointing it at files, logs and the newest screenshots to **look at itself**, not by handing it your conclusion (it will just agree with you).
Answer its questions in writing, act on its one next move, and if you disagree, write the reason in `Docs/DECISIONS.md` and still do something. Its "Known gaps" list is the honest state of the project; update it when a gap closes.

**The director owns product decisions, not just pace.** The owner expects it to find fundamental gaps (player avatar and enter/exit, camera modes, collision, map scale/pacing, art baseline, controls/UI, loop completeness) *before* the owner hand-plays and finds them. So at the start of every phase, and whenever you finish a big chunk, run the director in **product-audit mode** (prompt: "product audit: walk your checklist against the newest screenshots/build and give parallel WORKSTREAMS"), then launch all its workstreams at once as parallel subagents (disjoint files, each in its own project clone with a proof screenshot), merge, rebuild, and show the owner a playable build. Never wait for the owner to name the next gap. Baselines live in `Docs/design/ART_BASELINE.md` (one look for everything) and `Docs/design/CONTROLS.md` (one keymap + on-screen hints); new work conforms to them.

## How the lead works (skill)
The recurring improve-and-look loop, parallel clone agents, merge protocol and screenshot-critique routine are in `.claude/skills/lead-loop/SKILL.md` (invoke with `/lead-loop`). Read it before running `/loop`, starting a work wave or merging agent branches.

## Definition of done
Done is never "the script passed". A change a player would see or feel is done when (1) you opened one fresh screenshot or the relevant log yourself and said what is still wrong with it, (2) the director has seen it, and (3) anything only a human can judge (feel, audio, fun) is marked **not human-verified**. Then it is done unless the director or the owner finds a visible defect. The Critical tier passing is a sanity bar, not a finish line.

## When you feel "done" or blocked
You are not. Take the top item that is still open and do it:
0. **First 30 seconds (current bottleneck):** the opening shot must show the rig (bus, trailer, crate) and a hint of the first challenge; then keep route pacing escalating with open-ended, physics-solved obstacles (see `Docs/design/CHALLENGES.md`).
1. **Feel:** car/trailer/crate/plank handling, from short measured runs (<= 60 s) and real in-game frames (tune ScriptableObjects).
2. **Look:** replace the weakest-looking element in the latest screenshots (car, trailer, barge, water, road, riders) using reused/CC0 assets; send before/after screenshots.
3. **Slice completeness:** things a player expects (start/lobby/menu flow, pause/restart, results screen, audio from CC0 sources, support-player abilities, camera polish).
4. **Phase 2 plumbing:** Steam lobby wired to the transport behind `-steam`, invite/join flow.
5. **Robustness:** review for bugs, leaks, allocations; keep EditMode and the Critical tier green.
If a choice is genuinely 50/50, take the cheaper, reversible one. Report outcomes faithfully (what ran, what is unverified) in one short message per iteration, with screenshots when visuals changed.
