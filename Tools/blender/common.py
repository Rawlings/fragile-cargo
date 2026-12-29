"""Shared helpers for every Fragile Cargo Blender asset script (Docs/design/ART_STANDARDS.md). Import with:
    import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import common as C
Conventions: 1 unit = 1 m, built Z-up in Blender; export_fbx converts to Unity (+Y up, +Z forward). Origin on the ground under the asset's middle.
Materials are named by ROLE (Wood, Metal, Rope, Burlap, Rock, Leaf, Bark, Rust, Dark ...) so Unity can map existing game materials onto them."""
import bpy, bmesh, math, os, sys, json, random, tempfile
from mathutils import Vector, Euler

PALETTE = dict(  # (r,g,b) linear-ish display colours: desaturated warm, per Docs/design/ART_STANDARDS.md
    Wood=(0.42, 0.30, 0.19), WoodDark=(0.25, 0.17, 0.11), Metal=(0.30, 0.31, 0.33), Rust=(0.40, 0.19, 0.08), Dark=(0.05, 0.05, 0.055),
    Rope=(0.62, 0.50, 0.32), Burlap=(0.55, 0.46, 0.30), Rock=(0.42, 0.40, 0.37), Moss=(0.22, 0.30, 0.14), Leaf=(0.16, 0.30, 0.12),
    Bark=(0.30, 0.22, 0.15), Grass=(0.30, 0.36, 0.15), Flower=(0.80, 0.55, 0.15), Cream=(0.81, 0.76, 0.58), Teal=(0.16, 0.38, 0.34), Orange=(0.86, 0.40, 0.11))

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _MATS.clear()

_MATS = {}
def mat(role, rgb=None, rough=0.7, metal=0.0):
    if role in _MATS: return _MATS[role]
    rgb = rgb or PALETTE.get(role, (0.5, 0.5, 0.5))
    m = bpy.data.materials.new(role); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1); _MATS[role] = m
    return m

def new_obj(name, bm, role, parent=None, smooth=True):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    o.data.materials.append(mat(role))
    for p in me.polygons: p.use_smooth = smooth
    if parent: o.parent = parent
    return o

def box(name, role, center, size, bevel=0.01, rot=(0, 0, 0), parent=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Euler(rot).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return bevelled(new_obj(name, bm, role, parent), bevel)

def cylinder(name, role, center, radius, depth, axis='Z', seg=16, bevel=0.01, parent=None):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=radius, radius2=radius, depth=depth)
    rot = {'X': (0, math.pi / 2, 0), 'Y': (math.pi / 2, 0, 0), 'Z': (0, 0, 0)}[axis]
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Euler(rot).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return bevelled(new_obj(name, bm, role, parent), bevel)

def blob(name, role, center, radii, seed=0, detail=2, noise=0.15, parent=None):
    """Lumpy ellipsoid (rocks, bushes, sacks): icosphere scaled to radii with seeded vertex noise."""
    rnd = random.Random(seed); bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=detail, radius=1.0)
    for v in bm.verts:
        k = 1 + rnd.uniform(-noise, noise); v.co = Vector((v.co.x * radii[0] * k, v.co.y * radii[1] * k, v.co.z * radii[2] * k)) + Vector(center)
    return new_obj(name, bm, role, parent)

def bevelled(o, width, segments=2, angle=40):
    if width > 0:
        m = o.modifiers.new("Bevel", 'BEVEL'); m.width = width; m.segments = segments; m.limit_method = 'ANGLE'; m.angle_limit = math.radians(angle)
    return o

KEEP_UVS = False   # set True by a prop script that writes its own UVs before join_all

def join_all(name):
    """Apply modifiers, smart-UV, join every mesh into one object per material set (keeps materials), origin at world origin."""
    bpy.ops.object.select_all(action='DESELECT')
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    dg = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        bpy.context.view_layer.objects.active = o; o.select_set(True)
        for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join(); j = bpy.context.view_layer.objects.active; j.name = name
    if KEEP_UVS and j.data.uv_layers: return j   # DESERTVIS: the builder authored real UVs (cactus skin): do not overwrite them
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02); bpy.ops.object.mode_set(mode='OBJECT')
    return j

def ground(o):
    """Move the object so its lowest point sits on z=0 and its footprint centre is at x=y=0."""
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    o.location -= Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z)); bpy.context.view_layer.update(); bpy.ops.object.transform_apply(location=True)

def report(o):
    dg = bpy.context.evaluated_depsgraph_get(); e = o.evaluated_get(dg); me = e.to_mesh()
    tris = sum(len(p.vertices) - 2 for p in me.polygons); pts = [e.matrix_world @ v.co for v in me.vertices]; e.to_mesh_clear()
    size = [round(max(p[i] for p in pts) - min(p[i] for p in pts), 3) for i in range(3)]
    return dict(name=o.name, tris=tris, size_m=size, materials=[m.name for m in o.data.materials])

SMOOTH_TYPE = 'FACE'   # props_canyon sets 'OFF' (write the smooth vertex normals as sculpted)

def export_fbx(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type=SMOOTH_TYPE)

def render_sheet(out_png, res=300, target=(0, 0, 0.5), dist=4.0):
    """Workbench contact sheet: front 3/4, side, rear 3/4, front, top. `target`/`dist` frame the asset (use ~2.2x its largest size for dist)."""
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
    sc.render.resolution_x = sc.render.resolution_y = res; sc.render.image_settings.file_format = 'PNG'; sc.display.shading.show_cavity = True
    w = bpy.data.worlds.new("w"); w.color = (0.55, 0.62, 0.7); sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 40
    tgt = Vector(target); d = dist
    views = {"front34": (d * .7, d * .7, d * .5), "side": (d, 0, d * .2), "rear34": (-d * .7, -d * .7, d * .5), "front": (0, d, d * .2), "top": (0.01, 0.01, d)}
    tmp = tempfile.mkdtemp(); files = []
    for n, (x, y, z) in views.items():
        cam.location = tgt + Vector((x, y, z)); cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{tmp}/{n}.png"; bpy.ops.render.render(write_still=True); files.append(sc.render.filepath)
    imgs = [bpy.data.images.load(f) for f in files]; rows = [[] for _ in range(res)]
    for im in imgs:
        p = list(im.pixels)
        for r in range(res): rows[r].extend(p[r * res * 4:(r + 1) * res * 4])
    sheet = bpy.data.images.new("sheet", res * len(imgs), res); sheet.pixels = [v for r in rows for v in r]
    os.makedirs(os.path.dirname(out_png), exist_ok=True); sheet.filepath_raw = out_png; sheet.file_format = 'PNG'; sheet.save()

def root():
    return os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../.."))

def run_assets(builders, family, out_dir=None, sheet_dir=None):
    """builders = {asset_name: fn(); fn builds geometry in a clean scene and returns the joined object}. Exports FBX per asset + a family manifest + sheets."""
    out_dir = out_dir or f"{root()}/Assets/_Project/Art/Own/{family}"; sheet_dir = sheet_dir or f"{root()}/Logs/blender/{family}"; manifest = {}
    for name, fn in builders.items():
        reset(); o = fn(); o.name = name; ground(o); r = report(o); manifest[name] = r
        export_fbx(f"{out_dir}/{name}.fbx")
        d = max(r["size_m"]) * 2.4 + 0.5; render_sheet(f"{sheet_dir}/{name}.png", target=(0, 0, r["size_m"][2] / 2), dist=d)
        print("ASSET", json.dumps(r))
    json.dump(manifest, open(f"{out_dir}/manifest.json", "w"), indent=1)
