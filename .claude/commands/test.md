---
description: Run Unity EditMode tests headlessly and report pass/fail
allowed-tools: Bash(python3 Tools/unity_test.py:*), Read, Grep
---
Run `python3 Tools/unity_test.py $ARGUMENTS` from the repo root (default = the FAST tier: only `[Category("Critical")]` EditMode tests, ~11 s; `--all` runs everything and is for milestones only, not every iteration; also `--filter NAME`, `--assembly ASM`, `--mode PlayMode`). Do not add new tests unless they guard a game-crashing, desyncing or run-breaking failure, and then tag them Critical.

Report `total/passed/failed/skipped`. For each failure give the full test name and message, then
investigate the cause before changing anything: fix production code unless the test itself is wrong.
"TESTS NOT RUN: compile errors" means run `/compile-check` first. Exit codes match `/compile-check`
(1 failures, 2 tooling, 3 Editor has the project open). Raw results: `Logs/test-results.xml` (NUnit XML).
`NO TESTS FOUND` is a failure, not a pass.
