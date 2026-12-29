"""Headless Blender: imports the real runtime bus mesh (Logs/blender/bus_src.obj from export_bus.sh), enhances it, renders a contact sheet / exports FBX.
Run: Tools/blender/run.sh enhance"""
import bpy, sys, os, json, math
sys.path.insert(0, os.path.dirname(__file__))
import make_bus as mb

def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.obj_import(filepath=path, forward_axis='Z', up_axis='Y')   # Unity space: nose +Z, up +Y -> Blender Y-forward/Z-up
    for o in bpy.data.objects:
        if o.type == 'MESH':
            for m in o.data.materials:
                if m and m.use_nodes:
                    b = m.node_tree.nodes.get("Principled BSDF")
                    if b: m.diffuse_color = b.inputs["Base Color"].default_value
    return [o for o in bpy.data.objects if o.type == 'MESH']

def near(c, rgb, tol=0.03):
    return all(abs(a - b) < tol for a, b in zip(c[:3], rgb))

PAINT = (0.1638, 0.376, 0.344); CREAM = (0.81, 0.7565, 0.5848); ACCENT = (0.86, 0.4, 0.11); RUST = (0.4, 0.19, 0.08)

def kd(o):
    m = o.data.materials[0] if o.data.materials else None
    return tuple(m.diffuse_color[:3]) if m else (0, 0, 0)

def enhance(objs):
    import bmesh
    bpy.ops.object.select_all(action='DESELECT')
    painted = []
    for o in list(objs):
        c = kd(o); name = o.data.materials[0].name if o.data.materials else ""
        # 1. drop rust patches from the OBJ (note: the runtime never hides unmatched meshes, so the in-game ones stay until the C# source drops them)
        # (rust is kept: the sill and arch rust strips are deliberate now)
        # 2. smooth by angle (no weld: it would collapse UV seams)
        for p in o.data.polygons: p.use_smooth = True
        if near(c, PAINT) or near(c, CREAM) or near(c, ACCENT): painted.append(o)
    bpy.context.view_layer.update()
    for o in painted:   # 3. crisp bevel highlights on the bodywork
        bpy.context.view_layer.objects.active = o
        md = o.modifiers.new("Bevel", 'BEVEL'); md.width = 0.012; md.segments = 2; md.limit_method = 'ANGLE'; md.angle_limit = math.radians(40)
        bpy.ops.object.modifier_apply(modifier="Bevel")
    # 4. cleaner, slightly fresher paint
    for m in bpy.data.materials:
        d = m.diffuse_color
        if near(d, PAINT, 0.02) or near(d, CREAM, 0.02) or near(d, ACCENT, 0.02):
            k = 1.12; m.diffuse_color = (min(1, d[0] * k), min(1, d[1] * k), min(1, d[2] * k), 1)
            if m.use_nodes: m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = m.diffuse_color

def mtl_names(path):
    """newmtl id -> '# name' comment from the OBJ's .mtl (ids change between exports, the names do not)."""
    out, cur = {}, None
    for line in open(path.replace(".obj", ".mtl")):
        if line.startswith("newmtl"): cur = line.split()[1]
        elif line.startswith("# name") and cur: out[cur] = line[6:].strip()
    return out

def cull_hidden(objs, names, dirs=40, quiet=False):
    """Deletes triangles that can never be seen from outside: for 4 sample points per triangle, casts rays over the outward hemisphere; a triangle whose every ray
    hits other bus geometry (glass is transparent, so the cabin seen through windows stays) is removed. Triangulates everything. Returns (before, after)."""
    import bmesh
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    glass = lambda o: any(m and ("glass" in names.get(m.name, "").lower()) for m in o.data.materials)
    bpy.context.view_layer.update()
    verts, polys, owner = [], [], []
    bms = {}
    for o in objs:
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.faces.ensure_lookup_table()
        bms[o.name] = bm
        if glass(o): continue
        base = len(verts); mw = o.matrix_world
        verts += [mw @ v.co for v in bm.verts]
        for f in bm.faces:
            polys.append(tuple(base + v.index for v in f.verts)); owner.append((o.name, f.index))
    tree = BVHTree.FromPolygons(verts, polys, all_triangles=True)
    n = (math.sqrt(5) - 1) / 2; D = []
    for i in range(dirs):
        z = 1 - 2 * (i + 0.5) / dirs; r = math.sqrt(1 - z * z); a = 2 * math.pi * i * n
        D.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    before = after = 0
    for o in objs:
        bm = bms[o.name]; mw = o.matrix_world; before += len(bm.faces)
        if glass(o): after += len(bm.faces); bm.to_mesh(o.data); bm.free(); continue
        kill = []
        for f in bm.faces:
            nrm = (mw.to_3x3() @ f.normal).normalized(); vs = [mw @ v.co for v in f.verts]; c = sum(vs, Vector()) / 3
            samples = [c] + [v + (c - v) * 0.3 for v in vs]
            seen = False
            for p in samples:
                org = p + nrm * 0.004
                for d in D:
                    if d.dot(nrm) < 0.08: continue
                    if tree.ray_cast(org, d)[0] is None: seen = True; break
                if seen: break
            if not seen: kill.append(f)
        bmesh.ops.delete(bm, geom=kill, context='FACES')
        loose = [v for v in bm.verts if not v.link_faces]
        if loose: bmesh.ops.delete(bm, geom=loose, context='VERTS')
        after += len(bm.faces)
        bm.to_mesh(o.data); bm.free(); o.data.update()
        if not quiet and len(kill) > 400: print("CULL", o.name, len(kill))
    return before, after

if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    D = os.path.abspath(os.path.join(os.path.dirname(__file__), "../.."))
    objs = load(D + "/Logs/blender/bus_src.obj")
    if "--enhance" in a: enhance(objs)
    if "--cull" in a:
        for o in [o for o in bpy.data.objects if o.type == 'MESH' and not o.name.startswith("CarArt")]: bpy.data.objects.remove(o)   # the runtime only swaps CarArt* meshes (driver, steering wheel stay procedural)
        objs = [o for o in bpy.data.objects if o.type == 'MESH']
        print("CULLED tris", cull_hidden(objs, mtl_names(D + "/Logs/blender/bus_src.obj")))
    if "--render" in a: mb.render_sheet(a[a.index("--render") + 1], res=480)
    if "--obj" in a:
        bpy.ops.wm.obj_export(filepath=a[a.index("--obj") + 1], forward_axis='Z', up_axis='Y', export_materials=False, export_normals=True, export_uv=True,
                              apply_modifiers=True, export_object_groups=True, export_triangulated_mesh=True, global_scale=1.0)
    if "--export" in a: mb.export(a[a.index("--export") + 1])
    print("INSPECT", json.dumps(mb.inspect()))
