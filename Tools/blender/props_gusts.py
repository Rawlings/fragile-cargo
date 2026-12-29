"""Lane SAILART (2026-12-16, D-sailart-1): the SALT GUSTS set (DesertSlapstick.Gust.cs, D-beat2), Blender-built to sit beside the Avenue / rockreal / ruinkit kit.
 Own_Gust_Sail_01   billowing canvas sail on two leaning timber masts + boom. TWO objects so the device can animate the cloth alone:
                    "Canvas" (cloth with seams / weathered panels / stripes, hem + leech + lashing ropes; origin = ON THE BOOM AXIS (x 0, route-centre, y 4.7) so the cloth hangs from it: cloth spans y 0.1..4.55 world, 9 m along the route)
                    and "Masts" (leaning masts, boom, rope wraps, iron bands, guy lines + stakes, stone footings). Mast tops and boom axis sit at 4.7 m exactly (DesertSlapstick.Gust.cs: boom y 4.7, masts z = +-4.6).
                    The device scales Canvas.localScale.y (0.14 furled at the boom .. 1 taut) and leans Canvas about Z (up to 16 deg, negated because the cloth now hangs below the pivot): the pivot is the boom (ALCOVE2), so the lashing ropes never leave it.
                    Blender (x, y, z) = Unity (x, z, y): +X = toward the wind (the sail billows toward -X, the lee), +Y here = along the route.
 Own_Gust_Plate_01  lashing plate: 3.0 x 3.0 m, stone lip (top 0.23), striped timber deck (top 0.18 = the 3 x 0.18 x 3 collider top), ring bolt + two cleats 1.2 m toward the wind, a rope coil.
 Own_Gust_Cairn_01  wind-scoured stacked cairn (decor, no collider; not yet placed by the builder).
Slots (resolved BY NAME in DesertPlace/OwnAssets): Canvas, CanvasDark, Stripe, WoodDark, RustMetal, RedRock, RedRockDark, RedRockPale (ropes use CanvasDark).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_gusts.py   (ONLY=name, SHEETS=dir, RES=px)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import props_archgate as AG
import bpy, bmesh
from mathutils import Vector, Matrix, Euler

fr, ss = AG.fr, AG.ss
for k, v in dict(Canvas=(0.72, 0.62, 0.44), CanvasDark=(0.55, 0.45, 0.31), Stripe=(0.80, 0.38, 0.12), RustMetal=(0.40, 0.19, 0.08)).items(): C.PALETTE[k] = v

# dimensions the builder (DesertSlapstick.Gust.cs) and tests/manifest rely on
MAST_TOP, MAST_Y, BOOM_LEN = 4.7, 4.6, 9.4
CLOTH_W, CLOTH_BOTTOM, CLOTH_TOP = 9.0, 0.1, 4.55
PLATE, DECK_TOP, LIP_TOP = 3.0, 0.18, 0.23


# ------------------------------------------------------------------ helpers
def tube(bm, pts, radii, seg=6, role=0, caps=True, closed=False):
    """Swept round tube through pts (Vectors) with per-point radius (float or list). Parallel-transport frame; returns the ring vertex lists."""
    n = len(pts); rr = radii if isinstance(radii, (list, tuple)) else [radii] * n; rings = []; up = Vector((0, 0, 1))
    for i in range(n):
        t = (pts[(i + 1) % n] - pts[i - 1]) if closed else (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)])
        t.normalize(); u = t.cross(up if abs(t.z) < 0.95 else Vector((1, 0, 0))).normalized(); v = t.cross(u)
        rings.append([bm.verts.new(pts[i] + (u * math.cos(math.tau * s / seg) + v * math.sin(math.tau * s / seg)) * rr[i]) for s in range(seg)])
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for s in range(seg):
            f = bm.faces.new((a[s], a[(s + 1) % seg], b[(s + 1) % seg], b[s])); f.material_index = role
    if caps and not closed:
        for ring in (rings[0][::-1], rings[-1]):
            try: bm.faces.new(ring).material_index = role
            except ValueError: pass
    return rings


def log(bm, p0, p1, r0, r1, seed, seg=8, role=0, step=0.45, bow=0.0, wob=0.012):
    """Timber: tapered tube with a gentle bow, radius wobble and the odd knot."""
    p0, p1 = Vector(p0), Vector(p1); L = (p1 - p0).length; n = max(2, int(L / step)); d = (p1 - p0).normalized(); side = d.cross(Vector((0, 0, 1)))
    side = side.normalized() if side.length > 1e-3 else Vector((1, 0, 0)); pts = []; rad = []
    for i in range(n + 1):
        t = i / n; pts.append(p0 + (p1 - p0) * t + side * bow * math.sin(math.pi * t)); rad.append((r0 + (r1 - r0) * t) * (1 + wob * 8 * (fr((t * 3.0, seed, 0.3), seed, 2) - 0.0) + (0.10 if fr((t * 7, seed, 1.1), seed + 3, 2) > 0.3 else 0.0)))
    return tube(bm, pts, rad, seg=seg, role=role)


def rope(bm, pts, r=0.022, seg=5, sag=0.0, role=1):
    pts = [Vector(p) for p in pts]
    if sag and len(pts) == 2:
        a, b = pts; pts = [a + (b - a) * (i / 8) + Vector((0, 0, -sag * math.sin(math.pi * i / 8))) for i in range(9)]
    return tube(bm, pts, r, seg=seg, role=role)


def ring_loop(bm, c, axis_dir, R, r, turns=1, seg=5, n=16, role=0):
    """Closed circle tube (a lashing wrap / ring bolt) around centre c, normal axis_dir."""
    a = Vector(axis_dir).normalized(); u = a.cross(Vector((0, 0, 1)) if abs(a.z) < 0.9 else Vector((1, 0, 0))).normalized(); v = a.cross(u)
    pts = [Vector(c) + (u * math.cos(math.tau * i / n) + v * math.sin(math.tau * i / n)) * R + a * (0.04 * turns * i / n) for i in range(n)]
    return tube(bm, pts, r, seg=seg, role=role, closed=True)


def blk(bm, c, size, seed, rot=(0, 0, 0), role=0, rd=6.0, dims=(2, 2, 2), rough=0.025):
    c = Vector(c); R = Euler(rot).to_matrix().to_4x4(); jit = Matrix.Translation(c) @ R @ Matrix.Translation(-c)
    return AG.stone(bm, lambda p: Vector((c.x + p.x * size[0] / 2, c.y + p.y * size[1] / 2, c.z + p.z * size[2] / 2)), seed, dims=dims, roundness=rd, rough=rough, role=role, jitter=jit)


def finish(name, bm, roles, smooth=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    o = AG.finish(name, bm, roles, tile=3.0)
    for p in o.data.polygons: p.use_smooth = smooth   # ropes / logs / cloth read round; blocks stay faceted through their own roundness
    return o


# ------------------------------------------------------------------ sail
NU, NV = 36, 20          # 4 panels x 9 columns; 20 rows of 0.22 m
SEAMS = (9, 18, 27)
CROW = (0, 9, 11)        # rows painted as stripes: hem + two mid bands (rows are straight cuts)


def cloth_x(u, v):
    """Billow toward the lee (-X): pinned along the top + both leeches, full belly low and centre, vertical folds that gather toward the lashings."""
    edge = math.sin(math.pi * u) ** 0.7; belly = 0.85 * edge * (0.18 + 0.82 * math.sin(math.pi * (0.10 + 0.78 * (1 - v))) ** 1.2) * (0.35 + 0.65 * (1 - v))
    folds = 0.075 * math.sin(u * math.tau * 5.5 + 2.2 * v) * edge * (0.3 + 0.7 * (1 - v)) + 0.035 * math.sin(u * math.tau * 13.0 - 5.0 * v) * edge
    scallop = 0.06 * ss(0.88, 1.0, v) * math.cos(u * math.tau * 9.0) * edge   # puckered between the 10 lashing points
    return -(belly + folds + scallop) + 0.05 * fr((u * 4, v * 3, 1.0), 31, 3) * edge


def canvas():
    bm = bmesh.new(); W = CLOTH_W; H = CLOTH_TOP - CLOTH_BOTTOM; TH = 0.035
    def P(i, j, back):
        u = i / NU; v = j / NV; y = (u - 0.5) * W
        z = CLOTH_BOTTOM + v * H - 0.10 * (1 - ss(0.0, 0.5, v)) * math.sin(math.pi * u) * (0.3 if j else 0.0)            # sagging hem
        z += 0.07 * fr((u * 6, 0.2, 2.0), 33, 2) * (1 if j == 0 else 0)                                                   # frayed, uneven bottom edge
        x = cloth_x(u, v) + (0.03 if i in SEAMS else 0.0)                                                                  # seams stand a little proud
        return bm.verts.new((x + (TH if back else 0.0), y, z))
    F = [[P(i, j, False) for j in range(NV + 1)] for i in range(NU + 1)]; B = [[P(i, j, True) for j in range(NV + 1)] for i in range(NU + 1)]
    def role(i, j):
        row = j; col = i; panel = min(col // 9, 3)
        if row in CROW: return 2                                                           # Stripe: hem + two mid bands
        if col in SEAMS or (col + 1) in SEAMS: return 1                                     # seam stitching, darker
        return 1 if (panel in (1, 3) and row < 8 and (row % 4 != 1)) or (panel == 2 and row >= 14) else 0   # weathered panels: sun-bleached / smoked straight cuts
    for i in range(NU):
        for j in range(NV):
            r = role(i, j)
            fc = bm.faces.new((F[i][j], F[i + 1][j], F[i + 1][j + 1], F[i][j + 1])); fc.material_index = r
            fb = bm.faces.new((B[i][j + 1], B[i + 1][j + 1], B[i + 1][j], B[i][j])); fb.material_index = r
    for i in range(NU):                 # close the thin shell along the bottom and top edges
        for j, flip in ((0, False), (NV, True)):
            q = (F[i][j], B[i][j], B[i + 1][j], F[i + 1][j]); bm.faces.new(q[::-1] if flip else q).material_index = 1
    for j in range(NV):
        for i, flip in ((0, True), (NU, False)):
            q = (F[i][j], B[i][j], B[i][j + 1], F[i][j + 1]); bm.faces.new(q[::-1] if flip else q).material_index = 1
    rp = lambda u, v, dx=-0.0: Vector((cloth_x(u, v) - 0.03 + dx, (u - 0.5) * W, CLOTH_BOTTOM + v * H))
    # hem cord, leech (side) lines and the 10 lashing loops over the boom
    rope(bm, [rp(i / NU, 0.0) + Vector((-0.03, 0, 0.05)) for i in range(0, NU + 1, 2)], 0.03)
    for u in (0.0, 1.0): rope(bm, [rp(u, j / NV) for j in range(0, NV + 1, 2)], 0.028)
    for k in range(10):
        u = 0.05 + 0.9 * k / 9; xt = cloth_x(u, 1.0); y = (u - 0.5) * W
        rope(bm, [Vector((xt - 0.03, y, CLOTH_TOP - 0.08)), Vector((-0.04, y - 0.03, 4.50)), Vector((-0.11, y, 4.68)), Vector((-0.02, y + 0.03, 4.80)), Vector((0.09, y, 4.70)), Vector((0.03, y - 0.03, 4.56))], 0.024)
    # diagonal bracing cords across the belly (rope lacing)
    for k, (u0, u1) in enumerate(((0.12, 0.40), (0.62, 0.9))):
        rope(bm, [rp(u0 + (u1 - u0) * t / 6, 0.30 + 0.45 * t / 6) + Vector((-0.04, 0, 0)) for t in range(7)], 0.018)
    # ALCOVE2: pivot = the boom axis. Vertices are re-expressed relative to (0, 0, MAST_TOP) and the object sits at that height, so the rest pose is identical but the device's lean (about Unity Z = the route axis) swings the cloth about the boom and the lashing loops stay on it
    for v in bm.verts: v.co.z -= MAST_TOP
    o = finish("canvas", bm, ["Canvas", "CanvasDark", "Stripe"]); o.location = (0, 0, MAST_TOP); return o


def masts():
    bm = bmesh.new()
    for s, sy in enumerate((-1, 1)):
        base = Vector((0.34, sy * (MAST_Y + 0.16), -0.12)); top = Vector((0.0, sy * MAST_Y, MAST_TOP + 0.04))
        log(bm, base, top, 0.22, 0.125, 70 + s, seg=9, role=0, step=0.5, bow=0.05)
        ring_loop(bm, Vector((0.0, sy * MAST_Y, MAST_TOP - 0.02)), (0, 0, 1), 0.135, 0.03, role=2, seg=6)                     # iron band under the boom cradle
        for k in range(4): ring_loop(bm, Vector((0.0, sy * MAST_Y, MAST_TOP - 0.20 - 0.065 * k)), (0, 0, 1), 0.13 - 0.004 * k, 0.026, role=1, seg=5)   # rope lashing wrap
        # guy line to a driven stake on the windward side; the stake is a leaning timber peg
        st = Vector((3.1, sy * (MAST_Y + 0.9), 0.0)); log(bm, st + Vector((0.12, sy * 0.1, 0.5)), st + Vector((-0.1, -sy * 0.05, -0.08)), 0.07, 0.05, 80 + s, seg=6, role=0, step=0.3)
        rope(bm, [top + Vector((0.05, 0, -0.35)), st + Vector((0.1, sy * 0.1, 0.45))], 0.025, sag=0.18)
        # stone footing: a ring of wedged stones round the mast foot
        for i in range(5):
            a = math.tau * i / 5 + s; blk(bm, (0.30 + 0.48 * math.cos(a), sy * (MAST_Y + 0.14) + 0.48 * math.sin(a), 0.16), (0.55, 0.5, 0.42), 90 + i + 5 * s, rot=(0, 0, a), role=3 + (i % 2), rd=5.0, rough=0.03)
    log(bm, (0, -BOOM_LEN / 2, MAST_TOP), (0, BOOM_LEN / 2, MAST_TOP), 0.085, 0.07, 99, seg=8, role=0, step=0.6, bow=0.0)
    for sy in (-1, 1): ring_loop(bm, Vector((0, sy * (BOOM_LEN / 2 - 0.12), MAST_TOP)), (0, 1, 0), 0.10, 0.024, role=2, seg=5)   # iron end caps of the boom
    return finish("masts", bm, ["WoodDark", "CanvasDark", "RustMetal", "RedRock", "RedRockDark"])


# ------------------------------------------------------------------ plate
def plate():
    bm = bmesh.new(); rnd = random.Random(12); half = PLATE / 2
    blk(bm, (0, 0, -0.01), (PLATE - 0.08, PLATE - 0.08, 0.22), 1, role=1, rd=14.0, dims=(4, 4, 1), rough=0.012)            # footing slab (dark), sunk below the deck
    # stone lip: 3 blocks per side, irregular, top 0.23, with the odd chip
    for side in range(4):
        rot = side * math.pi / 2; c, s = math.cos(rot), math.sin(rot); cuts = [-half, -half + rnd.uniform(0.85, 1.1)]; cuts.append(cuts[1] + rnd.uniform(0.85, 1.1)); cuts.append(half)
        for a, b in zip(cuts[:-1], cuts[1:]):
            m = (a + b) / 2; w = b - a - 0.03; ln = half - 0.11; px, py = m, ln                                           # local: lip along +y side, run along x
            wx, wy = px * c - py * s, px * s + py * c
            blk(bm, (wx, wy, 0.115), ((w if side % 2 == 0 else 0.22), (0.22 if side % 2 == 0 else w), 0.23), 200 + side * 7 + int(a * 10), rot=(rnd.uniform(-0.01, 0.01), rnd.uniform(-0.012, 0.012), rnd.uniform(-0.02, 0.02)),
                role=rnd.choice([0, 0, 2]), rd=12.0, dims=(3, 3, 2), rough=0.012)
    # deck planks run along the route (y), 9 of them; the bright band across the deck ("stand here, hold the rope") is WORN (ALCOVE2): the middle is cut into short boards, each painted, half-worn (dark paint) or bare wood,
    # wearing through most where boots stand (centre planks, band middle) and on a ragged edge instead of a ruler-straight stripe. Straight cuts per board, no per-face noise.
    PL = PLATE - 0.52; n = 9; pw = (PLATE - 0.52) / n; BAND = 0.36
    for i in range(n):
        x = -PL / 2 + pw * (i + 0.5); h = 0.17 + rnd.uniform(-0.006, 0.006); cx = abs(x) / (PL / 2)
        edge0 = -BAND + rnd.uniform(-0.07, 0.07); edge1 = BAND + rnd.uniform(-0.07, 0.07)
        cuts = [edge0]; yy = edge0
        while yy < edge1 - 0.1: yy = min(yy + rnd.uniform(0.09, 0.24), edge1); cuts.append(yy)
        pieces = [(-PL / 2, edge0, 3)] + [(a, b, None) for a, b in zip(cuts[:-1], cuts[1:])] + [(edge1, PL / 2, 3)]
        for k, (y0, y1, role) in enumerate(pieces):
            if role is None:
                ym = (y0 + y1) / 2; wear = (0.62 - 0.45 * cx) * (1.0 - 0.8 * abs(ym) / BAND) + 0.18 * (fr((x * 2, ym * 3, 0.5), 77 + i, 2) + 0.5)
                t = rnd.random(); role = 5 if t > wear + 0.18 else (6 if t > wear - 0.12 else 3)       # fresh orange / dark half-worn paint / bare timber
            blk(bm, (x, (y0 + y1) / 2, 0.095), (pw - 0.03, y1 - y0 - 0.012, h), 300 + i * 12 + k, role=role, rd=26.0, dims=(1, 2, 1), rough=0.005)
    # hand-worn centre: a second, slightly lighter strip along the deck (where boots stand)
    # ring bolt on an iron plate 1.2 m toward the wind, two horn cleats beside it, a rope coil + a lead rope off the deck
    blk(bm, (1.2, 0.0, 0.195), (0.34, 0.34, 0.04), 400, role=4, rd=8.0, dims=(2, 2, 1), rough=0.004)
    ring_loop(bm, Vector((1.2, 0, 0.32)), (0, 1, 0), 0.115, 0.03, role=4, seg=6)
    for sy in (-1, 1):
        blk(bm, (1.2, sy * 0.85, 0.215), (0.34, 0.09, 0.06), 410 + sy, role=4, rd=6.0, dims=(3, 1, 1), rough=0.003)
        blk(bm, (1.2, sy * 0.85, 0.20), (0.1, 0.1, 0.04), 420 + sy, role=4, rd=6.0, dims=(1, 1, 1), rough=0.003)
    coil = [Vector((0.55 + 0.14 * math.cos(k), -0.55 + 0.14 * math.sin(k), 0.21 + 0.012 * (k // 6))) for k in range(0, 24, 1)]
    tube(bm, [Vector((0.55 + (0.17 - 0.004 * k) * math.cos(0.6 * k), -0.62 + (0.17 - 0.004 * k) * math.sin(0.6 * k), 0.205 + 0.003 * k)) for k in range(22)], 0.03, seg=5, role=6)
    tube(bm, [Vector((1.2 + 0.1 * t, 0.0, 0.30 - 0.012 * t * t)) for t in range(0, 7)], 0.026, seg=5, role=6)
    return finish("plate", bm, ["RedRock", "RedRockDark", "RedRockPale", "WoodDark", "RustMetal", "Stripe", "CanvasDark"], smooth=False)


# ------------------------------------------------------------------ cairn
def cairn():
    bm = bmesh.new(); rnd = random.Random(3); z = -0.08
    for i, (w, h) in enumerate(((1.25, 0.42), (1.0, 0.38), (0.82, 0.34), (0.64, 0.3), (0.46, 0.26), (0.30, 0.2))):
        blk(bm, (rnd.uniform(-0.06, 0.06), rnd.uniform(-0.06, 0.06), z + h / 2), (w * rnd.uniform(1.0, 1.2), w * rnd.uniform(0.9, 1.1), h), 500 + i, rot=(rnd.uniform(-.1, .1), rnd.uniform(-.1, .1), rnd.uniform(0, 3)), role=[0, 2, 0, 1, 2, 0][i], rd=5.0, dims=(3, 3, 2), rough=0.03)
        z += h * 0.85
    return finish("cairn", bm, ["RedRock", "RedRockDark", "RedRockPale"], smooth=False)


def named(name, o):
    o.name = name; bpy.context.view_layer.objects.active = o; return o


def build_sail():
    c = named("Canvas", canvas()); m = named("Masts", masts()); return c, m


def export_sail(path):
    C.export_fbx(path)


if __name__ == "__main__":
    only = os.environ.get("ONLY"); sheets = os.environ.get("SHEETS") or f"{C.root()}/Logs/evidence/SAILART"; res = int(os.environ.get("RES", "300"))
    out = f"{C.root()}/Assets/_Project/Art/Own/Gust"; mf = f"{out}/manifest.json"; manifest = json.load(open(mf)) if os.path.exists(mf) else {}
    def done(name, objs, tgt, dist):
        r = {"name": name, "tris": 0, "materials": {}}
        tri = 0
        for o in objs: q = C.report(o); tri += q["tris"]; r["materials"][o.name] = q["materials"]; r.setdefault("parts", {})[o.name] = q["size_m"]
        r["tris"] = tri
        mn_ = [1e9] * 3; mx_ = [-1e9] * 3
        for o in objs:
            for v in o.data.vertices:
                w = o.matrix_world @ v.co
                for a in range(3): mn_[a] = min(mn_[a], w[a]); mx_[a] = max(mx_[a], w[a])
        r["bounds_min"] = [round(q, 3) for q in mn_]; r["bounds_max"] = [round(q, 3) for q in mx_]; r["size_m"] = [round(mx_[a] - mn_[a], 3) for a in range(3)]
        manifest[name] = r; C.export_fbx(f"{out}/{name}.fbx"); C.render_sheet(f"{sheets}/{name}.png", res=res, target=tgt, dist=dist); print("ASSET", json.dumps(r))
    if not only or only in "Own_Gust_Sail_01":
        C.reset(); c, m = build_sail(); done("Own_Gust_Sail_01", [c, m], (0, 0, 2.3), 17.0)
    if not only or only in "Own_Gust_Plate_01":
        C.reset(); p = named("Plate", plate()); done("Own_Gust_Plate_01", [p], (0, 0, 0.1), 6.0)
    if not only or only in "Own_Gust_Cairn_01":
        C.reset(); p = named("Cairn", cairn()); done("Own_Gust_Cairn_01", [p], (0, 0, 0.5), 3.5)
    manifest["_constants"] = dict(mast_top=MAST_TOP, mast_y=MAST_Y, boom_len=BOOM_LEN, cloth_width=CLOTH_W, cloth_top=CLOTH_TOP, plate=PLATE, deck_top=DECK_TOP, lip_top=LIP_TOP, canvas_pivot_y=MAST_TOP)
    os.makedirs(out, exist_ok=True); json.dump(manifest, open(mf, "w"), indent=1)
