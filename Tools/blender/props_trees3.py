"""Branching rainforest trees (Own_Env_Br*): space-colonisation skeletons (buttressed trunk -> limbs -> branches -> twigs, pipe-model radii),
leaf sprigs ONLY at twig tips / thin twig nodes (scanned Poly Haven pachira leaf atlas, alpha-cut), cylindrical bark UVs, vertex colours r=AO g=0.5 b=0.
Materials: Bark, Leaf (role names the Unity importer maps). Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_trees3.py [-- Name ...]   (no names = all)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
import numpy as np
from mathutils import Vector

OUT = f"{C.root()}/Assets/_Project/Art/Own/Trees"
TEXDIR = f"{C.root()}/Assets/_RawDownloads/polyhaven/pachira_aquatica_01/textures"
LEAF_PNG = f"{OUT}/Tex_BrLeaf.png"
# Leaf crops in the 1024 atlas, px (x0, x1, y0, y1 from the TOP, junction px). Bottom-right leaf skipped (scan junk beside it).
CROPS = [dict(x=(25, 485), y=(35, 565), p=(295, 392)), dict(x=(495, 915), y=(35, 470), p=(757, 318)), dict(x=(15, 490), y=(465, 1015), p=(290, 832))]


def make_leaf_png():
    """Combine pachira diffuse + alpha into one RGBA png (bytes preserved: Non-Color)."""
    if os.path.exists(LEAF_PNG): return
    def ld(n):
        im = bpy.data.images.load(f"{TEXDIR}/pachira_aquatica_01_leaves_{n}_1k.png"); im.colorspace_settings.name = 'Non-Color'
        return np.array(im.pixels[:], dtype=np.float32).reshape(1024, 1024, 4)
    d = ld("diff"); a = ld("alpha"); d[..., 3] = (a[..., 0] > 0.5).astype(np.float32)
    out = bpy.data.images.new("BrLeaf", 1024, 1024, alpha=True); out.colorspace_settings.name = 'Non-Color'; out.alpha_mode = 'STRAIGHT'
    out.pixels = d.ravel().tolist(); out.filepath_raw = LEAF_PNG; out.file_format = 'PNG'; out.save()


def leaf_material():
    m = bpy.data.materials.new("Leaf"); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    if os.path.exists(LEAF_PNG):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(LEAF_PNG); nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
        nt.links.new(t.outputs["Alpha"], b.inputs["Alpha"])
    m.diffuse_color = (0.16, 0.30, 0.12, 1)
    return m


# ---------------------------------------------------------------- skeleton
class Node:
    __slots__ = ("p", "par", "kids", "r", "depth")
    def __init__(s, p, par): s.p = p; s.par = par; s.kids = []; s.r = 0.0; s.depth = 0


def colonise(rnd, trunk_nodes, envelopes, D, di, dk, n_attr, droop, max_nodes, seed_dirs, shell=0.45):
    """Space colonisation inside the union of ellipsoid envelopes [(cx,cy,cz, rx,ry,rz)]; shell biases attractors toward the outer skin (readable crown silhouette)."""
    nodes = [Node(Vector(p), None) for p in trunk_nodes]
    for i in range(1, len(nodes)): nodes[i].par = nodes[i - 1]; nodes[i - 1].kids.append(nodes[i])
    top = nodes[-1]
    for d in seed_dirs:   # primary limbs leave the fork already spread out and rising
        n = Node(top.p + Vector(d).normalized() * D * 1.6, top); top.kids.append(n); nodes.append(n)
    pts = []
    while len(pts) < n_attr:
        e = rnd.choice(envelopes); v = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1)))
        l = v.length
        if l > 1 or l < 1e-3: continue
        if l < shell and rnd.random() < 0.75: continue
        pts.append((e[0] + v.x * e[3], e[1] + v.y * e[4], e[2] + v.z * e[5]))
    A = np.array(pts, dtype=np.float64)
    for it in range(220):
        if len(A) == 0 or len(nodes) > max_nodes: break
        N = np.array([n.p[:] for n in nodes]); d2 = ((A[:, None, :] - N[None, :, :]) ** 2).sum(-1)
        near = d2.argmin(1); dist = np.sqrt(d2[np.arange(len(A)), near])
        infl = dist < di; acc = {}
        for ai in np.nonzero(infl)[0]:
            v = A[ai] - N[near[ai]]; v /= (np.linalg.norm(v) + 1e-9); acc.setdefault(int(near[ai]), np.zeros(3)); acc[int(near[ai])] += v
        if not acc: break
        for ni, v in acc.items():
            nd = nodes[ni]; dv = Vector(v); dv.normalize()
            dv += Vector((rnd.uniform(-.08, .08), rnd.uniform(-.08, .08), rnd.uniform(-.05, .05))); dv.z -= droop * min(1.0, (nd.depth + 2) / 14.0)
            dv.normalize(); n = Node(nd.p + dv * D, nd); n.depth = nd.depth + 1; nd.kids.append(n); nodes.append(n)
        N = np.array([n.p[:] for n in nodes]); d2 = ((A[:, None, :] - N[None, :, :]) ** 2).sum(-1)
        A = A[np.sqrt(d2.min(1)) > dk]
    for _ in range(3):   # Laplacian smoothing of the grown skeleton (not trunk/first limb nodes): natural curvature instead of zig-zag
        for n in nodes[len(trunk_nodes) + len(seed_dirs):]:
            if n.par is not None and n.kids: n.p = n.p * .45 + (n.par.p + sum((k.p for k in n.kids), Vector()) / len(n.kids)) * .275
    return nodes


def radii(nodes, root_r, tip_r=0.02, expo=2.3):
    for n in reversed(nodes):
        n.r = tip_r if not n.kids else sum(k.r ** expo for k in n.kids) ** (1 / expo)
    k = root_r / max(nodes[0].r, 1e-6) if False else 1.0
    return k


# ---------------------------------------------------------------- mesh builders
class Builder:
    def __init__(s): s.bark = bmesh.new(); s.leaf = bmesh.new(); s.bcol = s.bark.loops.layers.color.new("Col"); s.lcol = s.leaf.loops.layers.color.new("Col"); s.buv = s.bark.loops.layers.uv.new("UV"); s.luv = s.leaf.loops.layers.uv.new("UV")

    def tube(s, p0, p1, r0, r1, seg, v0, ao0, ao1, tile=1.6, sink=0.0, up_ref=None):
        """Truncated cone p0->p1 with cylindrical UV (u around, v = length / tile); v0 = v at p0."""
        d = p1 - p0; L = d.length
        if L < 1e-5: return v0
        t = d / L; ref = Vector((0, 0, 1)) if abs(t.z) < .9 else Vector((1, 0, 0)); u = ref.cross(t).normalized(); w = t.cross(u)
        a = p0 - t * sink
        rings = []
        for pos, r, ao in ((a, r0, ao0), (p1, r1, ao1)):
            ring = []
            for k in range(seg):
                ang = k / seg * 2 * math.pi; ring.append(s.bark.verts.new(pos + (u * math.cos(ang) + w * math.sin(ang)) * r))
            rings.append((ring, ao))
        v1 = v0 + (L + sink) / tile
        for k in range(seg):
            k2 = (k + 1) % seg
            f = s.bark.faces.new((rings[0][0][k], rings[0][0][k2], rings[1][0][k2], rings[1][0][k])); f.smooth = True
            us = (k / seg * 2, (k + 1) / seg * 2)
            for lp, (uu, vv, ao) in zip(f.loops, ((us[0], v0, rings[0][1]), (us[1], v0, rings[0][1]), (us[1], v1, rings[1][1]), (us[0], v1, rings[1][1]))):
                lp[s.buv].uv = (uu, vv); lp[s.bcol] = (ao, .5, 0, 1)
        return v1

    def card(s, centre, n, t, size, crop, ao, bend=0.18, jit=None, hue=.5):
        """Leaf sprig: 2x2 grid quad cupped upward; crop's junction pixel sits exactly on `centre` (the twig tip)."""
        cr = CROPS[crop]; x0, x1 = cr["x"]; y0, y1 = cr["y"]; px, py = cr["p"]; mpp = size / 480.0
        b = n.cross(t).normalized(); xs = [(x0 - px) * mpp, 0.0, (x1 - px) * mpp]; ys = [(py - y1) * mpp, 0.0, (py - y0) * mpp]   # v up = image up
        us = [x0 / 1024, px / 1024, x1 / 1024]; vs = [1 - y1 / 1024, 1 - py / 1024, 1 - y0 / 1024]
        vv = []
        for j in range(3):
            row = []
            for i in range(3):
                rr = math.hypot(xs[i], ys[j]) / (size * .5); lift = n * (bend * size * .5 * min(rr, 1.4) ** 2)
                row.append(s.leaf.verts.new(centre + t * xs[i] + b * ys[j] + lift))
            vv.append(row)
        for j in range(2):
            for i in range(2):
                f = s.leaf.faces.new((vv[j][i], vv[j][i + 1], vv[j + 1][i + 1], vv[j + 1][i])); f.smooth = True
                for lp, (ii, jj) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
                    lp[s.luv].uv = (us[ii], vs[jj]); lp[s.lcol] = (ao, hue, 0, 1)

    def finish(s, name):
        for bm, role, mat in ((s.bark, "Bark", C.mat("Bark")), (s.leaf, "Leaf", None)):
            if len(bm.faces) == 0 or (role == "Leaf" and os.environ.get("FC_NOLEAF")): continue
            me = bpy.data.meshes.new(role + "_m"); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free()
            o = bpy.data.objects.new(role, me); bpy.context.collection.objects.link(o)
            o.data.materials.append(mat if mat else leaf_material())
            if role == "Leaf":
                for mat_ in o.data.materials: pass
        bpy.ops.object.select_all(action='DESELECT')
        objs = [o for o in bpy.data.objects if o.type == 'MESH']
        bpy.context.view_layer.objects.active = objs[0]
        for o in objs: o.select_set(True)
        bpy.ops.object.join(); j = bpy.context.view_layer.objects.active; j.name = name
        return j


# ---------------------------------------------------------------- trunk with buttresses
def trunk(b, rnd, H_fork, r_fork, nfin, fin_h, fin_len, sway, base_mult=1.0, rings_n=14, seg=16):
    """Fluted trunk: plank buttresses as angular lobes whose amplitude decays with height, diving below ground; bark fissure noise. Returns centreline pts."""
    zs = [-0.35, 0.0] + [H_fork * ((i / (rings_n - 2)) ** 1.55) for i in range(1, rings_n - 1)] + [H_fork]
    zs = sorted(set(round(z, 3) for z in zs)); ph = [rnd.uniform(0, 6.28) for _ in range(max(nfin, 2))]; pts = []; rgs = []
    fin_a = [i * 2 * math.pi / nfin + rnd.uniform(-.3, .3) for i in range(nfin)]; fin_l = [rnd.uniform(.75, 1.25) for _ in range(nfin)]
    ex = 0; ey = 0
    for zi, z in enumerate(zs):
        t = min(1.0, max(z, 0) / H_fork); cx = sway[0] * math.sin(t * math.pi * .9) * t; cy = sway[1] * math.sin(t * 2.3 + 1) * t
        r0 = r_fork * (1 + .38 * (1 - t) ** 1.4) * base_mult
        ring = []; pts.append(Vector((cx, cy, z)))
        for k in range(seg):
            a = k / seg * 2 * math.pi
            m = 1.0
            for fa, fl in zip(fin_a, fin_l):
                da = (a - fa + math.pi) % (2 * math.pi) - math.pi
                lobe = math.exp(-(da / .26) ** 2); decay = math.exp(-max(z, 0) / fin_h) if z > -1 else 1
                m += lobe * decay * fin_len * fl
                if z < 0: m += lobe * fin_len * fl * .35   # roots below ground flare further
            fiss = 1 + .045 * math.sin(a * 11 + ph[0] + z * .7) + .03 * math.sin(a * 17 + ph[-1] - z * 1.3)
            rr = r0 * m * fiss
            ring.append((a, rr, (min(1.0, .78 + .22 * t) )))
        rgs.append(ring)
    # build with explicit shared ring topology (smooth), UV v = z/tile
    vrows = []
    for zi, ring in enumerate(rgs):
        row = []
        for (a, rr, ao) in ring: row.append(b.bark.verts.new((pts[zi].x + math.cos(a) * rr, pts[zi].y + math.sin(a) * rr, zs[zi])))
        vrows.append((row, ring))
    for zi in range(len(vrows) - 1):
        for k in range(seg):
            k2 = (k + 1) % seg
            f = b.bark.faces.new((vrows[zi][0][k], vrows[zi][0][k2], vrows[zi + 1][0][k2], vrows[zi + 1][0][k])); f.smooth = True
            v0 = zs[zi] / 2.0; v1 = zs[zi + 1] / 2.0
            for lp, (u, v, ao) in zip(f.loops, ((k / seg * 4, v0, vrows[zi][1][k][2]), ((k + 1) / seg * 4, v0, vrows[zi][1][k2][2]), ((k + 1) / seg * 4, v1, vrows[zi + 1][1][k2][2]), (k / seg * 4, v1, vrows[zi + 1][1][k][2]))):
                lp[b.buv].uv = (u, v); lp[b.bcol] = (ao * (.8 if zi < 2 else 1), .5, 0, 1)
    return pts[1:]


def surface_roots(b, rnd, r, n, reach):
    """Thick roots crawling over the ground from the buttress and diving under (tapered 5-sided tubes)."""
    for i in range(n):
        a = i * 2 * math.pi / n + rnd.uniform(-.4, .4); ln = reach * rnd.uniform(.7, 1.2); v = 0
        pts = [Vector((math.cos(a) * (r * 1.3 + ln * f) + rnd.uniform(-.1, .1), math.sin(a) * (r * 1.3 + ln * f) + rnd.uniform(-.1, .1), r * .45 * (1 - f) ** 1.3 - .05 - f * .25)) for f in (0, .3, .6, 1)]
        rs = [r * .24, r * .17, r * .11, r * .05]
        for j in range(3): v = b.tube(pts[j], pts[j + 1], rs[j], rs[j + 1], 5, v, .6, .7, sink=.05)


# ---------------------------------------------------------------- species
def sprig_tips(nodes, rnd, minr):
    out = []
    for n in nodes:
        if not n.kids: out.append((n, 3))
        elif n.r < minr and n.par is not None and rnd.random() < .45: out.append((n, 1))
    return out


def build_tree(seed, H, fork_frac, r_fork, nfin, fin_h, fin_len, env_fn, D, di, dk, n_attr, droop, leaf_size, cards_per_tip, nlimb=4, sway=(.6, .5),
               tip_r=.018, max_nodes=900, vines=0, vine_len=(5, 9), leaf_bend=.2, thin=.07, shell=.45, limb_up=.55, extra=None, root_n=5):
    def build():
        rnd = random.Random(seed); b = Builder()
        Hf = H * fork_frac
        tpts = trunk(b, rnd, Hf, r_fork, nfin, fin_h, fin_len, sway, seg=24 if nfin >= 5 else 16)
        surface_roots(b, rnd, r_fork, root_n, r_fork * (1 + fin_len) * 1.8)
        # limbs leave the fork spreading out
        a0 = rnd.uniform(0, 6.28); dirs = []
        for i in range(nlimb):
            a = a0 + i * 2 * math.pi / nlimb + rnd.uniform(-.35, .35); dirs.append((math.cos(a), math.sin(a), limb_up * rnd.uniform(.8, 1.2)))
        envs = env_fn(rnd, Hf)
        trunk_nodes = [tuple(p) for p in tpts[-3:]]
        nodes = colonise(rnd, trunk_nodes, envs, D, di, dk, n_attr, droop, max_nodes, dirs, shell)
        for n in reversed(nodes): n.r = tip_r if not n.kids else sum(k.r ** 2.35 for k in n.kids) ** (1 / 2.35)
        k = (r_fork * .85) / max(nodes[2].r if len(nodes) > 2 else 1, 1e-6)
        # thicken: limbs scale with k but never exceed 92% of the parent; tips stay slim
        for n in nodes:
            n.r = max(tip_r, n.r * k) if n.kids else tip_r
        for n in nodes:
            if n.par is not None and n.r > n.par.r * .96: n.r = n.par.r * .96
        # recompute downward-safe parents (parent >= max kid)
        for n in reversed(nodes):
            for kd in n.kids: n.r = max(n.r, kd.r * 1.04)
        zmin = min(n.p.z for n in nodes[3:]); zmax = max(n.p.z for n in nodes); chw = max(max(abs(n.p.x), abs(n.p.y)) for n in nodes)
        vmap = {}
        for n in nodes[3:]:
            if n.par is None: continue
            seg = 6 if n.par.r > .22 else 5 if n.par.r > .07 else 4 if n.par.r > .035 else 3
            hz = (n.p.z - zmin) / max(zmax - zmin, 1e-3); rad = math.hypot(n.p.x, n.p.y) / max(chw, 1e-3)
            ao0 = .55 + .35 * hz; ao1 = ao0 + .05
            vmap[id(n)] = b.tube(n.par.p, n.p, n.par.r, n.r, seg, vmap.get(id(n.par), 0), ao0, ao1, sink=n.par.r * .5)
        # trunk top to first limb nodes continuity
        for p, cnt in sprig_tips(nodes[3:], rnd, thin):
            hz = (p.p.z - zmin) / max(zmax - zmin, 1e-3); rad = math.hypot(p.p.x, p.p.y) / max(chw, 1e-3)
            ao = max(.38, min(1.0, .35 + .55 * hz ** .8 * (.55 + .45 * rad) + .1))
            dirv = (p.p - p.par.p).normalized() if p.par else Vector((0, 0, 1))
            for c in range(cards_per_tip if cnt > 1 else 1):
                nrm = Vector((rnd.uniform(-.55, .55), rnd.uniform(-.55, .55), 1.0)) + Vector((dirv.x, dirv.y, 0)) * .5 - Vector((0, 0, 0.0))
                nrm.normalize()
                tt = nrm.cross(Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-.3, .3))));
                if tt.length < .1: tt = nrm.cross(Vector((1, 0, 0)))
                tt.normalize()
                sz = leaf_size * rnd.uniform(.8, 1.2) * (1 if cnt > 1 else .8)
                b.card(p.p + dirv * (sz * .06), nrm, tt, sz, rnd.randrange(3), ao, leaf_bend)
        for vi in range(vines):
            cand = [n for n in nodes[3:] if not n.kids and n.p.z < zmax * .97]
            if not cand: break
            n = rnd.choice(cand); ln = rnd.uniform(*vine_len); pts = [n.p + Vector((0, 0, -.2))]
            for j in range(1, 6): pts.append(n.p + Vector((math.sin(j * 1.7 + vi) * .35, math.cos(j * 1.3 + vi) * .35, -ln * j / 5)))
            v = 0
            for j in range(5):
                v = b.tube(pts[j], pts[j + 1], .035 * (1 - j * .12), .035 * (1 - (j + 1) * .12), 3, v, .5, .5)
                if j >= 1 and j % 2 == 1:
                    for cc in range(2):
                        nrm = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), .5)).normalized(); tt = nrm.cross(Vector((0, 0, 1))); tt = tt.normalized() if tt.length > .1 else Vector((1, 0, 0))
                        b.card(pts[j + 1], nrm, tt, leaf_size * .55, rnd.randrange(3), .55, .15)
        if extra: extra(b, rnd, nodes)
        o = b.finish("tree")
        return o
    return build


def env_round(cx_off=0, rx=6.0, rz=4.5, lobes=1, lobe_spread=0):
    def f(rnd, Hf):
        zc = Hf + rz * .55
        if lobes == 1: return [(0, 0, zc, rx, rx, rz)]
        e = []
        for i in range(lobes):
            a = i * 2 * math.pi / lobes + rnd.uniform(-.4, .4); e.append((math.cos(a) * lobe_spread, math.sin(a) * lobe_spread, zc + rnd.uniform(-1, 1), rx, rx, rz))
        e.append((0, 0, zc + 1, rx * .8, rx * .8, rz))
        return e
    return f


# cecropia: trunk, few thick candelabra limbs, big umbrella of cards at each tip
def build_umbrella(seed, H, r_fork, fork_frac=.62, arms=8, leaf_size=3.0):
    def build():
        rnd = random.Random(seed); b = Builder(); Hf = H * fork_frac
        tpts = trunk(b, rnd, Hf, r_fork, 5, .9, .55, (.5, .4), rings_n=14, seg=12)
        surface_roots(b, rnd, r_fork, 6, r_fork * 3.5)
        top = Vector(tpts[-1]); tips = []
        for i in range(arms):
            a = i * 2 * math.pi / arms + rnd.uniform(-.3, .3); d = rnd.uniform(1.8, 3.6); hz = H - Hf
            mid = top + Vector((math.cos(a) * d * .35, math.sin(a) * d * .35, hz * .45)); end = top + Vector((math.cos(a) * d, math.sin(a) * d, hz * rnd.uniform(.85, 1.0)))
            v = b.tube(top, mid, r_fork * .5, r_fork * .34, 6, 0, .6, .7, sink=.2); v = b.tube(mid, end, r_fork * .34, r_fork * .17, 5, v, .75, .9)
            tips.append(end)
            # one fork per arm toward 2 sub-tips, each with an umbrella
            for j in range(2):
                a2 = a + (j * 2 - 1) * .7; sub = end + Vector((math.cos(a2) * 1.3, math.sin(a2) * 1.3, rnd.uniform(.2, .8)))
                b.tube(end, sub, r_fork * .17, r_fork * .08, 4, 0, .8, .95, sink=.1); tips.append(sub)
        for t in tips:
            ls = leaf_size * rnd.uniform(.8, 1.1)
            for c in range(6):   # palmate umbrella: wide, nearly flat, slight droop, radial
                a = c * math.pi / 3 + rnd.uniform(-.25, .25); nrm = Vector((math.cos(a) * .22, math.sin(a) * .22, 1)).normalized(); tt = nrm.cross(Vector((math.cos(a + 1.5), math.sin(a + 1.5), 0)))
                b.card(t + Vector((0, 0, .05)), nrm, tt.normalized(), ls, 1 + (c & 1), .9, .12)
        return b.finish("tree")
    return build


def sapling_extra(b, rnd, nodes): pass


SPECIES = {
    # tall emergent: bare straight bole to 62%, plank buttresses, 4 spreading limbs, wide flat crown
    "Own_Env_BrEmergent_01": build_tree(101, 30, .60, .72, 6, 4.2, 2.2, lambda r, Hf: [(0, 0, Hf + 5.2, 11.5, 11.5, 5.4)], 1.5, 5.2, 1.6, 2400, .10, 3.2, 3, nlimb=5, sway=(.9, .7), tip_r=.03, max_nodes=700, thin=.12, limb_up=.45, root_n=6),
    "Own_Env_BrEmergent_02": build_tree(102, 27, .58, .62, 5, 3.6, 2.0, env_round(0, 6.5, 5.5, 3, 5.0), 1.4, 5.0, 1.5, 2200, .08, 3.0, 3, nlimb=4, sway=(.7, -.9), tip_r=.03, max_nodes=700, thin=.12, limb_up=.65, root_n=5),
    # mid-storey: round crown from 35%
    "Own_Env_BrMid_01": build_tree(111, 14.5, .36, .30, 4, 1.4, .8, env_round(0, 4.4, 3.8), .85, 2.8, .9, 1400, .12, 1.9, 2, nlimb=4, sway=(.4, .3), tip_r=.02, max_nodes=600, thin=.07, limb_up=.8, root_n=4),
    "Own_Env_BrMid_02": build_tree(112, 17.8, .40, .36, 5, 1.6, .9, env_round(0, 5.2, 4.2, 2, 1.8), .95, 3.0, 1.0, 1500, .10, 2.1, 3, nlimb=4, sway=(.5, -.5), tip_r=.02, max_nodes=640, thin=.08, limb_up=.7, root_n=4),
    # vine-draped: same recipe, lower droopier crown, hanging lianas with leaf sprigs
    "Own_Env_BrVine_01": build_tree(121, 11.7, .32, .28, 4, 1.2, .7, env_round(0, 4.0, 3.0, 1), .8, 2.6, .85, 1100, .3, 1.7, 2, nlimb=4, sway=(.5, .4), tip_r=.02, max_nodes=520, vines=9, vine_len=(3.5, 7), thin=.07, limb_up=.55, root_n=4),
    # young sapling: slim trunk, few drooping branches
    "Own_Env_BrSapling_01": build_tree(131, 6.0, .30, .09, 0, 1, 0, lambda r, Hf: [(0, 0, Hf + 2.0, 1.9, 1.9, 2.0)], .5, 1.5, .5, 500, .15, 1.0, 3, nlimb=3, sway=(.15, .12), tip_r=.012, max_nodes=300, thin=.04, limb_up=.9, root_n=0, shell=.3),
    "Own_Env_BrUmbrella_01": build_umbrella(141, 14.0, .30, leaf_size=3.6),
}

def preview(name, o, out, size):
    """EEVEE preview with real leaf alpha: 3 views."""
    sc = bpy.context.scene
    try: sc.render.engine = 'BLENDER_EEVEE'
    except Exception: sc.render.engine = 'BLENDER_EEVEE_NEXT'
    sc.render.resolution_x = 700; sc.render.resolution_y = 700
    for m in bpy.data.materials:
        if m.name.startswith("Leaf"):
            try: m.surface_render_method = 'DITHERED'
            except Exception: pass
    w = bpy.data.worlds.new("w2"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .7, .9, 1); sc.world = w
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sun.data.energy = 4; sun.rotation_euler = (math.radians(50), 0, math.radians(30)); bpy.context.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 35
    H = size[2]; d = max(size) * 1.5
    for tag, pos, tgt in (("a", (d * .8, -d * .8, H * .4), (0, 0, H * .5)), ("b", (d * .3, -d * .3, 1.6), (0, 0, H * .55)), ("c", (0, -2.0, 1.5), (0, 0, H * .6))):
        cam.location = pos; cam.rotation_euler = (Vector(tgt) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{out}/{name}_{tag}.png"; bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(SPECIES)
    sheets = f"{C.root()}/Logs/blender/Br"; man = {}
    for name in names:
        C.reset()
        if bpy.data.images.get("BrLeaf") is None: pass
        make_leaf_png()
        o = SPECIES[name](); o.name = name; C.ground(o); r = C.report(o); man[name] = r
        p = f"{OUT}/{name}.fbx"
        if os.path.exists(p): os.chmod(p, 0o644)
        bpy.ops.object.select_all(action='SELECT')
        bpy.ops.export_scene.fbx(filepath=p, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                                 bake_space_transform=True, object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE', colors_type='LINEAR')
        if os.environ.get("FC_NOLEAF"): sheets += "_noleaf"
        C.render_sheet(f"{sheets}/{name}.png", res=420, target=(0, 0, r["size_m"][2] / 2), dist=max(r["size_m"]) * 1.7 + .5)
        print("ASSET", json.dumps(r))
        if os.environ.get("FC_PREVIEW"): preview(name, o, sheets + "_eevee", r["size_m"])
    mp = f"{OUT}/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}; old.update(man); json.dump(old, open(mp, "w"), indent=1)

