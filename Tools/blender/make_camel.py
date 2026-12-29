"""Dromedary camel: rigged, skinned, animated (Walk, Idle, Eat, KneelDown, KneelIdle, KneelUp). Headless:
  Blender -b -P Tools/blender/make_camel.py -- [--export DIR] [--sheet DIR]
Blender Z up, the camel faces -Y, left = +X. 1 unit = 1 m (shoulder 1.6 m, hump top ~2.15 m, nose to tail ~3.3 m).
Walk is a lateral-sequence four-beat gait (LH, LF, RH, RF), feet solved with 2-bone IK so stance feet do not slide: ground speed WALK_SPEED m/s is printed
(and written to camel_manifest.json) so Unity moves the animal at exactly the speed the feet travel. Export = one FBX with mesh + armature + all actions."""
import bpy, bmesh, math, os, sys, json
import numpy as np
from mathutils import Vector, Matrix, Quaternion

HERE = os.path.dirname(os.path.abspath(__file__))
R = math.radians
FPS = 30

# ------------------------------------------------------------------ skeleton (rest pose, armature space)
BONES = {  # name: (parent, head, tail, connected)
    "root":    (None,      (0, 0.0, 0.0),     (0, 0.0, 0.25), False),
    "pelvis":  ("root",    (0, 0.95, 1.50),   (0, 0.40, 1.52), False),
    "spine1":  ("pelvis",  None,              (0, -0.30, 1.52), True),
    "spine2":  ("spine1",  None,              (0, -0.95, 1.52), True),
    "neck1":   ("spine2",  None,              (0, -1.15, 1.86), True),
    "neck2":   ("neck1",   None,              (0, -1.27, 2.17), True),
    "neck3":   ("neck2",   None,              (0, -1.36, 2.43), True),
    "head":    ("neck3",   None,              (0, -2.04, 2.16), True),
    "ear_l":   ("head",    (0.08, -1.48, 2.63), (0.14, -1.46, 2.78), False),
    "ear_r":   ("head",    (-0.08, -1.48, 2.63), (-0.14, -1.46, 2.78), False),
    "tail1":   ("pelvis",  (0, 1.10, 1.50),   (0, 1.34, 1.22), False),
    "tail2":   ("tail1",   None,              (0, 1.42, 0.90), True),
    "tail3":   ("tail2",   None,              (0, 1.44, 0.62), True),
}
FRONT_X, HIND_X = 0.19, 0.20
LEGS = {  # leg name: (parent, side sign, hip y, hip z, knee y, knee z, fetlock y, fetlock z, toe y, front?)
    "F": ("spine2", -0.80, 1.34, -0.74, 0.66, -0.80, 0.14, -0.90, 0.02, True),
    "H": ("pelvis", 0.88, 1.50, 0.98, 0.70, 0.90, 0.14, 0.80, 0.02, False),
}
for side, sx in (("l", 1), ("r", -1)):
    for k, (par, hy, hz, ky, kz, fy, fz, ty, tz, front) in LEGS.items():
        x = sx * (FRONT_X if front else HIND_X)
        BONES[f"{k}U_{side}"] = (par, (x, hy, hz), (x, ky, kz), False)
        BONES[f"{k}L_{side}"] = (f"{k}U_{side}", None, (x, fy, fz), True)
        BONES[f"{k}F_{side}"] = (f"{k}L_{side}", None, (x, ty, tz), True)

# ------------------------------------------------------------------ mesh generation (raw lofts)
PARTS = []   # dict(verts, faces, mat, weights)


def wblend(v, bounds, bones, w):
    """Weights along a chain: bones[i] owns v < bounds[i]; linear blend of half-width w across each boundary."""
    out = {b: 0.0 for b in bones}
    for i, b in enumerate(bones):
        lo = -1e9 if i == 0 else bounds[i - 1]
        hi = 1e9 if i == len(bones) - 1 else bounds[i]
        a = 1.0
        if i > 0: a = min(a, max(0.0, min(1.0, (v - (lo - w)) / (2 * w))))
        if i < len(bones) - 1: a = min(a, max(0.0, min(1.0, ((hi + w) - v) / (2 * w))))
        out[b] = a
    s = sum(out.values()) or 1.0
    return {b: x / s for b, x in out.items() if x > 1e-4}


def ring_pts(c, tan, rw, rh, seg, p=2.4, ref=Vector((1, 0, 0))):
    t = Vector(tan).normalized()
    s = (ref - t * ref.dot(t))
    if s.length < 1e-4: s = Vector((0, 1, 0)) - t * t.y
    s.normalize(); f = t.cross(s).normalized()
    pts = []
    for i in range(seg):
        a = 2 * math.pi * i / seg; ca, sa = math.cos(a), math.sin(a)
        x = math.copysign(abs(ca) ** (2 / p), ca); y = math.copysign(abs(sa) ** (2 / p), sa)
        pts.append(Vector(c) + s * (rw * x) + f * (rh * y))
    return pts


def refine_rings(rings, n):
    """Catmull-Rom subdivision of a ring list: n-1 extra rings between each pair (centre, radii and tangent interpolated)."""
    if n <= 1 or len(rings) < 3: return rings
    def cr(p0, p1, p2, p3, t):
        return 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t)
    out = []
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]; rm = rings[max(i - 1, 0)]; rp = rings[min(i + 2, len(rings) - 1)]
        for k in range(n):
            t = k / n
            c = cr(Vector(rm[0]), Vector(r0[0]), Vector(r1[0]), Vector(rp[0]), t)
            tg = Vector(r0[1]).normalized().lerp(Vector(r1[1]).normalized(), t)
            rw = max(cr(rm[2], r0[2], r1[2], rp[2], t), 0.002); rh = max(cr(rm[3], r0[3], r1[3], rp[3], t), 0.002)
            out.append((c, tg, rw, rh))
    out.append(rings[-1])
    return out


def loft(rings, mat, seg=12, p=2.4, caps=(True, True), wfn=None, ref=Vector((1, 0, 0)), refine=1):
    """rings: list of (center, tangent, rw, rh). wfn(i, ring) -> {bone: weight}."""
    rings = refine_rings(rings, refine)
    verts, faces, weights = [], [], []
    for i, (c, t, rw, rh) in enumerate(rings):
        pts = ring_pts(c, t, rw, rh, seg, p, ref)
        w = wfn(i, rings[i]) if wfn else {}
        for q in pts: verts.append(Vector(q)); weights.append(w)
    for i in range(len(rings) - 1):
        for j in range(seg):
            a = i * seg + j; b = i * seg + (j + 1) % seg
            faces.append((a, b, b + seg, a + seg))
    for end, cap in ((0, caps[0]), (len(rings) - 1, caps[1])):
        if cap:
            ci = len(verts); verts.append(Vector(rings[end][0])); weights.append(weights[end * seg])
            for j in range(seg):
                a = end * seg + j; b = end * seg + (j + 1) % seg
                faces.append((ci, b, a) if end == 0 else (ci, a, b))
    PARTS.append(dict(verts=verts, faces=faces, mat=mat, weights=weights))


def _w(w, c):
    return w(c) if callable(w) else w


def ell(c, axis, rl, ra, rb, w, mat="Fur", seg=10, n=7, ref=Vector((1, 0, 0))):
    """Ellipsoid centred c, half-length rl along axis, ra lateral (ref), rb the remaining axis."""
    axis = Vector(axis).normalized(); c = Vector(c)
    rings = []
    for k in range(n + 1):
        a = math.pi * k / n; s = math.sin(a)
        rings.append((c - axis * math.cos(a) * rl, axis, max(ra * s, 0.004), max(rb * s, 0.004)))
    loft(rings, mat, seg=seg, p=2.0, caps=(False, False), wfn=lambda i, r: _w(w, r[0]), ref=ref, refine=1)


def cone(base, d, length, r0, w, seg=5, mat="Fur"):
    d = Vector(d).normalized(); base = Vector(base)
    rings = [(base, d, r0, r0), (base + d * length * 0.5, d, r0 * 0.7, r0 * 0.7), (base + d * length, d, r0 * 0.12, r0 * 0.12)]
    loft(rings, mat, seg=seg, p=2.0, caps=(False, True), wfn=lambda i, r: _w(w, r[0]))


def tuft_line(pts, d, length, r0, w, rng, jitter=0.03, per=1):
    for p in pts:
        for _ in range(per):
            j = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * jitter
            dd = Vector(d) + Vector((rng.uniform(-.25, .25), rng.uniform(-.25, .25), rng.uniform(-.1, .1)))
            cone(Vector(p) + j, dd, length * rng.uniform(0.7, 1.3), r0 * rng.uniform(0.8, 1.2), w)


def side_name(sx): return "l" if sx > 0 else "r"


# head frame (shared with the texture painter)
HS = Vector((0, -1.44, 2.57)); HN = Vector((0, -2.10, 2.15)); HD = (HN - HS).normalized(); HUP = Vector((0, HD.z, -HD.y)).normalized()
NECK_PTS = [(-0.74, 1.40, .23, .42), (-1.00, 1.60, .21, .36), (-1.28, 1.82, .19, .30), (-1.38, 2.04, .165, .25), (-1.35, 2.26, .145, .21), (-1.36, 2.42, .13, .19), (-1.43, 2.54, .122, .16)]


def build_geometry():
    import random
    rng = random.Random(7)
    PARTS.clear()
    # ---- torso: deep barrel, defined brisket, tucked flanks, sloping croup
    T = [  # y, top z, bottom z, half-width
        (1.34, 1.66, 1.36, .12), (1.18, 1.74, 1.22, .22), (0.92, 1.80, 1.20, .27), (0.55, 1.77, 1.10, .275), (0.15, 1.77, 0.97, .30),
        (-0.25, 1.79, 0.92, .32), (-0.60, 1.80, 0.89, .335), (-0.92, 1.78, 0.93, .32), (-1.10, 1.72, 1.04, .27), (-1.24, 1.64, 1.22, .20), (-1.32, 1.58, 1.38, .13)]
    rings = [(Vector((0, y, (t + b) / 2)), Vector((0, -1, 0)), wd, (t - b) / 2) for (y, t, b, wd) in T]
    loft(rings, "Fur", seg=26, p=2.3, wfn=lambda i, r: _torso_w(r[0].y), refine=3)
    # ---- hump: big, leaning back slightly, with a loose skin fold
    HU = [(-0.62, 1.80, .06), (-0.45, 1.97, .17), (-0.25, 2.17, .26), (0.0, 2.30, .31), (0.25, 2.31, .32), (0.5, 2.22, .29), (0.7, 2.06, .23), (0.86, 1.90, .14), (1.0, 1.76, .06)]
    hr = []
    for (y, top, wd) in HU:
        bot = 1.62; hr.append((Vector((0.025 * max(0, (top - 1.9)) / 0.4, y, (bot + top) / 2)), Vector((0, 1, 0)), wd, (top - bot) / 2))
    loft(hr, "Fur", seg=22, p=2.1, caps=(True, True), wfn=lambda i, r: {"spine1": 1.0}, refine=2)
    ell((0, 0.10, 1.84), (0, 1, 0), .78, .27, .10, {"spine1": 1.0})                     # saddle: blends the hump base into the back
    ell((0.17, 0.42, 2.0), (0.2, 0.3, -1), .20, .08, .10, {"spine1": 1.0})    # skin fold sagging on the right side
    ell((-0.15, 0.55, 2.08), (0.1, 0.3, -1), .13, .06, .08, {"spine1": 1.0})
    # shoulder and hip muscle masses, elbows, hook bones
    for sx in (1, -1):
        s = side_name(sx)
        ell((sx * .25, -0.78, 1.45), (0, .12, -1), .30, .10, .26, {"spine2": .5, f"FU_{s}": .5})
        ell((sx * .27, -0.66, 1.10), (0, 0, 1), .07, .06, .07, {"spine2": .4, f"FU_{s}": .6})                 # elbow
        ell((sx * .20, 0.86, 1.72), (0, 0, 1), .05, .06, .06, {"pelvis": 1.0})                                  # hook bone
        ell((sx * .25, 0.82, 1.34), (0, .25, -1), .30, .125, .15, {"pelvis": .5, f"HU_{s}": .5})                # thigh mass
        ell((sx * .22, 0.60, 1.16), (0, 0, 1), .08, .05, .06, {"pelvis": .4, f"HU_{s}": .6})                    # stifle
        ell((sx * .23, 1.10, 1.50), (0, .2, -1), .14, .08, .10, {"pelvis": 1.0})                                # buttock
    ell((0, -0.80, 0.96), (0, 1, 0), .26, .13, .06, {"spine2": 1.0})                                            # brisket / sternal callosity
    # ---- neck: thick at the base, S-curve, throat
    nr = []
    for i, (y, z, rw, rh) in enumerate(NECK_PTS):
        a = Vector(NECK_PTS[max(i - 1, 0)][:2]); b = Vector(NECK_PTS[min(i + 1, len(NECK_PTS) - 1)][:2])
        tan = Vector((0, b.x - a.x, b.y - a.y)); nr.append((Vector((0, y, z)), tan, rw, rh))
    ell((0, -1.50, 2.02), (0, .12, 1), .46, .075, .065, lambda c: _neck_w(c.z))   # throat mane mass
    loft(nr, "Fur", seg=20, p=2.1, caps=(False, True), wfn=lambda i, r: _neck_w(r[0].z), refine=3)
    ell((0, -1.50, 2.36), (0, .2, 1), .20, .06, .07, lambda c: _neck_w(c.z))          # throat
    ell((0, -1.02, 1.62), (0, .35, 1), .20, .13, .10, lambda c: _neck_w(c.z))          # lower neck front mass
    # ---- head
    H = [(0.0, .12, .15), (0.07, .135, .175), (0.16, .125, .17), (0.28, .10, .142), (0.40, .09, .125), (0.50, .097, .122), (0.60, .108, .122), (0.68, .104, .112), (0.74, .08, .085)]
    loft([(HS + HD * d, HD, rw, rh) for (d, rw, rh) in H], "Fur", seg=20, p=2.2, caps=(True, True), wfn=lambda i, r: {"head": 1.0}, refine=3)
    hw = {"head": 1.0}
    ell(HS + Vector((0, .05, .0)), (0, 0, 1), .16, .10, .13, hw)          # occiput: blends the neck into the skull
    ell(HS + HD * .38 + HUP * .07, HD, .18, .045, .035, hw)             # Roman nose
    ell(HS + HD * .42 - HUP * .08, HD, .22, .078, .06, hw)              # jaw
    ell(HS + HD * .66 - HUP * .07, HD, .08, .075, .04, hw)              # lower lip
    for sx in (1, -1):
        ell(HS + HD * .69 + Vector((sx * .045, 0, 0)) - HUP * .02 + Vector((0, 0.01, -0.025)), HD, .085, .05, .058, hw)   # pendulous split upper lip
        ell(HS + HD * .10 - HUP * .045 + Vector((sx * .10, 0, 0)), (0, 0.2, -1), .09, .05, .07, hw)                         # cheek
        ec = HS + HD * .20 + Vector((sx * .112, 0, 0)) + HUP * .045
        ell(ec + HUP * .028 + Vector((sx * .004, 0, 0)), HD, .05, .04, .028, hw)                                              # heavy upper lid
        ell(ec - HUP * .03, HD, .035, .035, .016, hw)                                                                         # lower lid
        ell(ec + HUP * .06 + HD * .02, HD, .06, .05, .018, hw)                                                                 # brow
        blob_eye(ec, sx)
    # ears: small, rounded, thick enough to survive remeshing
    for sx, nm in ((1, "ear_l"), (-1, "ear_r")):
        b = Vector((sx * .09, -1.50, 2.67)); t = Vector((sx * .14, -1.48, 2.78)); d = (t - b).normalized()
        loft([(b, d, .034, .022), (b + d * .04, d, .040, .024), (b + d * .08, d, .034, .02), (t - d * .02, d, .02, .012)], "Fur", seg=8, caps=(True, True), wfn=lambda i, r, nm=nm: {nm: 1.0})
    # ---- legs
    for sx in (1, -1):
        s = side_name(sx)
        for k, (par, hy, hz, ky, kz, fy, fz, ty, tz, front) in LEGS.items():
            x = sx * (FRONT_X if front else HIND_X)
            hip = Vector((x, hy, hz)); knee = Vector((x, ky, kz)); fet = Vector((x, fy, fz)); toe = Vector((x, ty, tz))
            bu, bl, bf = f"{k}U_{s}", f"{k}L_{s}", f"{k}F_{s}"
            if front:
                prof = [(0.0, .14, .16), (0.15, .135, .15), (0.35, .115, .13), (0.6, .09, .105), (0.85, .075, .085), (0.95, .08, .09), (1.0, .072, .078)]
            else:
                prof = [(0.0, .16, .20), (0.2, .145, .18), (0.45, .105, .14), (0.75, .075, .10), (0.92, .07, .09), (1.0, .07, .082)]
            rings = [(hip.lerp(knee, u), knee - hip, rw, rl) for (u, rw, rl) in prof]
            loft(rings, "Fur", seg=14, p=2.2, refine=3, wfn=lambda i, r, bu=bu, bl=bl, knee=knee: {bu: 1.0} if r[0].z > (knee.z + 0.07) else ({bu: 0.5, bl: 0.5} if r[0].z > knee.z - 0.001 else {bl: 1.0}))
            cprof = [(0.0, .066, .076), (0.15, .056, .068), (0.6, .05, .06), (0.9, .058, .066), (1.0, .062, .068)]
            rings = [(knee.lerp(fet, u), fet - knee, rw, rl) for (u, rw, rl) in cprof]
            loft(rings, "Fur", seg=12, p=2.2, refine=3, wfn=lambda i, r, bl=bl, bf=bf, fet=fet: {bl: 1.0} if r[0].z > fet.z + 0.04 else {bl: 0.5, bf: 0.5})
            ell(knee.lerp(fet, .5) + Vector((0, .045, 0)), (0, 0, -1), .16, .02, .022, {bl: 1.0})               # flexor tendon ridge
            fd = (toe - fet)
            pas = [(fet, fd, .058, .064), (fet.lerp(toe, .5) + Vector((0, 0, .01)), fd, .062, .07), (Vector((toe.x, toe.y - .01, .075)), fd, .075, .075)]
            loft(pas, 'Fur', seg=12, p=2.2, refine=2, wfn=lambda i, r, bf=bf: {bf: 1.0})
            # broad padded two-toed foot
            for sdx in (1, -1):
                ell(Vector((x + sdx * .047, toe.y - .035 + (0.0 if front else 0.01), .052)), (0, 1, 0), .125, .052, .05, {bf: 1.0}, seg=10)
            ell(fet + Vector((0, -.01, .02)), fd, .06, .062, .075, {bf: 1.0})
            if front:
                ell(knee + Vector((0, -.05, 0)), (0, 0, 1), .06, .055, .045, {bu: .5, bl: .5})                   # knee callus
            else:
                ell(knee + Vector((0, .065, .03)), (0, 0, 1), .075, .045, .05, {bu: .5, bl: .5})                 # hock point (calcaneus)
                ell(knee + Vector((0, -.05, .05)), (0, 0, 1), .07, .05, .05, {bu: .5, bl: .5})
                st = Vector((x * 1.1, .58, 1.12)); ho = Vector((x, knee.y + .02, knee.z + .05))
                loft([(st, ho - st, .09, .10), (st.lerp(ho, .35), ho - st, .085, .10), (st.lerp(ho, .7), ho - st, .07, .085), (ho, ho - st, .062, .068)], 'Fur', seg=12, p=2.2, refine=3, wfn=lambda i, r, bu=bu, bl=bl, knee=knee: {bu: 1.0} if r[0].z > knee.z + .12 else {bu: .5, bl: .5})
    # ---- tail: thin cord with a tuft
    tp = [((0, 1.20, 1.52), .05), ((0, 1.38, 1.28), .036), ((0, 1.46, 0.98), .028), ((0, 1.48, 0.66), .026)]
    rings = []
    for i, (c, r) in enumerate(tp):
        a = Vector(tp[max(i - 1, 0)][0]); b = Vector(tp[min(i + 1, len(tp) - 1)][0]); rings.append((Vector(c), b - a, r, r))
    loft(rings, "Fur", seg=8, wfn=lambda i, r: {"tail1": 1.0} if r[0].z > 1.2 else ({"tail2": 1.0} if r[0].z > 0.75 else {"tail3": 1.0}))
    # ---- hair: mane on the throat and neck, hump ridge, chin beard, crown, tail brush, leg tufts
    throat = []
    for z in [1.55 + 0.07 * i for i in range(14)]:
        # front surface of the neck at height z (interpolated from NECK_PTS)
        for i in range(len(NECK_PTS) - 1):
            if NECK_PTS[i][1] <= z <= NECK_PTS[i + 1][1]:
                u = (z - NECK_PTS[i][1]) / (NECK_PTS[i + 1][1] - NECK_PTS[i][1]); y = NECK_PTS[i][0] + u * (NECK_PTS[i + 1][0] - NECK_PTS[i][0]); rh = NECK_PTS[i][3] + u * (NECK_PTS[i + 1][3] - NECK_PTS[i][3])
                throat.append((0, y - rh * 0.8, z)); break
    tuft_line(throat, (0, .15, -1), .20, .022, lambda c: _neck_w(c.z), rng, .02, per=3)
    crest = [(0, y, z) for (y, z, rw, rh) in NECK_PTS[1:6] for y, z in [(y + rh * 0.85, z)]]
    tuft_line(crest, (0, .9, .5), .07, .022, lambda c: _neck_w(c.z), rng, .015, per=2)
    tuft_line([(0, -.1 + .12 * i, 2.30 - .025 * i) for i in range(6)], (0, .5, 1), .06, .022, {"spine1": 1.0}, rng, .05, per=3)
    tuft_line([tuple(HS + HD * (.60 + .03 * i) - HUP * .1) for i in range(4)], (0, -.2, -1), .09, .014, hw, rng, .01, per=2)
    tuft_line([tuple(HS + HUP * .15 + HD * -.03 + Vector((rng.uniform(-.05, .05), 0, 0))) for _ in range(6)], (0, .2, 1), .07, .014, hw, rng, .01)
    tuft_line([(0, 1.49, 0.62 - .05 * i) for i in range(6)], (0, .1, -1), .24, .016, {"tail3": 1.0}, rng, .03, per=3)
    for sx in (1, -1):
        s = side_name(sx)
        tuft_line([(sx * .30, -0.70, 1.0 + .02 * i) for i in range(4)], (0, .5, -.6), .08, .014, {"spine2": .4, f"FU_{s}": .6}, rng, .02, per=2)    # elbow hair
        tuft_line([(sx * .24, 1.34, 1.10 + .05 * i) for i in range(4)], (0, .8, -.4), .09, .015, {"pelvis": .5, f"HU_{s}": .5}, rng, .02)
        tuft_line([(sx * .19, 1.06, .72 - .0 * i) for i in range(2)], (0, 1, -.1), .05, .012, {f"HU_{s}": .5, f"HL_{s}": .5}, rng, .02)


def blob_eye(ec, sx):
    # sphere (eye material, outside the remesh) + long lashes
    rings = []
    for k in range(7):
        a = math.pi * k / 6; s = math.sin(a)
        rings.append((Vector(ec) - HD * math.cos(a) * .034, HD, max(.032 * s, .002), max(.032 * s, .002)))
    loft(rings, "Eye", seg=10, p=2.0, caps=(False, False), wfn=lambda i, r: {"head": 1.0})
    for k in range(6):
        ang = R(-55 + k * 22)
        b0 = Vector(ec) + HUP * .03 + Vector((sx * .005, 0, 0)) + HD * .004
        d = (HUP * math.cos(ang) + Vector((sx * math.sin(ang), 0, 0)) * .9 + HD * .35).normalized()
        loft([(b0, d, .004, .0025), (b0 + d * .025, d, .003, .002), (b0 + d * .05, d, .0012, .001)], "Eye", seg=4, caps=(False, True), wfn=lambda i, r: {"head": 1.0})


def _torso_w(y):
    return wblend(-y, [-0.45, 0.30], ["pelvis", "spine1", "spine2"], 0.28)


def _neck_w(z):
    return wblend(z, [1.62, 1.90, 2.17, 2.43], ["spine2", "neck1", "neck2", "neck3", "head"], 0.22)


# ------------------------------------------------------------------ sculpt, bake, assemble
TEX_DIR = None
TEX_RES = 2048
TARGET_TRIS, LOD1_TRIS = 16000, 3000
VARIANTS = {"Sand": (0.50, 0.36, 0.22), "Tan": (0.38, 0.26, 0.16), "Pale": (0.58, 0.46, 0.31)}


def mesh_from_parts(parts, name):
    verts, faces, vw = [], [], []
    for p in parts:
        base = len(verts); verts += [tuple(v) for v in p["verts"]]
        faces += [tuple(base + i for i in f) for f in p["faces"]]; vw += p["weights"]
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    return ob, vw


def set_active(ob):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob


def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def decimate_to(ob, tris):
    set_active(ob)
    m = ob.modifiers.new("dec", 'DECIMATE'); m.decimate_type = 'COLLAPSE'; m.ratio = min(1.0, tris / max(tri_count(ob), 1)); m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=m.name)


def new_noise(name, scale, depth=2):
    t = bpy.data.textures.new(name, 'CLOUDS'); t.noise_scale = scale; t.noise_depth = depth; return t


def displace(ob, tex, strength, mid=0.5):
    set_active(ob)
    m = ob.modifiers.new("disp", 'DISPLACE'); m.texture = tex; m.strength = strength; m.mid_level = mid; m.texture_coords = 'GLOBAL'
    bpy.ops.object.modifier_apply(modifier=m.name)


def bake_setup_material(ob, matname):
    m = bpy.data.materials.new(matname); m.use_nodes = True
    ob.data.materials.clear(); ob.data.materials.append(m)
    return m


def bake_image(ob, mat, kind, img, **kw):
    """Bake into img on ob (active). kind: EMIT(position/normal via nodes), NORMAL, AO."""
    nt = mat.node_tree
    node = nt.nodes.new('ShaderNodeTexImage'); node.image = img; nt.nodes.active = node
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = kw.pop("samples", 8)
    bpy.ops.object.bake(type=kind, margin=kw.pop("margin", 8), margin_type='EXTEND', **kw)
    nt.nodes.remove(node)


def emit_nodes(mat, mode):
    nt = mat.node_tree; nt.nodes.clear()
    g = nt.nodes.new('ShaderNodeNewGeometry'); out = nt.nodes.new('ShaderNodeOutputMaterial'); em = nt.nodes.new('ShaderNodeEmission')
    v = nt.nodes.new('ShaderNodeVectorMath')
    if mode == "pos":
        v.operation = 'MULTIPLY_ADD'; v.inputs[1].default_value = (1 / 6, 1 / 6, 1 / 6); v.inputs[2].default_value = (0.4, 0.55, 0.12)
        nt.links.new(g.outputs["Position"], v.inputs[0])
    else:
        v.operation = 'MULTIPLY_ADD'; v.inputs[1].default_value = (.5, .5, .5); v.inputs[2].default_value = (.5, .5, .5)
        nt.links.new(g.outputs["Normal"], v.inputs[0])
    nt.links.new(v.outputs[0], em.inputs["Color"]); nt.links.new(em.outputs[0], out.inputs["Surface"])


def decode_pos(a): return (a - np.array([0.4, 0.55, 0.12])) * 6.0


def read_img(img):
    n = img.size[0] * img.size[1] * 4; buf = np.empty(n, np.float32); img.pixels.foreach_get(buf)
    return buf.reshape(img.size[1], img.size[0], 4)


def write_png(arr, path, srgb=True):
    h, w = arr.shape[:2]
    im = bpy.data.images.new("out_" + os.path.basename(path), w, h, alpha=True, float_buffer=False)
    im.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
    im.pixels.foreach_set(np.clip(arr, 0, 1).astype(np.float32).ravel())
    im.filepath_raw = path; im.file_format = 'PNG'; im.save()
    return im


_LAT = None
def vnoise(P, f, seed=0):
    global _LAT
    if _LAT is None: _LAT = np.random.RandomState(5).rand(64, 64, 64).astype(np.float32)
    Q = P * f + seed * 13.7; i = np.floor(Q).astype(np.int32); t = Q - i; t = t * t * (3 - 2 * t); i = i % 64; j = (i + 1) % 64
    def at(a, b, c): return _LAT[a[..., 0] if False else a, b, c]
    x0, y0, z0 = i[..., 0], i[..., 1], i[..., 2]; x1, y1, z1 = j[..., 0], j[..., 1], j[..., 2]
    tx, ty, tz = t[..., 0], t[..., 1], t[..., 2]
    c00 = _LAT[x0, y0, z0] * (1 - tx) + _LAT[x1, y0, z0] * tx; c10 = _LAT[x0, y1, z0] * (1 - tx) + _LAT[x1, y1, z0] * tx
    c01 = _LAT[x0, y0, z1] * (1 - tx) + _LAT[x1, y0, z1] * tx; c11 = _LAT[x0, y1, z1] * (1 - tx) + _LAT[x1, y1, z1] * tx
    return (c00 * (1 - ty) + c10 * ty) * (1 - tz) + (c01 * (1 - ty) + c11 * ty) * tz


def fbm(P, f, oct=4, seed=0, stretch=(1, 1, 1)):
    s = np.array(stretch, np.float32); a = 0.5; tot = 0; n = 0
    for o in range(oct):
        tot = tot + a * vnoise(P * s, f, seed + o); n += a; a *= 0.5; f *= 2.1
    return tot / n


def sstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def bmask(P, c, r):
    d = (P - np.array(c, np.float32)) / np.array(r, np.float32); return np.exp(-np.sum(d * d, axis=-1) * 1.6)


def paint(P, N, ao, base):
    """Albedo + smoothness from object-space position/normal: dark topline, pale belly and inner legs, dark mane/hump/chin, calluses, fur streaks."""
    x, y, z = P[..., 0], P[..., 1], P[..., 2]; nx, ny, nz = N[..., 0], N[..., 1], N[..., 2]
    base = np.array(base, np.float32); col = np.ones(P.shape[:2] + (3,), np.float32) * base
    # large-scale tone variation, fur streaks hanging down (stretched in z) and fine grain
    patch = fbm(P, 2.2, 3, 1); streak = fbm(P, 38.0, 3, 4, stretch=(1, 1, 0.16)); grain = fbm(P, 140.0, 2, 8)
    tone = 0.88 + 0.34 * patch + 0.09 * (streak - 0.5) + 0.07 * (grain - 0.5)
    col *= tone[..., None]
    torso = sstep(0.82, 1.1, z) * (1 - sstep(1.82, 2.0, z)) * (np.abs(y + 0.2) < 1.5)
    top = sstep(0.0, 0.8, nz) * sstep(1.45, 1.8, z)
    col *= (1 - 0.36 * top)[..., None]                                   # dark topline
    under = sstep(0.2, -0.6, nz) * sstep(0.7, 1.25, z) * (1 - sstep(1.45, 1.9, z))
    pale = np.clip(under + 0.9 * sstep(0.1, -0.6, nx * np.sign(x + 1e-6)) * (1 - sstep(1.0, 1.35, z)), 0, 1)   # belly + inner legs
    col = col * (1 - pale[..., None] * 0.55) + (np.array([.80, .74, .62], np.float32) * tone[..., None]) * (pale[..., None] * 0.55)
    # mane: throat, neck crest, hump ridge, chin, crown, tail brush, elbows: darker, shaggier
    mane = np.zeros_like(x)
    for c, r in (((0, -1.40, 2.0), (.18, .22, .62)), ((0, -1.15, 1.75), (.2, .3, .4)), ((0, 0.12, 2.3), (.2, .55, .12)), ((0, -1.1, 2.35), (.15, .2, .45)),
                 ((HS + HD * .6 - HUP * .1)[:], (.1, .12, .12)), ((0, 1.49, 0.55), (.1, .1, .28)), ((.3, -.68, 1.0), (.1, .1, .12)), ((-.3, -.68, 1.0), (.1, .1, .12))):
        mane = np.maximum(mane, bmask(P, tuple(c), r))
    col = col * (1 - mane[..., None] * 0.45) + mane[..., None] * 0.0
    dark = np.zeros_like(x)
    for c, r in (((.19, -.80, .02), (.16, .20, .12)), ((-.19, -.80, .02), (.16, .20, .12)), ((.20, .85, .02), (.16, .2, .12)), ((-.20, .85, .02), (.16, .2, .12)),
                 ((0, -0.80, 0.96), (.15, .25, .09)), ((.19, -.80, .66), (.07, .10, .08)), ((-.19, -.80, .66), (.07, .10, .08)), ((.20, .98, .70), (.07, .1, .09)), ((-.20, .98, .70), (.07, .1, .09))):
        dark = np.maximum(dark, bmask(P, c, r))
    # head: dark muzzle, lips, nostrils, eyelid line
    for sx in (1, -1):
        dark = np.maximum(dark, 0.9 * bmask(P, tuple(HS + HD * .72 + HUP * .015 + Vector((sx * .032, 0, 0))), (.016, .035, .035)))       # nostril
        dark = np.maximum(dark, 0.5 * bmask(P, tuple(HS + HD * .66 - HUP * .03 + Vector((sx * .04, 0, 0))), (.05, .08, .06)))             # lip
        dark = np.maximum(dark, 0.7 * bmask(P, tuple(HS + HD * .20 + HUP * .05 + Vector((sx * .115, 0, 0))), (.03, .05, .04)))           # eye surround
    dark = np.maximum(dark, 0.55 * bmask(P, tuple(HS + HD * .72 - HUP * .02), (.06, .06, .06)))
    foot = sstep(0.12, 0.03, z); dark = np.maximum(dark, foot)
    col = col * (1 - dark[..., None] * 0.62) + dark[..., None] * np.array([.10, .075, .06], np.float32) * 0.62
    col *= (0.55 + 0.45 * np.clip(ao, 0, 1))[..., None]
    rough = 0.06 + 0.10 * pale + 0.18 * dark + 0.05 * (grain - .5)
    return np.clip(col, 0, 1), np.clip(rough, 0.02, 0.5), (streak - 0.5) * 0.7 + (grain - 0.5) * 0.3


def sculpt_and_bake(arm):
    proxy, vw = mesh_from_parts([p for p in PARTS if p["mat"] != "Eye"], "Proxy")
    eyeparts = [p for p in PARTS if p["mat"] == "Eye"]
    # proxy sample points (vertices + face centres) with weights for the weight transfer
    pts, wts = [], []
    for v, w in zip(proxy.data.vertices, vw): pts.append(tuple(v.co)); wts.append(w)
    for f in proxy.data.polygons:
        ws = {}
        for vi in f.vertices:
            for b, x in vw[vi].items(): ws[b] = ws.get(b, 0) + x / len(f.vertices)
        pts.append(tuple(f.center)); wts.append(ws)
    from mathutils.kdtree import KDTree
    kd = KDTree(len(pts)); [kd.insert(p, i) for i, p in enumerate(pts)]; kd.balance()
    # voxel remesh -> one organic skin
    set_active(proxy)
    proxy.data.remesh_voxel_size = 0.0125; proxy.data.remesh_voxel_adaptivity = 0.0
    bpy.ops.object.voxel_remesh()
    m = proxy.modifiers.new("s", 'SMOOTH'); m.factor = 0.6; m.iterations = 14; bpy.ops.object.modifier_apply(modifier=m.name)
    print("INSPECT remesh tris", tri_count(proxy))
    low = proxy.copy(); low.data = proxy.data.copy(); low.name = "LowBody"; bpy.context.collection.objects.link(low)
    high = proxy; high.name = "High"
    displace(high, new_noise("wr", 0.16, 3), 0.010); displace(high, new_noise("fur", 0.035, 2), 0.0045)
    decimate_to(low, TARGET_TRIS)
    set_active(low); bpy.ops.object.shade_smooth()
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(70), island_margin=0.006); bpy.ops.object.mode_set(mode='OBJECT')
    print("INSPECT low tris", tri_count(low), "high tris", tri_count(high))
    # ---- bakes
    res = TEX_RES
    mat = bake_setup_material(low, "BakeMat")
    img_pos = bpy.data.images.new("pos", res, res, float_buffer=True, alpha=False); img_pos.colorspace_settings.name = 'Non-Color'
    emit_nodes(mat, "pos"); set_active(low); bake_image(low, mat, 'EMIT', img_pos)
    img_n = bpy.data.images.new("nrm", res, res, float_buffer=True, alpha=False); img_n.colorspace_settings.name = 'Non-Color'
    emit_nodes(mat, "nrm"); bake_image(low, mat, 'EMIT', img_n)
    img_tn = bpy.data.images.new("tnrm", res, res, float_buffer=True, alpha=False); img_tn.colorspace_settings.name = 'Non-Color'
    mat.node_tree.nodes.clear(); out = mat.node_tree.nodes.new('ShaderNodeOutputMaterial'); bs = mat.node_tree.nodes.new('ShaderNodeBsdfDiffuse'); mat.node_tree.links.new(bs.outputs[0], out.inputs[0])
    bpy.ops.object.select_all(action='DESELECT'); high.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
    bake_image(low, mat, 'NORMAL', img_tn, use_selected_to_active=True, cage_extrusion=0.03, max_ray_distance=0.06, normal_space='TANGENT', samples=4)
    img_ao = bpy.data.images.new("ao", res, res, float_buffer=True, alpha=False); img_ao.colorspace_settings.name = 'Non-Color'
    bpy.ops.object.select_all(action='DESELECT'); high.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
    bake_image(low, mat, 'AO', img_ao, use_selected_to_active=True, cage_extrusion=0.03, max_ray_distance=0.5, samples=24)
    P = decode_pos(read_img(img_pos)[..., :3]); N = read_img(img_n)[..., :3] * 2 - 1; ao = read_img(img_ao)[..., 0]
    tn = read_img(img_tn)[..., :3]
    out_dir = TEX_DIR
    os.makedirs(out_dir, exist_ok=True)
    first = None
    for nm, base in VARIANTS.items():
        col, rough, h = paint(P, N, ao, base)
        rgba = np.concatenate([col, rough[..., None]], axis=-1)
        write_png(rgba, os.path.join(out_dir, f"CamelBody_{nm}.png"))
        if first is None: first, hh = rgba, h
    # normal map = baked sculpt normal + fur-strand perturbation (gradient of the strand height field in UV space)
    gy, gx = np.gradient(hh * 1.0)
    nrm = tn * 2 - 1; nrm[..., 0] -= gx * 14.0; nrm[..., 1] -= gy * 14.0
    nrm /= np.maximum(np.linalg.norm(nrm, axis=-1, keepdims=True), 1e-4)
    write_png(np.concatenate([nrm * 0.5 + 0.5, np.ones_like(nrm[..., :1])], axis=-1), os.path.join(out_dir, "CamelNormal.png"), srgb=False)
    albedo = bpy.data.images.load(os.path.join(out_dir, "CamelBody_Sand.png")); normal = bpy.data.images.load(os.path.join(out_dir, "CamelNormal.png"))
    normal.colorspace_settings.name = 'Non-Color'
    albedo.alpha_mode = 'NONE'   # alpha channel carries smoothness for Unity; never treat it as opacity
    # ---- weights from the proxy (kd-tree, inverse distance, top 4, normalised)
    for ob in (low,):
        for vg in list(ob.vertex_groups): ob.vertex_groups.remove(vg)
    names = list(BONES.keys()); groups = {n: low.vertex_groups.new(name=n) for n in names}
    for v in low.data.vertices:
        near = kd.find_n(tuple(v.co), 10); acc = {}
        for (p, i, d) in near:
            wgt = 1.0 / (d * d + 1e-4)
            for b, x in wts[i].items(): acc[b] = acc.get(b, 0) + x * wgt
        top = sorted(acc.items(), key=lambda kv: -kv[1])[:4]; s = sum(x for _, x in top) or 1
        for b, x in top: groups[b].add([v.index], x / s, 'REPLACE')
    bpy.data.objects.remove(high, do_unlink=True)
    # ---- final material and LOD1
    fm = bpy.data.materials.new("Fur"); fm.use_nodes = True; nt = fm.node_tree; bs = nt.nodes["Principled BSDF"]
    ti = nt.nodes.new('ShaderNodeTexImage'); ti.image = albedo; nt.links.new(ti.outputs["Color"], bs.inputs["Base Color"])
    nm = nt.nodes.new('ShaderNodeNormalMap'); tn_ = nt.nodes.new('ShaderNodeTexImage'); tn_.image = normal; nt.links.new(tn_.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], bs.inputs["Normal"])
    bs.inputs["Roughness"].default_value = 0.9
    low.data.materials.clear(); low.data.materials.append(fm)
    lod1 = low.copy(); lod1.data = low.data.copy(); bpy.context.collection.objects.link(lod1)
    decimate_to(lod1, LOD1_TRIS)
    out = []
    for ob, nm_ in ((low, "Camel_LOD0"), (lod1, "Camel_LOD1")):
        eo, evw = mesh_from_parts(eyeparts, "eyes")
        for i, w in enumerate(evw):
            for b, x in w.items():
                g = eo.vertex_groups.get(b) or eo.vertex_groups.new(name=b); g.add([i], x, 'REPLACE')
        em = bpy.data.materials.get("Eye") or role_mat("Eye"); eo.data.materials.append(em)
        for p in eo.data.polygons: p.use_smooth = True
        bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); eo.select_set(True); bpy.context.view_layer.objects.active = ob
        bpy.ops.object.join(); ob.name = nm_; ob.data.name = nm_
        out.append(ob)
    return out


COLORS = dict(Fur=(0.55, 0.40, 0.24), Eye=(0.02, 0.015, 0.012))


def role_mat(role):
    m = bpy.data.materials.new(role); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*COLORS[role], 1); b.inputs["Roughness"].default_value = 0.25
    m.diffuse_color = (*COLORS[role], 1)
    return m


def build_rig():
    arm_d = bpy.data.armatures.new("CamelArmature"); arm = bpy.data.objects.new("Armature", arm_d); bpy.context.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm; arm.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    eb = {}
    for name, (par, head, tail, conn) in BONES.items():
        b = arm_d.edit_bones.new(name)
        b.head = Vector(head) if head else eb[par].tail.copy()
        b.tail = Vector(tail)
        eb[name] = b
        if par: b.parent = eb[par]
        # roll: bones are authored about +X so pose rotations about the armature X axis are local X rotations
        b.use_connect = conn and (par is not None)
    # head bones that must not be connected
    bpy.ops.object.mode_set(mode='OBJECT')
    return arm


# ------------------------------------------------------------------ posing
ARM = None
REST = {}   # name -> 3x3 rest orientation (armature space)
REST_DIR = {}
D = {}      # name -> armature-space delta rotation (Matrix 3x3) of the current pose


def init_rest():
    for pb in ARM.pose.bones:
        REST[pb.name] = pb.bone.matrix_local.to_3x3()
        REST_DIR[pb.name] = (pb.bone.tail_local - pb.bone.head_local).normalized()
        pb.rotation_mode = 'QUATERNION'


def rx(deg): return Matrix.Rotation(R(deg), 3, 'X')
def rz(deg): return Matrix.Rotation(R(deg), 3, 'Z')
def ry(deg): return Matrix.Rotation(R(deg), 3, 'Y')


def clear_pose():
    D.clear()
    for pb in ARM.pose.bones:
        pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0)


def set_delta(name, d):
    """Absolute armature-space delta rotation d for bone `name` (parent deltas are undone so d is NOT cumulative)."""
    D[name] = d


def apply_pose():
    for pb in ARM.pose.bones:
        d = D.get(pb.name, Matrix.Identity(3))
        par = pb.parent
        dp = D.get(par.name, Matrix.Identity(3)) if par else Matrix.Identity(3)
        m = REST[pb.name]
        lp = m.inverted() @ dp.inverted() @ d @ m
        pb.rotation_quaternion = lp.to_quaternion()


def angle_of(v):  # direction in the YZ plane -> signed angle about X taking -Z down
    return math.atan2(v.y, -v.z)


def dir_from_angle(a):  # angle 0 = straight down, +ve toward +Y (backwards)
    return Vector((0, math.sin(a), -math.cos(a)))


def rot_to(rest_dir, target_dir):
    return rest_dir.rotation_difference(target_dir).to_matrix()


def ik2(hip, target, l1, l2, bend):
    """Two-bone IK in the YZ plane. bend=-1: knee points toward -Y (front legs, forward knee); +1: toward +Y (hocks)."""
    v = target - hip; d = min(v.length, l1 + l2 - 1e-4); u = v.normalized()
    a = (l1 * l1 - l2 * l2 + d * d) / (2 * d); h = math.sqrt(max(l1 * l1 - a * a, 0.0))
    n = Vector((0, -u.z, u.y))   # perpendicular to u in the YZ plane (points +Y when u points down)
    if n.y * bend < 0: n = -n
    knee = hip + u * a + n * h
    return knee


LEGLEN = {}


def leg_lengths():
    for name in BONES:
        if name[0] in "FH" and name[1] in "UL" and name.endswith("_l"):
            LEGLEN[name[:2]] = (ARM.pose.bones[name].bone.length)


def leg_angles_ik(k, hip, ankle, toe_pitch):
    """Absolute YZ direction vectors for U, L, F bones of leg k ('F'/'H') reaching `ankle` (fetlock position) from `hip`."""
    l1, l2 = LEGLEN[k + "U"], LEGLEN[k + "L"]
    knee = ik2(hip, ankle, l1, l2, -1 if k == "F" else +1)
    du = (knee - hip).normalized(); dl = (ankle - knee).normalized()
    df = Vector((0, -math.sin(toe_pitch) * 0 - 0.3, -1)).normalized() if False else Vector((0, -math.cos(toe_pitch), -math.sin(toe_pitch) * 1.0)).normalized()
    return du, dl, df


def set_leg(k, side, du, dl, df, dx=0.0):
    for suffix, d in (("U", du), ("L", dl), ("F", df)):
        n = f"{k}{suffix}_{side}"
        D[n] = rot_to(REST_DIR[n], d)
        if dx: D[n] = rz(0) @ D[n]


def hip_world(k, side, extra_root=Vector((0, 0, 0))):
    pb = ARM.pose.bones[f"{k}U_{side}"]
    return Vector(pb.head)


def solve_legs(foot_targets, toe_pitch):
    """foot_targets: {(k,side): (ankle Vector world YZ, pitch)} -> sets leg deltas. Uses the evaluated pose heads for hip positions."""
    apply_pose(); bpy.context.view_layer.update()
    for (k, side), (ankle, pitch) in foot_targets.items():
        hip = Vector(ARM.pose.bones[f"{k}U_{side}"].head); hip.x = 0
        du, dl, df = leg_angles_ik(k, hip, ankle, pitch)
        set_leg(k, side, du, dl, df)
    apply_pose()


# rest stance fetlock positions (YZ) and hip rest positions
def rest_fetlock(k):
    p = LEGS[k]
    return Vector((0, p[5], p[6])), Vector((0, p[1], p[2]))


STANCE_PITCH = R(50)    # pad direction = forward/down; df = (-cos, -sin)


def body_pose(root_off=Vector((0, 0, 0)), pelvis_pitch=0.0, spine1_pitch=0.0, spine2_pitch=0.0, roll=0.0, neck=(0, 0, 0), head=0.0, neck_yaw=0.0, head_yaw=0.0, tail=(0, 0, 0), ears=(0, 0), twist=0.0):
    """Spine/neck/tail deltas (pitch in degrees about armature X, +ve = nose down). Absolute per bone (not cumulative)."""
    # cumulative inputs: each bone's absolute delta = parent delta @ own relative rotation
    d_root = Matrix.Identity(3)
    D["root"] = d_root
    ARM.pose.bones["root"].location = REST["root"].inverted() @ Vector(root_off)   # bone-local axes: the root bone points up, so local Y is armature Z
    dp = rx(pelvis_pitch) @ ry(roll)
    D["pelvis"] = dp
    # rotate about the rest-pose hinge: delta composition rule in apply_pose handles it (parents' deltas are undone), so make them cumulative here
    D["spine1"] = dp @ rx(spine1_pitch) @ rz(twist)
    D["spine2"] = D["spine1"] @ rx(spine2_pitch) @ rz(twist)
    d = D["spine2"]
    for i, nm in enumerate(("neck1", "neck2", "neck3")):
        d = d @ rx(neck[i]) @ rz(neck_yaw / 3.0)
        D[nm] = d
    D["head"] = d @ rx(head) @ rz(head_yaw)
    D["ear_l"] = D["head"] @ rx(ears[0]) @ ry(-ears[0] * 0.5); D["ear_r"] = D["head"] @ rx(ears[1]) @ ry(ears[1] * 0.5)
    t = D["pelvis"]
    for i, nm in enumerate(("tail1", "tail2", "tail3")):
        t = t @ rx(tail[0]) @ rz(tail[1] * (1 + i * 0.3)); D[nm] = t


# Walk ------------------------------------------------------------------
WALK_FRAMES = 32
STRIDE = 1.0
DUTY = 0.62
WALK_SPEED = STRIDE / (DUTY * WALK_FRAMES / FPS)
WALK_PHASE = {("H", "l"): 0.0, ("F", "l"): 0.25, ("H", "r"): 0.5, ("F", "r"): 0.75}   # lateral sequence: hind, then the front on the same side


def foot_cycle(ph, stride, lift):
    """Returns (forward offset m (+ = toward the nose), height m) for a foot at cycle phase ph in [0,1)."""
    if ph < DUTY:     # stance: foot travels backwards relative to the body at the ground speed
        s = ph / DUTY
        return stride * (0.5 - s), 0.0
    s = (ph - DUTY) / (1 - DUTY)   # swing
    e = s * s * (3 - 2 * s)
    return stride * (-0.5 + e), lift * math.sin(math.pi * s) ** 1.2


def pose_walk(t):
    clear_pose()
    bob = -0.022 * math.cos(4 * math.pi * t)
    sway = 0.012 * math.sin(2 * math.pi * t)
    roll = 1.8 * math.sin(2 * math.pi * t + 0.4)
    neck = (3.5 * math.sin(4 * math.pi * t + 0.8), 4 * math.sin(4 * math.pi * t + 1.6), 3 * math.sin(4 * math.pi * t + 2.4))
    body_pose(Vector((sway, 0, bob)), pelvis_pitch=0.8 * math.sin(4 * math.pi * t), roll=roll, spine1_pitch=0.5 * math.sin(4 * math.pi * t + 0.5), spine2_pitch=1.4 * math.sin(4 * math.pi * t + 1.3), neck=neck,
              head=-4 * math.sin(4 * math.pi * t + 2.0) + 3, tail=(5 * math.sin(2 * math.pi * t), 12 * math.sin(2 * math.pi * t + 1.0)), twist=1.2 * math.sin(2 * math.pi * t))
    targets = {}
    for (k, side), off in WALK_PHASE.items():
        ph = (t + off) % 1.0
        fwd, h = foot_cycle(ph, STRIDE, 0.17)
        rest, _ = rest_fetlock(k)
        base = Vector((0, rest.y, rest.z))
        # small swing-phase foot pitch: toe lifts at lift-off, drops before touchdown
        pitch = STANCE_PITCH + (R(-18) * math.sin(math.pi * ((ph - DUTY) / (1 - DUTY)) * 1.0) if ph >= DUTY else 0.0)
        # lateral spread unused (sagittal gait); sway comes from the root
        targets[(k, side)] = (Vector((0, rest.y - fwd, rest.z + h)), pitch)
    # feet hold the ground: targets are in world space; the root bob/sway moves the hips, so compensate for the root offset
    solve_legs({kk: (Vector((0, v[0].y, v[0].z)), v[1]) for kk, v in targets.items()}, 0)


def pose_stand(t, idle=True, breathe=1.0, extra=None):
    clear_pose()
    s = math.sin(2 * math.pi * t)
    ear = (0, 0)
    body_pose(Vector((0, 0, 0.004 * s * breathe)), spine2_pitch=0.4 * s, neck=(0.8 * math.sin(2 * math.pi * t + 1), -0.5 * s, 0.6 * math.sin(2 * math.pi * t + 2)), head=1.0 * s, tail=(0, 0), ears=ear)
    targets = {(k, side): (rest_fetlock(k)[0], STANCE_PITCH) for k in "FH" for side in "lr"}
    solve_legs(targets, 0)


def idle_pose(t):
    clear_pose()
    s = math.sin(2 * math.pi * t)
    # head turn: look left then right then centre (one cycle)
    look = math.sin(2 * math.pi * t) * 24.0 * (1.0 if 0.0 <= t <= 1.0 else 0)
    # ear flick (short burst around t=.35) and tail swish (around t=.65)
    flick = max(0.0, math.sin(math.pi * min(max((t - 0.30) / 0.12, 0.0), 1.0))) * 18
    swish = max(0.0, math.sin(math.pi * min(max((t - 0.60) / 0.25, 0.0), 1.0))) * math.sin(2 * math.pi * (t - 0.6) * 5)
    body_pose(Vector((0, 0, 0.007 * s)), spine2_pitch=0.5 * s, neck=(1.5 * s - 1, -1.0 * s, 1.0 * math.sin(2 * math.pi * t + 1)), head=2 * math.sin(2 * math.pi * t + 0.6),
              neck_yaw=look * 0.7, head_yaw=look * 0.5, tail=(2, 28 * swish), ears=(flick, flick * 0.4 if False else -flick * 0.2))
    solve_legs({(k, side): (rest_fetlock(k)[0], STANCE_PITCH) for k in "FH" for side in "lr"}, 0)


def smooth(x): x = min(max(x, 0.0), 1.0); return x * x * (3 - 2 * x)


def eat_pose(t):
    """Stand, lower the head to the ground, chew, raise (one non-looping pass)."""
    clear_pose()
    dn = smooth(t / 0.28) * (1 - smooth((t - 0.78) / 0.20))
    chew = math.sin(2 * math.pi * 6 * t) * dn * (1 if 0.35 < t < 0.75 else 0.2)
    ate = (1 - dn)
    body_pose(Vector((0, 0, 0.0)), spine2_pitch=3 * dn, neck=(98 * dn, 12 * dn, 8 * dn), head=-78 * dn + 2.5 * chew, neck_yaw=6 * dn * math.sin(2 * math.pi * t * 2),
              tail=(2, 20 * math.sin(2 * math.pi * t * 3) * dn), ears=(6 * dn * math.sin(2 * math.pi * t * 4), 0))
    targets = {}
    for k in "FH":
        for side in "lr":
            rest, _ = rest_fetlock(k)
            if k == "F": rest = rest + Vector((0, -0.05 * dn, 0))
            targets[(k, side)] = (rest, STANCE_PITCH)
    solve_legs(targets, 0)


# Kneel -----------------------------------------------------------------
# absolute leg angles (YZ, 0 = down, +ve toward +Y) for the kneeling pose
def kneel_legs(f, h):
    """f, h in 0..1: front/hind fold amount. Returns leg deltas by absolute direction angle lerp between IK stand pose and folded pose."""
    for k in "FH":
        amt = f if k == "F" else h
        for side in "lr":
            hip = Vector(ARM.pose.bones[f"{k}U_{side}"].head)
            rest, hip0 = rest_fetlock(k)
            ankle0 = rest - Vector((0, 0, 0))
            du0, dl0, df0 = leg_angles_ik(k, hip0, ankle0, STANCE_PITCH)
            if k == "F":   # forearm points forward-down to the knee on the ground, cannon folds back under the chest, pad trails
                a_u, a_l, a_f = R(-48), R(98), R(88)
            else:          # shin runs back to the hock on the ground, cannon folds forward under the belly
                a_u, a_l, a_f = R(38), R(-100), R(-95)
            def ang(v): return math.atan2(v.y, -v.z)
            for suffix, d0, ak in (("U", du0, a_u), ("L", dl0, a_l), ("F", df0, a_f)):
                a0 = ang(d0)
                # unwrap so the interpolation takes the short way
                while ak - a0 > math.pi: ak -= 2 * math.pi
                while ak - a0 < -math.pi: ak += 2 * math.pi
                a = a0 + (ak - a0) * amt
                n = f"{k}{suffix}_{side}"
                D[n] = rot_to(REST_DIR[n], dir_from_angle(a))


KNEEL_DROP = 0.80


def kneel_pose(t, mode):
    """mode 'down': 0..1 stand->kneel; 'up': reverse; 'idle': loop at the kneeling pose."""
    clear_pose()
    if mode == "up": t = 1 - t
    if mode == "idle":
        fa = ha = dn = 1.0; s = math.sin(2 * math.pi * t); look = math.sin(2 * math.pi * t) * 20
        body_pose(Vector((0, 0, -KNEEL_DROP + 0.005 * s)), pelvis_pitch=-4.0, spine2_pitch=0.4 * s, neck=(2 + s, 3, 1), head=2 + 2 * math.sin(2 * math.pi * t + 1), neck_yaw=look * 0.7, head_yaw=look * 0.4,
                  tail=(0, 14 * math.sin(2 * math.pi * 2 * t)), ears=(0, 0))
    else:
        fa = smooth(t / 0.55)            # front knees fold first
        ha = smooth((t - 0.30) / 0.55)   # then the hind end folds
        dn = fa * 0.35 + ha * 0.65
        body_pose(Vector((0, 0, -KNEEL_DROP * dn)), pelvis_pitch=-4.0 * ha + 6 * math.sin(math.pi * t) * (1 - ha), spine2_pitch=-3 * math.sin(math.pi * min(t / 0.5, 1)) * (1 - ha), neck=(-4 * fa, 2 * ha, 2 * fa), head=3 * fa,
                  tail=(0, 0), ears=(0, 0))
    # legs need hips after body pose
    apply_pose(); bpy.context.view_layer.update()
    kneel_legs(fa, ha)
    apply_pose()


CLIPS = {   # name: (frames, loop, fn(t))
    "Walk": (WALK_FRAMES, True, pose_walk),
    "Idle": (120, True, idle_pose),
    "Eat": (150, False, eat_pose),
    "KneelDown": (60, False, lambda t: kneel_pose(t, "down")),
    "KneelIdle": (90, True, lambda t: kneel_pose(t, "idle")),
    "KneelUp": (60, False, lambda t: kneel_pose(t, "up")),
}


def key_frame(f):
    for pb in ARM.pose.bones:
        pb.keyframe_insert("rotation_quaternion", frame=f)
        if pb.name == "root": pb.keyframe_insert("location", frame=f)


def build_actions():
    ARM.animation_data_create(); acts = {}
    for name, (n, loop, fn) in CLIPS.items():
        act = bpy.data.actions.new(name); ARM.animation_data.action = act
        frames = n + 1 if loop else n
        for f in range(frames):
            t = (f / n) if loop else (f / (n - 1))
            fn(t % 1.0 if loop and f == n else t) if not (loop and f == n) else fn(0.0)
            key_frame(1 + f)
        act.use_fake_user = True; acts[name] = act
    return acts


def set_action(name, acts):
    ARM.animation_data.action = acts[name]


# ------------------------------------------------------------------ scene assembly
def build_all():
    global ARM
    bpy.ops.wm.read_factory_settings(use_empty=True)
    arm = build_rig(); ARM = arm
    build_geometry()
    obs = sculpt_and_bake(arm)
    for ob in obs:
        ob.parent = arm
        mod = ob.modifiers.new("Armature", 'ARMATURE'); mod.object = arm
    init_rest(); leg_lengths()
    bpy.context.scene.render.fps = FPS
    return obs[0], arm


# ------------------------------------------------------------------ rendering
def setup_render(res):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; sc.display.shading.show_cavity = True
    sc.render.resolution_x, sc.render.resolution_y = res
    w = bpy.data.worlds.new("w"); w.color = (0.62, 0.7, 0.78); sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    # floor so stance and contacts are readable
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, -0.005)); fl = bpy.context.object
    fm = bpy.data.materials.new("floor"); fm.diffuse_color = (0.72, 0.62, 0.45, 1); fl.data.materials.append(fm)
    return cam


def aim(cam, loc, tgt, ortho=None):
    cam.location = loc; cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    if ortho: cam.data.type = 'ORTHO'; cam.data.ortho_scale = ortho
    else: cam.data.type = 'PERSP'; cam.data.lens = 45


def render_to(cam, path):
    bpy.context.scene.render.filepath = path; bpy.ops.render.render(write_still=True)


def stitch(files, out, cols):
    imgs = [bpy.data.images.load(f) for f in files]
    w, h = imgs[0].size; rows = (len(imgs) + cols - 1) // cols
    sheet = bpy.data.images.new("sheet", w * cols, h * rows)
    import numpy as np
    buf = np.zeros((h * rows, w * cols, 4), dtype=np.float32)
    for i, im in enumerate(imgs):
        a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
        r, c = divmod(i, cols); buf[(rows - 1 - r) * h:(rows - r) * h, c * w:(c + 1) * w] = a
    sheet.pixels = buf.ravel(); sheet.filepath_raw = out; sheet.file_format = 'PNG'; sheet.save()


def render_sheets(outdir, acts):
    os.makedirs(outdir, exist_ok=True)
    cam = setup_render((420, 340)); sc = bpy.context.scene
    # turntable (stand pose)
    set_action("Idle", acts); sc.frame_set(1)
    files = []
    for i in range(8):
        a = 2 * math.pi * i / 8
        aim(cam, (math.sin(a) * 7.0, -math.cos(a) * 7.0, 2.4), (0, -0.3, 1.45), ortho=None)
        cam.data.lens = 38
        p = os.path.join(outdir, f"turn_{i}.png"); render_to(cam, p); files.append(p)
    stitch(files, os.path.join(outdir, "turntable.png"), 4)
    # walk filmstrip (side view, 8 frames)
    set_action("Walk", acts); files = []
    for i in range(8):
        sc.frame_set(1 + i * 4)
        aim(cam, (8, -0.3 + 0, 1.5), (0, -0.3, 1.5), ortho=4.6)
        p = os.path.join(outdir, f"walk_{i}.png"); render_to(cam, p); files.append(p)
    stitch(files, os.path.join(outdir, "walk_filmstrip.png"), 4)
    for name, n in (("Eat", 6), ("KneelDown", 6), ("KneelIdle", 2), ("Idle", 4)):
        set_action(name, acts); files = []; fr = CLIPS[name][0]
        for i in range(n):
            sc.frame_set(1 + int(i * (fr - 1) / max(n - 1, 1)) if name not in ("Idle", "KneelIdle") else 1 + int(i * fr / n))
            aim(cam, (8, 0.2, 1.4), (0, 0.2, 1.4), ortho=5.2)
            p = os.path.join(outdir, f"{name}_{i}.png"); render_to(cam, p); files.append(p)
        stitch(files, os.path.join(outdir, f"{name}_strip.png"), 3)
    # front 3/4 beauty shot
    set_action("Idle", acts); sc.frame_set(1)
    aim(cam, (-4.2, -4.6, 2.6), (0, -0.6, 1.6)); sc.render.resolution_x, sc.render.resolution_y = 900, 700
    render_to(cam, os.path.join(outdir, "beauty.png"))


def stats(ob):
    dg = bpy.context.evaluated_depsgraph_get(); e = ob.evaluated_get(dg); me = e.to_mesh()
    tris = sum(len(p.vertices) - 2 for p in me.polygons); e.to_mesh_clear(); return tris


def export(outpath, acts):
    os.makedirs(os.path.dirname(outpath), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in bpy.data.objects:
        if o.type in ('MESH', 'ARMATURE') and (o.name.startswith("Camel") or o.name == "Armature"): o.select_set(True)
    sc = bpy.context.scene; sc.frame_start = 1; sc.frame_end = 151
    bpy.context.view_layer.objects.active = ARM
    bpy.ops.export_scene.fbx(filepath=outpath, use_selection=True, object_types={'ARMATURE', 'MESH'}, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, add_leaf_bones=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='OFF', use_mesh_modifiers=False)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if '--tex' in argv: TEX_DIR = argv[argv.index('--tex') + 1]
    else: TEX_DIR = os.path.join(HERE, '..', '..', 'Logs', 'camel_tex')
    ob, arm = build_all()
    acts = build_actions()
    print("INSPECT tris", stats(ob), "walk_speed", round(WALK_SPEED, 3), "legs", {k: round(v, 3) for k, v in LEGLEN.items()})
    if "--sheet" in argv: render_sheets(argv[argv.index("--sheet") + 1], acts)
    if "--export" in argv:
        out = argv[argv.index("--export") + 1]
        export(out, acts)
        json.dump(dict(walk_speed=WALK_SPEED, walk_frames=WALK_FRAMES, fps=FPS, clips={k: dict(frames=v[0], loop=v[1]) for k, v in CLIPS.items()}), open(os.path.join(os.path.dirname(out), "camel_manifest.json"), "w"), indent=1)
    print("INSPECT done")
