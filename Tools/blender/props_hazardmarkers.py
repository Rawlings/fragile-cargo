"""Hazard markers for the culvert / pit lips (replaces flat primitive cubes): Own_Prop_HazardPost (0.3 x 0.3 x 3.0 m bevelled post, yellow with black bands,
rusted/chipped paint, mud at the foot, reflector strip) and Own_Prop_HazardBand (1.4 x 1.2 m x 0.08 m painted deck strip with diagonal yellow/black chevrons, scuffed, chipped to bare wood, dirty).
Roles HazStripeY / HazStripeK (+ Rust, White, WoodGrey) are renamed VC_<role> (FragileCargo/PropVC): the weathering is baked vertex colour (AO, mud, chips). Visual only; colliders stay in the level builder.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_hazardmarkers.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector
import common as C
from gorge_ao import ensure_col, bake_ao, vc_roles
import gorge_ao

gorge_ao.VC_ROLES |= {"HazStripeY", "HazStripeK"}
C.PALETTE.update(HazStripeY=(0.80, 0.60, 0.07), HazStripeK=(0.06, 0.058, 0.055), White=(0.78, 0.76, 0.70), Rust=(0.34, 0.17, 0.09), WoodGrey=(0.50, 0.45, 0.38))


def _noise(x, y, z, f=1.0):
    x, y, z = x * f, y * f, z * f
    return 0.5 + 0.5 * math.sin(x * 2.3 + math.sin(y * 1.7 + z * 2.9) * 1.8) * math.cos(y * 3.1 - z * 1.3 + math.sin(x * 4.1) * 1.2)


def _finish(name, bm, roles):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for r in roles: me.materials.append(C.mat(r))
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = False
    uv = me.uv_layers.new(name="UVMap")
    for p in me.polygons:   # trivial box UVs (flat roles; keeps the vertex layout PropVC expects)
        n = p.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co; u, v = [co[i] for i in range(3) if i != ax]; uv.data[li].uv = (u, v)
    return o


def post():
    bm = bmesh.new(); H = 3.0; w = 0.15; b = 0.022; step = 0.1
    prof = [(w - b, w), (w, w - b), (w, -(w - b)), (w - b, -w), (-(w - b), -w), (-w, -(w - b)), (-w, w - b), (-(w - b), w)]
    n = int(round(H / step)); rings = []
    for k in range(n + 1):
        z = k * step; taper = 0.012 if k == n else 0.0
        rings.append([bm.verts.new((x * (1 - taper / w), y * (1 - taper / w), z)) for x, y in prof])
    for k in range(n):
        zc = (k + 0.5) * step
        # black bands from 1.0 m up (0.3 m black / 0.3 m yellow), plain yellow below; a pale reflector strip on two faces
        band = zc > 1.0 and int((zc - 1.0) / 0.3) % 2 == 0
        for i in range(8):
            j = (i + 1) % 8
            f = bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i])); f.material_index = 1 if band else 0
    top = bm.faces.new(rings[-1][::-1]); top.material_index = 3
    bm.faces.new(rings[0]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return _finish("HazardPost", bm, ["HazStripeY", "HazStripeK", "Rust", "WoodGrey"])


def wear_post(co, n):
    z = co.z; w = [1.0, 1.0, 1.0]
    if z < 0.55:   # mud splash at the foot
        t = (0.55 - z) / 0.55 * 0.8; w = [1 - t * 0.38, 1 - t * 0.52, 1 - t * 0.66]
    ch = _noise(co.x * 5 + 1.3, co.y * 5, z * 3.5, 1.7)   # chipped paint: bare weathered timber / rust patches
    if ch > 0.74: w = [w[0] * 1.15, w[1] * 0.82, w[2] * 0.62]
    g = 0.86 + 0.14 * _noise(co.x, co.y, z, 6.0)
    return tuple(min(1.0, c * g) for c in w)


def band():
    bm = bmesh.new(); L, D, T = 1.4, 1.2, 0.08
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * L, v.co.y * D, v.co.z * T + T / 2))
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.012, segments=1, affect='EDGES')
    cuts = []
    for x in [i * 0.2 - L / 2 for i in range(1, 7)]: cuts.append(((x, 0, 0), (1, 0, 0)))
    for y in [-0.3, 0.0, 0.3]: cuts.append(((0, y, 0), (0, 1, 0)))
    # diagonal chevron edges: planes x + y = k*P (a 45 degree lattice, 0.32 m period along x)
    P = 0.2475; s2 = math.sqrt(0.5)
    for k in range(-5, 6): cuts.append(((k * P / s2, 0, 0), (s2, s2, 0)))
    for co, no in cuts:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=0.0001, plane_co=co, plane_no=no)
    for f in bm.faces:
        c = f.calc_center_median()
        if f.normal.z > 0.9:
            stripe = int(math.floor((c.x + c.y) * s2 / P + 1000)) % 2 == 0
            f.material_index = 1 if stripe else 0
        else: f.material_index = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return _finish("HazardBand", bm, ["HazStripeY", "HazStripeK", "Rust", "WoodGrey"])


def wear_band(co, n):
    w = [1.0, 1.0, 1.0]
    d = _noise(co.x, co.y, 0.2, 3.1)
    if d > 0.62: t = min(1.0, (d - 0.62) * 4); w = [1 - t * 0.38, 1 - t * 0.50, 1 - t * 0.60]            # dried mud / dust film
    edge = max(abs(co.x) / 0.7, abs(co.y) / 0.6)
    ch = _noise(co.x * 4, co.y * 4, 1.1, 2.2)
    if (edge > 0.93 and ch > 0.45) or ch > 0.84: w = [w[0] * 1.35, w[1] * 0.95, w[2] * 0.72]             # chipped through to bare grey timber / rust
    t = _noise(co.x * 0.7, co.y * 5.0, 0.4, 1.0)                                                        # tyre scuff streaks
    if t > 0.7: w = [c * 0.78 for c in w]
    return tuple(w)


def build(fn, wear, seed):
    o = fn(); vc_roles(); ensure_col([o])
    bake_ao(o, nrays=10, far=0.5, floor=0.62, noise=0.09, seed=seed, wear=wear)
    return o


if __name__ == "__main__":
    C.run_assets({"Own_Prop_HazardPost": lambda: build(post, wear_post, 2), "Own_Prop_HazardBand": lambda: build(band, wear_band, 4)}, "Hazard")
