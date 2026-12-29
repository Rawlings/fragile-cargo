"""Per-player hats, backpacks and boots for the four Quaternius rider looks (silhouette + colour read at a glance). Headless:
  Blender -b -P Tools/blender/make_rider_gear.py -- [--export DIR] [--sheet DIR]
Built in the model space of each T-pose body (face = +Y here, left = -X, up = Z), fitted by ray casts onto the real torso, exported with the body's
axis settings so Unity gets the character's own space. One FBX per look: objects HeadGear / Pack / Straps / Boot_l / Boot_r; materials by name Gear_* (colours set by QuaterniusCharacters)."""
import bpy, bmesh, math, os, sys
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/_Project/Art/Characters/Quaternius/")
LOOKS = [("Male", ["Hair_SimpleParted"]), ("Male", ["Hair_Buzzed", "Hair_Beard"]), ("Female", ["Hair_Long"]), ("Female", ["Hair_Buns"])]
ACCENT = [(0.95, 0.36, 0.03), (0.03, 0.22, 0.85), (0.75, 0.03, 0.05), (0.98, 0.70, 0.02)]  # keep in step with RealisticRider.Shirt
COLOURS = {"Gear_Dark": (0.045, 0.035, 0.03), "Gear_Canvas": (0.55, 0.42, 0.24), "Gear_Straw": (0.82, 0.62, 0.22), "Gear_White": (0.85, 0.83, 0.78), "Gear_Leather": (0.16, 0.07, 0.025)}


def mat(name, colour):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*colour, 1)
    return m


def M(key, look):
    return mat(key, ACCENT[look] if key == "Gear_Accent" else COLOURS[key])


def obj(name, bm, material, bevel=0.0, smooth=True):
    me = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    me.materials.append(material)
    if bevel > 0:
        mod = o.modifiers.new("b", 'BEVEL'); mod.width = bevel; mod.segments = 3; mod.limit_method = 'ANGLE'
    for p in me.polygons: p.use_smooth = smooth
    return o


def box(c, size, material, bevel=0.02, taper=1.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        k = taper if v.co.z > 0 else 1.0
        v.co = Vector((v.co.x * size[0] * k, v.co.y * size[1], v.co.z * size[2])) + Vector(c)
    return obj("box", bm, material, bevel)


def ellipsoid(c, r, material, zmin=-2.0, seg=24):
    """zmin: cut the sphere below this fraction of the z radius (open bottom dome)."""
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=16, radius=1)
    if zmin > -1:
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < zmin - 1e-4], context='VERTS')
    for v in bm.verts: v.co = Vector((v.co.x * r[0], v.co.y * r[1], v.co.z * r[2])) + Vector(c)
    return obj("ell", bm, material)


def revolve(c, profile, material, ys=1.0, seg=32):
    """Surface of revolution from (radius, height) pairs; ys stretches front-back."""
    bm = bmesh.new()
    rings = [[bm.verts.new((c[0] + r * math.cos(2 * math.pi * i / seg), c[1] + ys * r * math.sin(2 * math.pi * i / seg), c[2] + z)) for i in range(seg)] for r, z in profile]
    for a, b in zip(rings, rings[1:]):
        for i in range(seg): bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
    return obj("rev", bm, material)


def tube(points, radius, material, seg=8, flat=1.0, closed=False):
    """Swept tube; flat < 1 squashes it into a webbing strap (thin away from the body)."""
    pts = [Vector(p) for p in points]; n = len(pts); bm = bmesh.new(); rings = []
    for i, p in enumerate(pts):
        t = (pts[(i + 1) % n] - pts[i - 1]) if closed else (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)])
        t.normalize()
        side = t.cross(Vector((0, 0, 1)))
        if side.length < 0.05: side = t.cross(Vector((0, 1, 0)))
        if abs(t.x) < 0.5: side = Vector((1, 0, 0)) - t * t.x  # straps: width runs across the body
        side.normalize(); nor = t.cross(side).normalized()
        rings.append([bm.verts.new(p + side * radius * math.cos(2 * math.pi * k / seg) + nor * radius * flat * math.sin(2 * math.pi * k / seg)) for k in range(seg)])
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for k in range(seg): bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    if not closed:
        bm.faces.new(rings[0]); bm.faces.new(rings[-1])
    return obj("tube", bm, material)


def cyl(a, b, r, material, seg=16, bevel=0.008):
    a, b = Vector(a), Vector(b); d = b - a; bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d.length)
    bm.transform(Matrix.Translation((a + b) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4())
    return obj("cyl", bm, material, bevel)


def join(name, parts):
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        bpy.context.view_layer.objects.active = o; o.select_set(True)
        for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
        o.select_set(False)
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; o.data.name = name
    return o


def load(look):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body, hair = LOOKS[look]
    bpy.ops.import_scene.fbx(filepath=ROOT + "Superhero_%s_FullBody.fbx" % body)
    for h in hair: bpy.ops.import_scene.fbx(filepath=ROOT + "Hair/%s.fbx" % h)
    bpy.context.view_layer.update()
    skin = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices) if "uper" in o.name else 0)
    tree = BVHTree.FromPolygons([skin.matrix_world @ v.co for v in skin.data.vertices], [list(p.vertices) for p in skin.data.polygons])
    return tree


def surface(tree, x, y, z, centre=(0.0, 1.33), gap=0.022):
    """The point just outside the torso on the ray from (x, centre) through (y, z)."""
    c = Vector((x, centre[0], centre[1])); d = (Vector((x, y, z)) - c).normalized()
    hit = tree.ray_cast(c + d * 0.6, -d, 0.6)[0]
    return (hit + d * gap) if hit is not None else Vector((x, y, z))


def straps(tree, look, dz, back):
    parts = []
    for sx in (-1, 1):
        x = sx * (0.095 if look < 2 else 0.085)
        path = [Vector((x, back - 0.02, 1.40 + dz))]
        for a in range(150, -36, -12):  # from behind the shoulder, over it, down the chest
            y, z = math.cos(math.radians(a)) * 0.3, 1.33 + dz + math.sin(math.radians(a)) * 0.3
            path.append(surface(tree, x, y, z, (-0.02, 1.33 + dz)))
        parts.append(tube(path, 0.026, M("Gear_Dark", look), flat=0.32))
    # sternum strap
    l = surface(tree, -0.085, 0.3, 1.34 + dz, (-0.02, 1.34 + dz), 0.03); r = Vector((-l.x, l.y, l.z))
    mid = surface(tree, 0.0, 0.3, 1.34 + dz, (-0.02, 1.34 + dz), 0.03)
    parts.append(tube([l, (mid.x, max(mid.y, l.y), mid.z), r], 0.012, M("Gear_Dark", look), flat=0.5))
    parts.append(box((0, max(mid.y, l.y) + 0.004, mid.z), (0.04, 0.016, 0.03), M("Gear_Accent", look), 0.005))
    return join("Straps", parts)


def boots(look):
    """Chunky work boots lofted round each bare foot (the body mesh has toes); rigid on the foot bones."""
    skin = next(o for o in bpy.data.objects if o.type == 'MESH' and "uper" in o.name and len(o.data.vertices) > 2000)
    P = [skin.matrix_world @ v.co for v in skin.data.vertices]
    out = []
    for name, sx in (("Boot_l", -1), ("Boot_r", 1)):
        foot = [p for p in P if p.z < 0.10 and p.x * sx > 0]
        y0, y1 = min(p.y for p in foot) - 0.014, max(p.y for p in foot) + 0.016
        n = 12; secs = []
        for i in range(n + 1):
            y = y0 + (y1 - y0) * i / n; half = (y1 - y0) / n
            q = [p for p in foot if abs(p.y - y) < half] or foot
            secs.append((y, min(p.x for p in q) - 0.012, max(p.x for p in q) + 0.012, max(p.z for p in q) + 0.018))

        def loft(zlo, ztop, grow, material):
            bm = bmesh.new(); rings = []
            for i, (y, a, b, top) in enumerate(secs):
                end = 0.62 if i in (0, n) else 0.9 if i in (1, n - 1) else 1.0
                cx, hx = (a + b) / 2, ((b - a) / 2 + grow) * end
                hi = ztop if ztop is not None else max(0.045, min(top, 0.125) * (0.7 + 0.3 * end))
                cz, hz = (zlo + hi) / 2, (hi - zlo) / 2
                ring = []
                for k in range(20):
                    t = 2 * math.pi * k / 20; c, d = math.cos(t), math.sin(t)
                    e = 0.55 if d > 0 else 0.3   # rounded top, flat base
                    ring.append(bm.verts.new((cx + hx * math.copysign(abs(c) ** 0.55, c), y, cz + hz * math.copysign(abs(d) ** e, d))))
                rings.append(ring)
            for a_, b_ in zip(rings, rings[1:]):
                for k in range(20): bm.faces.new((a_[k], a_[(k + 1) % 20], b_[(k + 1) % 20], b_[k]))
            bm.faces.new(rings[0]); bm.faces.new(rings[-1])
            return obj("boot", bm, material)
        ank = [p for p in P if 0.14 < p.z < 0.18 and p.x * sx > 0]
        ac = Vector(((min(p.x for p in ank) + max(p.x for p in ank)) / 2, (min(p.y for p in ank) + max(p.y for p in ank)) / 2, 0))
        r = (max(p.x for p in ank) - min(p.x for p in ank)) / 2 + 0.018
        ry = (max(p.y for p in ank) - min(p.y for p in ank)) / 2 + 0.018
        parts = [loft(0.004, None, 0.0, M("Gear_Leather", look)), loft(-0.008, 0.026, 0.007, M("Gear_Dark", look)),
                 revolve((ac.x, ac.y, 0.0), [(r + 0.006, 0.05), (r, 0.12), (r + 0.002, 0.19)], M("Gear_Leather", look), ys=ry / r),
                 revolve((ac.x, ac.y, 0.0), [(r + 0.001, 0.175), (r + 0.012, 0.185), (r + 0.01, 0.208), (r - 0.012, 0.205)], M("Gear_Dark", look), ys=ry / r)]
        out.append(join(name, parts))
    return out


def build(look):
    tree = load(look)
    female = look >= 2
    dz = -0.045 if female else 0.0
    back = -0.130 if female else -0.160     # y of the back surface behind the shoulder blades
    A, D, C = M("Gear_Accent", look), M("Gear_Dark", look), M("Gear_Canvas", look)
    hz = 1.755 + dz                          # hat line, above the brows
    head, pack = [], []
    if look == 0:      # orange hard hat + tall expedition pack with a bedroll
        head.append(ellipsoid((0, -0.012, hz), (0.112, 0.134, 0.115), A, zmin=0.0))
        head.append(revolve((0, -0.006, hz), [(0.108, 0.012), (0.152, -0.004), (0.150, -0.014), (0.104, -0.002)], A, ys=1.12))
        head.append(tube([(0, -0.012 + 0.136 * math.cos(t), hz + 0.117 * math.sin(t)) for t in [math.radians(a) for a in range(12, 169, 12)]], 0.020, A, flat=0.5))
        head.append(box((0, 0.128, hz + 0.04), (0.052, 0.02, 0.042), M("Gear_White", look), 0.008))
        y = back - 0.10
        pack += [box((0, y, 1.29), (0.34, 0.19, 0.42), A, 0.06, 0.9), box((0, y - 0.105, 1.20), (0.24, 0.07, 0.18), A, 0.03),
                 box((0, y - 0.005, 1.47), (0.33, 0.215, 0.09), A, 0.035), box((0, y - 0.146, 1.24), (0.20, 0.012, 0.02), D, 0.004),
                 cyl((-0.23, y, 1.565), (0.23, y, 1.565), 0.072, C)]
        for sx in (-0.11, 0.11):
            pack.append(cyl((sx - 0.012, y, 1.565), (sx + 0.012, y, 1.565), 0.077, D))
            pack.append(box((sx, y - 0.108, 1.38), (0.026, 0.016, 0.2), D, 0.004))
    elif look == 1:    # blue beanie with a white pom-pom + round rucksack carrying a rope coil
        head.append(ellipsoid((0, -0.016, hz - 0.012), (0.099, 0.116, 0.118), A, zmin=0.02))
        head.append(revolve((0, -0.014, hz - 0.014), [(0.098, 0.0), (0.110, 0.004), (0.108, 0.048), (0.094, 0.052)], A, ys=1.16))
        head.append(ellipsoid((0, -0.028, hz + 0.128), (0.045, 0.045, 0.042), M("Gear_White", look)))
        y = back - 0.09
        pack += [ellipsoid((0, y, 1.29), (0.175, 0.115, 0.22), A), box((0, y - 0.07, 1.20), (0.23, 0.09, 0.14), A, 0.035)]
        for i, rr in enumerate((0.115, 0.098, 0.082)):
            pack.append(tube([(rr * math.cos(t), y - 0.115 - 0.012 * i, 1.34 + rr * math.sin(t)) for t in [2 * math.pi * k / 24 for k in range(24)]], 0.018, C, closed=True))
        pack.append(box((0, y - 0.135, 1.44), (0.04, 0.03, 0.09), D, 0.008))
    elif look == 2:    # wide straw sun hat with a red band + red daypack
        S = M("Gear_Straw", look)
        head.append(revolve((0, -0.014, hz - 0.004), [(0.098, 0.004), (0.17, -0.006), (0.232, -0.022), (0.235, -0.012), (0.172, 0.008), (0.112, 0.022),
                                                       (0.104, 0.086), (0.078, 0.108), (0.002, 0.114)], S, ys=1.08))
        head.append(revolve((0, -0.014, hz - 0.004), [(0.117, 0.020), (0.1125, 0.056)], A, ys=1.085))
        y = back - 0.085
        pack += [box((0, y, 1.23), (0.27, 0.15, 0.32), A, 0.07, 0.82), box((0, y - 0.085, 1.17), (0.19, 0.05, 0.13), A, 0.022),
                 box((0, y - 0.113, 1.20), (0.15, 0.012, 0.018), D, 0.004), cyl((0.165, y, 1.10), (0.165, y, 1.30), 0.042, M("Gear_White", look)),
                 cyl((0.165, y, 1.30), (0.165, y, 1.335), 0.022, D)]
    else:              # yellow bandana with tails + yellow pack with a map tube
        head.append(ellipsoid((0, -0.008, hz - 0.035), (0.106, 0.130, 0.126), A, zmin=0.2))
        head.append(revolve((0, -0.008, hz - 0.012), [(0.104, -0.004), (0.113, 0.0), (0.103, 0.028)], A, ys=1.2))
        head.append(ellipsoid((0, -0.152, hz - 0.012), (0.036, 0.03, 0.028), A))
        for sx in (-1, 1):
            head.append(tube([(sx * 0.01, -0.157, hz - 0.015), (sx * 0.05, -0.187, hz - 0.07), (sx * 0.072, -0.192, hz - 0.14)], 0.022, A, flat=0.25))
        y = back - 0.085
        pack += [box((0, y, 1.22), (0.30, 0.14, 0.27), A, 0.055, 0.9), box((0, y - 0.078, 1.265), (0.31, 0.03, 0.13), A, 0.015),
                 box((0, y - 0.099, 1.22), (0.035, 0.014, 0.05), D, 0.004),
                 cyl((-0.23, y - 0.01, 1.10), (0.20, y - 0.01, 1.47), 0.045, C), cyl((0.185, y - 0.01, 1.457), (0.235, y - 0.01, 1.50), 0.052, D)]
    h = join("HeadGear", head); p = join("Pack", pack); s = straps(tree, look, dz, back)
    return [h, p, s] + boots(look)


def export(look, parts, outdir):
    """Same axis settings as the body FBX round trip, so no turn: the gear lands in the character's own space."""
    os.makedirs(outdir, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4); o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(outdir, "RiderGear_%d.fbx" % look), use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE')


def sheet(look, outdir):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = True
    sc.render.resolution_x, sc.render.resolution_y = 420, 520
    skin = mat("sheet_skin", (0.45, 0.25, 0.17))
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.name not in ("HeadGear", "Pack", "Straps", "Boot_l", "Boot_r"):
            o.data.materials.clear(); o.data.materials.append(mat("sheet_hair", (0.08, 0.05, 0.03)) if o.name.startswith(("Hair", "Eyebrow", "Eyes")) else skin)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.05
    zoom = os.environ.get("GEAR_FEET")
    if zoom: cam.data.ortho_scale = 0.55
    os.makedirs(outdir, exist_ok=True)
    for tag, ang in (("front", 25), ("side", 90), ("back", 155)):
        a = math.radians(ang); target = Vector((0, 0, 0.12 if zoom else 1.45))
        cam.location = target + Vector((math.sin(a) * 4, math.cos(a) * 4, 0.6))
        cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(outdir, "gear_%d_%s.png" % (look, tag)); bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for i in range(4):
        parts = build(i)
        if "--export" in argv: export(i, parts, argv[argv.index("--export") + 1])
        if "--sheet" in argv: sheet(i, argv[argv.index("--sheet") + 1])
        print("INSPECT gear", i, sum(len(o.data.polygons) for o in parts))
