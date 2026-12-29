#!/usr/bin/env python3
"""Desert tour + perf probe (Tools/tour.py has no desert player switch). Runs a desert player (default Builds/GameDesert) through a poses file with -perfprobe: stills in --out, [PERF] lines parsed to a table.
  python3 Tools/desert_perf.py [--player Builds/Desert_base] [--poses Tools/poses/look_poses_desert_lod.txt] [--out Logs/dl_after] [--args "-x"]
Batch-mode GPU timings are noisy (+-10 %): run twice and read the min/avg together; tris/draws are exact."""
import argparse, re, subprocess, sys
from pathlib import Path
ap = argparse.ArgumentParser()
ap.add_argument("--player", default="Builds/GameDesert"); ap.add_argument("--poses", default="Tools/poses/look_poses_desert_lod.txt"); ap.add_argument("--out", default="Logs/dl_tour")
ap.add_argument("--port", default="7840"); ap.add_argument("--args", default=""); ap.add_argument("--log", default=None)
a = ap.parse_args()
proj = Path(__file__).resolve().parent.parent
exe = next((proj / a.player).glob("*.app/Contents/MacOS/*"))
out = (proj / a.out); out.mkdir(parents=True, exist_ok=True)
for f in out.glob("*.png"): f.unlink()
log = Path(a.log) if a.log else out / "run.log"
p = subprocess.Popen([str(exe), "-batchmode", "-host", "-port", a.port, "-tour", str((proj / a.poses).resolve()), "-shots", str(out.resolve()), "-perfprobe", "-logFile", str(log.resolve())] + a.args.split())
try: p.wait(timeout=300)
except subprocess.TimeoutExpired: p.kill(); print("desert_perf: timed out (killed)")
txt = log.read_text(errors="ignore")
rows = re.findall(r"\[PERF\] (\S+) (full|cam-only) avg=([\d.]+) p95=([\d.]+) p99=([\d.]+) min=([\d.]+) cpuSubmit=([\d.]+)", txt)
print("pose variant avg p95 min cpuSubmit")
for r in rows: print(r[0], r[1], r[2], r[3], r[5], r[6])
for l in re.findall(r"\[PERF\] \S+ (?:counters|tris|stats|breakdown)[^\n]*", txt)[:200]: print(l)
print(f"{len(list(out.glob('*.png')))} stills in {out}")
sys.path.insert(0, str(Path(__file__).resolve().parent)); import magenta_scan, blob_scan
mag = magenta_scan.scan([out])
for f, n in mag: print(f"magenta_scan: FAIL {f}: {n} error-pink pixels")
blob = blob_scan.scan([out])   # large saturated cyan/magenta/violet clusters (tinted blends the pink scan misses)
for f, n, bb, hue in blob: print(f"blob_scan: FAIL {f}: {n} px hue~{hue:.0f} at {bb}")
mag = mag + blob
sys.exit(1 if mag else 0)
