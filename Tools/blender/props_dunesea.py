"""Own_DuneSea_* props for the Singing Dunes (lane DUNESEA, 2026-12-16): the hero ROCK ISLAND (a wind-eroded sandstone island standing out of the sand: a mushroom tower with an
undercut neck, a slimmer pedestal, a hoodoo spire, a fluted wind-cut fin, a talus skirt and a half-buried toppled column drum) and two gnarled dead trees for the dry-lake grove.
Origin = footprint centre, lowest point on z=0, wind blows along Blender +Y (= Unity +Z). Roles: Sandstone / Strata / RedRockPale (textured sandstone), DeadWood.
Budgets (ART_STANDARDS): island <= 8k tris (landmark), trees <= 1.5k.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_dunesea.py"""
import sys, os, math, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from props_desert import B, tube, lathe
from props_rocks import lump
for k, v in dict(Sandstone=(0.62, 0.45, 0.30), Strata=(0.48, 0.31, 0.21), DeadWood=(0.46, 0.38, 0.30), RedRockPale=(0.74, 0.49, 0.32)).items(): C.PALETTE.setdefault(k, v)


def tower(b, cx, cy, rings, seg, seed, sy=0.78, rib=7, ribamp=0.07, noise=0.05, bands=None):
    """Lathe tower at (cx, cy): rings = [(z, r)] bottom to top; per-ring role from `bands`; squashed along Y (the wind-cut axis is Y)."""
    roles = ["Strata", "Sandstone", "Sandstone", "Strata", "Sandstone", "RedRockPale", "Sandstone", "RedRockPale"]
    bms = {r: b.get(r) for r in set(roles)}
    rnd = random.Random(seed); grid = []
    for (z, r) in rings:
        row = []
        for s in range(seg):
            a = s / seg * math.tau
            k = 1 + rnd.uniform(-noise, noise) + ribamp * math.cos(rib * a + seed) + 0.05 * math.sin(2.7 * a + z * 0.4)
            row.append((cx + math.cos(a) * r * k, cy + math.sin(a) * r * k * sy, z))
        grid.append(row)
    n = len(rings) - 1
    for i in range(n):
        role = (bands[i] if bands else roles[min(int(i / n * len(roles)), len(roles) - 1)])
        bm = b.get(role)
        for s in range(seg):
            s2 = (s + 1) % seg
            vs = [bm.verts.new(grid[i][s]), bm.verts.new(grid[i][s2]), bm.verts.new(grid[i + 1][s2]), bm.verts.new(grid[i + 1][s])]
            try: bm.faces.new(vs)
            except ValueError: pass
    bm = b.get("Sandstone")
    try: bm.faces.new([bm.verts.new(v) for v in grid[-1][::-1]])
    except ValueError: pass


def rock_island(seed=7):
    b = B()
    # main mushroom tower: broad foot, undercut neck, flared caprock with a flat top (hard layer over soft)
    tower(b, 0, 0, [(-0.6, 13.5), (1.5, 12.6), (4.0, 10.6), (6.2, 8.4), (8.0, 7.2), (9.6, 7.6), (11.0, 9.2), (12.4, 10.6), (14.2, 10.8), (15.4, 9.6), (15.9, 6.0), (16.0, 0.01)], 30, seed, bands=None)
    # slimmer pedestal to the north-west, and a hoodoo spire to the south-east
    tower(b, -15, -6, [(-0.6, 8.0), (2.0, 7.0), (4.6, 5.2), (6.6, 4.1), (8.4, 4.4), (9.8, 6.2), (11.0, 6.4), (11.8, 4.8), (12.0, 0.01)], 22, seed + 3, sy=0.8)
    tower(b, 13, 7, [(-0.6, 5.6), (3.0, 4.4), (7.0, 3.1), (10.5, 2.6), (13.0, 3.4), (14.4, 3.9), (15.2, 3.0), (15.5, 0.01)], 18, seed + 5, sy=0.9, rib=5, ribamp=0.1)
    # wind-cut fin lying along the wind (Y), fluted by lumps of decreasing size
    bm = b.get("Sandstone")
    for i, (cy, rz, ry) in enumerate([(-12, 3.2, 5.0), (-5, 4.8, 6.0), (2, 4.0, 5.5), (9, 2.6, 4.5)]):
        lump(bm, seed + i, (14 + 0.4 * i, cy - 4, rz * 0.7), (2.4 + 0.2 * i, ry, rz), rot=0.1 * i, noise=0.14, flat_top=0.6, flat_bot=-0.7, detail=2)
    # talus skirt, mostly sand-buried
    bs = b.get("Strata")
    rnd = random.Random(seed)
    for i in range(16):
        a = rnd.uniform(0, math.tau); r = rnd.uniform(11.0, 20.0)
        lump(bs if i % 3 else b.get("Sandstone"), seed * 10 + i, (math.cos(a) * r, math.sin(a) * r * 0.8 - 1.0, rnd.uniform(0.1, 0.8)), (rnd.uniform(1.2, 2.8), rnd.uniform(1.2, 2.8), rnd.uniform(0.8, 1.7)), rot=rnd.uniform(0, 3), noise=0.2, flat_bot=-0.6, detail=2)
    # half-buried toppled column drum (a hint that the island was a building once)
    bd = b.get("Sandstone")
    ring = [(-0.4, 1.6), (0.0, 1.9), (2.2, 1.9), (2.6, 1.6)]
    tmp = bmesh.new(); lathe(tmp, ring, 14, noise=0.03, seed=seed, cap_top=True, cap_bot=True)
    rot = math.radians(78); c, s = math.cos(rot), math.sin(rot)
    vm = {}
    for v in tmp.verts:
        x, y, z = v.co; vm[v] = bd.verts.new((x * c + z * s + 6.0 - 9.0, y - 17.0, -x * s + z * c + 1.0))
    for f in tmp.faces:
        try: bd.faces.new([vm[v] for v in f.verts])
        except ValueError: pass
    tmp.free()
    return b.finish("island")


def dead_tree_b(seed=21, h=4.6, forks=4):
    """Gnarled dead tree: a leaning, twisted trunk with a split crown and a few snapped limbs, a flared root plate."""
    b = B(); bm = b.get("DeadWood"); rnd = random.Random(seed)
    pts = [(0.0, 0.0, 0.0)]
    for i in range(1, 6):
        t = i / 5.0; pts.append((0.35 * math.sin(t * 2.4 + seed) * h * 0.1, 0.25 * math.cos(t * 1.9) * h * 0.1, h * 0.62 * t))
    tube(bm, pts, [0.36, 0.30, 0.25, 0.21, 0.17, 0.13], seg=7)
    top = Vector(pts[-1])
    for k in range(forks):
        ang = k / forks * math.tau + rnd.uniform(-0.4, 0.4); L = rnd.uniform(1.2, 2.2) * h * 0.5
        mid = top + Vector((math.cos(ang) * L * 0.4, math.sin(ang) * L * 0.4, L * 0.35))
        end = top + Vector((math.cos(ang) * L, math.sin(ang) * L, L * 0.7 + rnd.uniform(-0.3, 0.6)))
        tube(bm, [top - Vector((0, 0, 0.3)), mid, end], [0.13, 0.09, 0.03], seg=5)
    for k in range(2):
        j = pts[2 + k]; ang = rnd.uniform(0, math.tau)
        tube(bm, [j, (j[0] + math.cos(ang) * 0.7, j[1] + math.sin(ang) * 0.7, j[2] + 0.4), (j[0] + math.cos(ang) * 1.3, j[1] + math.sin(ang) * 1.3, j[2] + 0.55)], [0.08, 0.05, 0.02], seg=4)
    for i in range(6):   # root plate
        a = i / 6 * math.tau + rnd.uniform(-0.2, 0.2)
        tube(bm, [(0, 0, 0.35), (math.cos(a) * 0.7, math.sin(a) * 0.7, 0.12), (math.cos(a) * 1.5, math.sin(a) * 1.5, 0.02)], [0.2, 0.11, 0.04], seg=5)
    return b.finish(f"deadtreeb{seed}")


A = {"Own_DuneSea_RockIsland_01": lambda: rock_island(7),
     "Own_DuneSea_DeadTree_01": lambda: dead_tree_b(21, 4.8, 4),
     "Own_DuneSea_DeadTree_02": lambda: dead_tree_b(34, 3.6, 3)}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    out = f"{C.root()}/Assets/_Project/Art/Own/Desert"
    mp = f"{out}/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/DuneSea")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
