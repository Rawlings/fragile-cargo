"""Own_Desert_Saguaro_01..03, BarrelCactus_01..02, PricklyPear_01: ribbed, spined, muted-sage cacti (replaces the smooth green primitives; director defect 2026-12-15).
Deep pleats (a real ribbed cross-section, not a noisy cylinder), spine tufts along every rib crest, darker valleys via a second material, pale areole crowns, blooms.
Roles: CactusSage (body), CactusValley (pleat floors), Spine (cream), CactusBloom. Poly budget: saguaro ~2.5-4k tris, barrel ~1.6k, pear ~1.2k.
Run: Tools/blender/run_assets style: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_cacti.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector

PAL = dict(CactusSage=(0.27, 0.37, 0.33), CactusValley=(0.16, 0.25, 0.23), Spine=(0.80, 0.76, 0.64), CactusBloom=(0.80, 0.34, 0.40), CactusBase=(0.36, 0.33, 0.27), CactusFlower=(0.92, 0.88, 0.74))
for k, v in PAL.items(): C.PALETTE[k] = v
C.KEEP_UVS = True


class Parts:
    def __init__(self): self.bm = {}
    def get(self, role):
        if role not in self.bm:
            self.bm[role] = bmesh.new(); self.bm[role].loops.layers.uv.new("UVMap")   # DESERTVIS: UVs for the baked cactus skin (one rib period per tile)
        return self.bm[role]
    def finish(self, name):
        for role, bm in self.bm.items():
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
            if not bm.faces: bm.free(); continue
            bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            C.new_obj(f"{name}_{role}", bm, role, smooth=role in ("CactusSage", "CactusValley", "CactusBloom", "CactusBase"))
        return C.join_all(name)


def pleat(a, ribs, depth):
    """Radius factor round the section: rounded crests, narrow valleys (1 on the crest, 1-depth in the valley)."""
    c = 0.5 + 0.5 * math.cos(ribs * a)           # 1 at crest
    return 1.0 - depth * (1.0 - c) ** 0.8


def spine_tuft(bm, p, n, t, size, rnd):
    """Three-needle tuft: a tetrahedron-ish splay of slim cones pointing out along the normal."""
    for k in range(3):
        d = (n + t * rnd.uniform(-0.65, 0.65) + n.cross(t) * rnd.uniform(-0.55, 0.55)).normalized()
        w = size * 0.085
        b0 = bm.verts.new(p + t * w); b1 = bm.verts.new(p - t * w * 0.5 + n.cross(t) * w); b2 = bm.verts.new(p - t * w * 0.5 - n.cross(t) * w)
        tip = bm.verts.new(p + d * size * rnd.uniform(0.8, 1.35))
        for f in ((b0, b1, tip), (b1, b2, tip), (b2, b0, tip)):
            try: bm.faces.new(f)
            except ValueError: pass


def ribbed_tube(P, pts, radii, ribs, depth, seg, spines, seed, close_tip=True, spine_every=2, up=(0, 0, 1), spine_size=0.09, base_z=0.0):
    """Pleated tube along pts. Body faces alternate Sage (crest half) / Valley (floor half) by angle; spine tufts on the crests of every `spine_every`th ring."""
    rnd = random.Random(seed); body = P.get("CactusSage"); val = body; sp = P.get("Spine"); bas = body   # PERFMERGE: one body slot (the baked skin already darkens the pleat floors; separate Valley/Base slots cost a draw call each per cactus)
    pts = [Vector(p) for p in pts]; rings = []
    rib_w = math.tau * (sum(radii) / len(radii)) / ribs; vcum = [0.0]   # v advances one texture tile per rib width of travel (square tiles)
    for i in range(1, len(pts)): vcum.append(vcum[-1] + (pts[i] - pts[i - 1]).length / rib_w)
    frame = None
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        if frame is None:
            ref = Vector(up) if abs(d.dot(Vector(up))) < 0.95 else Vector((1, 0, 0))
            u = d.cross(ref).normalized(); v = d.cross(u).normalized()
        else:   # parallel transport: rotate the previous frame by the smallest rotation taking the old direction onto the new one
            q = frame[2].rotation_difference(d); u = (q @ frame[0]).normalized(); v = (q @ frame[1]).normalized()
        frame = (u, v, d)
        row = []
        for s in range(seg):
            a = s / seg * math.tau
            r = radii[i] * pleat(a, ribs, depth)
            bv = body.verts.new(p + (u * math.cos(a) + v * math.sin(a)) * r); row.append((bv, bv, (u * math.cos(a) + v * math.sin(a)), d, p, a, r, bv))
        rings.append(row)
    for i in range(len(rings) - 1):
        for s in range(seg):
            s2 = (s + 1) % seg; a = (s + 0.5) / seg * math.tau
            crest = pleat(a, ribs, 1.0) > 0.5 or True
            use_val = (0.5 + 0.5 * math.cos(ribs * a)) < 0.55   # 0.55: the pleat-floor face of each rib period (the old 0.45 never fired for seg = 2 x ribs: no darker flutes)
            bm = val if use_val else body; ix = 1 if use_val else 0
            if base_z > 0 and pts[i + 1].z < base_z * (0.45 + 0.95 * ((s * 7919 + seed) % 13) / 13.0): bm = bas; ix = 7   # corky, dark, grey-brown foot of the trunk (weathered old tissue)
            try:
                f = bm.faces.new((rings[i][s][ix], rings[i][s2][ix], rings[i + 1][s2][ix], rings[i + 1][s][ix])); uvl = bm.loops.layers.uv.active
                us = (s * ribs / seg, (s + 1) * ribs / seg, (s + 1) * ribs / seg, s * ribs / seg); vs = (vcum[i], vcum[i], vcum[i + 1], vcum[i + 1])
                for l, uu, vv in zip(f.loops, us, vs): l[uvl].uv = (uu, vv)
            except ValueError: pass
    if close_tip:
        d = (pts[-1] - pts[-2]).normalized(); tip = body.verts.new(pts[-1] + d * radii[-1] * 0.55)
        for s in range(seg):
            try: body.faces.new((rings[-1][s][0], rings[-1][(s + 1) % seg][0], tip))
            except ValueError: pass
    if spines:
        for i in range(1, len(rings) - (1 if close_tip else 0)):
            if i % spine_every: continue
            for s in range(seg):
                a = s / seg * math.tau
                if (0.5 + 0.5 * math.cos(ribs * a)) < 0.93: continue           # crest verts only
                _, _, n, d, p, _, r, _ = rings[i][s]
                t = d.cross(n).normalized() if abs(d.cross(n).length) > 1e-4 else n.cross(Vector((0, 0, 1)))
                spine_tuft(sp, p + n * r - n * (radii[i] - r) * 0.0 + (rings[i][s][4] * 0), n, t, spine_size * (0.8 + 0.4 * rnd.random()), rnd) if False else spine_tuft(sp, rings[i][s][4] + n * r, n, t, spine_size * (0.8 + 0.4 * rnd.random()), rnd)
    return rings


def bloom(P, c, n, size, rnd, petals=7):
    """Open cactus flower: two rings of pointed petals fanned about the outward normal n, a darker yellow-green throat pulled in the centre (CactusFlower, cream)."""
    fl = P.get("Spine"); t = n.cross(Vector((0, 0, 1)))
    if t.length < 1e-3: t = Vector((1, 0, 0))
    t.normalize(); b = n.cross(t); ctr = fl.verts.new(c + n * size * 0.1)
    for ring, (rad, lift, w) in enumerate(((0.9, 0.55, 0.34), (0.55, 0.9, 0.28))):
        ph = rnd.uniform(0, 6.28) + ring * 0.4; prev = None
        for k in range(petals):
            a = ph + k / petals * math.tau; dv = (t * math.cos(a) + b * math.sin(a)); da = (t * math.cos(a + 0.5) + b * math.sin(a + 0.5))
            tip = fl.verts.new(c + dv * size * rad + n * size * lift); l0 = fl.verts.new(c + (dv * 0.2 + da * 0.12) * size); l1 = fl.verts.new(c + (dv * 0.2 - da * 0.12) * size)
            side = fl.verts.new(c + dv * size * rad * 0.55 + da * size * w + n * size * lift * 0.4)
            for f in ((l0, side, tip), (l1, tip, side), (l0, tip, l1)):
                try: fl.faces.new(f)
                except ValueError: pass


def resample(vals, n):
    """Smooth (smoothstep) resample of a list of values to n points."""
    out = []
    for i in range(n):
        f = i / (n - 1) * (len(vals) - 1); j = min(int(f), len(vals) - 2); k = f - j; k = k * k * (3 - 2 * k)
        out.append(vals[j] * (1 - k) + vals[j + 1] * k)
    return out


def bez(p0, p1, p2, p3, t):
    u = 1 - t
    return p0 * (u ** 3) + p1 * (3 * u * u * t) + p2 * (3 * u * t * t) + p3 * (t ** 3)


def saguaro(arms, height, trunk_r, seed, name, lean=0.0, ribs=15, flowers=0):
    """VEG: trunk resampled to 20 rings with slow bulges; every arm is ONE cubic-Bezier limb (leaves the trunk horizontally, curves up through a rounded
    elbow with continuous tangents, leans slightly outward at the top), flared into a socket where it meets the trunk, ribs run the full length."""
    rnd = random.Random(seed); P = Parts(); H = height
    zs0 = [0.0, 0.25, 0.9, H * 0.35, H * 0.65, H * 0.88, H * 0.97, H]
    rr0 = [trunk_r * 1.18, trunk_r * 1.05, trunk_r, trunk_r * 0.98, trunk_r * 0.95, trunk_r * 0.88, trunk_r * 0.62, trunk_r * 0.18]
    ln0 = [0, 0.01 * H, 0.015 * H, 0.025 * H, 0.03 * H, 0.032 * H, 0.033 * H, 0.033 * H]
    N = 20; zs = resample(zs0, N); rr = resample(rr0, N); ln = resample(ln0, N)
    ph = rnd.uniform(0, 6.28)
    rr = [r * (1 + 0.035 * math.sin(i * 0.9 + ph) * (1 if i < N - 3 else 0)) for i, r in enumerate(rr)]
    pts = [(ln[i] + lean * H * (zs[i] / H) ** 2, 0.015 * H * math.sin(i * 0.35 + ph), zs[i]) for i in range(N)]
    ribbed_tube(P, pts, rr, ribs=ribs, depth=0.32, seg=30, spines=True, seed=seed, close_tip=True, spine_every=3, spine_size=0.13, base_z=0.14 * H + 0.2)
    for arm in arms:
        z0, side, top, armr = arm[:4]; az = math.radians(arm[4]) if len(arm) > 4 else 0.0; tx = lean * H * (z0 / H) ** 2
        droop = arm[5] if len(arm) > 5 else 0.0
        reach = trunk_r * (3.5 + rnd.uniform(0.0, 0.8)) * (1.0 + 0.3 * droop); out_lean = rnd.uniform(0.04, 0.14) * reach; yaw = rnd.uniform(-0.25, 0.25)
        p0 = Vector((side * trunk_r * 0.3, 0, z0)); p3 = Vector((side * (reach + out_lean), 0.1, top - droop * (top - z0) * 0.45))
        p1 = Vector((side * (reach * 0.95), 0, z0 + 0.04 * (top - z0))); p2 = Vector((side * (reach * 1.0), 0.05, z0 + (top - z0) * 0.30))
        M = 14; apts = [bez(p0, p1, p2, p3, (i / (M - 1))) for i in range(M)]
        apts = [Vector((q.x, q.y + yaw * (q.x * 0.1), q.z)) for q in apts]
        ca, sa = math.cos(az), math.sin(az); apts = [Vector((q.x * ca - q.y * sa + tx, q.x * sa + q.y * ca, q.z)) for q in apts]
        ar = []
        for i in range(M):
            t = i / (M - 1); socket = 1.0 + 0.55 * max(0.0, 1 - t / 0.2) ** 2            # flare where the arm leaves the trunk
            cap = 1.0 if t < 0.88 else max(0.62, 1.0 - (t - 0.88) / 0.12 * 0.38)          # dome the tip
            ar.append(armr * socket * cap * (1 + 0.04 * math.sin(t * 7 + z0)))
        ribbed_tube(P, apts, ar, ribs=12, depth=0.30, seg=24, spines=True, seed=seed + int(z0 * 10), close_tip=True, spine_every=4, spine_size=0.11)
        if flowers and rnd.random() < 0.8:
            tp = apts[-1]; d = (apts[-1] - apts[-2]).normalized()
            for k in range(flowers): bloom(P, tp + d * armr * 0.5 + Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0)) * armr * 0.35, (d + Vector((rnd.uniform(-0.5, 0.5), rnd.uniform(-0.5, 0.5), 0))).normalized(), 0.16, rnd)
    if flowers:
        tp = pts[-1]
        for k in range(flowers): bloom(P, Vector(tp) + Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0.0)) * trunk_r * 0.3, Vector((rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4), 1.0)).normalized(), 0.17, rnd)
    return P.finish(name)


def sag1(): return saguaro([(1.9, 1, 3.7, 0.3, 10, 0.0), (2.7, -1, 4.2, 0.27, -25, 0.55)], 4.9, 0.42, 11, "saguaro1", lean=0.02, flowers=2)
def sag2(): return saguaro([(2.2, 1, 4.9, 0.3, 35, 0.0), (3.1, -1, 5.7, 0.28, 15, 0.0), (1.3, -1, 3.0, 0.24, -50, 0.8)], 6.3, 0.5, 21, "saguaro2", lean=-0.03, flowers=0)
def sag3(): return saguaro([(1.4, 1, 2.6, 0.26, 20, 0.4)], 3.4, 0.36, 31, "saguaro3", lean=0.04, flowers=3)   # young, one stubby arm
def sag4(): return saguaro([], 4.3, 0.34, 41, "saguaro4", lean=0.06, ribs=13)                    # spear: no arms, leaning
def sag5(): return saguaro([(1.5, 1, 3.0, 0.27, 70), (1.6, -1, 3.9, 0.27, 100), (2.9, 1, 4.1, 0.25, -60), (2.3, -1, 2.9, 0.2, 160)], 5.2, 0.52, 51, "saguaro5", lean=-0.015, ribs=17)   # old, four arms, fat


def barrel(h, r, seed, name, ribs=16, flowers=True):
    rnd = random.Random(seed); P = Parts()
    zs = [0.0, 0.06, h * 0.18, h * 0.45, h * 0.72, h * 0.9, h * 0.97, h]
    rs = [r * 0.35, r * 0.7, r * 0.98, r, r * 0.9, r * 0.62, r * 0.36, r * 0.2]
    N = 14; zs = resample(zs, N); rs = resample(rs, N); lean = rnd.uniform(-0.03, 0.03) * h
    pts = [(lean * (z / h) ** 2, 0, z) for z in zs]
    rings = ribbed_tube(P, pts, rs, ribs=ribs, depth=0.24, seg=ribs * 2, spines=True, seed=seed, close_tip=False, spine_every=2, spine_size=0.10, base_z=h * 0.10)
    body = P.get("CactusSage")
    try: body.faces.new([rg[0] for rg in rings[-1]][::-1])
    except ValueError: pass
    # crown of long spines + a ring of blooms
    sp = P.get("Spine"); fl = P.get("CactusBloom")
    for k in range(14):
        a = k / 14 * math.tau; p = Vector((math.cos(a) * r * 0.16, math.sin(a) * r * 0.16, h))
        n = Vector((math.cos(a) * 0.5, math.sin(a) * 0.5, 1.0)).normalized(); t = n.cross(Vector((0, 0, 1))).normalized()
        spine_tuft(sp, p, n, t, 0.26, rnd)
    if flowers:
        for k in range(7):
            a = k / 7 * math.tau + 0.3; c = Vector((math.cos(a) * r * 0.32, math.sin(a) * r * 0.32, h + 0.01))
            for pt in range(5):
                b = pt / 5 * math.tau; p0 = c; p1 = c + Vector((math.cos(b), math.sin(b), 0.8)) * 0.07; p2 = c + Vector((math.cos(b + 0.5), math.sin(b + 0.5), 0.9)) * 0.06
                v0, v1, v2 = fl.verts.new(p0), fl.verts.new(p1), fl.verts.new(p2)
                try: fl.faces.new((v0, v1, v2))
                except ValueError: pass
    return P.finish(name)


def barrel1(): return barrel(0.8, 0.42, 5, "barrel1")
def barrel2(): return barrel(1.15, 0.36, 8, "barrel2", ribs=13)   # tall, narrow, older


def pear():
    rnd = random.Random(7); P = Parts(); body = P.get("CactusSage"); sp = P.get("Spine"); fl = P.get("CactusBloom")

    def pad(c, rot, sz, parent_up=0.0):
        bmp = bmesh.new(); bmesh.ops.create_icosphere(bmp, subdivisions=2, radius=1.0)
        for v in bmp.verts: v.co = Vector((v.co.x * sz * 0.8, v.co.y * 0.075, v.co.z * sz))
        bmesh.ops.rotate(bmp, cent=(0, 0, 0), matrix=__import__("mathutils").Euler(rot).to_matrix(), verts=bmp.verts)
        bmesh.ops.translate(bmp, vec=c, verts=bmp.verts)
        m = {}
        for v in bmp.verts: m[v] = body.verts.new(v.co)
        for f in bmp.faces:
            try: body.faces.new([m[v] for v in f.verts])
            except ValueError: pass
        for v in bmp.verts:
            if rnd.random() < 0.35 and v.co.z > c[2] - sz * 0.5:
                n = (v.co - Vector(c)).normalized(); t = n.cross(Vector((0, 0, 1))).normalized()
                spine_tuft(sp, v.co, n, t, 0.07, rnd)
        bmp.free()
        return Vector(c)

    base = pad((0, 0, 0.3), (0.2, 0.1, 0.0), 0.36)
    pads = [(base, 0.4)]
    for i in range(7):
        par, sz = rnd.choice(pads)
        ang = rnd.uniform(-0.8, 0.8); az = rnd.uniform(0, math.tau)
        c = par + Vector((math.sin(az) * 0.3, math.cos(az) * 0.22, 0.28 * rnd.uniform(0.7, 1.1)))
        pad(tuple(c), (rnd.uniform(-0.3, 0.3), ang, az), 0.3 * rnd.uniform(0.8, 1.1)); pads.append((c, 0.3))
    for (c, sz) in pads[3:6]:   # red fruit on the rims
        f = C.blob("fruit", "CactusBloom", (c.x, c.y - 0.1, c.z + sz * 0.9), (0.05, 0.05, 0.07), seed=3, detail=1, noise=0.05)
    return P.finish("pear")


A = {"Own_Desert_Saguaro_01": sag1, "Own_Desert_Saguaro_02": sag2, "Own_Desert_Saguaro_03": sag3, "Own_Desert_Saguaro_04": sag4, "Own_Desert_Saguaro_05": sag5,
     "Own_Desert_BarrelCactus_01": barrel1, "Own_Desert_BarrelCactus_02": barrel2, "Own_Desert_PricklyPear_01": pear}

if __name__ == "__main__":
    import json
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(A, "Desert"); new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)   # run_assets rewrites the manifest: merge instead
