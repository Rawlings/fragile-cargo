"""River raft visual (dress6): chunky log raft with plank deck, lashings, rail with rope, lanterns, side barrels, bollards and mooring lines.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_raft.py
Matches NetworkedBarge: footprint 8 x 22 m (X x Y here, Unity X x Z), deck top at z=0 (origin = deck top, centred), hull collider 1.1 m deep below it.
Roles: Wood WoodDark DeadWood Bark WoodEnd Rope Metal Rust Olive RedPaint Dark Lamp Moss. Visual only."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
from mathutils import Vector

W, L = 8.0, 22.0
HX, HY = W / 2, L / 2
rnd = random.Random(7)


def basis(d):
    d = Vector(d).normalized()
    a = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    u = d.cross(a).normalized(); v = d.cross(u).normalized()
    return d, u, v


def tube(name, role, pts, radii, seg=8, wobble=0.0, seed=0, caps=True, closed=False, smooth=True):
    """Tube along a polyline; radii list (or float) per point."""
    r_ = random.Random(seed); bm = bmesh.new(); rings = []
    n = len(pts)
    if not isinstance(radii, (list, tuple)): radii = [radii] * n
    for i, p in enumerate(pts):
        if closed: d = Vector(pts[(i + 1) % n]) - Vector(pts[i - 1])
        else: d = Vector(pts[min(i + 1, n - 1)]) - Vector(pts[max(i - 1, 0)])
        d, u, v = basis(d)
        ring = []
        for k in range(seg):
            a = 2 * math.pi * k / seg; w = 1 + r_.uniform(-wobble, wobble)
            ring.append(bm.verts.new(Vector(p) + (u * math.cos(a) + v * math.sin(a)) * radii[i] * w))
        rings.append(ring)
    last = n if closed else n - 1
    for j in range(last):
        A = rings[j]; B = rings[(j + 1) % n]
        for k in range(seg): bm.faces.new((A[k], A[(k + 1) % seg], B[(k + 1) % seg], B[k]))
    if caps and not closed:
        bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return C.new_obj(name, bm, role, smooth=smooth)


def log_y(x, z, y0, y1, r, seed, seg=8):
    """Weathered log along Y with tapered, chopped ends and a lighter end-grain disc."""
    n = 6; ys = [y0 + (y1 - y0) * i / (n - 1) for i in range(n)]
    rr = [r * 0.82, r * 0.97, r * 1.02, r * 1.0, r * 0.98, r * 0.84]
    rs = random.Random(seed)
    pts = [(x + rs.uniform(-0.025, 0.025), y, z + rs.uniform(-0.02, 0.02)) for y in ys]
    tube("LogY", "Bark" if seed % 3 else "WoodDark", pts, rr, seg=seg, wobble=0.05, seed=seed)
    for y, s in ((y0, -1), (y1, 1)):
        C.cylinder("End", "WoodEnd", (x, y + s * 0.005, z), r * 0.8, 0.03, axis='Y', seg=8, bevel=0)


def lashing(center, axis, R, r=0.035, seg=8, rseg=3):
    """Rope ring of radius R round `axis` at `center`."""
    d, u, v = basis(axis)
    pts = [Vector(center) + (u * math.cos(a) + v * math.sin(a)) * R for a in [2 * math.pi * i / seg for i in range(seg)]]
    tube("Lash", "Rope", pts, r, seg=rseg, closed=True, smooth=False)


def barrel(x, y, z, r=0.3, ln=0.9, role="Rust", axis='Y'):
    C.cylinder("Barrel", role, (x, y, z), r, ln, axis=axis, seg=10, bevel=0)
    for dy in (0.0,):
        C.cylinder("Hoop", "Metal", (x, y + dy, z) if axis == 'Y' else (x + dy, y, z), r + 0.012, 0.05, axis=axis, seg=10, bevel=0)


def raft():
    # lower float layer: 11 logs, bigger ones at the edges
    zlog = -0.74
    xs = [-3.62 + i * 0.724 for i in range(11)]
    for i, x in enumerate(xs):
        r = 0.42 if i in (0, 10) else 0.34 + 0.02 * ((i * 5) % 3)
        zc = zlog + (0.04 if i in (0, 10) else 0)
        ln = L - rnd.uniform(0.0, 0.7)
        off = rnd.uniform(-0.3, 0.3)
        log_y(x, zc, -ln / 2 + off, ln / 2 + off, r, i + 11)
    # transverse beams over the logs, lashed to the edge + middle logs
    ys = [-HY + 1.0 + i * 2.2 for i in range(10)]
    for j, y in enumerate(ys):
        pts = [(-HX + 0.05 + 0.1 * rnd.random(), y, -0.24), (-1.5, y + 0.02, -0.24), (1.5, y - 0.02, -0.24), (HX - 0.05 - 0.1 * rnd.random(), y, -0.24)]
        tube("Beam", "WoodDark", pts, 0.16, seg=6, wobble=0.04, seed=j)
    # lashings: rope wraps round each beam where it crosses the edge logs and the centre log (rings round the beam)
    for j, y in enumerate(ys):
        for x in ((-3.4, 3.4) if j % 2 else (-3.4, 0.0, 3.4)) if False else ((-3.4, 3.4) if j % 3 else (-3.4, 0.0, 3.4)):
            lashing((x, y + 0.0, -0.24), (1, 0, 0), 0.19, 0.03, seg=8)
    # deck boards across X, varied weathering, a few raised/missing
    y = -HY + 0.1; i = 0
    roles = ["DeadWood", "Wood", "DeadWood", "WoodDark", "Wood"]
    while y < HY - 0.1:
        w = rnd.uniform(0.24, 0.32)
        if i % 17 == 9: y += w + 0.05; i += 1; continue  # a missing board: gap to the beams below
        top = -0.004 - rnd.uniform(0, 0.012)
        ln = W - 0.3 - rnd.uniform(0, 0.35)
        sh = rnd.uniform(-0.12, 0.12)
        C.box("Board", roles[(i * 3 + i // 4) % 5], (sh, y + w / 2, top - 0.035), (ln, w - 0.025, 0.07), bevel=0)
        i += 1; y += w
    # edge fenders: two horizontal barrels per side lashed to the outer log, one upright drum each end
    for sx in (-1, 1):
        for yb, role in ((-5.5, "Rust"), (6.0, "Olive")):
            barrel(sx * (HX + 0.18), yb, -0.78, 0.3, 0.95, role)
            lashing((sx * (HX + 0.18), yb - 0.3, -0.78), (0, 1, 0), 0.33, 0.03, seg=8)
            lashing((sx * (HX + 0.18), yb + 0.3, -0.78), (0, 1, 0), 0.33, 0.03, seg=8)
    # end bumpers: stout logs across the bow and stern, lashed
    for s in (-1, 1):
        tube("Bumper", "Bark", [(-HX + 0.2, s * (HY + 0.02), -0.3), (0, s * (HY + 0.04), -0.3), (HX - 0.2, s * (HY + 0.02), -0.3)], 0.22, seg=9, wobble=0.05, seed=40 + s)
        for x in (-3.0, 0.0, 3.0): lashing((x, s * (HY + 0.03), -0.3), (1, 0, 0), 0.25, 0.035, seg=8)
    # side rails on the collider line (x = +-3.8): stout posts every 2.75 m, top rail log, two sagging ropes
    pz = [-HY + 0.6 + k * 2.75 for k in range(8)]
    pz[-1] = min(pz[-1], HY - 0.5)
    for sx in (-1, 1):
        X = sx * 3.8
        for k, y in enumerate(pz):
            h = 0.95 + (0.9 if (sx, k) in ((-1, 0), (1, 7)) else 0)
            tube("Post", "WoodDark", [(X, y, -0.2), (X + 0.01, y, h * 0.5), (X, y, h)], [0.1, 0.095, 0.085], seg=5, wobble=0.06, seed=k * 3 + sx)
            lashing((X, y, 0.86), (0, 0, 1), 0.1, 0.022, seg=7, rseg=3)
        # top rail as a long pole, dipping slightly between posts
        tube("Rail", "Wood", [(X, y, 0.9 + 0.02 * (-1) ** i) for i, y in enumerate(pz)], 0.06, seg=6, wobble=0.04, seed=77 + sx)
        for lvl in (0.5,):
            for a, b in zip(pz[:-1], pz[1:]):
                mid = (a + b) / 2
                tube("RailRope", "Rope", [(X + sx * 0.02, a, lvl), (X + sx * 0.02, mid, lvl - 0.1), (X + sx * 0.02, b, lvl)], 0.018, seg=4, smooth=False)
    # lantern masts at bow-left and stern-right posts: a boom with a hanging lantern
    for sx, y in ((-1, pz[0]), (1, pz[-1])):
        X = sx * 3.8
        tube("Mast", "WoodDark", [(X, y, 0.8), (X, y, 1.7), (X, y, 2.15)], [0.085, 0.07, 0.06], seg=7, wobble=0.05, seed=90 + sx)
        tube("Boom", "WoodDark", [(X, y, 2.1), (X - sx * 0.3, y, 2.12), (X - sx * 0.55, y, 2.05)], 0.04, seg=6)
        lx = X - sx * 0.55
        tube("Cord", "Rope", [(lx, y, 2.05), (lx, y, 1.9)], 0.012, seg=4, smooth=False)
        C.cylinder("LCap", "Metal", (lx, y, 1.87), 0.1, 0.04, seg=8, bevel=0)
        C.cylinder("LGlass", "Lamp", (lx, y, 1.74), 0.075, 0.22, seg=8, bevel=0)
        C.cylinder("LBase", "Metal", (lx, y, 1.61), 0.095, 0.03, seg=8, bevel=0)
        for a in range(4):
            ang = a * math.pi / 2 + math.pi / 4
            C.box("LBar", "Metal", (lx + math.cos(ang) * 0.08, y + math.sin(ang) * 0.08, 1.74), (0.015, 0.015, 0.24), bevel=0)
    # mooring bollards on the deck at the corners, with rope turns, and lines thrown over the sides
    for sx in (-1, 1):
        for y in (-HY + 1.8, HY - 1.8):
            X = sx * 3.1
            C.cylinder("Bollard", "WoodDark", (X, y, 0.2), 0.14, 0.44, seg=8, bevel=0)
            C.cylinder("BollardCap", "Wood", (X, y, 0.45), 0.19, 0.07, seg=8, bevel=0)
            for t in range(2): lashing((X, y, 0.12 + t * 0.07), (0, 0, 1), 0.155, 0.026, seg=8, rseg=3)
            tube("Mooring", "Rope", [(X + 0.12, y, 0.2), (X + sx * 0.4, y + 0.3, 0.1), (X + sx * 0.9, y + 0.55, -0.1), (X + sx * 1.3, y + 0.8, -0.55), (X + sx * 1.4, y + 1.0, -1.0)], 0.04, seg=5, smooth=False)
    # a coiled rope and a punt pole rack on deck, plus a couple of moss/algae patches at the waterline
    coil = [(math.cos(a) * 0.32 + 2.2, math.sin(a) * 0.32 + HY - 3.2, 0.03 + a * 0.012) for a in [t * 0.4 for t in range(0, 16)]]
    tube("Coil", "Rope", coil[:10], 0.05, seg=4, smooth=False)
    for k in range(2):
        C.blob("Moss", "Moss", (rnd.choice(xs), rnd.uniform(-HY + 2, HY - 2), -1.0), (0.3, 0.9, 0.12), seed=k, detail=1, noise=0.12)
    return C.join_all("raft")


def run():
    C.reset(); o = raft(); o.name = "Own_Raft"
    bpy.context.view_layer.update(); r = C.report(o); print("ASSET", r)
    C.export_fbx(f"{C.root()}/Assets/_Project/Art/Own/Raft/Own_Raft.fbx")
    C.render_sheet(f"{C.root()}/Logs/blender/Raft/Own_Raft.png", res=420, target=(0, 0, 0), dist=26)


if __name__ == "__main__":
    run()
