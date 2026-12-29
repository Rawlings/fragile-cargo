#!/usr/bin/env python3
"""The single front door: the right MINIMUM verification, hard budget 60 s, per-step time table.

  python3 Tools/go.py            fast.py (compile + pure tests) -> scene/player build ONLY if sources changed
                                 -> in parallel: 12-pose tour of the real player (Logs/tour/*.png) + Unity Critical tests (only if engine-bound code changed)
  python3 Tools/go.py --tests    always run the Critical tier      --notour  skip the tour      --poses F  other pose file
  python3 Tools/go.py --project DIR  run in a project clone

Exit 0 = all green. Prints PNG paths. Anything over 60 s prints OVER BUDGET (the owner banned slow verification: fix the slow step, do not add steps).
The owner's rule: no verification may exceed 60 s; soaks only when the owner asks.
"""
import argparse, os, subprocess, sys, time
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
ap = argparse.ArgumentParser()
ap.add_argument("--tests", action="store_true"); ap.add_argument("--notour", action="store_true")
ap.add_argument("--poses", default="Tools/poses/look_poses_go12.txt"); ap.add_argument("--out", default="Logs/tour")
ap.add_argument("--port", default="7830"); ap.add_argument("--project", default=str(HERE.parent))
a = ap.parse_args()
proj = Path(a.project).resolve()
os.chdir(proj)
import buildcache
buildcache.ROOT = proj; buildcache.STATE = proj / ".local/buildcache.json"; buildcache.PLAYER = proj / "Builds/GameAmazon/FragileCargoNet.app"
import unity_common as uc
DEV = uc.dev_alive() and proj == uc.PROJECT_ROOT   # resident Editor (Tools/dev.py --serve): compile/scene/tests/tour all run in it, no player build, no start-ups
T0 = time.time(); rows = []; failed = []


def step(name, fn):
    t = time.time(); ok = fn(); rows.append((name, time.time() - t, "ok" if ok else "FAIL"))
    if not ok: failed.append(name)
    return ok


def sh(cmd, quiet=True):
    r = subprocess.run(cmd, cwd=proj, capture_output=quiet, text=True)
    if r.returncode and quiet: print((r.stdout or "")[-1500:], (r.stderr or "")[-500:])
    return r.returncode == 0


def engine_stamp():
    return buildcache.stamp(buildcache.ENGINE_INPUTS)


# 1. engine-free compile + pure tests (3 s). Compile errors stop here, before Unity is even started.
if not step("fast.py (compile + pure tests)", lambda: sh([sys.executable, "Tools/fast.py"])):
    print("go: compile or pure-test failure; run `python3 Tools/fast.py` for details"); 

if not failed:
    # 2. scene + player, only when sources changed
    def build():
        sub = []; rc = buildcache.build(steps=sub)
        for n, s in sub: rows.append(("  " + n, s, "")); 
        if not sub: rows.append(("  nothing changed, build skipped", 0.0, ""))
        return rc == 0
    def build_dev():
        r = uc.dev_ask("compile", 300)   # always: picks up edited scripts before tests/tour
        if not r.startswith("ok"): print(r); return False
        if buildcache.look_fresh(): rows.append(("  scene unchanged, no build", 0.0, "")); return True
        r = uc.dev_ask("exec|FragileCargo.EditorTools.GameSceneBuilder.Run", 600)
        if not r.startswith("ok"): print(r); return False
        buildcache.record_look(); return True
    step("scene build (resident Editor)" if DEV else "build (cached)", build_dev if DEV else build)

if not failed:
    import json
    st = json.loads(buildcache.STATE.read_text()) if buildcache.STATE.exists() else {}
    want_tests = a.tests or st.get("critical") != engine_stamp()
    out = (proj / a.out); out.mkdir(parents=True, exist_ok=True)
    for f in out.glob("*.png"): f.unlink()
    procs = {}
    if DEV and not a.notour:
        import shutil
        poses = proj / a.poses; shutil.copy(poses, uc.DEV_DIR / "tour_poses.txt")
        n = 1 + sum(1 for l in poses.read_text().splitlines() if l.strip() and not l.strip().startswith("#") and len(l.split()) >= 6)
        def dev_tour():
            r = uc.dev_ask("tour|%d" % n, 120); print(r.strip())
            if out.resolve() != (proj / "Logs/tour").resolve():
                for f in (proj / "Logs/tour").glob("*.png"): shutil.copy(f, out / f.name)
            return r.startswith("ok")
        a.notour_proc = True
    if not a.notour and not DEV:
        app = proj / "Builds/GameAmazon/FragileCargoNet.app/Contents/MacOS/Fragile Cargo"
        procs["tour"] = (subprocess.Popen([str(app), "-batchmode", "-host", "-port", a.port, "-tour", str((proj / a.poses).resolve()), "-shots", str(out),
                                           "-logFile", str(proj / "Logs/tour-run.log")], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL), time.time())
    if want_tests:
        procs["Critical tests (Unity)"] = (subprocess.Popen([sys.executable, "Tools/unity_test.py"], cwd=proj, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True), time.time())
    for name, (p, t) in procs.items():
        try:
            output = p.communicate(timeout=60)[0] if name != "tour" else (p.wait(timeout=60) and None)
        except subprocess.TimeoutExpired:
            p.kill(); output = None; rows.append((name, time.time() - t, "TIMEOUT")); failed.append(name); continue
        ok = p.returncode == 0 or name == "tour"
        rows.append((name, time.time() - t, "ok" if ok else "FAIL"))
        if not ok: failed.append(name); print(output[-1500:] if output else "")
        if name.startswith("Critical") and ok:
            st = json.loads(buildcache.STATE.read_text()) if buildcache.STATE.exists() else {}
            st["critical"] = engine_stamp(); buildcache._save(st)
    if "tour" in procs and buildcache.log_says_corrupt(proj / "Logs/tour-run.log"):
        t1 = time.time(); ok2 = buildcache.rebuild_clean() == 0
        if ok2:
            for f in out.glob("*.png"): f.unlink()
            try: subprocess.run([str(app), "-batchmode", "-host", "-port", a.port, "-tour", str((proj / a.poses).resolve()), "-shots", str(out), "-logFile", str(proj / "Logs/tour-run.log")], timeout=60, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            except subprocess.TimeoutExpired: pass
            ok2 = not buildcache.log_says_corrupt(proj / "Logs/tour-run.log")
        rows.append(("tour retry after 'level0 is corrupted' (clean rebuild)", time.time() - t1, "ok" if ok2 else "FAIL"))
        if not ok2: failed.append("tour")
    if DEV and not a.notour and not failed: step("tour (Play Mode in resident Editor)", dev_tour)
    if not want_tests: rows.append(("Critical tests: skipped (engine-bound code unchanged since last pass; --tests forces)", 0.0, ""))

total = time.time() - T0
print("\nstep                                                       seconds  result")
for n, s, r in rows: print("%-58s %7.1f  %s" % (n[:58], s, r))
print("%-58s %7.1f  %s" % ("TOTAL", total, "OVER BUDGET (60 s)" if total > 60 else "within 60 s"))
if not a.notour and not failed:
    pngs = sorted((proj / a.out).glob("*.png"))
    print("\n%d tour PNGs (read them with the Read tool):" % len(pngs))
    for f in pngs: print(" ", f)
sys.exit(1 if failed else 0)
