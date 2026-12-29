---
description: Headless Unity compile check; summarises errors and warnings
allowed-tools: Bash(python3 Tools/unity_compile_check.py:*), Read, Grep
---
Run `python3 Tools/unity_compile_check.py $ARGUMENTS` from the repo root and report the result.

- Exit 0: say it compiled clean and mention how many warnings remain in `Assets/_Project`.
- Exit 1: list each error as `file:line CSxxxx message` and group by assembly. If asked to fix, fix the root cause, then re-run until clean. For `non-existent assembly` / package errors, check `Packages/manifest.json`, the asmdef `references`, and whether `python3 Tools/setup.py` has been run.
- Exit 2: environment problem (Unity missing, licence, timeout). Report it verbatim; do not edit code to "fix" it.
- Exit 3: the project is open in a Unity Editor. Ask the user to close it; never kill their Editor.
Details are in `Logs/compile-check.log`; grep it rather than reading it whole.
