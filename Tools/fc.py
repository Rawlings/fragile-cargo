#!/usr/bin/env python3
"""One front door for agent loops. Every verb prints a short verdict and writes Logs/last/<verb>.json (exit code, seconds, output tail),
so an agent reads the verdict, not logs.

  fc.py check [--changed]  doclint + fast.py (compile + pure tests, seconds). --changed adds the Unity lanes only when lanes.json says the
                           changed paths (git diff vs HEAD) touch them: scene/player inputs -> go.py, engine inputs -> unity_test.py
  fc.py go [args]          Tools/go.py (<= 60 s: build-if-changed + tour + Critical tests)
  fc.py test [args]        Tools/unity_test.py
  fc.py look|net|tour ..   Tools/look.py | net_smoke.py | tour.py with the remaining args
  fc.py lint               Tools/doclint.py
  (check also runs Tools/tri_budget.py: fails only for NEW over-budget Own_* FBX without LOD1; allowlist Tools/tri_budget_allowlist.txt)
  fc.py prune [--apply]    Logs/ entries older than 7 days, Builds/*.zip (dry run unless --apply)
  fc.py ws [args]          Tools/agent_ws.py (worktree | clone | status | audit)
  fc.py status [--noise]   git status split into YOUR edits vs builder-owned noise (lanes.json builder_owned); --noise lists the noise
  fc.py reset-noise        git checkout only the builder-owned noise (the next build regenerates it)
  fc.py doctor             Unity version/install, Library, resident Editor, git-lfs, disk, clones
"""
import json, os, shutil, subprocess, sys, time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TOOLS = os.path.join(ROOT, "Tools")
LAST = os.path.join(ROOT, "Logs", "last")
sys.path.insert(0, TOOLS)


def run(verb, cmd):
    t = time.time()
    r = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True)
    out = (r.stdout + r.stderr).strip()
    secs = time.time() - t
    os.makedirs(LAST, exist_ok=True)
    with open(os.path.join(LAST, verb + ".json"), "w") as f:
        json.dump({"verb": verb, "cmd": cmd, "exit": r.returncode, "seconds": round(secs, 1), "tail": out.splitlines()[-40:]}, f, indent=1)
    tail = out.splitlines()[-5:]
    print("%s %s (%.1f s, exit %d)" % ("ok  " if r.returncode == 0 else "FAIL", verb, secs, r.returncode))
    print("\n".join("  " + l for l in tail))
    return r.returncode


def changed_paths():
    out = subprocess.run(["git", "diff", "--name-only", "HEAD"], cwd=ROOT, capture_output=True, text=True).stdout.split()
    out += subprocess.run(["git", "ls-files", "--others", "--exclude-standard"], cwd=ROOT, capture_output=True, text=True).stdout.split()
    return [p for p in out if not p.endswith(".meta")]


def under(path, prefixes):
    return any(path == p or path.startswith(p.rstrip("/") + "/") for p in prefixes)


def check(args):
    rc = run("lint", [sys.executable, "Tools/doclint.py"])
    rc |= run("tribudget", [sys.executable, "Tools/tri_budget.py"])
    rc |= run("cachetest", [sys.executable, "Tools/test_buildcache.py"])
    rc |= run("perfgate", [sys.executable, "Tools/test_perf_gate.py"])
    rc |= run("fast", [sys.executable, "Tools/fast.py"])
    if rc == 0 and "--changed" in args:
        import json as _j2
        import buildcache as b
        ch = changed_paths()
        scene = [p for p in ch if under(p, b.SCENE_INPUTS)]
        engine = [p for p in ch if under(p, b.ENGINE_INPUTS)]
        print("changed: %d files; scene/player inputs %d; engine inputs %d" % (len(ch), len(scene), len(engine)))
        if scene:
            rc |= run("go", [sys.executable, "Tools/go.py"])
        elif engine:
            rc |= run("test", [sys.executable, "Tools/unity_test.py"])
        else:
            print("skip Unity lanes: nothing in lanes.json inputs changed")
        lg = b.LANES.get("level_gate") if hasattr(b, "LANES") else None
        if lg is None:
            import json as _j
            lg = _j.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "lanes.json"))).get("level_gate")
        if lg:
            P = "Assets/_Project/"
            lvl = [p for p in ch if any(p.startswith(P + q) for q in lg["paths"])]
            if lvl:
                print("level gate: %d level files changed; running %s" % (len(lvl), ", ".join(lg["tests"])))
                rc |= run("levelgate", [sys.executable, "Tools/unity_test.py", "--filter", ";".join(lg["tests"])])   # one Unity start-up for all the classes
        pg = _j2.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "lanes.json"))).get("physics_gate")
        if pg:
            P = "Assets/_Project/"
            phy = [p for p in ch if any(p.startswith(P + q) for q in pg["paths"])]
            if phy:
                print("editmode-physics: %d files changed; running %s" % (len(phy), ", ".join(pg["tests"])))
                rc |= run("physics", [sys.executable, "Tools/unity_test.py", "--filter", ";".join(pg["tests"])])
                if pg.get("tests2"):  # CrawlerTests ahead of DesertChallengeDriveTests in one Unity run pushes Chasm_KickerJump(11) over its (noisy) crate-loss bound: separate invocation
                    rc |= run("physics2", [sys.executable, "Tools/unity_test.py", "--filter", ";".join(pg["tests2"])])
        cg = _j2.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "lanes.json"))).get("chasm_gate")
        if cg:
            P = "Assets/_Project/"
            des = [p for p in ch if any(p.startswith(P + q) for q in cg["paths"])]
            if des:
                player = os.path.join(ROOT, "Builds/GameDesert")
                if not os.path.isdir(player):
                    print("chasm gate: SKIPPED (no Builds/GameDesert; build it: python3 Tools/make_playtest.py --desert --desert-scene)")
                else:
                    print("chasm gate: %d desert files changed; running chasm_speed on the EXISTING Builds/GameDesert (rebuild it first if the sources changed)" % len(des))
                    for i, c in enumerate(cg["cruises"]):   # one run per command: each ~52 s (<= 60 s rule)
                        rc |= run("chasm%s" % c, [sys.executable, "Tools/chasm_speed.py", "--cruise", str(c), "--max-body", str(cg.get("max_body", 4000)), "--port", str(7940 + 10 * i)])
    return rc


def prune(args):
    apply = "--apply" in args
    cutoff = time.time() - 7 * 86400
    victims = []
    logs = os.path.join(ROOT, "Logs")
    if os.path.isdir(logs):
        victims += [os.path.join(logs, n) for n in os.listdir(logs) if n not in ("last",) and os.path.getmtime(os.path.join(logs, n)) < cutoff]
    builds = os.path.join(ROOT, "Builds")
    if os.path.isdir(builds):
        victims += [os.path.join(builds, n) for n in os.listdir(builds) if n.endswith(".zip")]
    total = 0
    for v in victims:
        size = int(subprocess.run(["du", "-sk", v], capture_output=True, text=True).stdout.split()[0] or 0) * 1024
        total += size
        print("%s %6.0f MB  %s" % ("delete" if apply else "would delete", size / 1e6, os.path.relpath(v, ROOT)))
        if apply:
            shutil.rmtree(v) if os.path.isdir(v) else os.remove(v)
    print("%s %.0f MB in %d entries%s" % ("freed" if apply else "reclaimable", total / 1e6, len(victims), "" if apply else " (re-run with --apply)"))
    return 0


def status(args):
    import buildcache as b
    owned = tuple(json.load(open(os.path.join(TOOLS, "lanes.json")))["builder_owned"])
    rows = subprocess.run(["git", "status", "--short"], cwd=ROOT, capture_output=True, text=True).stdout.splitlines()
    mine, noise = [], []
    for r in rows:
        path = r[3:].split(" -> ")[-1]
        base = path[:-5] if path.endswith(".meta") else path
        (noise if (r[0] in " M?" and base.startswith(owned)) else mine).append(r)
    print("\n".join(mine) or "(no edits of yours)")
    print("-- %d builder-owned noise file(s) hidden%s" % (len(noise), "" if noise else ""))
    if "--noise" in args:
        print("\n".join(noise))
    return 0


def reset_noise(args):
    owned = tuple(json.load(open(os.path.join(TOOLS, "lanes.json")))["builder_owned"])
    rows = subprocess.run(["git", "status", "--short"], cwd=ROOT, capture_output=True, text=True).stdout.splitlines()
    paths = [r[3:] for r in rows if r[0] == " " and r[1] == "M" and (r[3:][:-5] if r[3:].endswith(".meta") else r[3:]).startswith(owned)]
    if paths:
        subprocess.run(["git", "checkout", "--"] + paths, cwd=ROOT, check=True)
    print("restored %d builder-owned file(s)" % len(paths))
    return 0


def doctor(args):
    import unity_common as uc
    ok = True

    def line(name, good, detail):
        nonlocal ok
        ok &= bool(good)
        print("%-4s %-16s %s" % ("ok" if good else "FAIL", name, detail))
    try:
        v = uc.project_version()
        exe = uc.find_unity() if hasattr(uc, "find_unity") else None
        line("unity", True, "%s %s" % (v, exe or ""))
    except Exception as e:
        line("unity", False, str(e))
    line("Library", os.path.isdir(os.path.join(ROOT, "Library")), "imported" if os.path.isdir(os.path.join(ROOT, "Library")) else "missing: first run imports (minutes)")
    try:
        line("resident editor", True, "running" if uc.dev_alive() else "not running (dev.py --serve starts it)")
    except Exception:
        line("resident editor", True, "unknown")
    lfs = subprocess.run(["git", "lfs", "version"], capture_output=True, text=True)
    line("git-lfs", lfs.returncode == 0, lfs.stdout.strip()[:40])
    free = shutil.disk_usage(ROOT).free / 1e9
    line("disk", free > 30, "%.0f GB free" % free)
    line("thirdparty", os.path.isdir(os.path.join(ROOT, "Assets", "ThirdParty")), "Assets/ThirdParty (python3 Tools/setup.py if missing)")
    st = subprocess.run([sys.executable, "Tools/agent_ws.py", "status"], cwd=ROOT, capture_output=True, text=True).stdout.splitlines()
    print("     " + (st[0] if st else "workspaces: unknown"))
    return 0 if ok else 1


PASS = {"go": "go.py", "test": "unity_test.py", "look": "look.py", "net": "net_smoke.py", "tour": "tour.py", "lint": "doclint.py"}


def main():
    a = sys.argv[1:]
    if not a or a[0] in ("-h", "--help"):
        print(__doc__); return 2
    verb, rest = a[0], a[1:]
    if verb == "check": return check(rest)
    if verb == "prune": return prune(rest)
    if verb == "doctor": return doctor(rest)
    if verb == "status": return status(rest)
    if verb == "reset-noise": return reset_noise(rest)
    if verb == "ws": return subprocess.run([sys.executable, "Tools/agent_ws.py"] + rest, cwd=ROOT).returncode
    if verb in PASS: return run(verb, [sys.executable, "Tools/" + PASS[verb]] + rest)
    print(__doc__); return 2


sys.exit(main())
