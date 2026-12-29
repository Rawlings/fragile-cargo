#!/usr/bin/env python3
"""Compile the Unity project headlessly and summarise errors/warnings.

Exit codes: 0 clean, 1 compile/package errors, 2 tooling problem, 3 project open in an Editor.
Usage: python3 Tools/unity_compile_check.py [--timeout SECONDS] [--max-warnings N] [--json]
"""
import argparse
import json
import sys

import unity_common as uc

CLEAN_QUIT = ("Batchmode quit successfully invoked", "Exiting batchmode successfully now!")


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--timeout", type=int, default=1800, help="seconds (first run imports packages; default 1800)")
    ap.add_argument("--max-warnings", type=int, default=15)
    ap.add_argument("--json", action="store_true", help="machine-readable summary on stdout")
    args = ap.parse_args()

    if uc.dev_alive():  # resident dev server: no Unity start-up
        import time
        t = time.time()
        r = uc.dev_ask("compile", args.timeout)
        errs = [l for l in r.splitlines()[1:] if l.strip()]
        print("COMPILE CHECK: %s  (%d errors; resident dev server, %.1fs)" % ("OK" if r.startswith("ok") else "FAILED", len(errs), time.time() - t))
        for e in errs: print("  ERROR  " + e)
        return uc.EXIT_OK if r.startswith("ok") else uc.EXIT_PROBLEMS
    if uc.editor_holds_project():
        print("LOCKED: this project is open in a Unity Editor. Close it, or use the Editor's own compile.")
        return uc.EXIT_LOCKED
    if not (uc.PROJECT_ROOT / "Assets" / "ThirdParty").exists():
        print("TOOLING: Assets/ThirdParty is missing -> run `python3 Tools/setup.py` first "
              "(Networking references FishyFacepunch and would be silently skipped).")
        return uc.EXIT_TOOLING

    log_path = uc.PROJECT_ROOT / "Logs" / "compile-check.log"
    try:
        # -quit makes Unity exit after import + script compilation. Exit code != 0 on compile errors.
        code, text, timed_out = uc.run_unity(["-quit"], log_path, args.timeout)
    except FileNotFoundError as e:
        print("TOOLING: %s" % e)
        return uc.EXIT_TOOLING

    errors = uc.dedupe(["%s: %s %s" % (m["loc"], m["code"], m["msg"]) for m in uc.CS_ERROR.finditer(text)])
    warnings = uc.dedupe(["%s: %s %s" % (m["loc"], m["code"], m["msg"]) for m in uc.CS_WARN.finditer(text)
                          if uc.own_code(m["loc"])])
    pkg = []
    for rx in uc.PACKAGE_ERRORS:
        pkg += [m.group(0).strip() for m in rx.finditer(text)]
    pkg = uc.dedupe(pkg)
    tool = uc.tooling_problem(text)

    status = "OK"
    rc = uc.EXIT_OK
    if timed_out:
        status, rc = "TOOLING: timed out after %ss" % args.timeout, uc.EXIT_TOOLING
    elif errors or pkg or "Scripts have compiler errors" in text:
        status, rc = "FAILED", uc.EXIT_PROBLEMS
    elif tool:
        status, rc = "TOOLING: " + tool, uc.EXIT_TOOLING
    elif code != 0 and not any(m in text for m in CLEAN_QUIT):
        status, rc = "TOOLING: Unity exited with code %s (see %s)" % (code, log_path.relative_to(uc.PROJECT_ROOT)), uc.EXIT_TOOLING
    elif code != 0:
        # Unity 6.3 on Apple Silicon intermittently dies with SIGILL (-4) *after* it has finished, compiled
        # and requested a clean quit. The log is authoritative: no errors + clean-quit marker = success.
        status = "OK (Unity crashed on shutdown with exit %s after a clean compile; harmless)" % code

    if args.json:
        print(json.dumps({"status": status, "exit": rc, "errors": errors, "package_errors": pkg,
                          "warnings": warnings, "log": str(log_path)}, indent=2))
        return rc

    print("COMPILE CHECK: %s  (%d errors, %d package errors, %d warnings in Assets/_Project)" % (
        status, len(errors), len(pkg), len(warnings)))
    for e in errors:
        print("  ERROR  " + e)
    for p in pkg:
        print("  PACKAGE " + p.replace("\n", "\n          "))
    for w in warnings[:args.max_warnings]:
        print("  warn   " + w)
    if len(warnings) > args.max_warnings:
        print("  ... %d more warnings" % (len(warnings) - args.max_warnings))
    if rc != uc.EXIT_OK:
        print("Full log: %s" % log_path.relative_to(uc.PROJECT_ROOT))
    return rc


if __name__ == "__main__":
    sys.exit(main())
