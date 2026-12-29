"""Own_Desert_* oasis + camp set pieces (workstream B, 2026-12-13): date palms, palm cluster, pool surface, reeds, nomad tent, market stalls, mud-brick hut,
water tower, ruined arch + pillar + rail bit (railway halt), delivery gate, flagstone. Deterministic (seeded). Mid-tier <= 1.5k tris, scatter (reeds, flagstone) <= 500.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_oasis.py
Exports Assets/_Project/Art/Own/Desert/*.fbx (+ own manifest in Own/Desert/manifest_oasis.json) and contact sheets to Logs/blender/Desert/.
Gate/arch/stall/hut/tent openings face Blender +Y (= Unity +Z, the direction of travel when placed along the road); width runs along X."""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, Euler
from props_desert import B, lathe, tube   # also registers the desert palette roles

PAL = dict(PalmLeaf=(0.30, 0.42, 0.14), PalmTrunk=(0.47, 0.36, 0.25), Date=(0.40, 0.20, 0.10), Reed=(0.45, 0.50, 0.22), Water=(0.08, 0.36, 0.40),
           MudBrick=(0.56, 0.41, 0.29), Canvas=(0.72, 0.62, 0.44), CanvasDark=(0.55, 0.45, 0.31), Rug=(0.50, 0.17, 0.12), Stripe=(0.80, 0.38, 0.12),
           Teal=(0.16, 0.38, 0.34), Stone=(0.47, 0.38, 0.29), StoneDark=(0.34, 0.28, 0.22), RustMetal=(0.40, 0.19, 0.08), Flag=(0.80, 0.55, 0.15))
for k, v in PAL.items(): C.PALETTE[k] = v


def quad2(bm, a, b, c, d):
    """Double-sided quad (two faces, opposite winding) so thin cloth/leaves show from both sides under back-face culling."""
    for q in ((a, b, c, d), (d, c, b, a)):
        try: bm.faces.new(q)
        except ValueError: pass


def strip(bm, pts, widths, side, fold=0.0, uvless=True):
    """Double-sided ribbon along pts (Vector list) with half-widths; `side` is the direction the width extends. fold lowers the centre line (V shape)."""
    rows = []
    for i, p in enumerate(pts):
        l = bm.verts.new(p + side * widths[i]); m = bm.verts.new(p - Vector((0, 0, fold * widths[i]))); r = bm.verts.new(p - side * widths[i])
        rows.append((l, m, r))
    for i in range(len(rows) - 1):
        a, b = rows[i], rows[i + 1]
        quad2(bm, a[0], a[1], b[1], b[0]); quad2(bm, a[1], a[2], b[2], b[1])


def frond(bm, base, yaw, length, rise, droop, width, segs=6):
    """One arched palm frond leaving `base` at azimuth yaw, rising `rise` then drooping `droop` over `length`."""
    d = Vector((math.cos(yaw), math.sin(yaw), 0)); side = Vector((-d.y, d.x, 0)); pts = []; ws = []
    for i in range(segs + 1):
        t = i / segs
        pts.append(base + d * (length * t) + Vector((0, 0, rise * math.sin(t * math.pi * 0.85) - droop * t * t)))
        ws.append(width * (math.sin(min(1.0, t * 1.15 + 0.12) * math.pi) ** 0.7) * (0.25 if i == segs else 1.0))
    strip(bm, pts, ws, side, fold=0.35)


def trunk(bm, height, lean, bend, r0, r1, seg=6, rings=7, seed=0, ring_bump=0.025):
    """Slightly curved ringed trunk; returns the crown position."""
    rnd = random.Random(seed); pts = []; rad = []
    for i in range(rings):
        t = i / (rings - 1)
        pts.append((lean * t * t * height + bend * math.sin(t * 3.1) * 0.5, bend * 0.4 * t, height * t))
        rad.append((r0 + (r1 - r0) * t) * (1 + (ring_bump if i % 2 else -ring_bump * 0.4) + rnd.uniform(-0.01, 0.01)) * (1.35 if i == 0 else 1.0))
    tube(bm, pts, rad, seg=seg, tip=False)
    return Vector(pts[-1])


def palm_crown(bm, c, n, seed, length=2.7, width=0.34, dates=False, up=0.5):
    rnd = random.Random(seed)
    for i in range(n):
        yaw = i / n * math.tau + rnd.uniform(-0.2, 0.2)
        frond(bm, c + Vector((0, 0, 0.05 * (i % 3))), yaw, length * rnd.uniform(0.85, 1.12), up * rnd.uniform(0.6, 1.5) + (0.9 if i % 3 == 0 else 0.2),
              rnd.uniform(0.9, 1.7), width)


def palm(height, lean, n, seed, dates=False, bend=0.3):
    b = B(); crown = trunk(b.get("PalmTrunk"), height, lean, bend, 0.30, 0.19, seed=seed)
    palm_crown(b.get("PalmLeaf"), crown, n, seed + 5, length=3.8, width=0.5, dates=dates)
    if dates:
        bm = b.get("Date")
        for k in range(4):
            a = k / 4 * math.tau + 0.4
            g = bmesh.new(); bmesh.ops.create_icosphere(g, subdivisions=1, radius=0.17)
            m = {v: bm.verts.new(v.co + crown + Vector((math.cos(a) * 0.3, math.sin(a) * 0.3, -0.32))) for v in g.verts}
            for f in g.faces: bm.faces.new([m[v] for v in f.verts])
            g.free()
    return b.finish("palm")


def palm_a(): return palm(7.0, 0.10, 14, 3, dates=True)
def palm_b(): return palm(5.0, -0.30, 12, 8, bend=0.5)


def palm_cluster():
    b = B(); tb = b.get("PalmTrunk"); lb = b.get("PalmLeaf")
    for (ox, oy, h, lean, ang, seed) in [(0, 0, 7.4, 0.12, 0.3, 1), (1.2, 0.5, 5.2, -0.2, 2.2, 2), (-0.9, 0.9, 6.2, 0.22, 4.0, 4)]:
        pts = []; rad = []
        for i in range(6):
            t = i / 5
            pts.append((ox + math.cos(ang) * lean * t * t * h, oy + math.sin(ang) * lean * t * t * h, h * t)); rad.append((0.28 - 0.1 * t) * (1.25 if i == 0 else 1.0) * (1.03 if i % 2 else 0.98))
        tube(tb, pts, rad, seg=6, tip=False)
        palm_crown(lb, Vector(pts[-1]), 9, seed * 7, length=3.3, width=0.45)
    return b.finish("palmcluster")


def pool():
    """Water surface, 24-gon with a wobbling outline, native 22 x 15 m; overlaps the bank so the terrain hides the rim. Flat (one quad ring), no thickness."""
    b = B(); bm = b.get("Water"); b.flat.add("Water"); n = 28; ring = []
    c = bm.verts.new((0, 0, 0))
    for i in range(n):
        a = i / n * math.tau; k = 1 + 0.07 * math.sin(3 * a + 0.5) + 0.05 * math.sin(5 * a + 1.7)
        ring.append(bm.verts.new((math.cos(a) * 11 * k, math.sin(a) * 7.5 * k, 0)))
    c2 = bm.verts.new((0, 0, 0)); ring2 = [bm.verts.new(v.co) for v in ring]
    for i in range(n): bm.faces.new((c, ring[i], ring[(i + 1) % n])); bm.faces.new((c2, ring2[(i + 1) % n], ring2[i]))
    return b.finish("pool")


def reeds():
    b = B(); bm = b.get("Reed"); rnd = random.Random(42)
    for i in range(24):
        a = rnd.uniform(0, math.tau); r = rnd.uniform(0.0, 0.55) ** 0.8 * 0.9; h = rnd.uniform(1.0, 1.9); lean = rnd.uniform(0.1, 0.5); yaw = a + rnd.uniform(-0.6, 0.6)
        base = Vector((math.cos(a) * r, math.sin(a) * r, 0)); d = Vector((math.cos(yaw), math.sin(yaw), 0)); side = Vector((-d.y, d.x, 0))
        pts = [base + d * (lean * t * t * h) + Vector((0, 0, h * t)) for t in (0, 0.45, 0.8, 1.0)]
        strip(bm, pts, [0.045, 0.04, 0.025, 0.004], side)
    return b.finish("reeds")


def flagstone():
    b = B(); bm = b.get("Stone"); rnd = random.Random(5); n = 9
    top = []; bot = []
    for i in range(n):
        a = i / n * math.tau; r = (0.62 + rnd.uniform(-0.08, 0.08)) * (1 + 0.25 * math.cos(2 * a)); x, y = math.cos(a) * r, math.sin(a) * r * 0.75
        top.append(bm.verts.new((x, y, 0.13 + rnd.uniform(-0.01, 0.015)))); bot.append(bm.verts.new((x * 1.06, y * 1.06, 0.0)))
    bm.faces.new(top[::-1]) if False else bm.faces.new(top)
    for i in range(n): bm.faces.new((top[i], bot[i], bot[(i + 1) % n], top[(i + 1) % n]))
    return b.finish("flagstone")


# ------------------------------------------------------------------ boxes into bmesh roles (no bevel modifier: bevel via explicit chamfer = cheap)
def bx(bm, c, s, rot=0.0, taper=1.0, rx=0.0, ry=0.0):
    """Axis box at c with size s, yawed by rot, top face scaled by taper (for tapered posts)."""
    hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2; vs = []
    for (sx, sy, sz) in [(-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1), (-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)]:
        k = taper if sz > 0 else 1.0; p = Vector((sx * hx * k, sy * hy * k, sz * hz))
        p = Euler((rx, ry, rot)).to_matrix() @ p; vs.append(bm.verts.new(p + Vector(c)))
    for f in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
        try: bm.faces.new([vs[i] for i in f])
        except ValueError: pass


def pole(bm, p0, p1, r, seg=5):
    tube(bm, [p0, p1], [r, r], seg=seg, tip=False)
    # cap the ends
    # (omitted: poles are seen from the side; ends are hidden in cloth/ground)


def cloth(bm, corners, sag=0.0, sub=3, dbl=True, ripple=0.0, folds=3, scallop=0.0, seed=0):
    """Cloth patch over 4 corners (a,b,c,d going around): bilinear + sag in the middle, plus (VEG lane) fold creases that run from the corners
    toward the middle (`folds` per edge, amplitude `ripple` m, strongest at the rim), a slow wind ripple, and `scallop` = how far (m) each free
    edge hangs between its corners (catenary), so a canopy no longer reads as a flat card. Double-sided (own vertices per side)."""
    a, b, c, d = [Vector(x) for x in corners]; g = []; ph = seed * 1.7
    for i in range(sub + 1):
        row = []
        for j in range(sub + 1):
            u, v = i / sub, j / sub; p = (a * (1 - u) + d * u) * (1 - v) + (b * (1 - u) + c * u) * v
            p.z -= sag * math.sin(u * math.pi) * math.sin(v * math.pi)
            edge = 1.0 - 4 * min(u, 1 - u) * min(v, 1 - v) if False else (1.0 - min(1.0, 2 * min(min(u, 1 - u), min(v, 1 - v))))   # 1 at the rim, 0 in the middle
            p.z -= scallop * (math.sin(u * math.pi) * (1 - 2 * abs(v - 0.5)) ** 4 + math.sin(v * math.pi) * (1 - 2 * abs(u - 0.5)) ** 4)
            if ripple:
                p.z += ripple * math.sin((u + v) * math.pi * folds + ph) * (0.35 + 0.65 * edge) + 0.4 * ripple * math.sin(u * 9.0 - v * 5.0 + ph) * edge
            row.append(p)
        g.append(row)
    if not dbl:
        gv = [[bm.verts.new(x) for x in row] for row in g]
        for i in range(sub):
            for j in range(sub): bm.faces.new((gv[i][j], gv[i][j + 1], gv[i + 1][j + 1], gv[i + 1][j]))
        return
    fr = [[bm.verts.new(x) for x in row] for row in g]; bk = [[bm.verts.new(x) for x in row] for row in g]   # two shells so smooth shading works per side
    for i in range(sub):
        for j in range(sub):
            bm.faces.new((fr[i][j], fr[i][j + 1], fr[i + 1][j + 1], fr[i + 1][j])); bm.faces.new((bk[i + 1][j], bk[i + 1][j + 1], bk[i][j + 1], bk[i][j]))


def rope(bm, pts, r=0.018):
    """Rope along a point list (4-sided tube)."""
    tube(bm, [Vector(p) for p in pts], [r] * len(pts), seg=4, tip=False)


def tent():
    """Nomad canopy: 5 x 4 m, front poles 2.7 m, back 1.9 m, sagging canvas roof, back + side drapes, rug, two cushions."""
    b = B(); w = b.get("Wood"); cv = b.get("Canvas"); cd = b.get("CanvasDark"); rg = b.get("Rug"); b.norecalc.update(["Canvas", "CanvasDark", "Rug"])
    X, Y = 2.5, 2.0
    for (x, y, h) in [(-X, Y, 2.7), (X, Y, 2.7), (-X, -Y, 1.9), (X, -Y, 1.9)]: pole(w, (x, y, 0), (x, y, h), 0.07)
    pole(w, (-X, Y, 2.7), (X, Y, 2.7), 0.05); pole(w, (0, Y, 2.7), (0, -Y, 2.45), 0.05, 4)
    for sgn in (-1, 1):   # roof halves with a high ridge pole in the middle
        cloth(cv, [(sgn * X * 1.08, Y * 1.12, 2.6), (sgn * X * 1.08, -Y * 1.12, 1.8), (0, -Y * 1.1, 2.45), (0, Y * 1.1, 2.75)][::sgn], sag=0.14, sub=8, ripple=0.045, folds=3, scallop=0.10, seed=sgn + 3)
    cloth(cd, [(-X, -Y, 1.9), (X, -Y, 1.9), (X, -Y + 0.05, 0.1), (-X, -Y + 0.05, 0.1)], sag=-0.1, sub=6, ripple=0.04, folds=5, scallop=0.05, seed=7)         # back wall
    for sgn in (-1, 1): cloth(cd, [(sgn * X, Y, 2.7), (sgn * X, -Y, 1.9), (sgn * X + sgn * 0.4, -Y * 0.2, 0.15), (sgn * X + sgn * 0.5, Y * 0.6, 0.5)], sag=0.0, sub=6, ripple=0.06, folds=4, scallop=0.06, seed=sgn + 11)   # side drapes, half open
    cloth(rg, [(-1.8, -1.2, 0.03), (1.8, -1.2, 0.03), (1.8, 1.4, 0.03), (-1.8, 1.4, 0.03)], sub=1, dbl=False)
    bx(rg, (-1.0, -0.4, 0.14), (0.7, 0.55, 0.22), 0.4); bx(rg, (0.8, -0.1, 0.14), (0.7, 0.55, 0.22), -0.3)
    rp = b.get("Rope")                                                                                                  # guy ropes: roof corners out to stakes, lashings at the poles
    for sx in (-1, 1):
        for (py, ph, so) in ((Y, 2.7, 1.1), (-Y, 1.9, 1.1)):
            top = Vector((sx * X * 1.06, py * 1.1, ph - 0.1)); st = Vector((sx * (X + 1.4), py * 1.5 + (0.4 if py > 0 else -0.4), 0.05)); mid = (top + st) * 0.5 - Vector((0, 0, 0.12))
            rope(rp, [top, mid, st], 0.02); bx(w, (st.x, st.y, 0.14), (0.05, 0.05, 0.28), ry=0.4 * sx)
            for k in range(3): bx(rp, (sx * X, py, ph - 0.12 - 0.07 * k), (0.2, 0.2, 0.03))
    return b.finish("tent")


def stall(variant):
    """Market stall 3.4 x 2.2 m: 4 posts, counter with front board, sloped striped awning, shelf, hanging sack cloths."""
    b = B(); w = b.get("Wood"); wd = b.get("WoodDark"); s1 = b.get("Stripe"); s2 = b.get("Cream"); b.flat.update(["Stripe", "Cream"]); b.norecalc.update(["Stripe", "Cream"])
    X, Y = 1.6, 1.0; top = 2.5 if variant == 1 else 2.3
    for (x, y, h) in [(-X, Y, top), (X, Y, top), (-X, -Y, top + 0.35), (X, -Y, top + 0.35)]: bx(w, (x, y, h / 2), (0.14, 0.14, h), taper=0.85)
    bx(wd, (0, Y * 0.35, 0.45), (3.2, 0.9, 0.9)); bx(w, (0, Y * 0.35, 0.93), (3.4, 1.1, 0.07))                       # counter + top board
    bx(w, (0, -Y + 0.1, 1.35), (3.0, 0.4, 0.07)); bx(w, (0, -Y + 0.1, 1.9), (3.0, 0.4, 0.07))                         # shelves at the back
    n = 8
    for i in range(n):                                                                                                 # awning slats, alternating
        x0 = -X - 0.25 + (2 * X + 0.5) * i / n; x1 = x0 + (2 * X + 0.5) / n; bmx = s1 if (i + variant) % 2 == 0 else s2
        cloth(bmx, [(x0, Y + 0.5, top - 0.05), (x1, Y + 0.5, top - 0.05), (x1, -Y - 0.1, top + 0.45), (x0, -Y - 0.1, top + 0.45)][::-1], sag=0.07, sub=4, ripple=0.012, folds=2, scallop=0.03, seed=i + variant)
        quad2(bmx, bmx.verts.new((x0, Y + 0.5, top - 0.05)), bmx.verts.new((x0, Y + 0.5, top - 0.32)), bmx.verts.new((x1, Y + 0.5, top - 0.32)), bmx.verts.new((x1, Y + 0.5, top - 0.05)))   # valance
    if variant == 2:
        bx(w, (1.0, -0.2, 0.2), (0.7, 0.7, 0.4)); bx(w, (1.0, -0.2, 0.55), (0.55, 0.55, 0.3), 0.5); bx(wd, (-1.0, -0.4, 0.25), (0.9, 0.6, 0.5))
    else:
        bx(wd, (-0.9, 0.35, 1.07), (0.5, 0.4, 0.2)); bx(wd, (0.5, 0.35, 1.05), (0.6, 0.35, 0.17), 0.3)
    return b.finish("stall")


def hut():
    """Mud-brick hut 5.0 x 4.2 x 3.0 m, flat roof with parapet + protruding beams, dark door + small window; front (door) at +Y."""
    b = B(); m = b.get("MudBrick"); d = b.get("Dark"); wd = b.get("WoodDark"); sc = b.get("Sandstone")
    W, D, H = 5.0, 4.2, 3.0
    bx(m, (0, 0, H / 2), (W, D, H), taper=0.96); bx(m, (0, 0, H + 0.2), (W + 0.12, D + 0.12, 0.4))
    for sx in (-1, 1): bx(m, (sx * (W / 2 - 0.15), 0, H + 0.55), (0.3, D, 0.4))
    bx(m, (0, -D / 2 + 0.15, H + 0.55), (W, 0.3, 0.4)); bx(m, (0, D / 2 - 0.15, H + 0.4), (W, 0.3, 0.2))
    for i in range(5): bx(wd, (-W / 2 - 0.35, -D / 2 + 0.7 + i * (D - 1.4) / 4, H - 0.2), (0.8, 0.18, 0.18)); bx(wd, (W / 2 + 0.35, -D / 2 + 0.7 + i * (D - 1.4) / 4, H - 0.2), (0.8, 0.18, 0.18))   # vigas
    bx(d, (0.6, D / 2 + 0.02, 1.0), (1.0, 0.06, 2.0)); bx(wd, (0.6, D / 2 + 0.08, 2.05), (1.4, 0.18, 0.14))             # door + lintel
    bx(d, (-1.4, D / 2 + 0.02, 1.7), (0.6, 0.06, 0.6)); bx(sc, (-1.4, D / 2 + 0.05, 1.37), (0.8, 0.12, 0.1))          # window + sill
    bx(sc, (0, 0, 0.1), (W + 0.4, D + 0.4, 0.2))                                                                       # plinth
    bx(m, (W / 2 + 1.1, 0.4, 0.55), (1.4, 1.2, 1.1)); bx(m, (W / 2 + 1.1, 0.4, 1.15), (1.1, 0.9, 0.2))                 # outside bench / oven stub
    return b.finish("hut")


def water_tower():
    """Rusty steel water tower: 4 splayed legs + braces, tank (r 1.5, h 2.2) at 6.5 m with conical roof, ladder, spout."""
    b = B(); me = b.get("Metal"); ru = b.get("Rust"); wd = b.get("WoodDark")
    R0, R1, H = 2.6, 1.6, 6.4
    legs = []
    for k in range(4):
        a = k / 4 * math.tau + math.pi / 4; p0 = (math.cos(a) * R0, math.sin(a) * R0, 0); p1 = (math.cos(a) * R1, math.sin(a) * R1, H); legs.append((p0, p1))
        tube(ru, [p0, p1], [0.13, 0.11], seg=5, tip=False)
    for z in (2.2, 4.3):
        r = R0 + (R1 - R0) * z / H
        for k in range(4):
            a0 = k / 4 * math.tau + math.pi / 4; a1 = (k + 1) / 4 * math.tau + math.pi / 4
            tube(me, [(math.cos(a0) * r, math.sin(a0) * r, z), (math.cos(a1) * r, math.sin(a1) * r, z)], [0.05, 0.05], seg=4, tip=False)
    for k in range(4):   # diagonal braces
        a0 = k / 4 * math.tau + math.pi / 4; a1 = (k + 1) / 4 * math.tau + math.pi / 4; r0 = R0 + (R1 - R0) * 2.2 / H; r1 = R0 + (R1 - R0) * 4.3 / H
        tube(me, [(math.cos(a0) * r0, math.sin(a0) * r0, 2.2), (math.cos(a1) * r1, math.sin(a1) * r1, 4.3)], [0.04, 0.04], seg=4, tip=False)
    lathe(ru, [(H + 0.1, 1.75), (H + 0.12, 1.75), (H + 0.15, 1.45), (H + 0.2, 1.5), (H + 2.3, 1.5), (H + 2.35, 1.25), (H + 2.9, 0.1)], 14, cap_top=True, cap_bot=True, rib=14, rib_amp=0.01)
    for z in (H + 0.7, H + 1.5):   # tank hoops
        lathe(me, [(z, 1.55), (z + 0.08, 1.55)], 14, cap_top=False)
    tube(me, [(1.62, 0.1, 0.0), (1.7, 0.1, 3.0), (1.7, 0.1, H + 0.2)], [0.03, 0.03, 0.03], seg=3, tip=False)       # ladder rails
    tube(me, [(1.9, 0.1, 0.0), (1.9, 0.1, 3.0), (1.9, 0.1, H + 0.2)], [0.03, 0.03, 0.03], seg=3, tip=False)
    for i in range(10): tube(me, [(1.62, 0.1, 0.5 + i * 0.62), (1.9, 0.1, 0.5 + i * 0.62)], [0.02, 0.02], seg=3, tip=False)
    tube(me, [(-1.4, -0.2, H + 0.5), (-2.3, -0.2, H + 0.5), (-2.4, -0.2, H + 0.05)], [0.07, 0.07, 0.07], seg=4, tip=False)   # spout pipe
    return b.finish("tower")


def ruin_arch():
    """Ruined brick arch for the rail halt: 6.5 m wide, left pier full height (5.2 m) and the arch springing from it, right pier broken at 2.4 m, rubble."""
    b = B(); s = b.get("Stone"); sd = b.get("StoneDark"); rnd = random.Random(12)
    def pier(x, h, w=1.5, d=1.3):
        bx(sd, (x, 0, 0.3), (w + 0.4, d + 0.4, 0.6))
        z = 0.6
        while z < h:
            hh = min(0.55, h - z); bx(s, (x + rnd.uniform(-0.04, 0.04), rnd.uniform(-0.04, 0.04), z + hh / 2), (w, d, hh), rnd.uniform(-0.03, 0.03)); z += hh + 0.02
    pier(-3.0, 4.4); pier(3.0, 3.6)
    n = 8; ri, ro = 2.2, 3.2
    for i in range(n):   # voussoirs: left springing + shoulder, one stub on the right, keystone zone missing
        if i > 4 and i != n - 1: continue
        a0 = math.pi * (1 - i / n); a1 = math.pi * (1 - (i + 1) / n); am = (a0 + a1) / 2
        cz = 4.4 if i < 5 else 3.6
        mx, mz = math.cos(am) * (ri + ro) / 2, math.sin(am) * (ri + ro) / 2
        bx(s, (mx, 0, 4.4 + mz), (ro - ri, 1.3, (a0 - a1) * (ri + ro) / 2 * 1.02), ry=-am)
    for i in range(10):   # rubble
        bx(sd if i % 3 else s, (rnd.uniform(1.0, 5.0), rnd.uniform(-1.2, 1.2), 0.18), (rnd.uniform(0.4, 0.8), rnd.uniform(0.35, 0.6), 0.34), rnd.uniform(0, 3))
    return b.finish("arch")


def pillar():
    b = B(); s = b.get("Stone"); sd = b.get("StoneDark"); rnd = random.Random(15)
    bx(sd, (0, 0, 0.25), (1.5, 1.5, 0.5))
    z = 0.5
    for i in range(4): bx(s, (rnd.uniform(-0.03, 0.03), 0, z + 0.3), (1.0, 1.0, 0.58), rnd.uniform(-0.05, 0.05)); z += 0.6
    bx(s, (0.1, 0, z + 0.15), (0.9, 0.9, 0.3), 0.3, taper=0.6)
    for i in range(4): bx(sd, (rnd.uniform(0.9, 1.6) * (1 if i % 2 else -1), rnd.uniform(-0.8, 0.8), 0.18), (0.6, 0.5, 0.34), rnd.uniform(0, 3))
    return b.finish("pillar")


def rail_bit():
    """Two rails + 8 sleepers + small ballast mounds, 7 m long, sagging at one end (looks abandoned). Rails along Blender Y."""
    b = B(); ru = b.get("RustMetal"); wd = b.get("WoodDark"); st = b.get("StoneDark")
    for i in range(9):
        y = -3.4 + i * 0.85; bx(wd, (0.0, y, 0.09), (2.2, 0.28, 0.18), rnd_rot(i))
    for x in (-0.72, 0.72):
        pts = [(x, -3.6, 0.2), (x, -1.0, 0.2), (x, 1.6, 0.18), (x, 3.5, 0.28 if x < 0 else 0.1)]
        tube(ru, pts, [0.06, 0.06, 0.06, 0.06], seg=4, tip=False)
    return b.finish("rail")


def rnd_rot(i): return (-1) ** i * 0.03 * (i % 3)


def gate():
    """Delivery landmark gate: 15.6 m wide stepped sandstone pillars (2 m square, 6.6 m), a heavy lintel, orange band, notched cap; clear span 11.6 m."""
    b = B(); s = b.get("Cream"); st = b.get("Strata"); o = b.get("Teal"); sd = b.get("StoneDark")
    for sgn in (-1, 1):
        x = sgn * 6.8
        bx(sd, (x, 0, 0.35), (3.0, 3.0, 0.7)); bx(st, (x, 0, 0.95), (2.6, 2.6, 0.5))
        bx(s, (x, 0, 3.6), (2.0, 2.0, 5.4), taper=0.9)
        bx(st, (x, 0, 6.5), (2.5, 2.5, 0.4))
        bx(o, (x, 1.03, 3.7), (1.5, 0.06, 0.45)); bx(o, (x, -1.03, 3.7), (1.5, 0.06, 0.45))
    bx(s, (0, 0, 6.2), (16.4, 1.8, 1.0)); bx(st, (0, 0, 6.9), (16.8, 2.1, 0.45)); bx(o, (0, 1.0, 6.2), (11.0, 0.06, 0.4)); bx(o, (0, -1.0, 6.2), (11.0, 0.06, 0.4))
    for k in range(5): bx(s, (-6.4 + k * 3.2, 0, 7.4), (1.6, 1.5, 0.7), taper=0.8)
    return b.finish("gate")


A = {"Own_Desert_Pool_01": pool,   # palms moved to props_veg.py (VEG lane: curved pinnate fronds, LOD1)
    
     "Own_Desert_Reeds_01": reeds, "Own_Desert_Flagstone_01": flagstone, "Own_Desert_Tent_01": tent, "Own_Desert_Stall_01": lambda: stall(1),
     "Own_Desert_Stall_02": lambda: stall(2), "Own_Desert_MudHut_01": hut, "Own_Desert_WaterTower_01": water_tower, "Own_Desert_RuinArch_01": ruin_arch,
     "Own_Desert_Pillar_01": pillar, "Own_Desert_RailBit_01": rail_bit, "Own_Desert_Gate_01": gate}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Desert")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
