"""Own_Desert_* extension set (EXTEND lane, 2026-12-15): Obelisk (tapered, ~16 m), Wagon (wrecked caravan wagon).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_desert_ext.py   Exports Assets/_Project/Art/Own/Desert/*.fbx; sheets to Logs/blender/Desert/.
Does NOT overwrite manifest.json of props_desert.py (writes manifest_ext.json instead)."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, Euler
import props_desert  # registers the Sandstone/Strata palette roles


def pyr(name, role, centre, r1, r2, depth, yaw=0.0, seg=4, tilt=(0, 0)):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r1, radius2=r2, depth=depth)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Euler((tilt[0], tilt[1], yaw)).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=centre, verts=bm.verts)
    return C.new_obj(name, bm, role, smooth=False)


def obelisk():
    """Tilt-ready tapered square obelisk (~16 m) with a pyramidion and carved bands."""
    pyr("shaft", "Sandstone", (0, 0, 7.0), 1.6, 1.0, 14.0, yaw=math.pi / 4)
    pyr("cap", "Strata", (0, 0, 15.2), 1.0, 0.0, 2.4, yaw=math.pi / 4)
    for i, z in enumerate((3.0, 6.5, 10.0)):
        pyr(f"band{i}", "Strata", (0, 0, z), 1.6 - z * 0.043 + 0.12, 1.6 - z * 0.043 + 0.12, 0.6, yaw=math.pi / 4)
    C.box("plinth", "Strata", (0, 0, -0.1), (4.4, 4.4, 1.0), bevel=0.15)
    return C.join_all("obelisk")


def wagon():
    """Wrecked caravan wagon on its side: bed, one standing wheel, one fallen wheel, bare canvas hoops, snapped tongue, spilled crates."""
    rnd = random.Random(9)
    C.box("bed", "Wood", (0, 0, 1.4), (6.0, 2.6, 0.3), bevel=0.04, rot=(0.0, 0.0, 0.0))
    for sx in (-1.25, 1.25): C.box(f"side{sx}", "WoodDark", (0, sx, 2.0), (6.0, 0.18, 1.2), bevel=0.03, rot=(0.12 * (1 if sx > 0 else 0), 0, 0))
    C.box("tail", "WoodDark", (3.0, 0, 2.0), (0.18, 2.6, 1.1), bevel=0.03)
    for i in range(4):
        x = -2.2 + i * 1.5
        C.box(f"hoop{i}", "WoodDark", (x, rnd.uniform(-0.5, 0.5), 3.3), (0.1, 0.12, 2.5), bevel=0.02, rot=(rnd.uniform(-0.5, 0.5), 0, 0))
    C.box("canvasTorn", "Burlap", (-1.0, 0.7, 3.5), (3.0, 0.05, 1.6), bevel=0.0, rot=(0.7, 0, 0.1))
    C.cylinder("wheelA", "WoodDark", (-2.0, -1.5, 1.2), 1.2, 0.18, axis='Y', seg=14, bevel=0.03)
    C.cylinder("hubA", "Rust", (-2.0, -1.5, 1.2), 0.22, 0.4, axis='Y', seg=8, bevel=0.02)
    C.cylinder("wheelB", "WoodDark", (4.2, 2.6, 0.2), 1.2, 0.18, axis='Z', seg=14, bevel=0.03)
    C.box("tongue", "Wood", (-4.9, 0.0, 1.0), (4.0, 0.22, 0.22), bevel=0.04, rot=(0, -0.2, 0.08))
    for i in range(3): C.box(f"crate{i}", "Wood", (2.6 + i * 0.9, 3.4 + (i % 2) * 0.8, 0.45), (0.9, 0.9, 0.9), bevel=0.04, rot=(0, 0, rnd.uniform(0, 3)))
    return C.join_all("wagon")


A = {"Own_Desert_Obelisk_01": obelisk, "Own_Desert_Wagon_01": wagon}

if __name__ == "__main__":
    import json, shutil
    d = f"{C.root()}/Assets/_Project/Art/Own/Desert"; keep = open(f"{d}/manifest.json").read()
    C.run_assets(A, "Desert")
    os.replace(f"{d}/manifest.json", f"{d}/manifest_ext.json"); open(f"{d}/manifest.json", "w").write(keep)
