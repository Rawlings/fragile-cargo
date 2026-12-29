#!/usr/bin/env python3
"""Hash-based build cache for the scene (GameSceneBuilder.Run) and the dev player. Used by go.py, tour.py, look.py, net_smoke.py.

  scene inputs  = Assets/_Project/{Art,ScriptableObjects,Scripts/{Editor,Core,VehiclePhysics,CargoSystem,FieldBuilding}} + ProjectSettings + manifest
  player inputs = everything under Assets/_Project except Scripts/Tests (so also Game/Networking/UI scripts and the generated scene/prefabs)
Stamps (path, size, mtime; .meta ignored) are recorded AFTER a successful build, so the builder's own output never looks like an edit.
  scene changed          -> scene build + player build, one Unity start-up
  only Game/UI code      -> DLL swap into the existing player, ~2 s (Tools/scriptswap.py; any doubt falls back to the full player build)
  other Net/Core code    -> plain player build ~20 s (needs FishNet IL weaving, only Unity can do it)
  nothing changed        -> nothing runs
"""
import hashlib, json, os, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
STATE = ROOT / ".local" / "buildcache.json"
PLAYER = ROOT / "Builds/GameAmazon/FragileCargoNet.app"
P = "Assets/_Project/"
_LANES = json.loads((Path(__file__).resolve().parent / "lanes.json").read_text())


def lane_paths(key):
    """Paths for a lane from Tools/lanes.json: plain entries are under Assets/_Project/, '@' entries are repo-root relative."""
    return [e[1:] if e.startswith("@") else (P + e).rstrip("/") for e in _LANES[key]]


SCENE_INPUTS = lane_paths("scene_inputs")
SCENE_SKIP = tuple(lane_paths("scene_skip"))  # see lanes.json: Desert sources do not feed the cached (Amazon) scene
PLAYER_INPUTS = lane_paths("player_inputs")
PLAYER_SKIP = tuple(lane_paths("player_skip"))
SWAP_SKIP = tuple(lane_paths("swap_skip"))  # everything a DLL swap of Game/UI cannot cover
DATA_SKIP = tuple(lane_paths("data_skip"))  # scene, prefabs, art, SOs: what a scripts-only rebuild cannot refresh
ENGINE_INPUTS = lane_paths("engine_inputs")
NOISE = tuple(_LANES["noise_files"])  # rewritten by every Unity test run / editor start


def stamp(inputs, skip=()):
    h = hashlib.sha1()
    for top in inputs:
        full = ROOT / top
        files = [full] if full.is_file() else (sorted(p for p in full.rglob("*") if p.is_file()) if full.exists() else [])
        for f in files:
            rel = str(f.relative_to(ROOT))
            if rel.endswith(".meta") or rel.startswith(skip) or "/Tests/" in rel or rel.endswith(NOISE):
                continue
            st = f.stat()
            h.update(("%s %d %d\n" % (rel, st.st_size, st.st_mtime_ns // 1000000)).encode())
    return h.hexdigest()


def _load():
    try:
        return json.loads(STATE.read_text())
    except Exception:
        return {}


def _save(d):
    STATE.parent.mkdir(exist_ok=True)
    STATE.write_text(json.dumps(d))


def scene_fresh():
    if not all((ROOT / f).exists() for f in _LANES["sentinels"]):  # a stamp alone must not hide deleted generated outputs (lanes.json sentinels)
        return False
    return _load().get("scene") == stamp(SCENE_INPUTS, SCENE_SKIP)


def player_fresh():
    return PLAYER.exists() and _load().get("player") == stamp(PLAYER_INPUTS, PLAYER_SKIP) and scene_fresh()


def unity_exe():
    ver = (ROOT / "ProjectSettings/ProjectVersion.txt").read_text().split("m_EditorVersion:")[1].split()[0]
    return "/Applications/Unity/Hub/Editor/%s/Unity.app/Contents/MacOS/Unity" % ver


def _run(method, log, extra=()):
    c = [unity_exe(), "-batchmode", "-nographics", "-quit", "-projectPath", str(ROOT), "-executeMethod", "FragileCargo.EditorTools." + method,
         "-logFile", str(ROOT / "Logs" / log)] + list(extra)
    (ROOT / "Logs").mkdir(exist_ok=True)
    rc = subprocess.run(c).returncode
    if rc != 0:
        for line in guard_lines(_read(ROOT / "Logs" / log)):
            print(line)
    return rc


GUARD_TAG = "ATMOSPHERE GUARD FAILED"


def guard_lines(text):
    """Lines of a Unity log that report the Atmosphere.mat / level mismatch (printed so a failed player build says why)."""
    return [l.strip() for l in text.splitlines() if GUARD_TAG in l]


def _read(path):
    try:
        return Path(path).read_text(errors="replace")
    except OSError:
        return ""


_awake = None


def keep_awake():
    """The unattended Mac drops into a DarkWake thermal sleep (~16 min) mid-build: a 1 min build then takes 17. Hold a full wake
    (turns the display on) for as long as this tool runs. FC_NO_CAFFEINATE=1 opts out."""
    global _awake
    if _awake or sys.platform != "darwin" or os.environ.get("FC_NO_CAFFEINATE"):
        return
    try:
        _awake = subprocess.Popen(["caffeinate", "-disu", "-w", str(os.getpid())], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    except OSError:
        pass


def build(root=None, steps=None):
    """Bring scene + player up to date. Returns 0 on success. steps (optional list) receives (name, seconds) rows."""
    rows = steps if steps is not None else []
    need_scene = not scene_fresh()
    need_player = need_scene or not player_fresh()
    if not need_player:
        return 0
    keep_awake()
    t, awake = time.time(), time.monotonic()
    if not need_scene and _try_swap(rows):
        return 0
    if need_scene:
        rc = _run("FastPipeline.SceneAndPlayer", "player-build.log")
        rows.append(("scene+player build", time.time() - t))
    else:
        # Only Game/Networking/UI code changed: player only, no scene build (BuildScriptsOnly was tried: 110 s and failed, so a plain player build ~20-30 s).
        rc = _run("FastPipeline.Player", "player-build.log")
        rows.append(("player build", time.time() - t))
    asleep = (time.time() - t) - (time.monotonic() - awake)  # the monotonic clock stops while the Mac sleeps
    if asleep > 5:
        rows.append(("(of which the Mac was ASLEEP)", asleep))
    if rc != 0 or "Player build: Succeeded" not in (ROOT / "Logs/player-build.log").read_text(errors="replace"):
        return 1
    d = _load()
    d["scene"] = stamp(SCENE_INPUTS, SCENE_SKIP)
    d["player"] = stamp(PLAYER_INPUTS, PLAYER_SKIP)
    d["look"] = d["scene"]
    d["data"] = stamp(PLAYER_INPUTS, DATA_SKIP)
    d["rest"] = stamp(PLAYER_INPUTS, SWAP_SKIP)
    d["rio"] = _rio()
    _save(d)
    return 0


def _rio():
    import scriptswap
    return scriptswap.rio_stamp(ROOT)


def _try_swap(rows):
    """Only Game/UI code changed since the last player build: swap those two DLLs into the existing player (~2 s). False = do the full build."""
    if os.environ.get("FC_NO_SWAP"):
        return False
    d = _load()
    if not PLAYER.exists() or d.get("rest") != stamp(PLAYER_INPUTS, SWAP_SKIP) or d.get("rio") != _rio():
        return False
    import scriptswap
    t = time.time()
    why = scriptswap.swap(ROOT, PLAYER, unity_exe().replace("MacOS/Unity", "Resources/Scripting"))
    if why:
        print("buildcache: DLL swap declined (%s); full player build" % why)
        return False
    d["player"] = stamp(PLAYER_INPUTS, PLAYER_SKIP)
    _save(d)
    rows.append(("player DLL swap (Game/UI)", time.time() - t))
    return True


CORRUPT_MARKERS = ("is corrupted", "level0 is corrupt", "Failed to load 'level0'", "error occurred while loading '", "Data/level0'")


def log_says_corrupt(*paths):
    """True when a player log shows the flaky 'level0 is corrupted' load failure (seen ~3 builds in 4 in agent clones; not reproducible on demand)."""
    for p in paths:
        try:
            t = Path(p).read_text(errors="replace")
        except OSError:
            continue
        if any(m in t for m in CORRUPT_MARKERS):
            return True
    return False


def rebuild_clean(steps=None):
    """Discard the (possibly half-written) player and its cache stamps, then build again from scratch. Returns build()'s code."""
    import shutil
    print("buildcache: player failed to load (level0 corrupted); deleting it and rebuilding once")
    shutil.rmtree(PLAYER, ignore_errors=True)
    d = _load()
    for k in ("player", "data", "rest"):
        d.pop(k, None)
    _save(d)
    return build(steps=steps)


def look_fresh():
    """look.py: is the scene on disk the one built from the current scene inputs (by look.py or go.py)?"""
    d = _load()
    return d.get("look") == stamp(SCENE_INPUTS, SCENE_SKIP)


def record_look():
    d = _load()
    d["look"] = stamp(SCENE_INPUTS, SCENE_SKIP)
    d.pop("data", None)  # look.py rewrote scene/prefabs: a scripts-only player rebuild would ship stale data
    _save(d)


if __name__ == "__main__":
    t = time.time()
    rows = []
    rc = build(steps=rows)
    print("buildcache: %s in %.0f s %s" % ("OK" if rc == 0 else "FAILED", time.time() - t, rows))
    sys.exit(rc)
