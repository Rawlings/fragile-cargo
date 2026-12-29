"""Original trees and logs (Own_Env_Tree_*, Own_Env_Tree_Pine_*, Own_Env_Log_*). Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_trees.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bmesh, bpy
from mathutils import Vector, Euler


def taper(name, role, base, r1, r2, h, seg=10, lean=(0, 0), cap_top=True, tilt=(0, 0, 0), smooth=True):
    """Tapered cone/trunk from `base` upward; lean=(dx,dy) is the top offset (shear); tilt rotates the whole piece."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=h)
    for v in bm.verts:
        t = (v.co.z + h / 2) / h
        v.co.z += h / 2
        v.co.x += lean[0] * t * t; v.co.y += lean[1] * t * t
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Euler(tilt).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=base, verts=bm.verts)
    return C.new_obj(name, bm, role, smooth=smooth)


def limb(name, role, p0, p1, r0, r1, seg=6):
    """Tapered limb between two world points."""
    p0 = Vector(p0); p1 = Vector(p1); d = p1 - p0; L = d.length
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r0, radius2=r1, depth=L)
    bmesh.ops.translate(bm, vec=(0, 0, L / 2), verts=bm.verts)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized()); bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=q.to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=p0, verts=bm.verts)
    return C.new_obj(name, bm, role)


def tube(name, role, pts, radii, seg=8, ridge=0.1, knots=(), rnd=None, cap_bottom=False, cap_top=False):
    """Tube along a polyline `pts` with per-point radii; bark ridges (per-column radius) and knots = [(ring_index, column, bump)]."""
    rnd = rnd or random.Random(0); bm = bmesh.new(); rings = []; P = [Vector(p) for p in pts]
    ph = rnd.uniform(0, 6.28)
    for i, p in enumerate(P):
        T = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        ref = Vector((1, 0, 0)) if abs(T.x) < .9 else Vector((0, 1, 0))
        u = (ref - ref.dot(T) * T).normalized(); v = T.cross(u); ring = []
        for k in range(seg):
            a = k / seg * 2 * math.pi
            m = 1 + ridge * (1 if k % 2 == 0 else -.5) * (1 + .4 * math.sin(a * 2 + ph + i))
            for (ri, kc, bump) in knots:
                if ri == i and kc == k: m += bump
            ring.append(bm.verts.new(p + (u * math.cos(a) + v * math.sin(a)) * radii[i] * m))
        rings.append(ring)
    for i in range(len(P) - 1):
        for k in range(seg): bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k]))
    if cap_bottom: bm.faces.new(rings[0][::-1])
    if cap_top: bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return C.new_obj(name, bm, role)


def roots(rnd, r, n=5, role="Bark"):
    """Buttress roots: flared, shallow-angled, uneven lengths, diving into the ground."""
    for i in range(n):
        a = i * 2 * math.pi / n + rnd.uniform(-.3, .3); ln = r * rnd.uniform(2.2, 3.2); ca, sa = math.cos(a), math.sin(a)
        pts = [(ca * r * .3, sa * r * .3, r * 1.9), (ca * ln * .45, sa * ln * .45, r * .55), (ca * ln, sa * ln, 0.0)]
        tube(f"Root{i}", role, pts, [r * .4, r * .38, r * .1], seg=4, ridge=.05, rnd=rnd)


def dome(name, role, c, r, h, rnd, up=(0, 0, 1), n=7, droop=.5):
    """Leaf-cluster card: a drooping scalloped dome (apex, mid ring, ragged rim alternating long/short and low/high), closed underside."""
    bm = bmesh.new(); apex = bm.verts.new((0, 0, h)); ctr = bm.verts.new((0, 0, -h * .15)); mid = []; rim = []; ph = rnd.uniform(0, 6.28)
    for j in range(n):
        a = ph + j * 2 * math.pi / n; k = rnd.uniform(.9, 1.1)
        mid.append(bm.verts.new((math.cos(a) * r * .6 * k, math.sin(a) * r * .6 * k, h * .55 * rnd.uniform(.8, 1.1))))
    for j in range(n):
        a = ph + (j + .5) * 2 * math.pi / n; long = j % 2 == 0; k = (rnd.uniform(1.0, 1.2) if long else rnd.uniform(.72, .9)) * r
        rim.append(bm.verts.new((math.cos(a) * k, math.sin(a) * k, -h * droop * (rnd.uniform(.9, 1.3) if long else rnd.uniform(-.1, .35)))))
    for j in range(n):
        j2 = (j + 1) % n
        bm.faces.new((mid[j], mid[j2], apex)); bm.faces.new((mid[j], rim[j], mid[j2])); bm.faces.new((rim[j], rim[j2], mid[j2]))
        bm.faces.new((rim[j2], rim[j], ctr))
    q = Vector((0, 0, 1)).rotation_difference(Vector(up).normalized()); bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=q.to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return C.new_obj(name, bm, role)


def ribbon(name, role, top, length, w, rnd, segs=3):
    """Hanging liana: a thin wiggly ribbon of `segs` quads (double-width alternating) hanging from `top`."""
    bm = bmesh.new(); a = rnd.uniform(0, 6.28); dx, dy = math.cos(a), math.sin(a); ox, oy = rnd.uniform(-.2, .2), rnd.uniform(-.2, .2); prev = None
    for i in range(segs + 1):
        t = i / segs; cx = top[0] + ox * t + math.sin(t * 5 + a) * .08; cy = top[1] + oy * t; cz = top[2] - length * t; ww = w * (1 - .5 * t)
        pr = (bm.verts.new((cx - dy * ww, cy + dx * ww, cz)), bm.verts.new((cx + dy * ww, cy - dx * ww, cz)))
        if prev: bm.faces.new((prev[0], prev[1], pr[1], pr[0]))
        prev = pr
    return C.new_obj(name, bm, role, smooth=False)


def tuft(name, c, rnd, n=4, ln=.35):
    """Epiphyte tuft (bromeliad-ish): n thin upward blades fanning out from c."""
    bm = bmesh.new()
    for i in range(n):
        a = i * 2 * math.pi / n + rnd.uniform(-.3, .3); l = ln * rnd.uniform(.7, 1.2); ca, sa = math.cos(a), math.sin(a)
        b0 = bm.verts.new((c[0] - sa * .05, c[1] + ca * .05, c[2])); b1 = bm.verts.new((c[0] + sa * .05, c[1] - ca * .05, c[2]))
        bm.faces.new((b0, b1, bm.verts.new((c[0] + ca * l * .8, c[1] + sa * l * .8, c[2] + l))))
    return C.new_obj(name, bm, "Moss", smooth=False)


def paint(height):
    """Optional vertex colours for VegLit (r = ambient occlusion, g = hue bias, b = moss). Written per corner on every piece before join:
    Leaf  r = darker low/inside (0.45..1 by height), g = per-piece random 0.25..0.75 (per-cluster hue variation), b = 0
    Bark  r = darker near the ground (0.4..1), g = 0.5, b = moss creeping up the base (1 at z=0 fading by ~1.8 m, plus a little per-piece noise)
    Moss  r = 0.85, g = 0.5, b = 1;  everything else r = 1, g = 0.5, b = 0."""
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        me = o.data; role = me.materials[0].name if me.materials else ""; g = .25 + .5 * (hash(o.name) % 97) / 97.0
        att = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
        for li, loop in enumerate(me.loops):
            z = me.vertices[loop.vertex_index].co.z; zf = max(0.0, min(1.0, z / height))
            if role == "Leaf": c = (.45 + .55 * zf, g, 0)
            elif role == "Bark": c = (.4 + .6 * math.sqrt(zf), .5, max(0.0, 1 - z / 1.8) * .85)
            elif role == "Moss": c = (.85, .5, 1)
            else: c = (1, .5, 0)
            att.data[li].color = (*c, 1)


def broadleaf(seed, height, trunk_r, lean, blobs, n_clusters=18, nv=5, vine_len=1.0, vine_w=.13):
    def build():
        rnd = random.Random(seed)
        top = height * 0.62; cx, cy = lean; tr = trunk_r * 1.2
        zs = [0, .06, .16, .32, .5, .75, 1.0]; pts = []; rad = []
        bow = rnd.uniform(.5, 1.0) * (1 if seed % 2 else -1) * trunk_r * .6
        for t in zs:
            pts.append((cx * t * t + bow * math.sin(t * math.pi), cy * t * t + bow * .5 * math.sin(t * math.pi * 1.3), top * t))
            rad.append(tr * (1 + 1.1 * math.exp(-t * 14)) * (1 - .42 * t))
        tube("Trunk", "Bark", pts, rad, seg=8, ridge=.13, knots=[(3, 2, .35), (4, 6, .3), (5, 1, .28)], rnd=rnd, cap_top=True)
        roots(rnd, tr, 5)
        fork = Vector(pts[-1]); totw = sum(b[3] ** 2 for b in blobs); idx = 0
        for i, (dx, dy, z, rx, rz, det) in enumerate(blobs):
            c = Vector((cx + dx, cy + dy, z))
            if i or True:   # forked limb with taper, bowed outward, into each canopy group
                end = Vector((cx + dx * .6, cy + dy * .6, z - rz * .35)); mid = (fork + end) / 2 + Vector((dx, dy, 0)) * .12
                tube(f"Limb{i}", "Bark", [fork - Vector((0, 0, .1)), mid, end], [trunk_r * .52, trunk_r * .38, trunk_r * .2], seg=5, ridge=.1, rnd=rnd)
            m = max(2, round(n_clusters * rx * rx / totw))
            for k in range(m):
                a = k * 2.399 + rnd.uniform(-.3, .3); rr = rx * (.05 + .85 * math.sqrt((k + .5) / m)); zz = rnd.uniform(-.5, .5) * rz + (.45 * rz if k == 0 else 0)
                zz += -.35 * rz * (rr / rx) ** 2
                p = c + Vector((math.cos(a) * rr, math.sin(a) * rr, zz)); out = Vector((p.x - c.x, p.y - c.y, (p.z - c.z) * 1.6 + rx * 1.2)); sz = rx * rnd.uniform(.72, 1.0)
                dome(f"Leaf{idx}", "Leaf", p, sz, sz * rnd.uniform(.45, .6), rnd, up=out.normalized() * .5 + Vector((0, 0, .8)), n=6); idx += 1
        # liana vines hanging from the canopy edge, epiphyte tufts on trunk and limbs
        for k in range(nv):
            b = blobs[k % len(blobs)]; a = k * 2.4 + seed; rr = b[3] * .85
            ribbon(f"Vine{k}", "Moss", (cx + b[0] + math.cos(a) * rr, cy + b[1] + math.sin(a) * rr, b[2] - b[4] * .5), rnd.uniform(1.4, 2.6) * height / 8 * vine_len, vine_w, rnd)
        for k in range(3):
            t = rnd.uniform(.35, .85); p = Vector(pts[int(t * 6)]) + Vector((trunk_r * .6, 0, 0)) * (1 if k % 2 else -1)
            tuft(f"Tuft{k}", p + Vector((0, 0, .02)), rnd)
        paint(height)
        return C.join_all("tree")
    return build


def jag_tier(name, rad, hh, n, rnd, base, lean):
    """Drooping needle-fringed skirt: apex, rim of n sectors each = two drooping needle-cluster tips with a notch between, plus a short high point; closed underside."""
    bm = bmesh.new(); apex = bm.verts.new((base[0], base[1], base[2] + hh)); ctr = bm.verts.new((base[0], base[1], base[2] + hh * .2))
    rim = []; ph = rnd.uniform(0, 6.28)
    def pt(a, r, dz): return bm.verts.new((base[0] + math.cos(a) * r, base[1] + math.sin(a) * r, base[2] + dz))
    for j in range(n):
        a = ph + j * 2 * math.pi / n; s = 2 * math.pi / n; L = rad * rnd.uniform(.95, 1.1)
        rim.append(pt(a - s * .16, L, -0.1 * hh * rnd.uniform(.6, 1.4)))     # left needle tuft tip (droops)
        rim.append(pt(a, L * .74, hh * rnd.uniform(.05, .13)))               # notch between tufts
        rim.append(pt(a + s * .16, L * rnd.uniform(.97, 1.05), -0.1 * hh * rnd.uniform(.6, 1.4)))  # right tip
        rim.append(pt(a + s * .5, rad * rnd.uniform(.5, .62), hh * rnd.uniform(.14, .24)))  # short high point between sectors
    N = len(rim)
    for j in range(N):
        a, b2 = rim[j], rim[(j + 1) % N]
        bm.faces.new((a, b2, apex)); bm.faces.new((b2, a, ctr))
    return C.new_obj(name, bm, "Leaf")


def pine(seed, height, trunk_r, tiers, lean=(0, 0)):
    def build():
        rnd = random.Random(seed)
        taper("Trunk", "Bark", (0, 0, 0), trunk_r * 1.5, trunk_r * .55, height * .62, seg=7, lean=lean)
        roots(rnd, trunk_r * 1.2, 3)
        z = height * 0.18
        n = len(tiers)
        for i, (rad, hh, seg) in enumerate(tiers):
            t = z / height
            o = (lean[0] * t * t, lean[1] * t * t)
            jag_tier(f"Tier{i}", rad, hh * 1.15, max(4, seg // 2), rnd, (o[0], o[1], z), lean)
            z += hh * 0.55 if i < n - 1 else 0
        taper("Leader", "Leaf", (lean[0] * .5, lean[1] * .5, z + tiers[-1][1] * .3), .08, .01, tiers[-1][1] * .5, seg=4)
        paint(height)
        return C.join_all("pine")
    return build


def log(seed, length, rad, stubs, moss=1):
    def build():
        rnd = random.Random(seed)
        L = length; seg = 12
        # bark body: deep ridged bark (per-column radius pattern), slight taper, knobbly, ragged splintered ends
        bm = bmesh.new(); NS = 7; rings = []; r0, r1 = rad, rad * .9
        ph = [rnd.uniform(0, 6.28) for _ in range(3)]
        for j in range(NS + 1):
            u = j / NS; x = -L / 2 + 0.03 + (L - 0.06) * u; rr = r0 + (r1 - r0) * u; ring = []
            for k in range(seg):
                a = k / seg * 2 * math.pi
                ridge = 1 + 0.1 * math.sin(a * 5 + ph[0] + u * 2) * (1 if k % 2 == 0 else .55) + 0.04 * math.sin(a * 2 + u * 7 + ph[1])
                kk = ridge * (1 + rnd.uniform(-.04, .04))
                if j == NS and k % 2 == 0: x2 = x + rnd.uniform(.0, .3)     # splintered broken end
                elif j == NS: x2 = x - rnd.uniform(0, .04)
                elif j == 0: x2 = x + (rnd.uniform(0, .08) if k % 3 == 0 else 0)
                else: x2 = x
                if j in (0, NS): kk *= 0.95
                ring.append(bm.verts.new((x2, math.cos(a) * rr * kk, rad + math.sin(a) * rr * kk)))
            rings.append(ring)
        for j in range(NS):
            for k in range(seg): bm.faces.new((rings[j][k], rings[j + 1][k], rings[j + 1][(k + 1) % seg], rings[j][(k + 1) % seg]))
        bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        C.new_obj("Body", bm, "Bark")
        # sawn end-grain with a darker inner step, proud of the bark
        for rf, dx, role in ((.8, .02, "Wood"), (.45, .035, "WoodDark")):
            bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=rad * rf, radius2=rad * rf, depth=0.03)
            bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Euler((0, math.pi / 2, 0)).to_matrix(), verts=bm.verts)
            bmesh.ops.translate(bm, vec=(-(L / 2 - 0.03 - dx + 0.02), 0, rad), verts=bm.verts)
            C.new_obj("EndGrain", bm, role)
        for i, (x, ang, ln) in enumerate(stubs):   # thick broken branch stubs with a wood-coloured cut tip
            base = Vector((x, math.sin(ang) * rad * .75, rad + math.cos(ang) * rad * .75))
            d = Vector((rnd.uniform(-.25, .25), math.sin(ang) * .8, math.cos(ang) * .9 + .25)).normalized()
            tube(f"Stub{i}", "Bark", [base - d * rad * .15, base + d * ln * .55, base + d * ln * (1 + rnd.uniform(0, .1))], [rad * .5, rad * .4, rad * .3], seg=6, ridge=.12, rnd=rnd, cap_top=True)
        for m in range(moss):  # moss patches on the upper surface
            x = L * (-.28 + .5 * m / max(1, moss) + rnd.uniform(-.05, .05)); sz = rad * rnd.uniform(1.2, 1.7)
            dome(f"MossP{m}", "Moss", (x, rnd.uniform(-.1, .1) * rad, rad * 1.85), sz, rad * .22, rnd, up=(0, 0, 1), n=6, droop=.9)
        paint(rad * 2.2)
        return C.join_all("log")
    return build


# blob tuple: (dx, dy, z, radius_xy, radius_z, icosphere detail)
BUILDERS = {
    "Own_Env_Tree_01": broadleaf(1, 8.0, .38, (.5, .2), [(0, 0, 6.2, 2.1, 1.5, 2), (1.5, .6, 5.3, 1.5, 1.1, 2), (-1.4, -.7, 5.4, 1.4, 1.1, 1), (.2, -1.2, 7.1, 1.2, 1.0, 1)]),
    "Own_Env_Tree_02": broadleaf(2, 11.5, .5, (-.9, .4), [(0, 0, 8.8, 2.6, 1.8, 2), (2.1, 0, 7.6, 1.8, 1.3, 2), (-2.0, 1.0, 7.8, 1.9, 1.3, 1), (.6, 1.9, 7.5, 1.5, 1.1, 1), (-.4, -1.5, 10.2, 1.5, 1.2, 1)]),
    "Own_Env_Tree_03": broadleaf(3, 6.2, .3, (.25, -.5), [(0, 0, 4.7, 1.8, 1.4, 2), (-1.2, .5, 3.9, 1.3, 1.0, 1), (1.3, -.3, 4.0, 1.3, 1.0, 1)]),
    "Own_Env_Tree_Pine_01": pine(11, 11.5, .36, [(1.5, 3.4, 10), (1.25, 3.0, 10), (1.0, 2.6, 10), (.75, 2.3, 10), (.5, 2.2, 8)]),
    "Own_Env_Tree_Pine_02": pine(12, 8.0, .26, [(1.5, 2.4, 7), (1.25, 2.0, 7), (1.0, 1.9, 7), (.7, 1.9, 7)], lean=(.35, .15)),
    "Own_Env_Tree_Pine_03": pine(13, 9.0, .34, [(2.0, 1.5, 12), (1.7, 1.5, 12), (1.45, 1.5, 12), (1.2, 1.5, 12), (.9, 1.5, 12), (.6, 1.6, 12)]),
    "Own_Env_Log_01": log(21, 4.4, .34, [(-.9, .3, .7), (1.1, -.9, .6)], moss=2),
    "Own_Env_Log_02": log(22, 3.4, .28, [(.3, 1.2, .65)], moss=3),
}

def run(sheet_factor=1.7):
    import json
    out = f"{C.root()}/Assets/_Project/Art/Own/Trees"; sh = f"{C.root()}/Logs/blender/Trees"; man = {}
    for name, fn in BUILDERS.items():
        C.reset(); o = fn(); o.name = name; C.ground(o); r = C.report(o); man[name] = r
        C.export_fbx(f"{out}/{name}.fbx")
        C.render_sheet(f"{sh}/{name}.png", res=360, target=(0, 0, r["size_m"][2] / 2), dist=max(r["size_m"]) * sheet_factor + 0.5)
        print("ASSET", json.dumps(r))
    json.dump(man, open(f"{out}/manifest.json", "w"), indent=1)


if __name__ == "__main__":
    run()
