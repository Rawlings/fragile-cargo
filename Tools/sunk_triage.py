#!/usr/bin/env python3
"""Triage of the FloatAudit 'sunk' list (props whose lowest point is > 0.2 m below the terrain). Engine-free: reads Logs/floataudit_sunk.tsv
(written by FloatAudit.Run / Gate / GateDesert: depth, route_m = XZ distance to the ACTIVE level's route, size_y, shadowOnly, x y z, path).
  python3 Tools/sunk_triage.py [--tsv Logs/floataudit_sunk.tsv] [--near 6] [--top 30] [--strict]
Prints (1) objects by kind x distance band, (2) the top N objects within --near m of the route (name, position, depth, distance, buried fraction),
(3) the top N overall by depth. LODn children of one object are merged (one row per object). --strict exits 1 when SUSPICIOUS rows exist near the route.
Kinds: EXPECTED by design = rock/outcrop/boulder/dune/cliff pieces, plants/grass/shrub/saguaro (rooted into the ground), road/terrain decals;
SUSPICIOUS = anything else (props, structures, planks, signs, posts, crates...) sunk > 0.3 m within --near m of the route, or any non-rock
object buried deeper than 60 % of its own height (it is mostly invisible = a placement bug or a terrain-height mismatch)."""
import argparse, re, sys
from collections import defaultdict
from pathlib import Path

ROCK = ("outcrop", "rock", "boulder", "cliff", "mesa", "dune", "stone", "butte", "arch", "spire", "ridge", "wall_rock", "slab")
PLANT = ("saguaro", "cactus", "shrub", "bush", "grass", "scrub", "tuft", "palm", "tree", "plant", "agave", "yucca", "reed", "weed", "veg", "fern", "joshua", "thorn")
GROUND = ("decal", "road", "track", "dust", "sand", "scar", "tire", "tyre_track", "footprint", "patch", "berm", "mound", "reveal")
LOD = re.compile(r"/[^/]*_LOD\d+$")
BANDS = ((0, 6, "<= 6 m"), (6, 20, "6-20 m"), (20, 1e9, "> 20 m"))


def kind(path):
    low = path.lower()
    leaf = low.rsplit("/", 1)[-1]
    if any(k in low for k in ROCK): return "rock/outcrop (embedded by design)"
    if any(k in low for k in PLANT): return "plant (rooted by design)"
    if any(k in low for k in GROUND): return "ground dressing (berm/decal, embedded by design)"
    if "biome" in low: return "biome piece (check)"
    return "prop/structure"


def read_rows(text):
    """[(depth, route, size_y, shadow_only, (x, y, z), path)] one per physical object (LODn children merged into the shallowest key)."""
    rows, seen = [], {}
    for ln in text.splitlines()[1:]:
        f = ln.split("\t")
        if len(f) < 8: continue
        try: depth, route, sy, sh = float(f[0]), float(f[1]), float(f[2]), int(f[3]); pos = (float(f[4]), float(f[5]), float(f[6]))
        except ValueError: continue
        path = LOD.sub("", f[7])
        key = (path, round(pos[0], 0), round(pos[2], 0))   # LOD children share the parent's path (suffix stripped) and sit within a metre
        if key in seen:
            o = rows[seen[key]]
            rows[seen[key]] = (max(o[0], depth), min(o[1], route), max(o[2], sy), o[3] and sh, o[4], o[5]); continue
        seen[key] = len(rows); rows.append((depth, route, sy, sh, pos, path))
    return rows


def suspicious(row, near=6.0):
    depth, route, sy, sh, pos, path = row
    k = kind(path)
    buried = depth / sy if sy > 0 else 0.0
    if k.startswith(("rock", "plant", "ground")): return False
    return (route <= near and depth > 0.3) or buried > 0.6


def band(route):
    for lo, hi, name in BANDS:
        if lo <= route < hi or (hi == 1e9 and route >= lo): return name
    return BANDS[-1][2]


def report(rows, near=6.0, top=30, out=print):
    out("sunk objects (LODn merged): %d" % len(rows))
    cnt, mx = defaultdict(int), defaultdict(float)
    for r in rows:
        key = (kind(r[5]), band(r[1])); cnt[key] += 1; mx[key] = max(mx[key], r[0])
    out("%-52s %-8s %7s %9s" % ("kind", "route", "objects", "max depth"))
    for key in sorted(cnt): out("%-52s %-8s %7d %9.2f" % (key[0], key[1], cnt[key], mx[key]))
    nearrows = sorted((r for r in rows if r[1] <= near), key=lambda r: (not suspicious(r, near), -r[0]))
    out("\nWITHIN %.0f m OF THE ROUTE: %d objects, %d suspicious. Top %d (suspicious first, then deepest):" % (near, len(nearrows), sum(suspicious(r, near) for r in nearrows), top))
    out("%-5s %6s %6s %6s %-26s %s" % ("flag", "depth", "route", "buried", "position", "name"))
    for r in nearrows[:top]:
        out("%-5s %6.2f %6.1f %5.0f%% (%7.1f,%6.1f,%7.1f) %s" % ("SUSP" if suspicious(r, near) else "ok", r[0], r[1], 100 * r[0] / r[2] if r[2] > 0 else 0, r[4][0], r[4][1], r[4][2], r[5]))
    allsusp = [r for r in rows if suspicious(r, near)]
    out("\nDEEPEST OVERALL (top %d):" % top)
    for r in sorted(rows, key=lambda r: -r[0])[:top]:
        out("%-5s %6.2f %6.1f %5.0f%% (%7.1f,%6.1f,%7.1f) %s" % ("SUSP" if r in allsusp else "ok", r[0], r[1], 100 * r[0] / r[2] if r[2] > 0 else 0, r[4][0], r[4][1], r[4][2], r[5]))
    return [r for r in nearrows if suspicious(r, near)]


def main(argv=None):
    ap = argparse.ArgumentParser(); ap.add_argument("--tsv", default="Logs/floataudit_sunk.tsv"); ap.add_argument("--near", type=float, default=6.0)
    ap.add_argument("--top", type=int, default=30); ap.add_argument("--strict", action="store_true")
    a = ap.parse_args(argv)
    p = Path(a.tsv)
    if not p.exists(): print("sunk_triage: %s missing (run FloatAudit.GateDesert / Gate in a project clone first)" % p); return 2
    bad = report(read_rows(p.read_text(errors="ignore")), a.near, a.top)
    print("\nsunk_triage: %d suspicious object(s) within %.0f m of the route" % (len(bad), a.near))
    return 1 if (a.strict and bad) else 0


if __name__ == "__main__": sys.exit(main())
