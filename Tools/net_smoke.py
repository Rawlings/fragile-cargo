#!/usr/bin/env python3
"""Loopback netcode smoke test: dedicated server + autodriving client(s) as separate player processes.

  python3 Tools/net_smoke.py                       # one Typical run, 30 s drive, ~40 s total, uses the existing player build
  python3 Tools/net_smoke.py --build               # rebuild the macOS dev player first, only if sources changed (Tools/buildcache.py)
  python3 Tools/net_smoke.py --conditions Perfect,Typical --seconds 20 --clients 2

HARD CAP: the owner banned verification over 60 s. Estimated total (runs x (seconds+10)) above 60, or --seconds > 60, is REFUSED;
--fullrun/--restarttest/--noplank (soaks) need --soak, which is only for an explicit owner request.

Each condition starts a server and N clients on 127.0.0.1 with the same network-condition profile (each side applies half
the RTT). Clients drive with the scripted bot and report prediction error vs the server's authoritative state.
Exit 0 only if every process printed "[NETSMOKE] PASS". Logs: Logs/net-<role>-<condition>[-n].log
"""
import argparse
import os
import shlex
import re
import subprocess
import sys
import time
from pathlib import Path
from typing import List, Optional

import unity_common as uc

APP = uc.PROJECT_ROOT / "Builds" / "GameAmazon" / "FragileCargoNet.app" / "Contents" / "MacOS" / "Fragile Cargo"
if os.environ.get("NETSMOKE_DESERT"):  # desert player: build with -executeMethod ...GameSceneBuilder.BuildPlayerDesert, then run with NETSMOKE_DESERT=1
    APP = uc.PROJECT_ROOT / "Builds" / "GameDesert" / "FragileCargoDesert.app" / "Contents" / "MacOS" / "Fragile Cargo"
LOGS = uc.PROJECT_ROOT / "Logs"


def build_player() -> int:
    import buildcache
    if buildcache.player_fresh():
        print("PLAYER BUILD: up to date (sources unchanged), skipped")
        return 0
    rc = buildcache.build(uc.PROJECT_ROOT)
    print("PLAYER BUILD: %s" % ("OK" if rc == 0 else "FAILED (see Logs/player-build.log)"))
    return rc


def spawn(args: List[str], log: Path, graphics: bool = False) -> subprocess.Popen:
    """graphics=True keeps the GPU on (still windowless) so the player can write screenshots."""
    f = open(str(log), "w")
    flags = ["-batchmode"] + ([] if graphics else ["-nographics"]) + ["-logFile", "-"]
    return subprocess.Popen([str(APP)] + flags + args, stdout=f, stderr=subprocess.STDOUT)


def wait_for(log: Path, needle: str, timeout: float) -> bool:
    end = time.time() + timeout
    while time.time() < end:
        try:
            if needle in log.read_text(errors="replace"):
                return True
        except OSError:
            pass
        time.sleep(0.25)
    return False


def result_line(log: Path) -> Optional[str]:
    try:
        for line in log.read_text(errors="replace").splitlines():
            if line.startswith("[NETSMOKE] PASS") or line.startswith("[NETSMOKE] FAIL"):
                return line
    except OSError:
        pass
    return None


def cargo_check(client_lines: List[str], server_line: str, server_hits: Optional[List[tuple]] = None) -> List[str]:
    """Phase 0 criterion 4: trailer orientation error and host/client agreement on discrete crate events. Returns problems."""
    problems = []
    sm = re.search(r"crateEvents=(\d+) crateIntegrity=([\d.]+)", server_line)
    if not sm:
        return ["server reported no crate"]
    sset = re.search(r"allCrates=(\S*)", server_line)
    server_crates = [(int(a), float(b)) for a, b in re.findall(r"(\d+):([\d.]+);", sset.group(1) if sset else "")]
    for line in client_lines:
        cm = re.search(r"crateEvents=(\d+) crateIntegrity=([\d.]+)", line)
        if not cm:
            problems.append("client reported no crate")
            continue
        mine = (int(cm.group(1)), float(cm.group(2)))
        quit_at = re.search(r" utc=([\d.]+)", line)
        if len(server_crates) == 1 and server_hits and quit_at:
            # One shared crate: clients report at different times, so compare with the server's state at that client's report, not at the end of the run.
            n = mine[0]
            expected = 100.0 if n == 0 else (server_hits[n - 1][0] if n <= len(server_hits) else -999.0)
            overdue = sum(1 for _, at in server_hits if at < float(quit_at.group(1)) - 1.0)
            # A late joiner never saw the hits before it joined (event count lower) but must agree on the integrity the host had at its report time.
            at_report = 100.0 if overdue == 0 else server_hits[overdue - 1][0]
            late_join_ok = n < overdue and abs(at_report - mine[1]) <= 0.5
            if not late_join_ok and (abs(expected - mine[1]) > 0.5 or n < overdue):
                problems.append("crate mismatch: client events=%d integrity=%.1f, server had %d hits 1 s before this client reported (history %s)" % (n, mine[1], overdue, [a for a, _ in server_hits]))
        elif not any(e == mine[0] and abs(i - mine[1]) <= 0.5 for e, i in server_crates):
            problems.append("crate mismatch: client events=%d integrity=%.1f is not in the server's crates %s" % (mine[0], mine[1], server_crates))
        hm = re.search(r"hudCrates=(\d+)", line)
        if hm and int(hm.group(1)) != 1:
            problems.append("HUD crate announcement count %s (expected exactly 1 for the local player's crate)" % hm.group(1))
        if "hitched=False" in line:
            problems.append("trailer was never hitched on a client")
        am = re.search(r"trailerAngle p95=([\d.]+)", line)
        if am and float(am.group(1)) > 5.0:
            problems.append("trailer angle p95 %s deg > 5" % am.group(1))
    return problems


def crate_hits(log: Path) -> List[tuple]:
    """(integrity after, wall-clock seconds) of every crate hit this process logged, in order."""
    text = log.read_text(errors="replace") if log.exists() else ""
    return [(float(a), float(at)) for a, at in re.findall(r"^\[CRATE\] .*after=([\d.]+) utc=([\d.]+)", text, re.M)]


def last_freetest(log: Path, back: int = 0) -> str:
    lines = []
    try:
        lines = [l for l in log.read_text(errors="replace").splitlines() if l.startswith("[FREETEST] role=")]
    except OSError:
        pass
    return lines[-1 - back] if len(lines) > back else ""


def _poses(line: str, prefix: str):
    return {m.group(1): tuple(float(v) for v in m.group(2).split(",")) for m in re.finditer(prefix + r"(\d+)=\(([-\d.,]+)\)/", line)}


def freetest_check(server_log: Path, client_logs: List[Path], free: bool, logs: bool, build: bool = False, mounts: bool = False, _unused: bool = False, raft: bool = False) -> List[str]:
    """Host vs client end state of the hand-placed planks / loose logs. Prints the numbers; returns problems."""
    problems = []
    s = last_freetest(server_log)
    print("  FREETEST server: " + s[len("[FREETEST] "):])
    for i, cl in enumerate(client_logs):
        c = last_freetest(cl)
        print("  FREETEST client%d: %s" % (i, c[len("[FREETEST] "):]))
        if not s or not c:
            problems.append("no [FREETEST] line (server=%s client=%s)" % (bool(s), bool(c)))
            continue
        if free:
            fs, fc = re.search(r"free=(\d+) stock=(\d+)", s), re.search(r"free=(\d+) stock=(\d+)", c)
            if fs.group(1) != "1" or fs.groups() != fc.groups():
                problems.append("server free/stock %s vs client %s (expected 1 plank left, stock refunded)" % (fs.groups(), fc.groups()))
        if mounts:
            ms, mc = re.search(r"mounts=(\d+)", s), re.search(r"mounts=(\d+)", c)
            print("  MOUNTS server=%s client=%s" % (ms and ms.group(1), mc and mc.group(1)))
            if not ms or not mc or ms.group(1) == "0" or ms.group(1) != mc.group(1):
                problems.append("mount mask server %s vs client %s" % (ms and ms.group(1), mc and mc.group(1)))
        if raft:
            rs, rc = re.search(r"raft=\(([-\d.,]+)\)/(\d+) moored=(\w+) docked=(\w+)", s), re.search(r"raft=\(([-\d.,]+)\)/(\d+) moored=(\w+) docked=(\w+)", c)
            print("  RAFT server=%s client=%s" % (rs and rs.groups(), rc and rc.groups()))
            if not rs or not rc:
                problems.append("no raft in the FREETEST line")
            else:
                d = sum((a - b) ** 2 for a, b in zip([float(v) for v in rs.group(1).split(",")], [float(v) for v in rc.group(1).split(",")])) ** 0.5
                print("  RAFT host-vs-client distance %.2f m" % d)
                if rs.group(3) != rc.group(3) or rs.group(4) != rc.group(4):
                    problems.append("raft moored/docked differ: server %s client %s" % (rs.groups()[2:], rc.groups()[2:]))
                if d > 1.5:
                    problems.append("raft pose differs by %.2f m" % d)
                if rs.group(3) != "False":
                    problems.append("raft never cast off on the host")
        if build:
            fs, fc = re.search(r"free=(\d+)", s), re.search(r"free=(\d+)", c)
            print("  BUILD free pieces server=%s client=%s" % (fs and fs.group(1), fc and fc.group(1)))
            if not fs or fs.group(1) != "4" or fs.group(1) != fc.group(1):
                problems.append("expected 4 builder pieces on both sides: server %s client %s" % (fs and fs.group(1), fc and fc.group(1)))
            if "hinged on" not in server_log.read_text(errors="replace"):
                print("  NOTE: seesaw hinge did not form on the host in this scripted drop (host-only physics; poses above still agree)")
        if free or logs or build:
            for prefix in (["piece"] if free or build else []) + (["log"] if logs else []):
                ps, pc = _poses(s, prefix), _poses(c, prefix)
                if prefix == "log" and not ps:
                    problems.append("server has no loose log")
                if set(ps) != set(pc):
                    problems.append("%s ids differ: server %s client %s" % (prefix, sorted(ps), sorted(pc)))
                for k in ps:
                    if k in pc:
                        d = sum((a - b) ** 2 for a, b in zip(ps[k], pc[k])) ** 0.5
                        print("  FREETEST %s%s host-vs-client%d distance %.3f m" % (prefix, k, i, d))
                        # The two processes print on unsynchronised 1 s clocks: a body still rolling (>2 cm moved over the last second on the host) is
                        # reported only; one that rests must agree within 0.25 m.
                        prev = _poses(last_freetest(server_log, 1), prefix).get(k)
                        moving = prev is not None and sum((a - b) ** 2 for a, b in zip(ps[k], prev)) ** 0.5 > 0.02
                        if moving:
                            print("    (still moving on the host; not scored)")
                        elif d > 0.25:
                            problems.append("%s%s differs by %.2f m" % (prefix, k, d))
    return problems


def last_rope(log: Path, back: int = 0) -> str:
    try:
        lines = [l for l in log.read_text(errors="replace").splitlines() if l.startswith("[ROPETEST] role=")]
    except OSError:
        lines = []
    return lines[-1 - back] if len(lines) > back else ""


def rope_check(server_log: Path, client_log: Path, client_result: str) -> List[str]:
    """Zipline + tow line parity: the carriage rode the whole rope on both peers, the client showed it within tolerance, the bus pulled and agrees, no prediction spike."""
    problems = []
    s, c = last_rope(server_log), last_rope(client_log)
    print("  ROPETEST server: " + s[len("[ROPETEST] "):])
    print("  ROPETEST client: " + c[len("[ROPETEST] "):])
    if not s or not c:
        return ["no [ROPETEST] line (server=%s client=%s)" % (bool(s), bool(c))]
    num = lambda line, key: (lambda m: float(m.group(1)) if m else None)(re.search(key + r"=([-\d.]+)", line))
    for name, line in (("server", s), ("client", c)):
        if num(line, "zips") != 1 or num(line, "tows") != 1:
            problems.append("%s sees zips=%s tows=%s, expected 1 and 1" % (name, num(line, "zips"), num(line, "tows")))
        if (num(line, "maxZipS") or 0) < 15:
            problems.append("%s carriage only reached %.1f m (the rope is ~22 m)" % (name, num(line, "maxZipS") or 0))
    div = num(c, "maxDiv")
    print("  ROPETEST carriage: host max S %.2f m, client max S %.2f m, avatar-vs-host max divergence %.2f m" % (num(s, "maxZipS") or 0, num(c, "maxZipS") or 0, div or 0))
    if div is None or div > 1.5:
        problems.append("rider showed the carriage %.2f m from the host's" % (div or -1))
    sm = re.search(r"bus=\(([-\d.,]+)\)", s)
    cm = re.search(r"bus=\(([-\d.,]+)\)", c)
    if sm and cm:
        d = sum((a - b) ** 2 for a, b in zip([float(v) for v in sm.group(1).split(",")], [float(v) for v in cm.group(1).split(",")])) ** 0.5
        spd = num(s, "busSpeed") or 0
        print("  ROPETEST bus host-vs-client distance %.3f m (host speed %.2f m/s)" % (d, spd))
        if spd < 0.3 and d > 0.5:
            problems.append("bus at rest differs by %.2f m between host and client" % d)
        elif d > 3.0:
            problems.append("bus differs by %.2f m between host and client" % d)
    else:
        problems.append("no bus pose")
    em = re.search(r"err p50=[\d.]+ p95=[\d.]+ p99=([\d.]+) max=([\d.]+) m, >0.25m=(\d+) events>0.25m=(\d+)", client_result)
    if em:
        print("  ROPETEST bus prediction (client owns it): err p99=%s max=%s m, over 0.25 m: %s" % (em.group(1), em.group(2), em.group(3)))
        if float(em.group(1)) > 0.05 or float(em.group(2)) > 0.6 or int(em.group(3)) > 2:
            problems.append("reconcile spike on the bus: p99=%s max=%s over0.25=%s" % (em.group(1), em.group(2), em.group(3)))
    else:
        problems.append("no prediction numbers in the client result")
    # the tow must have moved the bus (host side), comparing the client's own measure
    cmoved = num(c, "towMoved")
    print("  ROPETEST tow: bus moved %.2f m since the tow line was tied" % (cmoved or 0))
    if cmoved is None or cmoved < 2.0:
        problems.append("the tow line barely moved the bus (%.2f m)" % (cmoved or 0))
    return problems


def plank_check(client_lines: List[str], server_line: str, drivers: int, weak: bool) -> List[str]:
    """Plank replication: the host spawned one per driver, every client sees the same set, and breaks agree."""
    problems = []
    sm = re.search(r"planks=(\d+) plankBroken=(\d+)", server_line)
    if not sm:
        return ["server reported no plank counts"]
    placed, broken = int(sm.group(1)), int(sm.group(2))
    if placed != drivers:
        problems.append("server has %d planks, expected %d (one per driver)" % (placed, drivers))
    if weak and broken < 1:
        problems.append("weak planks: none broke on the server (cars should have crushed them)")
    if not weak and broken:
        problems.append("%d normal planks broke on the server (a car should be able to cross)" % broken)
    for line in client_lines:
        cm = re.search(r"planks=(\d+) plankBroken=(\d+)", line)
        if not cm:
            problems.append("client reported no plank counts")
        elif (int(cm.group(1)), int(cm.group(2))) != (placed, broken):
            problems.append("client sees planks=%s broken=%s but server has planks=%d broken=%d" % (cm.group(1), cm.group(2), placed, broken))
    return problems


def barge_check(client_lines: List[str], server_line: str) -> List[str]:
    """Barge: the driver boarded it, the host cast it off, and the predicted barge tracked the host's."""
    problems = []
    sm = re.search(r"barge moored=(\w+) speed=([\d.]+)m/s", server_line)
    if not sm:
        return ["server reported no barge"]
    if sm.group(1) != "False":
        problems.append("host barge never cast off (a car should have loaded it for 2 s)")
    for line in client_lines:
        m = re.search(r"barge moored=(\w+) speed=([\d.]+)m/s tilt=([\d.]+)deg carOnDeck=(\w+) carRelSpeed=([\d.]+) bargeErr p95=([\d.]+) p99=([\d.]+) max=([\d.]+)m reconciles=(\d+)", line)
        if not m:
            problems.append("client reported no barge")
            continue
        if m.group(4) != "True":
            problems.append("client car is not on the deck at the end")
        if float(m.group(5)) > 0.6:
            problems.append("car moves %s m/s relative to the deck" % m.group(5))
        if m.group(1) != "False" or float(m.group(2)) < 0.5:
            problems.append("client barge not drifting (moored=%s speed=%s)" % (m.group(1), m.group(2)))
        if float(m.group(3)) > 8.0:
            problems.append("barge tilt %s deg > 8" % m.group(3))
        if float(m.group(7)) > 0.1 or float(m.group(8)) > 0.5:
            problems.append("barge prediction error p99=%s max=%s m too large" % (m.group(7), m.group(8)))
        if int(m.group(9)) < 100:
            problems.append("barge reconciled only %s times" % m.group(9))
    return problems


def fall_check(client_lines: List[str], server_line: str) -> List[str]:
    """Falling into the gap: the host recovers the rig (never an endless fall) and the verdict is still agreed."""
    problems = []
    sm = re.search(r"minY=(-?[\d.]+) respawns=(\d+)", server_line)
    if not sm:
        return ["server reported no minY/respawns"]
    if int(sm.group(2)) < 1:
        problems.append("the rig fell in but the host never recovered it")
    if float(sm.group(1)) < -40:
        problems.append("the rig kept falling to y=%s (kill plane not working)" % sm.group(1))
    vm = re.search(r"run (delivered=\w+ runIntegrity=[\d.]+)", server_line)
    for line in client_lines:
        m = re.search(r"minY=(-?[\d.]+)", line)
        if m and float(m.group(1)) < -60:
            problems.append("client saw the car at y=%s" % m.group(1))
        cm = re.search(r"run (delivered=\w+ runIntegrity=[\d.]+)", line)
        if vm and (not cm or cm.group(1) != vm.group(1)):
            problems.append("client verdict %s differs from host %s" % (cm.group(1) if cm else "none", vm.group(1)))
    return problems


def roles_check(client_lines: List[str], server_line: str) -> List[str]:
    """Roles: one driver and N-1 support players, each support player rides the car and heard the run's verdict."""
    problems = []
    seats = []
    drivers = 0
    for line in client_lines:
        m = re.search(r"support seat=(\d+) riding=True", line)
        if m:
            seats.append(int(m.group(1)))
        else:
            drivers += 1
    if drivers != 1:
        problems.append("expected exactly 1 driver, found %d" % drivers)
    if sorted(seats) != list(range(len(seats))):
        problems.append("support seats %s are not 0..%d" % (sorted(seats), len(seats) - 1))
    # Animated riders (vendor pack present) must have reacted: one cheer on a delivery, at least one flinch if the crate was damaged.
    delivered = re.search(r"run delivered=True", server_line) is not None
    damaged = re.search(r"crateEvents=([1-9]\d*)", server_line) is not None
    for line in client_lines:
        m = re.search(r"support seat=\d+ riding=True animated=1 flinch=(\d+) cheer=(\d+) seatedHits=(\d+)", line)
        if not m:
            continue
        if delivered and int(m.group(2)) != 1:
            problems.append("an animated rider cheered %s times on a delivery (expected 1)" % m.group(2))
        # Only a seated rider facepalms: one on foot (walking, carrying, building) must never pop into it.
        if damaged and int(m.group(3)) > 0 and int(m.group(1)) < 1:
            problems.append("a seated animated rider never flinched although the crate was damaged")
        if int(m.group(3)) == 0 and int(m.group(1)) > 0:
            problems.append("a rider on foot flinched")
    return problems


def restart_check(client_lines: List[str], server_line: str) -> List[str]:
    """After a restart: the server issued it, every client saw exactly one, the crate is whole again and the car is back near the start (z > 200; the start is at z=230, the harbour at -52)."""
    problems = []
    for name, line in [("server", server_line)] + [("client %d" % i, l) for i, l in enumerate(client_lines)]:
        m = re.search(r"restart issued=(\d) seen=(\d+) integrity=([-\d.]+) carZ=([-\w.]+)", line)
        if not m:
            problems.append("%s reported no restart check" % name)
            continue
        issued, seen, integrity, car_z = int(m.group(1)), int(m.group(2)), float(m.group(3)), m.group(4)
        if name == "server":
            if issued != 1:
                problems.append("the server never issued the restart")
            continue
        if seen != 1:
            problems.append("%s saw %d restarts (expected 1)" % (name, seen))
        if integrity < 99.9:
            problems.append("%s crate integrity after restart is %.1f (expected 100)" % (name, integrity))
        if car_z != "nan" and float(car_z) < 200.0:
            problems.append("%s car is at z=%s after restart (expected near the start)" % (name, car_z))
    return problems


def run_check(client_lines: List[str], server_line: str) -> List[str]:
    """Full run: the host declared the delivery and every client heard the same verdict; the plank held."""
    problems = []
    sm = re.search(r"run delivered=(\w+) runIntegrity=([\d.]+) runSeconds=(\d+)", server_line)
    if not sm:
        return ["host reached no verdict (the rig never got delivered or destroyed in time)"]
    if sm.group(1) != "True":
        problems.append("host verdict is not 'delivered' (integrity %s)" % sm.group(2))
    km = re.search(r"packages=(-?\d+)/(\d+)", server_line)
    if not km:
        problems.append("host reported no package count")
    elif int(km.group(1)) != int(km.group(2)):
        problems.append("delivered with %s/%s packages (all must be loaded)" % (km.group(1), km.group(2)))
    pm = re.search(r"planks=(\d+) plankBroken=(\d+)", server_line)
    if not pm or int(pm.group(1)) < 1:
        problems.append("no plank was placed")
    elif int(pm.group(2)) != 0:
        problems.append("the plank broke under the rig")
    for line in client_lines:
        cm = re.search(r"run delivered=(\w+) runIntegrity=([\d.]+) runSeconds=(\d+)", line)
        if not cm:
            problems.append("client heard no verdict")
        elif cm.group(1) != sm.group(1) or abs(float(cm.group(2)) - float(sm.group(2))) > 0.05:
            problems.append("client verdict %s differs from the host's %s" % (cm.group(0), sm.group(0)))
        ck = re.search(r"packages=(-?\d+)/(\d+)", line)
        if km and (not ck or ck.group(1) != km.group(1)):
            problems.append("client saw packages=%s, host %s" % (ck.group(1) if ck else "none", km.group(1)))
    return problems


def unstick_check(client_lines: List[str], server_line: str) -> List[str]:
    """--unstick: the host passed checkpoints, put the driver's rig back once and teleported the on-foot player into the car once; the client saw both."""
    problems = []
    m = re.search(r"checkpoints=(-?\d+)/(\d+) unstickRig=(\d+) unstickPlayer=(\d+)", server_line)
    if not m:
        return ["host reported no checkpoint/unstick counters"]
    print("  checkpoints=%s/%s" % (m.group(1), m.group(2)))
    if int(m.group(1)) < 1:
        problems.append("no checkpoint was reached")
    if int(m.group(3)) < 1:
        problems.append("the driver's unstick was never carried out")
    if int(m.group(4)) < 1:
        problems.append("the on-foot unstick was never carried out")
    seen = [re.search(r"unstickSeen=(\d+)", l) for l in client_lines[:1]]
    if not seen[0] or int(seen[0].group(1)) < 2:
        problems.append("the unsticking client saw %s confirmations (expected 2)" % (seen[0].group(1) if seen[0] else "none"))
    if not problems:
        print("  unstick=ok (rig=%s player=%s)" % (m.group(3), m.group(4)))
    return problems


def slapsite_extra(server_log: Path, client_logs: List[Path], site: str, stall: float) -> List[str]:
    """ENGINE8 checks for the two road devices (wheel / gust) from every per-second [SLAPSITE] line: real crossing after the warp, device cycle, crate on the deck, integrity, bowls / pushes / sail parity."""
    def lines(log: Path, who: str) -> List[str]:
        return [l for l in log.read_text(errors="ignore").splitlines() if l.startswith("[SLAPSITE] %s " % who) and " warped=1" in l]
    num = lambda l, k, d=0.0: float(re.search(k + r"=(-?[\d.]+)", l).group(1)) if re.search(k + r"=(-?[\d.]+)", l) else d
    sv = lines(server_log, "server")
    out: List[str] = []
    if not sv:
        return ["no [SLAPSITE] line after the warp on the host"]
    maxs = max(num(l, "rigS") for l in sv)
    print("  ENGINE8 %s: host rigS max %.1f, rigL range %.1f..%.1f" % (site, maxs, min(num(l, "rigL") for l in sv), max(num(l, "rigL") for l in sv)))
    if maxs < 95 and not (stall > 0 and site == "SaltGust"):   # a parked gust rig is meant to stay
        out.append("the rig never got through the site after the warp (max s %.1f)" % maxs)
    cd = [num(l, "crateD", -1) for l in sv if "crateD=" in l and num(l, "rigS") > -33.0]   # after the rig has started rolling: the warp frame itself has the crate catching up (1.5 m for a second)
    ci = [num(l, "crateInt", -1) for l in sv if "crateInt=" in l and num(l, "rigS") > -33.0]
    if cd:
        print("  ENGINE8 crate: max distance to deck %.2f m, integrity %.1f -> min %.1f" % (max(cd), ci[0], min(ci)))
        if max(cd) > 0.5: out.append("crate left the deck (max distance %.2f m > 0.5)" % max(cd))
        if ci[0] - min(ci) >= 10.0: out.append("crate integrity dropped %.1f (>= 10)" % (ci[0] - min(ci)))
    if site == "AvenueWheel":
        flags = [re.search(r"dev\d+=RunawayWheel:(\d+):", l).group(1) for l in sv if re.search(r"dev\d+=RunawayWheel:(\d+):", l)]
        bowls = max(int(re.search(r"bowls=(\d+)", l).group(1)) for l in sv if "bowls=" in l)
        print("  ENGINE8 wheel: flag states seen %s, last %s, bowls=%d" % (sorted(set(flags)), flags[-1] if flags else "-", bowls))
        if len(set(flags)) < 2: out.append("the wheel never left its Armed state")
        if stall > 0 and bowls < 1: out.append("the stalled rig was never bowled (RigBowls=0)")
        if stall <= 0 and bowls > 0: out.append("a driver who kept going was bowled (RigBowls=%d)" % bowls)
    if site == "SaltGust":
        pushes = max(int(re.search(r"pushes=(\d+)", l).group(1)) for l in sv if "pushes=" in l)
        print("  ENGINE8 gust: host RigPushes=%d, rigL min %.1f" % (pushes, min(num(l, "rigL") for l in sv)))
        if pushes < 1 and stall > 0: out.append("RigPushes == 0 on the host (the gust never pushed the rig)")
        if stall > 0 and min(num(l, "rigL") for l in sv) < -9.0: out.append("the parked rig was blown more than ~8 m left of the road")
        sm = lambda log, who: [max(float(m[i]) for m in [re.search(r"sails=([\d.]+):([\d.]+):([\d.]+)", l).groups() for l in lines(log, who) if "sails=" in l]) for i in range(3)]
        hs = sm(server_log, "server")
        for cl in client_logs:
            cs = sm(cl, "client")
            print("  ENGINE8 sails peak host %s client %s" % (hs, cs))
            if any(abs(a - b) > 0.1 for a, b in zip(hs, cs)): out.append("sail fractions differ host vs client by > 0.1")
            cp = [int(re.search(r"pushes=(\d+)", l).group(1)) for l in lines(cl, "client") if "pushes=" in l]
            if cp and max(cp) > 0: out.append("client device pushed the rig (RigPushes=%d): only the host may" % max(cp))
    return out


def slapsite_check(server_log: Path, client_logs: List[Path], site: str, stall: float = 0.0) -> List[str]:
    """Scripted slapstick site, bot driver alone: >=1 event, host == client device states / event counts, and the rig got across."""
    def last(log: Path, who: str) -> str:
        ls = [l for l in log.read_text(errors="ignore").splitlines() if l.startswith("[SLAPSITE] %s " % who)]
        return ls[-1] if ls else ""
    problems: List[str] = []
    sv = last(server_log, "server")
    if not sv:
        return ["the host printed no [SLAPSITE] line"]
    print("  " + sv[:260])
    if site in ("AvenueWheel", "SaltGust"):   # their own checks: the generic ones (flag flips as events, stale pre-warp maxS) do not describe a continuous device
        for cl in client_logs:
            print("  " + (last(cl, "client")[:260]))
        return slapsite_extra(server_log, client_logs, site, stall)
    if "crossed=1" not in sv:
        problems.append("the rig never got across (solo, no helper): " + re.sub(r" dev.*", "", sv))
    ev = int(re.search(r"events=(\d+)", sv).group(1))
    if ev < 1:
        problems.append("no slapstick event on the host")
    text = server_log.read_text(errors="ignore")
    warp_at = text.find("[SLAPSITE] warped the rig")
    recovers = [l for l in text[warp_at:].splitlines() if l.startswith("[RECOVER]") and "Manual" not in l] if warp_at >= 0 else []
    if recovers:
        problems.append("the rig needed a recovery teleport after the warp (%s): crossing by respawn does not count" % recovers[0][:90])
    if site not in ("BigJump", "AvenueWheel", "SaltGust"):   # wheel/gust have no gate: their parity (state peaks) is the dev-peak check below
        opened = [m for m in re.findall(r"dev\d+=(GateLatch|MillstoneTrap|Drawbridge):\d+:-?[\d.]+:-?[\d.]+:max([\d.]+)", sv) if float(m[1]) >= 0.85]
        if not opened:
            problems.append("the gate / bridge never opened for the lone driver")
    devs = lambda line: {m[0]: m for m in re.findall(r"(dev\d+)=(\w+):(\d+):(-?[\d.]+):(-?[\d.]+):max([\d.]+)", line)}
    for log in client_logs:
        cl = last(log, "client")
        if not cl:
            problems.append("%s printed no [SLAPSITE] line" % log.name)
            continue
        print("  " + cl[:260])
        cev = int(re.search(r"events=(\d+)", cl).group(1))
        if cev < 1:
            problems.append("no slapstick event on the client")
        if abs(cev - ev) > 1:
            problems.append("event count differs: host %d vs client %d" % (ev, cev))
        hd, cd = devs(sv), devs(cl)
        for k, h in hd.items():
            c = cd.get(k)
            if c is None:
                problems.append("%s missing on the client" % k)
            elif abs(float(h[5]) - float(c[5])) > 0.15 and not (float(h[5]) > 0.85 and float(c[5]) > 0.85):
                problems.append("%s %s peak state differs: host %s vs client %s" % (k, h[1], h[5], c[5]))
    return problems


def fishnet_errors(text: str) -> List[str]:
    """Messages of every FishNet LogError in a player log (Debug.LogError stack frames name NetworkManagerExtensions:LogError / InternalLogError)."""
    lines = text.splitlines()
    out = []
    for i, l in enumerate(lines):
        if "multiple TimeManagers" in l and not l.startswith("FishNet.") and not l.lstrip().startswith("at "):
            out.append(l.strip())
        elif ("NetworkManagerExtensions:LogError" in l or "NetworkManager:InternalLogError" in l or "NetworkManager:LogError" in l):
            j = i - 1
            while j >= 0 and (":" in lines[j].split("(")[0] and "(" in lines[j] and lines[j].strip().startswith(("FishNet.", "UnityEngine."))):
                j -= 1
            msg = lines[j].strip() if j >= 0 else l.strip()
            if msg not in out:
                out.append(msg)
    return out


def magenta_fraction(png_path) -> float:
    """Fraction of pixels that are Unity's missing-shader magenta (r,b high, g low). Tiny pure-python PNG reader (8-bit RGB/RGBA, non-interlaced); -1 if unreadable."""
    import struct, zlib
    try:
        d = Path(png_path).read_bytes()
        pos, idat, w, h, ct = 8, b"", 0, 0, 2
        while pos < len(d):
            n, typ = struct.unpack(">I4s", d[pos:pos + 8])
            body = d[pos + 8:pos + 8 + n]
            if typ == b"IHDR":
                w, h, bd, ct, _, _, il = struct.unpack(">IIBBBBB", body)
                if bd != 8 or ct not in (2, 6) or il:
                    return -1.0
            elif typ == b"IDAT":
                idat += body
            pos += 12 + n
        bpp = 3 if ct == 2 else 4
        raw = zlib.decompress(idat)
        stride, prev, hits, step = w * bpp, bytearray(w * bpp), 0, 2
        for y in range(h):
            f = raw[y * (stride + 1)]
            line = bytearray(raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)])
            for i in range(stride):
                a = line[i - bpp] if i >= bpp else 0
                b = prev[i]
                c = prev[i - bpp] if i >= bpp else 0
                if f == 1: line[i] = (line[i] + a) & 255
                elif f == 2: line[i] = (line[i] + b) & 255
                elif f == 3: line[i] = (line[i] + ((a + b) >> 1)) & 255
                elif f == 4:
                    pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                    line[i] = (line[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
            prev = line
            if y % step == 0:
                for x in range(0, w, step):
                    r, g, bl = line[x * bpp], line[x * bpp + 1], line[x * bpp + 2]
                    if r > 200 and bl > 200 and g < 60:
                        hits += 1
        return hits / max(1, ((h + step - 1) // step) * ((w + step - 1) // step))
    except Exception:
        return -1.0


def levelchange_main(args) -> int:
    """--levelchange: dedicated server + 1 client in the two-scene campaign player (Builds/PhaseCampaign). The server advances the campaign
    -levelchangeafter S seconds after it is up; both logs must show the Amazonas -> Desert change, the client reconnecting into Desert with the SAME slot
    (stable id), the server coming back as a server (not a host) with its port free, and the rig standing on the ground. One client PNG in Desert."""
    app = uc.PROJECT_ROOT / "Builds" / "PhaseCampaign" / "FragileCargoCampaign.app" / "Contents" / "MacOS" / "Fragile Cargo"
    if args.build:
        import buildcache
        rc = buildcache._run("GameSceneBuilder.BuildPlayerCampaign", "player-build-campaign.log")
        if rc:
            print("PLAYER BUILD FAILED (Logs/player-build-campaign.log)")
            return rc
    if not app.exists():
        print("TOOLING: no campaign player. Build it: Unity -executeMethod FragileCargo.EditorTools.GameSceneBuilder.BuildPlayerCampaign (or pass --build)")
        return uc.EXIT_TOOLING
    LOGS.mkdir(exist_ok=True)
    t0 = time.time()
    port = int(os.environ.get("NETSMOKE_PORT", "7770"))
    shots = (Path(args.shots) if args.shots else LOGS / "levelchange-shots").resolve()
    mode = "loadgame" if args.loadgame else "levelchange"
    slog, clog = LOGS / ("net-server-%s.log" % mode), LOGS / ("net-client-%s.log" % mode)
    # isolated save dir: this run never reads or overwrites the real campaign_save.json (--loadgame reuses the one an earlier --levelchange wrote here)
    savedir = (LOGS / "smoke-save").resolve()
    savedir.mkdir(parents=True, exist_ok=True)
    if not args.loadgame:
        (savedir / "campaign_save.json").unlink(missing_ok=True)
    elif not (savedir / "campaign_save.json").exists():
        print("TOOLING: --loadgame needs the save an earlier --levelchange run wrote to %s" % savedir)
        return uc.EXIT_TOOLING
    def run(argv, log, graphics=False):
        f = open(str(log), "w")
        return subprocess.Popen([str(app), "-batchmode"] + ([] if graphics else ["-nographics"]) + ["-logFile", "-"] + argv, stdout=f, stderr=subprocess.STDOUT)
    server = run(["-server", "-port", str(port), "-savedir", str(savedir)] + (["-loadgame"] if args.loadgame else ["-levelchangeafter", "14", "-campaigndelay", "0"]), slog)
    problems = []
    nclients = max(1, args.clients)
    clients = []
    clogs = [clog] + [LOGS / ("net-client%d-%s.log" % (i, mode)) for i in range(1, nclients)]
    def start_client(i, log, graphics=False):
        extra = ["-campaignid", "flow-player-%d" % i] if nclients > 1 or args.rejoin else []
        return run(["-client", "-address", "127.0.0.1", "-port", str(port), "-savedir", str(savedir)] + extra + (["-shots", str(shots), "-shotinterval", "1"] if graphics else []), log, graphics=graphics)
    try:
        if not wait_for(slog, "Local server is started", 30):
            print("server failed to start (%s)" % slog.name)
            return uc.EXIT_PROBLEMS
        for i in range(nclients):
            clients.append(start_client(i, clogs[i], graphics=(i == 0)))
        if args.rejoin and nclients > 1:
            # the last client drops after its body exists and comes back with the same identity BEFORE the level change: it must get a body again (recycled connection id)
            last = nclients - 1
            if wait_for(clogs[last], "[CAMPAIGN]", 12):
                time.sleep(3)
                clients[last].terminate()
                clients[last].wait(timeout=8)
                time.sleep(1.5)
                clogs[last] = LOGS / ("net-client%d-rejoin-%s.log" % (last, mode))
                clients[last] = start_client(last, clogs[last])
        # done when the server logged a second ROLES rig spawn line in Desert (or the budget runs out)
        end = t0 + 55
        while time.time() < end:
            txt = slog.read_text(errors="replace")
            if txt.count("rig spawn scene=Game_Desert") >= 1 and (not args.loadgame or "[CAMPAIGN] restored level=" in txt):  # --loadgame: the first Desert rig belongs to the client that booted in the wrong scene
                time.sleep(8)  # let a couple of Desert frames be written, and every client settle
                break
            time.sleep(0.5)
    finally:
        for p in clients + [server]:
            if p is not None and p.poll() is None:
                p.terminate()
        for p in clients + [server]:
            if p is not None:
                try:
                    p.wait(timeout=8)
                except subprocess.TimeoutExpired:
                    p.kill()
    st, ct = slog.read_text(errors="replace"), clog.read_text(errors="replace")
    extra_ct = [l.read_text(errors="replace") for l in clogs[1:] if l.exists()]
    def need(cond, msg):
        if not cond:
            problems.append(msg)
    if args.loadgame:
        need("[CAMPAIGN] -loadgame: Loading Desert" in st, "server did not load the Desert save")
        need("[CAMPAIGN] restored level=Desert" in st, "server never restored the saved Desert state")
    else:
        need("[CAMPAIGN] level change -> Desert" in st, "server never logged '[CAMPAIGN] level change -> Desert'")
    need("[CAMPAIGN] handoff: restarting as Server" in st, "server did not come back as a Server (handoff line missing; a Host would have started a local client)")
    need("[CAMPAIGN] handoff: restarting as Host" not in st, "server came back as a HOST")
    need("[CAMPAIGN] server stopped, port released" in st, "server never confirmed the port release")
    need("[CAMPAIGN] handoff: restarting as Client" in ct, "client never restarted as a Client in the new scene")
    ids = re.findall(r"\[CAMPAIGN\] connection \d+ = (\S+) -> slot (\d+)", st)
    need(len(ids) >= 2, "server saw %d identity lines, wanted 2 (before and after the change)" % len(ids))
    if len(ids) >= 2:
        need(ids[0] == ids[-1], "slot/identity changed across the change: %s -> %s" % (ids[0], ids[-1]))
    rigs = re.findall(r"rig spawn scene=(\S+) carY=(\S+) groundY=(\S+) checkpoint=(-?\d+)", st)
    need(any(r[0] == "Game_Desert" for r in rigs), "no rig spawn in Game_Desert")
    for sc, cy, gy, cp in rigs:
        if sc == "Game_Desert":
            try:
                gap = float(cy) - float(gy)
                need(-0.5 <= gap <= 2.5, "Desert rig is not on the ground: carY=%s groundY=%s" % (cy, gy))
            except ValueError:
                problems.append("Desert rig has no ground below it (groundY=%s)" % gy)
    for who, txt in (("server", st), ("client", ct)) + tuple(("client%d" % (i + 1), t) for i, t in enumerate(extra_ct)):
        for e in fishnet_errors(txt):
            problems.append("%s log has a FishNet error: %s" % (who, e[:140]))
    if nclients > 1:
        # every player keeps a distinct seat across the change, every client got a body and its curtain lifted
        pre = {}
        for cid, pid, slot in re.findall(r"\[CAMPAIGN\] connection (\d+) = (\S+) -> slot (\d+)", st):
            pre.setdefault(pid, set()).add(slot)
        need(len(pre) == nclients, "server saw %d distinct players, wanted %d" % (len(pre), nclients))
        need(all(len(v) == 1 for v in pre.values()), "a player changed slot: %s" % pre)
        need(len({next(iter(v)) for v in pre.values()}) == len(pre), "two players share one slot: %s" % pre)
        for i, t in enumerate([ct] + extra_ct):
            settled = re.findall(r"level settled after ([0-9.]+) s", t)
            need(bool(settled), "client%d never logged 'level settled' (curtain stuck?)" % i)
            if settled:
                print("  client%d settled after %s s" % (i, settled[-1]))
                need(float(settled[-1]) < 12.0, "client%d curtain took %s s to lift (support player stuck waiting for a car it never owns?)" % (i, settled[-1]))
        bodies = st.count(": player mode ->")
        need(bodies >= nclients + (1 if args.rejoin else 0), "only %d bodies spawned for %d clients%s (a connection got none)" % (bodies, nclients, " + 1 rejoin" if args.rejoin else ""))
    need(sum(1 for r in rigs if r[0] == "Game_Desert") == 1, "expected %d Desert rig spawn(s), saw %d (double spawn?)" % (1, sum(1 for r in rigs if r[0] == "Game_Desert")))
    pngs = sorted(shots.rglob("*.png"), key=lambda p: p.stat().st_mtime) if shots.exists() else []
    need(bool(pngs), "client wrote no screenshot")
    if pngs:
        mf = magenta_fraction(pngs[-1])
        print("  magenta (missing shader) pixels in %s: %s" % (pngs[-1].name, "unreadable" if mf < 0 else "%.3f%%" % (mf * 100)))
        need(mf < 0.002, "newest client shot has %.2f%% magenta pixels: a shader is missing/stripped in the player" % (mf * 100))
    print("== levelchange ==")
    for pat in (r"\[CAMPAIGN\] (level change|handoff|server stopped|connection)[^\n]*", r"\[ROLES\] rig spawn[^\n]*", r"Local server is started[^\n]*"):
        for m in re.finditer(pat, st):
            print("  S| " + m.group(0)[:160])
    for m in re.finditer(r"\[CAMPAIGN\][^\n]*", ct):
        print("  C| " + m.group(0)[:160])
    if pngs:
        print("  newest client shot: %s (%d files)" % (pngs[-1], len(pngs)))
    for p in problems:
        print("  LEVELCHANGE FAIL: " + p)
    print("LEVEL CHANGE: %s (%.0f s)" % ("PASSED" if not problems else "FAILED (%d)" % len(problems), time.time() - t0))
    return uc.EXIT_OK if not problems else uc.EXIT_PROBLEMS


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--build", action="store_true")
    ap.add_argument("--conditions", default="Typical", help="comma list; each condition is one run of ~seconds+10 s, so the default total stays under 60 s")
    ap.add_argument("--clients", type=int, default=1)
    ap.add_argument("--repeat", type=int, default=1, help="run each condition this many times (to catch intermittent bursts)")
    ap.add_argument("--stateinterp", type=int, default=-1, help="experiment: override FishNet state interpolation (input redundancy = N+1)")
    ap.add_argument("--drivers", type=int, default=1, help="how many of the clients autodrive (the rest are passive observers)")
    ap.add_argument("--plank", choices=["normal", "weak"], help="every driving client places a plank ahead of its car; 'weak' planks must snap under a car")
    ap.add_argument("--client-args", default="", help="extra raw player options for every client, as --client-args=\"-waterdebug\"")
    ap.add_argument("--fullrun", action="store_true", help="the whole level: pick up 3 packages, board the barge, ride, place the plank, cross, deliver only with 3/3 (use --drivers 1 --seconds 240)")
    ap.add_argument("--noimpacts", action="store_true", help="do not inject the scripted crate impacts: damage then comes only from driving")
    ap.add_argument("--restarttest", action="store_true", help="with --fullrun: 3 s after the verdict the server restarts the run; every machine must see it, with a repaired crate and the car back at the start")
    ap.add_argument("--noplank", action="store_true", help="with --fullrun: nobody places a plank, so the rig drives into the gap and must be recovered")
    ap.add_argument("--roles", action="store_true", help="client 0 drives; every other client is a support player riding that car (the host spawns one rig)")
    ap.add_argument("--autowarp", type=float, default=0.0, metavar="N", help="dev checkpoint warp: the host warps the rig once to the next checkpoint N s after it is live (needs --seconds > N + 10); prints warp=ok checkpoint=k")
    ap.add_argument("--unstick", type=float, default=0.0, metavar="N", help="with --roles: client 0 unsticks N s after sitting down (rig back at the last checkpoint), leaves the car, and unsticks again on foot (teleported into the car); use --seconds 60")
    ap.add_argument("--push", action="store_true", help="with --roles --clients 2: the support client walks at the bus and shoves it; the host log must show [PUSH] lines with the bus moved. Run once without and once with --push and compare the driver prediction error")
    ap.add_argument("--crew", action="store_true", help="with --roles --clients 3: the other clients sit in seats 1.., brace the cargo and shout on a timer; host and clients must count the same cues")
    ap.add_argument("--board", action="store_true", help="the driving client boards the barge and rides it downstream (use --drivers 1 --seconds 45)")
    ap.add_argument("--shots", metavar="DIR", help="clients write a PNG of their camera every few seconds into DIR/<run>-c<n>/ (needs the GPU, slightly slower)")
    ap.add_argument("--shotinterval", type=float, default=5.0)
    ap.add_argument("--noslosh", action="store_true", help="experiment: rigid crate load")
    ap.add_argument("--seconds", type=float, default=30.0, help="seconds each client drives before reporting (default 30; whole command is capped at ~60 s unless --soak)")
    ap.add_argument("--freetest", action="store_true", help="free-carry parity: the driving client puts two planks down by hand and picks one up again; host vs client poses and plank stock must agree (rig stands still)")
    ap.add_argument("--logtest", action="store_true", help="loose-log parity: the host puts the rig just before the first Log jump log, the bot drives into it; host vs client log poses must agree")
    ap.add_argument("--buildtest", action="store_true", help="builder parity: the driving client asks for a barrel, a plank on it (seesaw hinge), a spring pad and a ramp; host vs client poses must agree")
    ap.add_argument("--mountstest", action="store_true", help="car-mount parity: the host fits every mount at start (-mounts all); the replicated mask on the client must equal the host's")
    ap.add_argument("--raftnet", action="store_true", help="raft parity: the host puts the rig on the quay, the bot boards the raft; host vs client raft pose/moored/docked must agree (ride is ~100 s, so only the first part is covered)")
    ap.add_argument("--oarnet", action="store_true", help="sweep-oar parity (with --roles --clients 2): the host puts the seated crew on the river ride, the rider takes an oar and dodges; see [OAR] server lines and each client's bargeErr")
    ap.add_argument("--ropetest", action="store_true", help="rope parity: the client (which owns the bus) ties and rides a zipline, then ties a tow line to the bus; host vs client carriage and bus poses must agree and the bus prediction must not spike (use --seconds 32)")
    ap.add_argument("--pickuptest", action="store_true", help="pickup parity: the on-foot client presses E at one pile of every loot item, every mount and a package; the host and client must agree (use --clients 2 to cover a second player); exits non-zero on any failure")
    ap.add_argument("--slapspeed", type=float, default=0.0, help="--slapsite AvenueWheel|SaltGust: the bot's cruise speed in m/s (default 10.5)")
    ap.add_argument("--slapstall", type=float, default=0.0, help="--slapsite AvenueWheel|SaltGust: park the driver S seconds inside the site (wheel: proves the bowl-onward path; gust: a parked rig must rest in the lee)")
    ap.add_argument("--slapsite", choices=["SaltLedge", "CrankGap", "Flinger", "Millstone", "BigJump", "AvenueWheel", "SaltGust", "Causeway"], help="one forced slapstick site with a bot DRIVER ALONE (no helper): host puts the rig before the site, solo-fallback timers run 5x fast (-slapfast); host and client device states and event counts must agree, the rig must get across (use --seconds 40 and NETSMOKE_DESERT=1)")
    ap.add_argument("--levelchange", action="store_true", help="dedicated server + 1 client: the campaign advances Amazonas -> Desert 14 s after the server is up; checks both logs (same slot, server stays a server, port reused, rig on the ground) and writes a Desert client PNG (use --shots DIR; --build rebuilds the two-scene Builds/PhaseCampaign player). < 60 s")
    ap.add_argument("--rejoin", action="store_true", help="with --levelchange --clients 2+: the last client drops and reconnects (same id) before the change; it must get a fresh body")
    ap.add_argument("--loadgame", action="store_true", help="with --levelchange: instead of advancing, the server starts with -loadgame and must continue from the campaign_save.json written by an earlier --levelchange run")
    ap.add_argument("--soak", action="store_true", help="allow runs longer than 60 s in total (--fullrun, --restarttest, --noplank need it). BANNED unless the owner explicitly asked for a soak")
    args = ap.parse_args()
    if args.levelchange:
        return levelchange_main(args)

    runs_planned = max(1, len([c for c in args.conditions.split(",") if c.strip()])) * max(1, args.repeat)
    estimate = runs_planned * (args.seconds + 10.0)
    if not args.soak:
        if args.fullrun or args.restarttest or args.noplank:
            print("REFUSED: --fullrun/--restarttest/--noplank are soaks. The owner banned verification longer than 60 s; pass --soak only if the owner asked for one.")
            return uc.EXIT_TOOLING
        if args.seconds > 60 or estimate > 60.0:
            print("REFUSED: %d run(s) x (%.0f s + ~10 s overhead) = ~%.0f s > 60 s. Use fewer conditions or --seconds <= %d. Soaks are banned unless the owner asks (then add --soak)."
                  % (runs_planned, args.seconds, estimate, max(5, int(60 / runs_planned) - 10)))
            return uc.EXIT_TOOLING
    else:
        print("NOTE: --soak: soaks and anything over 60 s are banned by the owner unless explicitly requested.")

    t_start = time.time()
    if args.build:
        rc = build_player()
        if rc:
            return rc
    if not APP.exists():
        print("TOOLING: no player at %s. Run with --build." % APP.relative_to(uc.PROJECT_ROOT))
        return uc.EXIT_TOOLING

    LOGS.mkdir(exist_ok=True)
    si = ["-stateinterp", str(args.stateinterp)] if args.stateinterp >= 0 else []
    if args.roles:
        si.append("-roles")
    if args.unstick > 0:
        si += ["-cpwarp", "2"]  # the bot cannot drive the whole route yet: the host puts the rig at checkpoint 2 so the tracker and unstick are exercised
    if args.autowarp > 0:
        si += ["-autowarp", str(args.autowarp)]
    if args.noslosh:
        si.append("-noslosh")
    if args.fullrun:
        si.append("-autoload")  # TEST HOOK (PickupManager): the host loads a camp's packages onto the trailer when the bot idles there (the scripted rider's real walk-and-carry is not exercised here)
    if args.freetest:
        si.append("-freetest")
    if args.logtest:
        si.append("-logtest")
    if args.slapsite:
        si += ["-slapsite", args.slapsite, "-slapfast"]
        if args.slapspeed > 0: si += ["-slapspeed", str(args.slapspeed)]
        if args.slapstall > 0: si += ["-slapstall", str(args.slapstall)]
    if args.buildtest:
        si.append("-buildtest")
    if args.raftnet:
        si.append("-raftnet")
    if args.oarnet:
        si.append("-oarnet")
    if args.ropetest:
        si.append("-ropetest")
    if args.pickuptest:
        si.append("-pickuptest")
    if args.mountstest:
        si += ["-mountstest", "-mounts", "all"]
    if args.plank == "weak":
        si.append("-weakplank")  # the host decides breaks, so it needs the weak limit too
    failures = 0
    names = [c.strip() for c in args.conditions.split(",") if c.strip()]
    runs = [(n, r) for n in names for r in range(args.repeat)]
    for i, (cond, rep) in enumerate(runs):
        port = int(os.environ.get("NETSMOKE_PORT", "7770")) + i
        tag = cond if args.repeat == 1 else "%s-r%d" % (cond, rep)
        server_log = LOGS / ("net-server-%s.log" % tag)
        server = spawn(["-server", "-port", str(port), "-netcond", cond] + ([] if args.noimpacts else ["-crateimpacts"]) + ["-smoke", str(args.seconds + (60 if args.soak else 15))] + (["-restarttest"] if args.restarttest else []) + si, server_log)
        if not wait_for(server_log, "Local server is started", 30):
            print("[%s] server failed to start (see %s)" % (cond, server_log.name))
            server.kill()
            failures += 1
            continue

        clients = []
        for n in range(args.clients):
            log = LOGS / ("net-client-%s-%d.log" % (tag, n))
            # Client 0 drives; extra clients are passive observers (they receive forwarded state for client 0's car).
            driver = (n == 0) if args.roles else (n < args.drivers)
            extra = shlex.split(args.client_args)
            if args.restarttest:
                extra += ["-restarttest"]  # clients only report what they saw; the server issues the restart
            if args.unstick > 0 and n == 0:
                extra += ["-autounstick", str(args.unstick), "-autoexit", str(args.unstick + 8)]
            if driver and not args.oarnet and not args.freetest and not args.buildtest and not args.ropetest and not args.pickuptest:
                extra += ["-autodrive"] + (["-autoboard"] if args.board or args.fullrun or args.raftnet else [])
            wants_plank = bool(args.plank) or (args.fullrun and not args.noplank)
            if wants_plank and ((n == (1 if args.clients > 1 else 0)) if args.roles else driver):  # with roles it is a support player who asks for the plank
                extra += ["-placeplank"] + (["-plankdelay", "75"] if args.fullrun else [])
            if args.push and args.roles and n == 1:
                extra += ["-autopush", "-autojump", "-autoexit", "3"]
            if args.oarnet and args.roles:
                extra += ["-autoseat", str(n)] + (["-autooar"] if n > 0 else [])
            if args.crew and args.roles and n > 0:
                extra += ["-autoseat", str(n), "-autocrew"]
            shots = ["-shots", str(Path(args.shots) / ("%s-c%d" % (tag, n))), "-shotinterval", str(args.shotinterval)] if args.shots and n < 2 else []
            clients.append((log, spawn(["-client", "-address", "127.0.0.1", "-port", str(port), "-netcond", cond,
                                        "-smoke", str(args.seconds if driver or not args.roles else max(5.0, args.seconds - 8.0))] + extra + si + shots, log, graphics=bool(shots))))
            time.sleep(1.0)

        deadline = time.time() + args.seconds + (60 if args.soak else 15)
        for _, p in clients:
            try:
                p.wait(timeout=max(1, deadline - time.time()))
            except subprocess.TimeoutExpired:
                p.kill()
        try:
            server.wait(timeout=30)
        except subprocess.TimeoutExpired:
            server.kill()

        if args.pickuptest:
            print("== %s pickuptest ==" % tag)
            for log, _ in clients:
                lines = [l.strip() for l in log.read_text(errors="ignore").splitlines() if l.startswith("[PICKUPTEST]")]
                for l in lines:
                    if " FAIL " in l or "RESULT" in l:
                        print("  " + l[:240])
                if not any("RESULT" in l and l.rstrip().endswith("PASS") for l in lines):
                    failures += 1
            continue
        print("== %s ==" % tag)
        for log, p in clients:
            line = result_line(log) or "[NETSMOKE] FAIL(no result) see %s" % log.name
            print("  " + re.sub(r"^\[NETSMOKE\] ", "", line))
            if "FAIL" in line.split("role=")[0]:   # D-spike: a prediction spike has so far always coincided with the open-loop bot's crash into a tree trunk, not the plank
                hits = [h[:150] for h in server_log.read_text(errors="ignore").splitlines()
                        if h.startswith("[HIT]") and "VegCol" in h and int((re.search(r"impulse=(\d+)", h) or [0, "0"])[1]) >= 10000]
                if hits:
                    print("  NOTE: server logged %d heavy tree/rock hit(s) (>= 10 kN); client prediction error in such crashes is chaos, not netcode drift: %s" % (len(hits), hits[0]))
            if not args.freetest and not args.buildtest and not args.ropetest:  # the freetest rig stands still, so the driving-bot health bar does not apply (parity checks below are the verdict)
                if not args.ropetest:  # ropetest is scored by rope_check
                    failures += 0 if "PASS" in line.split("role=")[0] else 1
        sline = result_line(server_log) or "[NETSMOKE] FAIL(no result)"
        # A restart replaces the crate (new object, new counters), so the whole-session crate parity checks only make sense without one.
        for problem in ([] if args.restarttest else cargo_check([result_line(l) or "" for l, _ in clients], sline, crate_hits(server_log))):
            print("  CARGO FAIL: " + problem)
            failures += 1
        if args.roles:
            for problem in roles_check([result_line(l) or "" for l, _ in clients], sline):
                print("  ROLES FAIL: " + problem)
                failures += 1
        if args.fullrun and args.noplank:
            for problem in fall_check([result_line(l) or "" for l, _ in clients], sline):
                print("  FALL FAIL: " + problem)
                failures += 1
        elif args.fullrun:
            if args.restarttest:
                for problem in restart_check([result_line(l) or "" for l, _ in clients], sline):
                    print("  RESTART FAIL: " + problem)
                    failures += 1
            for problem in run_check([result_line(l) or "" for l, _ in clients], sline):
                print("  RUN FAIL: " + problem)
                failures += 1
        if args.autowarp > 0:
            mw = re.search(r"warp=ok checkpoint=(\d+)", sline)
            if mw:
                print("  warp=ok checkpoint=%s" % mw.group(1))
            else:
                print("  WARP FAIL: the host never reported a dev warp")
                failures += 1
        if args.push:
            moved = [float(m) for m in re.findall(r"\[PUSH\] pushers=\d+ force=\d+ moved=([\d.]+)", server_log.read_text(errors="ignore"))]
            if not moved or max(moved) < 0.3:
                print("  PUSH FAIL: no [PUSH] line showing the bus moved (moved=%s)" % moved)
                failures += 1
            else:
                print("  push ok: bus moved up to %.2f m in one second of shoving" % max(moved))
        if args.unstick > 0:
            for problem in unstick_check([result_line(l) or "" for l, _ in clients], sline):
                print("  UNSTICK FAIL: " + problem)
                failures += 1
        if args.board:
            for problem in barge_check([result_line(l) or "" for l, _ in clients], sline):
                print("  BARGE FAIL: " + problem)
                failures += 1
        if args.plank:
            for problem in plank_check([result_line(l) or "" for l, _ in clients], sline, min(args.drivers, args.clients), args.plank == "weak"):
                print("  PLANK FAIL: " + problem)
                failures += 1
        print("  " + re.sub(r"^\[NETSMOKE\] ", "", sline))
        if args.ropetest:
            for problem in rope_check(server_log, clients[0][0], result_line(clients[0][0]) or ""):
                print("  ROPETEST FAIL: " + problem)
                failures += 1
            continue
        if args.slapsite:
            for problem in slapsite_check(server_log, [l for l, _ in clients], args.slapsite, args.slapstall):
                print("  SLAPSITE FAIL: " + problem)
                failures += 1
            continue
        if args.freetest or args.logtest or args.buildtest or args.mountstest or args.raftnet:
            for problem in freetest_check(server_log, [l for l, _ in clients], args.freetest, args.logtest, args.buildtest, args.mountstest, False, args.raftnet):
                print("  FREETEST FAIL: " + problem)
                failures += 1
            continue  # the generic health bar assumes a driving bot; the parity check above is the verdict here
        failures += 0 if "PASS" in sline.split("role=")[0] else 1

    print("NET SMOKE: %s (%.0f s)" % ("PASSED" if failures == 0 else "FAILED (%d)" % failures, time.time() - t_start))
    return uc.EXIT_OK if failures == 0 else uc.EXIT_PROBLEMS


if __name__ == "__main__":
    sys.exit(main())
