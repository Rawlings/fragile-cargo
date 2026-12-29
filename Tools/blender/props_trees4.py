"""Branching rainforest trees v4 (Own_Env_Br*): recursive pipe-model trees. ONE continuous leader (trunk -> top, tapering to a closed point, never a cut stub),
primary limbs fork off it with sunk-in bases, secondaries and twigs recurse, every branch is a swept tube that tapers to a closed apex.
Buttress flutes are a smooth lobe modulation of the leader's own rings (fading to a perfectly round section; no separate stump).
Leaf sprigs (scanned pachira atlas, alpha-cut) ONLY on terminal twigs, few and small so limbs show through. Bright vertex-colour AO (no dark wedges).
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_trees4.py [-- Name ...]   FC_PREVIEW=1 -> before/after turntable sheets in Logs/blender/Br4"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy
import numpy as np
from mathutils import Vector
import props_trees3 as T3

OUT = T3.OUT


def cat(pts, n_sub=3):
    """Catmull-Rom subdivide a polyline (smooth limbs)."""
    if len(pts) < 3: return pts
    P = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]; out = []
    for i in range(1, len(P) - 2):
        for s in range(n_sub):
            t = s / n_sub; t2 = t * t; t3 = t2 * t
            out.append(.5 * ((2 * P[i]) + (-P[i - 1] + P[i + 1]) * t + (2 * P[i - 1] - 5 * P[i] + 4 * P[i + 1] - P[i + 2]) * t2 + (-P[i - 1] + 3 * P[i] - 3 * P[i + 1] + P[i + 2]) * t3))
    out.append(pts[-1]); return out


class Br:
    """A grown branch: polyline + radius function."""
    def __init__(s, pts, r0, level, tipk=1.0, rexp=.8):
        s.pts = pts; s.r0 = r0; s.level = level; s.rexp = rexp; s.cum = [0.0]
        for i in range(1, len(pts)): s.cum.append(s.cum[-1] + (pts[i] - pts[i - 1]).length)
        s.L = max(s.cum[-1], 1e-4); s.kids = []
    def r(s, t): return max(.004, s.r0 * (1 - min(t, 1.0)) ** s.rexp)
    def at(s, t):
        d = t * s.L
        for i in range(1, len(s.pts)):
            if s.cum[i] >= d:
                f = (d - s.cum[i - 1]) / max(s.cum[i] - s.cum[i - 1], 1e-6); return s.pts[i - 1].lerp(s.pts[i], f), (s.pts[i] - s.pts[i - 1]).normalized()
        return s.pts[-1], (s.pts[-1] - s.pts[-2]).normalized()


def frame(t):
    ref = Vector((0, 0, 1)) if abs(t.z) < .9 else Vector((1, 0, 0)); u = ref.cross(t).normalized(); return u, t.cross(u).normalized()


def segs_for(r, lo=3):
    return 10 if r > .35 else 8 if r > .14 else 6 if r > .06 else 4 if r > .028 else 3


def mossf(br, z):
    """Vertex-colour b = moss amount (VegLit): damp green on the buttress/roots and lower trunk, fading out by ~5 m, a trace on the sheltered limbs."""
    if br.level == 9: return .75
    if br.level == 0: return max(0.0, min(1.0, 1.0 - z / 5.0)) * .65
    return .1 if br.level == 1 else 0.0


class World:
    def __init__(s, seed): s.rnd = random.Random(seed); s.b = T3.Builder(); s.all = []; s.tips = []

    def sweep(s, br, seg=None, lobes=None, ao=(.8, .95), v0=0.0):
        """Swept tube along br with ring topology shared (smooth), closed apex at the end. lobes(a, z)->radius multiplier."""
        b = s.b.bark; pts = br.pts; n = len(pts); seg = seg or segs_for(br.r0)
        rings = []; u0 = None; tdir = (pts[1] - pts[0]).normalized(); u, w = frame(tdir)
        for i in range(n):
            t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
            u = (u - t * u.dot(t)); u = u.normalized() if u.length > 1e-4 else frame(t)[0]; w = t.cross(u).normalized()   # parallel transport
            r = br.r(br.cum[i] / br.L); row = []
            for k in range(seg):
                a = k / seg * 2 * math.pi; m = lobes(a, pts[i].z) if lobes else 1.0
                row.append(b.verts.new(pts[i] + (u * math.cos(a) + w * math.sin(a)) * r * m))
            rings.append(row)
        apex = b.verts.new(pts[-1] + tdir * br.r(1) * 1.5 + (pts[-1] - pts[-2]).normalized() * 0.01)
        vv = [v0]
        for i in range(1, n): vv.append(vv[-1] + (pts[i] - pts[i - 1]).length / 1.6)
        for i in range(n - 1):
            for k in range(seg):
                k2 = (k + 1) % seg
                f = b.faces.new((rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k])); f.smooth = True
                a0 = ao[0] + (ao[1] - ao[0]) * br.cum[i] / br.L; a1 = ao[0] + (ao[1] - ao[0]) * br.cum[i + 1] / br.L
                for lp, (uu, vq, aa) in zip(f.loops, ((k / seg * 2, vv[i], a0), ((k + 1) / seg * 2, vv[i], a0), ((k + 1) / seg * 2, vv[i + 1], a1), (k / seg * 2, vv[i + 1], a1))):
                    lp[s.b.buv].uv = (uu, vq); lp[s.b.bcol] = (aa, .5, mossf(br, pts[i if vq == vv[i] else i + 1].z), 1)
        for k in range(seg):   # closed apex fan
            f = b.faces.new((rings[-1][k], rings[-1][(k + 1) % seg], apex)); f.smooth = True
            for lp in f.loops: lp[s.b.buv].uv = (0, vv[-1]); lp[s.b.bcol] = (ao[1], .5, 0, 1)
        return vv[-1]

    def path(s, start, d, L, step, jit, tr0, tr1, nsub=2):
        """Wandering path; tropism blends tr0 -> tr1 along its length (+ up, - droop)."""
        rnd = s.rnd; pts = [start]; n = max(3, int(L / step)); d = d.normalized(); p = start
        for i in range(n):
            f = i / max(n - 1, 1)
            d = (d + (Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))) * jit + Vector((0, 0, tr0 + (tr1 - tr0) * f)) ) * 1.0).normalized()
            p = p + d * (L / n); pts.append(p)
        return cat(pts, nsub) if nsub > 1 else pts

    def child_dir(s, par_d, ang, rise):
        u, w = frame(par_d); ph = s.rnd.uniform(0, 6.283); side = u * math.cos(ph) + w * math.sin(ph); a = math.radians(ang)
        d = par_d * math.cos(a) + side * math.sin(a); d.z += rise; return d.normalized()


def grow(W, par, level, cfgs, leaf):
    """Spawn children of `par` per cfgs[level] and recurse; record twig tips for leaves."""
    if level >= len(cfgs):
        W.tips.append((par, 3)); return
    c = cfgs[level]; rnd = W.rnd; n = rnd.randint(*c["n"])
    ts = sorted(rnd.uniform(*c["t"]) for _ in range(n)) if not c.get("even") else [c["t"][0] + (c["t"][1] - c["t"][0]) * (i + rnd.uniform(-.2, .2) * .5) / max(n - 1, 1) for i in range(n)]
    az = rnd.uniform(0, 6.28)
    if not par.kids and level >= 2: pass
    for i, t in enumerate(ts):
        t = min(max(t, .02), .98); p, d = par.at(t); rp = par.r(t)
        L = par.L * rnd.uniform(*c["len"]) * (1 - .35 * t) if not c.get("abs") else rnd.uniform(*c["len"])
        if level == 1:   # primary limbs: golden-angle azimuth around the leader
            az += 2.4; ang = rnd.uniform(*c["ang"]); out = Vector((math.cos(az), math.sin(az), 0)); a = math.radians(ang)
            cd = (out * math.sin(a) + Vector((0, 0, 1)) * math.cos(a)).normalized()
        else:
            cd = W.child_dir(d, rnd.uniform(*c["ang"]), c.get("rise", .1))
        r0 = min(rp * c["rr"] * rnd.uniform(.85, 1.1), rp * .85); r0 = max(r0, .008)
        start = p - cd * r0 * 1.2   # base sunk into the parent: no visible join gap
        pts = W.path(start, cd, L + r0 * 1.2, c["step"], c["jit"], c["tr"][0], c["tr"][1], 1 if level >= 3 else 2); ch = Br(pts, r0, level, rexp=c.get("rexp", .75)); par.kids.append(ch)
        W.all.append(ch); grow(W, ch, level + 1, cfgs, leaf)
    if not ts: W.tips.append((par, 1))


def leaves(W, P, zmin, zmax):
    """Sprigs: tips of every branch (incl. leader + limbs: nothing ends bare) plus points along the outer parts of 2nd/3rd order branches."""
    rnd = W.rnd; size, ncard = P["leaf"]; B = W.b; dens = P.get("dens", 1.0); hb = [.5]
    rmax = max(1.0, max(math.hypot(p.x, p.y) for br in W.all if br.level != 9 for p in br.pts))
    def put(pos, d, ao_base, k, sz):
        hz = (pos.z - zmin) / max(zmax - zmin, 1e-3); rr = min(1.0, math.hypot(pos.x, pos.y) / rmax)
        # canopy AO: sprigs low in the crown and near the trunk axis sit in shade (dark), the sunlit outer top stays bright
        ao = max(.34, min(1.0, ao_base - .22 + .40 * hz + .26 * rr + rnd.uniform(-.1, .1)))
        # per-sprig hue bias (VegLit g: .5 neutral, <.5 blue-green, >.5 olive/dry): clusters of a branch share a tendency, occasional dry sprig
        hue = max(.05, min(1.0, hb[0] + rnd.gauss(0, .12) + (.35 if rnd.random() < .04 else 0)))
        for c in range(k):
            n = (Vector((rnd.uniform(-.6, .6), rnd.uniform(-.6, .6), 1.0)) * .9 + d * .5).normalized()
            t = n.cross(Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-.3, .3))))
            if t.length < .1: t = n.cross(Vector((1, 0, 0)))
            B.card(pos + d * sz * .04, n, t.normalized(), sz * rnd.uniform(.75, 1.2), rnd.randrange(3), ao, P.get("bend", .2), hue=hue)
    for br in W.all:
        if br.level == 9: continue
        hb[0] = .5 + rnd.uniform(-.18, .22)   # per-limb tendency
        L = len(br.pts)
        if L < 3: continue
        tip = br.pts[-1]; d = (br.pts[-1] - br.pts[-3]).normalized()
        if br.level <= 1: put(tip, d, .55, 4 if br.level == 0 else 3, size * 1.1)   # cluster swallows the apex
        else: put(tip, d, .5, ncard + 1, size)
        if br.level >= 2:
            for f in ((.45, .7, .88) if br.level == 2 else (.55, .8)):
                if rnd.random() < dens:
                    q, dq = br.at(f); put(q, dq, .5, 1, size * .9)


def leader(W, P):
    """Trunk: ONE leader from below ground to the crown apex. Buttress flutes fade smoothly to a round section; limbs attach along the upper part."""
    rnd = W.rnd; H = P["H"]; fn, fh, fl = P["fin"]
    pts = [Vector((0, 0, -.4))]; z = -.4; sw = P["sway"]; ph = rnd.uniform(0, 6)
    while z < H:
        z += min(1.3, max(.3, .3 + z * .1)); f = z / H
        pts.append(Vector((sw[0] * math.sin(f * 3.0 + ph) * f, sw[1] * math.sin(f * 2.3 + 1 + ph) * f, z)))
    br = Br(cat(pts, 2), P["r0"], 0, rexp=P["lexp"]); W.all.append(br)
    fa = [i * 2 * math.pi / max(fn, 1) + rnd.uniform(-.3, .3) for i in range(fn)]; flen = [rnd.uniform(.75, 1.25) for _ in range(fn)]; fib = [rnd.uniform(0, 6.28) for _ in range(2)]
    def lobes(a, z):
        m = 1.0; dec = math.exp(-max(z, 0) / fh) if fh > 0 else 0
        for q, l in zip(fa, flen):
            da = (a - q + math.pi) % (2 * math.pi) - math.pi; m += math.exp(-(da / .36) ** 2) * (dec if z > 0 else 1.0) * fl * l * (1.35 if z < 0 else 1)
        return m * (1 + .03 * math.sin(a * 9 + fib[0] + z * .6) * min(1, z / 1.5 + .2))
    W.sweep(br, seg=P["seg"], lobes=lobes if fn else None, ao=(.8, .98))
    return br


def surface_roots(W, P):
    rnd = W.rnd; r = P["r0"]; n = P["roots"]; fn, fh, fl = P["fin"]
    for i in range(n):
        a = i * 2 * math.pi / n + rnd.uniform(-.4, .4); ln = r * (1 + fl * .6) * rnd.uniform(.9, 1.5)
        base = r * (1 + fl * .5)
        pts = [Vector((math.cos(a) * (base * .8 + ln * f), math.sin(a) * (base * .8 + ln * f), r * .5 * (1 - f) ** 1.4 - .05 - f * .3)) for f in (0, .3, .6, 1)]
        W.sweep(Br(cat(pts, 3), r * .42, 9, rexp=.55), seg=7, ao=(.7, .85))


def build_species(P, seed):
    def run():
        W = World(seed); lead = leader(W, P); surface_roots(W, P) if P["roots"] else None
        grow(W, lead, 1, P["cfg"], P); W.tips.append((lead, 3))
        for br in list(W.all):
            if br.level in (0, 9): continue
            W.sweep(br, ao=(.62, .9))
        zs = [p.z for br in W.all for p in br.pts]; leaves(W, P, min(zs), max(zs))
        if P.get("extra"): P["extra"](W, P)
        print("TRIS bark", len(W.b.bark.faces) * 2, "leaf", len(W.b.leaf.faces) * 2)
        return W.b.finish("tree")
    return run


def cfg_tree(nl, ll, la, trl, l2n=(6, 9), l2len=(.5, .7), l2ang=(40, 62), l3n=(4, 6), l3len=(.32, .5), l3ang=(35, 60), tlo=.5, thi=.88, rr1=.7):
    return [None,
            dict(n=nl, t=(tlo, thi), ang=la, len=ll, rr=rr1, step=1.0, jit=.16, tr=trl, rexp=.7, even=True),
            dict(n=l2n, t=(.28, .92), ang=l2ang, len=l2len, rr=.62, step=.8, jit=.2, tr=(.08, -.12), rise=.15, rexp=.8),
            dict(n=l3n, t=(.3, .95), ang=l3ang, len=l3len, rr=.6, step=.5, jit=.25, tr=(.05, -.15), rise=.1, rexp=.9),
            ]


def vine_extra(W, P):
    rnd = W.rnd; B = W.b; cand = [br for br, c in W.tips if br.level >= 3]; rnd.shuffle(cand)
    for br in cand[:P["vines"]]:
        p = br.pts[-1]; ln = rnd.uniform(3.5, 7); pts = [p + Vector((math.sin(j * 1.7) * .3, math.cos(j * 1.3) * .3, -ln * j / 6)) for j in range(7)]
        lb = Br(cat(pts, 2), .03, 9, rexp=.3); W.sweep(lb, seg=4, ao=(.6, .6))
        for j in (3, 5):
            q, d = lb.at(j / 6)
            for cc in range(2):
                n = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), .5)).normalized(); t = n.cross(Vector((0, 0, 1))); t = t.normalized() if t.length > .1 else Vector((1, 0, 0))
                B.card(q, n, t, P["leaf"][0] * .6, rnd.randrange(3), .7, .15)


def umbrella_extra(W, P):
    """Cecropia: at every arm tip a whorl of long petioles, each carrying a big palmate leaf cluster (cards radial, slightly drooping)."""
    rnd = W.rnd; B = W.b
    for br, c in W.tips:
        if br.level < 1: continue
        tip = br.pts[-1]
        for k in range(P["spokes"]):
            a = k * 2 * math.pi / P["spokes"] + rnd.uniform(-.25, .25); L = rnd.uniform(1.5, 2.3)
            d = Vector((math.cos(a) * .9, math.sin(a) * .9, .22)).normalized()
            pts = [tip + d * L * f + Vector((0, 0, -.35 * f * f * L)) for f in (0, .35, .7, 1)]
            pet = Br(cat(pts, 3), .028, 9, rexp=.3); W.sweep(pet, seg=4, ao=(.8, .9))
            e = pet.pts[-1]; n = Vector((math.cos(a) * .25, math.sin(a) * .25, 1)).normalized(); t = n.cross(Vector((-math.sin(a), math.cos(a), 0))).normalized()
            B.card(e, n, t, P["leaf"][0] * rnd.uniform(.85, 1.1), rnd.randrange(3), .95, .12)


def tree_P(H, r0, fin, crown, nl, ll, la, trl, l2=(6, 9), l3=(4, 6), rr1=.7, **kw):
    P = dict(H=H, r0=r0, fin=fin, sway=(.7, .6), seg=16, lexp=.92, roots=5, leaf=(1.7, 2), cfg=cfg_tree(nl, ll, la, trl, l2n=l2, l3n=l3, rr1=rr1, tlo=crown[0], thi=crown[1])); P.update(kw); return P


SP = {
    "Own_Env_BrEmergent_01": (101, tree_P(27.0, .72, (6, 4.5, 1.5), (.58, .84), (5, 5), (.50, .62), (72, 86), (.02, -.12), seg=18, roots=6, leaf=(3.0, 2), sway=(1.0, .8), lexp=.65, l2=(5, 6), l3=(3, 4), rr1=.9)),
    "Own_Env_BrEmergent_02": (102, tree_P(23.0, .62, (5, 4.0, 1.3), (.55, .82), (5, 5), (.52, .64), (70, 84), (.03, -.12), seg=18, roots=5, leaf=(2.8, 2), sway=(.8, -1.0), lexp=.65, l2=(5, 6), l3=(3, 4), rr1=.9)),
    "Own_Env_BrMid_01": (111, tree_P(12.5, .34, (4, 1.5, .7), (.42, .80), (4, 5), (.45, .6), (62, 80), (.04, -.12), seg=14, roots=4, leaf=(1.5, 2))),
    "Own_Env_BrMid_02": (112, tree_P(14.5, .36, (5, 1.8, .8), (.40, .78), (4, 5), (.45, .6), (60, 78), (.05, -.12), seg=14, roots=4, leaf=(1.7, 2))),
    "Own_Env_BrVine_01": (121, tree_P(10.0, .28, (4, 1.3, .6), (.38, .78), (4, 4), (.45, .6), (66, 82), (.0, -.22), seg=12, roots=4, leaf=(1.4, 2), vines=9, extra=vine_extra)),
    "Own_Env_BrSapling_01": (131, tree_P(5.0, .085, (0, 0, 0), (.40, .78), (3, 4), (.45, .62), (50, 70), (.06, -.10), seg=8, roots=0, leaf=(1.0, 2))),
}


def build_umb(seed):
    P = tree_P(13.0, .30, (5, 1.0, .5), (.8, .93), (5, 5), (.38, .5), (62, 78), (.1, -.05), seg=12, roots=6, leaf=(2.9, 1), spokes=5, lexp=.7)
    P["cfg"] = [None, dict(n=(5, 5), t=(.82, .94), ang=(62, 78), len=(.4, .5), rr=.55, step=1.2, jit=.08, tr=(.15, .0), rexp=.7, even=True),
                dict(n=(1, 1), t=(.5, .8), ang=(35, 55), len=(.35, .5), rr=.6, step=.8, jit=.12, tr=(.1, -.05), rexp=.8)]
    def run():
        W = World(seed); lead = leader(W, P); surface_roots(W, P); grow(W, lead, 1, P["cfg"], P); W.tips.append((lead, 1))
        for br in W.all:
            if br.level != 9: W.sweep(br, ao=(.7, .92))
        umbrella_extra(W, P); return W.b.finish("tree")
    return run


# ---------------------------------------------------------------- preview sheets (views from below / side / close trunk-top)
def sheet(name, o, r, out, res=480):
    sc = bpy.context.scene
    try: sc.render.engine = 'BLENDER_EEVEE'
    except Exception: sc.render.engine = 'BLENDER_EEVEE_NEXT'
    sc.render.resolution_x = sc.render.resolution_y = res
    for m in bpy.data.materials:
        if m.name.startswith("Leaf"):
            try: m.surface_render_method = 'DITHERED'
            except Exception: pass
    w = bpy.data.worlds.new("w2"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .7, .9, 1); sc.world = w
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sun.data.energy = 4; sun.rotation_euler = (math.radians(50), 0, math.radians(30)); bpy.context.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 35
    H = r["size_m"][2]; d = max(r["size_m"]) * 1.4
    zf = o.data.vertices; hf = max(v.co.z for v in zf)
    views = [("side", (d, 0, H * .45), (0, 0, H * .5)), ("below34", (d * .35, -d * .3, 1.7), (0, 0, H * .62)), ("under", (3, 0, 1.6), (0, 0, H * .7)),
             ("fork", (H * .32, -H * .1, H * .55), (0, 0, H * .62)), ("top", (0, -d * .5, H * 1.4), (0, 0, H * .55))]
    import tempfile; tmp = tempfile.mkdtemp(); files = []
    for tag, pos, tgt in views:
        cam.location = pos; cam.rotation_euler = (Vector(tgt) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{tmp}/{tag}.png"; bpy.ops.render.render(write_still=True); files.append(sc.render.filepath)
    arrs = []
    for f in files:
        im = bpy.data.images.load(f); arrs.append(np.array(im.pixels[:], dtype=np.float32).reshape(res, res, 4))
    sheet_im = np.concatenate(arrs, axis=1); img = bpy.data.images.new("sh", res * len(arrs), res, alpha=True); img.pixels = sheet_im.ravel().tolist()
    os.makedirs(os.path.dirname(out), exist_ok=True); img.filepath_raw = out; img.file_format = 'PNG'; img.save()


if __name__ == "__main__":
    allsp = dict(SP); allsp["Own_Env_BrUmbrella_01"] = (141, None)
    names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(allsp)
    man = {}
    for name in names:
        C.reset(); T3.make_leaf_png(); seed, P = allsp[name]
        o = (build_umb(seed) if P is None else build_species(P, seed))(); o.name = name; C.ground(o); r = C.report(o); man[name] = r
        p = f"{OUT}/{name}.fbx"
        if os.path.exists(p): os.chmod(p, 0o644)
        bpy.ops.object.select_all(action='SELECT')
        bpy.ops.export_scene.fbx(filepath=p, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                                 bake_space_transform=True, object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE', colors_type='LINEAR')
        print("ASSET", json.dumps(r))
        if os.environ.get("FC_PREVIEW"): sheet(name, o, r, f"{C.root()}/Logs/blender/Br4/{name}.png")
    mp = f"{OUT}/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}; old.update(man); json.dump(old, open(mp, "w"), indent=1)
