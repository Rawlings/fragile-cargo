"""GROUNDFIX rockgen: smooth, weathered, high-res boulders (replaces the faceted low-poly `lump` diamonds at wall feet).
An icosphere (subdivision 4-5) is bent by low-frequency fractal warp, soft-clamped by random fracture planes (rounded chisel faces, no hard diamond edges), then given ridged
cracks, horizontal sandstone strata ledges and fine grit. Smooth normals. Pure bmesh + mathutils.noise, seeded, deterministic."""
import math, random
import bmesh
from mathutils import Vector, noise as mnoise


def _soft_pos(d, k):
    return 0.5 * (d + math.sqrt(d * d + k * k))


def rock(bm, seed, center, radii, rot=0.0, detail=4, flat_bot=-0.55, flat_top=0.85, roughness=1.0):
    """Append one rock into bm. radii = half extents in metres (x, y, z); flat_bot/top are z fractions where it is cut (sunk bases)."""
    rnd = random.Random(seed)
    off = Vector((rnd.uniform(0, 90), rnd.uniform(0, 90), rnd.uniform(0, 90)))
    planes = []
    for _ in range(4 + rnd.randrange(4)):
        n = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.35, 1.0)))
        if n.length < 1e-3: continue
        planes.append((n.normalized(), rnd.uniform(0.62, 0.86)))
    tmp = bmesh.new(); bmesh.ops.create_icosphere(tmp, subdivisions=detail, radius=1.0)
    c, s = math.cos(rot), math.sin(rot); R = max(radii)
    for v in tmp.verts:
        d = v.co.normalized(); p = d.copy()
        warp = mnoise.fractal(p * 1.1 + off, 1.0, 2.0, 3)                       # lumpy overall form
        p = p * (1.0 + 0.30 * warp * roughness)
        for n, lim in planes:                                                  # rounded fracture faces
            dd = p.dot(n) - lim
            if dd > -0.08: p -= n * _soft_pos(dd + 0.04, 0.07) * 0.9
        ridge = 1.0 - abs(mnoise.noise(p * 2.3 + off * 1.7))                    # ridged cracks / veins
        p = p * (1.0 - 0.07 * ridge * ridge * roughness)
        strata = math.sin(p.z * 7.0 + 1.8 * mnoise.noise(Vector((p.x, p.y, 0.0)) * 1.3 + off))
        p = p * (1.0 + 0.022 * strata)                                         # horizontal ledges
        p = p * (1.0 + 0.012 * mnoise.noise(p * 11.0 + off) * roughness)        # grit
        z = max(min(p.z, flat_top), flat_bot)
        x, y = p.x * radii[0], p.y * radii[1]; z = z * radii[2]
        v.co = Vector((x * c - y * s + center[0], x * s + y * c + center[1], z + center[2]))
    bmesh.ops.smooth_vert(tmp, verts=tmp.verts[:], factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    m = {v: bm.verts.new(v.co) for v in tmp.verts}
    out = []
    for f in tmp.faces:
        try:
            nf = bm.faces.new([m[v] for v in f.verts]); nf.smooth = True; out.append(nf)
        except ValueError:
            pass
    tmp.free()
    return out
