"""BACKDROP: smooth rockgen sandstone for the desert scatter boulders + outcrop (replaces the faceted/diamond lumps). Same names and size classes as props_desert/props_hero.
Smooth normals, one rounded form each, soft strata ledges from rockgen, ~1.3-5k tris. Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_backdrop_rocks.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import noise as mn, Vector
from rockgen import rock

C.SMOOTH_TYPE = 'OFF'
SIZES = {1: (2.9, 2.2, 1.5), 2: (2.2, 1.8, 1.9), 3: (3.4, 1.8, 1.1), 4: (2.9, 2.2, 1.2), 5: (1.8, 1.3, 2.0), 6: (3.6, 2.6, 0.9)}   # full extents (m), as props_hero


def build(seed, size, detail, lumps=0, flat_bot=-0.55, flat_top=0.8):
    def f():
        bm = bmesh.new(); rnd = random.Random(seed)
        rock(bm, seed, (0, 0, 0), (size[0] / 2, size[1] / 2, size[2] / 2 / 0.8), rot=rnd.uniform(0, 3), detail=detail, flat_bot=flat_bot, flat_top=flat_top)
        for k in range(lumps):   # smaller sister rocks leaning on the big one
            a = rnd.uniform(0, math.tau); r = rnd.uniform(0.32, 0.45)
            rock(bm, seed + 50 + k, (math.cos(a) * size[0] * 0.38, math.sin(a) * size[1] * 0.38, -size[2] * 0.12), (size[0] * r * 0.5, size[1] * r * 0.5, size[2] * r * 0.5), rot=a, detail=detail, flat_bot=-0.5)
        bm.normal_update()
        for fc in bm.faces:   # two roles by low-frequency noise (big soft patches, no banding stripes)
            c = fc.calc_center_median(); fc.material_index = 1 if mn.noise(Vector((c.x, c.y, c.z)) * (1.4 / max(size))  + Vector((seed, 0, 0))) > 0.18 else 0
            fc.smooth = True
        o = C.new_obj("rock", bm, "Sandstone"); o.data.materials.append(C.mat("Strata"))
        return C.join_all("rock")
    return f


A = {f"Own_Desert_Boulder_0{n}": build(400 + n, SIZES[n], 4, lumps=(0, 1, 0, 1, 0, 1)[n - 1]) for n in range(1, 7)}
A["Own_Desert_Outcrop_01"] = build(410, (6.0, 4.0, 3.4), 4, lumps=2)

if __name__ == "__main__":
    C.run_assets(A, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Backdrop")
