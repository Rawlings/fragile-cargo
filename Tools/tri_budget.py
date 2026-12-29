#!/usr/bin/env python3
"""Triangle-budget gate (engine-free, no Unity/Blender). Parses the binary FBX node tree of every Assets/_Project/Art/Own/**/*.fbx
(PolygonVertexIndex arrays), counts triangles, compares with the Docs/design/ART_STANDARDS.md budgets and the allowlist.

  tri_budget.py               warnings table (top 25) + exit 1 only for NEW offenders (not in Tools/tri_budget_allowlist.txt) that have no LOD1
  tri_budget.py --all         print every offender
  tri_budget.py --report      markdown table on stdout (for Docs/reports/tri_budget_audit.md)
  tri_budget.py --write-allowlist   rewrite the allowlist from today's offenders (reasons kept for names already listed)

Class by name: Landscape set-pieces (cliffs, walls, mesas, spires) 30k (always LOD'd); Tree 8k; Hero (Bus/Trailer/Crate/Player/Camel/Car) 60k; Mid (Hut/Bridge/Barge/Sign/Log wall/Hill/Gate/Camp/...) 8k;
Tree/Veg/Rock/Scatter/Cactus 1.5k per LOD0 unless allowlisted as a hero-tree; everything else Prop 1.5k.
LODn files (name_LOD1..3) are not budgeted themselves; they only count as 'has LOD'. Speed: ~5 s cold, mtime cache in .local/tri_cache.json."""
import json, os, re, struct, sys, zlib

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OWN = os.path.join(ROOT, "Assets/_Project/Art/Own")
ALLOW = os.path.join(ROOT, "Tools/tri_budget_allowlist.txt")
CACHE = os.path.join(ROOT, ".local/tri_cache.json")
HERO = re.compile(r"bus|trailer|crate|player|camel|rider|car(?!go|go)", re.I)
MID = re.compile(r"hut|bridge|barge|sign|logwall|hill|gate|camp|dock|tower|house|shack|arch|ruin|ramp|pier|boat|ship|winch|building|windmill|tent", re.I)
LOD = re.compile(r"_LOD([1-9])$")


def tris(path):
    """Triangle count of all Geometry nodes in a binary FBX (7.x), or None if unreadable."""
    d = open(path, "rb").read()
    if not d.startswith(b"Kaydara FBX Binary"):
        return None
    ver = struct.unpack_from("<I", d, 23)[0]
    big = ver >= 7500
    hs = 25 if big else 13
    total = 0

    def read_nodes(pos, end, under_geom):
        nonlocal total
        while pos < end:
            if big:
                eo, nprops, plen, nl = struct.unpack_from("<QQQB", d, pos); p = pos + 25
            else:
                eo, nprops, plen, nl = struct.unpack_from("<IIIB", d, pos); p = pos + 13
            if eo == 0:
                return
            name = d[p:p + nl]; p += nl
            if name == b"PolygonVertexIndex":
                # first property is an int32 array
                if d[p:p + 1] == b"i":
                    ln, enc, clen = struct.unpack_from("<III", d, p + 1)
                    raw = d[p + 13:p + 13 + clen]
                    if enc == 1:
                        raw = zlib.decompress(raw)
                    n = 0; cnt = 0
                    for v in struct.unpack("<%di" % ln, raw[:ln * 4]):
                        cnt += 1
                        if v < 0:
                            total += max(cnt - 2, 0); cnt = 0
            elif name in (b"Objects", b"Geometry"):
                # children start after the properties
                q = p
                for _ in range(nprops):
                    t = d[q:q + 1]; q += 1
                    if t in b"YCFDLI":
                        q += {b"Y": 2, b"C": 1, b"F": 4, b"D": 8, b"L": 8, b"I": 4}.get(t, 8)
                    elif t in b"SR":
                        q += 4 + struct.unpack_from("<I", d, q)[0]
                    else:
                        ln, enc, clen = struct.unpack_from("<III", d, q); q += 12 + clen
                read_nodes(q, eo, True)
            pos = eo
    read_nodes(27, len(d), False)
    return total


LAND = re.compile(r"wall(?!_)|cliff|fin_|facade|mesa|butte|yardang|talus|spire|colossus|portal|horizon|terrace|ruinwall|canyonwall|arch_big", re.I)
TREE = re.compile(r"^Env_Br|tree|giant", re.I)


def klass(name):
    n = re.sub(r"^Own_", "", name)
    if re.search(r"logwall", n, re.I):
        return "Mid", 8000
    if TREE.search(n):
        return "Tree", 8000
    if LAND.search(n):
        return "Landscape", 30000
    if HERO.search(n) and not MID.search(n):
        return "Hero", 60000
    if MID.search(n):
        return "Mid", 8000
    if re.search(r"tree|veg|rock|cactus|palm|fern|bush|scatter|grass|reed|stone|boulder|scree|hoodoo", n, re.I):
        return "Scatter", 1500
    return "Prop", 1500


def inventory():
    cache = {}
    try:
        cache = json.load(open(CACHE))
    except Exception:
        pass
    res = {}
    fbx = {}
    for r, _, fs in os.walk(OWN):
        for f in fs:
            if f.endswith(".fbx"):
                fbx[os.path.join(r, f)] = f[:-4]
    lods = {}
    for p, n in fbx.items():
        m = LOD.search(n)
        if m:
            lods.setdefault(os.path.join(os.path.dirname(p), LOD.sub("", n)), set()).add(int(m.group(1)))
    for p, n in fbx.items():
        if LOD.search(n):
            continue
        st = os.stat(p); key = os.path.relpath(p, ROOT); sig = [st.st_mtime_ns, st.st_size]
        c = cache.get(key)
        if c and c[0] == sig:
            t = c[1]
        else:
            try:
                t = tris(p)
            except Exception:
                t = None
            cache[key] = [sig, t]
        if t is None:
            continue
        k, b = klass(n)
        res[n] = dict(name=n, path=key, tris=t, cls=k, budget=b, lods=sorted(lods.get(os.path.join(os.path.dirname(p), n), [])))
    os.makedirs(os.path.dirname(CACHE), exist_ok=True)
    json.dump(cache, open(CACHE, "w"))
    return res


def load_allow():
    out = {}
    if os.path.exists(ALLOW):
        for ln in open(ALLOW):
            ln = ln.strip()
            if ln and not ln.startswith("#"):
                nm, _, why = ln.partition(":")
                out[nm.strip()] = why.strip()
    return out


def main(argv):
    inv = inventory()
    over = sorted((a for a in inv.values() if a["tris"] > a["budget"]), key=lambda a: a["budget"] - a["tris"])
    allow = load_allow()
    if "--write-allowlist" in argv:
        with open(ALLOW, "w") as f:
            f.write("# name: reason. Assets here are known over budget (tri_budget.py); a NEW name over budget with no LOD1 fails fc check.\n# Remove a line when the asset is fixed. Format: Own_Name: reason\n")
            for a in over:
                f.write("%s: %s\n" % (a["name"], allow.get(a["name"], "legacy offender (%d/%d %s, LODs %s); LOD/decimate or accept per Docs/reports/tri_budget_audit.md" % (a["tris"], a["budget"], a["cls"], a["lods"] or "none"))))
        print("wrote %d entries" % len(over)); return 0
    if "--report" in argv:
        print("| # | Asset | Class | Tris | Budget | Over | LODs |\n|---|---|---|---|---|---|---|")
        for i, a in enumerate(over, 1):
            print("| %d | %s | %s | %d | %d | +%d | %s |" % (i, a["name"], a["cls"], a["tris"], a["budget"], a["tris"] - a["budget"], ",".join("LOD%d" % l for l in a["lods"]) or "none"))
        return 0
    new = [a for a in over if a["name"] not in allow and not a["lods"]]
    shown = over if "--all" in argv else over[:25]
    print("tri_budget: %d assets scanned, %d over budget (%d allowlisted)" % (len(inv), len(over), sum(1 for a in over if a["name"] in allow)))
    for a in shown:
        print("  %-40s %-7s %7d / %6d  (+%d)  LODs: %s%s" % (a["name"], a["cls"], a["tris"], a["budget"], a["tris"] - a["budget"], ",".join(map(str, a["lods"])) or "none", "" if a["name"] in allow else "  NEW"))
    if new:
        print("tri_budget: FAIL: new over-budget assets without LOD1 (fix, add LODs, or add to Tools/tri_budget_allowlist.txt with a reason):")
        for a in new:
            print("  " + a["name"])
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
