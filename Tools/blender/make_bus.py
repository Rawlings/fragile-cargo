"""Headless Blender: builds the expedition minibus exterior shell. Run: Tools/blender/run.sh build
Coordinates: Unity-like art space (metres, +Z up in Blender == +Y up in Unity; nose along Blender +Y == Unity +Z). Spec mirrors CarModels.Minibus.cs."""
import bpy, bmesh, math, sys, json
from mathutils import Vector

SPEC = dict(half=1.08, zNose=2.80, zTail=-2.80, floor=0.72, belt=1.50, roofIn=2.60, roofTop=2.84, axle=1.32, tyreR=0.45, tyreW=0.30, track=1.0)
S = SPEC

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, rgb, rough=0.6, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1)
    return m

MATS = {}
def M(name):
    if not MATS:
        MATS.update(paint=mat("Paint", (0.12, 0.36, 0.32), .55), cream=mat("Cream", (0.80, 0.74, 0.56), .6), glass=mat("Glass", (0.10, 0.16, 0.18), .1),
                    dark=mat("Dark", (0.04, 0.04, 0.045), .4), steel=mat("Steel", (0.45, 0.46, 0.48), .35, .6), rust=mat("Rust", (0.40, 0.19, 0.08), .8),
                    lamp=mat("Lamp", (1, .95, .75), .2), tyre=mat("Tyre", (0.05, 0.05, 0.055), .9), accent=mat("Accent", (0.86, 0.40, 0.11), .6))
    return MATS[name]

def obj(name, mesh_fn, mname, bevel=0.0, parent=None):
    me = bpy.data.meshes.new(name); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    bm = bmesh.new(); mesh_fn(bm); bm.to_mesh(me); bm.free()
    o.data.materials.append(M(mname))
    for p in o.data.polygons: p.use_smooth = bevel > 0
    if bevel > 0:
        b = o.modifiers.new("Bevel", 'BEVEL'); b.width = bevel; b.segments = 3; b.limit_method = 'ANGLE'
    if parent: o.parent = parent
    return o

def box(cx, cy, cz, sx, sy, sz):
    def f(bm):
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
        bmesh.ops.translate(bm, vec=(cx, cy, cz), verts=bm.verts)
    return f

def loft(profile, z0, z1, taper_top=0.0):
    """Extruded side profile (list of (y,z)) across width x=+-half: for hood/cabin silhouettes."""
    def f(bm):
        h = S["half"]
        vs = [[bm.verts.new((sx * (h - (taper_top if z > S["belt"] else 0)), y, z)) for (y, z) in profile] for sx in (-1, 1)]
        n = len(profile)
        bm.faces.new(vs[0][::-1]); bm.faces.new(vs[1])
        for i in range(n):
            j = (i + 1) % n; bm.faces.new((vs[0][i], vs[0][j], vs[1][j], vs[1][i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return f

def cyl(cx, cy, cz, r, d, axis='X', seg=24):
    def f(bm):
        bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d)
        rot = {'X': (0, math.pi / 2, 0), 'Y': (math.pi / 2, 0, 0), 'Z': (0, 0, 0)}[axis]
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=__import__('mathutils').Euler(rot).to_matrix(), verts=bm.verts)
        bmesh.ops.translate(bm, vec=(cx, cy, cz), verts=bm.verts)
    return f

def build():
    reset()
    root = bpy.data.objects.new("BusShell", None); bpy.context.collection.objects.link(root)
    h, zn, zt, fl, belt, rin, rt = S["half"], S["zNose"], S["zTail"], S["floor"], S["belt"], S["roofIn"], S["roofTop"]
    # lower body: slab-sided, hood sloping to bull-bar nose (profile in (y, z))
    lower = [(zt, fl + .05), (zt, belt), (1.25, belt), (1.9, belt - .05), (2.35, belt - .18), (zn - .1, belt - .30), (zn, fl + .30), (zn - .1, fl + .05)]
    obj("Lower", loft(lower, 0, 0), "paint", bevel=.07, parent=root)
    # cabin: glass band and cream roof deck
    cab = [(zt + .05, belt), (zt + .05, rin), (1.55, rin), (1.95, belt + .10)]
    obj("Cabin", loft(cab, 0, 0, taper_top=.05), "glass", bevel=.04, parent=root)
    obj("Roof", box(0, -.5, rin + .06, 2 * h - .1, 4.6, .14), "cream", bevel=.05, parent=root)
    for sx in (-1, 1):
        for y in (-2.45, -1.15, .15, 1.45):   # pillars
            obj("Pillar", box(sx * (h - .04), y, (belt + rin) / 2, .09, .10, rin - belt), "paint", bevel=.02, parent=root)
        obj("Belt", box(sx * (h + .005), -.45, belt, .02, 5.0, .06), "accent", parent=root)
    # wheel arches: dark flares sitting on the body at the real axle positions
    for ay in (S["axle"], -S["axle"]):
        for sx in (-1, 1):
            obj("Arch", box(sx * (h + .06), ay, fl + .55, .22, 1.35, .12), "dark", bevel=.05, parent=root)
            obj("Wheel", cyl(sx * (S["track"] + .34), ay, S["tyreR"], S["tyreR"], S["tyreW"], 'X', 32), "tyre", bevel=.03, parent=root)
            obj("Rim", cyl(sx * (S["track"] + .34 + sx * .16), ay, S["tyreR"], .27, .02, 'X', 16), "steel", parent=root)
    # front: bull bar, grille, lamps, bumper
    obj("Bumper", box(0, zn + .12, fl + .05, 2 * h + .1, .22, .25), "dark", bevel=.04, parent=root)
    obj("Grille", box(0, zn - .02, fl + .55, 1.3, .06, .45), "dark", parent=root)
    for sx in (-1, 1):
        obj("Lamp", cyl(sx * .8, zn - .02, fl + .70, .15, .08, 'Y', 20), "lamp", parent=root)
        obj("BarUp", cyl(sx * .55, zn + .22, fl + .55, .035, .9, 'Z', 8), "steel", parent=root)
    obj("BarTop", cyl(0, zn + .22, fl + 1.0, .035, 1.2, 'X', 8), "steel", parent=root)
    # rear bumper + roof rack
    obj("RearBumper", box(0, zt - .12, fl + .05, 2 * h + .1, .22, .25), "dark", bevel=.04, parent=root)
    obj("Rack", box(0, -.4, rt + .06, 2 * h - .25, 4.1, .05), "steel", bevel=.01, parent=root)
    for sx in (-1, 1): obj("RackRail", box(sx * (h - .12), -.4, rt + .20, .04, 4.1, .30), "steel", parent=root)
    return root

def export(path_fbx):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=path_fbx, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=True)

def inspect():
    tris = 0; lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    dg = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type != 'MESH': continue
        e = o.evaluated_get(dg); me = e.to_mesh(); tris += sum(len(p.vertices) - 2 for p in me.polygons)
        for v in me.vertices:
            w = e.matrix_world @ v.co
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
        e.to_mesh_clear()
    return dict(tris=tris, size=[round(x, 3) for x in (hi - lo)], min=[round(x, 3) for x in lo], max=[round(x, 3) for x in hi],
                objects=sorted({o.name for o in bpy.data.objects}))

def render_sheet(out_png, res=360):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
    sc.render.resolution_x = sc.render.resolution_y = res; sc.render.image_settings.file_format = 'PNG'
    sc.display.shading.show_cavity = True
    w = bpy.data.worlds.new("w"); w.color = (0.55, 0.62, 0.7); sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam
    views = {"front34": (7, 8, 3.2), "side": (11, 0, 1.6), "rear34": (-7, -8, 3.2), "front": (0, 11, 1.8), "top": (0.01, 0.5, 13)}
    import os, tempfile; tmp = tempfile.mkdtemp(); files = []
    for name, (x, y, z) in views.items():
        cam.location = (x, y, z)
        d = Vector((0, 0, 1.4)) - cam.location
        cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 40
        sc.render.filepath = f"{tmp}/{name}.png"; bpy.ops.render.render(write_still=True); files.append(sc.render.filepath)
    # stitch into one sheet
    imgs = [bpy.data.images.load(f) for f in files]; n = len(imgs); W = res * n
    sheet = bpy.data.images.new("sheet", W, res); px = []
    rows = [[] for _ in range(res)]
    for im in imgs:
        p = list(im.pixels)
        for r in range(res): rows[r].extend(p[r * res * 4:(r + 1) * res * 4])
    sheet.pixels = [v for r in rows for v in r]; sheet.filepath_raw = out_png; sheet.file_format = 'PNG'; sheet.save()

if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    build()
    if "--render" in a: render_sheet(a[a.index("--render") + 1])
    if "--export" in a: export(a[a.index("--export") + 1])
    print("INSPECT", json.dumps(inspect()))
