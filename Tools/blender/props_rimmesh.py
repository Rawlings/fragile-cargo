"""Lane RIMMESH (2026-12-16): smooth natural rock for the rims and gates, replacing the faceted / stacked-brick meshes.
 Own_Reveal_RimLedge_01..03  vista lip caprock: low rounded outcrops with a deep buried root (no sharp wedge, no flat slab).
 Own_Biome_RimBlock_A/B/C    rim-spur rocks: broad rounded buttresses whose root flares wide below ground so nothing hangs off a steep wall top.
 Own_Biome_GatePier_A/B      gate piers: tapering eroded rock towers (flared foot, vertical flutes, domed/ragged top), NOT banded slabs.
All use the canyon strata roles (RedRock / RedRockPale / RedRockDark -> the one CC0 sandstone material in Unity) and WORLD-SCALE box-projected UVs (the old smart-project UVs smeared the texture to a flat colour).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_rimmesh.py   (exports Assets/_Project/Art/Own/Reveal and /Biomes)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, noise as mn

for k, v in dict(RedRock=(0.55, 0.27, 0.16), RedRockDark=(0.34, 0.16, 0.10), RedRockPale=(0.74, 0.49, 0.32)).items(): C.PALETTE[k] = v
C.SMOOTH_TYPE = 'OFF'
ROLES = ["RedRock", "RedRockPale", "RedRockDark"]
TILE = 6.0
BIOME_ROLES = ["RedRock", "RedRockDark", "RedRockPale"]
FAMILY = ["Reveal"]


def fr(p, o, octs=4):
    return mn.fractal(Vector(p) + Vector(o), 1.0, 2.0, octs)


def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


def role_for(zc, seed, p, th):
    b = math.floor((zc + 2.2 * fr((p.x * 0.07, p.y * 0.07, zc * 0.05), (seed, 0, 0), 2)) / th)
    return (0, 0, 0, 0, 1, 0, 0, 2, 0, 0)[b % 10]


def finish(bm, name, seed, th=2.6, tile=TILE):
    roles = BIOME_ROLES if FAMILY[0] == "Biomes" else ROLES   # material slot order must match the model being replaced (existing scene instances keep their slot array)
    bm.normal_update()
    me = bpy.data.meshes.new(name); uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        c = f.calc_center_median(); f.material_index = roles.index(ROLES[role_for(c.z, seed, c, th)])
        n = f.normal; ax = max(range(3), key=lambda a: abs(n[a]))
        for l in f.loops:
            q = l.vert.co; u, v = ((q.y, q.z) if ax == 0 else (q.x, q.z) if ax == 1 else (q.x, q.y)); l[uv].uv = (u / tile, v / tile)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for r in roles: o.data.materials.append(C.mat(r))
    for p in me.polygons: p.use_smooth = True
    me.calc_normals_split() if hasattr(me, "calc_normals_split") else None
    return o


def lump(name, seed, rx, ry, h, root, sub=5, drag=0.0, tile=TILE):
    """Rounded outcrop: noise-displaced squashed sphere, top half rises h, lower half is a deep root `root` (flared wide)."""
    off = (seed * 7.1, seed * 3.3, seed * 1.9)
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    for v in bm.verts:
        p = v.co.copy(); up = p.z >= 0
        n = 0.20 * fr((p.x * 1.3, p.y * 1.3, p.z * 1.3), off, 3) + 0.05 * fr((p.x * 4.0, p.y * 4.0, p.z * 4.0), (off[0] + 9, off[1], off[2]), 2)
        k = 1.0 + n
        z = p.z * (h if up else root * 2.0)
        x = p.x * rx * k
        y = p.y * ry * k
        # soft ledge terraces on the upper half: a gentle stair in the radius, never a sharp edge
        if up: sh = 1.0 + 0.045 * math.sin(z * 1.55 + seed) * (1.0 - p.z); x *= sh; y *= sh
        z = max(z * (1.0 + 0.5 * n * (1 if up else 0)), -root)   # flat-cut root: the lower half is a wide skirt, base at -root
        v.co = Vector((x + drag * max(0.0, z) / max(h, 1e-3) * rx * 0.3, y, z))
    return finish(bm, name, seed, tile=tile)


def column(name, seed, rx, ry, H, root=4.0, top_r=0.42, flare=0.9, lean=0.0, flute=0.07, rings_per_m=1.6, seg=56, tile=TILE):
    """Tapering eroded rock tower: flared foot, gentle waist, rounded ragged top; vertical flutes + noise; NO banded recess."""
    off = (seed * 5.7, seed * 2.9, seed * 8.3)
    bm = bmesh.new(); n = int((H + root) * rings_per_m) + 1; rows = []
    for i in range(n + 1):
        t = i / n; z = -root + (H + root) * t; zz = max(z, 0.0) / H
        taper = 1.0 - (1.0 - top_r) * zz ** 1.15
        foot = 1.0 + flare * math.exp(-max(z, 0.0) / (0.16 * H + 1.0))
        if z < 0: foot = (1.0 + flare) * (1.0 + 0.08 * (-z / root))
        dome = 1.0
        if zz > 0.93: dome = math.sqrt(max(0.0, 1.0 - ((zz - 0.93) / 0.07) ** 2)) * 0.92 + 0.08
        row = []
        for s in range(seg):
            a = math.tau * s / seg; ca, sa = math.cos(a), math.sin(a)
            nz = fr((ca * 1.1, sa * 1.1, z * 0.12), off, 3)
            fl = flute * 1.5 * math.sin(a * 6 + seed + z * 0.03) + flute * 0.7 * fr((ca * 3.0, sa * 3.0, z * 0.3), (off[0] + 4, off[1], off[2]), 2)
            k = taper * foot * (1.0 + 0.20 * nz + fl) * dome
            zt = z + (0.8 * fr((ca * 2.0, sa * 2.0, 3.0), (off[0], off[1] + 5, off[2]), 2) if zz > 0.9 else 0.0)
            row.append(bm.verts.new((ca * rx * k + lean * zz * zz * H * 0.12, sa * ry * k, zt)))
        rows.append(row)
    for i in range(n):
        for s in range(seg):
            try: bm.faces.new((rows[i][s], rows[i][(s + 1) % seg], rows[i + 1][(s + 1) % seg], rows[i + 1][s]))
            except ValueError: pass
    try: bm.faces.new(rows[-1][::-1])
    except ValueError: pass
    try: bm.faces.new(rows[0])
    except ValueError: pass
    return finish(bm, name, seed, th=3.2, tile=tile)


def asset(builder):
    def f():
        o = builder(); C.join_all.__wrapped__ if False else None
        return o
    return f


def run(fn):
    def wrapped():
        o = fn(); bpy.context.view_layer.objects.active = o; return o
    return wrapped


A_REVEAL = {
    "Own_Reveal_RimLedge_01": run(lambda: lump("rl1", 11, 11.0, 4.6, 4.2, 1.3, sub=5, drag=0.6, tile=8.0)),
    "Own_Reveal_RimLedge_02": run(lambda: lump("rl2", 12, 9.0, 4.0, 3.6, 1.2, sub=5, drag=-0.5, tile=8.0)),
    "Own_Reveal_RimLedge_03": run(lambda: lump("rl3", 13, 12.5, 5.0, 4.8, 1.4, sub=5, drag=0.3, tile=8.0)),
}
A_REVEAL["Own_Reveal_Berm_01"] = run(lambda: lump("bm1", 41, 13.0, 8.0, 4.4, 1.6, sub=5, drag=0.0, tile=8.0))
A_REVEAL["Own_Reveal_Berm_02"] = run(lambda: lump("bm2", 42, 12.0, 8.8, 4.0, 1.6, sub=5, drag=0.0, tile=8.0))
A_BIOME = {
    "Own_Biome_RimBlock_A": run(lambda: lump("rb1", 31, 11.0, 8.5, 12.0, 3.5, sub=5, drag=0.5, tile=8.0)),
    "Own_Biome_RimBlock_B": run(lambda: lump("rb2", 32, 9.0, 10.5, 16.0, 3.5, sub=5, drag=-0.6, tile=8.0)),
    "Own_Biome_RimBlock_C": run(lambda: lump("rb3", 33, 13.0, 9.0, 9.0, 3.2, sub=5, drag=0.3, tile=8.0)),
    "Own_Biome_GatePier_A": run(lambda: column("gpa", 21, 7.5, 6.0, 26.0, root=3.0, top_r=0.5, flare=0.45, lean=0.5)),
    "Own_Biome_GatePier_B": run(lambda: column("gpb", 22, 6.5, 7.0, 20.0, root=3.0, top_r=0.42, flare=0.5, lean=-0.6)),
}


def build(builders, family):
    manifest = {}
    FAMILY[0] = family
    out_dir = f"{C.root()}/Assets/_Project/Art/Own/{family}"; sheet_dir = f"{C.root()}/Logs/blender/{family}"
    only = os.environ.get("ONLY")
    for name, fn in builders.items():
        if only and only not in name: continue
        C.reset(); o = fn()
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
        o.name = name; C.ground(o); r = C.report(o); manifest[name] = r
        C.export_fbx(f"{out_dir}/{name}.fbx")
        d = max(r["size_m"]) * 2.4 + 0.5; C.render_sheet(f"{sheet_dir}/{name}.png", target=(0, 0, r["size_m"][2] / 2), dist=d)
        print("ASSET", json.dumps(r))


if __name__ == "__main__":
    build(A_REVEAL, "Reveal"); build(A_BIOME, "Biomes")
