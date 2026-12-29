"""Own_Env_Rock_01..08: original jungle/river rocks. Run: Blender -b -P Tools/blender/props_rocks.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector


def lump(bm, seed, center, radii, rot=0.0, noise=0.18, flat_top=None, flat_bot=None, squash_x=0.0, facet=0.0, detail=3):
    """One chunky lump: icosphere + smooth low-freq warp + jitter, optional flat cut top/bottom (fraction of z radius)."""
    SC = 1.28; radii = tuple(x * SC for x in radii); center = tuple(x * SC for x in center)   # chisel cuts eat ~25 % of the size
    rnd = random.Random(seed)
    ph = [rnd.uniform(0, 6.28) for _ in range(6)]; fr = [rnd.uniform(1.2, 2.6) for _ in range(3)]
    tmp = bmesh.new(); bmesh.ops.create_icosphere(tmp, subdivisions=detail, radius=1.0)
    c, s = math.cos(rot), math.sin(rot); out = []
    for v in tmp.verts:
        x, y, z = v.co
        w = 1 + noise * (0.6 * math.sin(fr[0] * x * 2 + ph[0]) * math.cos(fr[1] * y * 2 + ph[1]) + 0.4 * math.sin(fr[2] * z * 2 + ph[2] + x))
        w += rnd.uniform(-facet - 0.05, facet + 0.05)
        x *= 1 - squash_x * z * z
        x, y, z = x * w, y * w, z * w
        if flat_top is not None: z = min(z, flat_top + 0.04 * math.sin(3 * x + ph[3]))
        if flat_bot is not None: z = max(z, flat_bot)
        x, y, z = x * radii[0], y * radii[1], z * radii[2]
        out.append((x * c - y * s + center[0], x * s + y * c + center[1], z + center[2]))
    for v, p in zip(tmp.verts, out): v.co = Vector(p)
    # chiselled facets: a few random cutting planes flatten the surface; strata ridges; a crack groove
    rr = random.Random(seed * 31 + 7); mx = max(abs(radii[0]), abs(radii[1]), abs(radii[2]))
    cen = Vector(center)
    planes = []
    for _ in range(5 + int(mx * 2)):
        nrm = Vector((rr.uniform(-1, 1), rr.uniform(-1, 1), rr.uniform(-.3, 1))).normalized(); planes.append((nrm, rr.uniform(.55, .8)))
    for v in tmp.verts:
        p = v.co - cen
        for nrm, off in planes:
            lim = off * (abs(nrm.x) * radii[0] + abs(nrm.y) * radii[1] + abs(nrm.z) * radii[2]) / (abs(nrm.x) + abs(nrm.y) + abs(nrm.z) + 1e-6) * 1.0
            d = p.dot(nrm) - lim * 0.78
            if d > 0: p -= nrm * d
        zr = radii[2]; p.x *= 1 + 0.012 * math.sin(p.z / zr * 9 + ph[4]); p.y *= 1 + 0.012 * math.sin(p.z / zr * 9 + ph[4])
        v.co = p + cen
    ca = Vector((math.cos(ph[5]), math.sin(ph[5]), 0.0)); cd = rr.uniform(-.15, .15) * mx
    for v in tmp.verts:
        q = (v.co - cen).dot(ca) - cd
        if abs(q) < 0.035 * mx + 0.01 and v.co.z > center[2] - radii[2] * .3:
            v.co -= (v.co - cen).normalized() * 0.07 * mx * (1 - abs(q) / (0.035 * mx + 0.01))
    # copy into target bm
    m = {v: bm.verts.new(v.co) for v in tmp.verts}
    for f in tmp.faces:
        try: bm.faces.new([m[v] for v in f.verts])
        except ValueError: pass
    tmp.free()


def finish(bm, moss_min_z=0.55, moss_thresh=0.7, moss=True):
    bm.normal_update()
    zs = [v.co.z for v in bm.verts]; lo, hi = min(zs), max(zs)
    for f in bm.faces:
        cz = f.calc_center_median().z
        c = f.calc_center_median(); nz = f.normal.z + 0.22 * math.sin(c.x * 7.3 + c.y * 4.1) * math.cos(c.y * 6.1 - c.x * 2.3)
        f.material_index = 1 if (moss and nz > moss_thresh - 0.05 and (cz - lo) / (hi - lo) > moss_min_z) else 0
    import rockreal as RR
    RR.uv_box(bm, tile=RR.TILE)   # ROCKS1: world-scale box UVs so the Veg_Rock stone photo + normal map reach every boulder (no UVs read as one flat texel: lime/black-diamond slabs)
    o = C.new_obj("rock", bm, "Rock"); o.data.materials.append(C.mat("Moss"))
    for p in o.data.polygons: p.use_smooth = True
    # keep moss patches only if enough faces
    return C.join_all("rock")


def mk(parts, moss=True, mt=0.55, mn=0.7):
    def f():
        bm = bmesh.new()
        for p in parts: lump(bm, **p)
        return finish(bm, mt, mn, moss)
    return f


def slab_stack():
    """Three offset slabs of different size: a stepped ledge."""
    bm = bmesh.new()
    lump(bm, seed=31, center=(0, 0, 0.55), radii=(1.9, 1.3, 0.55), noise=0.12, flat_top=0.7, flat_bot=-0.6, facet=0.05)
    lump(bm, seed=32, center=(0.5, -0.1, 1.25), radii=(1.3, 1.0, 0.45), rot=0.5, noise=0.14, flat_top=0.6, flat_bot=-0.5, detail=2)
    lump(bm, seed=33, center=(-0.9, 0.5, 0.35), radii=(0.8, 0.7, 0.4), rot=1.0, noise=0.2, detail=2)
    return finish(bm, 0.75, 0.85)


def ridge():
    """Long tilted outcrop with a high shoulder."""
    bm = bmesh.new()
    lump(bm, seed=41, center=(0, 0, 0.9), radii=(1.5, 0.8, 0.95), rot=0.3, noise=0.2, squash_x=0.5)
    lump(bm, seed=42, center=(-1.0, 0.2, 1.05), radii=(1.0, 0.8, 1.15), rot=-0.4, noise=0.22, detail=2)
    lump(bm, seed=43, center=(1.1, -0.1, 0.5), radii=(0.8, 0.7, 0.55), rot=0.8, noise=0.2, flat_top=0.5, detail=2)
    return finish(bm, 0.8, 0.85)


B = {
    # small
    "Own_Env_Rock_01": mk([dict(seed=1, center=(0, 0, 0.17), radii=(0.34, 0.26, 0.2), noise=0.2, facet=0.05)], moss=False),
    "Own_Env_Rock_02": mk([dict(seed=2, center=(0, 0, 0.14), radii=(0.3, 0.24, 0.17), rot=0.4, noise=0.15, flat_top=0.5, flat_bot=-0.7, facet=0.04),
                           dict(seed=22, center=(0.28, 0.1, 0.06), radii=(0.14, 0.12, 0.08), noise=0.2, detail=2)], mt=0.7, mn=0.85),
    "Own_Env_Rock_03": mk([dict(seed=3, center=(0, 0, 0.2), radii=(0.22, 0.28, 0.3), rot=0.9, noise=0.25, squash_x=0.4, facet=0.06)], moss=False),
    # medium boulders
    "Own_Env_Rock_04": mk([dict(seed=4, center=(0, 0, 0.7), radii=(0.75, 0.65, 0.85), noise=0.2, flat_top=0.55, flat_bot=-0.5, facet=0.04)], mt=0.5, mn=0.8),
    "Own_Env_Rock_05": mk([dict(seed=5, center=(0, 0, 0.7), radii=(0.6, 0.55, 0.78), rot=0.7, noise=0.25, squash_x=0.35),
                           dict(seed=25, center=(0.55, 0.3, 0.3), radii=(0.4, 0.35, 0.3), noise=0.22, detail=2)], mt=0.85, mn=0.88),
    "Own_Env_Rock_06": mk([dict(seed=6, center=(0, 0, 0.45), radii=(1.0, 0.55, 0.5), rot=0.25, noise=0.22, flat_bot=-0.6),
                           dict(seed=26, center=(-0.5, 0.2, 0.7), radii=(0.5, 0.4, 0.4), noise=0.2, detail=2)]),
    # large
    "Own_Env_Rock_07": slab_stack,
    "Own_Env_Rock_08": ridge,
}

if __name__ == "__main__":
    C.run_assets(B, "Rocks")
