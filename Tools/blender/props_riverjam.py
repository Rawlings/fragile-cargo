"""River driftwood jam (raft hazard, D-raft-7): Own_Prop_RiverJam_01 / _02. Replaces the code-built ProcMesh jam (RiverRideArt.BuildJams: cylinders with flat discs).
A tangle of six weathered trunks (ridged bark with real UVs, ringed ragged cut ends, splinters, branch stubs) half-sunk at the waterline, forked tapering branches,
a small torn root ball with roots and a few leaves, plus a flat foam skirt (role JamFoam: vertex colour r = 1 - foam, a = fade, drawn by the existing
FragileCargo/Water shader in its _FoamOnly mode, so the foam is the same system as the river banks; it trails downstream, +X in Unity).
ORIGIN = the waterline at the jam's middle (NOT grounded): Unity puts the model at water level. Footprint ~3 m, up to ~1.3 m above the water, ~1.6 m radius (the hit radius is 1.3 m).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_riverjam.py
Budget: mid tier (<= 8k tris, <= 4 + foam materials). UVs authored here, never smart-projected."""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector, Euler, noise as mn
import common as C
import props_logjam as L

TILE = L.TILE
L.END_ROLE = "EndGrain"; C.PALETTE.update(EndGrain=(0.5, 0.4, 0.3))   # cut ends use Hazard/Textures/EndGrain_D.png (Tools/blender/make_endgrain_tex.py) via the EndGrain role in OwnAssets


def branch(name, rnd, p0, d0, length, r0, bend, forks, segs=4, side=5, depth=0, out=None):
    """A tapering, bending, forking branch from p0 along d0. Bark UVs (u around, v along). Returns nothing; objects are linked to the scene."""
    pts = [Vector(p0)]; dirs = [Vector(d0).normalized()]
    for k in range(segs):
        d = (dirs[-1] + Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.6, 0.9))) * bend).normalized()
        dirs.append(d); pts.append(pts[-1] + d * length / segs)
    V, F, U, S = [], [], [], []; vlen = 0.0
    for k, (p, d) in enumerate(zip(pts, dirs)):
        r = max(0.006, r0 * (1.0 - 0.9 * k / segs)); a = d.orthogonal().normalized(); b = d.cross(a)
        for i in range(side):
            t = 2 * math.pi * i / side; V.append(p + (a * math.cos(t) + b * math.sin(t)) * r)
        if k: vlen += (p - pts[k - 1]).length
    tip = len(V); V.append(pts[-1] + dirs[-1] * r0 * 0.5)
    vk = [0.0]; acc = 0.0
    for k in range(1, len(pts)): acc += (pts[k] - pts[k - 1]).length; vk.append(acc)
    for k in range(segs):
        for i in range(side):
            j = (i + 1) % side; a0 = k * side + i; b0 = k * side + j; a1 = (k + 1) * side + i; b1 = (k + 1) * side + j
            F.append((a0, b0, b1, a1)); S.append(0)
            u0, u1 = i / side, (i + 1) / side; v0, v1 = vk[k] / TILE, vk[k + 1] / TILE
            U.append([(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
    for i in range(side):
        j = (i + 1) % side; F.append((segs * side + i, segs * side + j, tip)); S.append(1); U.append([(0.47, 0.47), (0.53, 0.47), (0.5, 0.53)])
    o = L.mesh_obj(name, V, F, U, ["LogBark", L.END_ROLE], S, smooth=True)
    if out is not None: out.append((pts[-1], dirs[-1]))
    if depth < 1:
        for f in range(forks):   # forks leave from the outer half of the branch
            k = rnd.randint(2, segs - 1); dd = (dirs[k] + Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.2, 1))) * 0.9).normalized()
            branch(f"{name}F{f}", rnd, pts[k], dd, length * rnd.uniform(0.4, 0.6), r0 * 0.5, bend, 0, segs=3, side=side, depth=depth + 1, out=out)
    return o


def leaf_cards(name, rnd, at, n, spread):
    """A few drooping two-sided leaf blades around `at` (role Leaf)."""
    V, F, U, S = [], [], [], []
    for k in range(n):
        a = rnd.uniform(0, 6.28); dr = Vector((math.cos(a), math.sin(a), rnd.uniform(-0.55, 0.1))).normalized()
        c = Vector(at) + dr * rnd.uniform(0.05, spread); side = dr.cross(Vector((0, 0, 1))).normalized() * 0.045; ln = dr * rnd.uniform(0.12, 0.2)
        i0 = len(V); V += [c - ln * 0.2, c + side + ln * 0.5, c + ln, c - side + ln * 0.5]
        F.append((i0, i0 + 1, i0 + 2, i0 + 3)); F.append((i0, i0 + 3, i0 + 2, i0 + 1)); S += [0, 0]
        U += [[(0, 0), (1, 0), (1, 1), (0, 1)]] * 2
    return L.mesh_obj(name, V, F, U, ["Leaf"], S, smooth=False)


def foam_skirt(name, seed, rad=1.75, stretch=1.0, rings=5, seg=28):
    """Flat foam ring on the water (z = 0.025), irregular outline, longer downstream (+X); vertex colour r = 1 - foam (0.05 at the logs), a = fade to 0 at the rim."""
    rnd = random.Random(seed); off = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), 0))
    bm = bmesh.new(); grid = []
    for k in range(rings + 1):
        t = k / rings; row = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            lump = 1.0 + 0.28 * mn.noise(Vector((math.cos(a) * 1.6, math.sin(a) * 1.6, 0)) + off)
            wake = 1.0 + stretch * 0.75 * max(0.0, math.cos(a)) ** 2   # downstream tongue
            R = rad * lump * wake * (0.28 + 0.72 * t)
            sy = 0.8                                                  # a little narrower across the current
            row.append(bm.verts.new((math.cos(a) * R, math.sin(a) * R * sy, 0.025)))
        grid.append(row)
    uv = bm.loops.layers.uv.verify(); col = bm.loops.layers.color.new("Col")
    def paint(l, k):
        t = k / rings
        foam = 0.96 * (1.0 - t) ** 0.8; alpha = 1.0 - min(1.0, max(0.0, (t - 0.45) / 0.55)) ** 1.3
        l[col] = (1.0 - foam, 1.0, 1.0, alpha if k < rings else 0.0)
    for k in range(rings):
        for i in range(seg):
            j = (i + 1) % seg
            f = bm.faces.new((grid[k][i], grid[k][j], grid[k + 1][j], grid[k + 1][i]))
            for l, (kk, ii) in zip(f.loops, ((k, i), (k, j), (k + 1, j), (k + 1, i))):
                paint(l, kk); l[uv].uv = (ii / seg, kk / rings)
            f.normal_update()
            if f.normal.z < 0: f.normal_flip()
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(C.mat("JamFoam", (0.9, 0.93, 0.9)))
    for p in me.polygons: p.use_smooth = False
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    return o


TRUNKS = [  # r, L, loc, yaw, tilt (pitch about Y)
    (0.24, 3.0, (0.00, -0.10, 0.02), 0.12, -0.06),
    (0.20, 2.7, (-0.10, 0.38, 0.24), -0.38, 0.12),
    (0.21, 2.8, (0.15, -0.42, 0.27), 0.52, -0.16),
    (0.17, 2.3, (-0.25, 0.04, 0.50), 1.25, 0.20),
    (0.15, 2.0, (0.30, 0.22, 0.60), -0.95, -0.22),
    (0.13, 1.7, (0.05, -0.05, 0.80), 0.30, 0.55),
]


def jam(seed):
    def build():
        rnd = random.Random(seed)
        for n, (r, Lg, loc, yaw, tilt) in enumerate(TRUNKS):
            m = 0.12
            L.trunk(f"Log{n}", rnd, (loc[0] + rnd.uniform(-m, m), loc[1] + rnd.uniform(-m, m), loc[2]), r, Lg * rnd.uniform(0.92, 1.05), yaw + rnd.uniform(-0.15, 0.15), tilt)
        tips = []
        for n in range(9):   # forked branches reach out and up from the upper logs
            a = rnd.uniform(0, 6.28); rr = rnd.uniform(0.1, 0.8)
            p0 = (math.cos(a) * rr, math.sin(a) * rr * 0.8, rnd.uniform(0.3, 0.85))
            d0 = (math.cos(a) * 0.8 + rnd.uniform(-.3, .3), math.sin(a) * 0.8 + rnd.uniform(-.3, .3), rnd.uniform(0.15, 0.9))
            branch(f"Br{n}", rnd, p0, d0, rnd.uniform(0.8, 1.5), rnd.uniform(0.035, 0.06), 0.45, 2, out=tips)
        for k, (p, d) in enumerate(tips[:6]): leaf_cards(f"Leaf{k}", rnd, p, 5, 0.28)
        # torn root ball at the upstream (-X) end of the bottom log, half in the water
        rb = L.C.blob("RootBall", "LogBark", (-1.45, -0.08, 0.12), (0.4, 0.36, 0.34), seed=seed, noise=0.3); L.box_uv(rb)
        for k in range(6):
            d = Vector((rnd.uniform(-1, -0.3), rnd.uniform(-0.8, 0.8), rnd.uniform(-0.6, 0.3))).normalized()
            L.spike(f"Root{k}", "LogBark", Euler((0, 0, 0)).to_matrix(), Vector((0, 0, 0)), Vector((-1.45, -0.08, 0.12)) + d * 0.3, d, 0.09, rnd.uniform(0.3, 0.5))
        foam_skirt("JamFoam", seed)
        objs = [o for o in bpy.data.objects if o.type == 'MESH']
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
        return bpy.context.view_layer.objects.active
    return build


if __name__ == "__main__":
    out = f"{C.root()}/Assets/_Project/Art/Own/Hazard"; man = {}
    for name, seed in (("Own_Prop_RiverJam_01", 11), ("Own_Prop_RiverJam_02", 23)):
        C.reset(); o = jam(seed)(); o.name = name
        bpy.context.view_layer.update(); r = C.report(o); man[name] = r
        p = f"{out}/{name}.fbx"
        if os.path.exists(p): os.chmod(p, 0o644)
        C.export_fbx(p)
        C.render_sheet(f"{C.root()}/Logs/blender/Hazard/{name}.png", res=360, target=(0, 0, 0.5), dist=7.0)
        print("ASSET", json.dumps(r))
    old = json.load(open(f"{out}/manifest.json")) if os.path.exists(f"{out}/manifest.json") else {}; old.update(man); json.dump(old, open(f"{out}/manifest.json", "w"), indent=1)
