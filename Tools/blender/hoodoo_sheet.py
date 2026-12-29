"""HOODOO turntable contact sheet: python-free of the kit. Usage:
Blender -b -P Tools/blender/hoodoo_sheet.py -- OUT.png A.fbx B.fbx ...   (one row per FBX, 4 azimuths, workbench studio light, role colours from the palette below)"""
import sys, os, math, tempfile
import bpy
from mathutils import Vector
COL = dict(SaltRock=(0.93, 0.80, 0.68), SaltRockRose=(0.84, 0.52, 0.46), SaltRockCap=(0.92, 0.85, 0.72), Salt=(0.86, 0.76, 0.63), SaltRose=(0.84, 0.52, 0.46), SaltCap=(0.88, 0.80, 0.68), RockRose=(0.66, 0.38, 0.30), RockPale=(0.74, 0.55, 0.40), Sandstone=(0.62, 0.45, 0.30), Strata=(0.48, 0.31, 0.21),
           RedRockPale=(0.74, 0.49, 0.32), BoulderRed=(0.60, 0.33, 0.22), BoulderDark=(0.45, 0.24, 0.17), BoulderPale=(0.72, 0.50, 0.36), Shade=(0.05, 0.04, 0.03), Gold=(0.78, 0.58, 0.2), Cream=(0.81, 0.76, 0.58))
args = sys.argv[sys.argv.index("--") + 1:]; out, files = args[0], args[1:]
RES = 280; rows = []
for f in files:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f)
    objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    tris = 0; pts = []
    for o in objs:
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons); pts += [o.matrix_world @ v.co for v in o.data.vertices]
        for m in o.data.materials:
            if m:
                c = COL.get(m.name.split('.')[0], (0.5, 0.5, 0.5)); m.diffuse_color = (*c, 1)
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    ctr = (lo + hi) / 2; size = hi - lo; d = max(size) * 1.9 + 1
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = False
    sc.render.resolution_x = sc.render.resolution_y = RES; sc.render.image_settings.file_format = 'PNG'
    w = bpy.data.worlds.new("w"); w.color = (0.62, 0.70, 0.80); sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 45
    tmp = tempfile.mkdtemp(); imgs = []
    for i in range(4):
        a = math.radians(30 + i * 90); cam.location = ctr + Vector((math.cos(a) * d, math.sin(a) * d, size.z * 0.22 + d * 0.12))
        cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{tmp}/{i}.png"; bpy.ops.render.render(write_still=True); imgs.append(bpy.data.images.load(sc.render.filepath))
    row = [[] for _ in range(RES)]
    for im in imgs:
        p = list(im.pixels)
        for r in range(RES): row[r].extend(p[r * RES * 4:(r + 1) * RES * 4])
    rows.append(row); print("SHEET", os.path.basename(f), "tris", tris, "size", [round(v, 1) for v in size])
bpy.ops.wm.read_factory_settings(use_empty=True)
H = RES * len(rows); W = RES * 4
img = bpy.data.images.new("sheet", W, H)
pix = []
for row in reversed(rows):   # blender image rows are bottom-up: first file on top
    for r in range(RES): pix.extend(row[r])
img.pixels = pix; os.makedirs(os.path.dirname(out), exist_ok=True); img.filepath_raw = out; img.file_format = 'PNG'; img.save()
