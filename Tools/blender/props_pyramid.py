"""Own_Pyramid_*: sandstone Egyptian ruin kit for the desert ziggurat (obelisks, colossus, jackal head, gate, parapet + damage variants, pillars, braziers, banner, stairs, wall block).
Deterministic. Origin = base centre (ground() snaps lowest point to z=0). Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_pyramid.py
Exports Assets/_Project/Art/Own/Pyramid/*.fbx, sheets to Logs/blender/Pyramid/. Roles: Sandstone, Strata, Hiero (dark carved glyphs), Gold, Flame (emissive in Unity), RedPaint, WoodDark."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
import props_desert as D
from props_desert import B, lathe

C.PALETTE.update(Hiero=(0.30, 0.20, 0.13), Gold=(0.78, 0.58, 0.20), Flame=(1.0, 0.55, 0.12), RedPaint=(0.55, 0.14, 0.10))


def box(bm, c, size, yaw=0.0, tilt=0.0): D.box(bm, c, size, yaw, tilt)


def frustum(bm, c, w0, d0, w1, d1, h):
    """Four-sided tapered block, centre of base c, base w0 x d0, top w1 x d1."""
    z0, z1 = c[2], c[2] + h
    p = [[bm.verts.new((c[0] + sx * w, c[1] + sy * d, z)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for (w, d, z) in ((w0 / 2, d0 / 2, z0), (w1 / 2, d1 / 2, z1))]
    for i in range(4): bm.faces.new((p[0][i], p[0][(i + 1) % 4], p[1][(i + 1) % 4], p[1][i]))
    bm.faces.new(p[0][::-1]); bm.faces.new(p[1])


def hull(bm, pts):
    vs = [bm.verts.new(p) for p in pts]
    r = bmesh.ops.convex_hull(bm, input=vs)
    bmesh.ops.delete(bm, geom=r["geom_interior"], context='VERTS')


def glyphs(hb, x0, x1, z0, z1, y, rnd, side=-1, rows=2, cell=0.28, depth=0.05):
    """Rows of small raised dark glyph blocks on a face at y (side -1 = faces -Y, +1 = +Y)."""
    gh = (z1 - z0) / rows
    for r in range(rows):
        x = x0 + 0.1
        while x < x1 - 0.2:
            w = rnd.choice((0.08, 0.12, 0.16)); h = rnd.uniform(0.35, 0.8) * gh
            if rnd.random() < 0.85:
                box(hb, (x + w / 2, y + side * depth / 2, z0 + r * gh + gh / 2 + rnd.uniform(-0.03, 0.03)), (w, depth, h))
                if rnd.random() < 0.3: box(hb, (x + w / 2, y + side * depth / 2, z0 + r * gh + gh * 0.5), (w + 0.1, depth, 0.04))
            x += cell * rnd.uniform(0.8, 1.2)
        box(hb, ((x0 + x1) / 2, y + side * depth / 2, z0 + (r + 1) * gh - 0.02), (x1 - x0, depth, 0.04))


def obelisk(h, base, seed):
    rnd = random.Random(seed); b = B(); sa = b.get("Sandstone"); hb = b.get("Hiero"); gd = b.get("Gold")
    frustum(sa, (0, 0, 0), base * 2.3, base * 2.3, base * 1.9, base * 1.9, 0.5)
    frustum(sa, (0, 0, 0.5), base * 1.7, base * 1.7, base * 1.5, base * 1.5, 0.4)
    sh = h * 0.86; frustum(sa, (0, 0, 0.9), base, base, base * 0.62, base * 0.62, sh)
    frustum(gd, (0, 0, 0.9 + sh), base * 0.62, base * 0.62, 0.0, 0.0, base * 0.62 * 1.1)
    for ang in range(4):   # glyph columns on each face
        for col in (-0.18, 0.18):
            n = int(sh / 0.7)
            for i in range(n):
                t = i / n; z = 1.4 + t * (sh - 1.0); wdt = base * (1 - 0.38 * t) * 0.5
                gw = rnd.choice((0.1, 0.14)); gh = rnd.uniform(0.25, 0.5)
                g = bmesh.new(); box(g, (col * wdt * 2 * 0.8, -wdt - 0.01, z), (gw, 0.05, gh)); g.normal_update()
                rot = ang * math.pi / 2
                for v in g.verts: v.co = Vector((v.co.x * math.cos(rot) - v.co.y * math.sin(rot), v.co.x * math.sin(rot) + v.co.y * math.cos(rot), v.co.z))
                m = {v: hb.verts.new(v.co) for v in g.verts}
                for f in g.faces: hb.faces.new([m[v] for v in f.verts])
                g.free()
    return b.finish("obelisk")


def obelisk_big(): return obelisk(14.0, 1.5, 1)
def obelisk_small(): return obelisk(6.5, 0.8, 2)


def jackal_head():
    """Anubis-style jackal head on a plinth, facing -Y. ~4.5 m tall."""
    b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); hb = b.get("Hiero"); gd = b.get("Gold")
    frustum(sa, (0, 0, 0), 2.2, 2.2, 1.8, 1.8, 1.2)
    box(st, (0, 0, 1.3), (2.3, 2.3, 0.2)); frustum(sa, (0, 0, 1.4), 1.5, 1.2, 1.3, 1.0, 0.7)       # neck
    hull(sa, [(x * 0.65, y, z) for x in (-1, 1) for (y, z) in ((0.45, 2.1), (0.45, 3.0), (-0.45, 3.1), (-0.5, 2.15))])   # skull
    hull(sa, [(x * w, y, z) for x, w in ((-1, 0.38), (1, 0.38)) for (y, z) in ((-0.4, 2.9), (-0.4, 2.45), (-1.7, 2.55), (-1.7, 2.7))] + [(x * 0.14, -1.85, 2.62) for x in (-1, 1)])  # snout
    hull(hb, [(x * 0.14 + dx, -1.88 + dy, 2.55 + dz) for x in (-1, 1) for dx, dy, dz in ((0, 0, 0), (0.0, 0.1, 0.15))] + [(0, -1.86, 2.78)])   # nose
    for x in (-1, 1):
        hull(sa, [(x * 0.35, 0.3, 3.0), (x * 0.65, 0.3, 3.0), (x * 0.55, 0.15, 4.6), (x * 0.4, 0.2, 4.6)])   # tall ears
        hull(hb, [(x * 0.42, 0.18, 3.1), (x * 0.57, 0.18, 3.1), (x * 0.5, 0.12, 4.2)])
        box(hb, (x * 0.36, -0.42, 2.85), (0.2, 0.1, 0.1))                                                  # eyes
    box(gd, (0, -0.3, 1.75), (2.0, 0.3, 0.25))                                                              # collar
    for i in range(7): box(gd, (-0.8 + i * 0.27, -0.46, 1.5), (0.14, 0.1, 0.3))
    return b.finish("jackal")


def colossus():
    """Seated pharaoh colossus facing -Y, 11 m tall on 2 m throne block; the summit pair is two instances (mirror one by scale x=-1 is NOT needed: symmetric)."""
    b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); hb = b.get("Hiero"); gd = b.get("Gold")
    frustum(st, (0, 0, 0), 7.5, 8.5, 7.0, 8.0, 1.8)                                      # plinth
    hull(sa, [(x * 2.8, y, z) for x in (-1, 1) for (y, z) in ((3.4, 1.8), (3.4, 6.0), (-3.0, 6.0), (-3.0, 1.8))])    # throne block
    hull(sa, [(x * 2.0, y, z) for x in (-1, 1) for (y, z) in ((3.4, 6.0), (3.4, 9.6), (2.0, 10.0), (2.0, 6.0))])    # throne back (stele, shorter than the head)
    for x in (-1, 1):
        box(sa, (x * 1.3, -1.4, 3.6), (1.5, 3.2, 1.6))                                   # thighs
        box(sa, (x * 1.3, -3.0, 2.7), (1.35, 1.0, 1.8))                                  # shins
        box(sa, (x * 1.3, -3.7, 1.95), (1.4, 1.8, 0.3))                                  # feet
        box(sa, (x * 2.1, -0.8, 5.2), (0.9, 0.9, 1.0))                                   # fists on knees... arms
        box(sa, (x * 2.5, 0.3, 6.6), (1.0, 1.1, 3.0))                                    # upper arms
        box(sa, (x * 2.3, -0.9, 4.7), (0.9, 2.2, 0.8))                                   # forearms
    frustum(sa, (0, 0.3, 4.4), 3.6, 2.2, 3.0, 2.0, 3.6)                                  # torso
    box(sa, (0, 0.3, 8.0), (4.6, 2.2, 1.0))                                              # shoulders
    box(gd, (0, -0.85, 7.0), (3.0, 0.2, 0.7))                                            # usekh collar
    frustum(sa, (0, 0.3, 8.4), 1.0, 1.0, 0.9, 0.9, 0.5)                                  # neck
    hull(sa, [(x * 0.95, y, z) for x in (-1, 1) for (y, z) in ((0.9, 8.8), (0.9, 10.7), (-0.8, 10.8), (-0.9, 8.9))])  # head
    hull(sa, [(x * w, y, z) for x, w in ((-1, 1.5), (1, 1.5)) for (y, z) in ((1.1, 8.0), (1.1, 11.3), (-0.95, 11.5), (-1.0, 10.6))] + [(x * 0.95, -1.0, 10.6) for x in (-1, 1)])  # nemes
    for x in (-1, 1): hull(gd, [(x * 1.0, -1.0, 8.4), (x * 1.55, -0.2, 8.4), (x * 1.5, -0.2, 11.3), (x * 1.0, -1.0, 10.6)])  # nemes stripe lappets
    box(hb, (0, -0.92, 10.1), (1.1, 0.1, 0.12)); box(hb, (-0.35, -0.92, 9.7), (0.2, 0.1, 0.12)); box(hb, (0.35, -0.92, 9.7), (0.2, 0.1, 0.12))
    box(hb, (0, -0.95, 9.2), (0.3, 0.2, 0.6)); box(gd, (0, -1.0, 8.95), (0.3, 0.3, 0.4))                      # nose / beard
    box(gd, (0, -1.0, 11.5), (0.3, 0.2, 0.5))                                                                # uraeus
    glyphs(hb, -3.4, 3.4, 0.4, 1.4, -4.25, random.Random(5), rows=1)
    return b.finish("colossus")


def gate():
    """Temple gate straddling the road: two 4 m pylons 14 m clear apart, 17 m tall, lintel + cornice + gold sun disc. Passage along Y, 14 m clear, 11 m headroom."""
    rnd = random.Random(9); b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); hb = b.get("Hiero"); gd = b.get("Gold")
    for x in (-1, 1):
        cx = x * 9.0
        frustum(sa, (cx, 0, 0), 5.0, 4.5, 3.9, 3.6, 17.0)
        box(st, (cx, 0, 0.5), (5.4, 4.9, 1.0)); box(st, (cx, 0, 17.35), (4.6, 4.0, 0.7))
        glyphs(hb, cx - 1.6, cx + 1.6, 3.0, 14.5, -2.05, rnd, rows=6, cell=0.45, depth=0.07)
        for i in range(4): box(hb, (cx + (i - 1.5) * 0.8, -2.04, 15.8), (0.5, 0.1, 0.9))                       # relief band
        for sy in (-1.0, 1.0): box(sa, (cx, sy * 2.0, 17.8), (3.6, 0.5, 0.5))
    box(sa, (0, 0, 11.0), (14.2, 3.4, 2.4)); box(st, (0, 0, 13.3), (14.8, 3.8, 0.6))
    box(st, (0, 0, 10.7), (14.0, 3.6, 0.5)); glyphs(hb, -6.8, 6.8, 10.9, 12.2, -1.72, rnd, rows=1, cell=0.4, depth=0.06)
    lathe_bm = gd; rings = [(0, 1.6), (0.18, 1.55), (0.3, 1.0), (0.3, 0.0)]
    bm = bmesh.new(); lathe(bm, rings, 14, cap_top=False); bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=__import__('mathutils').Euler((math.pi / 2, 0, 0)).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, -1.9, 12.4), verts=bm.verts)
    m = {v: gd.verts.new(v.co) for v in bm.verts}
    for f in bm.faces: gd.faces.new([m[v] for v in f.verts])
    bm.free()
    return b.finish("gate")


def parapet(variant):
    """1.5 x 1.2 x 3 m (X thickness 1.5, Y height... authored as W=3 along X, D=1.2 thick Y, H=1.5 tall? see PARAPET below). Pure convex hull per variant so it doubles as a physics piece (MeshCollider convex)."""
    rnd = random.Random(40 + variant); b = B(); sa = b.get("Sandstone")
    L, T, H = 3.0, 1.2, 1.5   # length along X, thickness along Y, height Z
    ch = [0.0, 0.18, 0.5][variant]
    pts = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            top = H - (rnd.uniform(0.25, 0.7) if variant == 2 and sx * sy > 0 else (rnd.uniform(0.15, 0.3) if variant == 1 and sx > 0 else 0))
            for z in (0, top):
                inset = ch * rnd.uniform(0.3, 1.0) if z else 0.04
                pts.append((sx * (L / 2 - inset * 0.6) + rnd.uniform(-0.03, 0.03), sy * (T / 2 - inset * 0.5) + rnd.uniform(-0.02, 0.02), z))
    pts += [(sx * (L / 2 - 0.12), sy * (T / 2 - 0.1), 0.0) for sx in (-1, 1) for sy in (-1, 1)]
    hull(sa, pts)
    return b.finish(f"parapet_{variant}")


def parapet_a(): return parapet(0)
def parapet_b(): return parapet(1)
def parapet_c(): return parapet(2)


def pillar(broken):
    rnd = random.Random(21); b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); hb = b.get("Hiero")
    h = 7.0 if not broken else 3.6
    rings = [(0, 0.95), (0.35, 0.95), (0.35, 0.78), (0.6, 0.72), (h - 0.9, 0.62)]
    if not broken: rings += [(h - 0.7, 0.66), (h - 0.55, 0.9), (h, 0.95)]
    else: rings += [(h - 0.25, 0.6), (h, 0.5)]
    bm = b.get("Sandstone"); lathe(bm, rings, 10, noise=0.02 if broken else 0.0, seed=3, cap_top=True, cap_bot=True)
    if broken:   # jagged top
        for v in bm.verts:
            if v.co.z > h - 0.01: v.co.z += rnd.uniform(-0.35, 0.3)
        box(sa, (2.0, 0.3, 0.45), (1.1, 1.0, 0.9), yaw=0.5); box(sa, (2.9, -0.5, 0.35), (0.9, 0.9, 0.7), yaw=1.2)    # fallen drums
    else:
        for i in range(5): box(hb, (0, -0.64, 1.2 + i * 1.0), (0.2 + (i % 2) * 0.15, 0.08, 0.5))
        box(st, (0, 0, h + 0.15), (2.1, 2.1, 0.3))
    return b.finish("pillar_broken" if broken else "pillar")


def brazier():
    """Stone pedestal + bowl with flame tongues (role Flame is emissive in Unity). 1.9 m total."""
    b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); fl = b.get("Flame"); gd = b.get("Gold")
    lathe(sa, [(0, 0.55), (0.12, 0.55), (0.12, 0.38), (0.9, 0.28), (1.0, 0.45)], 10, cap_bot=True, cap_top=False)
    lathe(gd, [(1.0, 0.45), (1.05, 0.62), (1.25, 0.7), (1.3, 0.62), (1.2, 0.5), (1.1, 0.0)], 12, cap_top=False)
    # SUMMITFX: no modelled flame (the cone read as candy corn). The bowl holds a bed of dark coals with a few glowing lumps; the fire itself is runtime flame cards + embers + a flickering light (DesertPyramidDress.AddFlame).
    hi = b.get("Hiero"); rnd = random.Random(5)
    lathe(hi, [(1.10, 0.0), (1.13, 0.44), (1.20, 0.50), (1.27, 0.34), (1.31, 0.14), (1.32, 0.0)], 12, cap_top=True, cap_bot=False)
    for i in range(7):
        a_ = rnd.uniform(0, math.tau); r_ = rnd.uniform(0.05, 0.34)
        lumps = bmesh.new(); lathe(lumps, [(0.0, 0.0), (0.0, 0.09), (0.07, 0.07), (0.1, 0.0)], 6, cap_top=False, cap_bot=False)
        m = {v: fl.verts.new((v.co.x + math.cos(a_) * r_, v.co.y + math.sin(a_) * r_, v.co.z + 1.22)) for v in lumps.verts}
        for f in lumps.faces: fl.faces.new([m[v] for v in f.verts])
        lumps.free()
    return b.finish("brazier")


def banner():
    """6.5 m pole with crossbar, red cloth banner and a gold sun disc finial."""
    b = B(); wd = b.get("WoodDark"); rp = b.get("RedPaint"); gd = b.get("Gold"); st = b.get("Strata")
    frustum(st, (0, 0, 0), 0.9, 0.9, 0.6, 0.6, 0.5)
    lathe(wd, [(0.5, 0.11), (6.2, 0.07)], 8, cap_top=True)
    box(wd, (0, 0, 5.65), (1.7, 0.08, 0.1))
    box(rp, (0, -0.02, 4.55), (1.4, 0.04, 1.9))
    for i in range(3): hull(rp, [(-0.7 + i * 0.47 + dx, -0.02 + dy, z) for dx in (0.0, 0.46) for dy in (-0.02, 0.02) for z in (3.6, 3.62)] + [(-0.47 + i * 0.47 + 0.7 - 0.7 + 0.23, 0.0, 3.1)] if False else [])
    bm = bmesh.new(); lathe(bm, [(0, 0.42), (0.06, 0.4), (0.1, 0.2), (0.1, 0.0)], 14, cap_top=False)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=__import__('mathutils').Euler((math.pi / 2, 0, 0)).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, -0.05, 6.55), verts=bm.verts)
    m = {v: gd.verts.new(v.co) for v in bm.verts}
    for f in bm.faces: gd.faces.new([m[v] for v in f.verts])
    bm.free()
    box(gd, (0, -0.03, 4.0), (1.4, 0.05, 0.12)); box(gd, (0, -0.03, 4.55), (0.5, 0.05, 0.5), yaw=0.0, tilt=0.0)
    return b.finish("banner")


def stairs():
    """Broad stone stair, 5 m wide, 8 steps of 0.35 rise x 0.6 run (2.8 m rise over 4.8 m); top edge at +Y end, solid fill underneath."""
    b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); rnd = random.Random(2)
    for i in range(8):
        h = 0.35 * (i + 1); box(sa, (0, 0.3 + i * 0.6, h / 2), (5.0, 0.6, h))
        box(st, (0, 0.3 + i * 0.6 - 0.28, h - 0.04), (5.0, 0.04, 0.08))
    for x in (-1, 1): box(st, (x * 2.65, 2.4, 1.0), (0.3, 4.9, 2.0), tilt=0.0); box(sa, (x * 2.65, 2.4, 2.05), (0.4, 5.0, 0.1))
    return b.finish("stairs")


def wall_block():
    """Hieroglyph-band wall segment 6 m long (X, tileable end to end), 3.2 m high, 0.9 thick."""
    rnd = random.Random(6); b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); hb = b.get("Hiero")
    box(sa, (0, 0, 1.4), (6.0, 0.9, 2.8)); box(st, (0, 0, 0.12), (6.0, 1.0, 0.24)); box(st, (0, 0, 3.05), (6.0, 1.0, 0.3))
    for i in range(1, 3): box(hb, (-3 + i * 2, -0.46, 1.4), (0.04, 0.02, 2.4))
    glyphs(hb, -2.9, 2.9, 0.5, 2.5, -0.45, rnd, rows=3, cell=0.34)
    return b.finish("wall_block")


def capstone():
    """Golden shrine roof for the summit: sandstone architrave ring (29.6 m outside, 19.6 m inside, rests on four obelisk tops 12.3 m from the centre), two plinth steps, a stepped GOLD pyramidion with
    strata bands, and a gold sun-disc finial. Origin = underside of the ring. ~22 m tall. Visual landmark seen from across the map."""
    rnd = random.Random(77); b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); hb = b.get("Hiero"); gd = b.get("Gold")
    ro, ri, hz = 14.8, 9.8, 2.2
    for sy in (-1, 1): box(sa, (0, sy * (ro + ri) / 2, hz / 2), (2 * ro, ro - ri, hz))
    for sx in (-1, 1): box(sa, (sx * (ro + ri) / 2, 0, hz / 2), (ro - ri, 2 * ri, hz))
    for sy in (-1, 1): box(st, (0, sy * ro, hz + 0.15), (2 * ro + 0.6, 0.5, 0.3))
    for sx in (-1, 1): box(st, (sx * ro, 0, hz + 0.15), (0.5, 2 * ro, 0.3))
    glyphs(hb, -ro + 1.5, ro - 1.5, 0.5, hz - 0.4, -ro - 0.02, rnd, rows=1, cell=0.5, depth=0.08)
    box(sa, (0, 0, hz + 0.9), (21.0, 21.0, 1.8)); box(st, (0, 0, hz + 2.0), (22.0, 22.0, 0.4))
    z0 = hz + 2.2
    frustum(gd, (0, 0, z0), 19.0, 19.0, 0.0, 0.0, 15.0)
    for i in range(4):                                       # stepped strata collars up the gold pyramid
        t = (i + 1) / 5.0; w = 19.0 * (1 - t) + 0.4
        frustum(st, (0, 0, z0 + 15.0 * t - 0.2), w + 0.5, w + 0.5, w - 0.6, w - 0.6, 0.45)
    bm = bmesh.new(); lathe(bm, [(0, 1.5), (0.2, 1.45), (0.35, 0.9), (0.35, 0.0)], 18, cap_top=False)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=__import__('mathutils').Euler((math.pi / 2, 0, 0)).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, 0, z0 + 15.0 + 0.9), verts=bm.verts)
    m = {v: gd.verts.new(v.co) for v in bm.verts}
    for f in bm.faces: gd.faces.new([m[v] for v in f.verts])
    bm.free()
    frustum(gd, (0, 0, z0 + 15.0 - 0.3), 1.4, 1.4, 0.0, 0.0, 2.0)
    return b.finish("capstone")


def sphinx():
    """Crouching sphinx facing -Y: 4.6 m wide, 11 m long, 7 m tall to the nemes, on a 0.6 m plinth. Avenue guardian."""
    b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); hb = b.get("Hiero"); gd = b.get("Gold")
    frustum(st, (0, 0.5, 0), 5.4, 12.0, 5.0, 11.6, 0.6)
    hull(sa, [(x * 1.8, y, z) for x in (-1, 1) for (y, z) in ((5.4, 0.6), (5.4, 3.0), (3.0, 4.0), (0.5, 3.6), (0.5, 0.6))])      # haunches / body
    hull(sa, [(x * 1.5, y, z) for x in (-1, 1) for (y, z) in ((1.0, 0.6), (1.0, 3.7), (-1.2, 4.6), (-1.2, 0.6))])                 # chest
    for x in (-1, 1):
        box(sa, (x * 1.15, -3.2, 1.1), (1.0, 4.4, 1.0))                                                                           # forelegs stretched
        box(st, (x * 1.15, -5.4, 0.85), (1.1, 0.8, 0.5))                                                                          # paws
        box(sa, (x * 1.6, 4.4, 1.5), (0.8, 1.6, 1.6))                                                                             # hind legs
    frustum(sa, (0, -0.6, 3.9), 2.2, 2.0, 1.7, 1.6, 1.6)                                                                          # neck
    hull(sa, [(x * 0.85, y, z) for x in (-1, 1) for (y, z) in ((0.2, 5.2), (0.2, 6.6), (-1.1, 6.7), (-1.2, 5.3))])                # head
    hull(sa, [(x * w, y, z) for x, w in ((-1, 1.85), (1, 1.85)) for (y, z) in ((0.9, 5.0), (0.9, 7.2), (-1.3, 7.3), (-1.4, 6.5))] + [(x * 0.9, -1.35, 6.5) for x in (-1, 1)])   # nemes
    for x in (-1, 1): hull(gd, [(x * 0.95, -1.3, 5.1), (x * 1.85, -0.3, 4.9), (x * 1.8, -0.3, 6.9), (x * 0.95, -1.3, 6.3)])
    box(hb, (0, -1.22, 6.0), (1.1, 0.1, 0.14)); box(hb, (0, -1.25, 5.6), (0.3, 0.2, 0.5)); box(gd, (0, -1.3, 7.1), (0.3, 0.2, 0.5))
    for x in (-1, 1): box(hb, (x * 0.4, -1.2, 6.2), (0.22, 0.1, 0.1))
    glyphs(hb, -2.3, 2.3, 0.1, 0.55, -5.85, random.Random(8), rows=1, cell=0.3)
    return b.finish("sphinx")


def bastion():
    """Corner pylon of the precinct: four stepped tiers (14 m base, 20 m tall), hieroglyph bands on every face, gold capstone, a stair-step buttress on each side."""
    rnd = random.Random(31); b = B(); sa = b.get("Sandstone"); st = b.get("Strata"); hb = b.get("Hiero"); gd = b.get("Gold")
    tiers = [(14.0, 6.0), (11.0, 5.0), (8.0, 4.5), (5.0, 3.5)]
    z = 0.0
    for i, (w, h) in enumerate(tiers):
        frustum(sa, (0, 0, z), w, w, w - 1.0, w - 1.0, h)
        box(st, (0, 0, z + h), (w - 0.2, w - 0.2, 0.5))
        if i < 3:
            for ang in range(4):
                g = bmesh.new(); glyphs(g, -w / 2 + 1.5, w / 2 - 1.5, z + 1.2, z + h - 1.3, -w / 2 - 0.02, rnd, rows=2 if i == 0 else 1, cell=0.6, depth=0.09)
                rot = ang * math.pi / 2
                mm = {v: hb.verts.new((v.co.x * math.cos(rot) - v.co.y * math.sin(rot), v.co.x * math.sin(rot) + v.co.y * math.cos(rot), v.co.z)) for v in g.verts}
                for f in g.faces: hb.faces.new([mm[v] for v in f.verts])
                g.free()
        z += h + 0.5
    frustum(gd, (0, 0, z), 3.2, 3.2, 0.0, 0.0, 3.6)
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):                                                                              # stepped buttresses
        box(sa, (sx * 8.4, sy * 8.4, 1.0), ((2.0 if sx else 4.0), (2.0 if sy else 4.0), 2.0)); box(sa, (sx * 8.4, sy * 8.4, 2.4), ((1.4 if sx else 3.0), (1.4 if sy else 3.0), 0.8))
    return b.finish("bastion")


A = {f"Own_Pyramid_{k}": fn for k, fn in dict(Obelisk_01=obelisk_big, Obelisk_02=obelisk_small, JackalHead_01=jackal_head, Colossus_01=colossus, Gate_01=gate,
     Parapet_01=parapet_a, Parapet_02=parapet_b, Parapet_03=parapet_c, Pillar_01=lambda: pillar(False), Pillar_02=lambda: pillar(True),
     Brazier_01=brazier, Banner_01=banner, Stairs_01=stairs, WallBlock_01=wall_block, Capstone_01=capstone, Sphinx_01=sphinx, Bastion_01=bastion).items()}

if __name__ == "__main__":
    only = os.environ.get("ONLY")   # e.g. ONLY=Capstone_01,Sphinx_01 exports just those (keeps the other FBXs byte-identical)
    C.run_assets({k: v for k, v in A.items() if not only or k.split("Own_Pyramid_")[1] in only.split(",")}, "Pyramid")
