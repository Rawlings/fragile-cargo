"""REVEAL4: sandstone dressing for the slot canyon and the canyon vista (Own_Reveal_*).
 - RimLedge_01..03: stratified caprock slabs (4-6 recessed/overhanging bands, 3 roles) that crown the vista rim and the slot crests, ~12-18 m long, ~5-7 m tall, ~3k tris, smooth normals, flat base sunk by the caller.
 - Talus_01..02: wedge-shaped scree fans (rockgen boulders heaped against a wall), ~10 m x 6 m, 3-4 m high.
 - Spire_01..02: slim layered hoodoos (8-12 m) with a wide caprock hat, for the canyon floor / mesa foot.
Roles: RedRock, RedRockPale, RedRockDark (same names as props_canyonwall so Unity maps the existing strata materials).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_reveal.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import rockgen
import bpy, bmesh
from mathutils import Vector, noise as mnoise

for k, v in dict(RedRock=(0.55, 0.27, 0.16), RedRockDark=(0.34, 0.16, 0.10), RedRockPale=(0.74, 0.49, 0.32)).items(): C.PALETTE[k] = v
C.SMOOTH_TYPE = 'OFF'
ROLES = ["RedRock", "RedRockPale", "RedRockDark"]


def _parts():
    bms = {}
    def get(role):
        if role not in bms: bms[role] = bmesh.new()
        return bms[role]
    def finish(name):
        for role, bm in bms.items():
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            C.new_obj(f"{name}_{role}", bm, role, smooth=True)
        return C.join_all(name)
    return get, finish


def _skin(get, seed, a, b, H, rings, bands, hat=1.0, taper=0.0, ns=72, p=3.0, jag=1.0):
    """Layered solid: rings of a super-ellipse whose radius steps in/out per strata band (soft = recessed, hard = proud), noise-eroded; capped top and bottom."""
    rnd = random.Random(seed); off = Vector((rnd.uniform(0, 80), rnd.uniform(0, 80), rnd.uniform(0, 80)))
    nb = len(bands); rows = []
    for k in range(rings + 1):
        t = k / rings; z = t * H
        bi = min(int(t * nb), nb - 1); bt = t * nb - bi
        rec = bands[bi][0]                                      # radial factor of this band
        edge = 1.0 - 0.10 * math.exp(-((bt - 0.5) * 6.0) ** 2) * 0 - 0.05 * (1 - math.sin(bt * math.pi)) # chamfer at band joints
        cap = 1.0 + (0.16 * hat if t > 1 - 1.0 / nb else 0.0)   # overhanging caprock
        row = []
        for i in range(ns):
            th = i / ns * math.tau; c, s = math.cos(th), math.sin(th)
            e = (abs(c) ** p + abs(s) ** p) ** (-1.0 / p)       # super-ellipse radius
            q = Vector((c * 1.3 + off.x, s * 1.3 + off.y, z * 0.35 + off.z))
            n = mnoise.fractal(q, 1.0, 2.0, 3) * 0.16 * jag + 0.04 * mnoise.noise(q * 4.0 + off)
            r = (rec * edge * cap * (1 - taper * t) + n) * e
            row.append(Vector((c * r * a, s * r * b, z)))
        rows.append((row, bi))
    for k in range(rings):
        (r0, b0), (r1, b1) = rows[k], rows[k + 1]
        bm = get(bands[b0][1])
        v0 = [bm.verts.new(p_) for p_ in r0]; v1 = [bm.verts.new(p_) for p_ in r1]
        for i in range(ns):
            j = (i + 1) % ns
            try: bm.faces.new([v0[i], v0[j], v1[j], v1[i]])
            except ValueError: pass
    # caps
    top, bot = rows[-1][0], rows[0][0]
    bm = get(bands[-1][1]); ctr = bm.verts.new(Vector((0, 0, H * (1.0 + 0.03))))
    tv = [bm.verts.new(p_) for p_ in top]
    for i in range(ns):
        try: bm.faces.new([tv[i], tv[(i + 1) % ns], ctr])
        except ValueError: pass
    bm = get(bands[0][1]); cb = bm.verts.new(Vector((0, 0, 0)))
    bv = [bm.verts.new(p_) for p_ in bot]
    for i in range(ns):
        try: bm.faces.new([bv[(i + 1) % ns], bv[i], cb])
        except ValueError: pass


def rim_ledge(seed):
    def f():
        get, finish = _parts(); rnd = random.Random(seed)
        nb = 5 + seed % 2; bands = []
        for i in range(nb):
            bands.append((rnd.uniform(0.84, 1.0) if i % 2 else rnd.uniform(0.94, 1.04), ROLES[(i * 2 + seed) % 3]))
        bands[-1] = (1.04, "RedRockDark")
        _skin(get, seed, a=8.0 + seed, b=3.2 + 0.4 * (seed % 3), H=5.6 + 0.8 * (seed % 3), rings=44, bands=bands, hat=1.0, taper=0.12, ns=84, p=3.4)
        return finish(f"rimledge{seed}")
    return f


def spire(seed):
    def f():
        get, finish = _parts(); rnd = random.Random(seed)
        bands = [(0.78 + 0.1 * rnd.random(), ROLES[(i + seed) % 3]) for i in range(7)]
        bands[1] = (1.0, bands[1][1]); bands[-2] = (0.55, "RedRockPale"); bands[-1] = (1.25, "RedRockDark")
        _skin(get, seed + 40, a=2.4 + 0.5 * seed, b=2.1 + 0.4 * seed, H=9.5 + 2.2 * seed, rings=60, bands=bands, hat=1.4, taper=0.18, ns=56, p=2.2, jag=0.8)
        return finish(f"spire{seed}")
    return f


def talus(seed):
    def f():
        get, finish = _parts(); rnd = random.Random(seed * 31 + 5)
        bm = bmesh.new(); nrock = 26 + seed * 4
        for i in range(nrock):
            u = rnd.random(); lateral = (rnd.random() - 0.5) * 11.0
            depth = u * 5.5                              # 0 = against the wall (back, +Y), grows outward (-Y)
            hgt = max(0.0, 3.4 * (1 - u) ** 1.2 - 0.25) * (0.6 + 0.4 * (1 - abs(lateral) / 5.5))
            rr = rnd.uniform(0.45, 1.25) * (1.2 - 0.5 * u)
            rockgen.rock(bm, seed * 100 + i, (lateral, -depth, hgt * 0.7 + rr * 0.4), (rr * 1.15, rr, rr * 0.8), rot=rnd.uniform(0, 6.28), detail=3, flat_bot=-0.5, flat_top=0.8)
        for fc in bm.faces: fc.material_index = 0
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        o = C.new_obj(f"talus{seed}", bm, "RedRock", smooth=True)
        # a few pale boulders mixed in on the heap
        bm2 = bmesh.new()
        for i in range(5):
            rr = rnd.uniform(0.7, 1.3); rockgen.rock(bm2, seed * 17 + i, ((rnd.random() - 0.5) * 8, -rnd.random() * 3.5, rr * 0.5), (rr * 1.2, rr, rr * 0.9), rot=rnd.uniform(0, 6.28), detail=3)
        C.new_obj(f"talusP{seed}", bm2, "RedRockPale", smooth=True)
        return C.join_all(f"talus{seed}x")
    return f


A = {}
for i in range(3): A[f"Own_Reveal_RimLedge_0{i + 1}"] = rim_ledge(i + 1)
for i in range(2): A[f"Own_Reveal_Talus_0{i + 1}"] = talus(i + 1)
for i in range(2): A[f"Own_Reveal_Spire_0{i + 1}"] = spire(i + 1)

if __name__ == "__main__":
    C.run_assets(A, "Reveal")
