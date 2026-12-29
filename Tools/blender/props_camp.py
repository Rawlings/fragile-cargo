"""Fourteen original camp / village / dock props. Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_camp.py
Chunky, slightly rounded; roles Wood, WoodDark, Metal, Rust, Rope, Dark, Burlap, Cream, Olive, RedPaint, Fish. All <= 1500 tris. Origin on the ground."""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
import props_barrels as B
from mathutils import Vector

C.PALETTE.update(Olive=(0.25, 0.29, 0.16), RedPaint=(0.55, 0.14, 0.10), Fish=(0.70, 0.74, 0.76), Lamp=(0.95, 0.78, 0.40))
R = math.radians


def bx(n, role, c, s, rot=(0, 0, 0), bevel=0.012):
    return C.box(n, role, c, s, bevel=bevel, rot=rot)


def cyl(n, role, c, r, d, axis='Z', seg=10, bevel=0.0):
    return C.cylinder(n, role, c, r, d, axis, seg, bevel)


def beam(n, role, a, b, t, bevel=0.0):
    """Square-section beam from point a to b (thickness t)."""
    a = Vector(a); b = Vector(b); d = b - a
    o = C.box(n, role, (0, 0, 0), (t, t, d.length), bevel=bevel)
    # box is long along Z: rotate Z onto d
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = q
    o.location = (a + b) / 2
    return o


def fin(n):
    return C.join_all(n)


def bench():
    bx("Seat", "Wood", (0, 0, 0.44), (1.7, 0.32, 0.07))
    for s in (-1, 1):
        bx("Leg", "WoodDark", (s * 0.7, 0, 0.21), (0.09, 0.26, 0.42), bevel=0.008)
    bx("Stretcher", "WoodDark", (0, 0, 0.18), (1.4, 0.05, 0.05), bevel=0.006)
    return fin("b")


def stool():
    cyl("Seat", "Wood", (0, 0, 0.42), 0.19, 0.06, seg=12, bevel=0.012)
    for k in range(3):
        a = k * 2.094 + 0.4
        beam("Leg", "WoodDark", (math.cos(a) * 0.1, math.sin(a) * 0.1, 0.4), (math.cos(a) * 0.19, math.sin(a) * 0.19, 0.0), 0.05)
    return fin("s")


def table():
    bx("Top", "Wood", (0, 0, 0.74), (1.3, 0.75, 0.05))
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam("Leg", "WoodDark", (sx * 0.55, sy * 0.28, 0.72), (sx * 0.62, sy * 0.33, 0.0), 0.06)
    bx("Brace", "WoodDark", (0, 0, 0.25), (1.1, 0.05, 0.04), bevel=0.005)
    cyl("Pot", "Metal", (-0.3, 0.1, 0.84), 0.13, 0.15, seg=10, bevel=0.008)
    cyl("PotLid", "Dark", (-0.3, 0.1, 0.925), 0.14, 0.02, seg=10)
    cyl("Mug", "Cream", (0.15, -0.15, 0.81), 0.045, 0.09, seg=8)
    cyl("Mug2", "RedPaint", (0.32, 0.08, 0.81), 0.045, 0.09, seg=8)
    bx("Board", "WoodDark", (0.4, 0.2, 0.78), (0.35, 0.22, 0.03), bevel=0.005)
    return fin("t")


def bucket():
    prof = [(0.0, 0.0), (0.16, 0.0), (0.2, 0.03), (0.215, 0.26), (0.225, 0.29), (0.205, 0.29)]
    B.lathe("Bucket", "Metal", prof, 12, cap_bottom=True, cap_top=False)
    B.lathe("Water", "Rust", [(0.0, 0.22), (0.2, 0.22)], 12, cap_bottom=False, cap_top=False)
    for s in (-1, 1):
        bx("Ear", "Dark", (s * 0.215, 0, 0.26), (0.03, 0.03, 0.03), bevel=0)
    # handle: thin arc of 5 segments
    prev = None
    for k in range(7):
        a = R(180 * k / 6)
        p = (math.cos(a) * 0.215, 0, 0.26 + math.sin(a) * 0.17)
        if prev: beam("Handle", "Dark", prev, p, 0.016)
        prev = p
    return fin("bk")


def jerrycan():
    bx("Body", "Olive", (0, 0, 0.23), (0.34, 0.16, 0.44), bevel=0.02)
    bx("Handle", "Olive", (-0.04, 0, 0.47), (0.17, 0.1, 0.06), bevel=0.012)
    bx("Hole", "Dark", (-0.04, 0, 0.465), (0.09, 0.11, 0.035), bevel=0)
    cyl("Cap", "Dark", (0.12, 0, 0.465), 0.035, 0.045, seg=8)
    bx("RibA", "RedPaint", (0, 0.082, 0.24), (0.28, 0.006, 0.08), bevel=0)
    return fin("j")


def chopping_block():
    cyl("Stump", "Bark", (0, 0, 0.23), 0.28, 0.46, seg=12, bevel=0.015)
    cyl("Top", "Wood", (0, 0, 0.465), 0.255, 0.02, seg=12)
    beam("Haft", "WoodDark", (0.06, 0, 0.5), (-0.22, 0.0, 1.0), 0.05)
    bx("Head", "Metal", (0.1, 0.0, 0.53), (0.2, 0.045, 0.15), rot=(0, R(-24), 0), bevel=0.008)
    bx("Poll", "Metal", (-0.02, 0.0, 0.57), (0.07, 0.06, 0.08), rot=(0, R(-24), 0), bevel=0.008)
    return fin("c")


def sawhorse():
    for s in (-1, 1):
        for sy in (-1, 1):
            beam("Leg", "WoodDark", (s * 0.55, 0, 0.8), (s * 0.55 + sy * 0.0, sy * 0.32, 0.0), 0.07)
    bx("Beam", "Wood", (0, 0, 0.82), (1.45, 0.1, 0.1))
    bx("Plank", "Wood", (0.1, 0.0, 0.9), (1.5, 0.22, 0.04), rot=(0, 0, R(2)), bevel=0.008)
    bx("Cut", "WoodDark", (-0.5, 0.0, 0.925), (0.02, 0.22, 0.012), bevel=0)
    return fin("sh")


def bollard():
    cyl("Post", "WoodDark", (0, 0, 0.35), 0.17, 0.7, seg=10, bevel=0.015)
    cyl("Cap", "Wood", (0, 0, 0.72), 0.14, 0.05, seg=10)
    for k in range(4):
        cyl("Wrap", "Rope", (0, 0, 0.3 + k * 0.07), 0.185, 0.06, seg=10)
    bx("Sleeper", "Wood", (0, 0, 0.04), (0.6, 0.5, 0.08), bevel=0.01)
    return fin("bo")


def rope_coil():
    for k in range(4):
        B.lathe("Coil", "Rope", [(0.17, k * 0.06), (0.30 - k * 0.0, k * 0.06 + 0.03), (0.34, k * 0.06 + 0.06), (0.26, k * 0.06 + 0.075), (0.2, k * 0.06 + 0.05)], 14, cap_bottom=False, cap_top=False)
    cyl("Tail", "Rope", (0.36, 0.0, 0.025), 0.03, 0.55, axis='X', seg=6)
    return fin("rc")


def oars():
    for k, (ang, z) in enumerate(((R(8), 0.04), (R(-10), 0.11))):
        o = []
        bx("Shaft", "Wood", (0, 0, z), (2.1, 0.06, 0.06), rot=(0, 0, ang), bevel=0.008)
        bx("Blade", "Wood", (1.15 * math.cos(ang), 1.15 * math.sin(ang), z), (0.55, 0.17, 0.035), rot=(0, 0, ang), bevel=0.008)
        bx("Grip", "WoodDark", (-1.0 * math.cos(ang), -1.0 * math.sin(ang), z), (0.2, 0.07, 0.07), rot=(0, 0, ang), bevel=0.006)
    return fin("o")


def wheelbarrow():
    bx("Tray", "RedPaint", (0.05, 0, 0.5), (0.75, 0.5, 0.05), rot=(0, R(-10), 0), bevel=0.01)
    for s in (-1, 1):
        bx("Side", "RedPaint", (0.05, s * 0.27, 0.6), (0.72, 0.04, 0.24), rot=(0, R(-10), 0), bevel=0.01)
    bx("Front", "RedPaint", (0.43, 0, 0.62), (0.04, 0.5, 0.24), bevel=0.01)
    bx("Back", "RedPaint", (-0.34, 0, 0.55), (0.04, 0.5, 0.2), bevel=0.01)
    cyl("Wheel", "Dark", (0.55, 0, 0.2), 0.2, 0.08, axis='Y', seg=14, bevel=0.01)
    cyl("Hub", "Metal", (0.55, 0, 0.2), 0.05, 0.12, axis='Y', seg=8)
    for s in (-1, 1):
        beam("Handle", "Wood", (0.5, s * 0.27, 0.42), (-0.85, s * 0.3, 0.62), 0.05)
        beam("Leg", "Wood", (-0.45, s * 0.3, 0.55), (-0.5, s * 0.3, 0.0), 0.05)
    return fin("w")


def dock_lamp():
    bx("Base", "WoodDark", (0, 0, 0.06), (0.4, 0.4, 0.12))
    cyl("Post", "Wood", (0, 0, 1.4), 0.07, 2.6, seg=8, bevel=0.01)
    beam("Arm", "Wood", (0, 0, 2.5), (0.55, 0, 2.7), 0.05)
    beam("Brace", "Wood", (0, 0, 1.9), (0.45, 0, 2.55), 0.04)
    cyl("Chain", "Dark", (0.55, 0, 2.58), 0.01, 0.2, seg=4)
    bx("LampTop", "Rust", (0.55, 0, 2.46), (0.2, 0.2, 0.04), bevel=0.006)
    bx("Glass", "Lamp", (0.55, 0, 2.33), (0.14, 0.14, 0.2), bevel=0.01)
    bx("LampBase", "Rust", (0.55, 0, 2.21), (0.18, 0.18, 0.03), bevel=0.006)
    return fin("dl")


def fish_crate():
    bx("Floor", "Wood", (0, 0, 0.04), (0.7, 0.45, 0.05))
    for s in (-1, 1):
        bx("EndB", "WoodDark", (s * 0.34, 0, 0.17), (0.04, 0.45, 0.3), bevel=0.008)
    for s in (-1, 1):
        bx("SideB", "Wood", (0, s * 0.22, 0.08), (0.7, 0.03, 0.1), bevel=0.006)
        bx("SideT", "Wood", (0, s * 0.22, 0.25), (0.7, 0.03, 0.1), bevel=0.006)
    for k in range(5):
        C.blob("Fish", "Fish", (-0.25 + k * 0.125, (k % 2) * 0.06 - 0.03, 0.22), (0.1, 0.045, 0.04), seed=k, detail=1, noise=0.05)
    return fin("fc")


def lantern():
    cyl("Base", "Metal", (0, 0, 0.02), 0.08, 0.04, seg=8)
    cyl("Glass", "Lamp", (0, 0, 0.14), 0.065, 0.2, seg=8)
    cyl("Top", "Metal", (0, 0, 0.27), 0.08, 0.03, seg=8)
    prev = None
    for k in range(5):
        a = R(180 * k / 4); p = (math.cos(a) * 0.075, 0, 0.27 + math.sin(a) * 0.1)
        if prev: beam("Handle", "Dark", prev, p, 0.015)
        prev = p
    return fin("l")


def plank_pile():
    for k in range(2):
        bx("Sleeper", "WoodDark", (-0.7 + k * 1.4, 0, 0.05), (0.12, 0.7, 0.1), bevel=0.008)
    import random; rnd = random.Random(5)
    for lv in range(4):
        for j in range(3):
            bx("Plank", "Wood" if (lv + j) % 3 else "WoodDark", (rnd.uniform(-0.04, 0.04), -0.24 + j * 0.24, 0.13 + lv * 0.055), (1.9 + rnd.uniform(-0.1, 0.1), 0.22, 0.05), rot=(0, 0, R(rnd.uniform(-1.5, 1.5))), bevel=0.0)
    return fin("pp")


def tool_rack():
    """Wall-less pole rack: two posts, a cross rail, a saw, a hammer and a shovel hanging."""
    for s in (-1, 1):
        cyl("Post", "WoodDark", (s * 0.6, 0, 0.8), 0.045, 1.6, seg=6)
    bx("Rail", "Wood", (0, 0, 1.5), (1.4, 0.06, 0.06))
    beam("Shovel", "WoodDark", (-0.3, 0.07, 1.45), (-0.3, 0.07, 0.35), 0.035)
    bx("Blade", "Metal", (-0.3, 0.07, 0.25), (0.2, 0.02, 0.28))
    bx("Saw", "Metal", (0.15, 0.06, 1.1), (0.55, 0.01, 0.12))
    bx("SawGrip", "Wood", (-0.18, 0.06, 1.1), (0.1, 0.03, 0.12))
    beam("Hammer", "Wood", (0.45, 0.06, 1.45), (0.45, 0.06, 1.05), 0.03)
    bx("HammerHead", "Metal", (0.45, 0.06, 1.45), (0.12, 0.04, 0.06))
    return fin("tr")


BUILDERS = {
    "Own_Prop_Bench_01": bench, "Own_Prop_Stool_01": stool, "Own_Prop_Table_01": table, "Own_Prop_Bucket_01": bucket,
    "Own_Prop_Jerrycan_01": jerrycan, "Own_Prop_ChoppingBlock_01": chopping_block, "Own_Prop_Sawhorse_01": sawhorse,
    "Own_Prop_Bollard_01": bollard, "Own_Prop_RopeCoil_01": rope_coil, "Own_Prop_Oars_01": oars, "Own_Prop_Wheelbarrow_01": wheelbarrow,
    "Own_Prop_DockLamp_01": dock_lamp, "Own_Prop_FishCrate_01": fish_crate, "Own_Prop_Lantern_01": lantern,
    "Own_Prop_PlankPile_01": plank_pile, "Own_Prop_ToolRack_01": tool_rack,
}

if __name__ == "__main__":
    C.run_assets(BUILDERS, "Camp")
