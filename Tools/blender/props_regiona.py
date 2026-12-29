"""REGION-A landmarks (salt flat .. dune sea): wind-carved arch the road passes under, hoodoos, a lone wreck, cinder rocks.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_regiona.py   (exports Assets/_Project/Art/Own/RegionA)"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from props_desert import lathe, tube


def _smooth(bm, o, strata=True):
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])


def arch_big():
    """Natural arch: 26 m between piers' centres, ~15 m crown. Piers are wide at the foot; origin on the ground under the middle; the road runs along Y."""
    bm = bmesh.new(); rnd = random.Random(61)
    half, top = 12.5, 13.0
    pts = [(-half - 0.6, 0, -2.0), (-half, 0, 0.0)]; rad = [4.6, 3.6]
    n = 22
    for i in range(n + 1):
        t = math.pi * i / n
        pts.append((-half * math.cos(t) * (1 - 0.04 * math.sin(t)), 0.9 * math.sin(2 * t), 0.5 + top * math.sin(t) ** 0.9))
        rad.append(3.4 - 1.6 * math.sin(t) ** 0.8 + rnd.uniform(-0.12, 0.12))
    pts += [(half, 0, 0.0), (half + 0.6, 0, -2.0)]; rad += [3.6, 4.6]
    rings = tube(bm, pts, rad, seg=14, tip=False, up=(0, 1, 0))
    for v in bm.verts:
        w = 0.35 + 0.35 * math.sin(v.co.z * 0.9 + v.co.x * 0.3)
        v.co += Vector((rnd.uniform(-0.25, 0.25) * w, rnd.uniform(-0.3, 0.3) * w, rnd.uniform(-0.2, 0.2) * w))
    for r in (rings[0], rings[-1]):
        try: bm.faces.new(r)
        except ValueError: pass
    _smooth(bm, None)
    o = C.new_obj("arch", bm, "Sandstone", smooth=True); o.data.materials.append(C.mat("Strata"))
    for pl in o.data.polygons: pl.material_index = 1 if int(max(pl.center.z, 0) / 4.2) % 2 else 0
    return C.join_all("arch")


def hoodoo(seed, height=1.0, lean=0.0):
    prof = [(-1.0, 2.6), (0.0, 2.3), (1.0, 1.9), (2.2, 1.2), (3.4, 0.95), (4.6, 0.85), (5.4, 1.0), (6.0, 1.6), (6.5, 2.0), (7.0, 1.7), (7.5, 0.9), (7.8, 0.3)]
    prof = [(z * height, r) for z, r in prof]
    bm = bmesh.new()
    lathe(bm, prof, 18, noise=0.1, seed=seed, cap_top=True, rib=5, rib_amp=0.12, roles=lambda i: 1 if i % 2 == 0 else 0)
    rnd = random.Random(seed)
    for v in bm.verts:
        t = max(0.0, v.co.z / (7.8 * height)); v.co.x += lean * t * t * 2.0
        v.co += Vector((rnd.uniform(-0.05, 0.05), rnd.uniform(-0.05, 0.05), 0))
    _smooth(bm, None)
    o = C.new_obj("hoodoo", bm, "Sandstone", smooth=True); o.data.materials.append(C.mat("Strata"))
    return C.join_all("hoodoo")


def wreck():
    """A lone rusted truck hull half-sunk in salt, tilted: visible from far on a flat horizon."""
    parts = []
    def bx(c, s, role, rot=(0, 0, 0)): parts.append(C.box("b", role, c, s, bevel=0.06, rot=rot))
    bx((0, 0, 1.5), (2.6, 7.2, 1.2), "Rust"); bx((0, 2.6, 2.7), (2.5, 2.2, 1.6), "Rust"); bx((0, -0.6, 2.4), (2.4, 4.6, 0.12), "Metal")
    for sx in (-1.15, 1.15):
        for y in (-2.4, 0.1, 2.5): parts.append(C.cylinder("w", "Dark", (sx * 1.1, y, 0.85), 0.85, 0.5, axis='X', seg=14, bevel=0.03)) if not (sx > 0 and y == 0.1) else None
    bx((0, -3.7, 2.9), (2.4, 0.15, 2.0), "Metal")
    for i, x in enumerate((-1.1, 0, 1.1)): bx((x, -1.0, 3.3), (0.1, 4.0, 0.1), "Rust")
    o = C.join_all("wreck"); o.rotation_euler = (0.08, 0.14, 0.4); bpy.context.view_layer.update()
    return o


def cinder_rock(seed):
    bm = bmesh.new(); rnd = random.Random(seed); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    for v in bm.verts:
        k = 1 + 0.28 * math.sin(v.co.x * 3.1 + seed) * math.sin(v.co.y * 2.7) + rnd.uniform(-0.08, 0.08)
        v.co = Vector((v.co.x * 1.0 * k, v.co.y * 0.8 * k, v.co.z * 0.6 * k))
    _smooth(bm, None)
    o = C.new_obj("cinder", bm, "Strata", smooth=True)
    return C.join_all("cinder")


A = {"Own_RegionA_Arch_01": arch_big, "Own_RegionA_Hoodoo_01": lambda: hoodoo(11, 1.0, 0.0), "Own_RegionA_Hoodoo_02": lambda: hoodoo(12, 1.5, 0.4),
     "Own_RegionA_Hoodoo_03": lambda: hoodoo(13, 0.7, -0.3), "Own_RegionA_Wreck_01": wreck, "Own_RegionA_Cinder_01": lambda: cinder_rock(5), "Own_RegionA_Cinder_02": lambda: cinder_rock(9)}

if __name__ == "__main__":
    C.run_assets(A, "RegionA")
