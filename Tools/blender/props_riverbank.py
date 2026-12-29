"""River/creek edge props (family 'Riverbank'): cattail clumps, lily-pad patches, driftwood piles, half-sunk log, leaning bank trees with hanging vines, arching bank roots.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_riverbank.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "props_plants.py")).read().split("C.run_assets(")[0]
exec(compile(_src, "props_plants_helpers", "exec"))


def tube(b, role, pts, radii, seg=6, cap=True, wob=0.0, rnd=None):
    """Tapered tube along a polyline (Vector list); radii per point. Rings are connected, ends capped."""
    bm = b.get(role); rings = []; up = Vector((0, 0, 1))
    for i, p in enumerate(pts):
        p = Vector(p); t = (Vector(pts[min(i + 1, len(pts) - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        a = t.cross(up)
        if a.length < 0.1: a = t.cross(Vector((1, 0, 0)))
        a.normalize(); c = t.cross(a).normalized(); ring = []
        for k in range(seg):
            ang = k * 2 * math.pi / seg; r = radii[i] * (1 + (rnd.uniform(-wob, wob) if rnd else 0))
            ring.append(bm.verts.new(p + (a * math.cos(ang) + c * math.sin(ang)) * r))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(seg): bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k]))
    if cap:
        bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])


def disc(b, role, c, r, notch_az, notch=0.5, n=11, lift=0.03):
    """Double-sided lily pad: fan with a wedge notch, rim lifted a touch."""
    bm = b.get(role); top = bm.verts.new((c[0], c[1], c[2] + lift)); bot = bm.verts.new((c[0], c[1], c[2] + lift - 0.012)); ring_t = []; ring_b = []
    for k in range(n + 1):
        ang = notch_az + notch * 0.5 + k * (2 * math.pi - notch) / n; p = (c[0] + math.cos(ang) * r, c[1] + math.sin(ang) * r, c[2] + 0.004)
        ring_t.append(bm.verts.new(p)); ring_b.append(bm.verts.new((p[0], p[1], p[2] - 0.012)))
    for k in range(n):
        bm.faces.new((top, ring_t[k], ring_t[k + 1])); bm.faces.new((bot, ring_b[k + 1], ring_b[k]))


def cattail(seed, nstem, nblade):
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(nblade):
            a = i * 2.39996 + rnd.uniform(-.3, .3); d = rnd.uniform(0.0, 0.16)
            blade(b, "Grass", (math.cos(a) * d, math.sin(a) * d, 0), a, rnd.uniform(.05, .28), rnd.uniform(.3, .6), rnd.uniform(1.0, 1.7), 0.06, 0.012, 3, 0.85)
        for i in range(nstem):
            a = i * 2.2 + 0.5 + rnd.uniform(-.3, .3); d = rnd.uniform(0.02, 0.14); h = rnd.uniform(1.35, 1.95); lean = rnd.uniform(.03, .18)
            base = Vector((math.cos(a) * d, math.sin(a) * d, 0)); dirv = Vector((math.cos(a), math.sin(a), 0))
            pts = [base + dirv * (lean * h * t * t) + Vector((0, 0, h * t)) for t in (0, .35, .7, 1.0)]
            tube(b, "Grass", pts, [0.014, 0.012, 0.01, 0.008], seg=4)
            hd0 = pts[2] + (pts[3] - pts[2]) * 0.25
            tube(b, "Bark", [hd0, pts[3]], [0.036, 0.034], seg=6, rnd=rnd, wob=.05)
            tube(b, "Grass", [pts[3], pts[3] + (pts[3] - pts[2]).normalized() * 0.16], [0.008, 0.002], seg=3, cap=False)
        return b.finish("x")
    return f


def lilypads(seed, n, spread, flowers):
    def f():
        rnd = random.Random(seed); b = B(); placed = []
        for i in range(n):
            for _ in range(20):
                p = (rnd.uniform(-spread, spread) * 1.2, rnd.uniform(-spread, spread) * 0.8); r = rnd.uniform(0.17, 0.34)
                if all((p[0] - q[0]) ** 2 + (p[1] - q[1]) ** 2 > (r + q[2]) ** 2 * 0.9 for q in placed): break
            placed.append((p[0], p[1], r)); disc(b, "Leaf", (p[0], p[1], 0), r, rnd.uniform(0, 6.28), rnd.uniform(.25, .6))
        for i in range(flowers):
            q = placed[(i * 3 + 1) % len(placed)]
            for k in range(6):
                blade(b, "Flower", (q[0], q[1], 0.03), k * 1.047, 0.9, 0.5, 0.11, 0.045, 0.01, 2, 0.5)
        return b.finish("x")
    return f


def driftwood(seed, n):
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(n):
            L = rnd.uniform(1.2, 2.5); r = rnd.uniform(0.06, 0.15); az = rnd.uniform(0, math.pi) + (i * 0.7); tilt = rnd.uniform(0, .32)
            c = Vector((rnd.uniform(-.45, .45), rnd.uniform(-.35, .35), r + 0.12 * (i % 3) * (1 if i > 1 else 0)))
            d = Vector((math.cos(az) * math.cos(tilt), math.sin(az) * math.cos(tilt), math.sin(tilt)))
            pts = [c - d * L * .5, c - d * L * .15 + Vector((0, 0, r * .15)), c + d * L * .2, c + d * L * .5]
            tube(b, "Wood", pts, [r * 1.15, r, r * .95, r * .75], seg=6, rnd=rnd, wob=.08)
            if rnd.random() < .7:
                s = c + d * L * rnd.uniform(-.1, .3); e = s + Vector((math.cos(az + 1.1), math.sin(az + 1.1), rnd.uniform(.35, .8))) * rnd.uniform(.35, .6)
                tube(b, "Wood", [s, (s + e) / 2 + Vector((0, 0, .05)), e], [r * .45, r * .32, r * .15], seg=5)
        return b.finish("x")
    return f


def sunklog(seed, L, r):
    def f():
        rnd = random.Random(seed); b = B()
        pts = [Vector((-L / 2 + L * t / 5, math.sin(t * 1.2) * .08, r + math.sin(t * .9) * .05)) for t in range(6)]
        tube(b, "Bark", pts, [r * 1.25, r * 1.1, r, r * .98, r * .95, r * .85], seg=7, rnd=rnd, wob=.05)
        for k in range(3):   # root flare at the butt end
            a = -0.9 + k * 0.9; s = pts[0]
            tube(b, "Bark", [s + Vector((.1, 0, 0)), s + Vector((-.25, math.sin(a) * .3, -.02)), s + Vector((-.55, math.sin(a) * .65, -.12))], [r * .7, r * .4, r * .12], seg=5)
        lump(b, "Moss", (rnd.uniform(-.3, .3), 0, r * 1.7), (L * .28, r * .7, r * .4), seed + 5, noise=.12, seg=6, rings=3, floor=r * 1.3)
        lump(b, "Moss", (L * .3, 0, r * 1.65), (L * .12, r * .6, r * .32), seed + 6, noise=.12, seg=6, rings=3, floor=r * 1.3)
        for k in range(2):
            x = -L * .15 + k * L * .35; tube(b, "Bark", [Vector((x, 0, r * 1.5)), Vector((x + .05, .02, r * 1.5 + .22)), Vector((x + .15, .05, r * 1.5 + .42))], [.07, .05, .025], seg=5)
        return b.finish("x")
    return f


def leanbank(seed, reach, nleaf, nvine):
    """Leaning bank tree: trunk grows out over the water (+Y), leaf clusters at the end, vines dangling from the limb. Base sits on the bank."""
    def f():
        rnd = random.Random(seed); b = B(); p = Vector((0, 0, -0.1)); pts = [p.copy()]; n = 7
        for i in range(n):
            th = 0.35 + 0.95 * (i / (n - 1)) ** 1.3; step = reach / n * 1.15
            p = p + Vector((rnd.uniform(-.03, .03), math.sin(th) * step, math.cos(th) * step)); pts.append(p.copy())
        tube(b, "Bark", pts, [0.2 - 0.14 * (i / n) for i in range(n + 1)], seg=6, rnd=rnd, wob=.05)
        for k in range(3):   # buttress roots
            a = 2.1 + k * 1.3 + rnd.uniform(-.2, .2)
            tube(b, "Bark", [Vector((0, 0, .25)), Vector((math.cos(a) * .35, math.sin(a) * .35, .12)), Vector((math.cos(a) * .7, math.sin(a) * .7, -.08))], [.11, .07, .03], seg=5)
        for i in range(nleaf):
            q = pts[2 + (i * 5) // nleaf % (n - 1)] if i % 3 else pts[-1]; a = rnd.uniform(0, 6.28)
            blade(b, "Leaf", q + Vector((0, 0, .05)), a, rnd.uniform(.8, 1.3), rnd.uniform(.5, .9), rnd.uniform(.7, 1.1), 0.44, 0.02, 2, 0.6)
        for i in range(nvine):
            q = pts[3 + i % (n - 2)] + Vector((rnd.uniform(-.08, .08), rnd.uniform(-.08, .08), -.04)); ln = rnd.uniform(1.0, min(2.4, q.z + .3))
            blade(b, "Leaf", q, rnd.uniform(0, 6.28), 3.05, rnd.uniform(-.2, .25), ln, 0.05, 0.02, 4, 0.5)
        return b.finish("x")
    return f


def bankroots(seed, nroot, rad):
    def f():
        rnd = random.Random(seed); b = B()
        lump(b, "Bark", (0, 0, .2), (.42, .42, .32), seed, noise=.12, seg=7, rings=3, floor=0.02)
        for i in range(nroot):
            a = i * 2 * math.pi / nroot + rnd.uniform(-.3, .3); R = rad * rnd.uniform(.8, 1.15); h = rnd.uniform(.26, .4); dv = Vector((math.cos(a), math.sin(a), 0))
            pts = [dv * .08 + Vector((0, 0, .3)), dv * R * .3 + Vector((0, 0, h)), dv * R * .65 + Vector((0, 0, h * .55)), dv * R + Vector((0, 0, 0.02))]
            tube(b, "Bark", pts, [.2, .15, .1, .05], seg=5, rnd=rnd, wob=.06)
        lump(b, "Moss", (0, 0, .42), (.42, .42, .14), seed + 1, noise=.1, seg=6, rings=2, floor=.3)
        return b.finish("x")
    return f


_ground = C.ground
def _ground_keep_base(o):
    """Bank trees keep their trunk base at the origin (only drop to z=0); everything else is centred."""
    if o.name.startswith("Own_Env_BankLean"):
        bpy.context.view_layer.update(); lo = min((o.matrix_world @ v.co).z for v in o.data.vertices); o.location.z -= lo; bpy.context.view_layer.update(); bpy.ops.object.transform_apply(location=True)
    else: _ground(o)
C.ground = _ground_keep_base

if __name__ == "__main__":
    C.run_assets({
        "Own_Env_Cattail_01": cattail(41, 4, 9),
        "Own_Env_Cattail_02": cattail(42, 3, 7),
        "Own_Env_LilyPads_01": lilypads(43, 7, 0.9, 2),
        "Own_Env_LilyPads_02": lilypads(44, 5, 0.7, 1),
        "Own_Env_Driftwood_01": driftwood(45, 6),
        "Own_Env_Driftwood_02": driftwood(46, 4),
        "Own_Env_SunkLog_01": sunklog(47, 3.4, 0.3),
        "Own_Env_SunkLog_02": sunklog(48, 2.4, 0.22),
        "Own_Env_BankLean_01": leanbank(49, 3.4, 22, 4),
        "Own_Env_BankLean_02": leanbank(50, 2.6, 17, 3),
        "Own_Env_BankRoots_01": bankroots(51, 4, 1.0),
    }, "Riverbank")
