"""RUINKIT proof helper: import existing FBXs, print tris/bounds/materials, render one contact sheet row each (<= 260 px views) into a single stacked PNG.
Run: Blender -b -P Tools/blender/ruinkit_sheet.py -- OUT.png NAME [NAME...]   (NAME = FBX stem under Assets/_Project/Art/Own/*)"""
import sys, os, glob, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy
from mathutils import Vector

def sheet_for(path, tmp, res=220):
    C.reset(); bpy.ops.import_scene.fbx(filepath=path)
    objs = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in objs: o.rotation_euler = (0, 0, 0) if abs(o.rotation_euler.x) < 1e-3 else o.rotation_euler
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    size = hi - lo; tris = sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons); mats = [m.name for o in objs for m in o.data.materials]
    for o in objs: o.location -= Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    for o in objs:
        for i, m in enumerate(o.data.materials):   # workbench needs viewport colours
            if m and m.diffuse_color[:3] == (0.8, 0.8, 0.8): m.diffuse_color = (0.55, 0.45, 0.35, 1) if i == 0 else (0.45, 0.30, 0.22, 1) if i == 1 else (0.7, 0.6, 0.45, 1)
    C.render_sheet(tmp, res=res, target=(0, 0, size.z / 2), dist=max(size) * 2.3 + 0.5)
    return dict(tris=tris, size=[round(v, 2) for v in size], mats=mats)

if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]; out = a[0]; names = a[1:]; rows = []; info = {}
    for n in names:
        p = glob.glob(f"{C.root()}/Assets/_Project/Art/Own/*/{n}.fbx")[0]; t = f"/tmp/ruinkit_{n}.png"
        info[n] = sheet_for(p, t); rows.append(t); print("INFO", n, json.dumps(info[n]))
    imgs = [bpy.data.images.load(r) for r in rows]; w, h = imgs[0].size
    sheet = bpy.data.images.new("s", w, h * len(imgs)); px = []
    for im in reversed(imgs): px.extend(list(im.pixels))
    sheet.pixels = px; sheet.filepath_raw = out; sheet.file_format = 'PNG'; sheet.save()
    for r in rows: os.remove(r)
