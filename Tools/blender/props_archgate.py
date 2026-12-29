"""Lane BLDGATE (2026-12-16): the badlands -> canyon ARCH GATE set, rebuilt as carved natural rock (replaces the stacked-slab / lathe-column look).
 Own_Biome_GatePier_A/B  flanking sandstone pillars: strata ledges (hard layers proud, soft layers recessed), vertical cracks, 3-lobed section, flared foot with talus, hard caprock overhang.
 Own_Biome_ArchPier      eroded buttress with the cantilever of a collapsed arch built from REAL voussoirs (wedge stones, rounded, jittered, joints shaded dark) springing toward +X (the road), keystone missing.
 Own_Biome_PierStub      the broken second pier with the first two springing voussoirs.
 Own_Biome_Lintel        the fallen crown: five tumbled voussoir blocks half sunk in the road verge.
Material slot order is IDENTICAL to the FBXs they replace (GatePier: RedRock, RedRockDark, RedRockPale; others: + RedRockCream, RedRockMaroon), so scene instances keep working. UVs are world-scale box projections (tile 6 m).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_archgate.py   (exports Assets/_Project/Art/Own/Biomes, sheets to $SHEETS or Logs/blender/Biomes)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, Matrix, Euler, noise as mn

for k, v in dict(RedRock=(0.55, 0.27, 0.16), RedRockDark=(0.34, 0.16, 0.10), RedRockPale=(0.74, 0.49, 0.32), RedRockCream=(0.80, 0.62, 0.44), RedRockMaroon=(0.36, 0.14, 0.11)).items(): C.PALETTE[k] = v
C.SMOOTH_TYPE = 'OFF'
R5 = ["RedRock", "RedRockDark", "RedRockPale", "RedRockCream", "RedRockMaroon"]
R3 = R5[:3]
TILE = 6.0


def fr(p, s, octs=3): return mn.fractal(Vector(p) + Vector((s * 7.3, s * 3.1, s * 1.7)), 1.0, 2.0, octs)
def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


def strata(seed, top):
    """[(z0, thickness, protrusion, role)] : hard layers proud (+), soft layers recessed (-)."""
    r = random.Random(seed); out = []; z = -4.0
    while z < top + 6:
        th = r.choice([0.8, 1.3, 1.9, 2.6]) * r.uniform(0.85, 1.2); hard = r.random() < 0.45
        out.append((z, th, r.uniform(0.03, 0.07) if hard else -r.uniform(0.01, 0.05), r.choices([0, 1, 2], weights=[50, 14, 36])[0])); z += th
    return out


def layer(bs, z):
    for i, (z0, th, pr, role) in enumerate(bs):
        if z < z0 + th:
            t = (z - z0) / th; nxt = bs[min(i + 1, len(bs) - 1)][2]
            return role, pr + (nxt - pr) * ss(0.8, 1.0, t) - 0.03 * ss(0.0, 0.2, 1 - t) * (1 if pr > 0 else 0)
    return bs[-1][3], bs[-1][2]


def pillar(bm, seed, H, rx, ry, root=3.5, top_r=0.62, flare=0.5, lean=0.0, rings_per_m=1.7, seg=44, cap=0.10, ox=0.0):
    """Natural rock pillar into bm; returns nothing. Faces get material_index (0..2) by stratum."""
    bs = strata(seed, H); n = int((H + root) * rings_per_m) + 1; rows = []; roles = []
    gangles = [(random.Random(seed + i).uniform(0, math.tau), random.Random(seed + 40 + i).uniform(0.10, 0.22)) for i in range(5)]   # vertical crack lines
    for i in range(n + 1):
        z = -root + (H + root) * i / n; zz = max(z, 0.0) / H; role, prot = layer(bs, z)
        role = (role + (1 if fr((0.3, 0.3, z * 0.08), seed + 2, 2) > 0.28 else 0)) % 3
        taper = 1.0 - (1.0 - top_r) * zz ** 1.1
        foot = 1.0 + flare * math.exp(-max(z, 0.0) / (0.18 * H + 1.5)) if z >= 0 else (1.0 + flare) * (1.0 + 0.06 * (-z / root))
        capk = 1.0 + cap * ss(0.80, 0.86, zz) * (1.0 - ss(0.95, 1.0, zz))           # hard caprock overhang
        dome = 1.0 if zz < 0.955 else math.sqrt(max(0.0, 1.0 - ((zz - 0.955) / 0.045) ** 2)) * 0.9 + 0.1
        row = []
        for s in range(seg):
            a = math.tau * s / seg; ca, sa = math.cos(a), math.sin(a)
            lobe = 0.15 * math.sin(3 * a + seed + z * 0.03) + 0.09 * math.sin(5 * a + 2 * seed + z * 0.07) + 0.05 * math.sin(2 * a + z * 0.11)
            nz = fr((ca * 1.2, sa * 1.2, z * 0.10), seed, 3); fine = fr((ca * 5.0, sa * 5.0, z * 0.6), seed + 9, 2)
            crack = sum(w * math.exp(-((((a - g + math.pi) % math.tau) - math.pi) / 0.07) ** 2) for g, w in gangles) * ss(-1.0, 3.0, z) * (0.7 + 0.6 * fr((0, 0, z * 0.2), seed + 3, 2))
            pm = 0.15 + 1.5 * max(0.0, 0.5 + 0.7 * fr((ca * 0.9, sa * 0.9, z * 0.06), seed + 11, 2))   # ledges break up around the circumference
            k = taper * foot * capk * dome * (1.0 + prot * pm + lobe + 0.26 * nz + 0.05 * fine - crack)
            zt = z + (0.9 * fr((ca * 2.0, sa * 2.0, 3.0), seed + 5, 2) if zz > 0.93 else 0.0)
            row.append(bm.verts.new((ca * rx * k + lean * zz * zz * 0.12 * H + ox, sa * ry * k, zt)))
        rows.append(row); roles.append(role)
    for i in range(n):
        for s in range(seg):
            try:
                fc = bm.faces.new((rows[i][s], rows[i][(s + 1) % seg], rows[i + 1][(s + 1) % seg], rows[i + 1][s])); fc.material_index = roles[i]; fc.smooth = True
            except ValueError: pass
    try: bm.faces.new(rows[-1][::-1]).material_index = 2
    except ValueError: pass
    try: bm.faces.new(rows[0]).material_index = 0
    except ValueError: pass


def stone(bm, mapfn, seed, dims=(5, 4, 4), roundness=8.0, rough=0.08, role=0, jitter=None):
    """One rounded block from a cube lattice, mapped through mapfn((x,y,z) in [-1,1]) -> Vector, then noise-roughened. Weathered, chunky, never a perfect box."""
    nx, ny, nz = dims; vs = {}; fs = []

    def V(i, j, k):
        key = (i, j, k)
        if key not in vs:
            p = Vector((2 * i / nx - 1, 2 * j / ny - 1, 2 * k / nz - 1)); kk = (abs(p.x) ** roundness + abs(p.y) ** roundness + abs(p.z) ** roundness) ** (1 / roundness)
            q = mapfn(p / kk)
            q = q + Vector((fr((q.x * 0.6, q.y * 0.6, q.z * 0.6), seed, 2), fr((q.x * 0.6 + 9, q.y * 0.6, q.z * 0.6), seed, 2), fr((q.x * 0.6, q.y * 0.6 + 9, q.z * 0.6), seed, 2))) * rough * 3.0
            if jitter: q = jitter @ q
            vs[key] = bm.verts.new(q)
        return vs[key]
    new = []
    for (a, b, na, nb, fixed, fv) in ((1, 2, ny, nz, 0, 0), (1, 2, ny, nz, 0, nx), (0, 2, nx, nz, 1, 0), (0, 2, nx, nz, 1, ny), (0, 1, nx, ny, 2, 0), (0, 1, nx, ny, 2, nz)):
        for i in range(na):
            for j in range(nb):
                def P(di, dj):
                    c = [0, 0, 0]; c[fixed] = fv; c[a] = i + di; c[b] = j + dj; return V(*c)
                new.append(bm.faces.new((P(0, 0), P(1, 0), P(1, 1), P(0, 1))))
    for f in new: f.material_index = role; f.smooth = False
    return new


def voussoirs(bm, seed, xc, zc, r0, r1, width, a_from, a_to, count, roles_cycle=(0, 2, 0, 3, 2, 4), gap=0.012, snap=True):
    """Arch ring stones from angle a_from (deg, 180 = springing at the pier) down to a_to; irregular settling jitter; soffit faces shaded dark (joint soot)."""
    rnd = random.Random(seed); da = (a_from - a_to) / count
    for i in range(count):
        a0 = math.radians(a_from - da * i); a1 = math.radians(a_from - da * (i + 1)); am = (a0 + a1) / 2; ha = (a0 - a1) / 2 * (1 - gap)
        rr0 = r0 + rnd.uniform(-0.04, 0.04); rr1 = r1 + rnd.uniform(-0.05, 0.05) + (0.35 if i % 2 else 0.0)   # alternating stone depth: stones proud / flush
        w = width * rnd.uniform(0.92, 1.05)

        def mp(p, am=am, ha=ha, rr0=rr0, rr1=rr1, w=w):
            a = am + p.x * ha; r = (rr0 + rr1) / 2 + p.y * (rr1 - rr0) / 2
            return Vector((xc + r * math.cos(a), p.z * w / 2, zc + r * math.sin(a)))
        jit = Matrix.Translation((0, 0, 0))
        if snap and i >= count - 2:   # the last stones are tilted/slipped
            c = Vector((xc + (r0 + r1) / 2 * math.cos(am), 0, zc + (r0 + r1) / 2 * math.sin(am)))
            jit = Matrix.Translation(c) @ Euler((rnd.uniform(-0.06, 0.06), rnd.uniform(-0.12, 0.05), rnd.uniform(-0.05, 0.05))).to_matrix().to_4x4() @ Matrix.Translation(-c)
        fs = stone(bm, mp, seed * 31 + i, dims=(2, 2, 3), roundness=40.0, rough=0.012, role=roles_cycle[i % len(roles_cycle)], jitter=jit)
        for f in fs:   # soffit / underside soot
            if f.calc_center_median().z < zc + (r0 + r1) / 2 * math.sin(am) and (f.calc_center_median() - Vector((xc, f.calc_center_median().y, zc))).length < (r0 + r1) / 2 - 0.2:
                f.material_index = 1


def finish(name, bm, roles, tile=TILE):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.normal_update()
    me = bpy.data.meshes.new(name); uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        n = f.normal; ax = max(range(3), key=lambda a: abs(n[a]))
        for l in f.loops:
            q = l.vert.co; u, v = ((q.y, q.z) if ax == 0 else (q.x, q.z) if ax == 1 else (q.x, q.y)); l[uv].uv = (u / tile, v / tile)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for r in roles: o.data.materials.append(C.mat(r))
    return o   # pillar faces are smooth; voussoir/ashlar faces stay flat so the blocks read as cut stone



def gate_pier(seed, H, rx, ry, lean, name):
    bm = bmesh.new(); pillar(bm, seed, H, rx, ry, lean=lean, cap=0.12, flare=0.3, top_r=0.7); return finish(name, bm, R3)


def arch_pier():
    bm = bmesh.new(); H = 24.0; pillar(bm, 24, H, 5.8, 5.6, flare=0.3, lean=0.0, cap=0.0, top_r=0.8)
    voussoirs(bm, 24, xc=16.2, zc=14.0, r0=10.6, r1=14.2, width=6.0, a_from=181, a_to=93, count=9)
    # corbel / springing block bedded into the pier face
    stone(bm, lambda p: Vector((5.2 + p.x * 2.6, p.z * 3.2, 12.4 + p.y * 1.8)), 77, dims=(2, 2, 2), roundness=40.0, role=2, rough=0.015)
    return finish("archpier", bm, R5)


def pier_stub():
    bm = bmesh.new(); H = 11.0; pillar(bm, 23, H, 4.6, 4.2, flare=0.5, cap=0.0, top_r=0.75)
    voussoirs(bm, 23, xc=11.5, zc=6.0, r0=7.2, r1=10.4, width=5.2, a_from=181, a_to=146, count=3, snap=True)
    return finish("stub", bm, R5)


def lintel():
    """Fallen arch crown: five stones tumbled along the road verge, each half sunk, rotated like they fell."""
    bm = bmesh.new(); rnd = random.Random(5); x = -6.4
    for i in range(5):
        L = rnd.uniform(2.9, 3.6); wd = rnd.uniform(3.8, 4.8); hh = rnd.uniform(2.2, 2.8)
        rot = Euler((rnd.uniform(-0.35, 0.35), rnd.uniform(-0.3, 0.3), rnd.uniform(-0.5, 0.5))).to_matrix().to_4x4()
        jit = Matrix.Translation((x + L / 2, rnd.uniform(-0.9, 0.9), 1.0 + (0.6 if i == 2 else 0.0))) @ rot
        stone(bm, lambda p, L=L, wd=wd, hh=hh: Vector((p.x * L / 2 * (1.0 - 0.1 * p.y), p.z * wd / 2, p.y * hh / 2)), 100 + i, dims=(2, 2, 3), roundness=40.0, rough=0.02, role=(0, 2, 3, 0, 4)[i], jitter=jit)
        x += L + rnd.uniform(0.15, 0.7)
    return finish("lin", bm, R5)


A = {"Own_Biome_GatePier_A": lambda: gate_pier(21, 26.0, 6.4, 5.4, 0.5, "gpA"), "Own_Biome_GatePier_B": lambda: gate_pier(22, 20.0, 5.8, 6.0, -0.6, "gpB"),
     "Own_Biome_ArchPier": arch_pier, "Own_Biome_PierStub": pier_stub, "Own_Biome_Lintel": lintel}

if __name__ == "__main__":
    only = os.environ.get("ONLY"); sheets = os.environ.get("SHEETS") or f"{C.root()}/Logs/blender/Biomes"; res = int(os.environ.get("RES", "260"))
    for name, fn in A.items():
        if only and only not in name: continue
        C.reset(); o = fn(); o.name = name; bpy.context.view_layer.objects.active = o; C.ground(o); r = C.report(o)
        C.export_fbx(f"{C.root()}/Assets/_Project/Art/Own/Biomes/{name}.fbx")
        d = max(r["size_m"]) * 1.9 + 0.5; C.render_sheet(f"{sheets}/{name}_after.png", res=res, target=(0, 0, r["size_m"][2] / 2), dist=d)
        print("ASSET", json.dumps(r))
