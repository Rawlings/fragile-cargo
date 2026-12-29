"""Own_Canyon_*: the red-rock canyon kit (lane CANYON, 2026-12-15): strata cliff modules with overhangs, a big natural arch that spans the road, hoodoos, fallen boulders,
a loose-boulder for the rockfall beat. Roles: RedRock (body), RedRockDark (shadow bands), RedRockPale (sun-bleached bands). Seeded, <= ~1500 tris each.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_canyon.py   (exports Assets/_Project/Art/Own/Canyon/*.fbx, sheets to Logs/blender/Canyon/)
Cliff modules: width along X, depth along +Y, FRONT FACE toward -Y; the back is buried in the terrain wall. Origin = ground under the middle of the front foot."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from props_rocks import lump
from rockgen import rock
import rockreal
from mathutils import noise as mnoise

for k, v in dict(RedRock=(0.55, 0.27, 0.16), RedRockDark=(0.34, 0.16, 0.10), RedRockPale=(0.74, 0.49, 0.32), BoulderRed=(0.60, 0.33, 0.22), BoulderDark=(0.45, 0.24, 0.17), BoulderPale=(0.72, 0.50, 0.36)).items(): C.PALETTE[k] = v
C.SMOOTH_TYPE = 'OFF'
ROLES = ["RedRock", "RedRockDark", "RedRockPale"]
ROCK_ROLES = ["BoulderRed", "BoulderDark", "BoulderPale"]   # ROCKREAL: photoscan sandstone (Poly Haven rock_boulder_cracked) roles


def layer(bm, cx, cy, z0, z1, hx, hy, rnd, role_i, jit=0.5, seg=14, bulge=0.0, tilt=0.0):
    """One sedimentary layer: a rounded-rectangle prism, vertex-jittered, with 3 vertical rings so the face erodes unevenly. Faces get material_index = role_i."""
    rings = [z0, z0 + (z1 - z0) * 0.35, z0 + (z1 - z0) * 0.7, z1]
    grid = []
    for ri, z in enumerate(rings):
        row = []
        mid = math.sin(ri / (len(rings) - 1) * math.pi) * bulge
        for s in range(seg):
            a = s / seg * math.tau
            # superellipse: squarish plan
            ca, sa = math.cos(a), math.sin(a)
            x = math.copysign(abs(ca) ** 0.45, ca) * (hx + mid); y = math.copysign(abs(sa) ** 0.45, sa) * (hy + mid)
            k = 1 + rnd.uniform(-jit, jit) * 0.12
            row.append(bm.verts.new((cx + x * k + rnd.uniform(-jit, jit) * 0.25 + tilt * (z - z0), cy + y * k + rnd.uniform(-jit, jit) * 0.25, z)))
        grid.append(row)
    for i in range(len(rings) - 1):
        for s in range(seg):
            s2 = (s + 1) % seg
            try:
                f = bm.faces.new((grid[i][s], grid[i][s2], grid[i + 1][s2], grid[i + 1][s])); f.material_index = role_i
            except ValueError: pass
    for row, flip in ((grid[-1], True), (grid[0], False)):
        try:
            f = bm.faces.new(row[::-1] if flip else row); f.material_index = role_i
        except ValueError: pass


def erode(bm, seed, amp=0.32, tri_target=5200, strata=True, bands=True, gap=0.9, pat=None, fine_amp=0.0, crack_amp=0.0, ledge_k=1.3, edge_amp=0.0):
    """NATURAL2: turn the faceted blockout into weathered rock. Subdivide to ~tri_target triangles, then displace along the normals with fractal noise + horizontal strata
    ledges (hard bands stand proud, soft bands are undercut) + fine crumble, and re-band the materials by height so colour strata are thin and irregular. Silhouette stays within ~amp of the blockout."""
    off = Vector((seed * 13.7, seed * 7.3, seed * 3.1))
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    while len(bm.faces) * 4 <= tri_target * 0.9:
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.3, use_axis_x=True, use_axis_y=True, use_axis_z=True)   # relax the faceted blockout jitter before sculpting
    for _ in range(2):   # second level only where faces are still big: keeps the budget near tri_target
        if len(bm.faces) * 2.2 > tri_target: break
        mean = sum(f.calc_area() for f in bm.faces) / len(bm.faces)
        ed = list({e for f in bm.faces if f.calc_area() > mean * 1.1 for e in f.edges})
        bmesh.ops.subdivide_edges(bm, edges=ed, cuts=1, use_grid_fill=True); bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.normal_update()
    new = {}
    for v in bm.verts:
        p = v.co; n = v.normal
        big = mnoise.fractal(p * 0.28 + off, 1.0, 2.0, 4)
        mid = mnoise.fractal(p * 0.5 + off, 1.0, 2.0, 2)
        fine = mnoise.noise(p * 3.1 + off)
        band = 0.5 + 0.5 * math.sin(p.z * 2.1 + 2.4 * mnoise.noise(Vector((p.x, p.y, 0.0)) * 0.18 + off))
        ledge = -0.55 * (1.0 - band) ** 2 if strata else 0.0     # soft bands recess, hard bands stay proud
        d = amp * (big * 1.2 + mid * 0.6) + ledge * amp * ledge_k + fine * fine_amp
        if crack_amp:   # DESERTVIS: thin ridged-noise cracks (joints) cut into the face, deeper on the soft bands; plus crumble at 2 finer scales
            r1 = 1.0 - abs(mnoise.fractal(p * 0.9 + off, 1.0, 2.0, 3)) * 2.2
            crack = max(0.0, r1 - 0.72) / 0.28
            d -= crack_amp * crack ** 1.5 * (0.6 + 0.8 * (1.0 - band))
            d += fine_amp * 0.5 * mnoise.noise(p * 7.3 + off) + fine_amp * 0.25 * mnoise.noise(p * 15.0 + off)
        if edge_amp:   # rounded-off weathered edges: soft bands erode back more along vertical streaks (rain runnels)
            d -= edge_amp * max(0.0, mnoise.noise(Vector((p.x * 2.6 + p.y * 2.6, 0.0, p.z * 0.35)) + off)) * (1.0 - band)
        new[v.index] = n * d
    for v in bm.verts: v.co += new[v.index]
    bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)   # relax after sculpting: smooth normals, no facet banding
    bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    for f in bm.faces: f.smooth = True
    if bands:   # ROCKREAL: colour strata as STRAIGHT horizontal cuts (bisect), never per-face noise (that made zig-zag staircase edges)
        zs = [v.co.z for v in bm.verts]; lo, hi = min(zs), max(zs); pat = pat or [0, 0, 1, 0, 2, 0, 0, 1, 2, 0]
        zc = lo + gap * 0.5; levels = []
        while zc < hi - 0.3: levels.append(zc); zc += gap + 0.55 * gap * abs(mnoise.noise(Vector((zc * 0.7, seed * 0.37, 0.0))))
        for z in levels: bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, z), plane_no=(0, 0, 1), dist=1e-5)
        for f in bm.faces:
            k = sum(1 for z in levels if f.calc_center_median().z > z); f.material_index = pat[k % 10]
    else:
        for f in bm.faces: f.material_index = 0


def finish(bm, name, weather=True, smooth=None, bands=True, roles=None, tri=5200, amp=0.32, gap=0.9, pat=None, **ek):
    if weather: erode(bm, sum(map(ord, name)) % 97 + len(bm.verts) % 13, bands=bands, tri_target=tri, amp=amp, gap=gap, pat=pat, **ek)
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # box-projected UVs, 3.5 m per texture tile (world-scale rock grain on every face; the Own materials carry the sandstone grain)
    uv = bm.loops.layers.uv.new("UVMap"); TILE = 3.4 if roles is ROCK_ROLES else 3.5
    for f in bm.faces:
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            c = l.vert.co
            l[uv].uv = ((c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y))
            l[uv].uv = (l[uv].uv[0] / TILE, l[uv].uv[1] / TILE)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for r in (roles or ROLES): me.materials.append(C.mat(r))
    for p in me.polygons: p.use_smooth = weather if smooth is None else smooth
    return o


def cliff(seed, w, d, layers, notch=False):
    """layers = [(height, recess_m, role)] bottom to top; recess pushes that layer's FRONT back (soft layers erode, hard ones overhang negative recess)."""
    rnd = random.Random(seed); bm = bmesh.new(); z = -1.5; front = -d * 0.0
    for i, (h, rec, role) in enumerate(layers):
        hy = d * 0.5 - rec * 0.5; cy = d * 0.5 + rec * 0.5   # front plane at y = rec (recess), back at d
        # two or three side-by-side blocks per layer so the face has vertical joints
        n = 2 if w < 16 else 3; bw = w / n
        for b in range(n):
            if notch and i in (2, 3) and b == 1: continue    # a notch/alcove in the middle
            layer(bm, -w / 2 + bw * (b + 0.5), cy + rnd.uniform(-0.5, 0.5), z, z + h + 0.25, bw * 0.5 + 0.35, hy + rnd.uniform(-0.3, 0.3), rnd, role, jit=0.7, seg=12)
        z += h
    return finish(bm, "cliff")


def cliff_a(): return cliff(11, 18, 12, [(3.2, 0.0, 1), (2.6, 1.2, 0), (2.2, -0.8, 2), (3.0, 1.4, 0), (1.6, 2.2, 1), (3.4, 0.4, 2), (2.0, -1.2, 0), (2.4, 1.0, 1)])
def cliff_b(): return cliff(23, 14, 10, [(2.8, 0.0, 0), (2.2, 1.4, 1), (2.8, -0.6, 2), (2.0, 1.8, 0), (3.6, 0.8, 1)], notch=True)
def cliff_c(): return cliff(37, 22, 12, [(2.4, 0.0, 1), (3.4, 0.8, 0), (1.8, 2.4, 1), (3.6, -1.0, 2), (1.6, 1.6, 0), (3.0, 0.2, 2), (2.2, 1.8, 1), (2.8, 0.0, 0)])


def arch_big():
    """Natural bridge ~30 m between pier centres, crown ~12 m above the road: a lumpy slab-section sweep (wider than tall), fat flared piers, jittered facets, strata bands by HEIGHT (not by ring)."""
    rnd = random.Random(61); bm = bmesh.new(); seg = 20
    span = 15.0; ht = 12.5
    pts, rad = [], []
    pts.append((-span - 1.0, 0, -2.5)); rad.append(4.3)
    pts.append((-span, 0, 1.0)); rad.append(3.7)
    n = 40
    for i in range(n + 1):
        t = math.pi * i / n
        pts.append((-span * math.cos(t), 0.9 * math.sin(2 * t) + 0.4 * math.sin(5 * t), 1.0 + (ht - 1.0) * math.sin(t)))
        rad.append(3.3 - 1.5 * math.sin(t) + rnd.uniform(-0.25, 0.25))
    pts.append((span, 0, 1.0)); rad.append(3.7)
    pts.append((span + 1.0, 0, -2.5)); rad.append(4.3)
    rings = []
    for i, p in enumerate(pts):
        p = Vector(p); d = (Vector(pts[min(i + 1, len(pts) - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        ref = Vector((0, 1, 0)); u = d.cross(ref).normalized(); v = d.cross(u).normalized()
        row = []
        for s in range(seg):
            a = s / seg * math.tau + (0.12 if i % 2 else 0.0)
            k = 1 + rnd.uniform(-0.2, 0.2)
            row.append(bm.verts.new(p + (u * math.cos(a) * 1.55 + v * math.sin(a) * 0.95) * rad[i] * k))
        rings.append(row)
    for i in range(len(rings) - 1):
        for s in range(seg):
            s2 = (s + 1) % seg
            try: bm.faces.new((rings[i][s], rings[i][s2], rings[i + 1][s2], rings[i + 1][s]))
            except ValueError: pass
    for r in (rings[0], rings[-1]):
        try: bm.faces.new(r)
        except ValueError: pass
    # DESERTVIS: same sweep/footprint, but carved: RedRock roles (the cliffs' world-Y strata shader, so the arch matches the walls), ~14k tris, thin hard ledges every ~1.1 m, joints/cracks, crumble
    o = finish(bm, "arch", bands=True, roles=ROLES, tri=14000, amp=0.5, gap=1.15, pat=[0, 0, 1, 0, 2, 0, 0, 1, 2, 0], fine_amp=0.09, crack_amp=0.35, ledge_k=1.6, edge_amp=0.35)
    return o


def hoodoo(seed, h, r, caps=2):
    """Slender stacked spire: tapering shaft of banded layers with a wide caprock (mushroom) on top."""
    rnd = random.Random(seed); bm = bmesh.new(); z = -1.0; n = 5 + caps
    for i in range(n):
        t = i / (n - 1)
        lh = h / n; rr = r * (1.15 - 0.55 * math.sin(t * math.pi * 0.9) * 0.8 + (0.0 if i < n - 1 else 0.0)) * rnd.uniform(0.85, 1.1)
        if i == n - 1: rr = r * 1.55; lh = h / n * 1.25      # caprock
        layer(bm, rnd.uniform(-0.15, 0.15) * t, rnd.uniform(-0.15, 0.15) * t, z, z + lh + 0.2, rr, rr * rnd.uniform(0.85, 1.0), rnd, [1, 0, 2, 0, 1, 2, 0][i % 7] if i < n - 1 else 1, jit=0.6, seg=10)
        z += lh
    return finish(bm, "hoodoo")


def hoodoo_a(): return hoodoo(5, 9.0, 1.35)
def hoodoo_b(): return hoodoo(8, 6.5, 1.0)
def hoodoo_c(): return hoodoo(13, 12.5, 1.6, caps=3)


def boulder(seed, r, flat=0.6, detail=4):
    """ROCKREAL: one continuous displaced sandstone rock (was a per-face-banded blob: zig-zag camo patches). Origin = ground; base sunk ~12 % into it. Bands = straight cuts."""
    bm = bmesh.new()
    rockreal.boulder(bm, seed, center=(0, 0, r * 0.52), radii=(r * 1.15, r * 0.95, r * 0.85), rot=seed * 0.37, detail=detail, flat_bot=-(0.45 + flat * 0.2), flat_top=0.9, role_idx=(1, 0, 2))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.normal_update()
    rockreal.uv_box(bm)
    me = bpy.data.meshes.new("boulder"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("boulder", me); bpy.context.collection.objects.link(o)
    for r_ in ROCK_ROLES: me.materials.append(C.mat(r_))
    for p in me.polygons: p.use_smooth = True
    return o


def boulder_l(): return boulder(201, 2.4, detail=5)
def boulder_m(): return boulder(202, 1.5, detail=4)
def boulder_loose(): return boulder(203, 0.95, flat=0.45, detail=4)      # the rolling rockfall boulder (roughly spherical, ~1.8 m)


def slot_buttress():
    """Leaning wall slab (a fin of rock), 3 m thick x 12 m wide x 9 m tall: frames side slot canyon mouths."""
    rnd = random.Random(71); bm = bmesh.new(); z = -1.0
    for i, (h, role) in enumerate([(2.4, 1), (2.0, 0), (1.8, 2), (2.2, 0), (1.4, 1)]):
        layer(bm, 0, 0, z, z + h + 0.2, 6.0 - i * 0.35, 1.7 - i * 0.12, rnd, role, jit=0.6, seg=12, tilt=0.07)
        z += h
    return finish(bm, "buttress")


A = {"Own_Canyon_Cliff_A": cliff_a, "Own_Canyon_Cliff_B": cliff_b, "Own_Canyon_Cliff_C": cliff_c, "Own_Canyon_Arch_Big": arch_big,
     "Own_Canyon_Hoodoo_A": hoodoo_a, "Own_Canyon_Hoodoo_B": hoodoo_b, "Own_Canyon_Hoodoo_C": hoodoo_c,
     "Own_Canyon_Boulder_L": boulder_l, "Own_Canyon_Boulder_M": boulder_m, "Own_Canyon_Boulder_Loose": boulder_loose, "Own_Canyon_Buttress": slot_buttress}

if __name__ == "__main__":
    only = os.environ.get("FC_ONLY")
    C.run_assets({k: v for k, v in A.items() if not only or k in only.split(",")}, "Canyon")
