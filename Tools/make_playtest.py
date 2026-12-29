#!/usr/bin/env python3
"""Make the double-clickable playtest build: Builds/GameAmazon/FragileCargoNet.app (macOS, Apple Silicon).

  python3 Tools/make_playtest.py            # bring scene + player up to date (Tools/buildcache.py; nothing runs if sources are unchanged), print the path
  python3 Tools/make_playtest.py --check    # then launch the .app from the shell: no flag (must reach the title) and -host (must start a server); ~25 s
  python3 Tools/make_playtest.py --windows  # UNVERIFIED Windows64 build (needs Unity's Windows module)
  python3 Tools/make_playtest.py --desert [--check] [--desert-scene]   # the DESERT player (Builds/GameDesert/FragileCargoDesert.app), stamped the same v<sha> <date>; --desert-scene reruns RunDesert first (minutes)
  python3 Tools/make_playtest.py --zip      # also ditto the .app to Builds/GameAmazon/FragileCargoNet-mac.zip for sending to a friend

The .app is a development player: no flags = title screen (Host / Join by IP / Graphics / Quit). Windows and Steam are UNVERIFIED here (see Docs/reference/PLAYTEST.md).
A copy sent to another Mac is quarantined by Gatekeeper (unsigned): right-click -> Open once, or `xattr -cr FragileCargoNet.app`.
"""
import argparse
import re
import shutil
import tempfile
import os
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "Tools"))
import buildcache  # noqa: E402

APP = ROOT / "Builds" / "GameAmazon" / "FragileCargoNet.app"
EXE = APP / "Contents" / "MacOS" / "Fragile Cargo"
CHECK_DIR = ROOT / "Logs" / "playtest_check"
PORT = 7893  # unusual on purpose: the check must not collide with a running game or another agent's smoke run


BUILDINFO = ROOT / "Assets/_Project/Scripts/Core/Build/BuildInfo.cs"
STAMP_RE = re.compile(r"(// STAMP-BEGIN\n).*?(        // STAMP-END)", re.S)


def stamp(hash_, date):
    """Rewrite the BuildInfo stamp lines (git short hash + date); returns the original text for restore."""
    orig = BUILDINFO.read_text()
    body = '        public const string Hash = "%s";\n        public const string Date = "%s";\n' % (hash_, date)
    BUILDINFO.write_text(STAMP_RE.sub(lambda m: m.group(1) + body + m.group(2), orig))
    return orig


README = """FRAGILE CARGO - playtest build {label}
(development build, unsigned; Apple Silicon Mac)

START
  Unzip, then right-click FragileCargoNet.app -> Open (first time only), or run: xattr -cr FragileCargoNet.app
  The title screen shows the version ({label}) at the bottom.

HOST A GAME (same network)
  Title -> Host game. The lobby shows your address (LAN IP, UDP port 7770; friends outside your network need that port forwarded). Start when ready.
JOIN A GAME
  Title -> Join game -> type the host's address (192.168.1.20 or host:port) -> Enter. Esc goes back.
STEAM (UNVERIFIED, needs Steam running): launch with -steam; the menu then says Host via Steam / Join via Steam (join address = host SteamID64).

CONTROLS
  WASD move/drive, Space jump/handbrake, E enter/exit the minibus (hold near a piece = pick up), C cameras, mouse wheel zoom,
  H horn, G flop, I inventory, B carry/build mode (1-6 pick item, Z/X turn, LMB place), M map, Backspace right the car (hold = unstick),
  Tab all controls, Esc pause, F10 mute.
GOAL
  One drives, the others ride. Haul the crate to the Village; cross the broken gorge however you like (planks, ramp, speed).
  Tell us: does the car feel good, is placing a plank fun or fiddly, did the crate feel in danger, where did you get stuck?
"""


def git(*a):
    return subprocess.check_output(["git", "-C", str(ROOT)] + list(a), text=True).strip()


DESERT_APP = ROOT / "Builds" / "GameDesert" / "FragileCargoDesert.app"
STAMP_LOG_RE = re.compile(r"\[Title\] version stamp (v\S*)( \S+)?")


def title_stamp_problems(log):
    """The title footer is logged by TitleScreen ('[Title] version stamp vX'). A playtest player must carry the git hash, never 'vdev'."""
    m = STAMP_LOG_RE.search(log)
    if not m:
        return ["title never logged its version stamp (did it reach the title?)"]
    if m.group(1) == "vdev":
        return ["title would show 'vdev': the player was built without the stamp (build via make_playtest.py)"]
    return []


def launch(args, seconds, until=None):
    """Run the player for `seconds`, then kill it. Returns the log text."""
    log = CHECK_DIR / ("player_%s.log" % ("host" if "-host" in args else "title"))
    proc = subprocess.Popen([str(EXE), "-screen-width", "960", "-screen-height", "540", "-screen-fullscreen", "0", "-logFile", str(log)] + args,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    end = time.time() + seconds
    while time.time() < end and not (until and until(log)):  # a loaded machine needs 20-30 s to load the desert scene: stop as soon as the evidence is there
        time.sleep(1)
    alive = proc.poll() is None
    proc.terminate()
    try:
        proc.wait(10)
    except subprocess.TimeoutExpired:
        proc.kill()
    return alive, log.read_text(errors="replace") if log.exists() else ""


def check(desert=False):
    global EXE, CHECK_DIR
    if desert:
        EXE = DESERT_APP / "Contents" / "MacOS" / "Fragile Cargo"
        CHECK_DIR = ROOT / "Logs" / "playtest_check_desert"
    CHECK_DIR.mkdir(parents=True, exist_ok=True)
    for f in CHECK_DIR.glob("*.png"):
        f.unlink()
    problems = []
    alive, log = launch(["-shots", str(CHECK_DIR), "-shotinterval", "4", "-port", str(PORT + (1 if desert else 0))] + (["-screen-width", "1920", "-screen-height", "1080", "-shotsize", "1920x1080"] if desert else []), 60 if desert else 25, until=lambda log: bool(list(CHECK_DIR.glob("*.png"))))
    shots = sorted(CHECK_DIR.glob("*.png"))
    if not alive:
        problems.append("no-flag launch exited early (see %s)" % (CHECK_DIR / "player_title.log"))
    if not shots:
        problems.append("no-flag launch produced no screenshot")
    else:
        print("title screenshot: %s (look at it: it must show the FRAGILE CARGO menu)" % shots[-1])
    problems += title_stamp_problems(log)
    if "NetSession: no NetworkManager" in log:
        problems.append("no NetworkManager in the scene (rebuild the scene)")
    alive, log = launch(["-host", "-port", str(PORT + (1 if desert else 0))], 40 if desert else 10, until=lambda log: "server is started" in log.read_text(errors="replace").lower() if log.exists() else False)
    if not alive:
        problems.append("-host launch exited early (see %s)" % (CHECK_DIR / "player_host.log"))
    if "Server is started" not in log and "Local server is started" not in log and "server is started" not in log.lower():
        problems.append("-host did not log a started server")
    return problems


def main_desert(args):
    t = time.time()
    sha, day = git("rev-parse", "--short", "HEAD"), time.strftime("%Y-%m-%d")
    scene = ROOT / "Assets/_Project/Scenes/Game_Desert.unity"
    if args.check_only:
        problems = check(desert=True)
        for p in problems:
            print("CHECK FAIL:", p)
        return 1 if problems else 0
    if args.desert_scene or not scene.exists():
        if buildcache._run("GameSceneBuilder.RunDesert", "desert-scene-build.log") != 0:
            print("FAILED: RunDesert (see Logs/desert-scene-build.log)")
            return 1
    # a corrupt tuning asset would ship a player with null gate configs (the scene build once wrote m_Script fileID 0): refuse to build the player on it
    cfg = ROOT / "Assets/_Project/ScriptableObjects/Level/SlapstickConfig.asset"
    if cfg.exists() and "m_Script: {fileID: 0" in cfg.read_text():
        print("FAILED: SlapstickConfig.asset has a null m_Script (scene build corrupted it): run `git checkout -- %s` and build again" % cfg.relative_to(ROOT))
        return 1
    orig = stamp(sha, day)
    try:
        rc = buildcache._run("GameSceneBuilder.BuildPlayerDesert", "desert-player-build.log")
    finally:
        BUILDINFO.write_text(orig)
    if rc != 0 or not DESERT_APP.exists():
        print("FAILED: desert player build (see Logs/desert-player-build.log)")
        return 1
    os.chmod(DESERT_APP / "Contents" / "MacOS" / "Fragile Cargo", 0o755)
    print("desert player: %s v%s %s (%.0f s)" % (DESERT_APP, sha, day, time.time() - t))
    if args.check:
        problems = check(desert=True)
        for p in problems:
            print("CHECK FAIL:", p)
        if problems:
            return 1
        print("check: OK (desert title carries the stamp, -host starts a server)")
    return 0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--desert", action="store_true", help="build/check the desert player (stamped like the Amazon one)")
    ap.add_argument("--check-only", action="store_true", help="with --desert: skip the build, just launch-check the existing player")
    ap.add_argument("--desert-scene", action="store_true", help="with --desert: rerun GameSceneBuilder.RunDesert first (minutes)")
    ap.add_argument("--zip", action="store_true")
    ap.add_argument("--windows", action="store_true", help="UNVERIFIED: build Builds/GameAmazonWin (needs Unity's Windows module; not installed here)")
    args = ap.parse_args()
    t = time.time()
    if args.desert:
        return main_desert(args)
    label = "%s %s" % (git("rev-parse", "--short", "HEAD"), time.strftime("%Y-%m-%d"))
    orig = stamp(git("rev-parse", "--short", "HEAD"), time.strftime("%Y-%m-%d"))
    marker = ROOT / "Logs" / "playtest_stamp.txt"
    if not marker.exists() or marker.read_text() != label:  # new commit/day: the player must be rebuilt to carry the new stamp
        d = buildcache._load()
        d.pop("player", None)
        d.pop("rest", None)
        d.pop("data", None)
        buildcache._save(d)
    try:
        rc = buildcache.build()
    finally:
        BUILDINFO.write_text(orig)
    if rc == 0:
        marker.parent.mkdir(exist_ok=True)
        marker.write_text(label)
    if rc != 0:
        print("FAILED: player build (see Logs/player-build.log)")
        return 1
    if args.windows:
        orig = stamp(git("rev-parse", "--short", "HEAD"), time.strftime("%Y-%m-%d"))
        try:
            wrc = buildcache._run("WindowsBuild.Run", "windows-build.log")
        finally:
            BUILDINFO.write_text(orig)
        print("windows build (UNVERIFIED): exit %d -> Builds/GameAmazonWin (see Logs/windows-build.log)" % wrc)
    if not EXE.exists():
        print("FAILED: %s missing" % EXE)
        return 1
    os.chmod(EXE, 0o755)
    print("player: %s (%.0f s)" % (APP, time.time() - t))
    if args.check:
        problems = check()
        for p in problems:
            print("CHECK FAIL:", p)
        if problems:
            return 1
        print("check: OK (no flag reaches the title, -host starts a server)")
    if args.zip:
        src = (ROOT / "Assets/_Project/Scripts/Editor/Build/ReleaseBuild.cs").read_text()
        assert "BuildOptions.Development" not in src.replace("Development)", ""), "release profile must not be Development"
        orig = stamp(git("rev-parse", "--short", "HEAD"), time.strftime("%Y-%m-%d"))
        try:
            rrc = buildcache._run("ReleaseBuild.Run", "release-build.log")
        finally:
            BUILDINFO.write_text(orig)
        rel = ROOT / "Builds" / "Release" / "FragileCargoNet.app"
        if rrc != 0 or not rel.exists():
            print("FAILED: release build (see Logs/release-build.log)")
            return 1
        print("release (non-Development) player: %s" % rel)
        out = APP.parent / "FragileCargoNet-mac.zip"
        with tempfile.TemporaryDirectory() as tmp:
            pkg = Path(tmp) / "FragileCargo-playtest"
            pkg.mkdir()
            subprocess.check_call(["ditto", str(rel), str(pkg / APP.name)])
            (pkg / "README.txt").write_text(README.format(label=label))
            subprocess.check_call(["ditto", "-c", "-k", "--keepParent", str(pkg), str(out)])
        print("zip: %s (%.0f MB)" % (out, out.stat().st_size / 1e6))
    print("Double-click %s, or: open '%s'" % (APP.name, APP))
    return 0


if __name__ == "__main__":
    sys.exit(main())
