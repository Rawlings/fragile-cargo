#!/usr/bin/env python3
"""Frame-time budget: runs `tour.py --perf` on a poses file and compares avg frame ms per [PERF] line with Tools/perf_baseline.json.

  perf_budget.py [--poses Tools/poses/lodfade_perf.txt] [--project .] [--record] [--no-run] [--log Logs/tour-run.log] [--tol 1.5]
  --record   store this run as the baseline (do it on an idle machine)
  --no-run   parse an existing log instead of running the tour
Exit 1 if any pose/variant is > tol ms worse than baseline AND the 1-min load average at start was < 8; otherwise prints
'load too high to judge' and exits 0. Missing baseline entries are reported, never failed. Needs a built player (tour.py --build)."""
import argparse, json, os, re, subprocess, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
BASE = os.path.join(ROOT, "Tools/perf_baseline.json")
LINE = re.compile(r"\[PERF\] (\S+) (\S+) avg=([\d.]+)")

ap = argparse.ArgumentParser()
ap.add_argument("--poses", default="Tools/poses/lodfade_perf.txt"); ap.add_argument("--project", default=".")
ap.add_argument("--record", action="store_true"); ap.add_argument("--no-run", action="store_true")
ap.add_argument("--log", default=None); ap.add_argument("--tol", type=float, default=1.5)
a = ap.parse_args()
proj = os.path.abspath(a.project)
load = os.getloadavg()[0]
log = a.log or os.path.join(proj, "Logs/tour-run.log")
if not a.no_run:
    rc = subprocess.call([sys.executable, os.path.join(ROOT, "Tools/tour.py"), "--perf", "--poses", a.poses, "--project", proj], cwd=proj, timeout=100)
    if rc:
        sys.exit("perf_budget: tour.py failed (rc=%d)" % rc)
cur = {}
for ln in open(log, errors="replace"):
    m = LINE.search(ln)
    if m and m.group(2) != "veg:":
        cur["%s/%s" % (m.group(1), m.group(2))] = float(m.group(3))
if not cur:
    sys.exit("perf_budget: no [PERF] avg lines in %s (was the player run with -perfprobe?)" % log)
base = json.load(open(BASE)) if os.path.exists(BASE) else {}
if a.record:
    json.dump(dict(sorted(cur.items())), open(BASE, "w"), indent=1)
    print("perf_budget: recorded %d entries (load %.1f) to %s" % (len(cur), load, BASE)); sys.exit(0)
bad = []
for k, v in sorted(cur.items()):
    b = base.get(k)
    print("  %-28s %6.1f ms  baseline %s" % (k, v, "%.1f" % b if b is not None else "n/a"))
    if b is not None and v - b > a.tol:
        bad.append((k, v, b))
if not bad:
    print("perf_budget: OK (%d entries, load %.1f)" % (len(cur), load)); sys.exit(0)
if load >= 8:
    print("perf_budget: load too high to judge (load %.1f >= 8); %d entries slower than baseline by > %.1f ms" % (load, len(bad), a.tol)); sys.exit(0)
print("perf_budget: FAIL: " + ", ".join("%s %.1f vs %.1f" % x for x in bad)); sys.exit(1)
