"""Harbour landmarks: warehouse with brick chimney, jib crane with hanging crate, stacked shipping containers, long pier section with lamps.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_harbour.py
Original shapes. Roles: Wood WoodDark RedPaint Cream White Orange Metal Rust Olive Dark Rope Lamp. Chunky, <= 4k tris each, visual only (no colliders in art).
Orientation (Blender): the working face (doors / jib reach / pier tip) points -Y; Unity front is +Z after export."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
from mathutils import Vector


def prism_roof(name, role, x0, x1, y0, y1, z_eave, z_ridge, over=0.5, thick=0.18):
    """Gable roof running along X: two sloped slabs + ridge cap."""
    cy = (y0 + y1) / 2; half = (y1 - y0) / 2 + over; rise = z_ridge - z_eave
    ang = math.atan2(rise, (y1 - y0) / 2); ln = math.hypot((y1 - y0) / 2 + over * 0.9, rise)
    for s in (-1, 1):
        C.box(f"{name}{s}", role, ((x0 + x1) / 2, cy + s * (y1 - y0) / 4, (z_eave + z_ridge) / 2 + 0.05), (x1 - x0 + over * 2, ln, thick), bevel=0.03, rot=(-s * ang, 0, 0))
    C.box(name + "Ridge", "Dark", ((x0 + x1) / 2, cy, z_ridge + 0.1), (x1 - x0 + over * 2 + 0.1, 0.5, 0.2), bevel=0.04)


def gable_end(name, role, x, y0, y1, z0, z1):
    """Triangle wall piece closing a gable at plane x."""
    bm = bmesh.new(); cy = (y0 + y1) / 2
    a = bm.verts.new((x, y0, z0)); b = bm.verts.new((x, y1, z0)); c = bm.verts.new((x, cy, z1))
    bm.faces.new((a, b, c)); bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=0.2); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return C.new_obj(name, bm, role, smooth=False)


def tapered(name, role, z0, z1, r0, r1, seg=8, cx=0, cy=0, bevel=0):
    bm = bmesh.new(); rings = []
    for z, r in ((z0, r0), (z1, r1)):
        rings.append([bm.verts.new((cx + r * math.cos(2 * math.pi * i / seg + math.pi / seg), cy + r * math.sin(2 * math.pi * i / seg + math.pi / seg), z)) for i in range(seg)])
    for i in range(seg):
        bm.faces.new((rings[0][i], rings[0][(i + 1) % seg], rings[1][(i + 1) % seg], rings[1][i]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return C.new_obj(name, bm, role, smooth=False)


def warehouse():
    X, Y, H, R = 18.0, 10.0, 5.2, 8.4  # footprint x,y, eave, ridge
    C.box("Floor", "Rock", (0, 0, 0.25), (X + 1.4, Y + 1.4, 0.5), bevel=0.05)
    C.box("Walls", "WoodDark", (0, 0, 0.5 + H / 2 - 0.25), (X, Y, H - 0.5), bevel=0.04)
    rn = random.Random(9); tones = ["Wood", "WoodEnd", "Wood", "Cream", "Wood", "DeadWood"]
    nb = int((X - 0.6) / 0.62)
    for side in (-1, 1):
        for k in range(nb):
            bx = -X / 2 + 0.6 + k * 0.62 + 0.3
            if side == -1 and -5.0 < bx < 0.6: continue   # leave the big door opening clear
            C.box("Plank", tones[rn.randrange(len(tones))], (bx, side * (Y / 2 + 0.02), 0.5 + (H - 0.5) / 2 + 0.3 * rn.uniform(-0.1, 0.1)), (0.55, 0.07, H - 0.9), bevel=0.0)
    for side in (-1, 1):
        for k in range(int((Y - 0.6) / 0.62)):
            by = -Y / 2 + 0.6 + k * 0.62 + 0.3
            C.box("PlankE", tones[rn.randrange(len(tones))], (side * (X / 2 + 0.02), by, 0.5 + (H - 0.5) / 2 - 0.4), (0.07, 0.55, H - 1.6), bevel=0.0)
    for wx in (3.0, 7.0):   # rust streaks under the windows
        C.box("Streak", "Rust", (wx - 0.3, -Y / 2 - 0.1, 2.6), (0.12, 0.04, 0.9), bevel=0.0)
        C.box("Streak", "Rust", (wx + 0.35, -Y / 2 - 0.1, 2.9), (0.08, 0.04, 0.6), bevel=0.0)
    C.box("Stripe", "RedPaint", (0, -Y / 2 - 0.09, 4.9), (X, 0.06, 0.3), bevel=0.0)
    C.box("StripeB", "RedPaint", (0, Y / 2 + 0.09, 4.9), (X, 0.06, 0.3), bevel=0.0)
    C.box("BaseBand", "WoodDark", (0, 0, 1.0), (X + 0.15, Y + 0.15, 1.0), bevel=0.03)
    # corner posts + horizontal siding battens (chunky relief)
    for sx in (-1, 1):
        for sy in (-1, 1):
            C.box("Post", "Cream", (sx * X / 2, sy * Y / 2, 0.5 + H / 2 - 0.25), (0.45, 0.45, H - 0.5), bevel=0.03)
    for k in range(5):
        z = 1.9 + k * 0.62
        C.box("BattenF", "WoodDark", (0, -Y / 2 - 0.04, z), (X - 0.3, 0.08, 0.1), bevel=0.01)
        C.box("BattenB", "WoodDark", (0, Y / 2 + 0.04, z), (X - 0.3, 0.08, 0.1), bevel=0.01)
    prism_roof("Roof", "RedPaint", -X / 2, X / 2, -Y / 2, Y / 2, H, R, over=0.7)
    for sx in (-1, 1):
        gable_end("Gable", "Wood", sx * (X / 2 - 0.05), -Y / 2, Y / 2, H - 0.05, R - 0.05)
    # big sliding door on the working face (-Y), orange frame + dark opening + overhead beam and winch hoist
    C.box("DoorFrame", "Orange", (-2.2, -Y / 2 - 0.08, 2.4), (5.2, 0.2, 4.0), bevel=0.03)
    C.box("DoorHole", "Dark", (-2.2, -Y / 2 - 0.2, 2.3), (4.4, 0.12, 3.6), bevel=0.0)
    C.box("DoorBrace", "Orange", (-2.2, -Y / 2 - 0.28, 2.3), (4.4, 0.1, 0.2), bevel=0.0, rot=(0, math.atan2(3.4, 4.2), 0))
    C.box("DoorBrace2", "Orange", (-2.2, -Y / 2 - 0.28, 2.3), (4.4, 0.1, 0.2), bevel=0.0, rot=(0, -math.atan2(3.4, 4.2), 0))
    # smaller side door and windows with shutters
    C.box("Door2", "Dark", (5.5, -Y / 2 - 0.08, 1.4), (1.3, 0.14, 2.1), bevel=0.02)
    for wx in (3.0, 7.0):
        C.box("Win", "Lamp", (wx, -Y / 2 - 0.07, 3.6), (1.1, 0.1, 0.9), bevel=0.02)
        for s in (-1, 1): C.box("Shutter", "Orange", (wx + s * 0.7, -Y / 2 - 0.09, 3.6), (0.4, 0.1, 0.95), bevel=0.02)
    # loading platform and steps
    C.box("Dock", "WoodDark", (-2.2, -Y / 2 - 1.5, 0.6), (7.0, 2.4, 0.18), bevel=0.03)
    for sx in (-1, 1):
        for sy in (-1, 1):
            C.box("DockLeg", "Wood", (-2.2 + sx * 3.2, -Y / 2 - 1.5 + sy * 1.0, 0.3), (0.3, 0.3, 0.6), bevel=0.02)
    # awning over the door on posts
    C.box("Awning", "RedPaint", (-2.2, -Y / 2 - 1.7, 4.7), (6.6, 3.0, 0.12), bevel=0.03, rot=(0.12, 0, 0))
    for sx in (-1, 1): C.box("AwnPost", "WoodDark", (-2.2 + sx * 3.1, -Y / 2 - 2.9, 2.5), (0.22, 0.22, 4.6), bevel=0.02)
    # brick chimney at the back gable, tapered, with cap and soot band
    tapered("Chimney", "Rust", 0.0, 11.2, 0.95, 0.62, seg=4, cx=X / 2 - 2.0, cy=Y / 2 - 1.0)
    for k in range(5):
        C.box("Course", "WoodDark", (X / 2 - 2.0, Y / 2 - 1.0, 2.0 + k * 1.8), (2.0 - k * 0.16, 2.0 - k * 0.16, 0.14), bevel=0.01)
    C.box("ChimneyCap", "Dark", (X / 2 - 2.0, Y / 2 - 1.0, 11.35), (1.7, 1.7, 0.35), bevel=0.04)
    # roof vent box and lantern on the ridge
    C.box("RidgeLamp", "Lamp", (-X / 2 + 0.8, -Y / 2 - 0.9, 4.45), (0.35, 0.35, 0.45), bevel=0.04)
    return C.join_all("w")


def crane():
    """Orange jib crane on a stone-weighted base: A-frame mast, long jib over the water (-Y), tie rod, hook and hanging crate."""
    C.box("Base", "Rock", (0, 0, 0.45), (5.0, 5.0, 0.9), bevel=0.06)
    for sx in (-1, 1):
        for sy in (-1, 1):
            C.box("Chock", "Metal", (sx * 2.5, sy * 2.5, 1.0), (0.5, 0.5, 0.3), bevel=0.03)
    # A-frame legs
    for sx in (-1, 1):
        C.box("Leg", "Orange", (sx * 0.9, 0.5, 5.6), (0.42, 0.42, 10.2), bevel=0.04, rot=(0, sx * 0.1, 0.0))
    for z in (2.2, 4.8, 7.4):
        C.box("Brace", "Orange", (0, 0.5, z), (2.2 - z * 0.04, 0.3, 0.26), bevel=0.03)
    for z0, z1 in ((0.9, 2.2), (2.2, 4.8), (4.8, 7.4)):
        strut("Cross", "Metal", (-0.9, 0.5, z0), (0.9, 0.5, z1), 0.16)
    # turntable + cab
    C.cylinder("Turn", "Metal", (0, 0.5, 10.7), 1.2, 0.5, seg=12, bevel=0.03)
    C.box("Cab", "Cream", (0.0, 1.3, 11.4), (1.8, 1.8, 1.4), bevel=0.05)
    C.box("CabWin", "Lamp", (0, 0.38, 11.5), (1.2, 0.08, 0.6), bevel=0.02)
    C.box("CabRoof", "RedPaint", (0, 1.3, 12.2), (2.1, 2.1, 0.2), bevel=0.04)
    # counterweight
    C.box("Counter", "Rust", (0, 3.4, 11.1), (2.0, 2.0, 1.5), bevel=0.05)
    # jib toward -Y, rising slightly
    L = 15.0
    C.box("Jib", "Orange", (0, 0.5 - L / 2, 12.0 + 0.9), (0.5, L, 0.55), bevel=0.04, rot=(0.12, 0, 0))
    C.box("JibTop", "Orange", (0, 0.5 - L / 2, 12.0 + 0.9 + 0.45), (0.15, L, 0.25), bevel=0.02, rot=(0.12, 0, 0))
    tip = Vector((0, 0.5 - L, 12.0 + 0.9 + L * 0.12))
    # tie rods from a short mast top to jib end and counterweight
    C.box("Tower", "Orange", (0, 0.5, 14.0), (0.5, 0.5, 3.0), bevel=0.04)
    for (p0, p1) in (((0, 0.5, 15.5), (tip.x, tip.y + 0.2, tip.z + 0.2)), ((0, 0.5, 15.5), (0, 4.2, 11.9))):
        strut("Tie", "Metal", p0, p1)
    # trolley, rope, hook block, hanging crate
    hy = tip.y + 1.6; hz = 12.9 + (0.5 - hy) * -0.12
    C.box("Trolley", "Metal", (0, hy, hz - 0.35), (0.7, 0.9, 0.4), bevel=0.03)
    C.cylinder("Rope", "Rope", (0, hy, hz - 3.2), 0.05, 5.4, seg=5, bevel=0)
    C.box("Block", "Dark", (0, hy, hz - 6.0), (0.55, 0.4, 0.5), bevel=0.03)
    for sx in (-1, 1): strut("Sling", "Rope", (0, hy, hz - 6.2), (sx * 0.8, hy, hz - 7.5), 0.07)
    C.box("Crate", "Wood", (0, hy, hz - 8.2), (1.8, 1.8, 1.4), bevel=0.05)
    for k in (-1, 1): C.box("CrateBand", "WoodDark", (0, hy, hz - 8.2 + k * 0.5), (1.9, 1.9, 0.12), bevel=0.01)
    return C.join_all("c")


def strut(name, role, p0, p1, w=0.1):
    a = Vector(p0); b = Vector(p1); d = b - a
    o = C.box(name, role, (0, 0, 0), (w, w, d.length), bevel=0)
    o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); o.location = (a + b) / 2
    return o


def container(name_prefix, role, x, y, z, rot=0.0, L=6.0, W=2.4, H=2.6):
    C.box(f"{name_prefix}Body", role, (x, y, z + H / 2), (L, W, H), bevel=0.04, rot=(0, 0, rot))
    # corrugation ribs on both long sides + door end
    ca, sa = math.cos(rot), math.sin(rot)
    for k in range(-5, 6):
        lx = k * 0.5
        for s in (-1, 1):
            px = x + lx * ca - s * (W / 2 + 0.03) * sa; py = y + lx * sa + s * (W / 2 + 0.03) * ca
            C.box(f"{name_prefix}Rib", "Metal" if role != "Metal" else "Dark", (px, py, z + H / 2), (0.1, 0.07, H - 0.3), bevel=0.0, rot=(0, 0, rot))
    ex, ey = x + (L / 2 + 0.03) * ca, y + (L / 2 + 0.03) * sa
    C.box(f"{name_prefix}Doors", "Dark", (ex, ey, z + H / 2), (0.1, W - 0.2, H - 0.3), bevel=0.0, rot=(0, 0, rot))
    C.box(f"{name_prefix}Bar", "Metal", (ex + 0.05 * ca, ey + 0.05 * sa, z + H / 2), (0.1, 0.12, H - 0.2), bevel=0.0, rot=(0, 0, rot))


def containers():
    """Two rows of stacked shipping containers, 6 m each, three colours: a readable cargo-yard block."""
    container("A", "RedPaint", 0, 0, 0.0)
    container("B", "Olive", 0, 2.7, 0.0)
    container("C", "Orange", 6.2, 0.0, 0.0)
    container("D", "Cream", 0.3, 0.1, 2.65, rot=0.05)
    container("E", "Metal", 6.4, 0.1, 2.65, rot=-0.04)
    container("F", "RedPaint", 3.0, 2.7, 2.65, rot=0.02)
    for sx in (-1, 1):
        C.box("Sleeper", "WoodDark", (3.0 + sx * 4.4, 1.3, -0.05), (0.3, 6.0, 0.2), bevel=0.0)
    return C.join_all("k")


def plume():
    """Stylised smoke column: lumpy blobs rising and widening, drifting +X; origin at the base."""
    for i in range(8):
        t = i / 7.0
        C.blob(f"Puff{i}", "Rock", (t * t * 4.5 + 0.3 * math.sin(i * 2.1), 0.3 * math.cos(i * 1.7), 0.6 + t * 9.5), (0.8 + t * 2.2, 0.8 + t * 2.0, 0.7 + t * 1.6), seed=i, detail=2, noise=0.2)
    return C.join_all("s")


def pier():
    """An intact 16 m pier section along -Y: planked deck, cross beams, 8 pilings with rope-wound caps, handrail with lamp posts."""
    L, W = 16.0, 4.2; top = 1.2
    rnd = random.Random(5)
    for k in range(int(L / 0.4)):
        C.box("Board", "Wood" if k % 3 else "WoodEnd", (0, -k * 0.4 + L / 2 - 0.2, top), (W, 0.37, 0.12), bevel=0.01, rot=(0, 0, rnd.uniform(-0.01, 0.01)))
    for k in range(9):
        y = L / 2 - k * 2.0
        C.box("Beam", "WoodDark", (0, y, top - 0.2), (W + 0.5, 0.34, 0.28), bevel=0.02)
        for sx in (-1, 1):
            p = C.cylinder("Pile", "WoodDark", (sx * (W / 2 + 0.05), y, top / 2 - 0.9), 0.2, top + 1.8 + 0.4, seg=8, bevel=0.0)
            C.box("PileCap", "Rope", (sx * (W / 2 + 0.05), y, top + 0.55), (0.12, 0.12, 0.05), bevel=0)
            if k % 2 == 0:
                C.cylinder("Post", "WoodDark", (sx * (W / 2 - 0.1), y, top + 0.55), 0.1, 1.0, seg=6, bevel=0.0)
    for sx in (-1, 1):
        C.box("Rail", "WoodDark", (sx * (W / 2 - 0.1), 0, top + 0.95), (0.12, L, 0.12), bevel=0.01)
        C.box("Rail2", "WoodDark", (sx * (W / 2 - 0.1), 0, top + 0.5), (0.1, L, 0.1), bevel=0.01)
    # lamp posts at the corners and mid
    for (sx, y) in ((-1, -L / 2 + 0.3), (1, -L / 2 + 0.3), (-1, 0), (1, 0)):
        C.cylinder("LampPole", "Metal", (sx * (W / 2 - 0.1), y, top + 1.9), 0.07, 2.6, seg=6, bevel=0)
        C.box("LampHead", "Lamp", (sx * (W / 2 - 0.1), y, top + 3.3), (0.4, 0.4, 0.4), bevel=0.05)
        C.box("LampCap", "Dark", (sx * (W / 2 - 0.1), y, top + 3.58), (0.55, 0.55, 0.12), bevel=0.02)
    # bollards + cargo at the head
    for sx in (-1, 1): C.cylinder("Bollard", "Metal", (sx * 1.3, -L / 2 + 0.6, top + 0.35), 0.17, 0.5, seg=8, bevel=0.02)
    return C.join_all("p")


if __name__ == "__main__":
    C.run_assets({"Own_Prop_Warehouse_01": warehouse, "Own_Prop_Crane_01": crane, "Own_Prop_Containers_01": containers, "Own_Prop_Pier_01": pier, "Own_Prop_SmokePlume_01": plume}, "Harbour")
