#!/usr/bin/env python3
"""Real-game screenshot tour: fly a camera through poses (Tools/poses/look_poses.txt format) in the REAL player (jungle, water mirrors, HUD, all runtime visuals), no driving.
  python3 Tools/tour.py [--build] [--poses F] [--out DIR] [--project DIR]
--build = bring scene + player up to date first, ONLY what changed (nothing: 0 s; scripts only: ~25 s; scene: ~45 s); without it the existing player runs (~10 s). Run in a project clone if the owner's Editor has the main project open."""
import argparse, subprocess, sys, time
from pathlib import Path

ap = argparse.ArgumentParser()
ap.add_argument("--build", action="store_true"); ap.add_argument("--poses", default="Tools/poses/look_poses_amazon.txt")
ap.add_argument("--out", default="Logs/tour"); ap.add_argument("--project", default="."); ap.add_argument("--port", default="7830"); ap.add_argument("--ablate", action="store_true"); ap.add_argument("--perf", action="store_true"); ap.add_argument("--args", default=""); ap.add_argument("--player-args", default="", help="alias of --args")
a = ap.parse_args()
proj = Path(a.project).resolve()
ver = (proj / "ProjectSettings/ProjectVersion.txt").read_text().split("m_EditorVersion:")[1].split()[0]
unity = f"/Applications/Unity/Hub/Editor/{ver}/Unity.app/Contents/MacOS/Unity"
t0 = time.time()
if a.build:
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import buildcache
    buildcache.ROOT = proj; buildcache.STATE = proj / ".local/buildcache.json"; buildcache.PLAYER = proj / "Builds/GameAmazon/FragileCargoNet.app"
    rows = []
    if buildcache.build(steps=rows) != 0: sys.exit("tour: build FAILED (Logs/player-build.log)")
    print("tour: build %s done at %.0fs" % (rows or "skipped (sources unchanged)", time.time() - t0))
app = proj / "Builds/GameAmazon/FragileCargoNet.app/Contents/MacOS/Fragile Cargo"
out = (proj / a.out).resolve(); out.mkdir(parents=True, exist_ok=True)
for f in out.glob("*.png"): f.unlink()
def run_player():
    p = subprocess.Popen([str(app), "-batchmode", "-host", "-port", a.port, "-tour", str((proj / a.poses).resolve()), "-shots", str(out), "-logFile", str(proj / "Logs/tour-run.log")] + (a.args + ' ' + a.player_args).split() + (["-perfablate"] if a.ablate else ["-perfprobe"] if a.perf else []))
    try: p.wait(timeout=70)
    except subprocess.TimeoutExpired: p.kill(); print("tour: timed out")
for attempt in (1, 2):
    for f in out.glob("*.png"): f.unlink()
    run_player()
    if attempt == 2 or not a.build or not buildcache.log_says_corrupt(proj / "Logs/tour-run.log"): break
    if buildcache.rebuild_clean() != 0: sys.exit("tour: rebuild after corrupt player FAILED")

print(f"tour: {time.time()-t0:.0f}s, {len(list(out.glob('*.png')))} shots in {out}")
# opaque-particle squares / missing textures show up as large flat pale areas: fail loudly instead of hoping somebody opens every still
sys.path.insert(0, str(Path(__file__).resolve().parent))
import flat_check
bad = flat_check.check([out])
for f, frac in bad: print(f"flat_check: FAIL {f}: {frac*100:.0f}% of the frame is a flat pale area")
import magenta_scan, blob_scan
mag = magenta_scan.scan([out])   # Unity's error shader is flat pink: fail loudly (Tools/magenta_scan.py)
for f, n in mag: print(f"magenta_scan: FAIL {f}: {n} error-pink pixels")
blob = blob_scan.scan([out])   # large saturated cyan/magenta/violet clusters (tinted blends the pink scan misses)
for f, n, bb, hue in blob: print(f"blob_scan: FAIL {f}: {n} px hue~{hue:.0f} at {bb}")
mag = mag + blob
if bad or mag: sys.exit(1)
