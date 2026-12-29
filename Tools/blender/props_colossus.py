"""COLOSSUS: the Sunken City set piece, a weathered seated pharaoh carved from sandstone (replaces the box-primitive statue of props_desert_ext.py).
Method = ROCKREAL / RUINKIT: every part is ONE swept, normal-displaced continuous surface (rounded-rect sections along a Catmull-Rom path), broad swell + sedimentary ledges + pits +
meandering cracks as real displacement, features (eyes, brow, nose, mouth, collar, lappet stripes, beard braids) as gaussian carving, damage (broken nose, snapped arm and the fallen
forearm, chipped shoulder, jagged back slab, broken beard) as jagged ends / bites. Colour only as part boundaries and straight cuts. World-scale UVs.
Pieces (all share ONE origin = bbox centre of the body in xy, lowest body point at z = 0, so placing them with the same transform assembles the statue; Blender -Y front, faces +Z in Unity):
  Own_Desert_Colossus_01.fbx       body: throne, back slab, torso, arms (one snapped, forearm + hand fallen in front), legs, hands on knees with fingers   (~28k tris at DENS=2; LOD1-3 by lod_chain.py)
  Own_Desert_Colossus_Head_01.fbx  head: face, folded nemes, lappets, beard                                                                                  (~17k tris)
  Own_Desert_Colossus_Sand_01.fbx  sand drift banked against the throne, edges tuck under GROUND (the terrain) so it needs no blending                          (~2k tris)
Material slots (same order as the old statue): Strata, Sandstone, Dark (Dark unused: no black holes); sand = DuneRock.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_colossus.py   -> Assets/_Project/Art/Own/Desert/*.fbx, manifest_colossus.json, shots/COLOSSUS/*.png"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, noise as mn
import ruinkit as K          # sweep / normals / jag / finish / ledge helpers (also registers the Sandstone palette)
import rockreal as R

C.PALETTE.update(DuneRock=(0.80, 0.62, 0.44))
GROUND = 3.0               # model z of the surrounding terrain (placement sinks the model by this much)
SEAT = 7.0                 # throne seat top
THIGH_Z, THIGH_B = 8.7, 1.9
ORIGIN_Y = -1.0


# ------------------------------------------------------------------ helpers
def cr(p0, p1, p2, p3, t):
    return 0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t)


def path_from(keys, step=0.4):
    """keys = [(x, y, z, a, b, r)] -> dense [(Vector, a, b, r)] along a Catmull-Rom curve, rings ~step m apart (sizes interpolated linearly)."""
    P = [Vector(k[:3]) for k in keys]; S = [k[3:] for k in keys]; out = []
    for i in range(len(P) - 1):
        p0 = P[max(i - 1, 0)]; p1 = P[i]; p2 = P[i + 1]; p3 = P[min(i + 2, len(P) - 1)]
        m = max(1, int((p2 - p1).length / step + 0.5))
        for j in range(m):
            t = j / m; s = [S[i][q] + (S[i + 1][q] - S[i][q]) * t for q in range(3)]
            out.append((cr(p0, p1, p2, p3, t), s[0], s[1], s[2]))
    out.append((P[-1], *S[-1]))
    return out


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


def G2(d, w):
    return math.exp(-(d / w) ** 2)


def carve(bm, seed, amp=1.0, swell=0.32, layer=1.9, ledge=0.15, pit=0.10, crack=0.30, cfreq=0.16, grit=0.025, fs=1.0, extra=None):
    """Displace every vertex along its smooth normal. Colossal-scale frequencies (swell ~ 9 m, strata 1.9 m, pits ~ 1.8 m, cracks = zero set of a 6 m noise)."""
    rnd = random.Random(seed); off = Vector((rnd.uniform(0, 90), rnd.uniform(0, 90), rnd.uniform(0, 90)))
    K.normals(bm)
    for v in bm.verts:
        p = v.co; n = v.normal
        d = swell * mn.fractal(p * 0.11 * fs + off, 1.0, 2.0, 3)
        t = p.z / layer + 0.6 * mn.noise(Vector((p.x, p.y, 0)) * 0.12 + off)
        d += ledge * (K.ledge(t) - 0.5)
        vo = mn.voronoi(p * 0.55 * fs + off, distance_metric='DISTANCE')[0][0]; d -= pit * max(0.0, 0.45 - vo) * 2.4
        c = mn.noise(p * cfreq * fs + off * 1.3); d -= crack * math.exp(-(c / 0.03) ** 2)
        d += grit * mn.noise(p * 2.3 + off)
        if extra is not None: d += extra(v, n)
        v.co = p + n * d * amp


def merge(dst, src, slot):
    if os.environ.get('COL_DEBUG'): print('PART', len(src.faces), 'quads', len(src.verts), 'verts')
    m = {v: dst.verts.new(v.co) for v in src.verts}
    for f in src.faces:
        try: nf = dst.faces.new([m[v] for v in f.verts]); nf.material_index = slot; nf.smooth = True
        except ValueError: pass
    src.free()


DENS = float(os.environ.get('COL_DENS', '2.0'))   # mesh density multiplier: ring spacing / DENS, ring segments x ~DENS^0.8 (carving frequencies need ~0.3 m quads to resolve cracks, pits, folds)


def limb(keys, step, n, vhint, seed, slot=1, caps=(True, True), extra=None, amp=1.0, **kw):
    step = step / DENS; n = max(6, int(n * DENS ** 0.8 + 0.5)); n += n % 2
    bm = bmesh.new(); K.sweep(bm, path_from(keys, step), n=n, cap0=caps[0], cap1=caps[1], vhint=vhint)
    carve(bm, seed, amp=amp, extra=extra, **kw); return bm


def hand(base, d, seed, thumb_side, dst, slot=1, size=1.0):
    """Palm + four separate fingers + thumb, lying flat; base = wrist centre, d = unit direction of the fingers (horizontal)."""
    base = Vector(base); d = Vector(d).normalized(); w = Vector((0, 0, 1)).cross(d); Z = Vector((0, 0, 1)); s = size
    def one(p0, p1, a, b, sd, r=0.2, n=14):
        keys = [(*p0, a, b, r), (*p1, a * 0.88, b * 0.88, r)]; merge(dst, limb(keys, 0.9, n, Z, sd, caps=(False, True), amp=0.5, swell=0.05, crack=0.05), slot)
    one(base, base + d * 1.8 * s, 1.05 * s, 0.52 * s, seed, r=0.35, n=14)
    for i, off in enumerate((-0.76, -0.25, 0.26, 0.77)):
        ln = (2.0, 2.4, 2.25, 1.8)[i] * s
        a = base + d * 1.7 * s + w * off * s + Z * 0.0; one(a, a + d * ln + w * off * 0.08 * s, 0.25 * s, 0.30 * s, seed + 3 + i, r=0.12, n=8)
    t0 = base + d * 0.5 * s + w * (1.0 * thumb_side) * s; one(t0, t0 + (d * 1.2 + w * 0.5 * thumb_side) * s, 0.28 * s, 0.32 * s, seed + 9, r=0.12, n=8)


# ------------------------------------------------------------------ body
def build_body():
    bm = bmesh.new(); Y = Vector((0, 1, 0)); Z = Vector((0, 0, 1)); X = Vector((1, 0, 0))

    # throne block: ashlar courses, relief panels on the sides, rounded edges; its base is below the terrain
    def throne_x(v, n):
        x, y, z = v.co; side = max(0.0, abs(n.x) - 0.6)
        crs = -0.11 * G2(((z / 1.75) % 1.0) - 0.5, 0.05) * (1 if abs(n.z) < 0.6 else 0)
        pan = -0.8 * side * smooth(0.0, 0.5, min((y - 0.5) / 1.0, (9.2 - y) / 1.0, (z - 3.7) / 0.5, (SEAT - 0.6 - z) / 0.5)) if z > 3.0 else 0.0
        return crs + pan
    th = limb([(0, 4.0, 0.0, 9.4, 6.2, 0.9), (0, 4.0, 3.6, 9.4, 6.2, 0.9), (0, 4.0, SEAT - 0.5, 9.2, 6.0, 0.7), (0, 4.0, SEAT, 8.6, 5.6, 0.6)], 0.9, 44, Y, 101, extra=throne_x, amp=1.0, swell=0.2, ledge=0.1, crack=0.2)
    merge(bm, th, 1)
    # back slab (stele behind the king): tall, broken, jagged top
    def slab_x(v, n):   # stele: three raised vertical bands + cornice ledges + sunk panels between them (reads as architecture from 60 m, not a flat slab)
        x, y, z = v.co; face = max(0.0, abs(n.y) - 0.5)
        bands = 0.55 * (G2(x + 3.4, 0.55) + G2(x, 0.55) + G2(x - 3.4, 0.55))
        corn = 0.7 * G2(z - 13.5, 0.35) + 0.7 * G2(z - 19.0, 0.35) + 0.4 * G2(z - SEAT - 0.5, 0.5)
        return face * (bands + corn)
    sl = limb([(0, 7.6, SEAT - 0.5, 7.4, 2.5, 0.5), (0, 7.5, 16, 7.0, 2.3, 0.5), (0, 7.3, 24.5, 6.0, 2.1, 0.5)], 1.4, 24, Y, 102, swell=0.3, crack=0.35, extra=slab_x)
    top = [v for v in sl.verts if v.co.z > 22.2]
    K.jag(sl, top, Vector((0, 7.3, 24.5)), Vector((0, 0, 1)), 3.4, 0.45, 5)
    for v in sl.verts:   # a corner has sheared off: bite out the +X top
        if v.co.x > 1.5 and v.co.z > 19.5: v.co.z -= (v.co.x - 1.5) * 0.7 * smooth(19.5, 22.0, v.co.z)
    merge(bm, sl, 1)

    # torso + neck: one loft; shoulders, collar, belt, chipped +X shoulder
    def torso_x(v, n):
        x, y, z = v.co; front = max(0.0, -n.y - 0.2)
        collar = 0.26 * G2(math.hypot(x, (z - 21.8) * 0.9) - 4.2, 1.0) * front
        belt = 0.28 * G2(z - 8.7, 0.35) + 0.4 * G2(x, 0.9) * G2(z - 8.7, 0.7) * front
        bite = -1.6 * G2(math.dist((x, y, z), (7.0, -0.6, 20.2)), 1.6) - 0.7 * G2(math.dist((x, y, z), (8.2, 1.0, 17.4)), 1.1)
        return collar + belt + bite
    to = limb([(0, 1.9, 6.0, 5.6, 3.9, 2.0), (0, 1.8, 9.0, 5.0, 3.5, 1.8), (0, 1.7, 13.0, 5.5, 3.6, 2.0), (0, 1.6, 17.0, 6.6, 3.6, 2.0), (0, 1.5, 19.3, 7.3, 3.2, 2.0),
               (0, 1.3, 20.5, 6.0, 2.9, 1.8), (0, 1.0, 21.4, 3.3, 2.5, 1.5), (0, 0.6, 22.8, 2.2, 2.1, 1.0)], 0.7, 34, Y, 103, extra=torso_x, swell=0.22, crack=0.25, cfreq=0.2)
    merge(bm, to, 1)

    # legs: thighs on the seat, shins down into the sand, feet buried
    for sx, sd in ((-1, 111), (1, 112)):
        def thigh_x(v, n, sx=sx):   # shendyt: pleated linen kilt over the front half of the thigh tops, a stiff front apron, kneecap bulge, a hem
            x, y, z = v.co; top = smooth(0.3, 0.9, n.z)
            pl = 0.075 * math.cos((x - sx * 4.0) * 2 * math.pi / 0.62) * top * smooth(-4.5, -1.0, y) * smooth(1.8, 1.0, y)
            hem = 0.18 * G2(y + 4.5, 0.22) * top
            knee = 0.30 * G2(y + 8.6, 0.9) * top
            return pl + hem + knee
        thigh = limb([(sx * 3.8, 1.6, THIGH_Z, 2.45, THIGH_B, 1.2), (sx * 4.1, -3.0, THIGH_Z + 0.1, 2.4, THIGH_B, 1.2), (sx * 4.4, -8.0, THIGH_Z, 2.3, 1.95, 1.2), (sx * 4.4, -9.3, THIGH_Z - 0.3, 2.25, 1.85, 1.2)],
                     0.9, 20, Z, sd, swell=0.18, crack=0.28, extra=thigh_x)
        merge(bm, thigh, 1)
        shin = limb([(sx * 4.4, -9.0, THIGH_Z - 0.3, 2.3, 1.85, 1.5), (sx * 4.4, -9.6, 6.0, 2.2, 1.7, 1.5), (sx * 4.4, -9.9, GROUND + 0.5, 2.2, 1.6, 1.4), (sx * 4.4, -10.3, GROUND - 0.7, 2.3, 1.6, 1.4)],
                    1.0, 18, Y, sd + 5, swell=0.18)
        merge(bm, shin, 1)
        def foot_x(v, n, sx=sx):   # five toes: grooves across the front third, ankle bone, a worn sandal strap
            x, y, z = v.co; toe = smooth(-12.0, -13.0, y) * smooth(0.2, 0.7, n.z)
            return -0.14 * toe * max(0.0, math.cos((x - sx * 4.4) * 2 * math.pi / 0.85)) + 0.12 * G2(y + 10.4, 0.25) * smooth(0.1, 0.6, n.z)
        foot = limb([(sx * 4.4, -9.9, GROUND + 0.9, 2.1, 1.0, 0.6), (sx * 4.4, -11.5, GROUND + 0.75, 2.2, 0.85, 0.6), (sx * 4.4, -13.2, GROUND + 0.35, 2.15, 0.6, 0.5), (sx * 4.4, -13.9, GROUND - 0.1, 1.9, 0.3, 0.3)],
                    0.8, 18, Z, sd + 7, swell=0.08, crack=0.12, extra=foot_x, caps=(False, True))
        merge(bm, foot, 1)

    # arms
    for sx, sd, intact in ((-1, 121, True), (1, 122, False)):
        up = limb([(sx * 7.2, 1.2, 19.0, 2.6, 2.4, 1.6), (sx * 7.6, 0.8, 15.5, 2.3, 2.2, 1.5), (sx * 7.3, 0.2, 12.8, 2.0, 1.9, 1.3)], 1.0, 18, Y, sd, swell=0.2)
        merge(bm, up, 1)
        if intact:
            fa = limb([(sx * 7.1, 0.1, 12.8, 2.0, 1.9, 1.2), (sx * 6.0, -2.4, 12.2, 1.7, 1.4, 0.9), (sx * 4.5, -5.0, 11.5, 1.3, 1.05, 0.6)], 0.9, 18, Z, sd + 1, swell=0.12)
            merge(bm, fa, 1)
            hand((sx * 4.2, -5.1, 11.15), (0, -1, 0), sd + 10, -sx, bm)
        else:   # snapped just below the elbow; the forearm and hand lie in the sand in front
            st = limb([(sx * 7.1, 0.1, 12.8, 2.0, 1.9, 1.2), (sx * 6.2, -1.5, 12.5, 1.85, 1.7, 1.0)], 0.5, 18, Z, sd + 1, swell=0.12, caps=(False, False))
            ring = [v for v in st.verts if v.co.y < -1.35]
            K.jag(st, ring, Vector((sx * 6.2, -1.5, 12.5)), Vector((0, -1, 0)), 0.9, 1.3, 4); merge(bm, st, 1)
            ez = GROUND + 1.25
            ff = limb([(9.0, -9.5, ez + 0.5, 1.5, 1.35, 0.7), (11.2, -12.5, ez, 1.45, 1.25, 0.7), (13.2, -15.2, ez - 0.2, 1.3, 1.1, 0.6)], 0.9, 18, Z, sd + 2, swell=0.12, caps=(True, False))
            K.jag(ff, [v for v in ff.verts if v.co.y > -10.6], Vector((9.0, -9.5, ez + 0.5)), Vector((-0.5, 0.8, 0)), 0.8, 1.2, 8)
            merge(bm, ff, 1)
            d = Vector((0.62, -0.78, 0)); hand((13.2, -15.2, ez - 0.45), d, sd + 12, 1, bm)
    return bm


# ------------------------------------------------------------------ head
HEAD_Z0 = 22.2
HS = 1.25
EYE_Z, BROW_Z, NOSE_Z, MOUTH_Z = 25.2, 25.75, 24.15, 23.05


def build_head():
    bm = bmesh.new(); Y = Vector((0, 1, 0)); X = Vector((1, 0, 0))

    def face_x(v, n):
        x, y, z = v.co; ax = abs(x); front = smooth(-0.15, -0.55, n.y)   # only surfaces that face -Y carry features
        d = 0.0
        # nose: bridge + wings, tip BROKEN away (a chipped flat scar with a jagged edge)
        nose = G2(x, 0.34 + 0.12 * smooth(NOSE_Z + 0.9, NOSE_Z, z)) * G2((z - (NOSE_Z + 0.55)) / 1.0, 1.0)
        d += 0.85 * nose * (1.0 if z > NOSE_Z + 0.35 + 0.18 * mn.noise(Vector((x * 4, z * 4, 1))) else 0.25 + 0.15 * mn.noise(Vector((x * 6, z * 5, 3))))
        d -= 0.32 * G2(x, 0.3) * G2(z - (NOSE_Z + 0.1), 0.28)                              # the gouge where the tip came off
        for s in (-1, 1):
            d -= 0.34 * G2(x - s * 0.95, 0.52) * G2((z - EYE_Z) / 0.24, 1.0)               # eye socket
            d += 0.15 * G2(x - s * 0.95, 0.50) * G2(z - (EYE_Z + 0.22), 0.1)               # eyelid ridge
            d += 0.20 * G2(x - s * 1.0, 0.7) * G2(z - BROW_Z, 0.14)                        # brow ridge
            d += 0.20 * G2(x - s * 1.3, 0.55) * G2(z - (EYE_Z - 0.9), 0.45)                # cheekbone
            d -= 0.14 * G2(x - s * 1.25, 0.25) * G2(z - (MOUTH_Z + 0.12), 0.3)             # smile crease
            d += 0.05 * G2(x - s * 1.7, 0.3) * G2(z - (EYE_Z - 0.4), 0.6)
        d += 0.10 * G2(x, 0.7) * G2(z - BROW_Z, 0.14)
        d -= 0.13 * G2(x, 0.8) * G2(z - MOUTH_Z, 0.045)                                    # mouth line
        d += 0.13 * G2(x, 0.65) * G2(z - (MOUTH_Z + 0.2), 0.12) + 0.13 * G2(x, 0.6) * G2(z - (MOUTH_Z - 0.24), 0.12)   # lips
        d += 0.26 * G2(x, 0.8) * G2(z - (HEAD_Z0 + 0.35), 0.4)                             # chin
        return d * front * 1.5
    face = limb([(0, -0.35, HEAD_Z0, 1.15, 1.35, 0.9), (0, -0.2, HEAD_Z0 + 0.6, 1.62, 1.75, 1.1), (0, 0.0, HEAD_Z0 + 1.7, 1.85, 2.0, 1.3), (0, 0.05, HEAD_Z0 + 3.3, 1.9, 2.15, 1.4),
                 (0, 0.1, HEAD_Z0 + 5.2, 1.7, 2.05, 1.3), (0, 0.2, HEAD_Z0 + 6.2, 1.1, 1.5, 1.0)], 0.22, 44, Y, 201, caps=(True, False), extra=face_x, swell=0.05, ledge=0.03, pit=0.025, crack=0.07, cfreq=0.6, grit=0.01, fs=3.0)
    merge(bm, face, 1)

    # nemes: folded headcloth with horizontal pleats, browband and a uraeus bump; lower edge straight (the forehead shows below it)
    def nemes_x(v, n):
        x, y, z = v.co; pl = 0.05 * math.sin(z * 2 * math.pi / 0.95) * smooth(26.9, 27.4, z) * smooth(31.3, 30.6, z)
        band = 0.16 * G2(z - 27.15, 0.18)
        ur = 0.35 * G2(x, 0.22) * G2(z - 27.5, 0.32) * smooth(-0.3, -0.7, n.y)
        return pl + band + ur
    ne = limb([(0, 0.3, 26.9, 3.0, 2.7, 0.9), (0, 0.4, 27.8, 3.2, 2.9, 0.9), (0, 0.5, 29.0, 2.8, 2.7, 0.8), (0, 0.5, 30.0, 2.3, 2.3, 0.7), (0, 0.5, 30.5, 1.8, 1.9, 0.6)], 0.3, 32, Y, 202,
              caps=(False, True), extra=nemes_x, swell=0.08, ledge=0.03, pit=0.03, crack=0.1, cfreq=0.4, fs=2.0)
    merge(bm, ne, 0)
    # lappets over the shoulders, striped; a jagged chip off the +X one
    for sx, sd in ((-1, 211), (1, 212)):
        def lap_x(v, n, sx=sx):
            x, y, z = v.co; return 0.09 * math.cos(z * 2 * math.pi / 0.8) * smooth(-0.2, -0.7, n.y)
        lp = limb([(sx * 2.7, -0.1, 27.0, 1.05, 0.5, 0.2), (sx * 3.3, -0.9, 24.0, 1.15, 0.46, 0.2), (sx * 3.9, -1.7, 21.5, 1.3, 0.44, 0.2), (sx * 4.4, -2.3, 18.7, 1.4, 0.42, 0.2)],
                  0.5, 12, Y, sd, caps=(False, True), extra=lap_x, swell=0.06, ledge=0.02, crack=0.08, cfreq=0.5, fs=2.0)
        if sx > 0: K.jag(lp, [v for v in lp.verts if v.co.z < 19.6], Vector((sx * 4.4, -2.3, 18.7)), Vector((0, 0.3, 1)), 0.9, 1.3, 6)
        merge(bm, lp, 0)
    # beard: braided, a little forward, tip snapped
    def beard_x(v, n):
        x, y, z = v.co; return 0.07 * math.cos(z * 2 * math.pi / 0.45) * smooth(-0.2, -0.6, n.y)
    be = limb([(0, -1.75, 22.4, 0.7, 0.55, 0.3), (0, -2.1, 20.6, 0.68, 0.5, 0.3), (0, -2.55, 18.9, 0.58, 0.4, 0.25), (0, -2.75, 18.0, 0.5, 0.34, 0.2)], 0.3, 12, Y, 213, extra=beard_x, swell=0.04, crack=0.05, cfreq=0.6, fs=2.0)
    K.jag(be, [v for v in be.verts if v.co.z < 18.3], Vector((0, -2.75, 18.0)), Vector((0, 0, 1)), 0.3, 2.0, 7)
    merge(bm, be, 1)
    for v in bm.verts: v.co = Vector((v.co.x * HS, v.co.y * HS, HEAD_Z0 + (v.co.z - HEAD_Z0) * HS))   # head is HS x bigger than modelled (reads from 60 m)
    return bm


# ------------------------------------------------------------------ sand drift
def build_sand():
    """Polar drift: centre (0, -3), organic outline (no straight edges), rim tucked GROUND - 1.1 under the terrain."""
    bm = bmesh.new(); rnd = random.Random(7); off = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), 0)); RN, SG = 13, 44; cx, cy = 0.0, -3.0; ctr = bm.verts.new((cx, cy, GROUND + 4.0)); rings = []
    for i in range(1, RN + 1):
        e = i / RN; row = []
        for k in range(SG):
            a = 2 * math.pi * k / SG; wob = 1.0 + 0.10 * mn.noise(Vector((math.cos(a) * 1.3, math.sin(a) * 1.3, 4.0)) + off)
            x = cx + math.cos(a) * 24.5 * e * wob; y = cy + math.sin(a) * 23.5 * e * wob
            front = 0.30 + 0.70 * smooth(-14.0, 2.0, y)
            h = GROUND + 4.2 * (max(0.0, 1.0 - e) ** 1.7) * front - 1.1 * smooth(0.72, 1.0, e)
            h = GROUND + (h - GROUND) * (1.0 - 0.92 * smooth(-2.0, -3.5, y) * smooth(-11.5, -9.5, y) * smooth(9.5, 7.0, abs(x)))   # clear the void under the thighs: the drift must not fill the gap between legs and throne
            h += (0.45 * mn.fractal(Vector((x, y, 0)) * 0.09 + off, 1.0, 2.0, 3) + 0.09 * math.sin(x * 0.9 + y * 0.45 + 2.0 * mn.noise(Vector((x, y, 0)) * 0.2))) * (1.0 - smooth(0.6, 1.0, e))
            row.append(bm.verts.new((x, y, h)))
        rings.append(row)
    for k in range(SG):
        f = bm.faces.new((ctr, rings[0][(k + 1) % SG], rings[0][k])); f.material_index = 0; f.smooth = True
    for i in range(RN - 1):
        for k in range(SG):
            f = bm.faces.new((rings[i][k], rings[i][(k + 1) % SG], rings[i + 1][(k + 1) % SG], rings[i + 1][k])); f.material_index = 0; f.smooth = True
    return bm


# ------------------------------------------------------------------ assemble, export, render
PIECES = ("Own_Desert_Colossus_01", "Own_Desert_Colossus_Head_01", "Own_Desert_Colossus_Sand_01")


def bounds(bm):
    pts = [v.co for v in bm.verts]
    return Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))), Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))


def make_all():
    C.reset(); body, head, sand = build_body(), build_head(), build_sand()
    lo, hi = bounds(body); off = Vector((0.0, ORIGIN_Y, lo.z))   # origin on the statue axis (x = 0) and the middle of throne + legs (y), NOT the bbox (the fallen forearm would drag it)
    for b in (body, head, sand):
        for v in b.verts: v.co -= off
    objs = []
    for name, b, roles in ((PIECES[0], body, ["Strata", "Sandstone", "Dark"]), (PIECES[1], head, ["Strata", "Sandstone", "Dark"]), (PIECES[2], sand, ["DuneRock"])):
        K.normals(b); o = K.finish(b, name, roles, tile=6.0); o.name = name; objs.append(o)
    if not os.environ.get('COL_NOBAKE'): bake_colors(objs)
    return objs, off


def bake_colors(objs, nrays=16, far=7.0, near=1.3):
    """Vertex colour 'Col' for FragileCargo/StatueSandstone: r = ambient occlusion (long 7 m + crevice 1.3 m rays over ALL pieces, so the head shades the chest and the throne shades the legs),
    g = tone (0.5 neutral; nemes / lappet stripes alternate dark / light; weathering patches), b unused. Baked once, survives LOD decimation (loop colours)."""
    from mathutils.bvhtree import BVHTree
    verts = []; polys = []; base = 0
    for o in objs:
        for v in o.data.vertices: verts.append(Vector(v.co))
        for pl in o.data.polygons: polys.append(tuple(base + i for i in pl.vertices))
        base += len(o.data.vertices)
    bvh = BVHTree.FromPolygons(verts, polys)
    dirs = []; ga = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(nrays):                           # cosine-weighted hemisphere (z up), Fibonacci spiral: deterministic
        r = math.sqrt((i + 0.5) / nrays); th = i * ga; dirs.append(Vector((r * math.cos(th), r * math.sin(th), math.sqrt(max(0.0, 1.0 - r * r)))))
    for o in objs:
        me = o.data; me.calc_loop_triangles(); ao = []
        for v in me.vertices:
            n = Vector(v.normal); t = n.cross(Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))).normalized(); b = n.cross(t); o0 = v.co + n * 0.06; occ_l = occ_s = 0.0
            for d in dirs:
                w = t * d.x + b * d.y + n * d.z; hit = bvh.ray_cast(o0, w, far)
                if hit[0] is not None:
                    occ_l += 1.0 - hit[3] / far
                    if hit[3] < near: occ_s += 1.0 - hit[3] / near
            a = 1.0 - 0.95 * occ_l / nrays - 0.7 * occ_s / nrays
            a *= 0.80 + 0.20 * smooth(-0.9, 0.6, n.z)     # faces turned down get no sky: darker
            ao.append(max(0.12, min(1.0, a)))
        att = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER'); k = 0
        for pl in me.polygons:
            for li in pl.loop_indices:
                vi = me.loops[li].vertex_index; p = me.vertices[vi].co
                tone = 0.5 + 0.07 * mn.noise(p * 0.22 + Vector((3.1, 1.7, 9.2))) + 0.04 * mn.noise(p * 1.1)
                if o.name == PIECES[1] and pl.material_index == 0:   # nemes / lappets: alternate dark + light stripes, then the browband darker
                    tone += 0.17 * (1.0 if math.sin(p.z * 2 * math.pi / (1.2 * HS)) > 0.0 else -1.0) * smooth(18.0, 19.5, p.z) * 0.8
                att.data[k].color = (ao[vi], max(0.0, min(1.0, tone)), 0.0, 1.0) if not os.environ.get('COL_AOVIEW') else (ao[vi],) * 3 + (1.0,); k += 1


def export(o, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if os.path.exists(path): os.chmod(path, 0o644)
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='OFF')


def render(objs, out_png, res=400):
    import numpy as np
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'VERTEX' if not os.environ.get('COL_NOBAKE') else 'MATERIAL'; sc.display.shading.show_cavity = True
    sc.display.shading.cavity_ridge_factor = 1.0; sc.display.shading.cavity_valley_factor = 1.0
    sc.render.resolution_x = sc.render.resolution_y = res; sc.render.image_settings.file_format = 'PNG'
    w = bpy.data.worlds.new("w"); w.color = (0.6, 0.68, 0.78); sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam
    views = [("front34", (0, 0, 15), (-34, -56, 22), 38), ("front", (0, 0, 15), (0, -75, 17), 38), ("side", (0, 0, 14), (75, 0, 14), 38), ("rear34", (0, 0, 14), (46, 50, 24), 38),
             ("head34", (0, -1, 26.5), (10, -17, 29), 38), ("headfront", (0, -1, 26.5), (0, -17, 26.5), 38), ("road", (0, 0, 15), (10, -62, GROUND + 4), 40), ("top", (0, -2, 5), (0.1, -1.9, 90), 40)]
    tmp = bpy.app.tempdir; imgs = []
    for n, tgt, pos, lens in views:
        cam.data.lens = lens; cam.location = pos; cam.rotation_euler = (Vector(tgt) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{tmp}/{n}.png"; bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(sc.render.filepath); a = np.empty(res * res * 4, dtype=np.float32); im.pixels.foreach_get(a); imgs.append(a.reshape(res, res, 4))
    cols = 4; rows = (len(imgs) + cols - 1) // cols; sheet = np.ones((rows * res, cols * res, 4), dtype=np.float32)
    for k, a in enumerate(imgs): r, c = divmod(k, cols); sheet[(rows - 1 - r) * res:(rows - r) * res, c * res:(c + 1) * res] = a
    si = bpy.data.images.new("sheet", cols * res, rows * res); si.pixels.foreach_set(sheet.ravel()); os.makedirs(os.path.dirname(out_png), exist_ok=True)
    si.filepath_raw = out_png; si.file_format = 'PNG'; si.save()


if __name__ == "__main__":
    objs, off = make_all(); d = f"{C.root()}/Assets/_Project/Art/Own/Desert"; man = {}
    for o in objs:
        r = C.report(o); pts = [v.co for v in o.data.vertices]
        r["min"] = [round(min(p[i] for p in pts), 3) for i in range(3)]; r["max"] = [round(max(p[i] for p in pts), 3) for i in range(3)]; man[o.name] = r
        export(o, f"{d}/{o.name}.fbx"); print("ASSET", json.dumps(r))
    b = man[PIECES[0]]; h = man[PIECES[1]]; s = man[PIECES[2]]
    man["_placement"] = dict(ground_z=GROUND, sink_m=GROUND, footprint_m=12.0, sand_radius_m=round(max(s["max"][0], -s["min"][0], s["max"][1], -s["min"][1]), 2),
                             total_tris_statue=b["tris"] + h["tris"], statue_height_m=round(max(b["max"][2], h["max"][2]), 2), statue_width_m=round(b["max"][0] - b["min"][0], 2),
                             statue_depth_m=round(b["max"][1] - b["min"][1], 2), origin_shift_m=[round(c, 3) for c in off])
    json.dump(man, open(f"{d}/manifest_colossus.json", "w"), indent=1)
    render(objs, f"{C.root()}/Logs/evidence/COLOSSUS/colossus_sheet.png")
