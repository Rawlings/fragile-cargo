"""Base-camp staging-yard props (Amazon apron). Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_basecamp.py
Roles reuse the shared set (Wood, WoodDark, Metal, Rust, Rope, Dark, Burlap, Cream, Olive, RedPaint, Lamp). All <= 1500 tris, origin on the ground, +Y = front. Visual only."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
import props_barrels as B
from mathutils import Vector

R = math.radians


def bx(n, role, c, s, rot=(0, 0, 0), bevel=0.012):
    return C.box(n, role, c, s, bevel=(bevel if bevel >= 0.015 else 0.0), rot=rot)


def cyl(n, role, c, r, d, axis='Z', seg=10, bevel=0.0):
    return C.cylinder(n, role, c, r, d, axis, seg, bevel)


def beam(n, role, a, b, t):
    a = Vector(a); b = Vector(b); d = b - a
    o = C.box(n, role, (0, 0, 0), (t, t, d.length), bevel=0.0)
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.location = (a + b) / 2
    return o


def fin(n):
    return C.join_all(n)


def pallet_parts(ox=0.0, oy=0.0, z0=0.0, w=1.2, d=0.8):
    for i in (-1, 0, 1):
        bx("Stringer", "WoodDark", (ox + i * (w / 2 - 0.05), oy, z0 + 0.06), (0.09, d, 0.1), bevel=0.006)
    for k in range(5):
        bx("TopSlat", "Wood", (ox, oy - d / 2 + 0.06 + k * (d - 0.12) / 4, z0 + 0.125), (w, 0.1, 0.03), bevel=0.004)
    for k in (-1, 1):
        bx("BotSlat", "Wood", (ox + k * (w / 2 - 0.08), oy, z0 + 0.012), (0.12, d, 0.024), bevel=0.0)


def pallet():
    pallet_parts()
    return fin("p")


def pallet_load():
    """Pallet stacked with wrapped boxes and sacks, a rope over the top."""
    pallet_parts()
    rnd = random.Random(3)
    bx("BoxA", "Wood", (-0.28, -0.12, 0.34), (0.5, 0.5, 0.34 * 0.9), rot=(0, 0, R(3)), bevel=0.012)
    bx("BoxB", "Cream", (0.3, -0.12, 0.34), (0.5, 0.5, 0.36), rot=(0, 0, R(-4)), bevel=0.012)
    bx("BoxC", "Olive", (0.0, 0.24, 0.34), (0.55, 0.36, 0.36), rot=(0, 0, R(2)), bevel=0.012)
    bx("BoxTop", "Wood", (-0.05, -0.04, 0.68), (0.62, 0.5, 0.3), rot=(0, 0, R(-6)), bevel=0.012)
    C.blob("Sack", "Burlap", (0.28, 0.2, 0.74), (0.24, 0.17, 0.13), seed=2, detail=2, noise=0.06)
    bx("StrapA", "Rope", (-0.05, -0.04, 0.84), (0.06, 0.56, 0.015), rot=(0, 0, R(-6)), bevel=0)
    return fin("pl")


def cargo_stack():
    """Two pallets side by side: a crate stack on one, sacks and drums on the other, tarp slung over the top."""
    pallet_parts(-0.7, 0.0)
    pallet_parts(0.7, 0.0)
    for i in (0, 1):
        for j in (0, 1):
            bx("Crate", "Wood" if (i + j) % 2 else "WoodDark", (-0.9 + i * 0.5, -0.17 + j * 0.34, 0.37), (0.48, 0.32, 0.4), rot=(0, 0, R(2 - i * 3)), bevel=0.012)
    bx("CrateTop", "Wood", (-0.7, 0.0, 0.76), (0.95, 0.5, 0.35), rot=(0, 0, R(3)), bevel=0.012)
    bx("Band", "Metal", (-0.7, 0.0, 0.76), (0.97, 0.05, 0.37), bevel=0)
    for k in range(4):
        C.blob("Sack", "Burlap", (0.45 + (k % 2) * 0.5, -0.16 + (k // 2) * 0.34, 0.3), (0.26, 0.17, 0.14), seed=k, detail=2, noise=0.07)
    C.blob("SackTop", "Burlap", (0.7, 0.0, 0.5), (0.26, 0.17, 0.13), seed=9, detail=2, noise=0.07)
    B.lathe("Drum", "Rust", [(0.0, 0.12), (0.22, 0.12), (0.22, 0.74), (0.0, 0.74)], 8, cap_bottom=False, cap_top=False)
    return fin("cs")


def tyre_stack():
    for k in range(3):
        B.lathe("Tyre", "Dark", [(0.14, k * 0.2), (0.3, k * 0.2), (0.34, k * 0.2 + 0.04), (0.34, k * 0.2 + 0.16), (0.3, k * 0.2 + 0.2), (0.14, k * 0.2 + 0.2)], 12, cap_bottom=False, cap_top=False)
    return fin("ts")


def wheel_stop():
    """Timber wheel-stop with two stakes and a tyre half-buried at each end (parking bay marker)."""
    bx("Beam", "Wood", (0, 0, 0.1), (2.2, 0.2, 0.2), bevel=0.02)
    for s in (-1, 1):
        bx("Stake", "WoodDark", (s * 0.85, 0.0, 0.24), (0.09, 0.09, 0.5), bevel=0.01)
        bx("Cap", "Rust", (s * 0.85, 0.0, 0.5), (0.1, 0.1, 0.02), bevel=0)
    return fin("ws")


def tyre_stops():
    """Row of three half-buried tyres painted on one edge: the 'tyre stop' for the bay."""
    for k in range(3):
        cyl("Tyre", "Dark", (-1.0 + k * 1.0, 0.0, 0.2), 0.34, 0.24, axis='Y', seg=14, bevel=0.03)
        cyl("Hole", "Metal", (-1.0 + k * 1.0, 0.0, 0.2), 0.13, 0.26, axis='Y', seg=10)
    return fin("tst")


def canopy():
    """Parking-bay shelter: four poles, a sagging tarp roof, rope guys. Footprint 6.4 x 3.8, clear height 3.1 m (a bus fits beneath)."""
    hx, hy = 3.0, 1.7
    for sx in (-1, 1):
        for sy in (-1, 1):
            h = 3.35 if sy > 0 else 3.1
            cyl("Pole", "Wood", (sx * hx, sy * hy, h / 2 - 0.15), 0.08, h + 0.3, seg=6)
            bx("Footing", "Rock", (sx * hx, sy * hy, 0.06), (0.45, 0.45, 0.12), bevel=0.02)
    for sy in (-1, 1):
        h = 3.35 if sy > 0 else 3.1
        bx("Ridge", "WoodDark", (0, sy * hy, h - 0.05), (6.2, 0.09, 0.09), bevel=0.01)
    for sx in (-1, 1):
        beam("Rafter", "WoodDark", (sx * hx, -hy, 3.12), (sx * hx, hy, 3.36), 0.07)
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=6, y_segments=4, size=1.0)
    for v in bm.verts:
        u = v.co.x; w = v.co.y
        v.co = Vector((u * 3.35, w * 2.1, 3.42 + w * 0.12 - 0.12 * (1 - u * u) * (1 - w * w) - 0.03 * math.cos(u * 5)))
    t = C.new_obj("Tarp", bm, "Cream")
    sol = t.modifiers.new("Solid", 'SOLIDIFY'); sol.thickness = 0.03; sol.offset = 0
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam("Guy", "Rope", (sx * hx, sy * hy, 3.15 + (0.2 if sy > 0 else 0)), (sx * (hx + 1.4), sy * (hy + 1.2), 0.1), 0.02)
    # a hanging lantern from the centre ridge
    cyl("LanternGlass", "Lamp", (0, 1.6, 2.7), 0.07, 0.2, seg=8)
    cyl("LanternCap", "Metal", (0, 1.6, 2.83), 0.085, 0.03, seg=8)
    beam("Chain", "Dark", (0, 1.6, 2.84), (0, 1.6, 3.3), 0.012)
    return fin("cn")


def loading_ramp():
    """Raised timber loading platform (0.85 m) with a ramp at +Y and a side step. Platform 4 x 2.6, ramp 3 m long."""
    W, D, H = 4.0, 2.6, 0.85
    for ix in (-1.7, 0.0, 1.7):
        for iy in (-1.0, 1.0):
            cyl("Pile", "WoodDark", (ix, iy, (H - 0.1) / 2), 0.1, H - 0.1, seg=6)
    bx("Bearer", "WoodDark", (0, -1.0, H - 0.12), (W, 0.14, 0.14), bevel=0.01)
    bx("Bearer", "WoodDark", (0, 1.0, H - 0.12), (W, 0.14, 0.14), bevel=0.01)
    for k in range(6):
        bx("Deck", "Wood" if k % 3 else "WoodDark", (0, -D / 2 + 0.13 + k * (D - 0.26) / 5, H - 0.02), (W + 0.04, 0.44, 0.05), bevel=0.006)
    # ramp from the platform front edge (y = +D/2) down to the ground
    L = 3.0; rise = H - 0.02; ang = math.atan2(rise, L)
    for s in (-1, 1):
        beam("RampStringer", "WoodDark", (s * 0.9, D / 2, H - 0.1), (s * 0.9, D / 2 + L, 0.05), 0.11)
    for k in range(5):
        yy = D / 2 + 0.3 + k * (L - 0.6) / 4
        zz = (H - 0.02) - (yy - D / 2) * rise / L
        bx("RampPlank", "Wood" if k % 2 else "WoodDark", (0, yy, zz), (2.1, 0.62, 0.045), rot=(-ang, 0, 0), bevel=0.005)
        if False:
            bx("Cleat", "Rust", (0, yy + 0.12, zz + 0.04), (2.0, 0.03, 0.03), rot=(-ang, 0, 0), bevel=0)
    # back and side rails, a bumper stripe in red
    bx("BackRail", "Wood", (0, -D / 2 + 0.05, H + 0.4), (W, 0.07, 0.08), bevel=0.006)
    for ix in (-1.95, 1.95, 0.0):
        cyl("RailPost", "Wood", (ix, -D / 2 + 0.05, H + 0.22), 0.045, 0.5, seg=6)
    bx("SideRail", "Wood", (-1.95, 0.0, H + 0.4), (0.07, D, 0.08), bevel=0.006)
    bx("Stripe", "RedPaint", (0, D / 2 - 0.02, H - 0.1), (W, 0.03, 0.1), bevel=0)
    # side step
    bx("Step", "Wood", (2.3, 0.0, 0.2), (0.5, 1.0, 0.06), bevel=0.006)
    for s in (-1, 1):
        bx("StepLeg", "WoodDark", (2.3, s * 0.4, 0.1), (0.07, 0.07, 0.2), bevel=0)
    return fin("lr")


def fire_barrel():
    """Oil drum with a lit top: glowing embers, a bent grate, three coals' worth of glow (Lamp role), a couple of scorch rings."""
    B.lathe("Drum", "Rust", [(0.0, 0.0), (0.27, 0.0), (0.3, 0.04), (0.3, 0.2), (0.285, 0.22), (0.3, 0.24), (0.3, 0.6), (0.285, 0.62), (0.3, 0.84), (0.28, 0.88), (0.0, 0.88)], 12, cap_bottom=False, cap_top=False)
    B.lathe("Rim", "Dark", [(0.3, 0.84), (0.31, 0.88), (0.26, 0.9), (0.0, 0.9)], 12, cap_bottom=False, cap_top=False)
    B.lathe("Embers", "Lamp", [(0.0, 0.87), (0.26, 0.865)], 12, cap_bottom=False, cap_top=False)
    for k in range(4):
        a = k * 1.571 + 0.5
        beam("Log", "Bark", (math.cos(a) * 0.15, math.sin(a) * 0.15, 0.92), (math.cos(a) * -0.12, math.sin(a) * -0.12, 1.12), 0.07)
    for k in range(3):
        bx("Vent", "Dark", (math.cos(k * 2.09) * 0.301, math.sin(k * 2.09) * 0.301, 0.7), (0.02, 0.1, 0.07), rot=(0, 0, k * 2.09), bevel=0)
    return fin("fb")


def tarp_sheet():
    """Debris pile (was a flat folded tarp, read as a white slab): a smashed crate with splintered slats, loose planks at mixed angles, a canvas scrap
    draped over the top and a tangle of rope. ~1.7 m wide, 0.55 m high, three plank tones."""
    rnd = random.Random(9)
    # crate floor panel, cracked and tilted on the pile
    bx("Base", "Wood", (-0.1, 0.0, 0.07), (0.95, 0.7, 0.07), rot=(R(3), R(-4), R(12)), bevel=0.02)
    bx("BaseHalf", "WoodDark", (0.35, -0.3, 0.13), (0.55, 0.4, 0.06), rot=(R(10), R(8), R(-25)), bevel=0.02)
    # crate corner posts and a few intact slats still nailed on
    for i, (x, y, yaw, tilt) in enumerate([(-0.5, 0.3, 8, 4), (0.2, 0.34, -12, -9), (-0.45, -0.32, 20, 6)]):
        bx("Post", "WoodDark", (x, y, 0.25), (0.07, 0.07, 0.42), rot=(R(tilt), R(-tilt), R(yaw)), bevel=0.0)
    for i in range(3):
        bx("Slat", "Wood", (-0.4 + i * 0.05, 0.31 + i * 0.01, 0.12 + i * 0.12), (0.62, 0.025, 0.09), rot=(R(6 - i * 3), R(-4 + i * 4), R(8 + i * 5)), bevel=0.0)
    # loose planks of varied length, thickness and wood tone, some propped on others, ends cut square
    planks = [((-0.7, -0.05, 0.12), (0.55, 0.45, 0.30), 0.12, "Wood"), ((-0.55, 0.35, 0.16), (0.30, -0.35, 0.22), 0.10, "WoodDark"),
              ((0.55, 0.50, 0.08), (-0.35, -0.55, 0.14), 0.12, "Wood"), ((-0.15, 0.55, 0.30), (0.6, -0.05, 0.06), 0.09, "WoodDark"),
              ((0.8, -0.2, 0.06), (0.1, 0.35, 0.34), 0.11, "Wood"), ((-0.3, -0.55, 0.05), (0.7, -0.25, 0.20), 0.09, "WoodDark")]
    for a_, b_, w, role in planks:
        beam("Plank", role, a_, b_, w)
    for k in range(4):   # splinters / short offcuts
        bx("Offcut", "Wood", (rnd.uniform(-0.7, 0.7), rnd.uniform(-0.6, 0.6), 0.05), (rnd.uniform(0.18, 0.35), 0.07, 0.03), rot=(0, R(rnd.uniform(-10, 10)), R(rnd.uniform(0, 180))), bevel=0.0)
    # canvas scrap: two lumpy folds, burlap tan (never white), strapped with rope
    C.blob("Canvas", "Burlap", (0.1, 0.1, 0.34), (0.4, 0.26, 0.06), seed=4, detail=2, noise=0.1)
    C.blob("CanvasB", "Burlap", (0.38, 0.0, 0.27), (0.24, 0.18, 0.05), seed=7, detail=2, noise=0.12)
    bx("Strap", "Rope", (0.15, 0.1, 0.41), (0.04, 0.5, 0.015), rot=(0, 0, R(30)), bevel=0)
    cyl("Coil", "Rope", (-0.55, -0.45, 0.04), 0.14, 0.07, seg=10)
    for o in bpy.data.objects:   # sawn timber reads as flat faces with crisp edges, not pillows
        if o.name.split(".")[0] in ("Plank", "Slat", "Post", "Base", "BaseHalf", "Offcut", "Strap"):
            for pl in o.data.polygons: pl.use_smooth = False
    return fin("tp")


def sign_board():
    """Gate-yard notice board on two posts: 'LOAD'/'BAY' style painted stripes, no text."""
    for s in (-1, 1):
        cyl("Post", "Wood", (s * 0.9, 0, 0.9), 0.06, 1.8, seg=6)
    bx("Board", "Cream", (0, 0.0, 1.45), (1.9, 0.05, 0.7), bevel=0.01)
    bx("Frame", "WoodDark", (0, -0.03, 1.45), (2.0, 0.03, 0.8), bevel=0.01)
    for k in range(4):
        bx("Stripe", "RedPaint", (-0.6 + k * 0.4, 0.03, 1.45), (0.14, 0.02, 0.62), rot=(0, 0, R(20)), bevel=0)
    return fin("sb")


BUILDERS = {
    "Own_Prop_Pallet_01": pallet, "Own_Prop_PalletLoad_01": pallet_load, "Own_Prop_CargoStack_01": cargo_stack,
    "Own_Prop_TyreStack_01": tyre_stack, "Own_Prop_TyreStops_01": tyre_stops, "Own_Prop_WheelStop_01": wheel_stop,
    "Own_Prop_BayCanopy_01": canopy, "Own_Prop_LoadingRamp_01": loading_ramp, "Own_Prop_FireBarrel_01": fire_barrel,
    "Own_Prop_TarpFold_01": tarp_sheet, "Own_Prop_YardBoard_01": sign_board,
}

if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []   # optional asset names: rebuild just those
    C.run_assets({k: v for k, v in BUILDERS.items() if not only or k in only}, "BaseCamp")
