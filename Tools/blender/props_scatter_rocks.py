"""NATURAL2: smooth, eroded sandstone for the desert scatter rocks (same names, size classes and pivots as props_desert.py; only boulders/outcrop/mesas/arch are re-exported,
cacti etc. are NOT touched). Takes each props_desert builder, subdivides, relaxes and erodes it (fractal displacement along normals + soft strata ledges), smooth normals, ~1-2.5k tris.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_scatter_rocks.py"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, noise as mnoise
import props_desert as D

C.SMOOTH_TYPE = 'OFF'
NAMES = ["Own_Desert_Boulder_01", "Own_Desert_Boulder_02", "Own_Desert_Boulder_03", "Own_Desert_Boulder_04", "Own_Desert_Boulder_05", "Own_Desert_Boulder_06",
         "Own_Desert_Outcrop_01", "Own_Desert_Mesa_01", "Own_Desert_Mesa_02", "Own_Desert_Arch_01"]


def weather(fn, seed, tri_target):
    def f():
        o = fn(); me = o.data; bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        while len(bm.faces) * 4 <= tri_target * 1.1:
            bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True); bmesh.ops.triangulate(bm, faces=bm.faces[:])
        for _ in range(2): bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        bm.normal_update()
        off = Vector((seed * 5.1, seed * 2.7, seed * 1.3)); zs = [v.co.z for v in bm.verts]; lo = min(zs); size = max(max(v.co.x for v in bm.verts) - min(v.co.x for v in bm.verts), max(zs) - lo)
        amp = 0.045 * size
        disp = {}
        for v in bm.verts:
            p = v.co; q = p / max(size, 0.5) * 3.0
            band = 0.5 + 0.5 * math.sin((p.z - lo) / max(size, 0.5) * 17.0 + 1.5 * mnoise.noise(q * 0.7 + off))
            disp[v.index] = v.normal * (amp * mnoise.fractal(q + off, 1.0, 2.0, 3) * 1.6 - amp * 0.9 * (1 - band) ** 2)
        for v in bm.verts: v.co += disp[v.index]
        for _ in range(2): bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.4, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        bm.normal_update()
        for fc in bm.faces: fc.smooth = True
        bm.to_mesh(me); bm.free()
        for p in me.polygons: p.use_smooth = True
        return o
    return f


A = {n: weather(D.A[n], i * 7 + 3, 1900 if "Mesa" in n or "Arch" in n or "Outcrop" in n else 1200) for i, n in enumerate(NAMES)}

if __name__ == "__main__":
    C.run_assets(A, "Desert")
