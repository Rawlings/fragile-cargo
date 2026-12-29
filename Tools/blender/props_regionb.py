"""Own_Desert_* REGION-B badlands/railway landmarks (lane REGION-B, 2026-12-15): steel-truss viaduct span with masonry abutments, rail track bay, water tower,
rock-cut tunnel portal, petrified logs, hoodoos. Origin = footprint centre, lowest point on z=0 (common.ground). Length of long pieces along Blender Y (= Unity +Z).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_regionb.py"""
import sys, os, math, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from props_desert import B, tube, lathe
from props_oasis import bx, pole, PAL  # registers oasis palette roles


def ring_log(b, length, r0, r1, seed, seg=10, cuts=3):
    """Fossil log: tapered lumpy tube lying along Y, broken into slabs with gaps, banded roles (ochre / bone / red)."""
    rnd = random.Random(seed); roles = ["Strata", "Bone", "Sandstone", "StoneDark"]
    n = 14; z = 0.0
    for part in range(cuts):
        y0 = -length / 2 + part * length / cuts + (0.08 * length if part else 0); y1 = -length / 2 + (part + 1) * length / cuts - 0.05 * length
        pts = []; rad = []
        for i in range(7):
            t = i / 6; y = y0 + (y1 - y0) * t; tt = (y + length / 2) / length
            pts.append((rnd.uniform(-0.05, 0.05), y, rnd.uniform(-0.04, 0.04)))
            rad.append((r0 + (r1 - r0) * tt) * (1 + rnd.uniform(-0.07, 0.07)))
        bm = b.get(roles[part % 2 + (1 if rnd.random() < 0.3 else 0)])
        rings = tube(bm, pts, rad, seg=seg, tip=False, up=(0, 0, 1))
        for rr in (rings[0], rings[-1]):
            try: b.get("Bone").faces.new([b.get("Bone").verts.new(v.co) for v in rr])
            except ValueError: pass
    # a knot + a stub branch
    tube(b.get("Strata"), [(0, 0.1 * length, r0 * 0.7), (r0 * 1.8, 0.1 * length, r0 * 1.0)], [r0 * 0.3, r0 * 0.15], seg=6)


def petrified_a():
    b = B(); ring_log(b, 7.5, 0.55, 0.38, 11); return b.finish("petr_a")
def petrified_b():
    b = B(); ring_log(b, 4.4, 0.48, 0.34, 23, cuts=2)
    ring_log_stub = tube(b.get("Strata"), [(0.9, 1.0, 0.3), (0.9, 2.4, 0.8)], [0.3, 0.12], seg=6)
    return b.finish("petr_b")


def hoodoo(seed, height, discs):
    """Hoodoo: broad talus foot, a fat banded column with a few soft shoulders and a mushroom caprock; leaned, lumpy, no lathe-regular look."""
    b = B(); rnd = random.Random(seed); bm = b.get("Sandstone")
    rings = [(0.0, 3.0), (0.5, 2.3), (1.2, 1.65)]
    z = 1.2; r = 1.5
    for i in range(discs):
        dz = height * 0.68 / discs; r = max(0.95, r + rnd.uniform(-0.25, 0.2))
        rings += [(z + dz * 0.2, r * 1.12), (z + dz * 0.55, r * 0.86), (z + dz * 0.9, r * 1.04)]
        z += dz
    rings += [(z + 0.15, 1.2), (z + 0.55, 1.95), (z + 1.0, 2.05), (z + 1.35, 1.3), (z + 1.5, 0.7)]
    lathe(bm, rings, 16, noise=0.1, seed=seed, cap_top=True, rib=3, rib_amp=0.12)
    for v in bm.verts:
        t = v.co.z / (height + 3.0); v.co.x += 0.9 * t * t + 0.18 * math.sin(v.co.z * 1.3 + seed); v.co.y += 0.35 * t * t
    return b.finish("hoodoo")


def hoodoo_a(): return hoodoo(5, 8.0, 4)
def hoodoo_b(): return hoodoo(9, 11.5, 6)
def hoodoo_c(): return hoodoo(14, 5.5, 3)


def water_tower():
    """Rusted railway water tower: timber legs with cross bracing, riveted tank with conical roof, swing spout, half the roof missing."""
    b = B(); wd = b.get("WoodDark"); ru = b.get("RustMetal"); st = b.get("StoneDark"); wd2 = b.get("Wood")
    h = 7.5
    for sx in (-1, 1):
        for sy in (-1, 1):
            pole(wd, (sx * 2.1, sy * 2.1, 0), (sx * 1.5, sy * 1.5, h), 0.22, seg=6)
            bx(st, (sx * 2.1, sy * 2.1, 0.25), (0.9, 0.9, 0.5))
    for z in (2.4, 5.0):
        k = 1.0 - 0.1 * z / 2.4 * 0.3
        for (a, c) in (((-2, -2), (2, -2)), ((2, -2), (2, 2)), ((2, 2), (-2, 2)), ((-2, 2), (-2, -2))):
            pole(wd2, (a[0] * k, a[1] * k, z), (c[0] * k, c[1] * k, z), 0.08, seg=4)
    for (a, c) in (((-2.1, -2.1, 0.3), (1.5, -1.5, 5.0)), ((2.1, -2.1, 0.3), (-1.5, -1.5, 5.0)), ((2.1, 2.1, 0.3), (-1.5, 1.5, 5.0)), ((-2.1, 2.1, 0.3), (1.5, 1.5, 5.0))):
        pole(wd2, a, c, 0.06, seg=4)
    bx(wd, (0, 0, h + 0.15), (3.8, 3.8, 0.3))
    tube(ru, [(0, 0, h + 0.3), (0, 0, h + 3.4)], [2.15, 2.15], seg=14, tip=False)
    for z in (h + 0.9, h + 1.9, h + 2.8): tube(wd2, [(0, 0, z), (0, 0, z + 0.1)], [2.22, 2.22], seg=14, tip=False)
    tube(ru, [(0, 0, h + 3.4), (0.4, 0.2, h + 4.7)], [2.3, 0.15], seg=14, tip=False)   # leaning cone roof (tip)
    tube(ru, [(2.0, 0, h + 0.8), (3.2, 0.2, h + 0.4), (3.9, 0.3, h - 1.6)], [0.22, 0.2, 0.2], seg=6)   # spout
    return b.finish("water_tower")


def truss_span():
    """Riveted steel Warren-truss railway span (62 m x 5.2 m x 5.5 m high) on two masonry abutments reaching 6 m below the deck; rails and sleepers on the deck."""
    b = B(); ru = b.get("RustMetal"); st = b.get("StoneDark"); sd = b.get("Stone"); wd = b.get("WoodDark")
    L = 62.0; Z0 = 6.0   # deck underside at z = Z0
    for s in (-1, 1):
        bx(sd, (0, s * (L / 2 + 2.5), Z0 / 2), (6.2, 8.0, Z0 + 0.4), taper=0.9)          # abutment masses (buried in the terrain)
        bx(st, (0, s * (L / 2 + 0.2), Z0 + 0.35), (6.4, 3.0, 0.9))                       # bearing course
    for s in (-1, 1): bx(ru, (s * 2.4, 0, Z0 + 0.35), (0.35, L, 0.7))                    # bottom chords
    for s in (-1, 1): bx(ru, (s * 2.4, 0, Z0 + 4.7), (0.3, L, 0.5))                      # top chords
    n = 14
    for s in (-1, 1):
        for i in range(n):
            y0 = -L / 2 + i * L / n; y1 = y0 + L / n; zb, zt = Z0 + 0.5, Z0 + 4.6
            a, c = (y0, zb), (y0 + (y1 - y0) * 0.5, zt) if i % 2 == 0 else (y0, zt)
            pa = (s * 2.4, y0, zb if i % 2 == 0 else zt); pc = (s * 2.4, y0 + L / n / 2, zt if i % 2 == 0 else zb)
            pole(ru, pa, pc, 0.09, seg=4)
            pd = (s * 2.4, y1, zb if i % 2 == 0 else zt)
            pole(ru, pc, pd, 0.09, seg=4)
            if i % 2 == 0: pole(ru, (s * 2.4, y0, zb), (s * 2.4, y0, zt), 0.1, seg=4)
        pole(ru, (s * 2.4, L / 2, Z0 + 0.5), (s * 2.4, L / 2, Z0 + 4.6), 0.1, seg=4)
    for i in range(0, n + 1, 2):
        y = -L / 2 + i * L / n
        bx(ru, (0, y, Z0 + 4.65), (4.9, 0.14, 0.14)); bx(ru, (0, y, Z0 + 0.1), (4.9, 0.3, 0.3))    # cross beams
    bx(wd, (0, 0, Z0 + 0.95), (4.4, L, 0.22))                                                # deck
    for i in range(int(L / 0.7)):
        bx(wd, (0, -L / 2 + 0.35 + i * 0.7, Z0 + 1.2), (2.7, 0.24, 0.2))
    for s in (-1, 1): bx(ru, (s * 0.72, 0, Z0 + 1.42), (0.11, L, 0.18))
    bx(ru, (2.1, -14, Z0 + 1.2), (0.6, 3.0, 0.1), rot=0.2)   # a hanging buckled plate
    return b.finish("truss")


def rail_bay():
    """12 m railbed bay: ballast mound, 17 sleepers (a few missing/tilted), two rails (one bent up at the end)."""
    b = B(); wd = b.get("WoodDark"); ru = b.get("RustMetal"); st = b.get("Stone"); rnd = random.Random(4)
    bx(st, (0, 0, 0.12), (3.4, 12.0, 0.3), taper=0.8)
    for i in range(17):
        if i in (6, 11): continue
        bx(wd, (rnd.uniform(-0.06, 0.06), -5.9 + i * 0.73, 0.36), (2.5, 0.22, 0.17), rot=rnd.uniform(-0.04, 0.04))
    for s in (-1, 1): bx(ru, (s * 0.72, 0, 0.52), (0.1, 12.0, 0.16))
    return b.finish("rail")


def portal():
    """Rock-cut tunnel portal: 16.5 m opening between two masonry piers, a rough stone arch with keystone, and an overburden mass above (blends into the cutting walls). Runs 9 m deep."""
    b = B(); sd = b.get("Stone"); st = b.get("StoneDark"); ss = b.get("Sandstone"); sr = b.get("Strata"); rnd = random.Random(8)
    W = 8.4; D = 9.0; Hp = 5.6
    for s in (-1, 1):
        for k in range(5):
            bx(sd if k % 2 else st, (s * (W + 1.5), 0, 0.55 + k * 1.1), (3.2 - 0.1 * k, D, 1.15), rot=rnd.uniform(-0.02, 0.02))   # coursed masonry pier
        bx(st, (s * (W + 1.6), 0, 0.2), (4.0, D + 1.0, 0.5))
    # arch voussoirs
    n = 14
    for i in range(n + 1):
        a = math.pi * i / n; ca, sa = math.cos(a), math.sin(a)
        c = (ca * (W + 0.4), 0, Hp + sa * 3.4)
        bx(sd if i % 2 else st, c, (1.4, D + 0.3, 1.5), ry=-(a - math.pi / 2) * 0.0, rot=0.0)
    bx(ss, (0, 0, Hp + 3.9 + 0.8), (2.0, D + 0.8, 1.8))                                       # keystone
    bx(sr, (0, 0, Hp + 6.3), (W * 2 + 7.5, D + 1.5, 3.6), taper=0.92)                         # overburden
    bx(ss, (0, 0, Hp + 8.4), (W * 2 + 5.0, D + 3.0, 2.2), taper=0.85)
    for i in range(12):                                                                      # fallen blocks
        bx(st, ((1 if i % 2 else -1) * rnd.uniform(W + 1.5, W + 6), rnd.uniform(-D, D) * 1.4, 0.4), (rnd.uniform(0.5, 1.2),) * 3, rot=rnd.uniform(0, 3))
    return b.finish("portal")


A = {"Own_Desert_PetrifiedLog_01": petrified_a, "Own_Desert_PetrifiedLog_02": petrified_b, "Own_Desert_Hoodoo_01": hoodoo_a, "Own_Desert_Hoodoo_02": hoodoo_b,
     "Own_Desert_Hoodoo_03": hoodoo_c, "Own_Desert_RailTower_01": water_tower, "Own_Desert_TrussSpan_01": truss_span, "Own_Desert_RailBay_01": rail_bay,
     "Own_Desert_RailPortal_01": portal}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Desert")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
