#!/usr/bin/env python3
"""Continuous run-up through the desert chasm (route_seg cannot test this: it restarts every segment from rest).
Runs Builds/GameDesert directly, hidden/batch: -desertdrive 10450-10800 -segcruise C -slapfast, <= 58 s per run.
  python3 Tools/chasm_speed.py [--cruise 12 13 14] [--min-crate 95] [--port 7940] [--player PATH]
PASS per run = a [DESERTDRIVE] RESULT line REACHED with crate >= --min-crate (default 95) AND peak body impact <= --max-body (CRASH-PAIR imp, N*s, default 4000).
Prints the peak impact per run and a summary table. --trace adds [DRIVETRACE] lines (car pose near the chasm) to the log. Exit 1 if any run fails."""
import argparse, os, re, subprocess, sys, time
from pathlib import Path
ap = argparse.ArgumentParser()
ap.add_argument("--cruise", nargs="+", default=["12", "13", "14"]); ap.add_argument("--min-crate", type=int, default=95)
ap.add_argument("--max-body", type=int, default=4000); ap.add_argument("--trace", action="store_true"); ap.add_argument("--repeat", type=int, default=1)
ap.add_argument("--port", type=int, default=7940); ap.add_argument("--player", default=None); ap.add_argument("--out", default="Logs/chasm_speed")
a = ap.parse_args()
proj = Path(__file__).resolve().parent.parent
app = Path(a.player) if a.player else next((proj / "Builds/GameDesert/FragileCargoDesert.app/Contents/MacOS").glob("*"))
out = (proj / a.out); out.mkdir(parents=True, exist_ok=True)
env = dict(os.environ); env["FC_CAMERA"] = "chase"
bad = 0
rows = []
for i, c in enumerate([c for c in a.cruise for _ in range(a.repeat)]):
    log = out / f"cruise{c}_{i}.log"
    t0 = time.time()
    p = subprocess.Popen([str(app), "-batchmode", "-host", "-autodrive", "-autoboard", "-dev", "-port", str(a.port + i), "-desertdrive", "10450-10800",
                          "-segcruise", c, "-slapfast", *(["-segtrace"] if a.trace else []), "-shots", str(out / f"shots{c}_{i}"), "-logFile", str(log)], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try: p.wait(timeout=58)
    except subprocess.TimeoutExpired: p.kill()
    txt = log.read_text(errors="ignore") if log.exists() else ""
    segs = re.findall(r"\[DESERTDRIVE\] RESULT range=\S+ (\w+) reachedArc=(\d+) .*?vmax=([\d.]+).*?crate=(\d+)/100", txt)
    hits = re.findall(r"\[CRASH-PAIR\] \S+ mine=(\w+)(?:\(Clone\))? imp=(\d+) relV=([\d.]+) at \(([^)]*)\)", txt)
    if not segs:
        print(f"cruise {c}: NO RESULT (timed out or never reached the chasm) in {time.time()-t0:.0f}s"); bad += 1; continue
    verdict, vmax, crate = segs[-1][0], segs[-1][2], int(segs[-1][3])
    peak = max([int(h[1]) for h in hits], default=0); body = max([int(h[1]) for h in hits if "Car" in h[0]], default=0)
    ok = crate >= a.min_crate and verdict in ("CROSSED", "REACHED") and body <= a.max_body; rows.append((c, verdict, crate, peak, body))
    bad += 0 if ok else 1
    print(f"cruise {c}: {'PASS' if ok else 'FAIL'} {verdict} crate={crate}% peakBody={body} peakAny={peak} vmax={vmax} hits={[(h[0], int(h[1])) for h in hits[:4]]} ({time.time()-t0:.0f}s)")
print("SUMMARY cruise verdict crate% peakBody(N*s):", "; ".join(f"{r[0]} {r[1]} {r[2]}% {r[4]}" for r in rows))
sys.exit(1 if bad else 0)
