"""Own_Desert_*: level-2 scatter props (sandstone boulders/outcrop, mesa, saguaro, barrel cactus, shrub, tumbleweed, dead tree, skull, ribcage).
Deterministic (seeded). <= 500 tris each, 1-2 material roles. Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_desert.py
Exports Assets/_Project/Art/Own/Desert/*.fbx and contact sheets to Logs/blender/Desert/."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from props_rocks import lump   # chunky chiselled lump (importing is safe: its main is guarded)

# Warm desaturated desert palette (ART_STANDARDS): role -> rgb. The same role names are mapped to shared Unity materials by OwnAssets.
PAL = dict(Sandstone=(0.62, 0.45, 0.30), Strata=(0.48, 0.31, 0.21), Cactus=(0.24, 0.32, 0.19), CactusDark=(0.20, 0.27, 0.17),
           Bone=(0.58, 0.51, 0.40), DeadWood=(0.46, 0.38, 0.30), Scrub=(0.60, 0.50, 0.33), Wood=(0.42, 0.30, 0.19), WoodDark=(0.25, 0.17, 0.11))
for k, v in PAL.items(): C.PALETTE[k] = v


class B:
    """One bmesh per material role, joined at the end."""
    def __init__(self): self.bm = {}; self.flat = set(); self.norecalc = set()   # norecalc: roles holding double-sided cloth/leaf sheets (a normal recalc would flip them at random)
    def get(self, role):
        if role not in self.bm: self.bm[role] = bmesh.new()
        return self.bm[role]
    def finish(self, name):
        for role, bm in self.bm.items():
            bmesh.ops.triangulate(bm, faces=bm.faces[:])
            if role not in self.norecalc: bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            C.new_obj(f"{name}_{role}", bm, role, smooth=role not in self.flat)
        return C.join_all(name)


def lathe(bm, rings, seg, noise=0.0, seed=0, cap_top=True, cap_bot=False, rib=0, rib_amp=0.0, roles=None, yaw=0.0):
    """rings = [(z, r)] bottom to top. Returns nothing; optional per-ring role list uses b.get(...) bm map via `roles`(callable ring_index -> bmesh)."""
    rnd = random.Random(seed); grid = []
    for (z, r) in rings:
        row = []
        for s in range(seg):
            a = yaw + s / seg * math.tau; k = 1 + rnd.uniform(-noise, noise) + rib_amp * math.cos(rib * a)
            row.append(bm.verts.new((math.cos(a) * r * k, math.sin(a) * r * k, z)))
        grid.append(row)
    for i in range(len(rings) - 1):
        for s in range(seg):
            s2 = (s + 1) % seg
            try:
                f = bm.faces.new((grid[i][s], grid[i][s2], grid[i + 1][s2], grid[i + 1][s]))
                if roles: f.material_index = roles(i)
            except ValueError: pass
    if cap_top:
        try: bm.faces.new(grid[-1][::-1])
        except ValueError: pass
    if cap_bot:
        try: bm.faces.new(grid[0])
        except ValueError: pass


def tube(bm, pts, radii, seg=6, tip=True, up=(0, 0, 1)):
    """Tapered tube along pts (Vector list); closes the last ring to a tip point."""
    pts = [Vector(p) for p in pts]; rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        ref = Vector(up) if abs(d.dot(Vector(up))) < 0.95 else Vector((1, 0, 0))
        u = d.cross(ref).normalized(); v = d.cross(u).normalized()
        rings.append([bm.verts.new(p + (u * math.cos(s / seg * math.tau) + v * math.sin(s / seg * math.tau)) * radii[i]) for s in range(seg)])
    for i in range(len(rings) - 1):
        for s in range(seg):
            s2 = (s + 1) % seg
            try: bm.faces.new((rings[i][s], rings[i][s2], rings[i + 1][s2], rings[i + 1][s]))
            except ValueError: pass
    if tip:
        tv = bm.verts.new(pts[-1] + (pts[-1] - pts[-2]).normalized() * radii[-1] * 0.8)
        for s in range(seg):
            try: bm.faces.new((rings[-1][s], rings[-1][(s + 1) % seg], tv))
            except ValueError: pass
    return rings


def strata_rock(parts, bands=5, detail=2, squash=0.0):
    """Chunky lumps from props_rocks, banded into Sandstone / Strata by height (reads as layered sandstone)."""
    def f():
        bm = bmesh.new()
        for p in parts: lump(bm, detail=detail, **p)
        bm.normal_update(); zs = [v.co.z for v in bm.verts]; lo, hi = min(zs), max(zs)
        for fc in bm.faces:
            z = fc.calc_center_median().z; band = int((z - lo) / (hi - lo + 1e-6) * bands)
            fc.material_index = 1 if band % 2 == 1 else 0
        o = C.new_obj("rock", bm, "Sandstone"); o.data.materials.append(C.mat("Strata"))
        for p in o.data.polygons: p.use_smooth = True   # soft shading so rocks sit in the same family as the photoreal terrain
        return C.join_all("rock")
    return f


def boulder_a(): return strata_rock([dict(seed=101, center=(0, 0, 0.55), radii=(0.7, 0.6, 0.6), noise=0.2, flat_top=0.6, flat_bot=-0.5, facet=0.04)], detail=3)()
def boulder_b(): return strata_rock([dict(seed=102, center=(0, 0, 0.5), radii=(0.55, 0.5, 0.75), rot=0.7, noise=0.22, squash_x=0.4),
                                     dict(seed=122, center=(0.55, 0.2, 0.22), radii=(0.38, 0.32, 0.26), noise=0.2)], detail=2)()
def boulder_c(): return strata_rock([dict(seed=103, center=(0, 0, 0.35), radii=(0.95, 0.55, 0.42), rot=0.35, noise=0.2, flat_top=0.55, flat_bot=-0.6)], bands=3, detail=3)()
def outcrop(): return strata_rock([dict(seed=104, center=(0, 0, 1.1), radii=(1.4, 0.9, 1.15), rot=0.3, noise=0.18, flat_top=0.7, flat_bot=-0.6),
                                   dict(seed=124, center=(-1.1, 0.3, 0.55), radii=(0.8, 0.7, 0.6), rot=-0.4, noise=0.22)], bands=6, detail=2)()


def mesa():
    """Butte (~9 m): buried broad foot, short steep talus, fluted vertical cliff with two receding ledges, slightly lean flat top (no stacked-mound look)."""
    prof = [(-0.6, 6.6), (0.4, 6.0), (1.4, 5.3), (2.0, 4.9), (3.2, 4.75), (3.6, 4.5), (3.7, 4.7), (5.4, 4.45), (5.8, 4.2), (5.9, 4.35), (7.9, 4.0), (8.5, 3.6), (8.8, 3.0)]
    bm = bmesh.new()
    lathe(bm, prof, 22, noise=0.05, seed=7, cap_top=True, rib=7, rib_amp=0.07, roles=lambda i: 1 if i in (2, 3, 5, 7, 8) else 0)
    rnd = random.Random(9)
    for v in bm.verts:
        t = max(0.0, (v.co.z - 2.0) / 6.8); v.co.x += 0.7 * t * t; v.co.y += 0.3 * t; v.co.x *= 1.15
        if v.co.z > 8.4: v.co.z += rnd.uniform(-0.12, 0.12)
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    o = C.new_obj("mesa", bm, "Sandstone", smooth=True); o.data.materials.append(C.mat("Strata"))
    return C.join_all("mesa")


def mesa_b():
    """Long low plateau ridge (~14 x 6 m, 5 m tall) with a notch: the horizon silhouette piece."""
    parts = [dict(seed=201, center=(-2.6, 0, 2.2), radii=(3.2, 2.3, 2.3), rot=0.2, noise=0.1, flat_top=0.85, flat_bot=-0.7),
             dict(seed=202, center=(2.4, 0.4, 2.0), radii=(3.0, 2.4, 2.0), rot=-0.15, noise=0.1, flat_top=0.85, flat_bot=-0.7),
             dict(seed=203, center=(0.2, 0.2, 0.9), radii=(3.6, 2.9, 1.0), noise=0.1, flat_top=0.4, flat_bot=-0.6)]
    return strata_rock(parts, bands=7, detail=3)()


def boulder_d(): return strata_rock([dict(seed=105, center=(0, 0, 0.45), radii=(0.8, 0.6, 0.5), rot=0.5, noise=0.2, flat_top=0.5, flat_bot=-0.5),
                                     dict(seed=125, center=(0.95, 0.35, 0.3), radii=(0.5, 0.45, 0.32), noise=0.2),
                                     dict(seed=135, center=(-0.5, -0.8, 0.22), radii=(0.38, 0.3, 0.22), noise=0.22)], bands=4, detail=2)()
def boulder_e(): return strata_rock([dict(seed=106, center=(0, 0, 0.9), radii=(0.45, 0.4, 0.95), rot=0.2, noise=0.18, flat_top=0.4, flat_bot=-0.6),
                                     dict(seed=126, center=(0.3, 0.1, 0.2), radii=(0.7, 0.55, 0.28), noise=0.2)], bands=5, detail=2)()
def boulder_f(): return strata_rock([dict(seed=107, center=(0, 0, 0.22), radii=(1.2, 0.9, 0.24), rot=0.6, noise=0.12, flat_top=0.7, flat_bot=-0.5),
                                     dict(seed=127, center=(0.4, 0.2, 0.5), radii=(0.6, 0.5, 0.28), noise=0.18)], bands=2, detail=3)()


def arch():
    """Natural rock arch (~8 m wide, 5 m tall): one continuous noisy tube swept over a half ellipse, thick piers, slimmer crown, banded sandstone/strata."""
    bm = bmesh.new(); rnd = random.Random(33)
    pts = [(-3.6, 0, -0.8), (-3.6, 0, 0.4)]; rad = [1.3, 1.25]
    n = 12
    for i in range(n + 1):
        t = math.pi * i / n
        pts.append((-3.6 * math.cos(t), 0.15 * math.sin(2 * t), 0.4 + 3.8 * math.sin(t)))
        rad.append(1.2 - 0.5 * math.sin(t) + rnd.uniform(-0.05, 0.05))
    pts += [(3.6, 0, 0.4), (3.6, 0, -0.8)]; rad += [1.25, 1.3]
    rings = tube(bm, pts, rad, seg=9, tip=False, up=(0, 1, 0))
    for v in bm.verts: v.co += Vector((rnd.uniform(-0.1, 0.1), rnd.uniform(-0.1, 0.1), rnd.uniform(-0.08, 0.08)))
    for r in (rings[0], rings[-1]):
        try: bm.faces.new(r)
        except ValueError: pass
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    o = C.new_obj("arch", bm, "Sandstone", smooth=True); o.data.materials.append(C.mat("Strata"))
    for pl in o.data.polygons: pl.material_index = 1 if int(pl.center.z * 1.4) % 2 else 0
    return C.join_all("arch")


def saguaro_b():
    """Tall three-armed saguaro (~6 m)."""
    b = B(); bm = b.get("Cactus")
    lathe(bm, [(0, 0.62), (0.5, 0.55), (2.0, 0.52), (4.2, 0.5), (5.3, 0.46), (5.9, 0.36), (6.2, 0.12)], 10, noise=0.02, seed=4, rib=5, rib_amp=0.07, cap_top=True)
    for (z0, side, hz, rr) in [(2.0, 1, 4.6, 0.32), (3.0, -1, 5.2, 0.3), (1.2, -1, 2.9, 0.24)]:
        pts = [(0.4 * side, 0, z0), (1.05 * side, 0.1, z0 + 0.03), (1.4 * side, 0.1, z0 + 0.5), (1.45 * side, 0.1, hz)]
        tube(bm, pts, [rr, rr, rr * 0.97, rr * 0.86], seg=8)
    return b.finish("saguaro_b")


def agave():
    """Agave rosette: 14 thick curved blades, ~1.1 m."""
    b = B(); bm = b.get("Cactus"); rnd = random.Random(31)
    for i in range(14):
        a = i / 14 * math.tau + rnd.uniform(-0.1, 0.1); lean = 0.3 + 0.9 * (i % 3) / 2.0; L = rnd.uniform(0.8, 1.1)
        o = Vector((math.cos(a), math.sin(a), 0)); p = Vector((0, 0, 0.05)); pts = [tuple(p)]
        for k in range(1, 4):
            ang = lean * (0.35 + 0.12 * k)
            p = p + (o * math.sin(ang) + Vector((0, 0, math.cos(ang)))) * L / 3; pts.append(tuple(p))
        tube(bm, pts, [0.09, 0.085, 0.06, 0.03], seg=3)
    return b.finish("agave")


def grass_tuft():
    """Dry grass tuft ~0.7 m: 14 thin arching blades (3-sided), pale straw."""
    b = B(); bm = b.get("Scrub"); rnd = random.Random(41)
    for i in range(14):
        a = rnd.uniform(0, math.tau); L = rnd.uniform(0.45, 0.85); lean = rnd.uniform(0.15, 0.7); r0 = rnd.uniform(0.0, 0.1)
        o = Vector((math.cos(a), math.sin(a), 0)); p = o * r0; pts = [tuple(p)]
        for k in range(1, 4):
            ang = lean * k / 2.2; p = p + (o * math.sin(ang) + Vector((0, 0, math.cos(ang)))) * L / 3; pts.append(tuple(p))
        tube(bm, pts, [0.03, 0.026, 0.018, 0.008], seg=3)
    return b.finish("tuft")


def grass_clump():
    """Bigger dry-grass clump ~1 m: three tufts' worth of blades spread over 0.8 m."""
    b = B(); bm = b.get("Scrub"); rnd = random.Random(43)
    for i in range(26):
        a = rnd.uniform(0, math.tau); L = rnd.uniform(0.55, 1.1); lean = rnd.uniform(0.1, 0.8); r0 = rnd.uniform(0.0, 0.35)
        o = Vector((math.cos(a), math.sin(a), 0)); p = o * r0; pts = [tuple(p)]
        for k in range(1, 4):
            ang = lean * k / 2.2; p = p + (o * math.sin(ang) + Vector((0, 0, math.cos(ang)))) * L / 3; pts.append(tuple(p))
        tube(bm, pts, [0.026, 0.023, 0.016, 0.007], seg=3)
    return b.finish("clump")


def bonepile():
    """Bleached cattle skull + ribcage + two long bones: one ~2.5 m readable cluster (visible at driving distance)."""
    b = B(); bm = b.get("Bone")
    g = bmesh.new(); bmesh.ops.create_icosphere(g, subdivisions=1, radius=1.0)
    for v in g.verts: v.co = Vector((v.co.x * 0.17, v.co.y * 0.22, v.co.z * 0.13 + 0.13)) + Vector((-0.9, 0.4, 0))
    m = {v: bm.verts.new(v.co) for v in g.verts}
    for f in g.faces: bm.faces.new([m[v] for v in f.verts])
    g.free()
    tube(bm, [(-0.9, 0.55, 0.1), (-0.9, 0.8, 0.08), (-0.9, 0.95, 0.06)], [0.1, 0.075, 0.05], seg=5)
    for sd in (-1, 1):
        tube(bm, [(-0.9 + 0.12 * sd, 0.35, 0.16), (-0.9 + 0.3 * sd, 0.32, 0.2), (-0.9 + 0.5 * sd, 0.4, 0.3), (-0.9 + 0.58 * sd, 0.55, 0.4)], [0.05, 0.045, 0.03, 0.015], seg=5)
    tube(bm, [(0.2, -0.8, 0.05), (0.2, 0.0, 0.06), (0.2, 0.8, 0.05)], [0.045, 0.05, 0.045], seg=5, tip=False)
    for i in range(5):
        y = -0.6 + i * 0.3; sc = 1 - abs(i - 2) * 0.15
        for sd in (-1, 1):
            tube(bm, [(0.2, y, 0.06), (0.2 + 0.18 * sd * sc, y, 0.35 * sc), (0.2 + 0.4 * sd * sc, y + 0.03, 0.4 * sc), (0.2 + 0.55 * sd * sc, y + 0.04, 0.12)], [0.032, 0.03, 0.024, 0.013], seg=4)
    tube(bm, [(1.1, -0.9, 0.05), (1.3, -0.2, 0.05), (1.5, 0.5, 0.05)], [0.06, 0.05, 0.06], seg=5, tip=False)
    tube(bm, [(1.4, -0.7, 0.05), (1.0, 0.0, 0.05), (0.8, 0.9, 0.06)], [0.05, 0.045, 0.05], seg=5, tip=False)
    return b.finish("bonepile")


def saguaro():
    b = B(); bm = b.get("Cactus")
    rings = [(0, 0.5), (0.4, 0.44), (1.6, 0.42), (3.0, 0.4), (3.9, 0.38), (4.4, 0.3), (4.7, 0.12)]
    lathe(bm, rings, 8, noise=0.02, seed=3, rib=4, rib_amp=0.07, cap_top=True)
    for (z0, side, hz, rr) in [(1.7, 1, 3.5, 0.27), (2.5, -1, 4.0, 0.24)]:
        pts = [(0.3 * side, 0, z0), (0.85 * side, 0.0, z0 + 0.02), (1.15 * side, 0.0, z0 + 0.4), (1.2 * side, 0.0, hz)]
        tube(bm, pts, [rr, rr, rr * 0.97, rr * 0.88], seg=7)
    return b.finish("saguaro")


def barrel():
    b = B(); bm = b.get("Cactus")
    rings = [(0, 0.18), (0.12, 0.34), (0.38, 0.42), (0.62, 0.38), (0.8, 0.22), (0.86, 0.08)]
    lathe(bm, rings, 10, noise=0.02, seed=5, rib=10, rib_amp=0.08, cap_top=True)
    return b.finish("barrel")


def shrub():
    """Dry shrub: 14 thin crooked branches fanning from a stub."""
    b = B(); bm = b.get("Scrub"); rnd = random.Random(11)
    for i in range(14):
        a = rnd.uniform(0, math.tau); lean = rnd.uniform(0.35, 1.0); L = rnd.uniform(0.5, 0.85)
        o = Vector((math.cos(a), math.sin(a), 0)); pts = [(0, 0, 0.0)]
        p = Vector((0, 0, 0))
        for k in range(1, 4):
            ang = lean * (0.4 + 0.3 * k) + rnd.uniform(-0.15, 0.15)
            p = p + (o * math.sin(ang) + Vector((0, 0, math.cos(ang)))) * L / 3; pts.append(tuple(p))
        tube(bm, pts, [0.03, 0.025, 0.017, 0.01], seg=3)
    return b.finish("shrub")


def tumbleweed():
    b = B(); bm = b.get("Scrub")
    for (rx, ry) in [(0, 0), (math.pi / 2, 0), (0.8, 1.0), (1.9, 0.6), (0.4, 2.2)]:
        rows = []
        for i in range(8):
            a = i / 8 * math.tau; cx, cz = math.cos(a) * 0.42, math.sin(a) * 0.42; ring = []
            for j in range(3):
                t = j / 3 * math.tau; r = 0.05; p = Vector((cx + math.cos(t) * r * math.cos(a), math.sin(t) * r, cz + math.cos(t) * r * math.sin(a)))
                from mathutils import Euler
                p = Euler((rx, ry, 0)).to_matrix() @ p; ring.append(bm.verts.new(p + Vector((0, 0, 0.0))))
            rows.append(ring)
        for i in range(8):
            for j in range(3):
                try: bm.faces.new((rows[i][j], rows[i][(j + 1) % 3], rows[(i + 1) % 8][(j + 1) % 3], rows[(i + 1) % 8][j]))
                except ValueError: pass
    for v in bm.verts: v.co.z += 0.5
    return b.finish("tumble")


def dead_tree():
    b = B(); bm = b.get("DeadWood")
    tube(bm, [(0, 0, 0), (0.05, 0, 0.8), (-0.05, 0.05, 1.7), (0.1, 0, 2.5), (0.05, -0.05, 3.1)], [0.26, 0.2, 0.15, 0.1, 0.06], seg=6)
    tube(bm, [(0.05, 0, 1.3), (0.6, 0.1, 1.8), (1.1, 0.1, 2.5), (1.4, 0.05, 3.1)], [0.11, 0.08, 0.06, 0.035], seg=5)
    tube(bm, [(0.0, 0, 2.2), (-0.5, 0.2, 2.7), (-0.8, 0.3, 3.4), (-1.0, 0.4, 3.8)], [0.09, 0.07, 0.05, 0.03], seg=5)
    tube(bm, [(0.9, 0.1, 2.2), (1.2, 0.0, 2.2), (1.6, -0.1, 2.5)], [0.05, 0.04, 0.025], seg=4)
    tube(bm, [(0, 0, 0.1), (0.4, -0.3, 0.05), (0.8, -0.5, 0.0)], [0.14, 0.09, 0.05], seg=5)   # surface root
    return b.finish("deadtree")


def skull():
    """Cattle skull with horns, lying flat."""
    b = B(); bm = b.get("Bone"); rnd = random.Random(21)
    g = bmesh.new(); bmesh.ops.create_icosphere(g, subdivisions=1, radius=1.0)
    for v in g.verts: v.co = Vector((v.co.x * 0.17, v.co.y * 0.22, v.co.z * 0.13 + 0.13)) * 1.0
    m = {v: bm.verts.new(v.co) for v in g.verts}
    for f in g.faces: bm.faces.new([m[v] for v in f.verts])
    g.free()
    tube(bm, [(0, 0.15, 0.1), (0, 0.4, 0.08), (0, 0.55, 0.06)], [0.1, 0.075, 0.05], seg=5)   # snout
    for s in (-1, 1):
        tube(bm, [(0.12 * s, -0.05, 0.16), (0.3 * s, -0.08, 0.2), (0.5 * s, 0.0, 0.3), (0.58 * s, 0.15, 0.4)], [0.05, 0.045, 0.03, 0.015], seg=5)
    return b.finish("skull")


def ribs():
    """Ribcage half-buried: spine + 5 arched ribs."""
    b = B(); bm = b.get("Bone")
    tube(bm, [(0, -0.8, 0.05), (0, 0, 0.06), (0, 0.8, 0.05)], [0.04, 0.045, 0.04], seg=5, tip=False)
    for i in range(5):
        y = -0.6 + i * 0.3; sc = 1 - abs(i - 2) * 0.15
        for s in (-1, 1):
            pts = [(0.0, y, 0.06), (0.18 * s * sc, y, 0.35 * sc), (0.4 * s * sc, y + 0.03, 0.4 * sc), (0.55 * s * sc, y + 0.04, 0.12)]
            tube(bm, pts, [0.03, 0.028, 0.022, 0.012], seg=4)
    return b.finish("ribs")


def box(bm, c, size, yaw=0.0, tilt=0.0):
    g = bmesh.new(); bmesh.ops.create_cube(g, size=1.0)
    from mathutils import Euler
    rot = Euler((tilt, 0.0, yaw)).to_matrix()
    m = {}
    for v in g.verts:
        co = rot @ Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(c)
        m[v] = bm.verts.new(co)
    for f in g.faces: bm.faces.new([m[v] for v in f.verts])
    g.free()


WADI_LEG = 3.6   # trestle leg height under the deck; deck top = WADI_LEG + 0.22 above the model origin (the builder relies on this)


def wadi_deck():
    """Decaying plank trestle stub, 7 m wide x 7 m long: sound at y=0 (road end), ragged and broken at y=7 (the gap end). Planks across X, two stringers + legs, broken rail posts."""
    rnd = random.Random(77); b = B(); wd = b.get("Wood"); dk = b.get("WoodDark")
    top = WADI_LEG
    for sx in (-2.4, 0.0, 2.4):                       # stringers; the outer ones end short and splintered
        ln = 7.0 if sx == 0.0 else (6.2 if sx < 0 else 5.4)
        box(dk, (sx, ln / 2, top - 0.1), (0.34, ln, 0.22), tilt=rnd.uniform(-0.01, 0.01))
    for sy in (0.6, 3.4):                              # leg bents (posts + cross-brace)
        for sx in (-2.8, 2.8):
            box(dk, (sx, sy, top / 2 - 0.1), (0.4, 0.4, top), yaw=rnd.uniform(-0.05, 0.05))
        box(dk, (0, sy, top * 0.45), (5.6, 0.18, 0.2), tilt=0.0)
    y = 0.15
    while y < 6.9:
        w = rnd.uniform(0.34, 0.5); gap_zone = y > 4.4
        if gap_zone and rnd.random() < 0.38: y += w + 0.06; continue      # missing planks near the break
        ln = 7.2 - (rnd.uniform(0.0, 3.6) if gap_zone and rnd.random() < 0.5 else 0.0)
        sag = rnd.uniform(0.0, 0.18) if gap_zone else 0.0
        x0 = rnd.uniform(-0.2, 0.2) if ln < 7.0 else 0.0
        box(wd if rnd.random() < 0.7 else dk, (x0 + (7.2 - ln) * rnd.choice((-0.5, 0.5)) * 0.0, y + w / 2, top + 0.11 - sag), (ln, w, 0.14), yaw=rnd.uniform(-0.03, 0.03) if gap_zone else rnd.uniform(-0.008, 0.008), tilt=-sag * 0.3)
        y += w + rnd.uniform(0.02, 0.07)
    for sy, h in ((0.5, 1.1), (2.7, 0.9), (4.6, 0.55)):   # rail posts, increasingly broken
        for sx in (-3.35, 3.35):
            if sy > 4 and sx > 0: continue
            box(dk, (sx, sy, top + 0.2 + h / 2), (0.16, 0.16, h), yaw=rnd.uniform(-0.1, 0.1), tilt=rnd.uniform(-0.12, 0.12) * (sy > 2))
    box(dk, (-3.35, 1.6, top + 0.9), (0.1, 2.4, 0.12), tilt=0.0)
    return b.finish("wadi_deck")


A = {"Own_Desert_Boulder_04": boulder_d, "Own_Desert_Boulder_05": boulder_e, "Own_Desert_Boulder_06": boulder_f, "Own_Desert_Arch_01": arch,
     "Own_Desert_Mesa_02": mesa_b, "Own_Desert_Saguaro_02": saguaro_b, "Own_Desert_Agave_01": agave, "Own_Desert_GrassTuft_01": grass_tuft,
     "Own_Desert_GrassClump_01": grass_clump, "Own_Desert_BonePile_01": bonepile,
     "Own_Desert_Boulder_01": boulder_a, "Own_Desert_Boulder_02": boulder_b, "Own_Desert_Boulder_03": boulder_c, "Own_Desert_Outcrop_01": outcrop,
     "Own_Desert_Mesa_01": mesa, "Own_Desert_Saguaro_01": saguaro, "Own_Desert_BarrelCactus_01": barrel, "Own_Desert_Shrub_01": shrub,
     "Own_Desert_Tumbleweed_01": tumbleweed, "Own_Desert_DeadTree_01": dead_tree, "Own_Desert_Skull_01": skull, "Own_Desert_Ribs_01": ribs, "Own_Desert_WadiDeck_01": wadi_deck}

if __name__ == "__main__":
    C.run_assets(A, "Desert")
