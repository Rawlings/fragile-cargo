#!/usr/bin/env python3
"""Route traversal by SEGMENTS (Docs/design/ROUTE_TRAVERSAL.md): warp the rig to checkpoint k, autodrive the track centreline to checkpoint k+1, log reached/time/deviation/stall/flips/crate.
  python3 Tools/route_seg.py [--build] [--from A] [--to B] [--cruise 8] [--out DIR] [--project DIR] [--port 7891]
One launch = a few segments inside the 60 s rule (the player stops itself at ~48 s); pass --from/--to to cover more, one launch each. Lines: grep ROUTESEG Logs/routeseg-run.log"""
import argparse, os, subprocess, sys, time
from pathlib import Path

ap = argparse.ArgumentParser()
ap.add_argument("--build", action="store_true"); ap.add_argument("--out", default="Logs/routeseg")
ap.add_argument("--project", default="."); ap.add_argument("--port", default="7891")
ap.add_argument("--from", dest="a", type=int, default=0); ap.add_argument("--to", dest="b", type=int, default=None); ap.add_argument("--cruise", default="8")
ap.add_argument("--fromspawn", action="store_true", help="segment 0 starts at the spawn (base camp gate)"); ap.add_argument("--centre", action="store_true", help="drive the bare track centreline instead of the bot weave lane"); ap.add_argument("--mounts", default=None, help="fit mounts at start (e.g. all)"); ap.add_argument("--solve", action="store_true", help="scripted build-to-cross solves (barricade ramp, culvert planks) via the player placement path"); ap.add_argument("--solvemode", default="0"); ap.add_argument("--retry", action="store_true"); ap.add_argument("--trace", action="store_true"); ap.add_argument("--scene", default="amazon", choices=["amazon", "desert"], help="desert: -desertseg walk on a Builds/GameDesert player (GameSceneBuilder.RunDesert + BuildPlayerDesert); --desertsolve for kit ramps"); ap.add_argument("--desertsolve", default=None, help="k:arc[:variant],... Jump Ramps asked of the host before segment k"); ap.add_argument("--latoff", default=None); ap.add_argument("--player", default=None, help="explicit player executable"); ap.add_argument("--log", default=None); ap.add_argument("--extra", default="", help="extra player args, e.g. -canvasdbg"); ap.add_argument("--keep", action="store_true", help="keep earlier PNGs in --out")
a = ap.parse_args()
proj = Path(a.project).resolve()
t0 = time.time()
if a.build:
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import buildcache
    buildcache.ROOT = proj; buildcache.STATE = proj / ".local/buildcache.json"; buildcache.PLAYER = proj / "Builds/GameAmazon/FragileCargoNet.app"
    if buildcache.build(steps=[]) != 0: sys.exit("route_seg: build FAILED (Logs/player-build.log)")
app = proj / "Builds/GameAmazon/FragileCargoNet.app/Contents/MacOS/Fragile Cargo"
out = (proj / a.out).resolve(); out.mkdir(parents=True, exist_ok=True)
rng = f"{a.a}-{a.b if a.b is not None else a.a}"
if a.scene == "desert":
    app = Path(a.player) if a.player else next((proj / "Builds/GameDesert/FragileCargoDesert.app/Contents/MacOS").glob("*"))
env = dict(os.environ); env["FC_CAMERA"] = "chase"
log = Path(a.log) if a.log else proj / "Logs/routeseg-run.log"
p = subprocess.Popen([str(app), "-batchmode", "-host", "-autodrive"] + (["-autoboard"] if a.scene == "desert" else []) + ["-dev", "-port", a.port, ("-desertseg" if a.scene == "desert" else "-routeseg"), rng, "-segcruise", a.cruise] + (["-slapfast"] if a.scene == "desert" else []) + (["-centre"] if a.centre else []) + (["-fromspawn"] if a.fromspawn else []) + (["-mounts", a.mounts] if a.mounts else []) + (["-segretry"] if a.retry else []) + (["-segtrace"] if a.trace else []) + (["-segprofile"] if os.environ.get("SEGPROFILE") else []) + (["-segsolve", "-solvemode", a.solvemode] if a.solve and a.scene != "desert" else []) + (["-desertsolve", a.desertsolve] if a.desertsolve else []) + (["-latoff", a.latoff] if a.latoff else []) + a.extra.split() + [ "-shots", str(out), "-logFile", str(log)], env=env)
try: p.wait(timeout=58)
except subprocess.TimeoutExpired: p.kill(); print("route_seg: timed out (killed at 58 s)")
print(f"route_seg: {time.time()-t0:.0f}s, segments {rng}, shots in {out}")
subprocess.run(["grep", "-a", "-E", "ROUTESEG|DESERTSEG|\\[CRASH\\]", str(log)])
if a.scene == "desert":  # exit non-zero only for UNEXPLAINED stalls: designed beats that waited for their D-solo-1 fallback print CROSSED BEAT-WAITED-OK and count as passed
    txt = log.read_text(errors="ignore") if log.exists() else ""
    stuck = [l for l in txt.splitlines() if l.startswith("[DESERTSEG] seg=") and " STUCK " in l]
    waited = [l for l in txt.splitlines() if "BEAT-WAITED-OK" in l and l.startswith("[DESERTSEG] seg=")]
    print(f"route_seg: desert verdict: {len(waited)} BEAT-WAITED-OK, {len(stuck)} unexplained STUCK")
    failed = [l for l in txt.splitlines() if l.startswith("[DESERTSEG] seg=") and " FAILED " in l]
    failed += [l for l in txt.splitlines() if l.startswith("[DESERTSEG] STALL-POSE")]   # pitched/rolled > 25 deg and still > 5 s
    print(f"route_seg: {len(failed)} FAILED (crate < 50 % Fell respawn or STALL-POSE)")
    if stuck or failed: sys.exit(1)
