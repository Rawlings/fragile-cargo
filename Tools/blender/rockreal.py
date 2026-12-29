"""ROCKREAL rock kit: photoscan-style sandstone boulders, rubble and canyon arch. Replaces the blobby per-face-banded rocks ("camo" patches with zig-zag edges).
Rules that fix the old look:
  * ONE continuous surface per rock: real displacement (fracture planes, sedimentary ledges, erosion pits, grit) on a 5k-tri icosphere, smooth normals.
  * Colour variation only as STRAIGHT horizontal bands made by cutting the mesh on a plane (bisect), never per-face material noise.
  * World-scale box-projected UVs (TILE m per texture repeat) so the Poly Haven rock_boulder_cracked photo keeps its true grain size on a 1 m or a 10 m rock.
Roles: BoulderRed (body), BoulderDark (base band), BoulderPale (sun-bleached cap). Pure bmesh + mathutils.noise, seeded."""
import math, random
import bmesh
from mathutils import Vector, noise as mnoise

TILE = 3.4   # metres of rock per texture repeat


def _soft(d, k):
    return 0.5 * (d + math.sqrt(d * d + k * k))


def ledge(t):
    """Sedimentary profile of t (layers per unit): hard bands stand proud, soft ones recess, with a quick step on the lower edge. Range 0..1."""
    f = t - math.floor(t)
    return min(f / 0.18, 1.0) * (1.0 - 0.35 * f)


def displace_rock(bm, seed, radii, flat_bot=-0.5, flat_top=0.9, ledge_amp=0.05, pit_amp=0.035, rough=1.0, blocky=1.0, layers=3.2):
    """In-place: bm holds a unit icosphere (radius 1). Shapes it into a rock of half extents `radii` (metres), centred on the origin, then lifts it so the lowest point is at z = -base."""
    rnd = random.Random(seed)
    off = Vector((rnd.uniform(0, 90), rnd.uniform(0, 90), rnd.uniform(0, 90)))
    planes = []
    for _ in range(5 + rnd.randrange(4)):
        n = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.3, 1.0)))
        if n.length > 1e-3: planes.append((n.normalized(), rnd.uniform(0.60, 0.84)))
    for v in bm.verts:
        d = v.co.normalized(); p = d.copy()
        p = p * (1.0 + 0.26 * rough * mnoise.fractal(p * 1.05 + off, 1.0, 2.0, 3))                  # lumpy overall form
        for n, lim in planes:                                                                          # chiselled fracture faces: tight rounding = crisp, believable edges
            dd = p.dot(n) - lim
            if dd > -0.06: p -= n * _soft(dd + 0.03, 0.035 / max(blocky, 0.2)) * 0.95
        ridge = 1.0 - abs(mnoise.noise(p * 2.4 + off * 1.7))
        p = p * (1.0 - 0.06 * ridge * ridge * rough)                                                   # cracks / veins
        t = (p.z * radii[2]) / (radii[2] * 1.6) * layers + 0.8 * mnoise.noise(Vector((p.x, p.y, 0.0)) * 1.1 + off)
        p = p * (1.0 + ledge_amp * (ledge(t) - 0.5))                                                   # sedimentary ledges: hard bands proud, soft bands recessed
        pit = mnoise.voronoi(p * 5.5 + off, distance_metric='DISTANCE')[0][0] if hasattr(mnoise, 'voronoi') else 0.5
        p = p * (1.0 - pit_amp * max(0.0, 0.45 - pit) * 2.2 * rough)                                   # erosion pits (honeycomb weathering)
        p = p * (1.0 + 0.012 * mnoise.noise(p * 13.0 + off) * rough)                                   # grit
        z = max(min(p.z, flat_top), flat_bot)
        v.co = Vector((p.x * radii[0], p.y * radii[1], z * radii[2]))
    bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.25, use_axis_x=True, use_axis_y=True, use_axis_z=True)


def band(bm, z_dark, z_pale, role_idx=(1, 0, 2)):
    """Cuts the mesh on two horizontal planes and assigns role_idx = (below z_dark, between, above z_pale): straight, clean colour lines."""
    for z in (z_dark, z_pale):
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, z), plane_no=(0, 0, 1), dist=1e-5)
    for f in bm.faces:
        zc = f.calc_center_median().z
        f.material_index = role_idx[0] if zc < z_dark else (role_idx[2] if zc > z_pale else role_idx[1])


def uv_box(bm, tile=TILE, scale=1.0):
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            c = l.vert.co
            u, v = (c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y)
            l[uv].uv = (u / tile * scale, v / tile * scale)


def boulder(bm, seed, center, radii, rot=0.0, detail=4, flat_bot=-0.5, flat_top=0.9, rough=1.0, ledge_amp=0.05, role_idx=None, bands=True, base_strip=True):
    """Append one rock into bm. Returns list of faces. role_idx = (dark, body, pale) material slots."""
    tmp = bmesh.new(); bmesh.ops.create_icosphere(tmp, subdivisions=detail, radius=1.0)
    displace_rock(tmp, seed, radii, flat_bot=flat_bot, flat_top=flat_top, rough=rough, ledge_amp=ledge_amp)
    c, s = math.cos(rot), math.sin(rot)
    for v in tmp.verts:
        x, y, z = v.co; v.co = Vector((x * c - y * s + center[0], x * s + y * c + center[1], z + center[2]))
    zs = [v.co.z for v in tmp.verts]; lo, hi = min(zs), max(zs); h = hi - lo
    rnd = random.Random(seed * 7 + 1)
    if bands:
        band(tmp, lo + h * rnd.uniform(0.16, 0.26), lo + h * rnd.uniform(0.74, 0.86), role_idx or (1, 0, 2))
    else:
        for f in tmp.faces: f.material_index = (role_idx or (1, 0, 2))[1]
    m = {v: bm.verts.new(v.co) for v in tmp.verts}
    out = []
    for f in tmp.faces:
        try:
            nf = bm.faces.new([m[v] for v in f.verts]); nf.material_index = f.material_index; nf.smooth = True; out.append(nf)
        except ValueError: pass
    tmp.free()
    return out
