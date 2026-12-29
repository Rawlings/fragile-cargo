"""Original cargo and camp props (crates, plank, rope coil, sacks, ladder). Run:
  ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_cargo.py
Roles: Wood, WoodDark, Metal, Rope, Burlap. Everything seeded and deterministic."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, Euler

def bx(name, role, c, s, rot=(0, 0, 0), bev=0.0):
    o = C.box(name, role, c, s, bevel=0, rot=rot)
    return C.bevelled(o, bev, 1) if bev > 0 else o

def rz(v, a):
    return Vector((v[0] * math.cos(a) - v[1] * math.sin(a), v[0] * math.sin(a) + v[1] * math.cos(a), v[2]))

_DIRS = {'-x': (-1, 0, 0), '+x': (1, 0, 0), '-y': (0, -1, 0), '+y': (0, 1, 0), '-z': (0, 0, -1), '+z': (0, 0, 1)}

def pb(name, role, c, s, rot=(0, 0, 0), drop=(), cham=0.0, mode='v'):
    """Budget box: optional chamfer ('v' vertical edges, 'top' upper ring) and dropped (hidden) faces given in local axes ('-z', '+x'...)."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0); bmesh.ops.scale(bm, vec=s, verts=bm.verts)
    if cham > 0:
        if mode == 'v': es = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) > 1e-6]
        else: es = [e for e in bm.edges if e.verts[0].co.z > 0 and e.verts[1].co.z > 0]
        bmesh.ops.bevel(bm, geom=es, offset=cham, segments=1, affect='EDGES')
    kill = []
    for f in bm.faces:
        for d in drop:
            if f.normal.dot(Vector(_DIRS[d])) > 0.95: kill.append(f); break
    bmesh.ops.delete(bm, geom=kill, context='FACES_ONLY')
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Euler(rot).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    return C.new_obj(name, bm, role, smooth=False)

def poly(name, role, pts, smooth=False):
    bm = bmesh.new(); vs = [bm.verts.new(p) for p in pts]; bm.faces.new(vs)
    return C.new_obj(name, bm, role, smooth=smooth)

def nail(pos, n, role="Metal", r=0.011, h=0.009):
    """3-sided pyramid nail head pointing along n."""
    n = Vector(n).normalized(); u = n.cross(Vector((0, 0, 1)))
    u = u.normalized() if u.length > 1e-4 else Vector((1, 0, 0)); v = n.cross(u); pos = Vector(pos)
    bm = bmesh.new(); ap = bm.verts.new(pos + n * h)
    b = [bm.verts.new(pos + (u * math.cos(k * 2.094 + 0.5) + v * math.sin(k * 2.094 + 0.5)) * r) for k in range(3)]
    for k in range(3): bm.faces.new((b[k], b[(k + 1) % 3], ap))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return C.new_obj("Nail", bm, role, smooth=False)

def crate(o=(0, 0, 0), w=0.8, d=0.8, h=0.7, a=0.0, var=1, slats=3, ybrace=True, nails=True, stencil=True, brace=True):
    """Slatted crate: chamfered corner posts proud of recessed slats (dark core shows in the gaps), nail heads, chamfered lid + battens,
    diagonal braces, -Y stencil panel; var 2 adds rope handles, var 3 metal brackets."""
    ox, oy, oz = o; O = Vector((ox, oy, oz))
    def P(x, y, z): return O + rz((x, y, z), a)
    R = (0, 0, a); p = 0.07; t = 0.028
    for sx in (-1, 1):
        for sy in (-1, 1):
            pb("Post", "WoodDark", P(sx * (w / 2 - p / 2), sy * (d / 2 - p / 2), h / 2), (p, p, h), R, ('-z',), 0.012)
    pb("Floor", "Wood", P(0, 0, 0.05), (w - 0.02, d - 0.02, 0.03), R, ('+z',))
    pb("Core", "WoodDark", P(0, 0, h / 2), (w - 0.068, d - 0.068, h - 0.1), R, ('+z', '-z'))
    pb("Lid", "Wood", P(0, 0, h - 0.015), (w - 0.01, d - 0.01, 0.03), R, ('-z',), 0.008, 'top')
    for sx in (-1, 1):
        pb("Batten", "WoodDark", P(sx * (w / 2 - 0.16), 0, h + 0.005), (0.06, d - 0.02, 0.02), R, ('-z',))
    z0, z1 = 0.08, h - 0.04; n = slats; gap = 0.016; sh = (z1 - z0 - gap * (n - 1)) / n
    nx = w / 2 - p - 0.045; ny = d / 2 - p - 0.045
    for i in range(n):
        zc = z0 + sh / 2 + i * (sh + gap); jit = 0.004 * math.sin(i * 2.7 + w * 9)
        for sy in (-1, 1):
            pb("SlatY", "Wood", P(0, sy * (d / 2 - t / 2 - 0.004 + jit * 0.5), zc), (w - 2 * p + 0.01, t, sh), R, ('-y' if sy > 0 else '+y', '-x', '+x'))
            if nails:
                for k in (-1, 1): nail(P(k * nx, sy * (d / 2 - 0.004 + jit * 0.5), zc), rz((0, sy, 0), a))
        for sx in (-1, 1):
            pb("SlatX", "Wood", P(sx * (w / 2 - t / 2 - 0.004 - jit * 0.5), 0, zc), (t, d - 2 * p + 0.01, sh), R, ('-x' if sx > 0 else '+x', '-y', '+y'))
            if nails:
                for k in (-1, 1): nail(P(sx * (w / 2 - 0.004 - jit * 0.5), k * ny, zc), rz((sx, 0, 0), a))
    if brace:
        L = math.hypot(d - 2 * p, z1 - z0) * 0.98; ang = math.atan2(z1 - z0, d - 2 * p)
        for sx in (-1, 1):
            pb("BraceX", "WoodDark", P(sx * (w / 2 - 0.004), 0, (z0 + z1) / 2), (0.016, 0.055, L), (sx * ang * -1, 0, a), ('-x' if sx > 0 else '+x',))
        L2 = math.hypot(w - 2 * p, z1 - z0) * 0.98; ang2 = math.atan2(z1 - z0, w - 2 * p)
        if ybrace: pb("BraceY", "WoodDark", P(0, d / 2 - 0.004, (z0 + z1) / 2), (L2, 0.016, 0.055), (0, -ang2, a), ('-y',))
    if stencil:  # painted panel with an up-arrow and two text bars on the -Y face
        yy = -(d / 2 - 0.004) - 0.006; pw = min(w * 0.42, 0.3); ph = min(h * 0.4, 0.22); zc = h * 0.5
        def Q(x, z): return P(x, yy, z)
        poly("Stencil", "Rope", [Q(-pw / 2, zc - ph / 2), Q(pw / 2, zc - ph / 2), Q(pw / 2, zc + ph / 2), Q(-pw / 2, zc + ph / 2)])
        yy -= 0.002
        poly("Glyph", "WoodDark", [Q(-0.02, zc - ph * 0.12), Q(0.02, zc - ph * 0.12), Q(0.02, zc + ph * 0.12), Q(-0.02, zc + ph * 0.12)])
        poly("Glyph", "WoodDark", [Q(-0.055, zc + ph * 0.12), Q(0.055, zc + ph * 0.12), Q(0, zc + ph * 0.36)])
        for zz in (-0.3, -0.42):
            poly("Glyph", "WoodDark", [Q(-pw * 0.38, zc + ph * zz), Q(pw * 0.38, zc + ph * zz), Q(pw * 0.38, zc + ph * zz + 0.018), Q(-pw * 0.38, zc + ph * zz + 0.018)])
    if var == 2:  # rope loop handles on the X faces near the top
        for sx in (-1, 1):
            x = sx * (w / 2 + 0.012)
            pb("Slot", "WoodDark", P(sx * (w / 2 + 0.003), 0, h - 0.17), (0.012, 0.17, 0.06), R, ('-x' if sx > 0 else '+x',))
            bx("Hand", "Rope", P(x, 0, h - 0.19), (0.026, 0.17, 0.026), (0, 0, a))
            for sy in (-1, 1):
                bx("HandL", "Rope", P(x, sy * 0.085, h - 0.14), (0.026, 0.026, 0.1), (0, 0, a))
    if var == 3:  # metal corner brackets
        for sx in (-1, 1):
            for sy in (-1, 1):
                pb("Brk", "Metal", P(sx * (w / 2 - 0.045), sy * (d / 2 + 0.002), h - 0.09), (0.09, 0.008, 0.12), R, ('-y' if sy > 0 else '+y',))
                nail(P(sx * (w / 2 - 0.045), sy * (d / 2 + 0.006), h - 0.09), rz((0, sy, 0), a), r=0.014, h=0.01)

def tint(o):
    """Vertex-colour (CORNER) shading: burlap weave bands + low AO, wood grain streaks. Subtle multipliers of the role colour."""
    me = o.data; ca = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER'); i = 0
    for pg in me.polygons:
        role = me.materials[pg.material_index].name if pg.material_index < len(me.materials) else ""
        for li in pg.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co; c = 1.0
            h = ((int(math.floor(v.x * 31)) * 73856093) ^ (int(math.floor(v.y * 31)) * 19349663) ^ (int(math.floor(v.z * 31)) * 83492791)) & 255
            if role == "Burlap":
                c = 0.90 + 0.06 * ((int(math.floor(v.z * 34)) + int(math.floor(v.x * 34 + v.y * 34))) & 1) + 0.04 * (h / 255.0)
                c *= 0.82 + 0.18 * min(1.0, max(0.0, v.z) / 0.18 + 0.3)
            elif role in ("Wood", "WoodDark"):
                c = 0.92 + 0.08 * math.sin(v.y * 90 + v.z * 40 + v.x * 11) + 0.03 * (h / 255.0)
            elif role == "Rope":
                c = 0.9 + 0.1 * math.sin(v.x * 120 + v.y * 120) * 0.5 + 0.05 * (h / 255.0)
            ca.data[li].color = (min(c, 1.0), min(c, 1.0), min(c, 1.0), 1.0)
    return o

def flat(o):
    for q in o.data.polygons: q.use_smooth = False
    return tint(o)

def b_crate1():
    crate(w=0.85, d=0.85, h=0.75, var=1, ybrace=False); return flat(C.join_all("c"))
def b_crate2():
    crate(w=0.7, d=0.7, h=0.7, var=2, slats=3); return flat(C.join_all("c"))
def b_crate3():
    crate(w=1.0, d=0.5, h=0.4, var=3, slats=2); return flat(C.join_all("c"))
def b_preset():
    crate((0, 0, 0), 0.85, 0.85, 0.7, 0.0, 1, 2, nails=False)
    crate((0.95, 0.05, 0), 0.7, 0.7, 0.6, 0.12, 2, 2, nails=False, stencil=False)
    crate((0.15, 0.0, 0.7), 0.6, 0.6, 0.5, 0.45, 3, 2, nails=False, stencil=False, brace=False)
    return flat(C.join_all("c"))

def b_plank():
    """Weathered plank: chamfered long edges (grain direction), warp/twist, ragged split end, dark grain lines, cracks, a knot, nails."""
    rnd = random.Random(5); N = 10; L, W, T = 2.4, 0.25, 0.04; ch = 0.007
    def zt(x, y):
        u = (x + L / 2) / L; return T / 2 + 0.012 * math.sin(u * math.pi * 1.2) + y * 0.05 * (u - 0.5)
    bm = bmesh.new(); rings = []
    for i in range(N + 1):
        x = -L / 2 + L * i / N; u = i / N
        warp = 0.012 * math.sin(u * math.pi * 1.2); tw = 0.05 * (u - 0.5)
        wv = 1 + rnd.uniform(-0.015, 0.015); off = 0.008 if i % 3 == 0 else 0
        if i == N: wv *= 0.97; x += 0.015
        w2 = W / 2 * wv; ring = []
        for (yy, zz) in ((-w2 + ch, -T / 2), (w2 - ch, -T / 2), (w2, -T / 2 + ch), (w2, T / 2 - ch), (w2 - ch, T / 2), (-w2 + ch, T / 2), (-w2, T / 2 - ch), (-w2, -T / 2 + ch)):
            yy += off; z = zz + warp + yy * tw
            if i >= N - 1: z += rnd.uniform(-0.004, 0.004) * (2 if i == N else 1)
            ring.append(bm.verts.new((x, yy, z)))
        rings.append(ring)
    for i in range(N):
        for k in range(8): bm.faces.new((rings[i][k], rings[i + 1][k], rings[i + 1][(k + 1) % 8], rings[i][(k + 1) % 8]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    C.new_obj("Plank", bm, "Wood", smooth=False)
    def strip(x0, x1, y0, y1, w0, w1, role="WoodDark", lift=0.0012):
        poly("Mark", role, [(x0, y0 - w0 / 2, zt(x0, y0) + lift), (x1, y1 - w1 / 2, zt(x1, y1) + lift), (x1, y1 + w1 / 2, zt(x1, y1) + lift), (x0, y0 + w0 / 2, zt(x0, y0) + lift)])
    for (x0, x1, y0, y1) in ((-0.9, 0.5, -0.06, -0.05), (-0.3, 1.1, 0.075, 0.09), (0.2, 0.9, -0.09, -0.1)):
        strip(x0, x1, y0, y1, 0.004, 0.002)      # grain lines
    strip(-0.55, -0.2, 0.02, 0.035, 0.007, 0.002, lift=0.002)   # crack
    strip(L / 2 + 0.015, L / 2 - 0.4, 0.01, 0.045, 0.014, 0.002, lift=0.002)  # split from the end
    strip(0.65, 0.85, 0.0, -0.025, 0.006, 0.002, lift=0.002)
    kx, ky = 0.35, 0.03   # knot
    poly("Knot", "WoodDark", [(kx + 0.026 * math.cos(k * 1.0472), ky + 0.017 * math.sin(k * 1.0472), zt(kx, ky) + 0.002) for k in range(6)])
    for xn, yn in ((-1.05, -0.07), (-1.05, 0.07), (1.05, -0.07), (1.05, 0.07)):
        nail((xn, yn, zt(xn, yn) + 0.0005), (0, 0, 1), r=0.012, h=0.008)
    return flat(C.join_all("p"))

def b_rope():
    """Heavy 3-strand hawser (6-sided, twisted lobes): flat 2-layer coil on the ground, a loose tail snaking out with a whipped, frayed end."""
    r = 0.044; sides = 6; per = 10; R0 = 0.27; pitch = 0.088; turns = 2.3; pts = []; whip = None
    for i in range(7):   # loose tail on the ground, ends at the outer start of the coil, arriving from -Y
        u = i / 7.0; pts.append(Vector((R0 + 0.16 * math.sin(u * math.pi * 0.9) * (1 - u * 0.2), -0.37 * (1 - u), r * 0.92)))
    for i in range(int(turns * per) + 1):   # layer 1 spirals inwards
        t = i / per; ang = t * 2 * math.pi; R = R0 - pitch * t + 0.006 * math.sin(t * 3.1)
        pts.append(Vector((R * math.cos(ang), R * math.sin(ang), r)))
    t1 = turns; z2 = r + 2 * r * 0.86
    for i in range(1, int(1.0 * per) + 1):   # climbs onto layer 2 and spirals outwards
        t = i / per; k = min(1.0, t / 0.45); k = k * k * (3 - 2 * k)
        ang = (t1 + t) * 2 * math.pi; R = (R0 - pitch * t1) + (pitch * 1.25) * t + 0.01
        pts.append(Vector((R * math.cos(ang), R * math.sin(ang), r + (z2 - r) * k)))
    bm = bmesh.new(); rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]); d.normalize()
        u = d.cross(Vector((0, 0, 1))); u = u.normalized() if u.length > 1e-4 else Vector((1, 0, 0)); v = u.cross(d)
        rr = r * (0.9 if i == 0 else 1.0); ring = []
        for k in range(sides):
            q = k / sides * 2 * math.pi + i * 0.55; m = 1 + 0.13 * math.cos(3 * q)
            ring.append(bm.verts.new(p + u * (rr * m * math.cos(q)) + v * (rr * m * math.sin(q))))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides): bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]))
    bm.faces.new(rings[-1])
    # frayed tip: a fan of thin splayed strands past the first ring
    d0 = (pts[0] - pts[1]).normalized(); rnd = random.Random(11)
    base = [rings[0][k] for k in range(sides)]
    bm.faces.new(base[::-1])
    for k in range(3):
        a0 = k * 2.094 + 0.4; side = Vector((-d0.y, d0.x, 0))
        c = pts[0] + d0 * 0.012 + side * (0.014 * math.cos(a0)) + Vector((0, 0, 0.012 * math.sin(a0)))
        tp = c + d0 * rnd.uniform(0.05, 0.085) + side * rnd.uniform(-0.04, 0.04) + Vector((0, 0, -0.012))
        tp.z = max(tp.z, 0.008)
        bs = [bm.verts.new(c + side * (0.009 * math.cos(q)) + Vector((0, 0, 0.009 * math.sin(q)))) for q in (0.0, 2.094, 4.188)]
        ap = bm.verts.new(tp)
        for j in range(3): bm.faces.new((bs[j], bs[(j + 1) % 3], ap))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    C.new_obj("Coil", bm, "Rope")
    # whipping band (dark twine) just behind the fray
    wb = bmesh.new(); pa, pbn = pts[1] + (pts[0] - pts[1]) * 0.3, pts[0]
    d = (pbn - pa).normalized(); u = d.cross(Vector((0, 0, 1))).normalized(); v = u.cross(d); rg = []
    for e in (pa, pa + d * 0.03):
        rg.append([wb.verts.new(e + (u * math.cos(q) + v * math.sin(q)) * r * 1.22) for q in [j / 7 * 6.2832 for j in range(7)]])
    for k in range(7): wb.faces.new((rg[0][k], rg[0][(k + 1) % 7], rg[1][(k + 1) % 7], rg[1][k]))
    bmesh.ops.recalc_face_normals(wb, faces=wb.faces[:])
    C.new_obj("Whip", "WoodDark" and wb, "WoodDark")
    return flat(C.join_all("r"))

def sack_part(prof, segs=10, seed=0, sx=1.0, sy=0.85, lean=(0, 0), center=(0, 0, 0), yaw=0.0, scale=1.0, lying=False, drape=0.0, roll=0.0, tie_z=None, tie_r=None):
    """Plump sack along local Z from a profile [(z, r, fold, e, squash)]: superellipse section (e<1 squarish), vertical seam ridge, wrinkle folds,
    flared gathered frill above the tie. lying=True lays the long axis along Y; drape sags the ends; roll twists about the axis."""
    rnd = random.Random(seed); bm = bmesh.new(); rings = []; cy, sy_ = math.cos(yaw), math.sin(yaw)
    def T(x, y, z):
        if lying:
            cr, sr = math.cos(roll), math.sin(roll); x, y = x * cr - y * sr, x * sr + y * cr
            x, y, z = x, z, -y; z -= drape * (y / 0.4) ** 2
        x, y, z = x * scale, y * scale, z * scale
        return Vector((center[0] + x * cy - y * sy_, center[1] + x * sy_ + y * cy, center[2] + z))
    for j, (z, r, f, e, sq) in enumerate(prof):
        if r <= 0:
            rings.append(bm.verts.new(T(lean[0] * z, lean[1] * z, z))); continue
        ring = []
        for k in range(segs):
            q = k / segs * 2 * math.pi; c, s = math.cos(q), math.sin(q)
            xx = math.copysign(abs(c) ** e, c); yy = math.copysign(abs(s) ** e, s)
            fold = 1 + f * math.cos(5 * q + seed + z * 9) + rnd.uniform(-0.03, 0.03)
            if k == 0 and r > 0.1: fold *= 1.06   # sewn seam ridge
            ring.append(bm.verts.new(T(lean[0] * z + xx * r * fold * sx, lean[1] * z + yy * r * fold * sy * sq, z)))
        rings.append(ring)
    for j in range(len(prof) - 1):
        a, b = rings[j], rings[j + 1]
        for k in range(segs):
            k2 = (k + 1) % segs
            if isinstance(a, list) and isinstance(b, list): bm.faces.new((a[k], a[k2], b[k2], b[k]))
            elif isinstance(b, list): bm.faces.new((a, b[k], b[k2]))
            else: bm.faces.new((a[k], a[k2], b))
    if isinstance(rings[0], list): bm.faces.new(rings[0][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    C.new_obj("Sack", bm, "Burlap")
    if tie_z is not None:   # rope tie band
        tb = bmesh.new(); rg = []
        for dz in (-0.017, 0.017):
            rg.append([tb.verts.new(T(lean[0] * (tie_z + dz) + math.cos(q) * tie_r * sx, lean[1] * (tie_z + dz) + math.sin(q) * tie_r * sy, tie_z + dz)) for q in [j / 8 * 6.2832 for j in range(8)]])
        for k in range(8): tb.faces.new((rg[0][k], rg[0][(k + 1) % 8], rg[1][(k + 1) % 8], rg[1][k]))
        bmesh.ops.recalc_face_normals(tb, faces=tb.faces[:]); C.new_obj("Tie", tb, "Rope")

def b_sack1():  # standing, plump, tied neck with ruffled frill
    prof = [(0.0, 0.165, 0, 0.75, 1), (0.035, 0.205, 0.02, 0.8, 1), (0.16, 0.25, 0.04, 0.9, 1), (0.3, 0.235, 0.05, 1, 1), (0.4, 0.17, 0.05, 1, 1), (0.46, 0.095, 0.06, 1, 1),
            (0.5, 0.058, 0.04, 1, 1), (0.54, 0.075, 0.1, 1, 0.8), (0.6, 0.118, 0.16, 1, 0.55), (0.655, 0.105, 0.18, 1, 0.45), (0.69, 0.05, 0.1, 1, 0.4), (0.7, 0, 0, 1, 1)]
    sack_part(prof, 12, 1, 1.0, 0.86, (0.03, 0.01), tie_z=0.505, tie_r=0.066); return flat(C.join_all("s"))
def b_sack2():  # slumped: wide, short, leaning, frill flopped over
    prof = [(0.0, 0.21, 0, 0.7, 1), (0.04, 0.27, 0.02, 0.8, 1), (0.16, 0.3, 0.05, 0.9, 1), (0.25, 0.24, 0.06, 1, 1), (0.31, 0.15, 0.06, 1, 1), (0.35, 0.075, 0.05, 1, 1), (0.38, 0.056, 0.04, 1, 1),
            (0.41, 0.078, 0.1, 1, 0.8), (0.45, 0.115, 0.16, 1, 0.55), (0.49, 0.1, 0.18, 1, 0.45), (0.515, 0.05, 0.1, 1, 0.4), (0.525, 0, 0, 1, 1)]
    sack_part(prof, 12, 2, 1.1, 0.82, (0.28, 0.1), tie_z=0.385, tie_r=0.064); return flat(C.join_all("s"))
def b_sack3():  # open top: rolled cuff, grain mound
    prof = [(0.0, 0.15, 0, 0.75, 1), (0.035, 0.195, 0.02, 0.8, 1), (0.18, 0.235, 0.04, 0.9, 1), (0.34, 0.215, 0.04, 1, 1), (0.42, 0.2, 0.03, 1, 1), (0.455, 0.225, 0.1, 1, 1),
            (0.49, 0.235, 0.09, 1, 1), (0.51, 0.2, 0.03, 1, 1), (0.475, 0.175, 0.02, 1, 1), (0.47, 0, 0, 1, 1)]
    sack_part(prof, 12, 3, 1.0, 0.86, (0.05, 0.03))
    bm = bmesh.new(); rings = []; rnd = random.Random(9)
    for z, r in ((0.47, 0.17), (0.505, 0.125), (0.535, 0.07), (0.55, 0.0)):
        if r == 0: rings.append(bm.verts.new((0.01, 0, z))); continue
        rings.append([bm.verts.new((r * math.cos(k / 12 * 6.283) * 1.0 + 0.05 * 0.47 / 0.47 * 0.5 * (0.47 + 0.0), r * math.sin(k / 12 * 6.283) * 0.86 + 0.015, z + rnd.uniform(-0.007, 0.007))) for k in range(12)])
    for j in range(3):
        a, b = rings[j], rings[j + 1]
        for k in range(12):
            k2 = (k + 1) % 12; bm.faces.new((a[k], a[k2], b[k2], b[k]) if isinstance(b, list) else (a[k], a[k2], b))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); C.new_obj("Grain", bm, "Rope")
    return flat(C.join_all("s"))

def lying_sack(c, a, seed, length=1.0, girth=1.0, drape=0.0, roll=0.0):
    """Sack lying on its side, long axis along Y; sewn flat end at -Y, gathered + tied neck at +Y."""
    prof = [(-0.4, 0.07, 0, 1, 0.35), (-0.37, 0.14, 0.02, 0.8, 0.9), (-0.28, 0.2, 0.04, 0.8, 1), (-0.1, 0.23, 0.04, 0.8, 1), (0.08, 0.23, 0.04, 0.8, 1), (0.2, 0.2, 0.05, 0.85, 1),
            (0.29, 0.13, 0.05, 0.9, 1), (0.335, 0.062, 0.04, 1, 1), (0.37, 0.08, 0.14, 1, 0.5), (0.405, 0, 0, 1, 1)]
    sack_part(prof, 8, seed, girth, 0.8 * girth, (0, 0), c, a, length, True, drape, roll, tie_z=0.335, tie_r=0.07)

def b_stack():
    lying_sack((-0.44, 0, 0.18), 0.03, 1, 1.0, 1.0); lying_sack((0.0, 0.02, 0.18), math.pi - 0.04, 2, 0.94, 1.02); lying_sack((0.45, -0.02, 0.18), -0.05, 3, 1.04, 0.96)
    lying_sack((-0.22, 0, 0.44), math.pi + 0.05, 4, 0.98, 1.0, 0.03, 0.08); lying_sack((0.23, 0.03, 0.44), -0.07, 5, 0.92, 1.0, 0.03, -0.1)
    lying_sack((0.01, 0.0, 0.69), 0.04 + math.pi, 6, 1.02, 0.97, 0.035, 0.05)
    return flat(C.join_all("s"))

def b_ladder():
    rnd = random.Random(4); H = 3.0; wd = 0.5
    for s in (-1, 1):
        bx("Rail", "Wood", (s * wd / 2, 0, H / 2), (0.07, 0.05, H), (0, rnd.uniform(-0.01, 0.01), 0), 0.014)
    for i in range(9):
        z = 0.3 + i * (H - 0.5) / 8.0 + (0.012 if i == 4 else 0) - 0.003 * (i % 3)
        L = wd + 0.088 + (-0.05 if i == 4 else 0)
        C.cylinder("Rung", "WoodDark" if i % 4 == 2 else "Wood", (0.0, 0.0, z), 0.022, L, 'X', 8, 0)
    for z in (0.3, 2.6):
        bx("Strap", "Metal", (0.0, 0.0, z + 0.07), (wd + 0.075, 0.056, 0.03), (0, 0, 0), 0.002)
    return flat(C.join_all("l"))

C.run_assets({
    "Own_Prop_Crate_01": b_crate1, "Own_Prop_Crate_02": b_crate2, "Own_Prop_Crate_03": b_crate3, "Own_Prop_Crate_Preset_01": b_preset,
    "Own_Prop_Plank_01": b_plank, "Own_Prop_Rope_02": b_rope, "Own_Prop_Sack_01": b_sack1, "Own_Prop_Sack_02": b_sack2, "Own_Prop_Sack_03": b_sack3,
    "Own_Prop_Sack_Stack_01": b_stack, "Own_Bld_Ladder_01": b_ladder}, "Cargo")
