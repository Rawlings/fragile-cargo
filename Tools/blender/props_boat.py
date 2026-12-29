"""Own_Prop_Boat_01: a small clinker-style wooden rowing boat (~4.2 m), <= 1500 tris. Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_boat.py
Roles: Wood, WoodDark (alternating hull strakes, keel, thwarts), Metal (oarlocks), Rope (painter). Bow toward +X (Blender) -> +Z in Unity."""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
from mathutils import Vector

L, B = 4.2, 0.72  # length, max half-beam
NS = 9            # stations
NU = 6            # rows up the side (strakes)


def hull_pt(i, u, k, inset=0.0):
    t = -1 + 2 * i / (NS - 1)                      # -1..1 along the boat
    e = abs(t)
    b = B * max(1 - e ** 2.6, 0.0) ** 0.55          # half beam, pointed ends
    zt = 0.58 + 0.34 * e ** 2.2                     # sheer rises at bow/stern
    zb = 0.12 + 0.34 * e ** 2.0                     # keel rocker
    y = k * (b - inset) * (u ** 0.85)
    z = zb + (zt - zb) * (u ** 1.5) + (inset * 0.6 if u > 0 else 0)
    return Vector((t * L / 2, y, z))


def grid(name, role_for_row, inset, flip):
    """Hull skin as one object per material role (rows alternate Wood/WoodDark for the strake look)."""
    objs = {}
    for k in (-1, 1):
        for j in range(NU):
            role = role_for_row(j)
            bm = objs.setdefault(role, bmesh.new())
            for i in range(NS - 1):
                q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                vs = [bm.verts.new(hull_pt(a, b / NU, k, inset)) for a, b in q]
                order = vs if (k > 0) != flip else vs[::-1]
                try: bm.faces.new(order)
                except ValueError: pass
    out = []
    for role, bm in objs.items():
        for f in bm.faces:  # outer skin faces away from the hull axis, inner skin toward it (the shell is open, so no recalc)
            radial = f.calc_center_median() - Vector((f.calc_center_median().x, 0, 0.35))
            if (f.normal.dot(radial) < 0) != flip: f.normal_flip()
        out.append(C.new_obj(f"{name}_{role}", bm, role))
    return out


def build():
    grid("Outer", lambda j: "Wood" if j % 2 == 0 else "WoodDark", 0.0, False)
    for o in grid("Inner", lambda j: "Wood", 0.045, True):
        pass
    # gunwale rails and sheer strips
    for k in (-1, 1):
        bm = bmesh.new()
        for i in range(NS - 1):
            a = [hull_pt(i, 1, k), hull_pt(i + 1, 1, k), hull_pt(i + 1, 1, k, 0.07), hull_pt(i, 1, k, 0.07)]
            vs = [bm.verts.new(p + Vector((0, 0, 0.03))) for p in a]
            f = bm.faces.new(vs)
            if f.normal.z < 0: f.normal_flip()
        C.new_obj(f"Gunwale{k}", bm, "WoodDark")
    # keel, stem, stern post
    C.box("Keel", "WoodDark", (0, 0, 0.10), (L * 0.86, 0.07, 0.07), bevel=0.0)
    for s in (-1, 1):
        C.box("Stem", "WoodDark", (s * (L / 2 - 0.02), 0, 0.62), (0.09, 0.07, 0.62), bevel=0.0, rot=(0, math.radians(-s * 22), 0))
    # thwarts, floorboards, ribs
    for x in (-1.0, 0.0, 1.0):
        zt = hull_pt(int(round((x / (L / 2) + 1) * (NS - 1) / 2)), 0.62, 1)
        C.box("Thwart", "Wood", (x, 0, 0.40), (0.26, 1.04 * (1 - abs(x) / 3.2), 0.05), bevel=0.01)
    C.box("Floor", "WoodDark", (0, 0, 0.17), (2.4, 0.34, 0.03), bevel=0.006)
    for x in (-1.5, -0.5, 0.5, 1.5):
        C.box("Rib", "WoodDark", (x, 0, 0.26), (0.05, 0.9 * (1 - abs(x) / 3.4), 0.05), bevel=0.006)
    # oarlocks + painter rope draped over the bow
    for x in (-0.4, 0.4):
        for k in (-1, 1):
            C.cylinder("Oarlock", "Metal", (x, k * 0.60, 0.64), 0.022, 0.1, seg=6, bevel=0)
    C.cylinder("Painter", "Rope", (L / 2 - 0.25, 0.0, 0.7), 0.025, 0.5, axis='X', seg=6, bevel=0)
    return C.join_all("boat")


if __name__ == "__main__":
    C.run_assets({"Own_Prop_Boat_01": build}, "Camp")
