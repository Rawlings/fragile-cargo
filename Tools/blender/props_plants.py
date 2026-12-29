"""Ground plants (Own_Env_Bush/Flowers/Grass): original geometry, instanced scatter budgets. Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_plants.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector
import common as C


class B:
    """One bmesh per material role, joined at the end."""
    def __init__(self): self.bm = {}; self.flat = set()
    def get(self, role):
        if role not in self.bm: self.bm[role] = bmesh.new()
        return self.bm[role]
    def finish(self, name):
        for role, bm in self.bm.items():
            bmesh.ops.triangulate(bm, faces=bm.faces[:])
            C.new_obj(f"{name}_{role}", bm, role, smooth=role not in self.flat)
        return C.join_all(name)


def blade(b, role, base, azim, lean, bend, length, width, thick=0.012, segs=2, taper=0.92):
    """Thin tapered wedge (triangular cross-section => visible from both sides). lean = angle from vertical at root,
    bend = extra angle added along the length (positive droops outward)."""
    bm = b.get(role); base = Vector(base)
    out = Vector((math.cos(azim), math.sin(azim), 0)); side = Vector((-math.sin(azim), math.cos(azim), 0))
    pos = base.copy(); rings = []
    for i in range(segs + 1):
        t = i / segs; th = lean + bend * t
        tang = out * math.sin(th) + Vector((0, 0, math.cos(th)))
        nrm = out * math.cos(th) - Vector((0, 0, math.sin(th)))   # faces outward/up
        w = width * (1 - taper * t) * 0.5; k = thick * (1 - t * 0.6)
        if i > 0:
            pass
        rings.append((pos.copy(), w, k, nrm))
        th2 = lean + bend * min(1, (i + 0.5) / segs)
        t2 = out * math.sin(th2) + Vector((0, 0, math.cos(th2)))
        pos = pos + t2 * (length / segs)
    # last ring collapses to the tip
    tip = rings[-1][0]
    vr = []
    for (p, w, k, n) in rings[:-1]:
        vr.append([bm.verts.new(p - side * w), bm.verts.new(p + side * w), bm.verts.new(p - n * k)])
    tv = bm.verts.new(tip)
    for i in range(len(vr) - 1):
        a, c = vr[i], vr[i + 1]
        for j in range(3):
            j2 = (j + 1) % 3
            bm.faces.new((a[j], a[j2], c[j2], c[j]))
    last = vr[-1]
    for j in range(3): bm.faces.new((last[j], last[(j + 1) % 3], tv))
    bm.faces.new(vr[0])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])


def lump(b, role, center, radii, seed, noise=0.1, seg=8, rings=5, floor=0.0):
    rnd = random.Random(seed); bm = b.get(role)
    g = bmesh.new(); bmesh.ops.create_uvsphere(g, u_segments=seg, v_segments=rings, radius=1.0)
    for v in g.verts:
        k = 1 + rnd.uniform(-noise, noise)
        v.co = Vector((v.co.x * radii[0] * k, v.co.y * radii[1] * k, max(v.co.z * radii[2] * k, floor - center[2]))) + Vector(center)
    me = bpy.data.meshes.new("t"); g.to_mesh(me); g.free()
    bm.from_mesh(me); bpy.data.meshes.remove(me)


def leaf(b, role, base, direction, length, width, droop=0.3):
    """Double-sided curved leaf (4 tris): base -> bent midpoint -> tip, diamond outline. direction = unit-ish Vector."""
    bm = b.get(role); d = Vector(direction).normalized()
    side = d.cross(Vector((0, 0, 1)))
    if side.length < 0.05: side = Vector((1, 0, 0))
    side.normalize(); base = Vector(base)
    mid = base + d * (length * 0.5) + Vector((0, 0, droop * length * 0.15))
    tip = base + d * length + Vector((0, 0, -droop * length * 0.6))
    vL = bm.verts.new(mid - side * width * 0.5 + Vector((0, 0, width * 0.12))); vR = bm.verts.new(mid + side * width * 0.5 + Vector((0, 0, width * 0.12)))
    v0 = bm.verts.new(base); vT = bm.verts.new(tip)
    for f in ((v0, vR, vT), (v0, vT, vL)):
        bm.faces.new(f)
    w0 = bm.verts.new(base); wT = bm.verts.new(tip); wL = bm.verts.new(vL.co); wR = bm.verts.new(vR.co)
    bm.faces.new((w0, wT, wR)); bm.faces.new((w0, wL, wT))


def leafy(b, rnd, role, n, center, radii, zmin, lmin, lmax, wid, outward=0.8, droop=0.4, top_bias=0.0):
    """Scatter n leaves over an ellipsoid shell (layered: radius varies), pointing outward + up, drooping at the tip."""
    for i in range(n):
        u = rnd.uniform(0.0, 1.0) ** 0.7; az = i * 2.39996 + rnd.uniform(-.25, .25)   # golden angle fill
        el = rnd.uniform(zmin, 1.0 - top_bias * rnd.random())                         # 0 low .. 1 top
        pol = math.acos(max(-1, min(1, el * 2 - 1))) if False else el * 1.35
        r = 0.45 + 0.55 * u
        p = Vector((math.cos(az) * math.cos(pol) * radii[0] * r, math.sin(az) * math.cos(pol) * radii[1] * r, math.sin(pol) * radii[2] * r)) + Vector(center)
        dv = Vector((math.cos(az) * outward, math.sin(az) * outward, 0.55 + 0.5 * math.sin(pol))) + Vector((rnd.uniform(-.4, .4), rnd.uniform(-.4, .4), rnd.uniform(-.2, .3)))
        leaf(b, role, p, dv, rnd.uniform(lmin, lmax), wid * rnd.uniform(.8, 1.25), droop * rnd.uniform(.5, 1.3))


def bush_large(seed, nlobe, spread, hgt, nleaf, nfrond):
    def f():
        rnd = random.Random(seed); b = B()
        lobes = []
        for i in range(nlobe):
            a = i * 6.283 / nlobe + rnd.uniform(-.4, .4); d = rnd.uniform(0.25, spread) if i else 0.0
            lobes.append((math.cos(a) * d, math.sin(a) * d, hgt * rnd.uniform(0.2, 0.38), rnd.uniform(0.6, 0.9) if i else 1.0))
        per = nleaf // nlobe
        for (cx, cy, cz, rr) in lobes:
            leafy(b, rnd, "Leaf", per, (cx, cy, cz), (rr, rr, hgt * 0.5 * rr + 0.25), 0.0, 0.5, 0.75, 0.3, 0.9, 0.45)
        for i in range(4):   # woody stems at the foot, fanned out
            a = i * 1.6 + rnd.uniform(0, .5)
            blade(b, "Bark", (math.cos(a) * 0.12, math.sin(a) * 0.12, 0), a, 0.35, 0.25, 0.7, 0.07, 0.04, 2, 0.4)
        for i in range(nfrond):  # long drooping fronds breaking the silhouette
            a = i * 6.283 / nfrond + rnd.uniform(-.3, .3); rr = rnd.uniform(0.5, spread + 0.4)
            blade(b, "Leaf", (math.cos(a) * rr * .5, math.sin(a) * rr * .5, rnd.uniform(0.5, hgt * 0.7)), a, 0.9, 1.0, rnd.uniform(0.7, 1.0), 0.26, 0.02, 3, 0.75)
        return b.finish("x")
    return f


def bush_part(seed, nlobe, nleaf, nfrond, moss=False, hgt=0.75):
    def f():
        rnd = random.Random(seed); b = B()
        per = nleaf // nlobe
        for i in range(nlobe):
            a = i * 6.283 / nlobe + rnd.uniform(0, 1); d = 0.2 if i else 0.0
            leafy(b, rnd, "Leaf", per, (math.cos(a) * d, math.sin(a) * d, hgt * 0.25), (0.42, 0.42, hgt * 0.5), 0.0, 0.38, 0.55, 0.24, 0.9, 0.4)
        for i in range(2):
            a = i * 3.1 + seed
            blade(b, "Bark", (math.cos(a) * 0.1, math.sin(a) * 0.1, 0), a, 0.3, 0.2, 0.4, 0.06, 0.035, 1, 0.3)
        for i in range(nfrond):
            a = i * 6.283 / nfrond + rnd.uniform(0, .6)
            blade(b, "Leaf", (math.cos(a) * 0.2, math.sin(a) * 0.2, hgt * 0.5), a, 1.0, 0.9, rnd.uniform(0.5, 0.65), 0.2, 0.02, 2, 0.7)
        if moss: lump(b, "Moss", (0.12, -0.1, 0.05), (0.3, 0.26, 0.09), seed, seg=7, rings=3, noise=0.2)
        return b.finish("x")
    return f


def grass(seed, n, hmin, hmax, wid, spread, lean_base=0.25, bend=0.8, segs=2, dirbias=None, thick=0.012):
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(n):
            a = i * 2.4 + rnd.uniform(-.4, .4)   # golden-ish fan so blades spread around
            d = rnd.uniform(0, spread); az = a if dirbias is None else dirbias + rnd.uniform(-0.9, 0.9)
            h = rnd.uniform(hmin, hmax)
            blade(b, "Grass", (math.cos(a) * d, math.sin(a) * d, 0), az, lean_base + rnd.uniform(0, .3), bend * rnd.uniform(.6, 1.1), h, wid * rnd.uniform(.8, 1.2), thick, segs, 0.9)
        return b.finish("x")
    return f


def flowers(seed, heads, hmin, hmax):
    def f():
        rnd = random.Random(seed); b = B(); b.flat.add("Flower")
        for i in range(heads):
            a = i * 2.2 + rnd.uniform(0, 1); d = 0.07 + rnd.uniform(0, 0.05) if i else 0
            base = Vector((math.cos(a) * d, math.sin(a) * d, 0)); h = rnd.uniform(hmin, hmax)
            az = a + rnd.uniform(-.5, .5); lean = 0.15 + rnd.uniform(0, .2); bend = 0.45
            blade(b, "Leaf", base, az, lean, bend, h, 0.05, 0.03, 2, 0.3)
            # re-derive the stem top and tangent (same maths as blade())
            out = Vector((math.cos(az), math.sin(az), 0)); pos = base.copy(); tang = Vector((0, 0, 1))
            for s in range(2):
                th = lean + bend * (s + 0.5) / 2; tang = out * math.sin(th) + Vector((0, 0, math.cos(th))); pos = pos + tang * (h / 2)
            ref = Vector((0, 0, 1)) if abs(tang.z) < 0.9 else Vector((1, 0, 0))
            u = tang.cross(ref).normalized(); v = tang.cross(u).normalized(); c = pos + tang * 0.015
            bm = b.get("Flower"); rot0 = rnd.uniform(0, 6.28)
            for k in range(5):
                ph = rot0 + k * 6.283 / 5; dv = u * math.cos(ph) + v * math.sin(ph); pv = tang.cross(dv).normalized()
                pl = 0.17 + rnd.uniform(-.01, .02)
                bs = bm.verts.new(c + dv * 0.025); l = bm.verts.new(c + dv * 0.09 - pv * 0.07 + tang * 0.02)
                r = bm.verts.new(c + dv * 0.09 + pv * 0.07 + tang * 0.02); t = bm.verts.new(c + dv * pl + tang * 0.045)
                bs2, l2, r2, t2 = [bm.verts.new(q.co) for q in (bs, l, r, t)]
                bm.faces.new((bs, r, t)); bm.faces.new((bs, t, l)); bm.faces.new((bs2, t2, r2)); bm.faces.new((bs2, l2, t2))
            lump(b, "Moss", (0, 0, 0), (0.001, 0.001, 0.001), 0, seg=3, rings=2) if False else None
            # centre: small yellow-brown bump (Bark role keeps palette small)
            g = bmesh.new(); bmesh.ops.create_uvsphere(g, u_segments=4, v_segments=3, radius=0.04)
            for vv in g.verts: vv.co = c + vv.co + tang * 0.02
            me = bpy.data.meshes.new("t"); g.to_mesh(me); g.free(); b.get("Bark").from_mesh(me); bpy.data.meshes.remove(me)
        for i in range(2):  # a couple of basal leaves
            a = i * 3.3 + seed
            blade(b, "Leaf", (math.cos(a) * 0.04, math.sin(a) * 0.04, 0), a, 0.7, 0.8, 0.2, 0.07, 0.012, 1, 0.8)
        return b.finish("x")
    return f


C.run_assets({
    "Own_Env_Bush_Large_01": bush_large(1, 5, 0.6, 1.3, 105, 5),
    "Own_Env_Bush_Large_02": bush_large(2, 4, 0.45, 1.7, 96, 4),
    "Own_Env_Bush_Part_01": bush_part(3, 3, 54, 3),
    "Own_Env_Bush_Part_02": bush_part(4, 3, 48, 2, moss=True, hgt=0.7),
    "Own_Env_Flowers_01": flowers(5, 2, 0.3, 0.42),
    "Own_Env_Flowers_02": flowers(6, 3, 0.28, 0.4),
    "Own_Env_Grass_01": grass(7, 9, 0.3, 0.45, 0.05, 0.08),
    "Own_Env_Grass_02": grass(8, 8, 0.28, 0.5, 0.06, 0.1, lean_base=0.35, bend=1.0),
    "Own_Env_Grass_Tall_01": grass(9, 8, 1.0, 1.5, 0.08, 0.15, lean_base=0.2, bend=0.7, segs=3, dirbias=0.5, thick=0.02),
    "Own_Env_Grass_Tall_02": grass(10, 8, 1.1, 1.6, 0.08, 0.15, lean_base=0.25, bend=0.9, segs=3, dirbias=3.6, thick=0.02),
}, "Plants")
