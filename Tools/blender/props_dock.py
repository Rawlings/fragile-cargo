"""Dock parts: weathered piling, timber bollard with rope turns, iron cleat, worn deck plank. Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_dock.py
Original shapes, no external geometry. Roles: Wood, WoodDark, Rope, Metal, Rust, Moss. Each <= 1500 tris."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
from mathutils import Vector


def lathe(name, role, prof, seg, wobble=0.0, seed=0, cap_bottom=True, cap_top=True):
    """Revolve [(r,z)...] around Z with per-vertex radial wobble (weathered, uneven timber)."""
    rnd = random.Random(seed); bm = bmesh.new(); rings = []
    for (r, z) in prof:
        ring = []
        for i in range(seg):
            a = 2 * math.pi * i / seg; k = 1 + rnd.uniform(-wobble, wobble) * (1 if r > 0.001 else 0)
            ring.append(bm.verts.new((r * k * math.cos(a), r * k * math.sin(a), z)))
        rings.append(ring)
    for j in range(len(rings) - 1):
        for i in range(seg):
            bm.faces.new((rings[j][i], rings[j][(i + 1) % seg], rings[j + 1][(i + 1) % seg], rings[j + 1][i]))
    if cap_bottom: bm.faces.new(rings[0][::-1])
    if cap_top: bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return C.new_obj(name, bm, role, smooth=False)


def rope_turns(R, z0, turns, seg=10):
    """Rope wound around a post: helix of small tubes (as stacked rings, slightly tilted)."""
    for k in range(turns):
        z = z0 + k * 0.075
        prof = [(R + 0.005, z - 0.03), (R + 0.03, z), (R + 0.005, z + 0.03)]
        lathe(f"Rope{k}", "Rope", prof, 14, wobble=0.04, seed=k, cap_bottom=False, cap_top=False)


def piling():
    H, R = 3.2, 0.16
    prof = [(0.0, 0.0), (R * 0.9, 0.0), (R * 1.0, 0.4), (R * 1.08, 1.0), (R * 1.0, 1.9), (R * 1.04, 2.6), (R * 0.97, H - 0.08), (R * 0.9, H), (0.0, H)]
    lathe("Post", "Wood", prof, 10, wobble=0.07, seed=3)
    # waterline moss band + splintered cap + iron strap
    lathe("Moss", "Moss", [(R * 1.1 + 0.005, 0.55), (R * 1.14, 0.8), (R * 1.1 + 0.005, 1.1)], 10, wobble=0.05, seed=5, cap_bottom=False, cap_top=False)
    lathe("Strap", "Rust", [(R * 1.0 + 0.012, H - 0.45), (R * 1.0 + 0.022, H - 0.40), (R * 1.0 + 0.012, H - 0.35)], 10, cap_bottom=False, cap_top=False)
    C.box("Splinter", "WoodDark", (0.05, 0.02, H + 0.03), (0.05, 0.04, 0.1), bevel=0, rot=(0.2, 0.3, 0.5))
    return C.join_all("p")


def bollard():
    R, H = 0.17, 0.62
    prof = [(0.0, 0.0), (R + 0.05, 0.0), (R + 0.05, 0.08), (R, 0.12), (R * 0.82, 0.3), (R * 0.82, H - 0.08), (R * 1.1, H - 0.04), (R * 1.1, H), (0.0, H)]
    lathe("Body", "WoodDark", prof, 12, wobble=0.04, seed=8)
    rope_turns(R * 0.82, 0.18, 3)
    C.cylinder("Base", "Rust", (0, 0, 0.03), R + 0.09, 0.05, seg=12, bevel=0)
    return C.join_all("b")


def cleat():
    L = 0.42
    C.box("Horn1", "Metal", (-L * 0.25, 0, 0.1), (L * 0.55, 0.06, 0.05), bevel=0.012, rot=(0, 0, 0.0))
    C.box("Horn2", "Metal", (L * 0.25, 0, 0.1), (L * 0.55, 0.06, 0.05), bevel=0.012)
    C.box("Core", "Metal", (0, 0, 0.1), (0.14, 0.08, 0.06), bevel=0.015)
    for s in (-1, 1):
        C.box(f"Leg{s}", "Rust", (s * 0.06, 0, 0.045), (0.07, 0.07, 0.09), bevel=0.01)
        C.cylinder(f"Bolt{s}", "Rust", (s * 0.18, 0, 0.126), 0.02, 0.02, seg=6, bevel=0)
    C.box("Foot", "Rust", (0, 0, 0.012), (0.3, 0.14, 0.024), bevel=0.006)
    return C.join_all("c")


def plank():
    """A worn deck board 2.4 m x 0.24 m x 0.045 m: bowed top, chamfered, dark nail heads, knot dents."""
    rnd = random.Random(11); L, W, T = 2.4, 0.24, 0.045; nx, ny = 24, 2
    bm = bmesh.new(); grid = []
    for ix in range(nx + 1):
        row = []
        x = -L / 2 + L * ix / nx
        for iy in range(ny + 1):
            y = -W / 2 + W * iy / ny
            top = T + 0.004 * math.sin(ix * 0.7) + rnd.uniform(-0.002, 0.002) - 0.006 * (abs(y) / (W / 2)) ** 3
            row.append((bm.verts.new((x, y, top)), bm.verts.new((x, y, 0.0))))
        grid.append(row)
    for ix in range(nx):
        for iy in range(ny):
            a, b, c, d = grid[ix][iy][0], grid[ix + 1][iy][0], grid[ix + 1][iy + 1][0], grid[ix][iy + 1][0]
            bm.faces.new((a, b, c, d))
        # side walls
        bm.faces.new((grid[ix][0][0], grid[ix][0][1], grid[ix + 1][0][1], grid[ix + 1][0][0]))
        bm.faces.new((grid[ix][ny][0], grid[ix + 1][ny][0], grid[ix + 1][ny][1], grid[ix][ny][1]))
    bm.faces.new((grid[0][0][0], grid[0][ny][0], grid[0][ny][1], grid[0][0][1]))
    bm.faces.new((grid[nx][0][0], grid[nx][0][1], grid[nx][ny][1], grid[nx][ny][0]))
    bm.faces.new([grid[0][iy][1] for iy in range(ny + 1)] and (grid[0][0][1], grid[nx][0][1], grid[nx][ny][1], grid[0][ny][1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    C.new_obj("Board", bm, "Wood", smooth=False)
    for sx in (-1, 1):
        for sy in (-1, 1):
            C.cylinder(f"Nail{sx}{sy}", "Dark", (sx * 1.0, sy * 0.07, T + 0.002), 0.012, 0.006, seg=6, bevel=0)
    C.box("Knot", "WoodDark", (0.35, 0.02, T), (0.07, 0.05, 0.004), bevel=0)
    return C.join_all("pl")


if __name__ == "__main__":
    C.run_assets({"Own_Prop_Piling": piling, "Own_Prop_Bollard": bollard, "Own_Prop_Cleat": cleat, "Own_Prop_Plank": plank}, "Dock")
