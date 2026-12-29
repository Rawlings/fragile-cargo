"""Lane BIOMES (2026-12-16): gate pieces for the transitions between geotopes (Docs/design/BIOMES.md). Stratified sandstone piers, a pier with a cantilevered arch stub (the collapsed-arch gate)
and a fallen, broken lintel. All are fractal-displaced high-res meshes with banded colour roles (hard ledges proud, soft layers recessed), horizontal strata continue round the form.
Origin on the ground under the middle; the road runs along Y between a pair of piers placed on either side.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_biomes.py   (exports Assets/_Project/Art/Own/Biomes)"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from mathutils import noise as mnoise

for k, v in dict(RedRock=(0.55, 0.27, 0.16), RedRockDark=(0.34, 0.16, 0.10), RedRockPale=(0.74, 0.49, 0.32), RedRockCream=(0.80, 0.62, 0.44), RedRockMaroon=(0.36, 0.14, 0.11)).items(): C.PALETTE[k] = v
C.SMOOTH_TYPE = 'OFF'
ROLES = ["RedRock", "RedRockDark", "RedRockPale", "RedRockCream", "RedRockMaroon"]


def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


def n3(p, s): return mnoise.noise(Vector((p[0] + s * 17.3, p[1] + s * 5.1, p[2] + s * 9.7)))


def bands(seed, top):
    r = random.Random(seed); out = []; z = -3.0
    while z < top + 4:
        th = r.choice([0.9, 1.4, 1.9, 2.6, 3.4]) * r.uniform(0.85, 1.15)
        out.append((z, th, (0.0 if r.random() < 0.45 else r.uniform(0.12, 0.42)), r.choices([0, 1, 2, 3, 4], weights=[30, 14, 22, 20, 14])[0])); z += th
    return out


def band_at(bs, z):
    for i, (z0, th, rec, role) in enumerate(bs):
        if z < z0 + th: return z0, th, rec, role
    return bs[-1]


def finish(bm, name, nroles=5):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for r in ROLES[:nroles]: o.data.materials.append(C.mat(r))
    for p in me.polygons: p.use_smooth = True
    return o


def pier(seed, height, rx, ry, lean=0.0, flare=2.2, rings_per_m=2.0, seg=44, broken_top=0.0, smooth=False):
    """Stratified tower: elliptical section whose radius follows the strata (soft layers recessed), fractal-eroded, flared foot, ragged top."""
    bs = bands(seed, height); bm = bmesh.new(); n = int(height * rings_per_m) + 1; grid = []
    cols = []
    for i in range(n + 1):
        z = -3.0 + (height + 3.0) * i / n; z0, th, rec, role = band_at(bs, z)
        if smooth: rec = 0.0
        t = (z - z0) / th; prof = 1.0 - rec * (0.5 - 0.5 * math.cos(math.pi * min(1.0, t * 1.6)) * 0.0) * (1.0 - ss(0.0, 0.3, t) * 0.35)
        foot = 1.0 + flare * math.exp(-max(z, 0.0) / 5.0) * 0.28
        taper = 1.0 - 0.28 * ss(0.5 * height, height, z)
        row = []
        for s in range(seg):
            a = math.tau * s / seg; ca, sa = math.cos(a), math.sin(a)
            nz = n3((ca * 1.2, sa * 1.2, z * 0.22), seed)
            fl = 0.14 * math.sin(a * 5 + seed + z * 0.05) + 0.10 * n3((ca * 4, sa * 4, z * 0.5), seed + 3)   # vertical fluting
            k = prof * foot * taper * (1.0 + (0.12 * nz + 0.5 * fl if smooth else 0.22 * nz + fl))
            lz = z
            if z > height - 2.5 and broken_top > 0: lz -= broken_top * max(0.0, n3((ca * 2, sa * 2, 3.0), seed + 7) + 0.4) * ss(height - 2.5, height, z) * 3.0
            v = bm.verts.new((ca * rx * k + lean * (z / height) ** 2 * 5.0, sa * ry * k, lz))
            row.append((v, role, z))
        grid.append(row)
    for i in range(n):
        for s in range(seg):
            s2 = (s + 1) % seg
            try:
                f = bm.faces.new((grid[i][s][0], grid[i][s2][0], grid[i + 1][s2][0], grid[i + 1][s][0])); f.material_index = grid[i][s][1]
            except ValueError: pass
    try: bm.faces.new([g[0] for g in grid[-1]][::-1]).material_index = 2
    except ValueError: pass
    return bm


def gate_pier_a(): return finish(pier(21, 26.0, 7.5, 6.0, lean=0.4), "gpA")
def gate_pier_b(): return finish(pier(22, 20.0, 6.5, 7.0, lean=-0.5, broken_top=1.0), "gpB")
def rim_block(seed, h, rx, ry, lean):
    """Smooth weathered rock block (no pancake strata): rounded, tapering, gently fluted; replaces the stacked-slab Own_Canyon_Cliff_* on the rim spur."""
    return finish(pier(seed, h, rx, ry, lean=lean, flare=3.0, rings_per_m=1.5, seg=40, smooth=True), "rb%d" % seed)


def pier_stub(): return finish(pier(23, 9.5, 5.0, 4.4, broken_top=1.4), "stub")


def arch_pier():
    """A pier with the cantilevered remains of the arch curving out toward +X (the road side) and snapped off: the gate of the collapsed arch."""
    H = 24.0
    bm = pier(24, H, 7.0, 6.0, lean=0.0)
    r = random.Random(24); bs = bands(24, H)
    pts = []; rad = []
    for i in range(18):
        t = i / 17.0; ang = math.pi * 0.5 * t
        pts.append((6.0 + 11.0 * math.sin(ang), 0.0, H - 4.5 + 5.5 * (1 - math.cos(ang)) * 0.9)); rad.append((3.4 - 1.5 * t, 2.8 - 1.2 * t))
    seg = 22; rows = []
    for i, (p, (rx, ry)) in enumerate(zip(pts, rad)):
        d = (Vector(pts[min(i + 1, 17)]) - Vector(pts[max(i - 1, 0)])).normalized(); u = d.cross(Vector((0, 1, 0))).normalized(); w = d.cross(u).normalized()
        row = []
        for s in range(seg):
            a = math.tau * s / seg; nz = n3((math.cos(a) * 1.5, math.sin(a) * 1.5, i * 0.3), 31)
            off = (u * math.cos(a) * rx + w * math.sin(a) * ry) * (1 + 0.28 * nz) + (d * 1.4 * max(0, nz) if i == 17 else Vector())   # ragged snapped end
            row.append(bm.verts.new(Vector(p) + off))
        rows.append(row)
    for i in range(17):
        for s in range(seg):
            s2 = (s + 1) % seg
            try: f = bm.faces.new((rows[i][s], rows[i][s2], rows[i + 1][s2], rows[i + 1][s])); f.material_index = (2 if (i // 3) % 2 else 0)
            except ValueError: pass
    try: bm.faces.new(rows[-1][::-1]).material_index = 4
    except ValueError: pass
    return finish(bm, "archpier")


def lintel():
    """The fallen arch crown: a 15 m curved beam lying on its side, snapped at both ends, half sunk."""
    bm = bmesh.new(); seg = 24; rows = []; n = 30; r = random.Random(5)
    for i in range(n + 1):
        t = i / n; x = (t - 0.5) * 15.0; zc = 2.0 + 0.9 * math.sin(math.pi * t) + 0.5 * math.sin(t * 7)
        rx, ry = 2.9 - 0.7 * abs(t - 0.5), 2.2 - 0.4 * abs(t - 0.5); row = []
        for s in range(seg):
            a = math.tau * s / seg; nz = n3((math.cos(a) * 1.4, math.sin(a) * 1.4, t * 6), 41)
            k = 1 + 0.25 * nz + 0.08 * math.sin(a * 3 + t * 9); ex = (0.9 * max(0, nz) if i in (0, n) else 0.0)
            row.append(bm.verts.new((x + (ex if i == n else -ex), math.cos(a) * rx * k, zc + math.sin(a) * ry * k)))
        rows.append(row)
    for i in range(n):
        for s in range(seg):
            s2 = (s + 1) % seg
            try: f = bm.faces.new((rows[i][s], rows[i][s2], rows[i + 1][s2], rows[i + 1][s])); f.material_index = (0, 2, 1, 3)[(i // 4 + (1 if s < seg // 2 else 0)) % 4]
            except ValueError: pass
    for row, rev in ((rows[0], True), (rows[-1], False)):
        try: bm.faces.new(row[::-1] if rev else row).material_index = 4
        except ValueError: pass
    return finish(bm, "lintel")


A = {"Own_Biome_RimBlock_A": lambda: C.join_all("rb31") if rim_block(31, 16.0, 11.0, 8.5, 0.6) else None, "Own_Biome_RimBlock_B": lambda: C.join_all("rb32") if rim_block(32, 22.0, 9.0, 10.5, -0.8) else None,
     "Own_Biome_RimBlock_C": lambda: C.join_all("rb33") if rim_block(33, 12.0, 13.0, 9.0, 0.3) else None,
     "Own_Biome_GatePier_A": lambda: C.join_all("gpA") if gate_pier_a() else None, "Own_Biome_GatePier_B": lambda: C.join_all("gpB") if gate_pier_b() else None,
     "Own_Biome_PierStub": lambda: C.join_all("stub") if pier_stub() else None, "Own_Biome_ArchPier": lambda: C.join_all("ap") if arch_pier() else None,
     "Own_Biome_Lintel": lambda: C.join_all("lin") if lintel() else None}

if __name__ == "__main__":
    C.run_assets(A, "Biomes")
