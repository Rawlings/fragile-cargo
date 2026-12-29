"""SANDROCKS: believable weathered-sandstone boulders (replaces the smooth 'bread loaf' desert/canyon boulders, director 2026-12-19).
Pipeline per rock (all bmesh, seeded, ~1.1-1.7k tris):
  1. dense icosphere -> lumpy form -> hard FRACTURE PLANES (clamped, so real flat facets with sharp edges, not soft noise)
  2. scaled to the asset's original footprint (placement code / ColliderFill use the bounds: sizes and base-pivot are kept) with a flat, stable base
  3. STRATA: 3-7 sedimentary layers of random thickness; each layer recessed or proud by a different amount, with a little dip -> stepped ledges and overhangs
  4. UNDERCUT eroded foot (waist), honeycomb tafoni pits in the lower layers, wind-scoured streaks (noise stretched along the wind direction), grit
  5. decimated to the tri target, smooth-by-angle (sharp edges kept), material slot by strata layer (base band / body / pale cap), vertex colours:
     R = ray-cast ambient occlusion, G = layered tone (per-layer tint + noise) read by FragileCargo/StatueSandstone (roles RockAO / RockAODark / RockAOPale).
Same asset names, pivots (centre of the footprint, base on z=0) and bounding boxes as the loaves they replace.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_sandrocks.py [-- Boulder_01 Canyon_Boulder_M ...]   (then Tools/blender/lod_chain.py for the LODs)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, noise as mn
from mathutils.bvhtree import BVHTree

C.PALETTE.update(RockAO=(0.62, 0.40, 0.27), RockAODark=(0.45, 0.28, 0.20), RockAOPale=(0.78, 0.58, 0.42))
C.SMOOTH_TYPE = 'EDGE'
ROLES = ["RockAO", "RockAODark", "RockAOPale"]


def sstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / max(b - a, 1e-6))); return t * t * (3 - 2 * t)


def soft_over(d, k):
    """Soft max(d, 0): the facet rounding radius k (small = crisp edge)."""
    return 0.5 * (d + math.sqrt(d * d + k * k))


def layers_for(rnd, n, bias=0.0):
    """List of (z0, z1, recess, tone, slot) in 0..1 height; recess in -0.05..0.16 (negative = proud hard band)."""
    ts = [rnd.uniform(0.6, 1.5) for _ in range(n)]; s = sum(ts); out = []; z = 0.0
    for i, t in enumerate(ts):
        z1 = z + t / s
        hard = rnd.random() < 0.4
        out.append((z, z1, rnd.uniform(-0.07, 0.0) if hard else rnd.uniform(0.08, 0.22), rnd.uniform(-0.16, 0.16), 0 if 0.2 < (z + z1) / 2 < 0.9 else (1 if (z + z1) / 2 <= 0.2 else 2)))
        z = z1
    return out


def rock(seed, radii, boxy=0.0, rec_scale=1.0, style="block", layers=5, tris=1100, planes=9, waist=0.2, dip=(0.10, 0.04), flat_top=0.78, flat_bot=0.30, pits=0.5, lump=0.13, wind=(1.0, 0.25, 0.5), stretch=(1, 1, 1), tilt=0.0, soft=0.012):
    rnd = random.Random(seed); off = Vector((rnd.uniform(0, 90), rnd.uniform(0, 90), rnd.uniform(0, 90)))
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=5, radius=1.0)
    # fracture planes: a few big ones near the silhouette, the rest smaller; some biased to horizontal/vertical joints (real sandstone breaks along bedding + two joint sets)
    jo = rnd.uniform(0, math.pi); pl = []
    for i in range(planes):
        kind = i % 4
        if kind == 0: a = jo + rnd.uniform(-0.25, 0.25); n = Vector((math.cos(a), math.sin(a), rnd.uniform(-0.12, 0.12)))            # joint set 1 (vertical)
        elif kind == 1: a = jo + math.pi / 2 + rnd.uniform(-0.3, 0.3); n = Vector((math.cos(a), math.sin(a), rnd.uniform(-0.15, 0.15)))   # joint set 2
        elif kind == 2: a = rnd.uniform(0, math.tau); n = Vector((math.cos(a) * 0.7, math.sin(a) * 0.7, rnd.uniform(0.35, 0.9)))         # shoulder facets
        else: a = rnd.uniform(0, math.tau); n = Vector((math.cos(a), math.sin(a), rnd.uniform(-0.45, 0.25)))                           # random chips
        if style == "wedge" and i == 0: n = Vector((0.9, 0.0, 0.55))
        pl.append((n.normalized(), rnd.uniform(0.62, 0.9)))
    pl.append((Vector((dip[0], dip[1], 1.0)).normalized(), flat_top))   # dipping top bed
    lay = [(z0, z1, r * rec_scale, t, sl) for (z0, z1, r, t, sl) in layers_for(rnd, layers)]
    for v in bm.verts:
        p = v.co.copy()
        p = p * (1.0 + lump * mn.fractal(p * 1.1 + off, 1.0, 2.0, 3))
        for n, lim in pl:
            d = p.dot(n) - lim
            if d > -0.05: p -= n * soft_over(d + 0.025, soft) * 0.97
        if boxy > 0:   # squarer plan (superellipse blend): long caprock ledges keep a full, level footprint for whatever rests on them
            r2 = math.hypot(p.x, p.y); r4 = (p.x ** 4 + p.y ** 4) ** 0.25
            if r4 > 1e-6: f = 1.0 + boxy * (r2 / r4 - 1.0); p.x *= f; p.y *= f
        p.z = max(p.z, -flat_bot)
        v.co = Vector((p.x * radii[0] * stretch[0], p.y * radii[1] * stretch[1], p.z * radii[2] * stretch[2]))
    zs = [v.co.z for v in bm.verts]; lo, hi = min(zs), max(zs); H = hi - lo
    sz = max(radii)
    dirw = Vector(wind).normalized()
    for v in bm.verts:
        p = v.co; h = (p.z - lo) / H
        # strata: each bed recesses its horizontal radius by a different amount; a little dip so the steps are not level; fractures show through
        zd = h + 0.06 * (p.x * math.cos(jo) + p.y * math.sin(jo)) / max(radii[0], 0.1) * (1 if style != "slab" else 2)
        rec = 0.0
        for (z0, z1, r, tone, slot) in lay:
            w = sstep(z0 - 0.012, z0 + 0.012, zd) - sstep(z1 - 0.012, z1 + 0.012, zd)
            rec += w * r
        # soft beds also erode inward more in the middle of the bed (a concave hollow per bed)
        for (z0, z1, r, tone, slot) in lay:
            if z1 - z0 > 0.12 and r > 0.06:
                u = (zd - z0) / (z1 - z0)
                if 0 < u < 1: rec += 0.07 * math.sin(u * math.pi) ** 1.5
        under = (1.0 - waist * (1.0 - sstep(0.0, 0.30, h)) * (0.7 + 0.6 * (0.5 + 0.5 * mn.noise(Vector((p.x, p.y, 0)) * 0.9 / sz + off))))   # eroded foot
        k = (1.0 - rec) * under
        p.x *= k; p.y *= k
    bm.normal_update()
    for v in bm.verts:   # honeycomb pits (tafoni) in the lower half, wind-scoured streaks everywhere, grit
        p = v.co; h = (p.z - lo) / H; q = p / sz
        pit = 0.0
        if pits > 0 and h < 0.7:
            c = mn.voronoi(q * 4.2 + off, distance_metric='DISTANCE')[0][0] if hasattr(mn, 'voronoi') else 0.6
            pit = max(0.0, 0.34 - c) * 1.6 * (1.0 - h / 0.7) * pits
        sc = mn.noise(Vector((q.dot(dirw) * 0.8, q.y * 3.6, q.z * 2.6)) + off)   # long scour grooves along the wind
        g = 0.012 * mn.noise(q * 17.0 + off) + 0.022 * sc + 0.02 * mn.noise(q * 6.5 + off * 0.7)
        d = -sz * (0.07 * pit) + sz * g
        v.co = p + v.normal * d
    bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.06, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    me = bpy.data.meshes.new("r"); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("r", me); bpy.context.collection.objects.link(o)
    md = o.modifiers.new("d", 'DECIMATE'); md.ratio = max(0.03, tris / 5120.0)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=md.name)
    return o, lay, (lo, H, off, jo)


def finish(o, lay, info, name, size=None):
    lo, H, off, jo = info; me = o.data
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=bm.faces[:])
    for v in bm.verts: v.co.z -= lo
    if size:   # fit the bounding box to the footprint of the asset this replaces (placement, MinGround and ColliderFill depend on it)
        mn_ = [min(v.co[i] for v in bm.verts) for i in range(3)]; mx_ = [max(v.co[i] for v in bm.verts) for i in range(3)]
        k = [size[i] / max(mx_[i] - mn_[i], 1e-4) for i in range(3)]; ctr = [(mx_[0] + mn_[0]) / 2, (mx_[1] + mn_[1]) / 2]
        for v in bm.verts: v.co = Vector(((v.co.x - ctr[0]) * k[0], (v.co.y - ctr[1]) * k[1], v.co.z * k[2]))
        H = size[2]
    bm.normal_update()
    # sharp edges where facets meet (angle > 34 deg): kept hard, the rest smooth
    for e in bm.edges:
        if len(e.link_faces) == 2: e.smooth = e.calc_face_angle(0) < math.radians(34)
    for f in bm.faces: f.smooth = True
    # material slot by strata layer of the face centre (base band / body / pale cap)
    sz = max(1e-3, H)
    for f in bm.faces:
        h = f.calc_center_median().z / sz
        c = f.calc_center_median(); slot = 1 if h < 0.14 + 0.05 * mn.noise(c * 1.7 + off_for(info)) else (2 if (h > 0.88 and mn.noise(c * 1.3 + off_for(info)) > 0.0 and sz > 0.7) else 0)   # patchy bleached cap, never a whole thin slab
        f.material_index = slot
    bm.to_mesh(me); bm.free()
    me.materials.append(C.mat(ROLES[0]))   # PERFMERGE: ONE material per rock (the foot / cap tints are baked into the vertex tone below), so every boulder instance batches in a single draw
    for p in me.polygons: p.use_smooth = True
    # AO by ray casting against the mesh itself (vertex R), layered tone (G)
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.normal_update()
    bvh = BVHTree.FromBMesh(bm); rnd = random.Random(7); dirs = []
    for _ in range(14):
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(0.0, 1.0))); dirs.append(d.normalized())
    far = sz * 0.9; ao = []
    for v in bm.verts:
        n = v.normal.copy(); t = n.cross(Vector((0, 0, 1)))
        if t.length < 1e-3: t = Vector((1, 0, 0))
        t.normalize(); b = n.cross(t); occ = 0.0
        for d in dirs:
            w = (t * d.x + b * d.y + n * (0.25 + abs(d.z) * 0.9)).normalized()
            hit = bvh.ray_cast(v.co + n * 0.01, w, far)
            if hit[0] is not None: occ += 1.0 - min(1.0, hit[3] / far) * 0.6
        a = 1.0 - 0.85 * occ / len(dirs)
        a *= 0.62 + 0.38 * sstep(0.0, 0.35, v.co.z / sz)   # contact darkening at the base
        a *= 0.78 + 0.22 * sstep(-0.6, 0.6, n.z)
        ao.append(max(0.2, min(1.0, a)))
    # world-scale box UVs (the shader is triplanar-by-world, these only keep tools / LOD happy)
    uvl = bm.loops.layers.uv.verify()
    for f in bm.faces:
        nn = f.normal; ax = max(range(3), key=lambda i: abs(nn[i]))
        for l in f.loops:
            c = l.vert.co; u, w = (c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y); l[uvl].uv = (u / 2.0, w / 2.0)
    cl = bm.loops.layers.color.new("Col") if "Col" not in bm.loops.layers.color else bm.loops.layers.color["Col"]
    TINT = (1.0, 0.72, 1.22)   # albedo factor of the old body / dark foot / pale cap material colours (0.47 / 0.34 / 0.54 over 0.47)
    for f in bm.faces:
        tint = TINT[min(2, f.material_index)]; f.material_index = 0
        for l in f.loops:
            p = l.vert.co; h = p.z / sz
            tone = 0.5
            for (z0, z1, r, t, s) in lay:
                if z0 <= h < z1: tone += t * 0.55
            tone += 0.09 * mn.noise(p * 0.6 + off_for(info)) + 0.04 * mn.noise(p * 3.1)
            tone -= 0.10 * (1.0 - sstep(0.0, 0.18, h))
            tone = max(0.05, min(0.95, tone)); alb = (0.55 + 0.9 * tone) * tint   # shader: albedo *= lerp(0.55, 1.45, g)
            l[cl] = (ao[l.vert.index], max(0.05, min(0.95, (alb - 0.55) / 0.9)), 0.0, 1.0)
    bm.to_mesh(me); bm.free()
    o.name = name
    return o


def off_for(info): return info[2]


def build(seed, radii, size=None, **kw):
    kw['planes'] = kw.get('planes', 9) + 4
    o, lay, info = rock(seed, radii, **kw)
    return finish(o, lay, info, "rock", size)


# ---- Desert scatter family: 6 distinct silhouettes on the old footprints (bounding boxes kept: 01 round-ish, 02 tall lump, 03 wide low, 04 wide, 05 tall block, 06 flat slab)
def d1(): return build(1101, (0.98, 0.96, 0.62), size=(1.94, 1.91, 0.91), style="block", layers=5, planes=10, waist=0.22, flat_top=0.74)                                      # squat bedded block, undercut foot
def d2(): return build(1102, (0.9, 0.78, 0.70), size=(1.7, 1.49, 1.03), style="wedge", layers=4, planes=9, waist=0.28, flat_top=0.9, dip=(0.45, 0.1), lump=0.18)           # tall leaning wedge
def d3(): return build(1103, (1.30, 1.15, 0.50), size=(2.42, 2.14, 0.6), style="slab", layers=6, planes=11, waist=0.14, flat_top=0.62, lump=0.10, dip=(0.16, 0.0))        # wide low stepped shelf
def d4(): return build(1104, (1.15, 1.35, 0.52), size=(2.02, 2.43, 0.66), style="block", layers=5, planes=12, waist=0.2, flat_top=0.7, lump=0.16, wind=(0.3, 1.0, 0.4))    # cracked wide rock, two lobes
def d5(): return build(1105, (0.72, 0.60, 0.95), size=(1.34, 1.13, 1.28), style="pillar", layers=7, planes=9, waist=0.34, flat_top=0.92, flat_bot=0.2, lump=0.10, soft=0.015)   # tall bedded pillar-rock with a pinched waist
def d6(): return build(1106, (1.50, 1.50, 0.38), size=(2.66, 2.85, 0.44), style="slab", layers=3, planes=8, waist=0.10, flat_top=0.55, lump=0.08, dip=(0.08, 0.14), flat_bot=0.2)   # thin table slab


# ---- Canyon boulders (L 4.1x5.3x3.0, M 2.94x3.07x1.86, Loose 2.07x1.57x1.16)
def cl(): return build(2101, (2.0, 2.5, 1.5), size=(4.1, 5.3, 3.0), rec_scale=0.6, style="block", layers=7, tris=1800, planes=13, waist=0.06, flat_top=0.8, lump=0.14, pits=0.8)
def cm(): return build(2102, (1.45, 1.5, 0.95), size=(2.94, 3.07, 1.86), style="wedge", layers=5, tris=1200, planes=11, waist=0.2, flat_top=0.82, dip=(0.3, 0.1))
def clo(): return build(2103, (1.0, 0.8, 0.6), size=(2.07, 1.57, 1.16), style="block", layers=4, tris=1200, planes=10, waist=0.16, flat_top=0.8, lump=0.2, pits=0.3)

# ---- RegionA cinders (2.2x1.6x1.4): darker burnt blocks, shorter strata
def ci1(): return build(3101, (1.1, 0.8, 0.7), size=(2.22, 1.63, 1.39), style="block", layers=4, tris=600, planes=9, waist=0.18, flat_top=0.8, lump=0.15)
def ci2(): return build(3102, (1.05, 0.85, 0.68), size=(2.14, 1.74, 1.3), style="wedge", layers=3, tris=600, planes=8, waist=0.22, flat_top=0.85, dip=(0.25, 0.15))

# ---- Pad rocks (visual only on the delivery pad)
def pr1(): return build(4101, (0.55, 0.45, 0.40), style="block", layers=3, tris=700, planes=8, waist=0.12, flat_top=0.8)
def pr2(): return build(4102, (0.70, 0.40, 0.35), style="slab", layers=3, tris=700, planes=8, waist=0.10, flat_top=0.6)
def pr3(): return build(4103, (0.45, 0.50, 0.50), style="pillar", layers=3, tris=700, planes=8, waist=0.2, flat_top=0.85)

# ---- Reveal rim ledges (20-25 m caprock slabs crowning the vista rim / slot crests; the pale smooth loaves in the seg-100 gorge stills)
def rl1(): return build(5101, (10.3, 4.0, 3.3), size=(20.6, 7.97, 6.59), rec_scale=0.55, boxy=0.9, style="slab", layers=7, tris=3200, planes=14, waist=0.04, flat_top=0.7, lump=0.12, pits=0.7, dip=(0.12, 0.05))
def rl2(): return build(5102, (11.2, 4.8, 3.7), size=(22.4, 9.66, 7.42), rec_scale=0.55, boxy=0.9, style="block", layers=8, tris=3200, planes=15, waist=0.05, flat_top=0.74, lump=0.14, pits=0.8, dip=(0.2, 0.08))
def rl3(): return build(5103, (12.6, 3.7, 2.9), size=(25.2, 7.4, 5.77), rec_scale=0.55, boxy=0.9, style="slab", layers=6, tris=3200, planes=14, waist=0.04, flat_top=0.66, lump=0.10, pits=0.6, dip=(0.0, 0.0))

A = {"Reveal": {"Own_Reveal_RimLedge_01": rl1, "Own_Reveal_RimLedge_02": rl2, "Own_Reveal_RimLedge_03": rl3},
     "Desert": {"Own_Desert_Boulder_01": d1, "Own_Desert_Boulder_02": d2, "Own_Desert_Boulder_03": d3, "Own_Desert_Boulder_04": d4, "Own_Desert_Boulder_05": d5, "Own_Desert_Boulder_06": d6},
     "Canyon": {"Own_Canyon_Boulder_L": cl, "Own_Canyon_Boulder_M": cm, "Own_Canyon_Boulder_Loose": clo},
     "RegionA": {"Own_RegionA_Cinder_01": ci1, "Own_RegionA_Cinder_02": ci2}}

if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for fam, assets in A.items():
        sel = {k: v for k, v in assets.items() if not only or any(o in k for o in only)}
        if not sel: continue
        mp = f"{C.root()}/Assets/_Project/Art/Own/{fam}/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
        C.run_assets(sel, fam, sheet_dir=f"{C.root()}/Logs/blender/SandRocks")
        new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
