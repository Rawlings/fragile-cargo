"""Hero pieces of the desert pyramid precinct (lane HERO): sculpted sphinx, solid temple gate with cornice + winged sun, tapered obelisks with a
carved-glyph column face, a pharaoh colossus with a real face, sandstone-palette desert rocks and stacked rubble.
Same asset names / sizes / facing as props_pyramid.py (faces -Y, origin = base centre) so the Unity swap is a re-import. Organic pieces carry real UVs
(per-face box projection, 6 m tiles) + smooth/flat shading flags: DesertRuinKit does not re-project them (see Organic there).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_hero.py   (ONLY=Sphinx_01,Gate_01,... to export a subset)
Roles: Sandstone, Strata, Hiero, Gold (all from props_pyramid); rocks use HeroRock / HeroRockDark (carved-grain textured roles in OwnAssets)."""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
import props_pyramid as P           # registers the Pyramid palette; box/frustum/hull/glyphs helpers
import props_desert as D

C.PALETTE.update(HeroRock=(0.80, 0.66, 0.50), HeroRockDark=(0.68, 0.54, 0.40))


class H:
    """bmesh per (role, smooth) so organic parts shade smooth and architectural boxes stay hard-edged in the same mesh."""
    def __init__(self): self.p = {}
    def get(self, role, smooth=True):
        k = (role, smooth)
        if k not in self.p: self.p[k] = bmesh.new()
        return self.p[k]
    def finish(self, name, tile=6.0):
        for (role, smooth), bm in self.p.items():
            if not bm.faces: continue
            bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            C.new_obj(f"{name}_{role}_{int(smooth)}", bm, role, smooth=smooth)
        j = C.join_all(name); box_uv(j, tile); return j


def box_uv(o, tile):
    """Per-face box projection in world metres / tile (u along the wall, v = height; tops use x,y). Loops split by UV so smooth normals survive."""
    me = o.data; uv = me.uv_layers.active or me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        n = poly.normal; ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co
            if az >= ax and az >= ay: q = (p.x, p.y)
            elif ax >= ay: q = (-p.y * (1 if n.x > 0 else -1), p.z)
            else: q = (p.x * (1 if n.y < 0 else -1), p.z)
            uv.data[li].uv = (q[0] / tile, q[1] / tile)


def sgnpow(v, e): return math.copysign(abs(v) ** e, v)


def ring_xz(cx, cy, cz, rx, rz, e=2.0, seg=16):
    """Super-ellipse ring in an XZ plane at y=cy (e=2 ellipse, larger = boxier)."""
    return [Vector((cx + rx * sgnpow(math.cos(a), 2 / e), cy, cz + rz * sgnpow(math.sin(a), 2 / e))) for a in (k / seg * math.tau for k in range(seg))]


def ring_xy(cx, cy, cz, rx, ry, e=2.0, seg=12):
    return [Vector((cx + rx * sgnpow(math.cos(a), 2 / e), cy + ry * sgnpow(math.sin(a), 2 / e), cz)) for a in (k / seg * math.tau for k in range(seg))]


def loft(bm, rings, cap0=True, cap1=True):
    """Quad strip between consecutive closed rings; ends closed with a centre fan."""
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(vs[0])
    for i in range(len(vs) - 1):
        for s in range(n):
            try: bm.faces.new((vs[i][s], vs[i][(s + 1) % n], vs[i + 1][(s + 1) % n], vs[i + 1][s]))
            except ValueError: pass
    for ring, flip, on in ((vs[0], True, cap0), (vs[-1], False, cap1)):
        if not on: continue
        c = bm.verts.new(sum((v.co for v in ring), Vector()) / n)
        for s in range(n):
            try: bm.faces.new((c, ring[(s + 1) % n], ring[s]) if flip else (c, ring[s], ring[(s + 1) % n]))
            except ValueError: pass
    return vs


def ball(bm, c, r, sub=2, squash=(1, 1, 1), noise=0.0, seed=0):
    t = bmesh.new(); bmesh.ops.create_icosphere(t, subdivisions=sub, radius=1.0); rnd = random.Random(seed)
    m = {}
    for v in t.verts:
        k = 1 + rnd.uniform(-noise, noise)
        m[v] = bm.verts.new((c[0] + v.co.x * r[0] * squash[0] * k, c[1] + v.co.y * r[1] * squash[1] * k, c[2] + v.co.z * r[2] * squash[2] * k))
    for f in t.faces: bm.faces.new([m[v] for v in f.verts])
    t.free()


def gauss(x, y, sx, sy): return math.exp(-((x / sx) ** 2 + (y / sy) ** 2))


def pharaoh_head(h, ox, oy, oz, s, lappet_len=1.3):
    """Pharaoh bust facing -Y: chin at (ox,oy,oz), head 2.0*s tall incl. nemes. Sculpted face (brow, eyes, nose, lips, chin), striped nemes cap, two lappets, beard, uraeus."""
    sa = h.get("Sandstone"); st = h.get("Strata"); gd = h.get("Gold"); hb = h.get("Hiero")
    def T(p): return Vector((ox + p[0] * s, oy + p[1] * s, oz + p[2] * s))
    # --- face: UV sphere grid, ellipsoid centre (0,0,1.0), then feature displacement (front = -y)
    SEG, R = 32, 22
    cz, rx, ry, rz = 1.0, 0.50, 0.66, 1.0
    rows = []
    for k in range(1, R):
        ph = math.pi * k / R; ring = []
        for j in range(SEG):
            th = j / SEG * math.tau
            x = rx * math.sin(ph) * math.cos(th); y = ry * math.sin(ph) * math.sin(th); z = cz - rz * math.cos(ph)
            jaw = 0.62 + 0.38 * min(1.0, max(0.0, (z - 0.15) / 0.75))          # narrow jaw/chin
            x *= jaw; y *= (0.8 + 0.2 * jaw)
            if y < 0:                                                         # front half: features
                ax = abs(x); d = 0.0
                d -= 0.17 * gauss(x, z - 0.97, 0.10, 0.26) * (0.55 + 0.9 * min(1.0, max(0.0, (1.25 - z) / 0.6)))   # nose bridge / ridge
                d -= 0.12 * gauss(x, z - 0.74, 0.17, 0.09)                                                                   # nose tip + wings
                d += 0.04 * gauss(ax - 0.17, z - 0.80, 0.05, 0.07)                                                           # nostril / cheek-nose crease
                d += 0.11 * gauss(ax - 0.21, z - 1.18, 0.10, 0.07)                                                           # eye sockets
                d -= 0.10 * gauss(ax - 0.22, z - 1.31, 0.20, 0.045)                                                           # heavy brow
                d -= 0.08 * gauss(x, z - 0.56, 0.17, 0.045)                                                                   # upper lip
                d -= 0.07 * gauss(x, z - 0.43, 0.15, 0.05)                                                                 # lower lip
                d += 0.05 * gauss(x, z - 0.50, 0.20, 0.015)                                                                  # mouth line
                d -= 0.09 * gauss(x, z - 0.15, 0.2, 0.14)                                                                    # chin
                d -= 0.035 * gauss(ax - 0.33, z - 0.80, 0.10, 0.16)                                                          # cheek bones
                y = y * 0.9 + d
            ring.append(Vector((x, y, z)))
        rows.append(ring)
    loft(sa, [[T(p) for p in r] for r in rows], cap0=True, cap1=True)
    for sx in (-1, 1):   # almond eyes with a raised lid line (Strata), ears
        ball(st, T((sx * 0.215, -0.49, 1.20)), (0.15 * s, 0.045 * s, 0.065 * s), sub=1)
        ball(sa, T((sx * 0.55, 0.06, 1.0)), (0.07 * s, 0.14 * s, 0.26 * s), sub=1)
    # --- nemes cap: shell over the skull, hairline across the brow, pleated by horizontal ribs
    NS, NR = 32, 9; top = []
    for k in range(NR + 1):
        u = k / NR; ring = []
        for j in range(NS):
            th = j / NS * math.tau; fr = max(0.0, -math.sin(th))               # 1 at the front
            zlo = 0.8 + 0.62 * fr ** 1.5
            cp = max(-1.0, min(1.0, (zlo - 1.0) / 1.06)); ph_rim = math.acos(cp)
            ph = u * ph_rim
            x = 0.545 * (1 + 0.55 * u ** 1.6) * math.sin(ph) * math.cos(th); y = 0.705 * math.sin(ph) * math.sin(th) + 0.03; z = 1.0 + 1.06 * math.cos(ph)
            rib = 1 + 0.022 * math.sin(z * 42)
            ring.append(T((x * rib, y * rib, z)))
        top.append(ring)
    loft(sa, top, cap0=True, cap1=False)
    # --- lappets: pleated slabs falling from behind the ears to the chest
    for sx in (-1, 1):
        rings = []
        for k in range(11):
            t = k / 10; z = 1.15 - t * (1.15 + lappet_len)
            rings.append([T(p) for p in ring_xy(sx * (0.78 + 0.2 * t), -0.06 + 0.05 * t, z, 0.26 + 0.08 * t, 0.12 + 0.03 * t, 3.0, 12)])
        loft(sa, rings)
        for q in range(1, 5):   # stripe ribs standing off the lappet fronts
            t = q / 5.2; z = 1.15 - t * (1.15 + lappet_len)
            ball(st, T((sx * (0.78 + 0.2 * t), -0.19 + 0.05 * t, z)), (0.24 * s, 0.04 * s, 0.05 * s), sub=1)
    # --- beard + uraeus + neck
    loft(st, [[T(p) for p in ring_xy(0.0, -0.46 - 0.06 * t, 0.18 - 0.75 * t, 0.075 + 0.02 * t, 0.07, 3.0, 8)] for t in (0, 0.3, 0.6, 1.0)])
    ball(gd, T((0, -0.60, 1.58)), (0.06 * s, 0.05 * s, 0.11 * s), sub=1)
    loft(sa, [[T(p) for p in ring_xy(0, 0.08, z, 0.36, 0.40, 2.0, 12)] for z in (0.6, 0.2, -0.3, -0.8)])


def collar(h, cx, front_y, cz, rx, ry, width=0.55, thick=0.17, rows=3):
    """Usekh (broad) collar: 'rows' stacked moulded gold arcs lying ON the chest. Every row's front sits at front_y (slightly proud of the chest surface) and the arc
    curves back round the neck, so it hugs the body instead of floating as a hoop. Row r is wider (rx + r*width) and a little lower."""
    gd = h.get("Gold")
    for r in range(rows):
        rxr = rx + r * width; ryr = ry + r * width * 0.5; cy = front_y + ryr; rings = []
        for k in range(13):
            a = math.radians(-190 + 200 * k / 12); ca, sa_ = math.cos(a), math.sin(a)
            rings.append([Vector((cx + rxr * ca * (1 + d), cy + ryr * sa_ * (1 + d), cz - r * thick * 0.7 + dz)) for d, dz in ((0, 0), (0.07, 0.04), (0.07, thick), (0, thick * 0.9))])
        vs = [[gd.verts.new(p) for p in rr] for rr in rings]
        for i in range(len(vs) - 1):
            for s_ in range(4):
                try: gd.faces.new((vs[i][s_], vs[i][(s_ + 1) % 4], vs[i + 1][(s_ + 1) % 4], vs[i + 1][s_]))
                except ValueError: pass
        for rr, fl in ((vs[0], True), (vs[-1], False)):
            try: gd.faces.new(rr[::-1] if fl else rr)
            except ValueError: pass


def cb(bm, c, size, ch=0.1):
    """Chamfered block (the carved look): centre c, size (w,d,h), all 12 edges bevelled by ch. Convex hull of three edge-shrunk boxes."""
    w, d, hh = size[0] / 2, size[1] / 2, size[2] / 2; pts = []
    for (a, b, e) in ((w, d - ch, hh - ch), (w - ch, d, hh - ch), (w - ch, d - ch, hh)):
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1): pts.append((c[0] + sx * a, c[1] + sy * b, c[2] + sz * e))
    P.hull(bm, pts)


def block_head(h, ox, oy, oz, s, lap=0.9, wx=1.0):
    """Flat-faced carved pharaoh head facing -Y, chin at (ox,oy,oz), ~2.0*s tall incl. the squared nemes: planar face with a wedge nose, brow ridge, slab eyes, lips and a
    blocky chin; boxy nemes crown with stripe bands, browband and uraeus; flat slab lappets with chiselled stripes; ceremonial beard. All hard edges, same idiom as the colossus."""
    sa = h.get("Sandstone", False); st = h.get("Strata", False); gd = h.get("Gold", False)
    def T(x, y, z): return (ox + x * s * wx, oy + y * s, oz + z * s)
    def Z(x, y, z, w, d, hh, ch=0.03, bm=sa): cb(bm, T(x, y, z), (w * s * wx, d * s, hh * s), ch * s)
    P.hull(sa, [T(*p) for p in ((-0.30, -0.44, 0.0), (0.30, -0.44, 0.0), (-0.42, -0.47, 1.32), (0.42, -0.47, 1.32), (-0.34, 0.42, 0.0), (0.34, 0.42, 0.0), (-0.44, 0.42, 1.34), (0.44, 0.42, 1.34))])  # face
    Z(0, -0.05, -0.55, 0.78, 0.8, 0.7)                                                                                  # neck
    Z(0, -0.47, 0.13, 0.34, 0.12, 0.26, 0.03)                                                                           # chin
    P.hull(sa, [T(*p) for p in ((-0.085, -0.46, 0.50), (0.085, -0.46, 0.50), (-0.06, -0.46, 1.08), (0.06, -0.46, 1.08), (-0.11, -0.66, 0.48), (0.11, -0.66, 0.48), (-0.05, -0.56, 1.05), (0.05, -0.56, 1.05))])   # nose wedge
    Z(0, -0.49, 1.20, 0.86, 0.10, 0.12, 0.025)                                                                          # brow ridge
    Z(0, -0.485, 0.41, 0.30, 0.06, 0.07, 0.015)                                                                         # upper lip
    Z(0, -0.485, 0.26, 0.26, 0.06, 0.07, 0.015)                                                                         # lower lip
    P.box(st, T(0, -0.50, 0.335), (0.26 * s * wx, 0.03 * s, 0.03 * s))                                                       # mouth line
    for sx in (-1, 1):
        P.box(st, T(sx * 0.21, -0.495, 1.05), (0.20 * s * wx, 0.04 * s, 0.065 * s))                                          # eye slabs
        P.box(st, T(sx * 0.35, -0.495, 1.05), (0.12 * s * wx, 0.04 * s, 0.025 * s))                                          # kohl line
    Z(0, -0.50, -0.50, 0.16, 0.14, 0.78, 0.03, st)                                                                      # beard
    # squared nemes crown + browband + stripes
    P.hull(sa, [T(*p) for p in ((-0.54, -0.50, 1.28), (0.54, -0.50, 1.28), (-0.46, -0.48, 1.95), (0.46, -0.48, 1.95), (-0.54, 0.55, 1.28), (0.54, 0.55, 1.28), (-0.46, 0.55, 1.95), (0.46, 0.55, 1.95))])
    P.box(st, T(0, -0.52, 1.32), (1.08 * s * wx, 0.05 * s, 0.09 * s))
    for k in range(3): P.box(st, T(0, -0.49 - 0.012 * k, 1.50 + 0.16 * k), ((0.9 - 0.05 * k) * s * wx, 0.03 * s, 0.04 * s))
    P.box(gd, T(0, -0.56, 1.58), (0.07 * s, 0.07 * s, 0.17 * s))                                                        # uraeus
    P.box(gd, T(0, -0.56, 1.70), (0.12 * s, 0.07 * s, 0.05 * s))
    Z(0, 0.58, 0.15, 0.82, 0.30, 2.0, 0.04)                                                                              # nemes tail slab behind
    for sx in (-1, 1):                                                                                                  # flat lappets
        P.hull(sa, [T(*p) for p in ((sx * 0.46, -0.30, 1.30), (sx * 0.80, -0.30, 1.30), (sx * 0.46, 0.45, 1.30), (sx * 0.80, 0.45, 1.30),
                                       (sx * 0.46, -0.34, -lap), (sx * 0.90, -0.34, -lap), (sx * 0.46, 0.45, -lap), (sx * 0.90, 0.45, -lap))])
        n = int((1.3 + lap) / 0.19)
        for q in range(n):
            z = 1.18 - q * 0.19; lx = 0.64 + 0.015 * (1.3 - z) / 1.0
            P.box(st, T(sx * (lx + 0.02), -0.30 - 0.04 * (1.3 - z) / (1.3 + lap) - 0.008, z), (0.30 * s * wx, 0.03 * s, 0.05 * s))


def cavetto(bm, cx, cy, z, w, d, h, flare, n=6):
    """Egyptian cavetto cornice: stacked frustums whose outward flare follows a quarter circle (concave coving), then a flat abacus."""
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        o0 = flare * (1 - math.cos(t0 * math.pi / 2)); o1 = flare * (1 - math.cos(t1 * math.pi / 2))
        P.frustum(bm, (cx, cy, z + h * t0), w + 2 * o0, d + 2 * o0, w + 2 * o1, d + 2 * o1, h / n)


# ---------------------------------------------------------------------------------------------- SPHINX
def tube(bm, pts, r0, r1, seg=8):
    """Swept round tube along a polyline (radius r0 -> r1); rings are built in the plane perpendicular to the local tangent."""
    rings = []; n = len(pts)
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized(); up = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
        u = t.cross(up).normalized(); v = t.cross(u).normalized(); r = r0 + (r1 - r0) * i / (n - 1)
        rings.append([p + (u * math.cos(a) + v * math.sin(a)) * r for a in (k / seg * math.tau for k in range(seg))])
    loft(bm, rings)


def sphinx():
    """Recumbent sphinx facing -Y, built for a SILHOUETTE that reads at 60 m: smooth lofted lion body (low back sloping from the shoulders to raised haunches), forward-stretched
    paws with chiselled toes, a swept tail curling round the haunch, a sculpted carved face (brow, nose, lips, chin) under a flared nemes whose lappets and rear cloth fan out to the
    shoulders, and a stepped stone plinth of chamfered courses. ~6 x 12.6 x 7.6 m."""
    h = H(); sa = h.get("Sandstone", False); st = h.get("Strata", False); sm = h.get("Sandstone"); smst = h.get("Strata")
    # stepped plinth: three chamfered courses with a dark joint line between each (stone, not planks)
    cb(sa, (0, 0.5, 0.3), (6.2, 12.8, 0.6), 0.10); P.box(st, (0, 0.5, 0.62), (5.9, 12.5, 0.06))
    cb(sa, (0, 0.6, 0.95), (5.6, 12.0, 0.6), 0.10); P.box(st, (0, 0.6, 1.27), (5.3, 11.7, 0.06))
    PZ = 1.3
    # body: superellipse rings along Y (y, half width, z bottom, z top): chest, withers, sloping back, raised haunches, rump
    prof = [(-2.3, 0.75, 0.0, 1.6), (-1.9, 1.15, 0.0, 2.7), (-1.2, 1.35, 0.0, 3.3), (0.0, 1.35, 0.0, 3.0), (1.3, 1.3, 0.0, 2.45), (2.6, 1.45, 0.0, 2.2), (3.8, 1.75, 0.0, 2.75),
            (4.9, 1.7, 0.0, 2.7), (5.8, 1.35, 0.0, 2.0), (6.3, 0.8, 0.0, 1.2)]
    loft(sm, [ring_xz(0, y, PZ + (zb + zt) / 2, w, (zt - zb) / 2, 2.4, 20) for (y, w, zb, zt) in prof])
    for x in (-1, 1):
        ball(sm, (x * 1.45, 4.1, PZ + 1.35), (0.85, 1.9, 1.35), sub=2, noise=0.0)               # raised haunch / thigh
        ball(sm, (x * 1.25, -0.6, PZ + 1.9), (0.7, 1.4, 1.5), sub=2)                           # shoulder
        # foreleg + paw stretched forward: lofted along -Y, flat paw with three chiselled toes
        loft(sm, [ring_xz(x * 1.05, y, PZ + zc, rx, rz, 2.4, 12) for (y, rx, zc, rz) in ((-1.0, 0.62, 0.95, 0.95), (-2.4, 0.5, 0.62, 0.62), (-3.9, 0.46, 0.46, 0.46), (-5.0, 0.48, 0.38, 0.38), (-5.6, 0.44, 0.3, 0.3))])
        for t in (-0.3, 0.0, 0.3): ball(smst if t == 0 else sm, (x * 1.05 + t, -5.45, PZ + 0.26), (0.13, 0.42, 0.26), sub=1)
        P.box(st, (x * 1.05, -4.2, PZ + 0.92 * 0.5), (0.92, 0.05, 0.05))                       # wrist band
        loft(sm, [ring_xz(x * 1.55, y, PZ + 0.4, 0.6, 0.4, 2.4, 10) for y in (4.6, 5.4, 6.1)])  # hind paw tucked under the haunch edge
    # tail: root at the rump, sweeping out and round in a curl on the plinth beside the right haunch
    pts = []
    for i in range(16):
        t = i / 15; a = t * 3.6
        pts.append(Vector((0.3 + 1.25 * t + 0.85 * math.sin(a) * 0.55, 6.1 + 0.9 * math.sin(t * 2.4), PZ + 0.95 * (1 - t) ** 1.5 + 0.22 + 0.0 * t)))
    tube(smst, pts, 0.28, 0.2)
    for k in range(4): ball(smst, Vector((1.95 + 0.05 * k, 5.4 - 0.02 * k, PZ + 0.45)), (0.24, 0.24, 0.2), sub=1)   # tail tuft
    for i in range(5): P.box(st, (0, 4.8 - i * 1.15, PZ + 2.2 + 0.4 * math.exp(-((i - 3.5) / 2) ** 2) + 0.3 * (i < 2)), (2.2, 0.05, 0.05))
    # head: sculpted face under the nemes; flared nemes cloth + broad lappets down to the shoulders
    HY, HZ, S = -1.7, PZ + 2.7, 1.75
    pharaoh_head(h, 0.0, HY, HZ, S, lappet_len=1.5)
    def T(x, y, z): return (x * S, HY + y * S, HZ + z * S)
    for sx in (-1, 1):
        P.hull(sa, [T(*p) for p in ((sx * 0.52, -0.22, 1.35), (sx * 0.75, -0.22, 1.35), (sx * 0.52, 0.55, 1.35), (sx * 0.75, 0.55, 1.35),
                                      (sx * 0.80, -0.25, -0.55), (sx * 1.30, -0.25, -0.5), (sx * 0.80, 0.55, -0.55), (sx * 1.30, 0.55, -0.5))])    # flared nemes wing: stops at the chest
        for q in range(5):
            z = 1.0 - q * 0.33; f = (1.35 - z) / 1.9; x0 = 0.66 + 0.4 * f; ww = 0.27 + 0.2 * f
            P.box(st, T(sx * x0, -0.265 - 0.04 * f, z), (ww * 0.8 * S, 0.03 * S, 0.06 * S))
    P.hull(sa, [T(*p) for p in ((-0.55, 0.3, 1.8), (0.55, 0.3, 1.8), (-1.3, 0.5, -0.5), (1.3, 0.5, -0.5), (-0.55, 0.62, 1.8), (0.55, 0.62, 1.8), (-1.3, 0.7, -0.5), (1.3, 0.7, -0.5))])  # rear cloth: trapezoid, wide at the base
    P.box(st, T(0, -0.55, 1.28), (1.1 * S, 0.05 * S, 0.08 * S))
    collar(h, 0.0, HY - 0.55 * 0.0 - 0.9, HZ - 0.05, 1.05, 0.55, width=0.3, thick=0.2, rows=2)
    return h.finish("sphinx")


# ---------------------------------------------------------------------------------------------- COLOSSUS
def colossus():
    """Seated pharaoh, 7.5 x ~9 x ~11.5 m: hard-edged plinth/throne, lofted (smooth) torso, thighs, shins and arms, collar, and a sculpted head with pleated nemes, lappets and beard."""
    h = H(); f = lambda r: h.get(r, False); sa = f("Sandstone"); st = f("Strata"); hb = f("Hiero"); gd = f("Gold"); sm = h.get("Sandstone")
    P.frustum(st, (0, 0, 0), 7.5, 8.5, 7.0, 8.0, 1.8)
    P.hull(sa, [(x * 2.6, y, z) for x in (-1, 1) for (y, z) in ((3.4, 1.8), (3.4, 4.2), (-2.6, 4.2), (-2.6, 1.8))])        # seat block
    P.hull(sa, [(x * 2.2, y, z) for x in (-1, 1) for (y, z) in ((3.4, 4.2), (3.4, 9.8), (2.2, 10.0), (2.2, 4.2))])         # throne back
    for x in (-1, 1):
        loft(sm, [ring_xz(x * 1.05, y, cz, rx, rz, 2.4, 14) for (y, rx, rz, cz) in ((0.9, 0.85, 0.8, 4.9), (-0.6, 0.8, 0.7, 4.95), (-2.2, 0.68, 0.58, 4.85), (-3.0, 0.6, 0.55, 4.7), (-3.15, 0.45, 0.4, 4.6))])   # thigh
        loft(sm, [ring_xy(x * 1.05, -3.0 - 0.1 * t, 4.7 - 2.75 * t, 0.58 - 0.1 * t, 0.52 - 0.06 * t, 2.4, 12) for t in (0, 0.25, 0.55, 0.85, 1.0)])            # shin
        P.box(st, (x * 1.05, -3.55, 2.0), (1.5, 2.0, 0.4))                                                                                                  # foot slab
        for t in (-1.5, -0.5, 0.5, 1.5): ball(h.get("Strata"), (x * 1.05 + t * 0.3, -4.5, 2.1), (0.17, 0.3, 0.18), sub=1)                                  # toes
        loft(sm, [ring_xy(x * (2.15 + 0.05 * t), 0.4 - 0.3 * t, 7.5 - 2.0 * t, 0.55 - 0.1 * t, 0.5 - 0.08 * t, 2.2, 12) for t in (0, 0.3, 0.7, 1.0)])         # upper arm
        loft(sm, [ring_xz(x * (2.05 - 0.65 * t), 0.2 - 1.9 * t, 5.5 - 0.15 * t, 0.46 - 0.08 * t, 0.42 - 0.07 * t, 2.2, 12) for t in (0, 0.3, 0.7, 1.0)])      # forearm onto the knee
        ball(sm, (x * 1.4, -1.85, 5.35), (0.38, 0.5, 0.3), sub=2)                                                                                            # hand
    loft(sm, [ring_xy(0, 0.55, z, rx, ry, 2.6, 18) for (z, rx, ry) in ((4.2, 1.7, 1.1), (5.0, 1.45, 1.0), (5.8, 1.45, 1.0), (6.8, 1.95, 1.1), (7.7, 2.15, 1.05), (8.1, 1.2, 0.9))])   # torso
    P.box(st, (0, -0.5, 5.15), (2.9, 0.16, 0.34))                                                                  # belt
    P.hull(sa, [(x * w, y, z) for (x, w) in ((-1, 1.1), (1, 1.1)) for (y, z) in ((-0.4, 5.0), (-2.6, 5.5), (-2.6, 5.15), (-0.4, 4.2))])   # shendyt apron
    for i in range(7): P.box(st, (-1.0 + i * 0.33, -2.55, 5.32), (0.07, 0.1, 0.3))
    collar(h, 0.0, -0.6, 7.72, 1.0, 0.45, width=0.26, thick=0.2, rows=3)
    block_head(h, 0.0, -0.0, 7.95, 1.7, lap=0.85)
    P.glyphs(hb, -3.4, 3.4, 0.4, 1.4, -4.25, random.Random(5), rows=1)
    return h.finish("colossus")


# ---------------------------------------------------------------------------------------------- GATE
def gate():
    """Pylon gateway straddling the road: two 17 m tapered pylons with roll mouldings + cavetto cornices, ONE solid carved lintel block (9.8-12.4 m) with its own cornice, torus roll and a
    winged sun disc in raised relief. 23 x 5 x ~18 m, 14 m clear opening along X, passage along Y."""
    rnd = random.Random(9); h = H(); sa = h.get("Sandstone", False); st = h.get("Strata", False); hb = h.get("Hiero", False); gd = h.get("Gold")
    for x in (-1, 1):
        cx = x * 9.0
        P.frustum(sa, (cx, 0, 0), 5.0, 4.5, 3.9, 3.6, 17.0)
        P.box(st, (cx, 0, 0.5), (5.4, 4.9, 1.0))
        cavetto(sa, cx, 0, 17.0, 3.8, 3.5, 1.1, 0.55)
        P.box(st, (cx, 0, 18.25), (4.9, 4.6, 0.3))
        P.glyphs(h.get("Strata", False), cx - 1.5, cx + 1.5, 3.0, 14.6, -2.07, rnd, rows=6, cell=0.45, depth=0.05)
        for i in range(4): P.box(st, (cx + (i - 1.5) * 0.8, -2.06, 15.9), (0.5, 0.08, 0.9))
        for sy in (-1, 1): P.box(sa, (cx, sy * 2.2, 14.8), (3.2, 0.25, 0.25))
    P.box(sa, (0, 0, 11.1), (14.4, 3.6, 2.6))                                                        # the lintel: one solid block, passes into both pylons
    P.box(st, (0, 0, 9.75), (14.2, 3.8, 0.3))
    for ey in (-1, 1): P.box(st, (0, ey * 1.82, 12.55), (14.6, 0.38, 0.38))                          # torus roll under the cornice
    cavetto(sa, 0, 0, 12.4, 14.6, 3.6, 1.5, 0.75); P.box(st, (0, 0, 14.0), (16.4, 5.2, 0.3))
    P.glyphs(h.get("Strata", False), -6.6, 6.6, 10.1, 11.4, -1.82, rnd, rows=1, cell=0.4, depth=0.05)
    # winged sun disc, raised relief on the front of the lintel (solid forms, not sheets)
    bm = bmesh.new(); D.lathe(bm, [(0, 1.1), (0.14, 1.07), (0.3, 0.78), (0.3, 0.0)], 20, cap_top=False)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=__import__('mathutils').Euler((math.pi / 2, 0, 0)).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, -1.8, 11.1), verts=bm.verts)
    m = {v: gd.verts.new(v.co) for v in bm.verts}
    for f in bm.faces: gd.faces.new([m[v] for v in f.verts])
    bm.free()
    for sx in (-1, 1):
        for i in range(7):                                                                          # layered feathers, long at the base, shorter above
            L = 4.2 - 0.38 * i; P.box(gd, (sx * (1.4 + L / 2), -1.92 - i * 0.012, 11.75 - i * 0.2), (L, 0.18, 0.2))
        for i in range(4): P.box(gd, (sx * (1.4 + 1.6 + i * 0.7), -1.92, 10.6 - i * 0.04), (0.5, 0.16, 0.7 - 0.05 * i))
    return h.finish("gate")


# ---------------------------------------------------------------------------------------------- OBELISK
def glyph_mark(bm, rnd, x, z, w, hh, d, yf):
    """One small hieroglyph-like relief mark (bar, cross, ring, zig, bird-ish) standing d proud of a face at y=yf (face looks -Y)."""
    kind = rnd.choice(("bar", "cross", "ring", "zig", "bird", "bar"))
    if kind == "bar": parts = [(0, 0, w * 0.5, hh)]
    elif kind == "cross": parts = [(0, 0, w * 0.4, hh), (0, hh * 0.15, w * 1.3, hh * 0.22)]
    elif kind == "ring": parts = [(0, hh * 0.4, w * 1.2, hh * 0.2), (0, -hh * 0.4, w * 1.2, hh * 0.2), (-w * 0.5, 0, w * 0.3, hh), (w * 0.5, 0, w * 0.3, hh)]
    elif kind == "zig": parts = [(-w * 0.3, hh * 0.3, w * 0.9, hh * 0.2), (w * 0.3, 0, w * 0.9, hh * 0.2), (-w * 0.3, -hh * 0.3, w * 0.9, hh * 0.2)]
    else: parts = [(0, 0, w * 1.2, hh * 0.35), (w * 0.4, hh * 0.3, w * 0.35, hh * 0.4), (-w * 0.3, -hh * 0.3, w * 0.5, hh * 0.2)]
    for (dx, dz, pw, ph) in parts: P.box(bm, (x + dx, yf - d / 2 + 0.01, z + dz), (pw, d, ph))


def obelisk(height, base, seed, d=0.035):
    """Tapered monolith: stepped plinth, shaft with a framed inscription (two thin raised border strips and two columns of small varied glyph marks, raised 3.5 cm, in the Strata tone: light-on-light, not
    dark window slots), a cartouche, a strata collar and a solid gold pyramidion."""
    rnd = random.Random(seed); h = H(); sa = h.get("Sandstone", False); st = h.get("Strata", False); gd = h.get("Gold", False)
    P.frustum(st, (0, 0, 0), base * 2.4, base * 2.4, base * 2.2, base * 2.2, 0.35); P.frustum(sa, (0, 0, 0.35), base * 2.0, base * 2.0, base * 1.85, base * 1.85, 0.35)
    P.frustum(st, (0, 0, 0.7), base * 1.55, base * 1.55, base * 1.45, base * 1.45, 0.22)
    z0 = 0.92; sh = height * 0.87; wb, wt = base * 1.3, base * 0.78
    P.frustum(sa, (0, 0, z0), wb, wb, wt, wt, sh)
    pyr = wt * 1.15; P.frustum(st, (0, 0, z0 + sh), wt + 0.12, wt + 0.12, wt, wt, 0.12)
    P.frustum(gd, (0, 0, z0 + sh + 0.12), wt, wt, 0.0, 0.0, pyr)
    tap = lambda z: wb + (wt - wb) * (z - z0) / sh
    for face in range(4):
        ang = face * math.pi / 2; gm = bmesh.new(); n = max(4, int(sh / 0.62))
        for i in range(n):
            t = (i + 0.5) / n; z = z0 + 0.7 + t * (sh - 1.9); wid = tap(z)
            if abs(t - 0.45) < 0.04: continue
            for col in (-0.17, 0.17): glyph_mark(gm, rnd, col * wid, z, 0.09 * wid, 0.34, d, -wid / 2)
        for sx in (-0.4, 0.4):                                        # frame strips follow the taper in short segments
            for k in range(6):
                za, zb = z0 + 0.5 + k * (sh - 1.0) / 6, z0 + 0.5 + (k + 1) * (sh - 1.0) / 6; zc = (za + zb) / 2; wd = tap(zc)
                P.box(gm, (sx * wd, -wd / 2 - d / 2 + 0.01, zc), (0.07, d, (zb - za) * 0.98))
        zc = z0 + sh * 0.45; wd = tap(zc)
        P.box(gm, (0, -wd / 2 - d / 2 + 0.01, zc), (wd * 0.5, d, 0.5)); P.box(gm, (0, -wd / 2 - d * 1.5 + 0.01, zc), (wd * 0.36, d, 0.3))   # cartouche
        c, s = math.cos(math.pi / 2 * face), math.sin(math.pi / 2 * face)
        mv = {v: st.verts.new((v.co.x * c - v.co.y * s, v.co.x * s + v.co.y * c, v.co.z)) for v in gm.verts}
        for f in gm.faces:
            try: st.faces.new([mv[v] for v in f.verts])
            except ValueError: pass
        gm.free()
    return h.finish("obelisk")


def obelisk_big(): return obelisk(14.0, 1.5, 1)
def obelisk_small(): return obelisk(6.5, 0.8, 2)


# ---------------------------------------------------------------------------------------------- RUBBLE
def rubble(variant):
    """Placed stack of cut blocks: a base course, a leaning slab, a toppled block and a few chips, interlocked so it reads as a deliberate ruin heap (static MeshCollider in Unity). ~3-4.5 m."""
    rnd = random.Random(60 + variant); h = H(); sa = h.get("Sandstone", False); st = h.get("Strata", False)
    def blk(c, s, yaw, tilt=0.0, role=None): P.box(role or (sa if rnd.random() < 0.7 else st), c, s, yaw=yaw, tilt=tilt)
    W = 1.5 + 0.3 * variant
    for i in range(3):                                                                    # bottom course: three big blocks, slightly offset
        blk((-1.4 + i * 1.45 + rnd.uniform(-0.1, 0.1), rnd.uniform(-0.15, 0.15), 0.45), (1.35, 1.1, 0.9), rnd.uniform(-0.12, 0.12))
    blk((-0.7, 0.05, 1.25), (1.6, 1.05, 0.8), rnd.uniform(-0.15, 0.15))                    # second course straddling the joints
    blk((0.8, 0.0, 1.2), (1.3, 1.0, 0.7), rnd.uniform(-0.2, 0.2))
    if variant != 1: blk((0.0, 0.1, 1.95), (1.4, 1.0, 0.7), 0.15 + 0.2 * variant, tilt=0.0)  # top block
    blk((2.3, 0.9, 0.35), (1.1, 0.9, 0.7), 0.6, tilt=0.0)                                  # toppled neighbour
    blk((-2.2, 0.8, 0.28), (1.0, 0.8, 0.56), -0.5)
    P.box(sa, (1.4 + variant * 0.2, -1.0, 0.45), (0.8, 2.2, 0.28), yaw=0.35, tilt=0.5)    # slab leaning on the course
    for i in range(5): P.box(st, (rnd.uniform(-2.6, 2.8), rnd.uniform(-1.6, 1.6), 0.12), (rnd.uniform(0.25, 0.5), rnd.uniform(0.25, 0.5), 0.24), yaw=rnd.uniform(0, 3))   # chips
    return h.finish(f"rubble_{variant}")


# ---------------------------------------------------------------------------------------------- ROCKS
ROCK_SIZES = {1: (2.9, 2.2, 1.5), 2: (2.2, 1.8, 1.9), 3: (3.4, 1.8, 1.1), 4: (2.9, 2.2, 1.2), 5: (1.8, 1.3, 2.0), 6: (3.6, 2.6, 0.9)}


def rock(seed, size, detail=2, ledges=3, flat_bot=0.55, lumps=1, stretch=1.0):
    """Layered sandstone rock: noisy ellipsoid with soft terracing (ledges), overhanging strata bands and a flat sunk base. Smooth shading, DuneRock/GateStone bands, box UVs."""
    rnd = random.Random(seed); bm = bmesh.new(); parts = []
    for l in range(lumps):
        c = (0, 0, 0) if l == 0 else (rnd.uniform(-0.55, 0.55), rnd.uniform(-0.5, 0.5), -0.3 + 0.15 * l)
        parts.append((c, 1.0 if l == 0 else rnd.uniform(0.45, 0.65)))
    ph = [rnd.uniform(0, 6.28) for _ in range(9)]; fr = [rnd.uniform(1.0, 2.2) for _ in range(3)]
    for (c, sc) in parts:
        t = bmesh.new(); bmesh.ops.create_icosphere(t, subdivisions=detail, radius=1.0)
        for v in t.verts:
            x, y, z = v.co
            w = 1 + 0.20 * math.sin(fr[0] * x * 2.2 + ph[0]) * math.cos(fr[1] * y * 2.2 + ph[1]) + 0.12 * math.sin(fr[2] * z * 2.6 + ph[2] + x * 2) + 0.05 * math.sin(7 * x + 5 * y + ph[3])
            x, y, z = x * w, y * w, z * w
            zq = round(z * ledges) / ledges; z = z + (zq - z) * 0.30                       # soft terraces
            over = 1 + 0.07 * math.sin(z * ledges * math.tau * 0.5 + ph[4])                  # overhanging bands
            x *= over * stretch; y *= over
            z = max(z, -flat_bot)
            if z > 0.55: x *= 1 - 0.25 * (z - 0.55); y *= 1 - 0.25 * (z - 0.55)           # slightly lean top
            v.co = Vector((x * sc + c[0], y * sc + c[1], z * sc + c[2]))
        m = {v: bm.verts.new(v.co) for v in t.verts}
        for f in t.faces: bm.faces.new([m[v] for v in f.verts])
        t.free()
    bm.normal_update(); zs = [v.co.z for v in bm.verts]; lo, hi = min(zs), max(zs); sx, sy, sz = size
    bx = max(abs(v.co.x) for v in bm.verts); by = max(abs(v.co.y) for v in bm.verts)
    for v in bm.verts: v.co = Vector((v.co.x / bx * sx / 2, v.co.y / by * sy / 2, (v.co.z - lo) / (hi - lo) * sz))
    o = C.new_obj("rock", bm, "HeroRock", smooth=True)      # one material: alternating per-face bands made a diamond/pineapple pattern on the icosphere
    j = C.join_all("rock"); box_uv(j, 6.0); return j


def rock_n(n):
    return lambda: rock(200 + n, ROCK_SIZES[n], detail=3, ledges=(2, 3, 3, 2, 4, 2)[n - 1], lumps=(1, 2, 1, 1, 1, 2)[n - 1], stretch=(1, 1, 1.2, 1, 0.9, 1)[n - 1], flat_bot=(0.5, 0.5, 0.55, 0.5, 0.6, 0.4)[n - 1])


def outcrop(): return rock(300, (6.0, 4.0, 3.4), detail=4, ledges=4, lumps=3, flat_bot=0.6)


KIT = dict(Own_Pyramid_Sphinx_01=sphinx, Own_Pyramid_Colossus_01=colossus, Own_Pyramid_Gate_01=gate, Own_Pyramid_Obelisk_01=obelisk_big, Own_Pyramid_Obelisk_02=obelisk_small,
           Own_Pyramid_Rubble_01=lambda: rubble(0), Own_Pyramid_Rubble_02=lambda: rubble(1), Own_Pyramid_Rubble_03=lambda: rubble(2))
ROCKS = {f"Own_Desert_Boulder_0{n}": rock_n(n) for n in range(1, 7)}
ROCKS["Own_Desert_Outcrop_01"] = outcrop


def render_front(out_png, res, target, dist):
    """Workbench sheet from the -Y side (the way the pieces face): front, front-left 3/4, front-right 3/4, side, low front."""
    import tempfile
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = True
    sc.render.resolution_x = sc.render.resolution_y = res; sc.render.image_settings.file_format = 'PNG'
    w = bpy.data.worlds.new("w"); w.color = (0.55, 0.62, 0.7); sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 50
    tgt = Vector(target); d = dist
    views = [(0, -d, d * .1), (-d * .7, -d * .7, d * .25), (d * .7, -d * .7, d * .25), (d, 0, d * .1), (0, -d * .8, -d * .1)]
    tmp = tempfile.mkdtemp(); files = []
    for i, (x, y, z) in enumerate(views):
        cam.location = tgt + Vector((x, y, z)); cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{tmp}/{i}.png"; bpy.ops.render.render(write_still=True); files.append(sc.render.filepath)
    imgs = [bpy.data.images.load(f) for f in files]; rows = [[] for _ in range(res)]
    for im in imgs:
        p = list(im.pixels)
        for r in range(res): rows[r].extend(p[r * res * 4:(r + 1) * res * 4])
    sheet = bpy.data.images.new("sheet", res * len(imgs), res); sheet.pixels = [v for r in rows for v in r]
    os.makedirs(os.path.dirname(out_png), exist_ok=True); sheet.filepath_raw = out_png; sheet.file_format = 'PNG'; sheet.save()


def run(builders, family, only):
    """Like common.run_assets but MERGES into the family manifest and exports only the requested names (other FBXs stay byte-identical)."""
    out_dir = f"{C.root()}/Assets/_Project/Art/Own/{family}"; sheet_dir = f"{C.root()}/Logs/blender/Hero"
    mp = f"{out_dir}/manifest.json"; manifest = json.load(open(mp)) if os.path.exists(mp) else {}
    for name, fn in builders.items():
        if only and name.split("_", 2)[-1] not in only and name not in only: continue
        C.reset(); o = fn(); o.name = name; C.ground(o); r = C.report(o); manifest[name] = r
        C.export_fbx(f"{out_dir}/{name}.fbx")
        C.render_sheet(f"{sheet_dir}/{name}.png", target=(0, 0, r["size_m"][2] / 2), dist=max(r["size_m"]) * 2.4 + 0.5)
        if os.environ.get("CLOSE"):   # CLOSE=x,y,z,dist -> an extra sheet framed on that point (head close-ups)
            x, y, z, d = [float(v) for v in os.environ["CLOSE"].split(",")]; render_front(f"{sheet_dir}/{name}_close.png", 400, (x, y, z), d)
        print("ASSET", json.dumps(r))
    json.dump(manifest, open(mp, "w"), indent=1)


if __name__ == "__main__":
    only = [s for s in os.environ.get("ONLY", "").split(",") if s]
    run(KIT, "Pyramid", only); run(ROCKS, "Desert", only)
