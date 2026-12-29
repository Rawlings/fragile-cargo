"""Own_Env_RiverRock_01..06: eroded, rounded river boulders (one continuous surface, NO per-face moss material = no camo patches).
Replaces the Own_Env_Rock/MossRock models in the river (they had a per-face Moss material slot: zig-zag green patches, and the strata ones read as flat slabs and spikes).
Each is one displaced 1.3k-tri icosphere (rockreal.displace_rock, low `blocky` so the fracture planes are worn round, soft ledges, shallow honeycomb pits), smooth normals,
world-scale box UVs (rockreal.TILE m per repeat), ONE material (role RiverRock). Colour dressing is baked as vertex colour 'Col' for FragileCargo/RockLit (_UseVC):
r = ambient occlusion (self rays), g = wet waterline darkening (a soft noisy gradient up from the base, plus a thin tide line), b = 0, a = 0. Moss on the tops is the
shader's own up-facing moss (texture-space, smooth), never geometry.
Origin = bottom centre (flat buried base). Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_riverrocks.py"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector, noise as mn
from mathutils.bvhtree import BVHTree
import common as C
import rockreal as RR


def lump(bm, seed, center, radii, rot=0.0, flat_bot=-0.45, flat_top=0.95, blocky=0.35, rough=0.8, ledge=0.03, detail=4):
    tmp = bmesh.new(); bmesh.ops.create_icosphere(tmp, subdivisions=detail, radius=1.0)
    RR.displace_rock(tmp, seed, radii, flat_bot=flat_bot, flat_top=flat_top, ledge_amp=ledge, pit_amp=0.02, rough=rough, blocky=blocky)
    c, s = math.cos(rot), math.sin(rot)
    m = {}
    for v in tmp.verts:
        x, y, z = v.co; m[v] = bm.verts.new((x * c - y * s + center[0], x * s + y * c + center[1], z + center[2]))
    for f in tmp.faces:
        try: bm.faces.new([m[v] for v in f.verts])
        except ValueError: pass
    tmp.free()


def finish(bm, name):
    bm.normal_update()
    zs = [v.co.z for v in bm.verts]; lo, hi = min(zs), max(zs)
    for v in bm.verts: v.co.z -= lo            # bottom on z = 0
    cx = sum(v.co.x for v in bm.verts) / len(bm.verts); cy = sum(v.co.y for v in bm.verts) / len(bm.verts)
    for v in bm.verts: v.co.x -= cx; v.co.y -= cy
    RR.uv_box(bm, tile=RR.TILE)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(C.mat("RiverRock", (0.30, 0.28, 0.25), rough=0.75))
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    bake(o, hi - lo)
    return o


def bake(o, height, nrays=14, far=2.5):
    me = o.data; verts = [Vector(v.co) for v in me.vertices]; polys = [tuple(p.vertices) for p in me.polygons]
    bvh = BVHTree.FromPolygons(verts, polys); ga = math.pi * (3.0 - math.sqrt(5.0)); dirs = []
    for i in range(nrays):
        r = math.sqrt((i + 0.5) / nrays); th = i * ga; dirs.append(Vector((r * math.cos(th), r * math.sin(th), math.sqrt(max(0.0, 1.0 - r * r)))))
    me.update(); att = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER'); per = {}
    for v in me.vertices:
        n = Vector(v.normal); t = n.cross(Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))).normalized(); b = n.cross(t); o0 = v.co + n * 0.03; occ = 0.0
        for d in dirs:
            hit = bvh.ray_cast(o0, t * d.x + b * d.y + n * d.z, far)
            if hit[0] is not None: occ += 1.0 - hit[3] / far
        ao = 1.0 - 0.8 * occ / nrays
        ao *= 0.78 + 0.22 * min(1.0, max(0.0, (n.z + 1.0) * 0.5))     # undersides catch less sky
        h = v.co.z / max(height, 1e-3); nz = 0.05 * mn.noise(v.co * 1.7)
        g = 1.0 - min(1.0, max(0.0, (h + nz - 0.30) / 0.30)); g = g * g * (3 - 2 * g)      # wet up from the base, soft gradient
        g = min(1.0, g + 0.35 * math.exp(-((h + nz - 0.40) / 0.035) ** 2))                  # a slightly darker tide line
        per[v.index] = (max(0.2, min(1.0, ao)), g)
    for p in me.polygons:
        for li in p.loop_indices:
            a, g = per[me.loops[li].vertex_index]; att.data[li].color = (a, g, 0.0, 0.0)


def one(parts):
    def f():
        bm = bmesh.new()
        for p in parts: lump(bm, **p)
        return finish(bm, "rock")
    return f


B = {
    "Own_Env_RiverRock_01": one([dict(seed=201, center=(0, 0, 0.7), radii=(1.0, 0.9, 0.75))]),                                                       # round boulder
    "Own_Env_RiverRock_02": one([dict(seed=202, center=(0, 0, 0.9), radii=(0.62, 0.55, 1.0), blocky=0.5, flat_top=0.85)]),                            # standing stone, rounded top
    "Own_Env_RiverRock_03": one([dict(seed=203, center=(0, 0, 0.4), radii=(1.35, 0.95, 0.45), rot=0.3, blocky=0.45, flat_top=0.8)]),                   # low wide slab
    "Own_Env_RiverRock_04": one([dict(seed=204, center=(0, 0, 0.7), radii=(0.95, 0.8, 0.7)), dict(seed=214, center=(0.95, 0.35, 0.38), radii=(0.6, 0.5, 0.42), rot=0.8, detail=3)]),
    "Own_Env_RiverRock_05": one([dict(seed=205, center=(0, 0, 0.65), radii=(0.8, 0.7, 0.65)), dict(seed=215, center=(-0.8, 0.5, 0.4), radii=(0.55, 0.5, 0.4), rot=1.2, detail=3),
                                 dict(seed=225, center=(0.55, -0.6, 0.3), radii=(0.5, 0.42, 0.32), rot=2.1, detail=3)]),
    "Own_Env_RiverRock_06": one([dict(seed=206, center=(0, 0, 0.55), radii=(1.1, 0.95, 0.55), blocky=0.45), dict(seed=216, center=(0.1, 0.05, 1.05), radii=(0.55, 0.5, 0.65), rot=0.5, blocky=0.5, detail=3)]),
}

if __name__ == "__main__":
    out = f"{C.root()}/Assets/_Project/Art/Own/RiverRocks"; man = {}
    for name, fn in B.items():
        C.reset(); o = fn(); o.name = name; r = C.report(o); man[name] = r
        p = f"{out}/{name}.fbx"
        if os.path.exists(p): os.chmod(p, 0o644)
        C.export_fbx(p)
        C.render_sheet(f"{C.root()}/Logs/blender/RiverRocks/{name}.png", res=360, target=(0, 0, r["size_m"][2] / 2), dist=max(r["size_m"]) * 2.2 + 0.5)
        print("ASSET", json.dumps(r))
    json.dump(man, open(f"{out}/manifest.json", "w"), indent=1)
