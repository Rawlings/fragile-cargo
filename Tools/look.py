#!/usr/bin/env python3
"""Fast look loop. Resident mode keeps ONE Unity Editor alive so each look skips the ~11 s start-up:
  python3 Tools/look.py --serve                # start the resident Editor (once; returns when ready)
  python3 Tools/look.py [--build] [--poses F]  # asks it: shots only (~1-3 s); the scene is rebuilt only when its inputs changed (--build forces); recompiles edited scripts first
  python3 Tools/look.py --stop
No server running -> falls back to a one-shot headless run (~12 s unchanged scene, ~35 s with scene build). Run it in a project CLONE when the owner's Editor has the main project open.
Shots land in Logs/look/*.png (read them with the Read tool); the ground check prints OK/FAILED."""
import argparse, subprocess, sys, time, os
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import buildcache

ap = argparse.ArgumentParser()
ap.add_argument("--serve", action="store_true"); ap.add_argument("--stop", action="store_true")
ap.add_argument("--build", action="store_true"); ap.add_argument("--nobuild", action="store_true")
ap.add_argument("--poses", default="Tools/poses/look_poses.txt"); ap.add_argument("--out", default="Logs/look")
ap.add_argument("--project", default=".")
a = ap.parse_args()
proj = Path(a.project).resolve()
buildcache.ROOT = proj; buildcache.STATE = proj / ".local/buildcache.json"; buildcache.PLAYER = proj / "Builds/GameAmazon/FragileCargoNet.app"
ver = (proj / "ProjectSettings/ProjectVersion.txt").read_text().split("m_EditorVersion:")[1].split()[0]
unity = f"/Applications/Unity/Hub/Editor/{ver}/Unity.app/Contents/MacOS/Unity"
srv = proj / "Logs/lookserver"; cmd = srv / "cmd.txt"; done = srv / "done.txt"; log = proj / "Logs/look.log"
poses = str((proj / a.poses).resolve()); out = str((proj / a.out).resolve())

def alive():
    return (srv / "pid").exists() and subprocess.run(["kill", "-0", (srv / "pid").read_text().strip()], capture_output=True).returncode == 0

def ask(text, timeout=240):
    done.unlink(missing_ok=True) if hasattr(Path, "unlink") else None
    cmd.write_text(text)
    t = time.time()
    while not done.exists():
        if time.time() - t > timeout: sys.exit("look: server timed out")
        time.sleep(0.1)
    return done.read_text()

def show(t0):
    print(f"look: {time.time()-t0:.1f}s")
    for l in log.read_text(errors="replace").splitlines()[-400:]:
        if l.startswith("[LOOK]") and "shot" not in l or "error CS" in l or "[Amazon" in l: print(l)
    print("shots:", out)

if a.serve:
    srv.mkdir(parents=True, exist_ok=True); done.unlink(missing_ok=True); cmd.unlink(missing_ok=True)
    p = subprocess.Popen([unity, "-batchmode", "-projectPath", str(proj), "-lookserver", str(srv), "-logFile", str(log)])
    (srv / "pid").write_text(str(p.pid))
    t = time.time()
    while "[LOOK] server ready" not in (log.read_text(errors="replace") if log.exists() else ""):
        if p.poll() is not None: sys.exit("look: Unity exited (project open elsewhere?)")
        if time.time() - t > 300: sys.exit("look: server start timed out")
        time.sleep(0.5)
    print(f"look: server ready in {time.time()-t:.0f}s (pid {p.pid})"); sys.exit(0)
if a.stop:
    if alive(): ask("quit"); print("look: server stopped")
    sys.exit(0)

t0 = time.time()
buildcache.keep_awake()
if alive():
    # refresh compiles edited scripts. The server's Poll skips while compiling and the command file survives a domain reload, so we do NOT wait for a
    # "server ready" log line (that line only appears after a reload: with no code change the old wait never ended = the hang). Just give the Editor a
    # moment to flag isCompiling, then queue the real command; it runs when the Editor is idle.
    ask("refresh", timeout=60)
    time.sleep(1.0)
    r = ask(("build" if (a.build or not buildcache.look_fresh()) and not a.nobuild else "shots") + "|" + poses + "|" + out, timeout=180)
    if r == "ok" and not a.nobuild: buildcache.record_look()
    print("server:", r); show(t0)
else:
    build = (a.build or not buildcache.look_fresh()) and not a.nobuild   # the ~25 s scene build only when its inputs changed
    c = [unity, "-batchmode", "-quit", "-projectPath", str(proj), "-executeMethod", "FragileCargo.EditorTools.LookShots.Run",
         "-lookout", out, "-lookposes", poses, "-logFile", str(log)]
    if build: c.append("-lookbuild")
    try: rc = subprocess.run(c, timeout=150).returncode
    except subprocess.TimeoutExpired: sys.exit("look: Unity timed out after 150 s (see Logs/look.log)")
    if build and rc == 0: buildcache.record_look()
    show(t0)
