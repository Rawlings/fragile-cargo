"""Own_Env_GorgeRock_01..06: angular, layered gorge-wall boulders (convex blocks chiselled by random cutting planes, stacked as strata, then
bevelled). Used by AmazonCliffs (merged into the wall mesh with vertex colour) and free for scatter. Run:
  ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_gorge.py
<= 450 tris each, origin on the ground, ~1 m footprint (scaled in game). Materials: Rock (+Moss caps). Visual only."""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, Euler


def block(bm, rnd, center, size, planes=7, flat_top=True, rot=0.0, taper=0.0):
    """Convex chunk: cube clipped by random planes (real flat faces, sharp silhouette), with optional top/bottom taper."""
    t = bmesh.new(); bmesh.ops.create_cube(t, size=1.0)
    bmesh.ops.scale(t, vec=(size[0] * 1.4, size[1] * 1.4, size[2] * 1.0), verts=t.verts)
    for _ in range(planes):
        n = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.45, 0.9))).normalized()
        if not flat_top and n.z > 0.5: n.z *= 0.4; n.normalize()
        off = rnd.uniform(0.34, 0.5) * (abs(n.x) * size[0] + abs(n.y) * size[1] + abs(n.z) * size[2]) / (abs(n.x) + abs(n.y) + abs(n.z) + 1e-6) * 2
        geom = list(t.verts) + list(t.edges) + list(t.faces)
        bmesh.ops.bisect_plane(t, geom=geom, plane_co=n * off * 0.5, plane_no=n, clear_outer=True, clear_inner=False)
        bmesh.ops.holes_fill(t, edges=[e for e in t.edges if e.is_boundary]) if any(e.is_boundary for e in t.edges) else None
    for v in t.verts:   # strata taper: wider in the middle band, jitter so planes are not perfectly clean
        k = 1 - taper * (v.co.z / max(size[2], 1e-3)) ** 2
        v.co.x *= k; v.co.y *= k
        v.co += Vector((rnd.uniform(-.015, .015), rnd.uniform(-.015, .015), rnd.uniform(-.015, .015)))
    c, s = math.cos(rot), math.sin(rot)
    m = {}
    for v in t.verts:
        x, y, z = v.co
        m[v] = bm.verts.new((x * c - y * s + center[0], x * s + y * c + center[1], z + center[2]))
    for f in t.faces:
        try: bm.faces.new([m[v] for v in f.verts])
        except ValueError: pass
    t.free()


def make(seed, blocks):
    def f():
        rnd = random.Random(seed); bm = bmesh.new()
        for b in blocks: block(bm, rnd, **b)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.normal_update()
        zs = [v.co.z for v in bm.verts]; lo, hi = min(zs), max(zs)
        for fc in bm.faces:   # moss caps only on near-horizontal upper faces
            fc.material_index = 1 if (fc.normal.z > 0.82 and (fc.calc_center_median().z - lo) / max(hi - lo, 1e-3) > 0.55) else 0
        o = C.new_obj("rock", bm, "Rock", smooth=False); o.data.materials.append(C.mat("Moss"))
        C.bevelled(o, 0.035, 2, 50)
        return C.join_all("rock")
    return f


BUILDERS = {
    # stacked strata: wide slab, narrower slab, cap
    "Own_Env_GorgeRock_01": make(11, [dict(center=(0, 0, 0.25), size=(1.5, 1.1, 0.5), planes=6), dict(center=(0.1, 0.05, 0.62), size=(1.1, 0.9, 0.34), planes=6, rot=0.4), dict(center=(-0.15, 0.1, 0.9), size=(0.6, 0.55, 0.25), planes=5, rot=1.0)]),
    # tall pillar with a lean
    "Own_Env_GorgeRock_02": make(23, [dict(center=(0, 0, 0.7), size=(0.85, 0.7, 1.4), planes=8, taper=0.25), dict(center=(0.45, 0.2, 0.25), size=(0.7, 0.6, 0.5), planes=6, rot=0.7)]),
    # long ledge with overhanging slab
    "Own_Env_GorgeRock_03": make(37, [dict(center=(0, 0, 0.18), size=(2.0, 0.9, 0.36), planes=5), dict(center=(0.3, -0.1, 0.5), size=(1.7, 1.0, 0.28), planes=6, rot=0.15), dict(center=(-0.7, 0.2, 0.8), size=(0.7, 0.6, 0.3), planes=5, rot=0.9)]),
    # compact squat boulder, many facets
    "Own_Env_GorgeRock_04": make(41, [dict(center=(0, 0, 0.45), size=(1.2, 1.1, 0.9), planes=11, flat_top=False, taper=0.35)]),
    # rubble: three small blocks at different heights
    "Own_Env_GorgeRock_05": make(53, [dict(center=(0, 0, 0.22), size=(0.8, 0.7, 0.44), planes=7, rot=0.3), dict(center=(0.7, 0.35, 0.16), size=(0.55, 0.5, 0.32), planes=6, rot=1.2), dict(center=(-0.5, 0.5, 0.28), size=(0.5, 0.45, 0.56), planes=7, rot=2.0), dict(center=(0.2, 0.75, 0.12), size=(0.35, 0.3, 0.24), planes=5)]),
    # wedge / shelf: sharp slab leaning out of the wall
    "Own_Env_GorgeRock_06": make(67, [dict(center=(0, 0, 0.35), size=(1.6, 0.8, 0.7), planes=8, taper=0.2, rot=0.2), dict(center=(0.35, 0.15, 0.85), size=(0.9, 0.65, 0.38), planes=6, rot=-0.4)]),
}

if __name__ == "__main__":
    out = f"{C.root()}/Assets/_Project/Art/Own/Rocks"; mf = f"{out}/manifest.json"
    old = json.load(open(mf)) if os.path.exists(mf) else {}
    C.run_assets(BUILDERS, "Rocks")
    new = json.load(open(mf)); old.update(new); json.dump(old, open(mf, "w"), indent=1)
