#!/usr/bin/env python3
"""Free disk by deleting regenerable build cache (Library, Builds, Temp) from sibling agent clones ../fc-*.

Never touches this repo or any source. Skips a clone if: a process has its path open (Unity running),
it was modified in the last hour, or its branch has commits not merged into main.
Usage: clean_clones.py [--apply] [--if-free-below-gb N] [--all-ages]
Without --apply it is a dry run."""
import argparse, os, shutil, subprocess, sys, time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PARENT = os.path.dirname(ROOT)
CACHE = ("Library", "Builds", "Temp")

def sh(*a, cwd=None):
    r = subprocess.run(a, cwd=cwd, capture_output=True, text=True)
    return r.returncode, r.stdout.strip()

def size(p):
    rc, out = sh("du", "-sk", p)
    return int(out.split()[0]) * 1024 if rc == 0 and out else 0

def in_use(clone):
    rc, out = sh("pgrep", "-f", clone)
    return rc == 0 and bool(out)

def newest_mtime(clone):
    best = 0
    for sub in ("Assets/_Project/Scripts", "Logs", "Library", "Builds"):
        p = os.path.join(clone, sub)
        if os.path.exists(p):
            best = max(best, os.path.getmtime(p))
    return best

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--apply", action="store_true")
    ap.add_argument("--if-free-below-gb", type=float, default=None)
    ap.add_argument("--all-ages", action="store_true", help="ignore the 1 hour recency guard")
    a = ap.parse_args()
    if a.if_free_below_gb is not None:
        free = shutil.disk_usage(PARENT).free / 1e9
        if free >= a.if_free_below_gb:
            print(f"free {free:.1f} GB >= {a.if_free_below_gb} GB: nothing to do"); return 0
    total = 0
    for name in sorted(os.listdir(PARENT)):
        c = os.path.join(PARENT, name)
        if not name.startswith("fc-") or not os.path.isdir(os.path.join(c, ".git")):
            continue
        present = [d for d in CACHE if os.path.isdir(os.path.join(c, d))]
        if not present:
            continue
        rc, sha = sh("git", "rev-parse", "HEAD", cwd=c)
        rc2, _ = sh("git", "merge-base", "--is-ancestor", sha, "main", cwd=ROOT) if rc == 0 else (1, "")
        if rc != 0 or rc2 != 0:
            print(f"skip {name}: branch not merged into main"); continue
        if in_use(c):
            print(f"skip {name}: a process is using it"); continue
        if not a.all_ages and time.time() - newest_mtime(c) < 3600:
            print(f"skip {name}: modified within the last hour"); continue
        s = sum(size(os.path.join(c, d)) for d in present)
        total += s
        print(f"{'delete' if a.apply else 'would delete'} {name}: {'/'.join(present)} {s/1e9:.2f} GB")
        if a.apply:
            for d in present:
                shutil.rmtree(os.path.join(c, d), ignore_errors=True)
    print(f"{'freed' if a.apply else 'would free'} ~{total/1e9:.1f} GB (apparent size; APFS clones share blocks)")
    return 0

if __name__ == "__main__":
    sys.exit(main())
