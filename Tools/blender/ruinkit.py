"""RUINKIT: carved-stone ruin pieces + scatter boulders, rebuilt as ONE continuous displaced surface per piece (the ROCKREAL rules; see rockreal.py).
Replaces the stacked-cylinder pillars with a cube on top, the segmented voussoir arch, the banded-frustum obelisks and the 1.3-2.5k potato boulders.
  * Every piece = a swept section (rounded rectangle / circle, evenly spaced by arc length, same vertex count along the whole sweep) or a decimated displaced icosphere;
    no box stacks. Broken tops are jagged by noise on the open end. Colour = straight horizontal bisect cuts only. World-scale box UVs (TILE m / repeat).
  * Same asset names / paths / material slot order as the pieces they replace (roles resolve by NAME in OwnAssets, so no Unity wiring changes).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/ruinkit.py [-- Boulder_01 Pillar ...]   (exports Assets/_Project/Art/Own/{Desert,Pyramid}/*.fbx, sheets to Logs/blender/Ruinkit/)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, noise as mn
import rockreal as R

C.PALETTE.update(Sandstone=(0.62, 0.45, 0.30), Strata=(0.48, 0.31, 0.21), Hiero=(0.30, 0.20, 0.13), Gold=(0.78, 0.58, 0.20), Stone=(0.47, 0.38, 0.29), StoneDark=(0.34, 0.28, 0.22),
                 BoulderRed=(0.60, 0.33, 0.22), BoulderDark=(0.45, 0.24, 0.17), BoulderPale=(0.72, 0.50, 0.36))
C.SMOOTH_TYPE = 'OFF'   # write the smooth vertex normals as sculpted (same as the ROCKREAL canyon kit)
TILE = 3.0


# ------------------------------------------------------------------ section + sweep
def rrect(a, b, r, n):
    """n points evenly spaced by arc length on a rounded rectangle (half sizes a, b; corner radius r; r >= min(a,b) gives a circle/ellipse-ish). Returns [(x, y, nx, ny)] CCW from +x."""
    r = max(0.012, min(r, a - 1e-3, b - 1e-3)); pts = []
    for cx, cy, a0 in ((a - r, b - r, 0), (-(a - r), b - r, 90), (-(a - r), -(b - r), 180), (a - r, -(b - r), 270)):
        for k in range(13):
            t = math.radians(a0 + k * 90 / 12); pts.append((cx + r * math.cos(t), cy + r * math.sin(t)))
    pts.append(pts[0]); seg = [math.dist(pts[i], pts[i + 1]) for i in range(len(pts) - 1)]; tot = sum(seg); out = []; j = 0; acc = 0.0
    for i in range(n):
        d = tot * i / n
        while j < len(seg) - 1 and acc + seg[j] < d: acc += seg[j]; j += 1
        t = (d - acc) / max(seg[j], 1e-9); p = (pts[j][0] + (pts[j + 1][0] - pts[j][0]) * t, pts[j][1] + (pts[j + 1][1] - pts[j][1]) * t)
        tx, ty = pts[j + 1][0] - pts[j][0], pts[j + 1][1] - pts[j][1]; l = math.hypot(tx, ty) or 1.0
        out.append((p[0], p[1], ty / l, -tx / l))
    return out


def sweep(bm, path, n=28, cap0=True, cap1=True, vhint=Vector((0, 1, 0))):
    """path = [(Vector point, a, b, r)] (half sizes of the section in the u / v axes, corner radius). u = vhint x tangent (in the plane), v = vhint. Returns (rings, cap verts) as vert lists; faces are made here."""
    rings = []
    for i, (p, a, b, r) in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)][0] - path[max(i - 1, 0)][0]).normalized()
        u = vhint.cross(t).normalized(); v = vhint
        ring = []
        for (x, y, nx, ny) in rrect(a, b, r, n):
            vt = bm.verts.new(p + u * x + v * y); vt.normal = u * nx + v * ny; ring.append(vt)
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(n):
            try: bm.faces.new((rings[i][k], rings[i][(k + 1) % n], rings[i + 1][(k + 1) % n], rings[i + 1][k]))
            except ValueError: pass
    caps = []
    for end, do in ((0, cap0), (1, cap1)):
        if not do: continue
        i = 0 if end == 0 else len(path) - 1; p, a, b, r = path[i]; t = (path[min(i + 1, len(path) - 1)][0] - path[max(i - 1, 0)][0]).normalized()
        u = vhint.cross(t).normalized(); v = vhint
        prev = rings[i]; cv = []
        for s in (0.62, 0.3):
            ring = [bm.verts.new(p + (vt.co - p) * s) for vt in prev]
            for k in range(n):
                f = (prev[k], prev[(k + 1) % n], ring[(k + 1) % n], ring[k]) if end == 1 else (prev[(k + 1) % n], prev[k], ring[k], ring[(k + 1) % n])
                try: bm.faces.new(f)
                except ValueError: pass
            cv += ring; prev = ring
        c = bm.verts.new(p)
        for k in range(n):
            f = (prev[k], prev[(k + 1) % n], c) if end == 1 else (prev[(k + 1) % n], prev[k], c)
            try: bm.faces.new(f)
            except ValueError: pass
        caps.append(cv + [c])
    return rings, caps


def column_path(x, y, prof, step=0.28, base=0.0):
    """Vertical path from keyframes prof = [(z, a, r)] (square-ish half size a, corner radius r; b = a). Equal z pairs make a clean ledge. Smoothly interpolated between keys."""
    out = []
    for (z0, a0, r0), (z1, a1, r1) in zip(prof[:-1], prof[1:]):
        m = max(1, int(abs(z1 - z0) / step + 0.999)) if z1 != z0 else 1
        for k in range(m):
            t = k / m; s = t * t * (3 - 2 * t) if z1 != z0 else t
            out.append((Vector((x, y, base + z0 + (z1 - z0) * t)), a0 + (a1 - a0) * (t if z1 != z0 else 0), a0 + (a1 - a0) * (t if z1 != z0 else 0), r0 + (r1 - r0) * t))
    z, a, r = prof[-1]; out.append((Vector((x, y, base + z)), a, a, r))
    return out


# ------------------------------------------------------------------ weathering
def ledge(t): return R.ledge(t)


def weather(bm, seed, amp=1.0, layer=0.9, pit=0.022, chips=0.05, shell=0.0, extra=None):
    """Displace every vertex along its smooth normal: broad swell, sedimentary ledges (hard bands proud), honeycomb pits, corner chips and grit. Deterministic."""
    rnd = random.Random(seed); off = Vector((rnd.uniform(0, 90), rnd.uniform(0, 90), rnd.uniform(0, 90)))
    for v in bm.verts:
        n = v.normal if v.normal.length > 0.1 else Vector((0, 0, 1)); p = v.co
        d = 0.05 * mn.fractal(p * 0.85 + off, 1.0, 2.0, 3)
        t = p.z * layer + 0.8 * mn.noise(Vector((p.x, p.y, 0)) * 0.9 + off)
        d += 0.045 * (ledge(t) - 0.5)
        vo = mn.voronoi(p * 4.2 + off, distance_metric='DISTANCE')[0][0]; d -= pit * max(0.0, 0.45 - vo) * 2.4
        c = mn.noise(p * 2.6 + off * 1.3); d -= chips * max(0.0, c - 0.22) * 1.6
        d += 0.01 * mn.noise(p * 12.0 + off)
        if extra is not None: d += extra(v) / max(amp, 1e-3)
        v.co = p + n * d * amp + n * shell


def jag(bm, verts, centre, tang, amp, freq=1.1, seed=1):
    """Fractured open end: shift `verts` along the tangent by noise (centre = end centre) so the break is irregular, not a clean plane."""
    off = Vector((seed * 7.3, seed * 3.1, seed * 1.7))
    for v in verts:
        q = v.co - centre; w = mn.fractal(q * freq + off, 1.0, 2.0, 3) + 0.5 * mn.noise(q * 3.3 + off)
        v.co = v.co + tang * amp * (w - 0.1)


def cut_bands(bm, cuts, default, axis=2):
    """cuts = [(z0, z1, slot)]: straight bisect on z planes, then material per face centre. Colour only ever changes along straight lines."""
    zs = sorted({z for c in cuts for z in c[:2]})
    for z in zs:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, z), plane_no=(0, 0, 1), dist=1e-5)
    for f in bm.faces:
        zc = f.calc_center_median().z; f.material_index = default
        for z0, z1, slot in cuts:
            if z0 <= zc <= z1: f.material_index = slot


def finish(bm, name, roles, tile=TILE):
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.normal_update()
    R.uv_box(bm, tile=tile)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for r in roles: me.materials.append(C.mat(r))
    for p in me.polygons: p.use_smooth = True
    return o


def normals(bm):
    bm.normal_update()
    for v in bm.verts:
        s = Vector((0, 0, 0))
        for f in v.link_faces: s += f.normal * f.calc_area()
        v.normal = s.normalized() if s.length > 1e-9 else Vector((0, 0, 1))


# ------------------------------------------------------------------ rock chunks / boulders
def chunk(bm, seed, c, radii, rot=0.0, detail=2, role=0):
    tmp = bmesh.new(); bmesh.ops.create_icosphere(tmp, subdivisions=detail, radius=1.0)
    R.displace_rock(tmp, seed, radii, flat_bot=-0.55, flat_top=0.8, rough=0.8, blocky=1.6, ledge_amp=0.04, layers=2.0)
    cs, sn = math.cos(rot), math.sin(rot); m = {}
    for v in tmp.verts: x, y, z = v.co; m[v] = bm.verts.new(Vector((x * cs - y * sn + c[0], x * sn + y * cs + c[1], z + c[2])))
    out = []
    for f in tmp.faces:
        try: nf = bm.faces.new([m[v] for v in f.verts]); nf.material_index = role; out.append(nf)
        except ValueError: pass
    tmp.free(); return out


def boulder(seed, radii, rot=0.0, tris=520, blocky=2.6, rough=1.25, ledge_amp=0.075, flat_bot=-0.45, flat_top=0.8, layers=3.4):
    """Scatter boulder: displaced 5k-tri icosphere (fracture faces, ledges, pits) collapsed to ~`tris` so silhouette edges stay crisp at 700 tris. Bands = straight cuts. BoulderRed/Dark/Pale."""
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=5, radius=1.0)
    R.displace_rock(bm, seed, radii, flat_bot=flat_bot, flat_top=flat_top, rough=rough, blocky=blocky, ledge_amp=ledge_amp, pit_amp=0.05, layers=layers)
    c, s = math.cos(rot), math.sin(rot)
    for v in bm.verts: x, y, z = v.co; v.co = Vector((x * c - y * s, x * s + y * c, z))
    me = bpy.data.meshes.new("b"); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("b", me); bpy.context.collection.objects.link(o)
    md = o.modifiers.new("d", 'DECIMATE'); md.ratio = max(0.03, tris / 1.42 / 5120.0)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=md.name)
    bm = bmesh.new(); bm.from_mesh(o.data); bpy.data.objects.remove(o); bpy.data.meshes.remove(me)
    zs = [v.co.z for v in bm.verts]; lo, hi = min(zs), max(zs); h = hi - lo; rnd = random.Random(seed * 3 + 1)
    cut_bands(bm, [(lo - 1, lo + h * rnd.uniform(0.17, 0.26), 1), (lo + h * rnd.uniform(0.86, 0.92), hi + 1, 2)], 0)
    for v in bm.verts: v.co.z -= lo
    o = finish(bm, "boulder", ["BoulderRed", "BoulderDark", "BoulderPale"], tile=1.15)   # VEGIN: ~1 m of photo rock per repeat (the 3.4 m repeat gave one blurry grain per boulder) + flat facets: the smooth 700-tri collapse read as a potato
    for p in o.data.polygons: p.use_smooth = False
    return o


# 6 silhouettes (kept to the old footprints: 01 round, 02 tall lump, 03 wide low, 04 wide, 05 tall pillar-rock, 06 slab) but all with chiselled fracture faces, no spheres
def boulder_1(): return boulder(311, (1.05, 0.9, 0.72), rot=0.5)
def boulder_2(): return boulder(312, (0.95, 0.8, 0.82), rot=0.9, blocky=2.0)
def boulder_3(): return boulder(313, (1.45, 1.1, 0.5), rot=0.35, flat_top=0.75, blocky=1.5)
def boulder_4(): return boulder(314, (1.4, 1.05, 0.55), rot=1.1, flat_top=0.75, blocky=1.8)
def boulder_5(): return boulder(315, (0.78, 0.62, 0.95), rot=0.2, blocky=2.2, flat_bot=-0.55)
def boulder_6(): return boulder(316, (1.45, 1.6, 0.42), rot=0.6, flat_top=0.6, blocky=1.4, layers=4.5)


# ------------------------------------------------------------------ pillars
def drum_pillar(name, h, broken, roles, seed, glyph_slot):
    """Pyramid pillar: plinth, round fluted-looking shaft with entasis, neck groove, flared capital and abacus, all one swept surface. Broken = lower, jagged top + two fallen drums."""
    bm = bmesh.new(); top = h if not broken else h
    if not broken:
        prof = [(0, 0.98, 0.16), (0.32, 0.98, 0.16), (0.32, 0.80, 0.14), (0.55, 0.74, 0.74), (1.1, 0.64, 0.64), (h * 0.5, 0.68, 0.68), (h - 1.25, 0.60, 0.60), (h - 0.95, 0.56, 0.56),
                (h - 0.80, 0.56, 0.56), (h - 0.72, 0.62, 0.62), (h - 0.35, 0.86, 0.45), (h - 0.30, 0.98, 0.20), (h - 0.30, 1.04, 0.16), (h, 1.04, 0.16)]
    else:
        prof = [(0, 0.98, 0.16), (0.32, 0.98, 0.16), (0.32, 0.80, 0.14), (0.55, 0.74, 0.74), (1.1, 0.64, 0.64), (h * 0.55, 0.68, 0.68), (h, 0.6, 0.6)]
    path = column_path(0, 0, prof, step=0.24)
    rings, caps = sweep(bm, path, n=36)
    def flutes(v):   # 9 shallow scallops down the shaft, faded out at plinth / neck
        z = v.co.z; w = max(0.0, min(1.0, (z - 0.7) / 0.6)) * max(0.0, min(1.0, ((h - 1.45) - z) / 0.6)) if not broken else max(0.0, min(1.0, (z - 0.7) / 0.6))
        return -0.05 * w * 0.5 * (1.0 + math.cos(9 * math.atan2(v.co.y, v.co.x)))
    normals(bm); weather(bm, seed, amp=1.0 if not broken else 1.4, layer=1.1, extra=flutes)
    if broken:
        jag(bm, [v for v in bm.verts if v.co.z > h - 0.5], Vector((0, 0, h)), Vector((0, 0, 1)), 0.38, 1.3, seed)
        for k, (cx, cy, yaw) in enumerate(((2.2, 0.2, 0.4), (3.15, -0.45, 1.3))):   # fallen drums: short swept cylinders lying on their side
            pth = [(Vector((cx - 0.5 * math.cos(yaw) + math.cos(yaw) * (i / 7) * 1.0, cy - 0.5 * math.sin(yaw) + math.sin(yaw) * (i / 7) * 1.0, 0.6)), 0.6, 0.6, 0.6) for i in range(8)]
            b2 = bmesh.new(); sweep(b2, pth, n=18, vhint=Vector((0, 0, 1))); normals(b2); weather(b2, seed + 5 + k, amp=1.2)
            mm = {v: bm.verts.new(v.co) for v in b2.verts}
            for f in b2.faces:
                try: bm.faces.new([mm[v] for v in f.verts])
                except ValueError: pass
            b2.free()
    zc = [(0, 0.34, 2), (h - 0.31, h + 1, 2)] if not broken else [(0, 0.34, 2)]
    if not broken: zc.append((h - 1.0, h - 0.82, glyph_slot))   # carved neck groove: straight dark band
    cut_bands(bm, zc, 1)
    return finish(bm, name, roles)


def pyramid_pillar(): return drum_pillar("pillar", 7.0, False, ["Hiero", "Sandstone", "Strata"], 21, 0)
def pyramid_pillar_broken(): return drum_pillar("pillar_broken", 3.6, True, ["Hiero", "Sandstone", "Strata"], 22, 0)


def halt_pillar():
    """Own_Desert_Pillar_01 (railway-halt / ext-city ruin): a squared, rounded-corner shaft on a plinth, snapped off with a jagged top; fallen chunks at its foot. Stone / StoneDark."""
    bm = bmesh.new(); h = 2.9
    prof = [(0, 0.82, 0.20), (0.42, 0.80, 0.20), (0.42, 0.62, 0.20), (1.2, 0.56, 0.22), (h, 0.50, 0.20)]
    rings, caps = sweep(bm, column_path(0, 0, prof, step=0.2), n=28)
    normals(bm); weather(bm, 15, amp=1.5, layer=1.4)
    jag(bm, [v for v in bm.verts if v.co.z > h - 0.5], Vector((0, 0, h)), Vector((0, 0, 1)), 0.4, 1.4, 15)
    cut_bands(bm, [(-1, 0.43, 1)], 0)
    rnd = random.Random(15)
    for i, (cx, cy, rr) in enumerate(((1.35, 0.3, 0.34), (-1.1, -0.5, 0.3), (0.5, -1.2, 0.26), (1.9, -0.6, 0.2))):
        chunk(bm, 40 + i, (cx, cy, rr * 0.55), (rr * 1.3, rr, rr * 0.8), rot=rnd.uniform(0, 3), detail=2, role=1)
    return finish(bm, "halt_pillar", ["Stone", "StoneDark"])


# ------------------------------------------------------------------ obelisks
def obelisk(name, h, base, roles, seed, tip_slot, band_slots, glow=False):
    """Tapered square monolith: stepped plinth, long shaft with soft entasis and sedimentary ledges, pyramidion; one swept surface. tip_slot/band_slots pick the slot for the cap and the carved bands."""
    bm = bmesh.new(); sh = h * 0.86; z0 = 0.9; tipH = base * 0.62 * 1.1
    k = base / 2
    prof = [(0, k * 2.3, 0.10), (0.5, k * 2.3, 0.10), (0.5, k * 1.7, 0.07), (0.9, k * 1.7, 0.07), (0.9, k * 1.0, 0.05), (z0 + sh * 0.5, k * 0.9, 0.045), (z0 + sh, k * 0.62, 0.035),
            (z0 + sh + tipH * 0.55, k * 0.36, 0.03), (z0 + sh + tipH * 0.9, k * 0.12, 0.02), (z0 + sh + tipH, k * 0.01, 0.01)]
    rings, caps = sweep(bm, column_path(0, 0, prof, step=0.46), n=48, cap0=True, cap1=False)
    zt = z0 + sh
    def panel(v):   # carved inscription panel on each face: recessed field between z 22 % and 78 % of the shaft, fading with a soft edge
        x, y, z = v.co; w = max(abs(x), abs(y)) + 1e-6; f = (y if abs(x) > abs(y) else x) / w
        zr = (z - z0) / sh
        if zr < 0.0 or zr > 1.0 or w > k * 1.2: return 0.0
        e = min(max(0.0, min(1.0, (0.64 - abs(f)) / 0.12)), max(0.0, min(1.0, (zr - 0.2) / 0.05)), max(0.0, min(1.0, (0.8 - zr) / 0.05)))
        return -0.045 * e
    normals(bm); weather(bm, seed, amp=1.0, layer=0.7, pit=0.03, extra=panel)
    cuts = [(z0 + sh * 0.18, z0 + sh * 0.18 + 0.32, band_slots[0]), (z0 + sh * 0.5, z0 + sh * 0.5 + 0.32, band_slots[1]), (z0 + sh * 0.82, z0 + sh * 0.82 + 0.32, band_slots[0]),
            (-1, 0.5, band_slots[1]), (zt - 0.01, zt + tipH + 1, tip_slot)]
    cut_bands(bm, cuts, 1 if roles[1] == "Sandstone" else 1)
    return finish(bm, name, roles)


def pyramid_obelisk_big(): return obelisk("obelisk", 14.8, 1.5, ["Gold", "Sandstone", "Strata"], 31, 0, (2, 2))
def pyramid_obelisk_small(): return obelisk("obelisk_s", 6.9, 0.8, ["Gold", "Sandstone", "Strata"], 32, 0, (2, 2))
def desert_obelisk(): return obelisk("obelisk_d", 17.2, 1.9, ["Strata", "Sandstone"], 33, 0, (0, 0))


# ------------------------------------------------------------------ ruined arch
def ruin_arch():
    """Own_Desert_RuinArch_01: left pier + springing arc swept as ONE continuous piece and broken off before the crown (jagged), a lower broken right pier, fallen voussoir chunks. 6.5 m clear-ish span."""
    bm = bmesh.new(); X = 3.0; Zs = 4.4; Ra = 3.0; step = 0.15
    def piece(sign, h, arc_to):
        pts = []; z = 0.0
        while z < h - 1e-6:
            f = min(1.0, z / 1.6); a = 1.0 - 0.28 * f; pts.append((Vector((sign * X, 0, z)), a, 0.8 - 0.06 * f, 0.16)); z += step
        if arc_to is not None:
            ang0 = math.pi if sign < 0 else 0.0; end = math.radians(arc_to) if sign < 0 else math.pi - math.radians(arc_to)
            m = max(6, int(abs(end - ang0) * Ra / step))
            for i in range(m + 1):
                t = ang0 + (end - ang0) * i / m; pts.append((Vector((math.cos(t) * Ra, 0, Zs + math.sin(t) * Ra)), 0.72 - 0.05 * (i / m), 0.8, 0.16))
        else: pts.append((Vector((sign * X, 0, h)), 0.72, 0.74, 0.16))
        return pts
    jobs = []; SL = {}
    for sign, h, arc in ((-1, Zs, 66.0), (1, 3.3, None)):
        pts = piece(sign, h, arc); rings, caps = sweep(bm, pts, n=22, cap0=True, cap1=True)
        sl = [0.0]
        for q in range(1, len(pts)): sl.append(sl[-1] + (pts[q][0] - pts[q - 1][0]).length)
        for ri, rg in enumerate(rings):
            for vv in rg: SL[vv] = sl[ri]
        jobs.append((caps[1] + rings[-1] + rings[-2], pts[-1][0], (pts[-1][0] - pts[-3][0]).normalized()))
    def courses(v):   # ashlar joints: shallow grooves every 0.55 m along the path (courses on the piers, radial joints on the arc)
        if v not in SL: return 0.0
        f = (SL[v] / 0.55) % 1.0
        return -0.04 * math.exp(-((f - 0.5) / 0.09) ** 2)
    normals(bm); weather(bm, 12, amp=1.3, layer=1.2, extra=courses)
    for i, (vs, c, tg) in enumerate(jobs): jag(bm, vs, c, tg, 0.42, 1.4, 12 + i)
    cut_bands(bm, [(-1, 0.5, 1)], 0)
    rnd = random.Random(12)
    for i, (cx, cy, rr) in enumerate(((0.8, 1.1, 0.46), (1.9, -1.0, 0.36), (-1.3, 1.1, 0.32))):
        chunk(bm, 60 + i, (cx, cy, rr * 0.5), (rr * 1.4, rr, rr * 0.75), rot=rnd.uniform(0, 3), detail=2, role=1)
    return finish(bm, "arch", ["Stone", "StoneDark"])


A = {"Own_Desert_Boulder_01": boulder_1, "Own_Desert_Boulder_02": boulder_2, "Own_Desert_Boulder_03": boulder_3, "Own_Desert_Boulder_04": boulder_4,
     "Own_Desert_Boulder_05": boulder_5, "Own_Desert_Boulder_06": boulder_6,
     "Own_Desert_Pillar_01": halt_pillar, "Own_Desert_RuinArch_01": ruin_arch, "Own_Desert_Obelisk_01": desert_obelisk,
     "Own_Pyramid_Pillar_01": pyramid_pillar, "Own_Pyramid_Pillar_02": pyramid_pillar_broken,
     "Own_Pyramid_Obelisk_01": pyramid_obelisk_big, "Own_Pyramid_Obelisk_02": pyramid_obelisk_small}
FAMILY = {"Own_Pyramid": "Pyramid"}

if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    sheets = f"{C.root()}/Logs/blender/Ruinkit"
    for name, fn in A.items():
        if only and not any(o in name for o in only): continue
        fam = "Pyramid" if name.startswith("Own_Pyramid") else "Desert"
        mp = f"{C.root()}/Assets/_Project/Art/Own/{fam}/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
        C.run_assets({name: fn}, fam, sheet_dir=sheets)
        new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
