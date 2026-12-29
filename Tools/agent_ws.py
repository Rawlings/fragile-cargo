#!/usr/bin/env python3
"""Create an agent workspace beside the main repo, cheaply.

  agent_ws.py worktree NAME   # DEFAULT: git worktree ../fcw-NAME (source only, ~MBs). Enough for Tools/fast.py,
                              # edits, reviews, docs. No Library, so no Unity.
  agent_ws.py clone NAME      # APFS CoW clone ../fc-NAME (~5 GB once Unity runs). ONLY for Unity batchmode work
                              # (tours, builds, screenshots, mesh export). Refused when 10 clones are already active.
  agent_ws.py status          # list active clones and worktrees
  agent_ws.py audit           # read-only table of EVERY ../fc-* clone: branch, dirty files, last touched, in use (never deletes)
  agent_ws.py acquire NAME    # reusable pool ../fc-slot-1..6: take a free slot (created as a CoW clone on first use), reset it to
                              # origin HEAD of main and check out branch agent/NAME. Library stays warm: no re-import per task
  agent_ws.py release SLOT    # mark a slot free again (nothing is deleted; the next acquire resets it)

Active clone = ../fc-* with a process using it or touched in the last 2 h. Idle clones are never deleted here
(owner rule: sessions may still use them) and do not count toward the cap of 10."""
import json, os, subprocess, sys, time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PARENT = os.path.dirname(ROOT)
CAP, ACTIVE_S = 10, 2 * 3600

def sh(*a, cwd=None):
    r = subprocess.run(a, cwd=cwd, capture_output=True, text=True)
    return r.returncode, (r.stdout + r.stderr).strip()

def newest(c):
    best = 0
    for sub in ("Assets/_Project/Scripts", "Logs", "Library", "Builds"):
        p = os.path.join(c, sub)
        if os.path.exists(p):
            best = max(best, os.path.getmtime(p))
    return best

def active_clones():
    out = []
    for n in sorted(os.listdir(PARENT)):
        c = os.path.join(PARENT, n)
        if n.startswith("fc-") and os.path.isdir(os.path.join(c, ".git")):
            if sh("pgrep", "-f", c)[0] == 0 or time.time() - newest(c) < ACTIVE_S:
                out.append(n)
    return out

POOL = 6
SLOTS = os.path.join(ROOT, ".local", "slots.json")


def audit():
    rows = []
    for n in sorted(os.listdir(PARENT)):
        c = os.path.join(PARENT, n)
        if not (n.startswith("fc-") and os.path.isdir(os.path.join(c, ".git"))):
            continue
        br = sh("git", "rev-parse", "--abbrev-ref", "HEAD", cwd=c)[1]
        dirty = len([l for l in sh("git", "status", "--short", cwd=c)[1].splitlines() if l.strip()])
        ahead = sh("git", "rev-list", "--count", "main..HEAD", cwd=c)[1]
        age = (time.time() - newest(c)) / 3600
        busy = sh("pgrep", "-f", c)[0] == 0
        rows.append((n, br, dirty, ahead, age, busy))
    print("%-24s %-28s %6s %6s %8s %s" % ("clone", "branch", "dirty", "ahead", "idle h", "in use"))
    for n, br, d, a, age, busy in rows:
        print("%-24s %-28s %6d %6s %8.1f %s" % (n, br[:28], d, a, age, "YES" if busy else ""))
    idle = [r for r in rows if not r[5] and r[4] > 24]
    print("%d clones, %d idle > 24 h. Nothing is deleted here: removing a clone is a separate, explicit owner decision." % (len(rows), len(idle)))
    return 0


def _slots():
    try:
        return json.load(open(SLOTS))
    except (OSError, ValueError):
        return {}


def acquire(name):
    state = _slots()
    for i in range(1, POOL + 1):
        key = "fc-slot-%d" % i
        dst = os.path.join(PARENT, key)
        if state.get(key, {}).get("busy"):
            continue
        if not os.path.isdir(dst):
            rc, out = sh("cp", "-cR", ROOT, dst)
            if rc:
                print(out); return 1
        for cmd in (("git", "fetch", "-q", ROOT, "main"), ("git", "reset", "-q", "--hard", "FETCH_HEAD"), ("git", "clean", "-fdq", "-e", "Library", "-e", "Logs", "-e", "Builds", "-e", ".local", "-e", "Assets/ThirdParty"),
                    ("git", "checkout", "-q", "-B", "agent/" + name)):
            rc, out = sh(*cmd, cwd=dst)
            if rc:
                print(out); return 1
        state[key] = {"busy": True, "task": name, "since": time.time()}
        os.makedirs(os.path.dirname(SLOTS), exist_ok=True)
        json.dump(state, open(SLOTS, "w"))
        print(f"slot ready: {dst} (branch agent/{name}); `agent_ws.py release {key}` when done")
        return 0
    print("REFUSED: all %d slots are busy: %s" % (POOL, ", ".join(sorted(state)))); return 1


def release(slot):
    state = _slots()
    if slot not in state:
        print("unknown slot", slot); return 1
    state[slot]["busy"] = False
    json.dump(state, open(SLOTS, "w"))
    print(f"{slot} released (reset on next acquire)")
    return 0


def main():
    if len(sys.argv) < 2 or sys.argv[1] not in ("worktree", "clone", "status", "audit", "acquire", "release"):
        print(__doc__); return 2
    cmd = sys.argv[1]
    if cmd == "status":
        a = active_clones()
        print(f"active clones {len(a)}/{CAP}: {' '.join(a) or '-'}")
        print(sh("git", "worktree", "list", cwd=ROOT)[1]); return 0
    if cmd == "audit":
        return audit()
    if len(sys.argv) < 3:
        print(__doc__); return 2
    name = sys.argv[2]
    if cmd == "acquire":
        return acquire(name)
    if cmd == "release":
        return release(name)
    if cmd == "worktree":
        dst = os.path.join(PARENT, "fcw-" + name)
        rc, out = sh("git", "worktree", "add", "-b", "agent/" + name, dst, "HEAD", cwd=ROOT)
        if rc: print(out); return 1
        os.symlink(os.path.join(ROOT, "Assets", "ThirdParty"), os.path.join(dst, "Assets", "ThirdParty"))
        print(f"worktree ready: {dst} (branch agent/{name}); run Tools/fast.py there. No Unity: use a clone for that.")
        return 0
    a = active_clones()
    if len(a) >= CAP:
        print(f"REFUSED: {len(a)} active clones (cap {CAP}): {' '.join(a)}\n"
              "Reuse one of them, wait for one to go idle (2 h), or use `worktree` if you do not need Unity.")
        return 1
    dst = os.path.join(PARENT, "fc-" + name)
    rc, out = sh("cp", "-cR", ROOT, dst)
    print(out if rc else f"clone ready: {dst} ({len(a)+1}/{CAP} active)")
    return rc

sys.exit(main())
