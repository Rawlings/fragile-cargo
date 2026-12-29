"""Shared vertex-colour helpers for the gorge/obstacle props: per-object weathering tint + ray-cast ambient occlusion baked into the 'Col' corner attribute
(a grey multiplier on the role colour, same convention as props_cargo.tint). Usage: tint_obj(o, 0.8) on parts before C.join_all, then bake_ao(joined)."""
import math, random
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def tint_obj(o, c):
    """Constant grey multiplier for a whole part (weathered grey log vs fresh one). Call before join so every part carries the attribute."""
    me = o.data
    att = me.color_attributes.get("Col") or me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    col = (c[0], c[1], c[2], 1.0) if isinstance(c, (tuple, list)) else (c, c, c, 1.0)   # grey multiplier or an RGB tint
    for d in att.data: d.color = col


def ensure_col(objs):
    for o in objs:
        if o.type == 'MESH' and not o.data.color_attributes.get("Col"): tint_obj(o, 1.0)


def bake_ao(o, nrays=14, far=1.2, near=0.25, floor=0.42, noise=0.06, seed=1, wear=None):
    """Multiply 'Col' by AO (floor = darkest crevice). noise = per-vertex grain. wear(co, normal) -> extra multiplier (dirt, soot, scuffs) or None."""
    me = o.data
    verts = [Vector(v.co) for v in me.vertices]; polys = [tuple(p.vertices) for p in me.polygons]
    bvh = BVHTree.FromPolygons(verts, polys)
    dirs = []; ga = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(nrays):
        r = math.sqrt((i + 0.5) / nrays); th = i * ga; dirs.append(Vector((r * math.cos(th), r * math.sin(th), math.sqrt(max(0.0, 1.0 - r * r)))))
    rnd = random.Random(seed); mult = []
    me.calc_normals() if hasattr(me, "calc_normals") else None
    for v in me.vertices:
        n = Vector(v.normal); t = n.cross(Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))).normalized(); b = n.cross(t); o0 = v.co + n * 0.02; occ = 0.0
        for d in dirs:
            hit = bvh.ray_cast(o0, (t * d.x + b * d.y + n * d.z).normalized(), far)
            if hit[0] is not None:
                occ += (1.0 - hit[3] / far) * 0.6 + (1.0 - min(1.0, hit[3] / near)) * 0.4
        a = 1.0 - (1.0 - floor) * min(1.0, occ / nrays * 2.2)
        a *= 0.88 + 0.12 * max(0.0, min(1.0, (n.z + 1.0) / 2.0))     # sky-facing surfaces a touch brighter
        a *= 1.0 - noise + noise * rnd.random()
        rgb = (1.0, 1.0, 1.0)
        if wear:
            w = wear(v.co, n)
            if isinstance(w, (tuple, list)): rgb = tuple(w)      # wear may return an RGB tint (moss green, mud brown, rust) as well as a grey multiplier
            else: a *= w
        mult.append((max(0.12, min(1.0, a)), rgb))
    att = me.color_attributes.get("Col")
    if att is None:
        att = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
        for d in att.data: d.color = (1, 1, 1, 1)
    for pl in me.polygons:
        for li in pl.loop_indices:
            c = att.data[li].color; m, t = mult[me.loops[li].vertex_index]
            att.data[li].color = (c[0] * m * t[0], c[1] * m * t[1], c[2] * m * t[2], 1.0)


def box_uv_missing(scale=1.2, grain_x=True):
    """Real-metre box-projected UVs for every part that has none (boards, beams, cleats, chocks, cylinders): the wood photo tiles at its true size instead of being stretched
    over each plank by smart-project. Parts that already author UVs (bark_log) are untouched. Call before join_all with C.KEEP_UVS = True."""
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        me = o.data
        if me.uv_layers: continue
        uv = me.uv_layers.new(name="UVMap")
        for pl in me.polygons:
            n = pl.normal; ax = max(range(3), key=lambda i: abs(n[i]))
            for li in pl.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                if ax == 2: u, v = (co.x, co.y) if grain_x else (co.y, co.x)
                elif ax == 1: u, v = co.x, co.z
                else: u, v = co.y, co.z
                uv.data[li].uv = (u / scale, v / scale)


VC_ROLES = {"Wood", "WoodDark", "WoodEnd", "WoodGrey", "Rust", "Metal", "Rope", "LogBark", "DrumPaint", "DrumRust", "White", "Orange", "Rubber", "MossCover", "MudCake", "Dark", "Moss", "EndGrain", "Bark"}


def vc_roles(roles=None):
    """Rename material slots to VC_<role> (FragileCargo/PropVC in Unity: it multiplies the baked vertex colour, which stock URP Lit ignores). Call before join_all."""
    import common as C
    roles = roles or VC_ROLES
    for o in bpy.data.objects:
        if o.type != 'MESH': continue
        for i, m in enumerate(o.data.materials):
            if m is not None and m.name in roles: o.data.materials[i] = C.mat("VC_" + m.name, C.PALETTE.get(m.name))
