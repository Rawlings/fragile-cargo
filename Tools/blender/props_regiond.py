"""Own_Desert_* REGION-D badlands props (lane BADLANDS, 2026-12-16): wind-sculpted yardangs (streamlined layered ridges for the dune sea), dry-river cobble drifts
(smooth water-rounded stones, banded), a bleached driftwood snag. Origin = footprint centre, lowest point on z=0, long axis along Blender Y (= Unity +Z).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_regiond.py"""
import sys, os, math, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, noise as mn
from props_desert import B, tube
from props_challenges import T, TEX
TEX.update(RedRock=3.5, RedRockDark=3.5, RedRockPale=3.5, RedRockMaroon=3.5)
C.PALETTE.setdefault('RedRockMaroon', (0.42, 0.18, 0.14))
for k_, v_ in dict(RedRock=(0.55, 0.27, 0.16), RedRockDark=(0.34, 0.16, 0.10), RedRockPale=(0.74, 0.49, 0.32)).items(): C.PALETTE.setdefault(k_, v_)
for k, v in dict(Sandstone=(0.62, 0.45, 0.30), Strata=(0.48, 0.31, 0.21), Bone=(0.58, 0.51, 0.40), DeadWood=(0.46, 0.38, 0.30)).items(): C.PALETTE.setdefault(k, v)


def n3(x, y, z, s): return mn.noise(Vector((x + s * 17.3, y + s * 5.1, z + s * 9.7)))


def yardang(seed, L, W, H, bands=9):
    """Wind-carved yardang (HORIZON rework): a streamlined, upturned-boat ridge. Tall blunt windward nose (+Y) with a steep face, crest sloping down to a long low tail, steep fluted flanks
    (scalloped by along-wind grooves) over a flared talus skirt. Real strata: flat horizontal rock bands (role by height, not per-face noise) with harder cap ledges that undercut the softer layers.
    Origin footprint centre, z = 0 at the lowest point."""
    b = T()
    ex, ey = W * 1.15, L * 0.62; nx, ny = 36, 80
    def h(x, y):
        u = min(1.0, max(0.0, y / L + 0.5))                                  # 0 tail .. 1 nose
        nose = 1.0 if u < 0.88 else max(0.0, 1.0 - ((u - 0.88) / 0.12) ** 2.2) ** 0.5
        wid = W * 0.5 * (0.30 + 0.70 * min(1.0, u / 0.35) ** 0.7) * (1.0 + 0.07 * math.sin(y * 1.9 + seed) + 0.04 * math.sin(y * 4.3 + seed * 2.0))   # tapering tail, fluted flanks
        s = abs(x) / max(wid, 1e-3)
        crest = H * (0.22 + 0.78 * u ** 1.15) * nose
        body = max(0.0, 1.0 - s ** 3.2) ** 0.55                              # steep walls, rounded shoulders
        skirt = 0.16 * max(0.0, 1.0 - max(0.0, s - 0.9) / 0.9) ** 2.0 * crest   # flared talus apron
        raw = crest * body * (0.96 + 0.08 * n3(x * 0.3, y * 0.15, 0, seed)) + skirt
        q = H / 6.0; st = math.floor(raw / q) * q; f = raw / q - math.floor(raw / q)
        ledge = st + q * min(1.0, f * 1.6) ** 0.35                         # hard cap rock: flat shelf then a fast rise (undercut look on the flanks)
        side = min(1.0, s * 1.2)
        r = raw * (1.0 - 0.55 * side) + ledge * (0.55 * side)                # ridge top stays smooth, flanks are terraced
        return max(0.0, r + 0.06 * n3(x * 1.7, y * 1.7, r, seed + 2) * (1 if r > 0.05 else 0))
    grid = []
    for i in range(nx + 1):
        row = []
        for j in range(ny + 1):
            x = (i / nx - 0.5) * 2 * ex; y = (j / ny - 0.5) * 2 * ey * 0.8
            row.append((x, y, h(x, y)))
        grid.append(row)
    layers = ("RedRockDark", "RedRock", "RedRock", "RedRockMaroon", "RedRock", "RedRockDark")   # no Pale/Cream: those read as glowing yellow stripes on the steep flanks
    for i in range(nx):
        for j in range(ny):
            vs = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
            zc = sum(v[2] for v in vs) / 4
            if zc < 0.03 and max(v[2] for v in vs) < 0.03: continue
            k = int(zc / max(H, 0.1) * 6.0) % len(layers)             # flat horizontal bands
            bm = b.get(layers[k])
            try: bm.faces.new([bm.verts.new(v) for v in vs])
            except ValueError: pass
    bm = b.get("RedRockDark"); bot = [[bm.verts.new((x, y, -0.4)) for (x, y, z) in row] for row in grid]
    for i in range(nx):
        for j in range(ny):
            try: bm.faces.new((bot[i][j], bot[i][j + 1], bot[i + 1][j + 1], bot[i + 1][j]))
            except ValueError: pass
    for (rows, rev) in (([(i, 0) for i in range(nx + 1)], False), ([(i, ny) for i in range(nx + 1)], True), ([(0, j) for j in range(ny + 1)], True), ([(nx, j) for j in range(ny + 1)], False)):
        for a_, b_ in zip(rows[:-1], rows[1:]):
            v0 = bm.verts.new(grid[a_[0]][a_[1]]); v1 = bm.verts.new(grid[b_[0]][b_[1]]); v2 = bot[b_[0]][b_[1]]; v3 = bot[a_[0]][a_[1]]
            try: bm.faces.new((v0, v1, v2, v3) if not rev else (v1, v0, v3, v2))
            except ValueError: pass
    return b.finish(f"yardang{seed}")


def cobbles(seed, n=14, spread=2.2):
    b = B(); rnd = random.Random(seed); roles = ["Sandstone", "Strata", "Bone", "Sandstone"]
    for k in range(n):
        r = rnd.uniform(0.18, 0.62) * (1.4 if k < 3 else 1.0); x, y = rnd.gauss(0, spread * .5), rnd.gauss(0, spread * .5)
        bm = b.get(roles[rnd.randrange(4)]); tmp = bmesh.new(); bmesh.ops.create_icosphere(tmp, subdivisions=2, radius=1.0)
        sq = rnd.uniform(0.45, 0.7); ph = rnd.uniform(0, 6)
        for v in tmp.verts:
            w = 1 + 0.12 * math.sin(v.co.x * 3 + ph) * math.cos(v.co.y * 2.4 + ph)
            v.co = Vector((v.co.x * r * 1.2 * w + x, v.co.y * r * w + y, v.co.z * r * sq * w + r * sq * 0.55))
        mp = {}
        for f in tmp.faces:
            try: bm.faces.new([bm.verts.new(v.co) for v in f.verts])
            except ValueError: pass
        tmp.free()
    return b.finish(f"cobbles{seed}")


def snag(seed):
    b = B(); rnd = random.Random(seed); wb = b.get("DeadWood")
    pts = [(rnd.uniform(-.1, .1), -1.9 + i * 0.55, 0.22 + 0.12 * math.sin(i * 1.3) + rnd.uniform(-.05, .05)) for i in range(8)]
    tube(wb, pts, [0.20, 0.22, 0.2, 0.18, 0.16, 0.13, 0.1, 0.05], seg=7)
    for k in range(3):
        o = pts[2 + k * 2]; ang = rnd.uniform(-1, 1)
        tube(wb, [o, (o[0] + math.cos(ang) * 0.7, o[1] + rnd.uniform(-.3, .3), o[2] + 0.6), (o[0] + math.cos(ang) * 1.2, o[1] + rnd.uniform(-.4, .4), o[2] + 1.0)], [0.09, 0.06, 0.02], seg=5)
    for i in range(6):   # root flare
        a = i / 6 * math.tau
        tube(wb, [(0, -1.9, 0.25), (math.cos(a) * .55, -1.9 + math.sin(a) * .55, 0.1), (math.cos(a) * .95, -1.9 + math.sin(a) * .95, 0.18)], [0.15, 0.09, 0.03], seg=5)
    return b.finish(f"snag{seed}")


A = {"Own_Desert_Yardang_01": lambda: yardang(3, 15.0, 4.6, 4.6), "Own_Desert_Yardang_02": lambda: yardang(8, 22.0, 6.5, 6.8, 11),
     "Own_Desert_Yardang_03": lambda: yardang(12, 10.0, 3.6, 3.2, 7), "Own_Desert_RiverCobbles_01": lambda: cobbles(5), "Own_Desert_RiverCobbles_02": lambda: cobbles(9, 22, 3.4),
     "Own_Desert_Driftwood_01": lambda: snag(4), "Own_Desert_Driftwood_02": lambda: snag(11)}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Desert")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
