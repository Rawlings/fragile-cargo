"""Track-verge props (family 'Verge'): fallen mossy logs with root plates + bracket fungi + bromeliads, vine-draped dead snags (hanging vines), termite mounds, ground bromeliads.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_verge.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "props_riverbank.py")).read().split("_ground = C.ground")[0]
exec(compile(_src, "props_riverbank_helpers", "exec"))


def shelf(b, role, c, r, az, n=7):
    """Bracket fungus: half-disc shelf sticking out of a trunk, facing az, thin."""
    bm = b.get(role); ctr = bm.verts.new(c); dv = Vector((math.cos(az), math.sin(az), 0)); sd = Vector((-math.sin(az), math.cos(az), 0)); ring_t = []; ring_b = []
    for k in range(n + 1):
        a = -math.pi / 2 + k * math.pi / n; p = Vector(c) + dv * math.cos(a) * r + sd * math.sin(a) * r * 1.25
        ring_t.append(bm.verts.new(p + Vector((0, 0, 0.025)))); ring_b.append(bm.verts.new(p - Vector((0, 0, 0.02))))
    cb = bm.verts.new(Vector(c) - Vector((0, 0, 0.02)))
    for k in range(n):
        bm.faces.new((ctr, ring_t[k + 1], ring_t[k])); bm.faces.new((cb, ring_b[k], ring_b[k + 1])); bm.faces.new((ring_t[k], ring_t[k + 1], ring_b[k + 1], ring_b[k]))


def rosette_at(b, rnd, c, n, ln, role="Leaf"):
    for i in range(n):
        a = i * 2.39996 + rnd.uniform(-.1, .1); ring = i / n
        blade(b, role, c, a, 0.3 + 0.9 * (1 - ring), 0.25 + 0.3 * ring, ln * rnd.uniform(.7, 1.0) * (0.7 + 0.5 * ring), 0.1, 0.015, 2, 0.8)


def fallenlog(seed, L, r, bromeliads):
    def f():
        rnd = random.Random(seed); b = B()
        pts = [Vector((-L / 2 + L * t / 5, math.sin(t * 1.1 + seed) * .1, r * 0.95 + math.sin(t * .8) * .04)) for t in range(6)]
        tube(b, "Bark", pts, [r * 1.15, r * 1.02, r, r * .97, r * .9, r * .8], seg=7, rnd=rnd, wob=.04)
        # root plate at the butt end: a standing flattened lump with splayed roots
        lump(b, "Bark", (-L / 2 - .12, 0, r * 1.3), (.2, r * 1.9, r * 1.7), seed + 3, noise=.1, seg=7, rings=4, floor=0.0)
        for k in range(4):
            a = -0.9 + k * 0.6; s = Vector((-L / 2 - .15, math.sin(a) * r * .8, r * 1.2 + math.cos(a) * r * .9))
            e = s + Vector((-.45, math.sin(a) * .5, math.cos(a) * .55))
            tube(b, "Bark", [s, (s + e) / 2 + Vector((0, 0, .04)), e], [.1, .065, .025], seg=5)
        for k in range(3):   # moss mats along the top
            x = -L * .25 + k * L * .28 + rnd.uniform(-.2, .2)
            lump(b, "Moss", (x, 0, r * 1.75), (L * .11, r * .75, r * .32), seed + 10 + k, noise=.1, seg=6, rings=3, floor=r * 1.4)
        # bracket fungi up the side, a stub branch
        for k in range(3):
            shelf(b, "Fungus", (rnd.uniform(-L * .3, L * .35), r * .95, r * rnd.uniform(1.0, 1.4)), r * rnd.uniform(.28, .4), 1.4 + rnd.uniform(-.3, .3))
        if bromeliads:
            rosette_at(b, rnd, Vector((L * .12, 0, r * 1.95)), 7, .5)
            rosette_at(b, rnd, Vector((-L * .2, .05, r * 1.9)), 5, .38)
        tube(b, "Bark", [Vector((L * .3, 0, r * 1.7)), Vector((L * .33, .1, r * 1.7 + .35)), Vector((L * .4, .2, r * 1.7 + .6))], [.1, .06, .025], seg=5)
        return b.finish("x")
    return f


def snag(seed, height, nvine):
    """Vine-draped dead snag: crooked trunk, a side limb with leafy tufts, hanging vines (thin ribbons, visual only) and one wrapping vine. Base at origin."""
    def f():
        rnd = random.Random(seed); b = B(); pts = []
        for t in range(6):
            u = t / 5; pts.append(Vector((math.sin(u * 2.2 + seed) * .22, math.cos(u * 1.7 + seed) * .12, height * u)))
        tube(b, "Bark", pts, [0.2, 0.17, 0.14, 0.11, 0.085, 0.05], seg=6, rnd=rnd, wob=.05)
        for k in range(3):
            a = k * 2.1 + .4; tube(b, "Bark", [Vector((0, 0, .3)), Vector((math.cos(a) * .35, math.sin(a) * .35, .16)), Vector((math.cos(a) * .7, math.sin(a) * .7, -.04))], [.12, .08, .03], seg=5)
        lump(b, "Moss", (0, 0, .5), (.28, .28, .4), seed + 1, noise=.12, seg=6, rings=3, floor=.15)
        base = pts[3]; dv = Vector((math.cos(seed), math.sin(seed), 0)).normalized()
        limb = [base, base + dv * .8 + Vector((0, 0, .25)), base + dv * 1.6 + Vector((0, 0, .22)), base + dv * 2.3 + Vector((0, 0, .1))]
        tube(b, "Bark", limb, [.075, .06, .045, .025], seg=5)
        for q in (limb[2], limb[3]):
            for k in range(2): blade(b, "Leaf", q, rnd.uniform(0, 6.28), rnd.uniform(.9, 1.3), rnd.uniform(.4, .8), rnd.uniform(.5, .8), 0.26, 0.015, 2, 0.55)
        for i in range(nvine):
            q = limb[1 + i % 3] + dv * rnd.uniform(0, .5) + Vector((rnd.uniform(-.1, .1), rnd.uniform(-.1, .1), -.03)); ln = min(rnd.uniform(1.4, 2.8), q.z - .15)
            blade(b, "Leaf", q, rnd.uniform(0, 6.28), 3.08, rnd.uniform(-.15, .2), ln, 0.07, 0.025, 4, 0.35)
            for k in range(2):
                blade(b, "Leaf", q + Vector((0, 0, -ln * rnd.uniform(.3, .8))), rnd.uniform(0, 6.28), 1.9, .6, .22, .12, .01, 1, .3)
        hel = []
        for k in range(13):
            u = k / 12; c = pts[min(int(u * 4.6) + 0, 4)] + (pts[min(int(u * 4.6) + 1, 5)] - pts[min(int(u * 4.6), 4)]) * ((u * 4.6) % 1); rr = 0.16 - .09 * u + .03
            hel.append(c + Vector((math.cos(u * 14) * rr, math.sin(u * 14) * rr, 0)))
        tube(b, "Leaf", hel, [.028] * 13, seg=4, cap=False)
        return b.finish("x")
    return f


def termite(seed):
    """ROCKS1: a real termite mound: one dense displaced surface (fluted buttresses, weathered pits, crusty noise), a main tower plus two satellite cones, world-scale UVs for the clay photo."""
    def f():
        from mathutils import noise as mn
        rnd = random.Random(seed); b = B(); bm = b.get("Clay")
        off = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), rnd.uniform(0, 50)))
        def mound(cx, cy, h, rb, flutes, ph):
            tmp = bmesh.new(); bmesh.ops.create_icosphere(tmp, subdivisions=4, radius=1.0)
            for v in tmp.verts:
                x, y, z = v.co
                if z < -0.05: z = -0.05
                u = max(z, 0.0)                                   # 0 base .. 1 tip
                ang = math.atan2(y, x)
                prof = (1.0 - u ** 2.4) ** 0.6 * (1 + 0.25 * u)          # cathedral spire: wide skirt, slim shoulder
                flute = 1 + (0.20 * math.sin(ang * flutes + ph) + 0.08 * math.sin(ang * (flutes * 2 + 1) + 2 * ph)) * (0.3 + 0.7 * (1 - u))
                n = mn.noise((v.co + off) * 3.2) * 0.07 + mn.noise((v.co + off) * 11.0) * 0.022 + mn.noise((v.co + off) * 30.0) * 0.007
                r = rb * prof * flute * (1 + n * 2.2)
                v.co = Vector((cx + math.cos(ang) * math.hypot(x, y) * r, cy + math.sin(ang) * math.hypot(x, y) * r, u * h * (1 + n * 1.2) - 0.06))
            m = {v: bm.verts.new(v.co) for v in tmp.verts}
            for fc in tmp.faces:
                try: bm.faces.new([m[v] for v in fc.verts]).smooth = True
                except ValueError: pass
            tmp.free()
        mound(0, 0, 1.15, .52, 7, 0.3); mound(.50, .22, .95, .36, 5, 1.7); mound(-.38, .30, .78, .33, 6, 2.6); mound(.08, -.42, .5, .27, 5, 0.9)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        uv = bm.loops.layers.uv.verify()
        for fc in bm.faces:
            nrm = fc.normal; ax = max(range(3), key=lambda k: abs(nrm[k]))
            for l in fc.loops:
                c = l.vert.co; uu, vv = (c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y)
                l[uv].uv = (uu / 1.6, vv / 1.6)
        lump(b, "Moss", (0, 0, .1), (.65, .6, .1), seed, noise=.1, seg=6, rings=2, floor=0.0)
        return b.finish("x")
    return f


def bromeliad(seed, n, ln):
    def f():
        rnd = random.Random(seed); b = B(); rosette_at(b, rnd, Vector((0, 0, .06)), n, ln)
        for k in range(3): blade(b, "Flower", (0, 0, .08), k * 2.1, .25, .3, ln * .7, .07, .015, 2, .5)
        return b.finish("x")
    return f


if __name__ == "__main__":
    _ground = C.ground
    def _gk(o):
        if o.name.startswith("Own_Env_Snag"):
            bpy.context.view_layer.update(); lo = min((o.matrix_world @ v.co).z for v in o.data.vertices); o.location.z -= lo; bpy.context.view_layer.update(); bpy.ops.object.transform_apply(location=True)
        else: _ground(o)
    C.ground = _gk
    C.run_assets({
        "Own_Env_FallenLog_01": fallenlog(61, 5.2, .42, True),
        "Own_Env_FallenLog_02": fallenlog(62, 3.8, .32, False),
        "Own_Env_Snag_01": snag(63, 4.2, 5),
        "Own_Env_Snag_02": snag(64, 3.4, 4),
        "Own_Env_Termite_01": termite(65),
        "Own_Env_Bromeliad_01": bromeliad(66, 12, .55),
        "Own_Env_Bromeliad_02": bromeliad(67, 9, .42),
    }, "Verge")
