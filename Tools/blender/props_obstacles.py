"""Route obstacles + bridge warning drum (director art audit 2026-12-13). Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_obstacles.py
Own_Prop_WarnDrum  - road drum: orange steel, two white reflective bands, rolled rims, lid ring + bungs (replaces a stock cylinder on the broken-bridge warning).
Own_Prop_LogWall   - one 5.05 m module of the Timber barricade: 3 courses of stacked logs (5/4/5 across the 3.2 m depth, 1.75 m high) with end grain, rope straps. 4 modules = the 20.2 m wall.
Own_Prop_WinchHill - the slick hill: plank deck over a ramp (17 m run, 6.5 m rise), 12 m summit and a 20 m descent, side cheeks lined with stacked-log cribbing. 49 m long, 20.8 m wide.
Axes: Blender X = across the road, Y = along it, Z up. Dimensions mirror the physics boxes in AmazonChallenges.Team.cs (colliders are untouched)."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
import props_barrels as PB
from gorge_ao import tint_obj, ensure_col, bake_ao, box_uv_missing, vc_roles
from mathutils import Vector

C.PALETTE.update(RedPaint=(0.62, 0.10, 0.08), LogBark=(0.55, 0.43, 0.32), WoodEnd=(0.66, 0.52, 0.33), White=(0.86, 0.84, 0.78), Orange=(0.86, 0.36, 0.08), Rope=(0.62, 0.50, 0.32), Rubber=(0.17, 0.16, 0.15), WoodGrey=(0.50, 0.45, 0.38), MossCover=(0.30, 0.38, 0.16), MudCake=(0.36, 0.20, 0.12))


def disc(name, role, c, r, axis, seg, flip):
    bm = bmesh.new(); vs = []
    for i in range(seg):
        a = 2 * math.pi * i / seg; u, v = r * math.cos(a), r * math.sin(a)
        vs.append(bm.verts.new((c[0] + (0 if axis == 'X' else u), c[1] + (0 if axis == 'Y' else (u if axis == 'X' else 0)), c[2] + v)))
    # axis X: disc in YZ; axis Y: disc in XZ
    for i, vv in enumerate(vs):
        a = 2 * math.pi * i / seg; u, v = r * math.cos(a), r * math.sin(a)
        if axis == 'X': vv.co = Vector((c[0], c[1] + u, c[2] + v))
        else: vv.co = Vector((c[0] + u, c[1], c[2] + v))
    bm.faces.new(vs[::-1] if flip else vs); bm.normal_update()
    return C.new_obj(name, bm, role)


def log(name, c, length, r, axis, seg=8, seed=0):
    """A log lying along `axis` (X or Y) centred at c: tapered ends, lumpy radius, cream end grain."""
    rnd = random.Random(seed); bm = bmesh.new(); rings = []
    n = 3; 
    for k in range(n + 1):
        t = k / n - 0.5; rr = r * (1.0 + rnd.uniform(-0.05, 0.05)) * (0.93 if k in (0, n) else 1.0)
        ring = []
        for i in range(seg):
            a = 2 * math.pi * i / seg + 0.2; u, v = rr * math.cos(a), rr * math.sin(a) * 0.97
            p = (c[0] + t * length, c[1] + u, c[2] + v) if axis == 'X' else (c[0] + u, c[1] + t * length, c[2] + v)
            ring.append(bm.verts.new(p))
        rings.append(ring)
    for j in range(n):
        for i in range(seg):
            bm.faces.new((rings[j][i], rings[j][(i + 1) % seg], rings[j + 1][(i + 1) % seg], rings[j + 1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    C.new_obj(name, bm, "Bark")
    off = length * 0.5 + 0.004
    for sgn in (-1, 1):
        cc = (c[0] + sgn * off, c[1], c[2]) if axis == 'X' else (c[0], c[1] + sgn * off, c[2])
        disc(name + "_end", "WoodEnd", cc, r * 0.9, axis, seg, flip=(sgn < 0))


def bark_log(name, c, length, r, axis, seed=0, seg=12, rows=8, rings=3, stubs=True, taper=1.0, flare=0.07):
    """A real log: ridged, lumpy, slightly bowed bark (role LogBark, metre-scaled UVs so the Poly Haven bark tiles at its real size), a chamfered dished
    cut end with growth rings (WoodEnd), a couple of cut branch stubs. Lies along `axis` (X or Y), centred at c."""
    rnd = random.Random(seed * 7 + 3); ph = [rnd.uniform(0, 6.28) for _ in range(6)]
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    bow = rnd.uniform(-0.02, 0.02) * length

    def place(t, lat, up):                      # t in [-0.5, 0.5] along the log
        a = t * length
        if axis == 'Z': return Vector((c[0] + lat, c[1] + up, c[2] + a))
        return Vector((c[0] + a, c[1] + lat, c[2] + up)) if axis == 'X' else Vector((c[0] + lat, c[1] + a, c[2] + up))

    def rad(t01, th, a):
        edge = min(t01, 1 - t01) * length
        chamfer = 1 - 0.07 * max(0.0, 1 - edge / 0.10) ** 1.5
        ridges = 1 + 0.035 * math.sin(7 * th + 2.0 * math.sin(a * 0.9 + ph[0]) + ph[1]) + 0.022 * math.sin(13 * th - a * 1.4 + ph[2])
        lump = 1 + 0.035 * math.sin(a * 2.3 + ph[3]) + 0.02 * math.sin(a * 5.1 + th)
        fl = 1 + flare * max(0.0, 1 - t01 / 0.08) ** 2 + (flare * 3.2 * max(0.0, 1 - t01 / 0.2) ** 2 if flare > 0.1 else 0.0)
        return r * fl * chamfer * ridges * lump * (1 - (1 - taper) * t01)

    grid = []
    for i in range(rows + 1):
        t01 = i / rows; t = t01 - 0.5; a = t * length; row = []
        off = bow * math.sin(t01 * math.pi)
        for k in range(seg):
            th = k / seg * math.tau; rr = rad(t01, th, a)
            row.append(bm.verts.new(place(t, math.cos(th) * rr, math.sin(th) * rr * 0.97 + off)))
        grid.append(row)
    circ = 2 * math.pi * r
    for i in range(rows):
        for k in range(seg):
            k2 = (k + 1) % seg
            f = bm.faces.new((grid[i][k], grid[i + 1][k], grid[i + 1][k2], grid[i][k2])); f.material_index = 0
            u0, u1 = k / seg * circ, (k + 1) / seg * circ; v0, v1 = i / rows * length, (i + 1) / rows * length
            for l, uv in zip(f.loops, ((u0, v0), (u0, v1), (u1, v1), (u1, v0))): l[uvl].uv = (uv[0] / 1.3, uv[1] / 1.3)
    for end in (0, 1):                          # dished, ringed cut end
        t01 = float(end); t = t01 - 0.5; a = t * length; sgn = -1 if end == 0 else 1
        ring_set = []
        for q in range(rings + 1):
            fr = 1 - q / rings * 0.96; ring = []
            for k in range(seg):
                th = k / seg * math.tau; rr = rad(t01, th, a) * 0.92 * fr
                dish = sgn * -0.018 * (1 - fr) ** 2 + (0.0035 if q % 2 else 0.0) * -sgn * -1
                p = place(t, math.cos(th) * rr, math.sin(th) * rr * 0.97 + bow * math.sin(t01 * math.pi))
                if axis == 'X': p.x += dish
                elif axis == 'Z': p.z += dish
                else: p.y += dish
                ring.append(bm.verts.new(p))
            ring_set.append(ring)
        edge = grid[0] if end == 0 else grid[rows]
        for k in range(seg):
            k2 = (k + 1) % seg
            quad = (edge[k], edge[k2], ring_set[0][k2], ring_set[0][k]) if end == 0 else (edge[k2], edge[k], ring_set[0][k], ring_set[0][k2])
            f = bm.faces.new(quad); f.material_index = 0
            for l in f.loops: l[uvl].uv = (0.2, 0.2)
        for q in range(rings):
            for k in range(seg):
                k2 = (k + 1) % seg
                quad = (ring_set[q][k], ring_set[q][k2], ring_set[q + 1][k2], ring_set[q + 1][k]) if end == 1 else (ring_set[q][k2], ring_set[q][k], ring_set[q + 1][k], ring_set[q + 1][k2])
                f = bm.faces.new(quad); f.material_index = 1
                for l in f.loops:
                    pv = l.vert.co - Vector(c); l[uvl].uv = (0.5 + 0.5 * (pv.y if axis == 'X' else pv.x) / (r * 0.95), 0.5 + 0.5 * (pv.y if axis == 'Z' else pv.z) / (r * 0.95))
        centre = place(t, 0, bow * math.sin(t01 * math.pi))
        if axis == 'X': centre.x += sgn * -0.02
        elif axis == 'Z': centre.z += sgn * -0.02
        else: centre.y += sgn * -0.02
        tip = bm.verts.new(centre); last = ring_set[-1]
        for k in range(seg):
            k2 = (k + 1) % seg
            f = bm.faces.new((last[k], last[k2], tip) if end == 1 else (last[k2], last[k], tip)); f.material_index = 1
            for l in f.loops: l[uvl].uv = (0.5, 0.5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    me.materials.append(C.mat("LogBark")); me.materials.append(C.mat("WoodEnd"))
    for pl in me.polygons: pl.use_smooth = True
    if stubs and length > 1.5:                  # cut branch stubs on the upper half so the stack face is not a clean pipe
        for j in range(2):
            t01 = rnd.uniform(0.2, 0.8); ang = rnd.uniform(0.4, 2.7); a = (t01 - 0.5) * length
            rr = rad(t01, ang, a) * 0.98
            base = place(t01 - 0.5, math.cos(ang) * rr, math.sin(ang) * rr)
            sb = bmesh.new(); suv = sb.loops.layers.uv.new("UVMap")
            bmesh.ops.create_cone(sb, cap_ends=True, cap_tris=False, segments=6, radius1=0.07, radius2=0.052, depth=0.14)
            outv = Vector((math.cos(ang), math.sin(ang), 0.7)).normalized() if axis == 'Z' else (Vector((math.cos(ang), 0.0, math.sin(ang))) if axis == 'Y' else Vector((0.0, math.cos(ang), math.sin(ang))))
            q = Vector((0, 0, 1)).rotation_difference(outv)
            for v in sb.verts: v.co = q @ (v.co + Vector((0, 0, 0.05))) + base
            for f in sb.faces:
                f.material_index = 1 if len(f.verts) > 4 else 0; f.smooth = True
                for l in f.loops: l[suv].uv = (0.5, 0.5) if f.material_index else (l.vert.co.x * 3, l.vert.co.y * 3)
            tm = bpy.data.meshes.new("stub"); sb.to_mesh(tm); sb.free(); tm.materials.append(C.mat("LogBark")); tm.materials.append(C.mat("WoodEnd"))
            so = bpy.data.objects.new("Stub", tm); bpy.context.collection.objects.link(so)
    return o


def rope_loop(name, x, W, D, top, r=0.032, side_low=0.12):
    """A rope strap around the stack's cross-section at x: down one face, over the top, down the other, with a bulging knot on top."""
    path = [(-D / 2 - 0.0, side_low)] + [(-D / 2 - 0.0, top * f) for f in (0.35, 0.7)] + [(-D / 2 + 0.1, top + 0.03), (0.0, top + 0.05), (D / 2 - 0.1, top + 0.03)] + \
           [(D / 2 + 0.0, top * f) for f in (0.7, 0.35)] + [(D / 2 + 0.0, side_low)]
    bm = bmesh.new(); prev = None; seg = 6
    for (y, z) in path:
        ring = [bm.verts.new((x + math.cos(2 * math.pi * k / seg) * r, y + math.sin(2 * math.pi * k / seg) * r * 0.2, z + math.sin(2 * math.pi * k / seg) * r)) for k in range(seg)]
        if prev:
            for k in range(seg): bm.faces.new((prev[k], prev[(k + 1) % seg], ring[(k + 1) % seg], ring[k]))
        prev = ring
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    o = C.new_obj(name, bm, "Rope")
    C.blob(name + "Knot", "Rope", (x, 0.0, top + 0.07), (0.05, 0.05, 0.035), seed=3, detail=1, noise=0.2)
    return o


def drum():
    H, R = 1.0, 0.40
    PB.drum(H, R, [0.2, 0.8], body_role="Orange", rim_role="Orange", dent=(2.0, 0.45, 0.1, 0.02), bottom_role="Rust")
    for k, (z0, z1) in enumerate(((0.36, 0.50), (0.56, 0.70))):
        PB.lathe(f"Band{k}", "White", [(R + 0.007, z0), (R + 0.009, (z0 + z1) / 2), (R + 0.007, z1)], 20, cap_bottom=False, cap_top=False)
    return C.join_all("d")


def tyre(name, c, r=0.29, w=0.2, seed=0):
    """Worn truck tyre standing with its axle along Y (half sunk into the barricade face): round crown with shallow tread grooves, bulged sidewall lip, steel rim + hub nut. Rubber role (soft charcoal, not the black iron one)."""
    seg = 16
    prof = [(r * 0.58, -w * 0.46), (r * 0.78, -w * 0.5), (r * 0.95, -w * 0.42), (r * 0.99, -w * 0.28), (r, -w * 0.1), (r * 0.985, 0.0), (r, w * 0.1), (r * 0.99, w * 0.28),
            (r * 0.95, w * 0.42), (r * 0.78, w * 0.5), (r * 0.58, w * 0.46), (r * 0.55, 0.0), (r * 0.58, -w * 0.46)]
    o = PB.lathe(name, "Rubber", prof, seg, cap_bottom=False, cap_top=False)
    o.rotation_euler = (math.pi / 2, 0, 0); o.location = c
    bpy.context.view_layer.update()
    C.cylinder(name + "_rim", "Rust", (c[0], c[1] - 0.012, c[2]), r * 0.56, w * 0.7, axis='Y', seg=12, bevel=0.0)
    C.cylinder(name + "_hub", "Metal", (c[0], c[1] - 0.012 + w * 0.36, c[2]), r * 0.18, 0.02, axis='Y', seg=8, bevel=0.0)
    for k in range(3):                                  # lug nuts round the hub
        a = 2 * math.pi * k / 3
        C.cylinder(f"{name}_nut{k}", "Metal", (c[0] + math.cos(a) * r * 0.30, c[1] - 0.012 + w * 0.37, c[2] + math.sin(a) * r * 0.30), 0.018, 0.014, axis='Y', seg=4, bevel=0.0)
    return o


def pallet(name, c, rot, seed):
    """Weathered EUR-style pallet (1.2 x 0.8 x 0.15) with missing/broken boards, built on an empty so it can lean."""
    rnd = random.Random(seed); par = bpy.data.objects.new(name + "_p", None); bpy.context.collection.objects.link(par)
    par.location = c; par.rotation_euler = rot
    def bx(role, ctr, size, tintv=None):
        o = C.box(name, role, ctr, size, bevel=0.0, parent=par)
        if tintv: tint_obj(o, tintv)
    for i in range(5):
        if i == 3 and seed % 2 == 0: continue                      # a board gone
        L = 1.2 - (rnd.uniform(0.15, 0.4) if (i == 1 and seed % 3 == 0) else 0.0)
        bx("Wood" if i % 2 else "WoodDark", (-(1.2 - L) / 2, -0.32 + i * 0.16, 0.14), (L, 0.12, 0.022), rnd.uniform(0.7, 0.95))
    for j, x in enumerate((-0.54, 0.0, 0.54)):
        bx("WoodDark", (x, 0.0, 0.07), (0.1, 0.78, 0.09), rnd.uniform(0.65, 0.85))
    for i in range(3): bx("Wood", (0, -0.34 + i * 0.34, 0.015), (1.2, 0.1, 0.022), 0.72)
    return par


def coil(name, x0, x1, y, z, r=0.2, loops=6, tube=0.014, seg=3, steps=7):
    """Sagging concertina wire coil lying along X (helix tube, rusty steel)."""
    bm = bmesh.new(); prev = None; n = loops * steps
    for k in range(n + 1):
        t = k / n; a = 2 * math.pi * loops * t
        cx = x0 + (x1 - x0) * t; ctr = Vector((cx, y + math.cos(a) * r, z + math.sin(a) * r * 0.9 - 0.04 * math.sin(t * math.pi)))
        ring = [bm.verts.new(ctr + Vector((0, math.cos(2 * math.pi * q / seg) * tube, math.sin(2 * math.pi * q / seg) * tube))) for q in range(seg)]
        if prev:
            for q in range(seg): bm.faces.new((prev[q], prev[(q + 1) % seg], ring[(q + 1) % seg], ring[q]))
        prev = ring
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return C.new_obj(name, bm, "Rust")


def logwall():
    """Improvised timber barricade module (5.05 x 3.2 x 1.75): mismatched logs (different girth, length, grey/fresh), sawn beams, a lying rusty drum, tyres sunk in the
    faces, leaning pallets, nailed boards, a coil of wire, a sheet of tin and hemp straps. Core block fills the gaps so no light shows through; weathering + AO in vertex colour."""
    W, D = 5.05, 3.2
    rnd = random.Random(11)
    core = C.box("Core", "WoodDark", (0, 0, 0.74), (W - 0.1, 1.5, 1.48), bevel=0.0); tint_obj(core, 0.7)
    rows = [(0.30, 5, 0.0, "full", 0.0), (0.30 + 0.56, 4, 0.32, "split", 0.0), (0.30 + 1.12, 5, 0.0, "full", -0.05)]
    k = 0
    for z, cnt, off, mode, dz in rows:
        for i in range(cnt):
            y = 0.32 + off + i * 0.64 - D / 2
            rr = rnd.uniform(0.26, 0.36); zz = z + dz + (rr - 0.32) * 0.9 + rnd.uniform(-0.02, 0.03)
            style = rnd.random(); tv = rnd.uniform(0.68, 1.0)
            if mode == "full":
                ln = W - 0.04 - rnd.uniform(0, 0.55); cx = rnd.uniform(-0.04, 0.04) + rnd.choice((-1, 1)) * (W - ln) * 0.35
                if z > 1.0 and i in (1, 3) and rnd.random() < 0.7:                       # sawn beams / junk instead of a log
                    b = C.box(f"Beam{k}", "Wood" if i == 1 else "WoodDark", (cx, y, 1.42 + dz + 0.04), (ln, 0.34, 0.30), bevel=0.0, rot=(0, rnd.uniform(-0.012, 0.012), rnd.uniform(-0.01, 0.01))); tint_obj(b, tv)
                elif z < 0.5 and i == 2:                                                 # a rusty drum on its side in the bottom course
                    C.cylinder(f"Drum{k}", "Rust", (rnd.uniform(-1.0, 1.0), y, 0.30), 0.29, 1.0, axis='X', seg=12, bevel=0.0)
                    for hx in (-0.3, 0.3): C.cylinder(f"Hoop{k}", "Dark", (0.0 + hx * 0.0 + hx, y, 0.30), 0.298, 0.05, axis='X', seg=12, bevel=0.0)
                else:
                    o = bark_log(f"Log{k}", (cx, y, zz), ln, rr, 'X', seed=k, rows=2, seg=8, rings=1); tint_obj(o, tv)
            else:
                a, b = -W / 2 + 0.02, W / 2 - 0.02; m = rnd.uniform(-0.45, 0.45)
                o1 = bark_log(f"Log{k}a", ((a + m) / 2 - 0.01, y, zz), (m - a) - 0.04, rr, 'X', seed=k, rows=2, seg=8, rings=1); tint_obj(o1, tv)
                o2 = bark_log(f"Log{k}b", ((m + b) / 2 + 0.01, y, zz + rnd.uniform(-0.03, 0.03)), (b - m) - 0.04, rr * rnd.uniform(0.85, 1.05), 'X', seed=k + 50, rows=2, seg=8, rings=1); tint_obj(o2, tv * 0.9)
            k += 1
    # tyres sunk half into both faces, pallets leaning, boards nailed on top of the face
    tyre("TyreF1", (-1.6, -D / 2 + 0.05, 0.36), seed=1); tyre("TyreF2", (-1.1, -D / 2 + 0.03, 0.34), seed=2); tyre("TyreB1", (1.5, D / 2 - 0.05, 0.36), seed=3); tyre("TyreB2", (-1.8, D / 2 - 0.03, 0.34), seed=4)
    pallet("PalletF", (0.7, -D / 2 - 0.1, 0.44), (math.radians(-74), 0, math.radians(8)), 2)
    pallet("PalletB", (-0.9, D / 2 + 0.1, 0.44), (math.radians(74), 0, math.radians(-6)), 3)
    for q, (x, ln, tilt, yy) in enumerate(((1.6, 1.15, 0.03, -D / 2 - 0.045), (1.9, 0.8, -0.06, -D / 2 - 0.05), (-2.0, 1.3, 0.04, D / 2 + 0.045), (-1.6, 0.95, -0.03, D / 2 + 0.05))):
        pb = C.box(f"Board{q}", "Wood" if q % 2 else "WoodDark", (x, yy, 0.62 + ln / 2 - 0.1), (0.16, 0.035, ln), bevel=0.0, rot=(0, tilt, 0)); tint_obj(pb, 0.75)
        for nz in (0.12, ln - 0.14): C.cylinder(f"Nail{q}", "Dark", (x, yy + (-0.02 if yy < 0 else 0.02), 0.62 - 0.1 + nz), 0.012, 0.012, axis='Y', seg=6, bevel=0)
    sh = C.box("Tin", "Rust", (-0.35, -D / 2 - 0.04, 1.15), (0.95, 0.02, 0.62), bevel=0.0, rot=(0.1, 0.02, 0.14)); tint_obj(sh, 0.8)
    for q in range(5): C.box("TinRib", "Rust", (-0.35 - 0.38 + q * 0.19, -D / 2 - 0.052, 1.15), (0.035, 0.012, 0.62), bevel=0.0, rot=(0.1, 0.02, 0.14))
    coil("Coil", -2.1, -0.2, 0.15, 1.76)
    for q, sx in enumerate((-W * 0.27, W * 0.27)):
        rope_loop(f"Strap{q}", sx, W, D, 1.66)
    vc_roles()
    ensure_col([o for o in bpy.data.objects if o.type == 'MESH']); box_uv_missing()
    C.KEEP_UVS = True
    try: j = C.join_all("w")
    finally: C.KEEP_UVS = False
    nrnd = random.Random(77)
    def wear(co, n):
        g = 0.72 + 0.28 * min(1.0, max(0.0, co.z) / 0.5); r = (1.0, 1.0, 1.0)
        h = (int(math.floor(co.x * 17)) * 73856093 ^ int(math.floor(co.y * 17)) * 19349663 ^ int(math.floor(co.z * 17)) * 83492791) & 255
        low = max(0.0, 1.0 - co.z / 0.95)                                         # moss + mud creep up the lowest course
        if low > 0: r = (1.0 - 0.45 * low, 1.0 - 0.10 * low, 1.0 - 0.62 * low); g *= 1.0 - 0.12 * low
        if co.z > 1.0 and n.z > 0.5: r = (r[0] * 0.95, r[1] * 1.0, r[2] * 0.85)  # a dusting of green on the top course
        patch = math.sin(co.x * 2.1 + co.y * 1.7) * math.sin(co.x * 0.9 - co.y * 2.3)   # sun-bleached grey patches
        if patch > 0.55: r = (r[0] * 0.95, r[1] * 0.97, r[2] * 1.0); g *= 1.12
        g *= 0.9 + 0.1 * h / 255.0
        return (min(1.0, r[0] * g), min(1.0, r[1] * g), min(1.0, r[2] * g))
    bake_ao(j, nrays=12, far=0.7, floor=0.55, noise=0.07, seed=3, wear=wear)
    return j


def anchor_tree():
    """The winch / tow-line anchor tree: a sturdy felled-crown trunk 4.4 m tall (collider capsule r 0.55 is the code-built one), buttress flare, bark, cut branch stubs, a hemp lashing and a red cloth band at 1.5 m (the 'tie here' cue, built in)."""
    H, R = 4.4, 0.52
    bark_log("Trunk", (0, 0, H / 2), H, R, 'Z', seed=21, seg=14, rows=9, rings=3, stubs=False, taper=0.78, flare=0.14)
    rnd = random.Random(8)
    for j, (zz, ang) in enumerate(((2.6, 0.4), (3.2, 2.4), (3.7, 4.3), (2.1, 5.4))):          # cut branch stubs angled up from the trunk
        rr = R * (1 - 0.22 * zz / H) * 0.96
        base = Vector((math.cos(ang) * rr, math.sin(ang) * rr, zz)); out = Vector((math.cos(ang), math.sin(ang), 0.75)).normalized()
        sb = bmesh.new(); suv = sb.loops.layers.uv.new("UVMap")
        bmesh.ops.create_cone(sb, cap_ends=True, cap_tris=False, segments=7, radius1=0.12, radius2=0.085, depth=0.5)
        q = Vector((0, 0, 1)).rotation_difference(out)
        for v in sb.verts: v.co = q @ (v.co + Vector((0, 0, 0.2))) + base
        for f in sb.faces:
            f.material_index = 1 if len(f.verts) > 4 else 0; f.smooth = True
            for l in f.loops: l[suv].uv = (0.5, 0.5) if f.material_index else (l.vert.co.x * 2.5, l.vert.co.z * 2.5)
        tm = bpy.data.meshes.new("stub"); sb.to_mesh(tm); sb.free(); tm.materials.append(C.mat("LogBark")); tm.materials.append(C.mat("WoodEnd"))
        so = bpy.data.objects.new("Stub", tm); bpy.context.collection.objects.link(so)
    # hemp lashing: 5 coils, then a red cloth band over it
    rt = R * (1 - 0.22 * 1.5 / H)
    for k in range(5):
        z = 1.28 + k * 0.07; bm = bmesh.new(); ring = []
        n = 20
        for i in range(n):
            a = 2 * math.pi * i / n
            ring.append([bm.verts.new((math.cos(a) * (rt + 0.02 + dr) , math.sin(a) * (rt + 0.02 + dr), z + dz)) for dr, dz in ((0.0, 0.03), (0.03, 0.0), (0.0, -0.03), (-0.03, 0.0))])
        for i in range(n):
            for m in range(4):
                bm.faces.new((ring[i][m], ring[i][(m + 1) % 4], ring[(i + 1) % n][(m + 1) % 4], ring[(i + 1) % n][m]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); C.new_obj(f"Coil{k}", bm, "Rope")
    bm = bmesh.new(); top, bot = 1.95, 1.62; n = 24; rings = []
    for z in (bot, bot + 0.03, top - 0.03, top):
        rr = rt + (0.06 if z in (bot + 0.03, top - 0.03) else 0.035)
        rings.append([bm.verts.new((math.cos(2 * math.pi * i / n) * rr * (1 + 0.02 * math.sin(i * 3 + z * 9)), math.sin(2 * math.pi * i / n) * rr * (1 + 0.02 * math.sin(i * 3 + z * 9)), z)) for i in range(n)])
    for a, b in zip(rings[:-1], rings[1:]):
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); C.new_obj("RedBand", bm, "RedPaint")
    C.KEEP_UVS = True
    try: return C.join_all("t")
    finally: C.KEEP_UVS = False


# ---- winch hill ---------------------------------------------------------------------------------------------------------------
RUN, RISE, SUMMIT, DESC = 17.0, 6.5, 12.0, 20.0
LEN = RUN + SUMMIT + DESC
HW_LANE, HW = 5.6, 10.4
SKIRT = 2.0   # cribbing continues this far below the road surface so uneven ground never shows a gap (placed at y0 - SKIRT)


def h_lane(s):
    if s <= RUN: return RISE * s / RUN
    if s <= RUN + SUMMIT: return RISE
    return max(0.0, RISE * (1 - (s - RUN - SUMMIT) / DESC))


def h_cheek(s):
    if s <= RUN: return RISE * s / RUN
    return max(0.0, RISE * (1 - (s - RUN) / 32.0))


def deck(lat0, lat1, prof, role_a, role_b, seed, plank=0.8):
    """Planks laid across the road over the profile: every plank a thin box tilted to the local slope, varied length / width / warp, per-plank weathering tint, seams alternate."""
    rnd = random.Random(seed); w = lat1 - lat0; s = 0.0
    while s < LEN - 0.3:
        ln0 = rnd.choice((0.55, 0.7, 0.85, 1.0, 1.15)); s0, s1 = s, min(s + ln0, LEN) - 0.025; s += ln0
        z0, z1 = prof(s0), prof(s1)
        sm = (s0 + s1) / 2; zm = (z0 + z1) / 2; ln = math.hypot(s1 - s0, z1 - z0); ang = math.atan2(z1 - z0, s1 - s0)
        role = role_a if rnd.random() < 0.62 else role_b
        grey = rnd.random() < 0.22
        if grey: role = "WoodGrey"
        short = rnd.uniform(0, 0.2) if rnd.random() < 0.35 else rnd.uniform(0, 0.05)       # boards not cut to the same length
        shift = rnd.uniform(-1, 1) * short * 0.5
        o = C.box("Plank", role, ((lat0 + lat1) / 2 + shift, sm, zm - 0.06 + rnd.uniform(-0.012, 0.014)), (w - short, ln, 0.12), bevel=0.0, rot=(ang + rnd.uniform(-0.012, 0.012), rnd.uniform(-0.006, 0.006), 0))
        v = rnd.uniform(0.62, 1.08)
        kind = rnd.random()   # second tint family per board so rows do not read as one repeating texture: warm fresh / honey / sun-bleached silver / damp olive-brown
        if grey: tc = (v * 0.90, v * 0.92, v * 0.88)
        elif kind < 0.30: tc = (v, v * rnd.uniform(0.94, 1.0), v * rnd.uniform(0.84, 0.97))
        elif kind < 0.55: tc = (min(1.0, v * 1.10), v * 0.92, v * 0.66)
        elif kind < 0.78: tc = (v * 0.95, v * 0.95, v * 0.92)
        else: tc = (v * 0.78, v * 0.82, v * 0.62)
        tint_obj(o, tc)   # grey-green weathered boards vs warm fresh ones


def cleats(lat0, lat1, s_a, s_b, pitch, prof, seed):
    """Grip cleats nailed across the ramp: thin battens standing 5 cm proud of the deck."""
    rnd = random.Random(seed); s = s_a
    while s < s_b:
        z0, z1 = prof(s - 0.05), prof(s + 0.05); ang = math.atan2(z1 - z0, 0.1); zm = (z0 + z1) / 2
        b = C.box("Cleat", "WoodDark", ((lat0 + lat1) / 2, s, zm + 0.025), (lat1 - lat0 - 0.15 - rnd.uniform(0, 0.4), 0.1, 0.055), bevel=0.0, rot=(ang, 0, 0)); tint_obj(b, rnd.uniform(0.55, 0.8))
        s += pitch + rnd.uniform(-0.15, 0.15)


def wedge_chock(name, c, yaw, slope, size=(0.46, 1.0, 0.4), seed=0):
    """Chiselled timber wheel chock (a wedge cut from a square baulk): sloping face with adze facets, chamfered bottom edges, an iron spike through the heel and a hemp tie loop.
    Built on an empty (c = foot centre, yaw about Z, slope = tilt about X so it sits flush on the ramp)."""
    rnd = random.Random(seed); w, L, h = size
    par = bpy.data.objects.new(name + "_p", None); bpy.context.collection.objects.link(par); par.location = c; par.rotation_euler = (slope, 0, yaw)
    bm = bmesh.new()
    ch = 0.04   # chamfer
    pts = [(-w / 2 + ch, -L / 2, 0), (w / 2 - ch, -L / 2, 0), (w / 2, -L / 2, ch), (w / 2, -L / 2, 0.02), (-w / 2, -L / 2, 0.02), (-w / 2, -L / 2, ch)]
    # profile in Y-Z (a right triangle: toe at -Y knife edge, heel at +Y full height), extruded across X with a chamfer on each foot edge
    prof = [(-L / 2, 0.0), (L / 2, 0.0), (L / 2, h), (-L / 2 + 0.06, 0.03)]
    verts = {}
    for sx in (-1, 1):
        for q, (y, z) in enumerate(prof):
            inset = ch if z < 0.01 else 0.0
            verts[(sx, q)] = bm.verts.new((sx * (w / 2 - inset), y, z))
    # facet the slope with 4 adze steps: extra verts along the hypotenuse offset alternately
    for sx in (-1, 1):
        pass
    for q in range(4):
        a, b = q, (q + 1) % 4
        bm.faces.new((verts[(-1, a)], verts[(1, a)], verts[(1, b)], verts[(-1, b)]))
    bm.faces.new([verts[(-1, q)] for q in range(4)][::-1]); bm.faces.new([verts[(1, q)] for q in range(4)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # adze facets: subdivide the slope face once and pull alternate rows in
    slope_face = [f for f in bm.faces if abs(f.normal.y) < 0.6 and f.normal.z > 0.5]
    if slope_face:
        r = bmesh.ops.subdivide_edges(bm, edges=list({e for f in slope_face for e in f.edges if abs(e.verts[0].co.x - e.verts[1].co.x) < 1e-4}), cuts=3, use_grid_fill=True)
        for v in bm.verts:
            if abs(v.co.x) < w / 2 - 0.01 and v.co.y > -L / 2 + 0.1 and v.co.z > 0.05: v.co.z -= 0.012 * ((int((v.co.y + L) * 9) + int(v.co.x * 13)) % 2)
    o = C.new_obj(name, bm, "WoodDark", par); tint_obj(o, 0.8)
    # iron spike through the heel, hemp tie loop
    sp = C.cylinder(name + "_spike", "Metal", (0, L / 2 - 0.07, h * 0.62), 0.016, 0.34, axis='Y', seg=6, bevel=0.0, parent=par); tint_obj(sp, 0.9)
    C.cylinder(name + "_head", "Rust", (0, L / 2 + 0.11, h * 0.62), 0.032, 0.02, axis='Y', seg=8, bevel=0.0, parent=par)
    bmr = bmesh.new(); prev = None; segs = 5; steps = 9
    for k in range(steps + 1):
        a = math.pi * k / steps; cx = math.cos(a) * 0.1; cz = h * 0.62 + math.sin(a) * 0.14
        ring = [bmr.verts.new((cx + math.cos(2 * math.pi * q / segs) * 0.017, L / 2 + 0.04 + math.sin(2 * math.pi * q / segs) * 0.017, cz)) for q in range(segs)]
        if prev:
            for q in range(segs): bmr.faces.new((prev[q], prev[(q + 1) % segs], ring[(q + 1) % segs], ring[q]))
        prev = ring
    bmesh.ops.recalc_face_normals(bmr, faces=bmr.faces[:])
    tint_obj(C.new_obj(name + "_rope", bmr, "Rope", par), 0.85)
    return par


def crib(lat, low, high, r=0.28, d=0.52, seed=0, shift=0.0):
    """Stacked logs lying along the road at lateral `lat`: one course per d metres of height, each log only where the face is tall enough."""
    rnd = random.Random(seed); step = 0.25; j = 0
    z = -SKIRT + r + shift
    while z + r <= RISE + 0.05:
        run = None; segs = []
        s = 0.0
        while s <= LEN + 1e-6:
            ok = low(s) - 0.02 <= z - r and z + r <= high(s) + 0.02 and z >= -SKIRT + r - 1e-6
            if ok and run is None: run = s
            if (not ok or s + step > LEN + 1e-6) and run is not None:
                end = s if not ok else min(s, LEN); segs.append((run, end)); run = None
            s += step
        for (a, b) in segs:
            if b - a < 1.2: continue
            n = max(1, int(math.ceil((b - a) / 7.0))); ln = (b - a) / n
            for q in range(n):
                log(f"Crib{j}", (lat, a + ln * (q + 0.5), z), ln - 0.03, r, 'Y', seg=6, seed=seed * 1000 + j); j += 1
        z += d
    return j


def winch():
    deck(-HW_LANE, HW_LANE, h_lane, "WoodDark", "Wood", 5)
    for sx in (-1, 1): deck(sx * HW_LANE if sx > 0 else -HW, sx * HW if sx > 0 else -HW_LANE, h_cheek, "Wood", "WoodDark", 8 + sx)
    zero = lambda s: -9.0
    for sx in (-1, 1):
        crib(sx * (HW - 0.28), zero, h_cheek, seed=3 + sx)               # outer face
        crib(sx * (HW_LANE + 0.28), h_cheek, h_lane, seed=23 + sx)       # the step between lane and cheek on the descent
    # heavy edge beams along the lane/cheek joint following the profile
    pts = [0, RUN, RUN + SUMMIT, LEN]
    for sx in (-1, 1):
        for a, b in zip(pts[:-1], pts[1:]):
            n = int(math.ceil((b - a) / 1.5))   # short pieces: the game bends the hill along the road
            for q in range(n):
                s0, s1 = a + (b - a) * q / n, a + (b - a) * (q + 1) / n
                z0, z1 = h_lane(s0), h_lane(s1); ln = math.hypot(s1 - s0, z1 - z0); ang = math.atan2(z1 - z0, s1 - s0)
                C.box("Beam", "WoodDark", (sx * HW_LANE, (s0 + s1) / 2, (z0 + z1) / 2 + 0.02), (0.3, ln + 0.02, 0.22), bevel=0.0, rot=(ang, 0, 0))
    # toe log across the foot of the ramp so it reads as a built ramp
    tl = log("Toe", (0, 0.3, 0.2), HW_LANE * 2, 0.3, 'X', seed=99)
    cleats(-HW_LANE + 0.2, HW_LANE - 0.2, 1.2, RUN - 0.6, 1.9, h_lane, 77)
    cleats(-HW_LANE + 0.2, HW_LANE - 0.2, RUN + SUMMIT + 1.5, RUN + SUMMIT + 6.0, 2.4, h_lane, 78)
    # bolts through the heavy edge beams
    for sx in (-1, 1):
        for sv in [x * 1.5 + 0.7 for x in range(int(LEN / 1.5))]:
            if sv > LEN - 0.5: break
            C.cylinder("Bolt", "Dark", (sx * HW_LANE, sv, h_lane(sv) + 0.135), 0.03, 0.02, seg=6, bevel=0.0)
    # wheel chocks: a pair at the foot of the ramp (toe-side, beside the lane) and a pair on the summit where the car parks after the winch pull
    ang = math.atan2(RISE, RUN)
    for q, sx in enumerate((-1, 1)):
        wedge_chock(f"ChockFoot{q}", (sx * 3.7, 1.9, h_lane(1.9)), math.radians(sx * 6), -ang, seed=q + 1)
        wedge_chock(f"ChockTop{q}", (sx * 3.2, RUN + 2.6, RISE), math.radians(180 - sx * 8), 0.0, seed=q + 5)
    vc_roles()
    ensure_col([o for o in bpy.data.objects if o.type == 'MESH']); box_uv_missing()
    C.KEEP_UVS = True
    try: j = C.join_all("h")
    finally: C.KEEP_UVS = False
    def wear(co, n):
        m = 1.0; r = (1.0, 1.0, 1.0)
        if n.z > 0.5 and co.z > -0.5:
            if abs(abs(co.x) - 1.25) < 0.55 and 0 < co.y < LEN: m *= 0.70                 # dark wheel-track polish / oil
            if co.y < 4.0:                                                                    # mud thrown at the foot: a brown film that fades up the ramp
                f = 1.0 - co.y / 4.0; r = (1.0 - 0.22 * f, 1.0 - 0.42 * f, 1.0 - 0.52 * f); m *= 1.0 - 0.15 * f
            if co.y > LEN - 6.0 and abs(co.x) < HW_LANE:                                    # mud dragged off the descent
                f = (co.y - (LEN - 6.0)) / 6.0; r = (r[0] * (1.0 - 0.18 * f), r[1] * (1.0 - 0.34 * f), r[2] * (1.0 - 0.44 * f))
        if co.z < 1.2 and abs(co.x) > HW_LANE:                                               # moss and damp on the low crib logs
            f = 1.0 - max(0.0, co.z) / 1.2; r = (r[0] * (1.0 - 0.34 * f), r[1] * (1.0 - 0.05 * f), r[2] * (1.0 - 0.5 * f)); m *= 1.0 - 0.14 * f
        patch = math.sin(co.x * 0.7 + co.y * 0.31) * math.sin(co.y * 0.53 - co.x * 0.4)      # big bleached / damp patches break the plank repeat
        if patch > 0.5: m *= 1.08
        elif patch < -0.5: m *= 0.86
        return (min(1.0, r[0] * m), min(1.0, r[1] * m), min(1.0, r[2] * m))
    bake_ao(j, nrays=8, far=0.9, floor=0.45, noise=0.05, seed=5, wear=wear)
    return j


if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else None
    b = {"Own_Prop_WarnDrum": drum, "Own_Prop_LogWall": logwall, "Own_Prop_WinchHill": winch, "Own_Prop_AnchorTree": anchor_tree}
    if only: b = {k: v for k, v in b.items() if k in only}
    C.run_assets(b, "Obstacles")
