"""Own_Pyramid_Summit*: the start set piece on the pyramid plateau (lane SUMMITPAYOFF): carved obelisk pair, broken sun disc (+ its fallen wedge), a toppled sphinx/pharaoh head half buried in
sand, a tomb facade with a sunken stair that leads nowhere (black door), a procession relief frieze, offering pot clusters and low sand drifts.
Same idiom as props_hero (continuous carved surfaces, world-metre box UVs / 6, material roles Sandstone/Strata/Gold/Hiero, faces -Y, origin = base centre). Roles added: Void (door black), Drift (wind sand).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_summit.py   (ONLY=SummitDisc_01,... for a subset). Tri tiers: hero <= 6k (Docs/design/ART_STANDARDS.md)."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, Matrix
import props_hero as HR
from props_hero import H, loft, ball, ring_xz, pharaoh_head, cavetto, glyph_mark
import props_pyramid as P
from props_desert import lathe

C.PALETTE.update(Void=(0.012, 0.010, 0.010), Drift=(0.86, 0.70, 0.48))


def xform(bm, fn):
    for v in bm.verts: v.co = fn(v.co)


def copy_into(src, dst, fn=None):
    m = {v: dst.verts.new(fn(v.co) if fn else v.co) for v in src.verts}
    for f in src.faces:
        try: dst.faces.new([m[v] for v in f.verts])
        except ValueError: pass


def rot_y(a, pivot=Vector((0, 0, 0))):
    M = Matrix.Rotation(a, 3, 'Y'); return lambda p: M @ (p - pivot) + pivot


def rot_x(a, pivot=Vector((0, 0, 0))):
    M = Matrix.Rotation(a, 3, 'X'); return lambda p: M @ (p - pivot) + pivot


# ---------------------------------------------------------------------------------------------- OBELISKS
def obelisk_a(): return HR.obelisk(10.5, 1.15, 41, d=0.07)
def obelisk_b(): return HR.obelisk(8.8, 1.0, 42, d=0.07)


# ---------------------------------------------------------------------------------------------- SUN DISC
def disc_outline(a, R=2.2):
    """Radius of the broken disc at angle a (rad, 0 = +X): a jagged bite out of the upper right."""
    a0, a1 = 0.35, 1.75
    t = (a % math.tau - a0) / (a1 - a0)
    if 0 < t < 1:
        j = 0.82 + 0.25 * math.sin(a * 23.0) * math.cos(a * 11.0)
        return R - 1.25 * (math.sin(math.pi * t) ** 0.55) * j
    return R


def sun_disc():
    """Standing disc 4.4 m across, 0.5 m thick, faces -Y, leaning back on a stepped plinth; concentric carved bands, gold boss, radial ray marks, a jagged bite missing."""
    rnd = random.Random(7); h = H(); sa = h.get("Sandstone", False); st = h.get("Strata", False); gd = h.get("Gold", False); sm = h.get("Sandstone", True)
    SEG = 72; cz = 2.55; disc = bmesh.new(); dst = bmesh.new(); gdb = bmesh.new()
    def ring(frac, y):
        return [Vector((math.cos(a) * disc_outline(a) * frac, y, cz + math.sin(a) * disc_outline(a) * frac)) for a in (k / SEG * math.tau for k in range(SEG))]
    prof = [(0.06, 0.24), (0.97, 0.24), (1.0, 0.20), (1.0, -0.18), (0.97, -0.22), (0.90, -0.22), (0.90, -0.17), (0.68, -0.17), (0.68, -0.205), (0.62, -0.205), (0.62, -0.17), (0.28, -0.17), (0.06, -0.17)]
    loft(disc, [ring(f, y) for f, y in prof], cap0=True, cap1=True)
    boss = [(0.30, -0.17), (0.28, -0.25), (0.18, -0.31), (0.04, -0.33)]
    loft(gdb, [[Vector((math.cos(a) * r, y, cz + math.sin(a) * r)) for a in (k / 24 * math.tau for k in range(24))] for r, y in boss], cap0=True, cap1=True)
    # radial rays between r 0.36R and 0.60R (raised strips in Strata), skipped inside the bite
    ray = bmesh.new()
    for k in range(32):
        a = k / 32 * math.tau
        if disc_outline(a) < 2.0: continue
        r0, r1 = 0.36 * 2.2, 0.60 * 2.2; rm = (r0 + r1) / 2
        c, s = math.cos(a), math.sin(a); pm = bmesh.new()
        P.box(pm, (0, 0, 0), (r1 - r0, 0.05, 0.07))
        xform(pm, lambda p: Vector((c * (p.x + rm) - s * p.z, -0.195, cz + s * (p.x + rm) + c * p.z)))
        copy_into(pm, ray); pm.free()
    # glyph ticks on the outer band
    band = bmesh.new()
    for k in range(40):
        a = k / 40 * math.tau
        if disc_outline(a) < 2.1: continue
        r = 0.79 * 2.2; gm = bmesh.new(); glyph_mark(gm, rnd, 0, 0, 0.07, 0.2, 0.03, 0.0)
        xform(gm, lambda p, a=a: Vector((math.cos(a) * (r + p.z) - math.sin(a) * p.x, -0.17 + p.y, cz + math.sin(a) * (r + p.z) + math.cos(a) * p.x)))
        copy_into(gm, band); gm.free()
    lean = rot_x(-0.13, Vector((0, 0, 0.55)))
    copy_into(disc, sm, lean); copy_into(ray, st, lean); copy_into(band, st, lean); copy_into(gdb, gd, lean)
    for b in (disc, dst, gdb, ray, band): b.free()
    # plinth: stepped block and the cradle blocks the disc rests in
    P.frustum(st, (0, 0.1, 0), 3.6, 1.7, 3.3, 1.5, 0.55)
    P.frustum(sa, (0, 0.1, 0.55), 2.8, 1.1, 2.6, 1.0, 0.35)
    P.box(sa, (-1.15, 0.45, 1.1), (0.7, 0.7, 0.9), 0.25, 0.1); P.box(sa, (1.1, 0.45, 1.0), (0.6, 0.7, 0.7), -0.2)
    # the fallen wedge: a chunk of the disc face lying in front, rays still on it
    wedge = [(-0.6, -2.4, 0.0), (0.9, -2.2, 0.0), (0.7, -3.6, 0.0), (-0.4, -3.9, 0.0), (-0.5, -2.5, 0.38), (0.8, -2.3, 0.3), (0.6, -3.4, 0.26), (-0.3, -3.7, 0.36)]
    P.hull(sa, [(x * 0.95 + 0.9, y, z) for x, y, z in wedge])
    for i in range(5): P.box(st, (0.55 + i * 0.22, -3.0 - i * 0.18, 0.4 + 0.02 * i), (0.07, 0.8, 0.04), 0.1 * i)
    # a few chips of rubble
    for i in range(4):
        ball(sa, (rnd.uniform(-2.2, 2.4), rnd.uniform(-3.4, -1.6), 0.12), (0.34, 0.3, 0.22), sub=2, noise=0.2, seed=i)
    return h.finish("sundisc")


# ---------------------------------------------------------------------------------------------- SPHINX HEAD FRAGMENT
def clean(h):
    """Merge by distance and drop loose verts/edges so no peg or speck survives."""
    for bm in h.p.values():
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.003)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')


def head_fragment():
    """Toppled carved pharaoh head (block_head: planar face, brow, eyes, lips, nemes, lappets, beard; ~3.3 m) lying rolled on one cheek in a sand drift with broken blocks; faces -Y, slightly up."""
    h = H(); HR.block_head(h, 0.0, 0.0, 0.0, 1.55, lap=0.5)
    piv = Vector((0, 0, 1.2))
    f1, f2 = rot_x(-0.12, piv), rot_y(0.95, piv)
    for bm in h.p.values(): xform(bm, lambda p: f2(f1(p)) + Vector((0, 0, 1.0)))
    sa = h.get("Sandstone", False); st = h.get("Strata", False); dr = h.get("Drift", True); rnd = random.Random(12)
    ball(dr, (0.0, 0.9, 0.3), (3.0, 2.3, 1.05), sub=3, noise=0.04, seed=3)                   # sand drift banked against the back and neck
    ball(dr, (-0.2, -2.1, 0.0), (2.3, 1.0, 0.3), sub=3, noise=0.05, seed=4)                  # drift tongue in front of the chin
    P.box(sa, (-2.4, 0.4, 0.4), (1.3, 1.2, 0.8), 0.35, 0.08); P.box(st, (2.3, -0.2, 0.35), (1.1, 0.9, 0.7), -0.4, 0.1)   # broken neck / body blocks
    P.box(st, (1.5, -1.6, 0.18), (0.9, 0.7, 0.36), 0.7, 0.05)
    clean(h)
    return h.finish("headfrag")


# ---------------------------------------------------------------------------------------------- TOMB
def figure(bm, x, z, facing, s=1.0, y=0.0, d=0.08):
    """Raised profile figure (about 1.5 m tall at s=1) standing on a face at y, looking toward `facing` (+-1 along X): head, torso, kilt, legs, an arm holding an offering."""
    f = facing
    def B(cx, cz, w, hh, dd=d): P.box(bm, (x + f * cx * s, y - dd / 2 + 0.005, z + cz * s), (w * s, dd, hh * s))
    B(0.0, 1.35, 0.22, 0.26); B(f * 0.08, 1.33, 0.12, 0.06, d + 0.01)      # head, nose
    B(0.0, 1.0, 0.30, 0.46); B(0.0, 0.58, 0.40, 0.34)                         # torso, kilt
    B(-0.08 * f, 0.18, 0.12, 0.38); B(0.10 * f, 0.18, 0.12, 0.38)             # legs
    B(f * 0.30, 1.02, 0.34, 0.08); B(f * 0.52, 1.12, 0.16, 0.20, d + 0.01)   # forearm + offering


def tomb():
    """Mastaba facade 9 x 5 x 5.4 m: two battered piers, a lintel with a carved glyph band and a cavetto cornice, a black door, and in front a raised forecourt with a stair running DOWN to the door
    (a dead end: the door is solid black). Raised figure reliefs on both piers. Front faces -Y; the forecourt ends at y = -6.4."""
    rnd = random.Random(21); h = H(); sa = h.get("Sandstone", False); st = h.get("Strata", False); gd = h.get("Gold", False); vd = h.get("Void", False); dr = h.get("Drift", True)
    top = 4.5; DOOR = 1.15; SILL = 0.35; DH = 3.3
    for sx in (-1, 1):   # piers (battered: 3.4 wide at the foot)
        P.hull(sa, [(sx * a, y, z) for a, y, z in ((DOOR, -2.5, 0), (4.5, -2.5, 0), (DOOR, 2.5, 0), (4.5, 2.5, 0), (DOOR, -2.2, top), (4.1, -2.2, top), (DOOR, 2.2, top), (4.1, 2.2, top))])
    P.hull(sa, [(x, y, z) for x, y, z in ((-DOOR, -2.4, SILL + DH), (DOOR, -2.4, SILL + DH), (-DOOR, 2.3, SILL + DH), (DOOR, 2.3, SILL + DH), (-DOOR, -2.2, top), (DOOR, -2.2, top), (-DOOR, 2.2, top), (DOOR, 2.2, top))])   # lintel
    P.box(vd, (0, -0.4, SILL + DH / 2), (DOOR * 2 + 0.2, 0.2, DH + 0.2))        # the black door (back wall of the recess)
    P.box(st, (0, 0.0, SILL / 2), (DOOR * 2 + 0.1, 5.0, SILL))                  # threshold slab
    for sx in (-1, 1): P.box(st, (sx * (DOOR + 0.12), -2.0, (SILL + DH) / 2 + 0.2), (0.28, 0.5, DH + SILL - 0.1))   # carved jambs
    cavetto(sa, 0, 0, top, 8.2, 4.4, 0.62, 0.5, n=6); P.box(st, (0, 0, top + 0.62 + 0.12), (9.4, 5.6, 0.24))
    P.box(gd, (0, -2.6, SILL + DH + 0.28), (2.9, 0.12, 0.12))                  # gold lintel strip
    # glyph band over the door and the cornice
    gm = bmesh.new()
    for i in range(14): glyph_mark(gm, rnd, (i - 6.5) * 0.42, SILL + DH + 0.55, 0.09, 0.3, 0.08, -2.25 + 0.2)
    copy_into(gm, st); gm.free()
    # figures on the piers: 3 per pier, procession toward the door
    for sx in (-1, 1):
        for i in range(3):
            figure(st, sx * (1.95 + i * 0.85), 0.85, -sx, 1.35, y=-2.47)
        # border strips
        P.box(st, (sx * 3.2, -2.5, 3.0), (3.0, 0.05, 0.08)); P.box(st, (sx * 3.2, -2.5, 0.6), (3.0, 0.05, 0.08))
        for i in range(5): glyph_mark(st, rnd, sx * (1.9 + i * 0.55), 3.6, 0.07, 0.24, 0.07, -2.35 + 0.0)
    # forecourt: raised slabs either side of a stair that descends to the door
    FH = 1.9
    for sx in (-1, 1):
        P.hull(sa, [(sx * a, y, z) for a, y, z in ((1.55, -2.5, 0), (4.3, -2.5, 0), (1.55, -6.4, 0), (4.6, -6.4, 0), (1.55, -2.5, FH), (4.1, -2.5, FH), (1.55, -6.4, FH), (4.3, -6.4, FH))])
        P.box(st, (sx * 2.95, -4.5, FH + 0.08), (3.0, 4.2, 0.16))              # coping
    n = 8
    for i in range(n):   # steps fall from FH at the front to SILL at the door
        z1 = FH - (FH - SILL) * (i + 1) / n; y0 = -6.4 + i * (3.9 / n)
        P.box(st, (0, y0 + 0.24, z1 / 2 + 0.0), (3.1, 3.9 / n * 0.98, max(z1, 0.1)))
    P.box(sa, (0, -2.75, SILL + 0.1), (2.5, 0.5, 0.2))
    # sand banking across the lowest steps and against the pier foot
    ball(dr, (0.4, -2.9, 0.2), (1.9, 1.3, 0.55), sub=2, noise=0.1, seed=9); ball(dr, (-4.9, -3.5, 0.0), (1.4, 1.6, 0.55), sub=2, noise=0.08, seed=10)
    for i in range(3): ball(sa, (rnd.uniform(-3.5, 3.5), rnd.uniform(-7.2, -6.5), 0.12), (0.36, 0.3, 0.24), sub=2, noise=0.25, seed=i)
    return h.finish("tomb")


# ---------------------------------------------------------------------------------------------- RELIEF FRIEZE
def frieze():
    """Low carved procession wall 6 x 0.8 x 1.5 m: plinth, face with 8 raised walking figures + glyph band, cavetto cap. Faces -Y. Tile along X."""
    rnd = random.Random(33); h = H(); sa = h.get("Sandstone", False); st = h.get("Strata", False)
    P.box(st, (0, 0, 0.15), (6.2, 1.0, 0.3)); P.box(sa, (0, 0, 0.3 + 0.55), (6.0, 0.8, 1.1))
    cavetto(sa, 0, 0, 1.4, 6.0, 0.8, 0.28, 0.12, n=3); P.box(st, (0, 0, 1.7 + 0.04), (6.3, 1.0, 0.1))
    for i in range(8): figure(st, -2.6 + i * 0.74, 0.38, 1, 0.62, y=-0.4)
    for i in range(24): glyph_mark(st, rnd, -2.85 + i * 0.25, 1.28, 0.05, 0.12, 0.06, -0.4)
    P.box(st, (0, -0.4, 1.16), (5.7, 0.04, 0.05)); P.box(st, (0, -0.4, 0.34), (5.7, 0.04, 0.05))
    return h.finish("frieze")


# ---------------------------------------------------------------------------------------------- POTS + DRIFTS
POT_PROFILES = {
    "amph": [(0.00, 0.10), (0.04, 0.16), (0.22, 0.30), (0.45, 0.36), (0.70, 0.28), (0.90, 0.13), (1.02, 0.11), (1.08, 0.15)],
    "jar": [(0.00, 0.20), (0.05, 0.28), (0.28, 0.34), (0.48, 0.30), (0.58, 0.19), (0.64, 0.20)],
    "bowl": [(0.00, 0.18), (0.03, 0.28), (0.20, 0.44), (0.28, 0.46)],
}


def pot(dst, kind, cx, cy, sc, tilt=0.0, yaw=0.0, rim=None):
    t = bmesh.new(); lathe(t, [(z * sc, r * sc) for z, r in POT_PROFILES[kind]], 14, noise=0.015, seed=int(cx * 10 + cy * 7) & 255, cap_top=False, cap_bot=True)
    Rm = Matrix.Rotation(yaw, 3, 'Z'); Rt = Matrix.Rotation(tilt, 3, 'Y')
    copy_into(t, dst, lambda p: Rt @ (Rm @ p) + Vector((cx, cy, 0.0 + (0.28 * sc if tilt else 0.0)))); t.free()


def pots_a():
    h = H(); st = h.get("Strata", True); gd = h.get("Gold", True)
    pot(st, "amph", 0.0, 0.0, 1.2); pot(st, "amph", 0.55, 0.35, 1.0, yaw=1.0); pot(st, "jar", -0.55, 0.3, 1.0); pot(st, "bowl", 0.25, -0.6, 0.9)
    pot(st, "jar", 1.05, -0.2, 0.8, tilt=1.35, yaw=0.5)    # one tipped over
    ball(h.get("Drift", True), (1.55, -0.4, 0.05), (0.5, 0.35, 0.09), sub=2, noise=0.1, seed=1)    # spilled grain
    return h.finish("pots_a")


def pots_b():
    h = H(); st = h.get("Strata", True); sa = h.get("Sandstone", False)
    pot(st, "jar", 0.0, 0.0, 1.3); pot(st, "bowl", 0.7, 0.2, 1.1); pot(st, "amph", -0.6, -0.4, 1.1, yaw=2.0); pot(st, "amph", -0.2, 0.6, 0.8, tilt=1.2, yaw=1.7)
    P.box(sa, (0.4, -0.55, 0.12), (0.6, 0.6, 0.24), 0.3)
    return h.finish("pots_b")


def drift(seed, sx, sy):
    """SUMMITFX: a wind-banked sand mound as a height field: z = H (1 - q^2)^2 so the rim is tangent to the floor (no vertical edge, no plaster-blob silhouette), a gentle windward ramp,
    a steeper leeward crest and fine wind ripples. q is the warped elliptical radius; the mesh ends where q = 1 (z = 0). Footprint half-extents ~ sx, sy."""
    h = H(); bm = h.get("Drift", True)
    rnd = random.Random(seed); wa = rnd.uniform(0, math.tau); wx, wy = math.cos(wa), math.sin(wa)
    N = 44; ax, ay = sx * 1.05, sy * 1.05; HM = 0.34 + 0.07 * min(sx, sy)
    def hz(x, y):
        a = math.atan2(y / ay, x / ax); r = math.hypot(x / ax, y / ay)
        q = r / (1.0 + 0.16 * math.sin(3 * a + seed) + 0.09 * math.sin(5 * a + 2.0 * seed) + 0.05 * math.sin(9 * a + seed * 0.3))
        if q >= 1.0: return 0.0, q
        t = (x * wx + y * wy) / max(ax, ay)                      # + toward the lee
        base = HM * (1 - q * q) ** 2 * (1.0 + 0.30 * t - 0.25 * max(0.0, t) ** 2)
        u = -x * wy + y * wx
        rip = 0.013 * math.sin(11.0 * (x * wx + y * wy) + 2.2 * math.sin(0.9 * u + seed)) * min(1.0, base / 0.12)
        return max(0.0, base + rip), q
    g = {}; qs = {}
    for i in range(N + 1):
        for j in range(N + 1):
            x = (i / N * 2 - 1) * ax * 1.12; y = (j / N * 2 - 1) * ay * 1.12
            z, q = hz(x, y); g[(i, j)] = (x, y, z); qs[(i, j)] = q
    vm = {}
    def V(k):
        if k not in vm: vm[k] = bm.verts.new(g[k])
        return vm[k]
    for i in range(N):
        for j in range(N):
            ks = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            if min(qs[k] for k in ks) >= 1.0: continue
            try: bm.faces.new([V(k) for k in ks])
            except ValueError: pass
    return h.finish("drift")


def drift_a(): return drift(51, 3.4, 2.0)
def drift_b(): return drift(61, 2.4, 2.4)


A = {"Own_Pyramid_SummitObelisk_01": obelisk_a, "Own_Pyramid_SummitObelisk_02": obelisk_b, "Own_Pyramid_SummitDisc_01": sun_disc, "Own_Pyramid_SummitTomb_01": tomb, "Own_Pyramid_SummitFrieze_01": frieze, "Own_Pyramid_SummitPots_01": pots_a, "Own_Pyramid_SummitPots_02": pots_b,
     "Own_Pyramid_SummitDrift_01": drift_a, "Own_Pyramid_SummitDrift_02": drift_b}

if __name__ == "__main__":
    only = [s for s in os.environ.get("ONLY", "").split(",") if s]
    HR.run(A, "Pyramid", only)
