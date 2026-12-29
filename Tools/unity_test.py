#!/usr/bin/env python3
"""Run Unity Test Framework tests headlessly and report pass/fail.

Exit codes: 0 all passed, 1 failures or compile errors, 2 tooling problem, 3 project open in an Editor.
Default = the FAST tier: only tests tagged [Category("Critical")] (a handful, a few seconds of test time on top of Unity's ~10 s start-up).
Usage: python3 Tools/unity_test.py [--all] [--mode EditMode|PlayMode] [--filter NAME] [--assembly ASM] [--timeout S] [--unity-args "..."]
"""
import argparse
import shlex
import sys
import xml.etree.ElementTree as ET

import unity_common as uc


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--mode", default="EditMode", choices=["EditMode", "PlayMode"])
    ap.add_argument("--all", action="store_true", help="run every test, not just the Critical tier (slow; before a milestone, not every iteration)")
    ap.add_argument("--filter", help="semicolon-separated test names / regexes (-testFilter)")
    ap.add_argument("--assembly", help="semicolon-separated assembly names (-assemblyNames)")
    ap.add_argument("--timeout", type=int, default=1800)
    ap.add_argument("--unity-args", default="", help="extra raw Unity command-line options, e.g. \"-host -autodrive\" (PlayMode tests read them)")
    args = ap.parse_args()

    if uc.dev_alive() and args.mode == "EditMode" and not args.assembly and not args.unity_args:  # resident dev server: no Unity start-up
        import time
        t = time.time()
        r = uc.dev_ask("test|" + (args.filter if args.filter else "all" if args.all else "Critical"), args.timeout)
        print(r.split("\n", 1)[1].rstrip() if "\n" in r else r)
        print("(resident dev server, %.1fs)" % (time.time() - t))
        return uc.EXIT_OK if r.startswith("ok") else uc.EXIT_PROBLEMS
    if uc.editor_holds_project():
        print("LOCKED: this project is open in a Unity Editor. Close it, or run tests from the Test Runner window.")
        return uc.EXIT_LOCKED

    results = uc.PROJECT_ROOT / "Logs" / "test-results.xml"
    if results.exists():
        results.unlink()
    log_path = uc.PROJECT_ROOT / "Logs" / "test-run.log"
    unity_args = ["-runTests", "-testPlatform", args.mode, "-testResults", str(results)]
    if args.filter:
        unity_args += ["-testFilter", args.filter]
    elif not args.all and args.mode == "EditMode":
        unity_args += ["-testCategory", "Critical"]
    if args.assembly:
        unity_args += ["-assemblyNames", args.assembly]
    unity_args += shlex.split(args.unity_args)
    try:
        code, text, timed_out = uc.run_unity(unity_args, log_path, args.timeout)
    except FileNotFoundError as e:
        print("TOOLING: %s" % e)
        return uc.EXIT_TOOLING

    if timed_out:
        print("TOOLING: timed out after %ss" % args.timeout)
        return uc.EXIT_TOOLING
    if not results.exists():
        errors = uc.dedupe(["%s: %s %s" % (m["loc"], m["code"], m["msg"]) for m in uc.CS_ERROR.finditer(text)])
        if errors:
            print("TESTS NOT RUN: compile errors")
            for e in errors:
                print("  ERROR  " + e)
            return uc.EXIT_PROBLEMS
        print("TOOLING: %s" % (uc.tooling_problem(text) or "no results file written (Unity exit %s); see %s" % (
            code, log_path.relative_to(uc.PROJECT_ROOT))))
        return uc.EXIT_TOOLING

    root = ET.parse(str(results)).getroot()
    total = int(root.get("total", 0))
    passed = int(root.get("passed", 0))
    failed = int(root.get("failed", 0))
    skipped = int(root.get("skipped", 0)) + int(root.get("inconclusive", 0))
    status = "PASSED" if failed == 0 and total > 0 else ("NO TESTS FOUND" if total == 0 else "FAILED")
    print("TESTS (%s): %s  total=%d passed=%d failed=%d skipped=%d" % (args.mode, status, total, passed, failed, skipped))
    for case in root.iter("test-case"):
        if case.get("result") == "Failed":
            msg = case.findtext("failure/message") or ""
            print("  FAIL  %s\n        %s" % (case.get("fullname"), msg.strip().replace("\n", "\n        ")))
    if status != "PASSED":
        print("Results: %s" % results.relative_to(uc.PROJECT_ROOT))
        return uc.EXIT_PROBLEMS
    return uc.EXIT_OK


if __name__ == "__main__":
    sys.exit(main())
