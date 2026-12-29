"""Headless Blender: the minibus interior (seats, benches, boarding steps), built from scratch to the same art-space positions the code-built seats used.
  Blender -b -P Tools/blender/make_bus_interior.py -- --obj Assets/_Project/Resources/BusInterior.obj --render Logs/blender/interior_sheet.png
Coordinates: authored in Unity art space (x right, y up, z forward, floor y = 0.72) through P(); Blender = (ux, uz, uy). Exported with forward Z / up Y (same as BusEnhanced).
One object per material role: SeatUph (cushions), SeatPiping (bases, side bolsters), SeatSteel (rails, hinge, grab bars), StepTread (boarding steps). Game maps role -> material.
Budget: ART_STANDARDS prop budget; this whole set is ~2.5k tris."""
import bpy, bmesh, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
from mathutils import Vector, Euler

FLOOR = 0.72
RISE = 0.08                       # BusSeatLayout.FrontSeatRise
ROLES = {"SeatUph": ((0.70, 0.48, 0.30), 0.55), "SeatPiping": ((0.46, 0.30, 0.17), 0.6), "SeatSteel": ((0.55, 0.56, 0.58), 0.35), "StepTread": ((0.10, 0.10, 0.11), 0.5)}
PARTS = {k: [] for k in ROLES}    # role -> list of bmesh-less objects, joined at the end

def P(x, y, z): return (x, z, y)

def part(role, centre, size, bevel=0.03, tilt_x=0.0, tilt_z=0.0, segs=2):
    """Beveled box. centre/size in Unity art space; tilt_x = backrest lean (deg, top goes back = -z), tilt_z = lean toward +x (deg)."""
    o = C.box(role, role, P(*centre), P(*size), bevel=0, rot=(0, 0, 0))
    # rotate about the centre in Blender space (x tilts top toward -y_bl = back, y tilts top toward +x)
    o.rotation_euler = Euler((math.radians(tilt_x), math.radians(tilt_z), 0), 'XYZ')
    bpy.context.view_layer.objects.active = o
    # bake the rotation about the box's own centre: origin currently at world 0 with verts already translated, so rotate about centre by moving origin
    bpy.context.scene.cursor.location = P(*centre); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    o.rotation_euler = Euler((math.radians(tilt_x), math.radians(tilt_z), 0), 'XYZ')
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    if bevel > 0:
        m = o.modifiers.new("Bevel", 'BEVEL'); m.width = bevel; m.segments = segs; m.limit_method = 'ANGLE'; m.angle_limit = math.radians(30)
        bpy.ops.object.modifier_apply(modifier="Bevel")
    for p in o.data.polygons: p.use_smooth = True
    PARTS[role].append(o)
    return o

def tube(role, a, b, radius, seg=8):
    """Cylinder between two art-space points."""
    A, B = Vector(P(*a)), Vector(P(*b)); d = B - A
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=radius, radius2=radius, depth=d.length)
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix()
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=rot, verts=bm.verts)
    bmesh.ops.translate(bm, vec=(A + B) / 2, verts=bm.verts)
    o = C.new_obj(role, bm, role); PARTS[role].append(o); return o

def pad(cx, cz, w, d, top, thick, back_h, back_tilt, name_lean=0.0, headrest=False, segs_x=1, base_h=None, yaw_side=0):
    """A seat: split cushion + split backrest + bolsters + base. cushion top at `top`."""
    cy = top - thick / 2
    gap = 0.014
    sw = (w - gap * (segs_x - 1)) / segs_x
    for i in range(segs_x):
        x = cx - w / 2 + sw / 2 + i * (sw + gap)
        part("SeatUph", (x, cy, cz), (sw, thick, d), 0.035)                                             # cushion pad
        part("SeatUph", (x, top - 0.004, cz + d / 2 - 0.035), (sw, 0.045, 0.07), 0.02)                    # front bolster roll
        by = top + back_h / 2 - 0.02; bz = cz - d / 2 + 0.02
        part("SeatUph", (x, by, bz), (sw, back_h, 0.10), 0.04, tilt_x=back_tilt)                         # backrest pad
        if headrest: part("SeatUph", (x, top + back_h + 0.05, bz - math.tan(math.radians(back_tilt)) * 0.0 - 0.025), (min(0.22, sw * 0.5), 0.15, 0.075), 0.035, tilt_x=back_tilt * 0.6)
    # base box in piping colour (cushion frame) and side wings
    part("SeatPiping", (cx, (FLOOR + top - thick) / 2 + 0.005, cz + 0.01), (w - 0.06, top - thick - FLOOR - 0.01, d - 0.06), 0.03)
    for sx in (-1, 1):
        part("SeatPiping", (cx + sx * (w / 2 - 0.0), top + 0.02, cz - 0.02), (0.05, 0.10, d - 0.06), 0.02)        # side bolster / armrest roll
        part("SeatPiping", (cx + sx * (w / 2 - 0.0), top + back_h * 0.5, cz - d / 2 + 0.04), (0.06, back_h * 0.82, 0.09), 0.025, tilt_x=back_tilt)
    # steel seat rails on the floor
    for sx in (-1, 1): part("SeatSteel", (cx + sx * (w / 2 - 0.09), FLOOR + 0.012, cz), (0.035, 0.024, d + 0.10), 0.008)

def side_bench(sx, z0, z1, top=1.06, w=0.40):
    """Wall-side bench, back against the wall at x = sx*0.97."""
    cx = sx * (0.97 - w / 2 - 0.02); L = z1 - z0; n = 3; gap = 0.014; sl = (L - gap * (n - 1)) / n
    for i in range(n):
        z = z0 + sl / 2 + i * (sl + gap)
        part("SeatUph", (cx, top - 0.06, z), (w, 0.12, sl), 0.035)
        part("SeatUph", (cx + sx * (w / 2 - 0.02), top + 0.27, z), (0.10, 0.52, sl), 0.04, tilt_z=sx * 7)
    part("SeatPiping", (cx, (FLOOR + top - 0.12) / 2, (z0 + z1) / 2), (w - 0.06, top - 0.12 - FLOOR - 0.01, L - 0.08), 0.03)
    part("SeatPiping", (cx + sx * 0.0, top + 0.02, z0 + 0.03), (w - 0.04, 0.10, 0.05), 0.02)      # end wings
    part("SeatPiping", (cx + sx * 0.0, top + 0.02, z1 - 0.03), (w - 0.04, 0.10, 0.05), 0.02)

def steps():
    """Boarding steps under the doorway, EXACTLY the collider boxes (GreyboxVehicleBuilder.AddBusShell StepRKerb / StepRBoard / StepRSill): top y 0.23 / 0.36 / 0.53."""
    z0, z1 = -0.60, 0.50
    for name, x0, x1, top in (("kerb", 1.08, 1.45, 0.23), ("board", 1.08, 1.30, 0.36), ("sill", 0.98, 1.12, 0.53)):
        part("StepTread", ((x0 + x1) / 2, top - 0.02, (z0 + z1) / 2), (x1 - x0, 0.04, z1 - z0), 0.012)             # the tread slab
        for i in range(5):                                                                                          # anti-slip ribs
            z = z0 + 0.12 + i * (z1 - z0 - 0.24) / 4
            part("StepTread", ((x0 + x1) / 2, top + 0.003, z), (x1 - x0 - 0.04, 0.012, 0.025), 0)
    # side stringers bolting the steps to the sill, so they read as one fixture
    for z in (z0 + 0.03, z1 - 0.03):
        part("SeatSteel", (1.20, 0.34, z), (0.46, 0.04, 0.03), 0.008)
        tube("SeatSteel", (1.40, 0.23, z), (1.12, 0.52, z), 0.014)

def build():
    C.reset()
    for role, (rgb, rough) in ROLES.items(): C.mat(role, rgb, rough)
    for sx in (-0.45, 0.45):                                                  # front buckets (collider SeatDriver/SeatPass x +-0.18..0.72)
        pad(sx, 1.08, 0.50, 0.44, 1.15 + 0.0, 0.13, 0.60, 8, headrest=(sx > 0), segs_x=1)
    pad(-0.59, -0.04, 0.74, 0.46, 1.06, 0.13, 0.58, 7, headrest=True, segs_x=2)     # second-row bench, left only: the doorway side is clear
    side_bench(-1, -2.57, -0.99); side_bench(1, -2.57, -0.99)
    steps()
    out = []
    for role, objs in PARTS.items():
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.join(); j = bpy.context.view_layer.objects.active; j.name = role; j.data.name = role
        bpy.context.scene.cursor.location = (0, 0, 0); bpy.ops.object.origin_set(type='ORIGIN_CURSOR'); out.append(j)
    return out

def render_sheet(out_png, res=520):
    """5-view contact sheet (Workbench). Blender space: x right, y forward, z up; the interior is ~2 x 5.5 x 1 m, floor at z 0.72."""
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
    sc.render.resolution_x = sc.render.resolution_y = res; sc.render.image_settings.file_format = 'PNG'; sc.display.shading.show_cavity = True
    w = bpy.data.worlds.new("w"); w.color = (0.55, 0.62, 0.7); sc.world = w
    # a floor slab + the door opening reference so the layout reads
    f = C.box("floor", "Dark", P(0, FLOOR - 0.01, -0.55), P(1.96, 0.02, 4.4), bevel=0); f.data.materials[0] = C.mat("FloorRef", (0.12, 0.11, 0.1), 0.8)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam
    views = {"front34_high": ((3.2, 4.0, 3.4), (0, -0.4, 0.9)), "door_side": ((5.5, -0.3, 1.7), (0.6, -0.4, 0.7)), "rear34": ((-3.0, -5.5, 2.6), (0, -0.4, 0.9)),
             "from_front": ((0.0, 5.5, 2.4), (0, -0.4, 0.9)), "top": ((0.01, -0.5, 7.0), (0, -0.5, 0.7))}
    import tempfile; tmp = tempfile.mkdtemp(); files = []
    for name, (loc, tgt) in views.items():
        cam.location = loc; d = Vector(tgt) - cam.location
        cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 34
        sc.render.filepath = f"{tmp}/{name}.png"; bpy.ops.render.render(write_still=True); files.append(sc.render.filepath)
    imgs = [bpy.data.images.load(x) for x in files]; n = len(imgs); W = res * n
    sheet = bpy.data.images.new("sheet", W, res); rows = [[] for _ in range(res)]
    for im in imgs:
        p = list(im.pixels)
        for r in range(res): rows[r].extend(p[r * res * 4:(r + 1) * res * 4])
    sheet.pixels = [v for r in rows for v in r]; sheet.filepath_raw = out_png; sheet.file_format = 'PNG'; sheet.save()

if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    objs = build()
    tris = sum(len(o.data.polygons) for o in objs)
    print("INTERIOR tris(polys)", tris, [(o.name, len(o.data.polygons)) for o in objs])
    if "--render" in a: render_sheet(a[a.index("--render") + 1])
    if "--obj" in a:
        bpy.ops.wm.obj_export(filepath=a[a.index("--obj") + 1], forward_axis='Z', up_axis='Y', export_materials=False, export_normals=True, export_uv=True,
                              apply_modifiers=True, export_object_groups=True, export_triangulated_mesh=True)
