#!/usr/bin/env python3
"""Resident Unity dev server client: ONE warm Editor answers compile / tests / exec / look / tour with no per-command start-up.
  python3 Tools/dev.py --serve            start the resident Editor (once; ~15 s; run it in a project CLONE if the owner's Editor has the main project open)
  python3 Tools/dev.py --stop
  python3 Tools/dev.py compile            refresh + wait for compilation -> error list (exit 1 on errors)
  python3 Tools/dev.py test [FILTER|all]  EditMode tests (default: the Critical tier)
  python3 Tools/dev.py exec Type.Method [args]   run a static editor method, e.g. FragileCargo.EditorTools.GameSceneBuilder.Run
  python3 Tools/dev.py tour [--poses F] [--out DIR]   Play Mode tour in the Editor itself (no player build): shots in Logs/tour (or --out)
Look commands stay in Tools/look.py (same server). unity_compile_check.py / unity_test.py / go.py use this server automatically when it is running."""
import argparse, shutil, subprocess, sys, time
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import unity_common as uc

ap = argparse.ArgumentParser(usage=__doc__)
ap.add_argument("--serve", action="store_true"); ap.add_argument("--stop", action="store_true")
ap.add_argument("--port", default="7830"); ap.add_argument("--poses", default="Tools/poses/look_poses_amazon.txt"); ap.add_argument("--out", default="Logs/tour")
ap.add_argument("cmd", nargs="?"); ap.add_argument("rest", nargs="*")
a = ap.parse_args()
root, srv = uc.PROJECT_ROOT, uc.DEV_DIR

if a.serve:
    if uc.dev_alive(): print("dev: already running"); sys.exit(0)
    srv.mkdir(parents=True, exist_ok=True)
    for f in ("done.txt", "cmd.txt", "ready"): (srv / f).unlink(missing_ok=True)
    log = root / "Logs/look.log"; log.unlink(missing_ok=True)
    shots = root / "Logs/tour"; shots.mkdir(parents=True, exist_ok=True)
    # tour options baked into the Editor's own command line: the game reads them via Environment.GetCommandLineArgs() like the player does
    cmd = [str(uc.find_editor()), "-batchmode", "-projectPath", str(root), "-lookserver", str(srv), "-logFile", str(log),
           "-host", "-port", a.port, "-tour", str(srv / "tour_poses.txt"), "-shots", str(shots)] + __import__("os").environ.get("FC_DEV_ARGS", "").split()  # e.g. FC_DEV_ARGS="-autodrive -tourseat -seatlineup"
    p = subprocess.Popen(cmd, stdin=subprocess.DEVNULL)
    (srv / "pid").write_text(str(p.pid))
    t = time.time()
    while "[LOOK] server ready" not in (log.read_text(errors="replace") if log.exists() else ""):
        if p.poll() is not None: sys.exit("dev: Unity exited (project open elsewhere?)")
        if time.time() - t > 600: sys.exit("dev: server start timed out")
        time.sleep(0.3)
    (srv / "ready").write_text("1")
    print("dev: server ready in %.0fs (pid %d)" % (time.time() - t, p.pid)); sys.exit(0)

if a.stop:
    if uc.dev_alive():
        pid = (srv / "pid").read_text().strip()
        try: uc.dev_ask("quit", 30)
        except TimeoutError: pass
        for _ in range(100):
            if subprocess.run(["kill", "-0", pid], capture_output=True).returncode: break
            time.sleep(0.1)
        else: subprocess.run(["kill", pid])
        (srv / "ready").unlink(missing_ok=True); print("dev: server stopped")
    sys.exit(0)

if not uc.dev_alive(): sys.exit("dev: no server running; start it with `python3 Tools/dev.py --serve`")
t0 = time.time()
c = a.cmd
if c == "compile":
    r = uc.dev_ask("compile", 600)
elif c == "test":
    r = uc.dev_ask("test|" + (a.rest[0] if a.rest else "Critical"), 600)
elif c == "exec":
    r = uc.dev_ask("exec|%s|%s" % (a.rest[0], " ".join(a.rest[1:])), 1200)
elif c == "tour":
    poses = (root / a.poses).resolve()
    shutil.copy(poses, srv / "tour_poses.txt")
    n = 1 + sum(1 for l in poses.read_text().splitlines() if l.strip() and not l.strip().startswith("#") and len(l.split()) >= 6)
    r = uc.dev_ask("tour|%d" % n, 300)
    out = (root / a.out).resolve()
    if out != (root / "Logs/tour").resolve():
        out.mkdir(parents=True, exist_ok=True)
        for f in (root / "Logs/tour").glob("*.png"): shutil.copy(f, out / f.name)
else:
    sys.exit("dev: unknown command; see --help")
print(r.rstrip()); print("dev %s: %.1fs" % (c, time.time() - t0))
sys.exit(0 if r.startswith("ok") else 1)
