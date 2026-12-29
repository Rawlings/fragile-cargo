"""HOODOO2 (lane OASIS, 2026-12-19): Own_Desert_Hoodoo_01..03, Own_RegionA_Hoodoo_01..03 and Own_Canyon_Hoodoo_A..C rebuilt as believable eroded sandstone columns.
Why: the old ones were remeshed blob stacks sitting on a flat disc "talus skirt" (a 1.35 R ellipse cut flat at the ground line) with lumpy, blobby shoulders.
Method (reuses the HOODOO kit, Tools/blender/hoodoo.py shaft()): ONE continuous surface per column (rows x segments) whose radius is a keyed profile
  = rough irregular foot that starts BELOW the ground line (z < G is buried, no disc: the base cap is a closed point-ish cone), alternating hard / soft bedding shoulders, an UNDERCUT NECK,
  a CAPROCK that overhangs the neck, a rounded or broken rim,
times 3 noise levels (big form, ledges on a wobbling bedding plane, vertical flutes + honeycomb pits). Three distinct silhouettes per family (mushroom, stacked tall, leaning broken cap).
Half-buried fallen blocks round the foot. Vertex colour 'Col' = (baked AO, 0, 0) (ray cast against the whole object, same layout as the colossus bake).
Slot order unchanged: RedRock (body), RedRockDark (foot band), RedRockPale (cap), so OwnAssets role materials (CanyonWall strata shader) resolve as before.
Ground line G = 1.2 m above the lowest point (placement sinks every hoodoo ~1.05 m, DesertPlace.Put). Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_hoodoo2.py [-- Own_Desert_Hoodoo_01 ...]   (sheets: Logs/blender/Hoodoo2/)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, noise as mn
from mathutils.bvhtree import BVHTree
import hoodoo as H
import ruinkit as RK

G = 1.2   # ground line above the model's lowest point


def column(seed, h, rb, rn, rc, lean, layers, neck=0.74, cap_z=0.86, ex=1.0, ey=0.92, jag=0.0, shoulders=2, tris=3600, ns=72, nz=100, bite=0.0):
    """h = ground line to top (m); rb foot radius at the ground, rn neck radius, rc caprock radius. Returns a bmesh (slots 0 body / 1 foot / 2 cap)."""
    rnd = random.Random(seed)
    top = G + h
    # irregular foot: starts narrow (buried), widens to a modest flare at the ground line, never a plate
    keys = [(0.0, rb * 0.55), (G * 0.5, rb * 0.95), (G, rb * 1.12), (G + h * 0.05, rb * 0.97), (G + h * 0.12, rb * 0.82)]
    # soft/hard shoulders up the body: radius swings between hard ledge (proud) and soft layer (recessed)
    z0, z1 = G + h * 0.12, G + h * neck
    for i in range(shoulders):
        t = (i + 1) / (shoulders + 1)
        zc = z0 + (z1 - z0) * t
        proud = rb * rnd.uniform(0.86, 1.02) * (1.0 - 0.45 * t)
        keys += [(zc - h * 0.05, rb * (0.72 - 0.08 * t) * rnd.uniform(0.9, 1.1)), (zc, max(rn * 1.25, proud)), (zc + h * 0.045, rb * (0.70 - 0.10 * t))]
    keys += [(G + h * neck, rn), (G + h * (neck + 0.05), rn * 1.02),                                           # undercut neck
             (G + h * (cap_z - 0.11), rc * 0.62), (G + h * (cap_z - 0.05), rc * 0.90), (G + h * cap_z, rc * 1.0), (G + h * (cap_z + 0.06), rc * 0.98), (G + h * (cap_z + 0.11), rc * 0.88),
             (top - h * 0.015, rc * 0.72), (top, rc * 0.40)]
    keys.sort(key=lambda k: k[0])
    clean = [keys[0]]
    for z, r in keys[1:]:
        if z - clean[-1][0] > 0.05: clean.append((z, r))
    cut_foot, cut_cap = G + h * 0.10, G + h * (neck + 0.075)
    bm = H.shaft(seed, clean, lean=lean, ex=ex, ey=ey, rot=seed * 0.7, layer=layers, big=0.13, ledge=0.11, flute=0.09, ribs=2.4, pit=0.05, grit=0.014, nz=nz, ns=ns,
                 zb=0.0, cuts=(cut_foot, cut_cap), tris=tris, jag=jag, dome=0.10, bedding=0.8)
    return bm


def rubble(bm, seed, r0, r1, n, zc):
    """Fallen blocks, half buried round the foot (the column grades into the ground rather than standing on a plate)."""
    rnd = random.Random(seed)
    for i in range(n):
        a = i / n * math.tau + rnd.uniform(-0.35, 0.35); r = rnd.uniform(r0, r1)
        rad = (rnd.uniform(0.5, 1.15), rnd.uniform(0.45, 1.0), rnd.uniform(0.35, 0.8))
        RK.chunk(bm, seed * 17 + i, (math.cos(a) * r, math.sin(a) * r * 0.9, zc + rnd.uniform(-0.1, 0.3)), rad, rot=rnd.uniform(0, 3), detail=2, role=1)


def bake_ao(o, nrays=20, far=6.0, near=1.1):
    me = o.data; me.calc_loop_triangles()
    verts = [Vector(v.co) for v in me.vertices]; polys = [tuple(p.vertices) for p in me.polygons]
    bvh = BVHTree.FromPolygons(verts, polys)
    dirs = []; ga = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(nrays):
        r = math.sqrt((i + 0.5) / nrays); th = i * ga; dirs.append(Vector((r * math.cos(th), r * math.sin(th), math.sqrt(max(0.0, 1.0 - r * r)))))
    ao = []
    for v in me.vertices:
        n = Vector(v.normal); t = n.cross(Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))).normalized(); b = n.cross(t); o0 = v.co + n * 0.05; occl = occs = 0.0
        for d in dirs:
            hit = bvh.ray_cast(o0, t * d.x + b * d.y + n * d.z, far)
            if hit[0] is not None:
                occl += 1.0 - hit[3] / far
                if hit[3] < near: occs += 1.0 - hit[3] / near
        a = 1.0 - 0.9 * occl / nrays - 0.6 * occs / nrays
        a *= 0.82 + 0.18 * max(0.0, min(1.0, (n.z + 0.9) / 1.5))
        ground = max(0.0, min(1.0, (G + 0.6 - v.co.z) / 1.6))   # the buried foot darkens into the contact shadow
        ao.append(max(0.15, min(1.0, a * (1.0 - 0.35 * ground))))
    att = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER'); k = 0
    for pl in me.polygons:
        for li in pl.loop_indices:
            att.data[k].color = (ao[me.loops[li].vertex_index], 0.0, 0.0, 1.0); k += 1


def build(variant, scale=1.0):
    """variant = 1 mushroom, 2 tall stacked with a satellite spire, 3 leaning broken cap. scale multiplies every length."""
    s = scale
    if variant == 1:
        bm = column(5, 8.0 * s, 2.1 * s, 1.05 * s, 2.1 * s, (1.1 * s, 0.4 * s), 0.85 * s, shoulders=2, tris=3400)
        rubble(bm, 5, 1.9 * s, 2.9 * s, 6, G + 0.05)
    elif variant == 2:
        bm = column(9, 11.4 * s, 1.8 * s, 1.0 * s, 1.8 * s, (-1.3 * s, 0.6 * s), 1.05 * s, neck=0.80, cap_z=0.90, shoulders=3, tris=4200, ey=0.85, nz=120)
        sat = column(19, 4.6 * s, 0.85 * s, 0.50 * s, 0.9 * s, (0.3 * s, 0.1 * s), 0.7 * s, neck=0.7, cap_z=0.85, shoulders=1, tris=900, ns=40, nz=50)
        for v in sat.verts: v.co.x += 2.15 * s; v.co.y += 0.7 * s; v.co.z -= 0.45 * s   # the satellite is lower and a bit buried
        H.merge(bm, sat)
        rubble(bm, 9, 1.8 * s, 3.1 * s, 7, G + 0.05)
    else:
        bm = column(14, 5.6 * s, 2.1 * s, 1.4 * s, 2.0 * s, (0.9 * s, -0.5 * s), 0.7 * s, neck=0.66, cap_z=0.80, shoulders=1, jag=0.25 * s, tris=3000, ex=1.15, ey=0.85)
        rubble(bm, 14, 1.9 * s, 3.0 * s, 6, G + 0.05)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    o = RK.finish(bm, "hoodoo", ["RedRock", "RedRockDark", "RedRockPale"], tile=3.4)
    return o


def canyon(variant):
    """Canyon hoodoos are slimmer (A 9 m, B 6.5 m, C 12.5 m, radius 1.0-1.6)."""
    if variant == 1:
        bm = column(5, 7.8, 1.3, 0.70, 1.55, (0.7, 0.3), 0.7, shoulders=2, tris=3000, ns=60)
    elif variant == 2:
        bm = column(8, 5.3, 1.1, 0.62, 1.3, (-0.5, 0.2), 0.55, neck=0.70, cap_z=0.84, shoulders=1, tris=2400, ns=56, jag=0.2)
    else:
        bm = column(13, 11.3, 1.4, 0.80, 1.7, (-0.9, -0.4), 0.9, neck=0.82, cap_z=0.91, shoulders=3, tris=3800, ey=0.88, nz=120, ns=64)
    rubble(bm, variant * 3, 1.5, 2.4, 5, G + 0.05)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return RK.finish(bm, "hoodoo", ["RedRock", "RedRockDark", "RedRockPale"], tile=3.4)


def done(o):
    bake_ao(o); return o


FAM = {"Desert": {"Own_Desert_Hoodoo_01": lambda: done(build(1)), "Own_Desert_Hoodoo_02": lambda: done(build(2)), "Own_Desert_Hoodoo_03": lambda: done(build(3))},
       "RegionA": {"Own_RegionA_Hoodoo_01": lambda: done(build(1, 0.9)), "Own_RegionA_Hoodoo_02": lambda: done(build(2, 0.95)), "Own_RegionA_Hoodoo_03": lambda: done(build(3, 0.85))},
       "Canyon": {"Own_Canyon_Hoodoo_A": lambda: done(canyon(1)), "Own_Canyon_Hoodoo_B": lambda: done(canyon(2)), "Own_Canyon_Hoodoo_C": lambda: done(canyon(3))}}

if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for fam, assets in FAM.items():
        sel = {k: v for k, v in assets.items() if not only or k in only}
        if not sel: continue
        mp = f"{C.root()}/Assets/_Project/Art/Own/{fam}/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
        C.run_assets(sel, fam, sheet_dir=f"{C.root()}/Logs/blender/Hoodoo2")
        new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
