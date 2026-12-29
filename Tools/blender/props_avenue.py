"""Lane WHEELART (2026-12-16, D-avenue-1): the Sunken City avenue RUNAWAY WHEEL set, built as carved sandstone.
 Own_Avenue_Wheel_01          carved stone wheel: rim, 6 spokes (one snapped), hub boss, recessed pockets, chips, strata bands. Axle = local X (Unity), pivot = wheel CENTRE
                              (RunawayWheel rotates it about X, rolls along +Z, centre sits RADIUS above the road). RADIUS/WIDTH below MUST equal WheelChaseRules.Tune.Default (a pure test reads manifest.json).
 Own_Avenue_Alcove_01         ruined cradle the wheel sleeps in: two leaning pillars (one snapped), broken lintel, rubble chocks, ragged back wall. Origin = under the wheel centre on the ground, open to +Z.
 Own_Avenue_PlateHand_01 / _PlateFoot_01   worn verge pressure slabs (2.9 m, top at +0.18 m = the 3 x 0.18 x 3 m collider) with an incised hand / foot motif.
 Own_Avenue_ChannelRubble_01  fallen blocks + a column drum for the lips of the side channels.
Slots: RedRock, RedRockDark, RedRockPale (+Cream/Maroon unused). World-scale box UVs (tile 6 m). Mid tier (<= 8k tris each).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_avenue.py   (ONLY=name, SHEETS=dir, RES=px)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import props_archgate as AG
import ruinkit as RK
import bpy, bmesh
from mathutils import Vector, Matrix, Euler

RADIUS, WIDTH = 2.6, 1.5          # RADIUS == Tune.Default.Radius (checked by WheelAssetTests); WIDTH = rim thickness (hit box half width 1.2 + 0.5 margin covers the hub boss)
HUB = 0.28
fr, ss = AG.fr, AG.ss
R3 = AG.R3


def sm(a, b, x): return ss(a, b, x)


# ------------------------------------------------------------------ wheel
SPOKES, PHI0, NA = 6, 0.21, 120
CHIPS = [(0.9, 0.55, 0.30, 0.20), (2.45, -0.5, 0.26, 0.17), (3.7, 0.2, 0.40, 0.24), (5.2, -0.6, 0.22, 0.14), (5.9, 0.6, 0.30, 0.19)]   # (phi, x, size, depth) bites out of the rim
BROKEN = 3   # spoke index with a snapped section


def chip(phi, x):
    d = 0.0
    for (p, xc, sz, dp) in CHIPS:
        a = ((phi - p + math.pi) % math.tau) - math.pi
        d = max(d, dp * math.exp(-((a * RADIUS / sz) ** 2 + ((x - xc) / (sz * 0.9)) ** 2) * 1.6))
    return d


def face_h(r, phi, side):
    """Height of the carved face above the base plane (negative = recessed)."""
    k = round((phi - PHI0) / (math.tau / SPOKES)); a = (phi - PHI0) - k * math.tau / SPOKES; d = abs(a) * r
    hw = 0.27 + 0.10 * ss(1.8, 2.2, r) + 0.08 * (1 - ss(0.7, 1.2, r))
    kk = k % SPOKES
    if kk == BROKEN and 1.3 < r < 1.95: hw -= 0.6 * sm(1.3, 1.4, r) * (1 - sm(1.85, 1.95, r))   # snapped section: spoke width goes negative
    pm = sm(hw - 0.02, hw + 0.19, d) * sm(0.80, 0.96, r) * (1 - sm(2.12, 2.26, r))
    h = -0.34 * pm
    h += HUB * math.sqrt(max(0.0, 1 - (r / 0.86) ** 2)) * (1 if r < 0.86 else 0) - 0.05 * math.exp(-((r - 0.52) / 0.05) ** 2)   # domed boss + carved ring
    h -= 0.13 * math.exp(-(r / 0.17) ** 2)                                                                                 # axle socket
    h += 0.05 * math.exp(-((r - 2.22) / 0.05) ** 2)                                                                         # inner rim bead
    h -= 0.11 * sm(2.28, 2.5, r)                                                                                            # rounded outer edge
    h += 0.03 * fr((r * 0.9, phi * r * 0.9, side * 3.0), 5, 2) - 0.015
    wear = chip(phi, side * WIDTH / 2); h -= wear * 0.8 * sm(2.0, 2.5, r)
    return h, pm, wear


def wheel():
    bm = bmesh.new(); half = WIDTH / 2
    rings = [0.14, 0.3, 0.5, 0.7, 0.86, 1.3, 1.8, 2.05, 2.17, 2.3, 2.42, 2.5]
    rowsets = []   # list of (list of verts, role-per-band function data) ordered +x face centre -> rim -> -x face centre

    def P(x, r, phi): return bm.verts.new((x, r * math.cos(phi), r * math.sin(phi)))
    prof = []   # profile rows: ('f', side, r) face rows, ('r', x) rim rows
    for r in rings: prof.append(('f', 1, r))
    prof.append(('e', 1, 0))   # chamfer vertex +x
    for x in (0.36, 0.0, -0.36): prof.append(('m', x, 0))
    prof.append(('e', -1, 0))
    for r in reversed(rings): prof.append(('f', -1, r))
    rows = []; meta = []
    for kind, a, b in prof:
        row = []; mrow = []
        for i in range(NA):
            phi = math.tau * i / NA
            if kind == 'f':
                h, pm, wear = face_h(b, phi, a); row.append(P(a * (half + h), b, phi)); mrow.append((pm, wear, b, a * (half + h)))
            elif kind == 'e':
                h, pm, wear = face_h(2.5, phi, a); w = chip(phi, a * half) * 0.9
                row.append(P(a * (half - 0.2 + h * 0.3), RADIUS - 0.012 - w + 0.02 * fr((phi * 2.6, a, 1.0), 8, 2), phi)); mrow.append((0, wear, RADIUS, a * half))
            else:
                x = a; w = chip(phi, x); r = RADIUS + 0.035 * fr((phi * 3.1, x * 1.7, 2.0), 9, 3) - w
                row.append(P(x, r, phi)); mrow.append((0, w, RADIUS, x))
        rows.append(row); meta.append(mrow)
    for i in range(len(rows) - 1):
        for s in range(NA):
            s2 = (s + 1) % NA
            try:
                fc = bm.faces.new((rows[i][s], rows[i][s2], rows[i + 1][s2], rows[i + 1][s]))
            except ValueError: continue
            m = [meta[i][s], meta[i][s2], meta[i + 1][s2], meta[i + 1][s]]
            pm = sum(q[0] for q in m) / 4; wear = max(q[1] for q in m); rr = sum(q[2] for q in m) / 4; x = sum(q[3] for q in m) / 4
            if wear > 0.07 and rr > 2.2: role = 2                                    # fresh stone in the chips
            elif pm > 0.5: role = 1                                                   # shadowed pockets
            elif rr < 0.9: role = 2 if rr > 0.14 else 1                               # pale worn hub boss
            elif abs(x) < half - 0.25 and rr > 2.55: role = 2 if (math.floor((x + 0.12 * fr((rr, x * 2, s * 0.05), 3, 2)) / 0.26) % 3 == 0) else 0   # strata bands round the rim
            else: role = 0
            fc.material_index = role; fc.smooth = False
    for side, row in ((1, rows[0]), (-1, rows[-1])):
        try: fc = bm.faces.new(row if side == 1 else row[::-1]); fc.material_index = 1
        except ValueError: pass
    o = AG.finish("wheel", bm, R3)
    return o


# ------------------------------------------------------------------ helpers
def blk(bm, c, size, seed, rot=(0, 0, 0), role=0, rd=5.0, dims=(3, 3, 3), rough=0.03):
    c = Vector(c); R = Euler(rot).to_matrix().to_4x4(); jit = Matrix.Translation(c) @ R @ Matrix.Translation(-c)
    return AG.stone(bm, lambda p: Vector((c.x + p.x * size[0] / 2, c.y + p.y * size[1] / 2, c.z + p.z * size[2] / 2)), seed, dims=dims, roundness=rd, rough=rough, role=role, jitter=jit)


def wheel_gap(p):
    """Distance (m) from point p (alcove-local Blender coords, wheel centre at (0, 0, RADIUS)) to the wheel's solid envelope: rim cylinder (half width 0.78, r 2.64) + hub boss (half width 1.02, r 0.9)."""
    dx, dr = abs(p[0]), math.hypot(p[1], p[2] - RADIUS)
    def cyl(h, r): return math.hypot(max(dx - h, 0.0), max(dr - r, 0.0)) if (dx > h or dr > r) else -min(h - dx, r - dr)
    return min(cyl(0.78, RADIUS + 0.04), cyl(1.02, 0.9))


def merge(dst, src, smooth=True):
    mm = {v: dst.verts.new(v.co) for v in src.verts}
    for f in src.faces:
        try: nf = dst.faces.new([mm[v] for v in f.verts]); nf.material_index = f.material_index; nf.smooth = smooth
        except ValueError: pass
    src.free()


def carved_column(bm, x, y, h, broken, seed, lean=0.0, a=0.66):
    """Sandstone column in the ruinkit manner: one swept surface (plinth, shaft with entasis, neck groove, flared capital), weathered; a broken one ends in a jagged snap."""
    b = bmesh.new()
    if not broken: prof = [(-0.6, 0.98, 0.16), (0, 0.98, 0.16), (0.32, 0.98, 0.16), (0.32, 0.82, 0.14), (0.55, a + 0.08, a + 0.08), (1.1, a, a), (h * 0.5, a + 0.04, a + 0.04), (h - 1.25, a - 0.04, a - 0.04), (h - 0.8, a - 0.08, a - 0.08), (h - 0.72, a - 0.02, a - 0.02), (h - 0.35, a + 0.22, 0.45), (h - 0.30, a + 0.32, 0.2), (h, a + 0.38, 0.16)]
    else: prof = [(-0.6, 0.98, 0.16), (0, 0.98, 0.16), (0.32, 0.98, 0.16), (0.32, 0.82, 0.14), (0.55, a + 0.08, a + 0.08), (1.1, a, a), (h * 0.55, a + 0.04, a + 0.04), (h, a - 0.02, a - 0.02)]
    RK.sweep(b, RK.column_path(0, 0, prof, step=0.3), n=24); RK.normals(b)
    def flutes(v):
        z = v.co.z; w = max(0.0, min(1.0, (z - 0.8) / 0.6)) * (1.0 if broken else max(0.0, min(1.0, ((h - 1.5) - z) / 0.6)))
        return -0.06 * w * 0.5 * (1.0 + math.cos(8 * math.atan2(v.co.y, v.co.x)))
    RK.weather(b, seed, amp=1.0, layer=1.1, extra=flutes)
    if broken: RK.jag(b, [v for v in b.verts if v.co.z > h - 0.55], Vector((0, 0, h)), Vector((0, 0, 1)), 0.4, 1.3, seed)
    zc = [(-1, 0.34, 1)] + ([] if broken else [(h - 0.31, h + 1, 2), (h - 1.0, h - 0.82, 1)])
    RK.cut_bands(b, zc, 0)
    for v in b.verts: v.co.x += x + lean * (max(v.co.z, 0) / h) ** 2; v.co.y += y
    merge(bm, b)


def beam(bm, c0, c1, a, b_, seed, jag_end=1):
    """A dressed beam (rounded-rect sweep between c0 and c1) with a jagged break at its free end; weathered like the columns."""
    bb = bmesh.new(); c0, c1 = Vector(c0), Vector(c1)
    path = [(c0 + (c1 - c0) * (i / 7), a, b_, 0.1) for i in range(8)]
    rings, caps = RK.sweep(bb, path, n=20, vhint=Vector((0, 1, 0))); RK.normals(bb); RK.weather(bb, seed, amp=0.8, layer=1.0)
    if jag_end: RK.jag(bb, [v for v in bb.verts if (v.co - c1).length < b_ * 1.6], c1, (c1 - c0).normalized(), 0.3, 1.5, seed)
    RK.cut_bands(bb, [(-9, 99, 0)], 0)
    merge(bm, bb)


# ------------------------------------------------------------------ carved back wall (ALCOVE2)
WALL_Y, WALL_X = -4.5, 4.4
COURSES = [(-0.3, 0.8, 1), (0.8, 0.95, 0), (1.75, 0.8, 0), (2.55, 0.8, 2), (3.35, 0.6, 0)]   # (z0, height, slot): foundation dark, body red, body red, glyph frieze pale, cornice red
FRIEZE = (2.55, 3.35)


def _cap(p, a, b, w):
    pa = (p[0] - a[0], p[1] - a[1]); ba = (b[0] - a[0], b[1] - a[1]); t = max(0.0, min(1.0, (pa[0] * ba[0] + pa[1] * ba[1]) / (ba[0] ** 2 + ba[1] ** 2 + 1e-9)))
    return math.hypot(pa[0] - ba[0] * t, pa[1] - ba[1] * t) - w


def glyph_sdf(kind, u, v, w=0.032):
    """Signed distance (m, < 0 = carved) of one frieze glyph in its cell (u, v in metres from the cell centre)."""
    p = (u, v)
    if kind == 0: return abs(math.hypot(u, v * 0.9) - 0.13) - w                                                     # ring
    if kind == 1: return min(_cap(p, (0, -0.2), (0, 0.1), w), _cap(p, (-0.11, 0.0), (0.11, 0.0), w), abs(math.hypot(u, v - 0.16) - 0.06) - w)   # ankh
    if kind == 2: return min(_cap(p, (-0.13, 0.12), (0, 0.0), w), _cap(p, (0, 0.0), (0.13, 0.12), w), _cap(p, (-0.13, -0.08), (0, -0.2), w), _cap(p, (0, -0.2), (0.13, -0.08), w))   # chevrons
    if kind == 3: return min(abs(math.hypot(u / 0.15, v / 0.085) - 1.0) * 0.085 - w * 0.8, math.hypot(u, v) - 0.045)   # eye
    if kind == 4: return min(_cap(p, (-0.1, y), (0.1, y), w) for y in (-0.15, 0.0, 0.15))                         # three bars
    if kind == 5: return min(abs(v - yy - 0.045 * math.sin(u * 32.0)) - w * 0.9 for yy in (-0.08, 0.1))            # water waves
    return min(math.hypot(u, v) - 0.06, abs(math.hypot(u, v) - 0.14) - w * 0.8)                                  # sun disc + ring


def wall_depth(x, z, J):
    """Face offset (m, + toward the viewer) of the carved wall at (x, z): swell, spalls, per-block stand-off, joint grooves, sunk frieze panel, deep glyphs."""
    d = 0.05 * fr((x * 0.35, z * 0.45, 3.1), 51, 3)
    for (cx, cz, rr, dp) in J["spalls"]: d -= dp * sm(rr, rr * 0.35, math.hypot(x - cx, (z - cz) * 1.2))
    for ci, (z0, h, _r) in enumerate(COURSES):
        if z0 <= z < z0 + h or (ci == len(COURSES) - 1 and z >= z0):
            joints = J["joints"][ci]
            d -= 0.06 * sm(0.04, 0.012, abs(z - z0)) if ci else 0.0                        # bed joint at the course's base
            for jx in joints: d -= 0.06 * sm(0.04, 0.012, abs(x - jx))                      # head joints, staggered course to course
            for k, (ja, jb) in enumerate(zip([-9] + joints, joints + [9])):                 # each block stands a little proud / sunk, and some are fallen away
                if ja <= x < jb:
                    d += J["proud"][ci][k] + (-0.22 * sm(0.05, 0.1, min(x - ja, jb - x, z - z0, z0 + h - z)) if (ci, k) in J["gone"] else 0.0)
            break
    z0, z1 = FRIEZE
    fx = sm(WALL_X - 0.1, WALL_X - 0.5, abs(x)); pan = sm(z0 + 0.04, z0 + 0.12, z) * sm(z1 - 0.03, z1 - 0.11, z)
    d -= 0.05 * pan * fx                                                                    # the frieze is a sunk panel with bevelled edges ...
    if pan > 0.5 and abs(x) < WALL_X - 0.5 and not any(ci == 3 and ja <= x < jb for (ci, k) in J["gone"] for ja, jb in [(([-9] + J["joints"][3])[k], (J["joints"][3] + [9])[k])]):
        zc = 0.5 * (z0 + z1); i = int(math.floor((x + WALL_X) / 0.4)); cu = -WALL_X + 0.4 * i + 0.2
        kind = J["glyphs"][i % len(J["glyphs"])]; g = glyph_sdf(kind, x - cu, z - zc)
        d -= 0.075 * sm(0.0, -0.012, g)                                                     # ... and the glyphs are cut 7.5 cm deeper into it (recessed, not raised)
    return d


def wall(bm):
    """Back wall as ONE continuous displaced surface (ruinkit / rockreal manner): a dense grid is displaced by wall_depth, ragged at the top, closed into a slab and decimated; materials by straight cuts at course edges."""
    rnd = random.Random(910)
    J = dict(joints=[], proud=[], gone=set(), spalls=[], glyphs=[rnd.choice([0, 1, 2, 3, 4, 5, 6]) for _ in range(22)])
    for ci, (z0, h, _r) in enumerate(COURSES):
        xs = []; x = -WALL_X + rnd.uniform(0.9, 2.1)
        while x < WALL_X - 0.7: xs.append(round(x, 3)); x += rnd.uniform(1.25, 2.3)
        J["joints"].append(xs); J["proud"].append([rnd.uniform(-0.025, 0.03) for _ in range(len(xs) + 1)])
        if ci in (3, 4):
            for k in range(len(xs) + 1):
                if rnd.random() < 0.25 + 0.2 * (ci == 4): J["gone"].add((ci, k))
    for _ in range(26): J["spalls"].append((rnd.uniform(-WALL_X, WALL_X), rnd.uniform(-0.1, 3.7), rnd.uniform(0.07, 0.2), rnd.uniform(0.03, 0.07)))
    def top(x): return 2.7 + 1.2 * sm(0.8, 3.6, abs(x)) + 0.55 * (fr((x * 0.7, 0.3, 4.4), 52, 3) + 0.4) + (0.0 if abs(x) > 1.2 else -0.35)
    NX, DX = int(2 * WALL_X / 0.025), 0.025
    rows = [-0.3 + 0.04 * j for j in range(int((3.3 + 0.3) / 0.04) + 1)]   # uniform rows up to z 3.3, then ragged cap rows follow the top profile
    CAP = 12; bm2 = bmesh.new(); grid = []
    for i in range(NX + 1):
        x = -WALL_X + i * DX; col = []; zt = max(top(x), 3.5)
        zs = rows + [rows[-1] + (zt - rows[-1]) * (k + 1) / CAP for k in range(CAP)]
        for z in zs: col.append(bm2.verts.new((x, WALL_Y + wall_depth(x, z, J), z)))
        grid.append(col)
    for i in range(NX):
        for j in range(len(grid[i]) - 1): bm2.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces[:])
    ex = bmesh.ops.extrude_edge_only(bm2, edges=[e for e in bm2.edges if e.is_boundary])
    for v in [g for g in ex["geom"] if isinstance(g, bmesh.types.BMVert)]: v.co.y = WALL_Y - 0.9
    bmesh.ops.holes_fill(bm2, edges=[e for e in bm2.edges if e.is_boundary], sides=0)
    bmesh.ops.triangulate(bm2, faces=bm2.faces[:]); bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces[:])
    me = bpy.data.meshes.new("wallg"); bm2.to_mesh(me); bm2.free(); ob = bpy.data.objects.new("wallg", me); bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    md = ob.modifiers.new("d", 'DECIMATE'); md.decimate_type = 'COLLAPSE'; md.ratio = float(os.environ.get("WALL_RATIO", "0.03")); md.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="d")
    b3 = bmesh.new(); b3.from_mesh(ob.data); bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
    RK.cut_bands(b3, [(z0, z0 + h, r) for z0, h, r in COURSES[1:]] + [(-9, COURSES[0][0] + COURSES[0][1], 1)], 0)
    for f in b3.faces: f.smooth = False
    merge(bm, b3, smooth=False)


def alcove_sweep(o, step=0.25):
    """Minimum distance from the alcove mesh to the wheel envelope while the wheel drifts OUT along WheelChaseRules.Lateral / S (Tune.Default: EntryRun 14, AlcoveLat -10.5, Weave 2.6, WeaveK 0.19): centre at x = Lateral - AlcoveLat, y = S, z = RADIUS, for S = 0..30 m, both lateral signs."""
    def Sm(t): return 0.0 if t <= 0 else 1.0 if t >= 1 else t * t * (3 - 2 * t)
    best = 1e9; vs = [v.co.copy() for v in o.data.vertices]
    for sign in (1, -1):
        for k in range(int(30 / step) + 1):
            sv = k * step; ent = Sm(sv / 14.0); lat = (-10.5 + (2.6 * math.sin(sv * 0.19) + 10.5) * ent) + 10.5
            cx, cy = sign * lat, sv
            for q in vs:
                if abs(q.x - cx) < 4.0 and abs(q.y - cy) < 4.5: best = min(best, wheel_gap((q.x - cx, q.y - cy, q.z)))
    return round(best, 3)


def alcove():
    """Ruined cradle (SAILART rework): carved sandstone columns / dressed ashlar with a glyph frieze instead of brick courses; EVERY piece stays >= 0.15 m from the wheel (wheel_gap, checked into the manifest)."""
    bm = bmesh.new(); rnd = random.Random(77)
    carved_column(bm, -3.15, -2.6, 6.2, False, 41, lean=-0.35)       # tall column, leaning AWAY from the wheel, carries the half lintel
    carved_column(bm, 3.2, -2.9, 3.0, True, 42, lean=0.15)           # snapped stump
    beam(bm, (-3.15, -2.6, 6.9), (-0.55, -2.55, 6.55), 0.5, 0.42, 5)                      # lintel half still on the tall column, its free end 1.3 m above the wheel's crown
    # the other half fell behind the stump and lies broken on the ground
    bf = bmesh.new(); rings, caps = RK.sweep(bf, [(Vector((2.2 + 0.45 * i, -4.1 + 0.28 * i, 0.5)), 0.5, 0.42, 0.1) for i in range(7)], n=20, vhint=Vector((0, 0, 1))); RK.normals(bf); RK.weather(bf, 6, amp=1.0); RK.cut_bands(bf, [(-9, 99, 2)], 2); merge(bm, bf)
    # a fallen drum beside the stump
    bd = bmesh.new(); RK.sweep(bd, [(Vector((4.0 + 0.2 * i, -1.4 - 0.1 * i, 0.62)), 0.62, 0.62, 0.62) for i in range(5)], n=18, vhint=Vector((0, 0, 1))); RK.normals(bd); RK.weather(bd, 8, amp=1.2); RK.cut_bands(bd, [(-9, 99, 0)], 0); merge(bm, bd)
    # chocks: side wedges flank the rim (inner face >= 1.05 from the axle line, rim half width 0.78) and two back chocks keep the wheel from rolling into the wall
    for sx in (-1, 1): blk(bm, (sx * 1.5, -2.05, 0.35), (0.9, 1.0, 0.7), 11 + sx, rot=(0, 0, 0.08 * sx), role=1, rd=18.0, dims=(2, 2, 2), rough=0.02)
    for sx, role in ((-1, 0), (1, 2)): blk(bm, (sx * 0.5, -2.45, 0.30), (0.9, 0.8, 0.6), 13 + sx, rot=(0.0, 0.0, 0.12 * sx), role=role, rd=18.0, dims=(2, 2, 2), rough=0.02)
    wall(bm)
    # strays on the apron, kept off the wheel footprint
    for i, (x, y, s) in enumerate([(-4.2, 0.6, 0.55), (4.5, 1.5, 0.7), (-3.9, 2.3, 0.4), (3.9, -0.4, 0.45), (5.0, -2.2, 0.35)]):
        blk(bm, (x, y, s * 0.4), (s * 1.3, s * 1.1, s * 0.9), 20 + i, rot=(rnd.uniform(-.3, .3), rnd.uniform(-.3, .3), rnd.uniform(0, 3)), role=rnd.choice([0, 0, 2]), rd=5.0)
    return AG.finish("alc", bm, R3)


def alcove_clearances(o):
    """Min distance from the alcove mesh to the wheel envelope, overall (wheel resting at (0,0,RADIUS))."""
    return round(min(wheel_gap(v.co) for v in o.data.vertices), 3)


# ------------------------------------------------------------------ plates
def sdf_capsule(p, a, b, r):
    pa = (p[0] - a[0], p[1] - a[1]); ba = (b[0] - a[0], b[1] - a[1]); t = max(0.0, min(1.0, (pa[0] * ba[0] + pa[1] * ba[1]) / (ba[0] ** 2 + ba[1] ** 2 + 1e-9)))
    return math.hypot(pa[0] - ba[0] * t, pa[1] - ba[1] * t) - r


def sdf_ell(p, c, rx, ry): return (math.hypot((p[0] - c[0]) / rx, (p[1] - c[1]) / ry) - 1.0) * min(rx, ry)


def sdf_hand(p):
    d = sdf_ell(p, (0, -0.32), 0.36, 0.40)
    for x, l in ((-0.27, 0.52), (-0.09, 0.66), (0.09, 0.62), (0.27, 0.48)): d = min(d, sdf_capsule(p, (x, 0.0), (x * 1.08, l), 0.075))
    return min(d, sdf_capsule(p, (0.30, -0.35), (0.66, -0.02), 0.088))


def sdf_foot(p):
    d = min(sdf_ell(p, (0.0, 0.08), 0.30, 0.50), sdf_ell(p, (-0.02, -0.46), 0.22, 0.27))
    for i, x in enumerate((-0.2, -0.07, 0.06, 0.18, 0.29)): d = min(d, math.hypot(p[0] - x, p[1] - (0.74 - 0.05 * i + (0.03 if i == 0 else 0))) - (0.105 - 0.012 * i))
    return d


def plate(kind, seed):
    """3.0 x 3.0 m verge slab (SAILART): deck top 0.18 (== the 3 x 0.18 x 3 collider), a raised stone lip (top 0.26) round it, a groove between, and a hand / foot carved 0.13 deep."""
    bm = bmesh.new(); N = 56; H = 1.5; top = 0.18; sdf = sdf_hand if kind == 'hand' else sdf_foot
    g = [[None] * (N + 1) for _ in range(N + 1)]; meta = {}
    for i in range(N + 1):
        for j in range(N + 1):
            x = -H + 2 * H * i / N; y = -H + 2 * H * j / N
            ex = max(abs(x), abs(y)); cor = math.hypot(max(abs(x) - 1.22, 0), max(abs(y) - 1.22, 0))
            d = sdf((x, y)); carve = 0.13 * (1 - sm(-0.035, 0.03, d)) * (1 - sm(1.0, 1.15, ex))                # >= 0.12 m deep, bevelled wall
            groove = 0.05 * math.exp(-((ex - 1.16) / 0.035) ** 2)                                                # joint between deck and lip
            lipm = sm(1.19, 1.23, ex) * (1 - sm(1.44, 1.49, ex)); lip = 0.085 * lipm                              # raised stone lip
            lipw = 0.05 * lipm * max(0.0, fr((x * 1.4, y * 1.4, 0.0), seed + 7, 2) - 0.05) * 2                  # chipped / worn lip
            dip = 0.03 * math.exp(-(x * x + y * y) / 0.9)
            roll = 0.09 * sm(1.46, 1.5, ex) + 0.09 * sm(0.0, 0.3, cor) * sm(1.2, 1.3, ex) * 0.0
            joint = 0.03 * math.exp(-((x * 3.0 % 1.0 - 0.5) ** 2) / 0.0006) * 0.0
            z = top - carve - groove + lip - lipw - dip - roll + 0.012 * fr((x * 2.2, y * 2.2, seed), seed, 3)
            xx = x + 0.03 * fr((x, y, 3), seed + 1, 2) * sm(1.2, 1.45, ex); yy = y + 0.03 * fr((x, y, 5), seed + 2, 2) * sm(1.2, 1.45, ex)
            g[i][j] = bm.verts.new((xx, yy, z)); meta[(i, j)] = (d, carve, groove, dip, lipm)
    for i in range(N):
        for j in range(N):
            fc = bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1])); m = [meta[(i + a, j + b)] for a in (0, 1) for b in (0, 1)]
            carve = sum(q[1] for q in m) / 4; groove = sum(q[2] for q in m) / 4; dip = sum(q[3] for q in m) / 4; lipm = sum(q[4] for q in m) / 4
            fc.material_index = 1 if (carve > 0.03 or groove > 0.015) else (2 if (lipm > 0.5 and ((i // 10 + j // 10) % 3 == 0)) else (2 if dip > 0.022 else 0)); fc.smooth = False
    ring = [(i, 0) for i in range(N)] + [(N, j) for j in range(N)] + [(i, N) for i in range(N, 0, -1)] + [(0, j) for j in range(N, 0, -1)]
    low = {}
    for (i, j) in ring:
        c = g[i][j].co; low[(i, j)] = bm.verts.new((c.x * 0.99, c.y * 0.99, -0.12))
    for k in range(len(ring)):
        a, b = ring[k], ring[(k + 1) % len(ring)]
        try: bm.faces.new((g[a[0]][a[1]], low[a], low[b], g[b[0]][b[1]])).material_index = 0
        except ValueError: pass
    return AG.finish("plate", bm, R3)


def rubble():
    bm = bmesh.new(); rnd = random.Random(5)
    for i, (x, y, w, h, rot) in enumerate([(0, 0, 1.6, 1.0, 0.2), (1.5, 0.5, 1.1, 0.8, 1.0), (-1.4, 0.3, 1.0, 0.7, -0.6), (0.4, 1.3, 0.8, 0.6, 2.2), (-0.5, -1.1, 0.9, 0.7, 0.5), (2.5, -0.4, 0.7, 0.5, 0.9), (-2.4, -0.2, 0.75, 0.5, 2.0)]):
        blk(bm, (x, y, h * 0.4 - 0.12), (w, w * rnd.uniform(0.8, 1.1), h), 60 + i, rot=(rnd.uniform(-.25, .25), rnd.uniform(-.25, .25), rot), role=rnd.choice([0, 0, 2, 1]), rd=4.0)
    n0 = len(bm.verts); AG.pillar(bm, 9, 1.5, 0.55, 0.52, root=0.3, top_r=0.9, flare=0.2, lean=0.0, seg=16, rings_per_m=2.0, cap=0.03)
    M = Matrix.Translation((0.9, -1.6, 0.35)) @ Euler((0, 1.35, 0.5)).to_matrix().to_4x4()
    for v in bm.verts[n0:]: v.co = M @ v.co
    return AG.finish("rub", bm, R3)


def named(name, o):
    o.name = name; bpy.context.view_layer.objects.active = o; return o


ASSETS = {
    "Own_Avenue_Wheel_01": (wheel, lambda r: (0, 0, 0), lambda r: 7.5),
    "Own_Avenue_Alcove_01": (alcove, lambda r: (0, -1.5, 3.0), lambda r: 17.0),
    "Own_Avenue_PlateHand_01": (lambda: plate('hand', 3), lambda r: (0, 0, 0.1), lambda r: 5.5),
    "Own_Avenue_PlateFoot_01": (lambda: plate('foot', 4), lambda r: (0, 0, 0.1), lambda r: 5.5),
    "Own_Avenue_ChannelRubble_01": (rubble, lambda r: (0, 0, 0.5), lambda r: 7.0),
}

if __name__ == "__main__":
    only = os.environ.get("ONLY"); sheets = os.environ.get("SHEETS") or f"{C.root()}/Logs/evidence/WHEELART"; res = int(os.environ.get("RES", "300"))
    out = f"{C.root()}/Assets/_Project/Art/Own/Avenue"; mf = f"{out}/manifest.json"; manifest = json.load(open(mf)) if os.path.exists(mf) else {}
    for name, (fn, tgt, dist) in ASSETS.items():
        if only and only not in name: continue
        C.reset(); o = named(name, fn()); r = C.report(o)
        if "Alcove" in name: r["wheel_clearance_m"] = alcove_clearances(o); r["wheel_exit_sweep_min_m"] = alcove_sweep(o); print("CLEAR", r["wheel_clearance_m"], r["wheel_exit_sweep_min_m"]); assert min(r["wheel_clearance_m"], r["wheel_exit_sweep_min_m"]) >= 0.15, "alcove touches the wheel: %s %s" % (r["wheel_clearance_m"], r["wheel_exit_sweep_min_m"])
        manifest[name] = r
        C.export_fbx(f"{out}/{name}.fbx")
        C.render_sheet(f"{sheets}/{name}.png", res=res, target=tgt(r), dist=dist(r)); print("ASSET", json.dumps(r))
    if not only or only == "assembly":
        # combined assembly: wheel sleeping in the alcove, both plates, rubble (proof of fit)
        C.reset(); a = named("alc", alcove()); w = named("wh", wheel()); w.location = (0, 0, RADIUS)
        for nm, k, x in (("ph", 'hand', -9.0), ("pf", 'foot', 9.0)):
            p = named(nm, plate(k, 3)); p.location = (x, 5.0, 0)
        ru = named("ru", rubble()); ru.location = (0, 9.0, 0)
        C.render_sheet(f"{sheets}/_assembly.png", res=res + 60, target=(0, 2, 2.5), dist=22.0)
    manifest["_constants"] = dict(radius=RADIUS, width=WIDTH, plate=3.0, deck_top=0.18, lip_top=0.26)
    json.dump(manifest, open(mf, "w"), indent=1)
