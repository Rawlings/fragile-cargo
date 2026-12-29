"""Village life props: villagers, animals, laundry, parcel depot, stall, net / smoke racks, sawdust, timber cart.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_village.py
Visual only, chunky; materials are roles (see OwnAssets.cs). Origin on the ground. Built facing Blender +Y (= Unity +Z after export)."""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import props_camp as P
import props_barrels as B
from props_camp import bx, cyl, beam, fin

C.PALETTE.update(Skin=(0.45, 0.24, 0.14), Olive=(0.25, 0.29, 0.16), RedPaint=(0.55, 0.14, 0.10), White=(0.86, 0.84, 0.78), Fish=(0.70, 0.74, 0.76), Lamp=(0.95, 0.78, 0.40))
R = math.radians


def ball(n, role, c, r, seed=0, noise=0.03, detail=2):
    return C.blob(n, role, c, r if isinstance(r, tuple) else (r, r, r), seed=seed, detail=detail, noise=noise)


def limb(a, b, t, role):
    beam("Limb", role, a, b, t, bevel=t * 0.28)


def head(x, y, z, hat):
    ball("Head", "Skin", (x, y, z), 0.15, noise=0.02)
    ball("Hair", "Dark", (x, y - 0.035, z + 0.035), (0.155, 0.145, 0.13), noise=0.04)
    for s in (-1, 1):
        bx("Eye", "Dark", (x + s * 0.055, y + 0.142, z + 0.01), (0.028, 0.012, 0.028), bevel=0)
    if hat == "straw":
        cyl("Brim", "Rope", (x, y - 0.01, z + 0.11), 0.29, 0.03, seg=12)
        cyl("Crown", "Rope", (x, y - 0.01, z + 0.17), 0.14, 0.12, seg=10, bevel=0.03)
        cyl("Band", "WoodDark", (x, y - 0.01, z + 0.14), 0.146, 0.035, seg=10)
    elif hat == "cap":
        ball("Cap", hat_colour(x), (x, y - 0.005, z + 0.09), (0.165, 0.17, 0.11), noise=0.01)
        bx("Peak", hat_colour(x), (x, y + 0.17, z + 0.085), (0.16, 0.12, 0.025))
    elif hat == "scarf":
        ball("Scarf", "RedPaint", (x, y - 0.025, z + 0.06), (0.175, 0.17, 0.13), noise=0.03)


def hat_colour(_):
    return "Teal"


def torso(y, z, shirt, lean=0.0):
    """Hips at (0, y, z); returns the neck point."""
    top = (0, y + math.sin(lean) * 0.55, z + math.cos(lean) * 0.55)
    beam("Torso", shirt, (0, y, z), top, 0.001)
    mid = (0, (y + top[1]) / 2, (z + top[2]) / 2)
    bx("Chest", shirt, mid, (0.40, 0.25, 0.56), rot=(-lean, 0, 0), bevel=0.09)
    bx("Belt", "WoodDark", (0, y, z + 0.02), (0.37, 0.25, 0.09), rot=(-lean, 0, 0), bevel=0.02)
    return top


def legs_standing(trousers, spread=0.11, stride=0.0):
    for s in (-1, 1):
        limb((s * 0.1, 0, 0.88), (s * spread, s * stride, 0.10), 0.16, trousers)
        bx("Boot", "Dark", (s * spread, s * stride + 0.05, 0.065), (0.15, 0.28, 0.13), bevel=0.04)


MOVING = []  # objects of the part that moves in game (exported as its own file, in the body's frame)


def moving(build):
    import bpy
    before = set(bpy.data.objects)
    build()
    MOVING.extend(o for o in bpy.data.objects if o not in before)


def arm(s, elbow, hand, shirt, shoulder):
    sh = (s * 0.24, shoulder[1], shoulder[2] - 0.08)
    limb(sh, elbow, 0.11, shirt)
    limb(elbow, hand, 0.085, "Skin")
    ball("Hand", "Skin", hand, 0.065, detail=1)


def villager_wave():
    legs_standing("WoodDark", 0.13)
    n = torso(0, 0.88, "Orange")
    head(0, n[1], n[2] + 0.17, "straw")
    moving(lambda: arm(1, (0.47, 0.04, 1.42), (0.45, 0.1, 1.80), "Orange", n))
    arm(-1, (-0.31, 0.02, 1.07), (-0.30, 0.12, 0.82), "Orange", n)


def villager_sit():
    """Sits on its own crate, so it can go anywhere."""
    bx("Crate", "Wood", (0, -0.05, 0.22), (0.48, 0.42, 0.44), bevel=0.02)
    for s in (-1, 1):
        limb((s * 0.1, -0.02, 0.53), (s * 0.15, 0.40, 0.54), 0.17, "Olive")
        limb((s * 0.15, 0.40, 0.54), (s * 0.16, 0.45, 0.1), 0.13, "Olive")
        bx("Boot", "Dark", (s * 0.16, 0.51, 0.065), (0.15, 0.27, 0.13), bevel=0.04)
    n = torso(-0.06, 0.52, "Teal", R(6))
    head(0, n[1], n[2] + 0.17, "scarf")
    for s in (-1, 1):
        arm(s, (s * 0.30, 0.10, 0.80), (s * 0.10, 0.34, 0.74), "Teal", n)
    cyl("Bowl", "Cream", (0, 0.37, 0.72), 0.11, 0.07, seg=10, bevel=0.01)
    return fin("vs")


def villager_carry():
    legs_standing("Olive", 0.12, 0.22)
    n = torso(0, 0.88, "RedPaint", R(6))
    head(0, n[1], n[2] + 0.17, "cap")
    bx("Parcel", "Burlap", (0, 0.40, 1.13), (0.46, 0.34, 0.34), bevel=0.04)
    bx("Twine", "Rope", (0, 0.40, 1.13), (0.475, 0.05, 0.355), bevel=0.004)
    for s in (-1, 1):
        arm(s, (s * 0.32, 0.09, 1.10), (s * 0.24, 0.38, 0.99), "RedPaint", n)
    return fin("vc")


def villager_work():
    """Bent forward, both hands on a saw held low in front."""
    legs_standing("WoodDark", 0.15, 0.2)
    n = torso(0, 0.88, "Cream", R(28))
    head(0, n[1] + 0.05, n[2] + 0.14, "straw")
    def saw():
        for s in (-1, 1):
            arm(s, (s * 0.30, 0.34, 1.05), (s * 0.07, 0.58, 0.93), "Cream", n)
        bx("SawBlade", "Metal", (0, 0.96, 0.9), (0.02, 0.62, 0.13), bevel=0)
        bx("SawGrip", "RedPaint", (0, 0.62, 0.93), (0.06, 0.12, 0.13))
    moving(saw)


def chicken(body, peck):
    for s in (-1, 1):
        limb((s * 0.06, 0, 0.17), (s * 0.065, 0.02, 0.0), 0.025, "Orange")
        bx("Toe", "Orange", (s * 0.065, 0.05, 0.012), (0.05, 0.1, 0.02), bevel=0)
    ball("Body", body, (0, -0.02, 0.25), (0.13, 0.19, 0.125), seed=3)
    ball("Tail", body if body != "White" else "Cream", (0, -0.21, 0.33), (0.05, 0.08, 0.1), seed=5, detail=1)
    hy, hz = (0.25, 0.14) if peck else (0.16, 0.47)
    limb((0, 0.11, 0.29), (0, hy - 0.01, hz), 0.08, body)
    ball("Head", body, (0, hy, hz), 0.072, detail=1)
    bx("Comb", "RedPaint", (0, hy, hz + 0.08), (0.025, 0.08, 0.05))
    bx("Beak", "Orange", (0, hy + 0.085, hz - 0.01), (0.035, 0.07, 0.035), bevel=0.008)


def chickens():
    """A small flock of three (one draw per material)."""
    rnd = random.Random(4)
    import bpy
    for (x, y, yaw, col, peck) in ((0.0, 0.0, 0, "White", False), (0.62, 0.35, 130, "Rust", True), (-0.45, 0.6, -70, "Cream", True)):
        before = set(bpy.data.objects)
        chicken(col, peck)
        bpy.context.view_layer.update()
        from mathutils import Matrix
        M = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(R(yaw), 4, 'Z')
        for o in set(bpy.data.objects) - before:
            o.matrix_world = M @ o.matrix_world
    return fin("ch")


def dog():
    ball("Body", "Rope", (0, -0.05, 0.19), (0.19, 0.4, 0.18), seed=2)
    ball("Haunch", "Rope", (0.02, -0.33, 0.19), (0.21, 0.19, 0.19), seed=4)
    ball("Head", "Rope", (0, 0.43, 0.28), (0.14, 0.15, 0.13), seed=6)
    bx("Muzzle", "Cream", (0, 0.57, 0.24), (0.11, 0.14, 0.09), bevel=0.03)
    bx("Nose", "Dark", (0, 0.645, 0.265), (0.05, 0.03, 0.04))
    for s in (-1, 1):
        bx("Ear", "WoodDark", (s * 0.11, 0.39, 0.37), (0.06, 0.09, 0.14), rot=(0, R(s * 30), 0), bevel=0.025)
        bx("Eye", "Dark", (s * 0.06, 0.562, 0.32), (0.028, 0.015, 0.028), bevel=0)
        limb((s * 0.1, 0.22, 0.09), (s * 0.11, 0.62, 0.045), 0.09, "Cream")
    limb((0.12, -0.45, 0.1), (0.38, -0.25, 0.04), 0.07, "Rope")
    return fin("dg")


def depot():
    """Parcel depot: the place a package is collected. Open front (+Y), counter, shelves of parcels, pitched tin roof, lamp, painted parcel board."""
    w, d, h = 3.6, 2.0, 2.45
    for s in (-1, 1):
        cyl("PostF", "WoodDark", (s * w / 2, d / 2, h / 2), 0.09, h, seg=8, bevel=0.015)
        cyl("PostB", "WoodDark", (s * w / 2, -d / 2, (h - 0.35) / 2), 0.09, h - 0.35, seg=8, bevel=0.015)
        bx("SideRail", "Wood", (s * w / 2, 0, 1.0), (0.08, d, 0.1))
    for k in range(7):
        bx("BackBoard", "Wood" if k % 3 else "WoodDark", (0, -d / 2, 0.22 + k * 0.29), (w, 0.07, 0.265))
    rnd = random.Random(11)
    for z in (0.95, 1.48):
        bx("Shelf", "WoodDark", (0, -d / 2 + 0.24, z), (w - 0.2, 0.42, 0.06))
        x = -w / 2 + 0.35
        while x < w / 2 - 0.35:
            sx, sz = rnd.uniform(0.28, 0.46), rnd.uniform(0.2, 0.38)
            bx("Parcel", rnd.choice(("Burlap", "Cream", "Burlap", "Teal", "RedPaint")), (x, -d / 2 + 0.26, z + 0.03 + sz / 2), (sx, 0.3, sz), bevel=0.02)
            bx("Twine", "Rope", (x, -d / 2 + 0.26, z + 0.03 + sz / 2), (0.035, 0.315, sz + 0.012), bevel=0)
            x += sx + rnd.uniform(0.08, 0.18)
    # counter across the right two thirds; the left third is the way in
    bx("CounterTop", "Wood", (0.55, d / 2 - 0.15, 1.02), (2.5, 0.5, 0.08), bevel=0.015)
    for k in range(9):
        bx("CounterBoard", "WoodDark" if k % 2 else "Wood", (-0.56 + k * 0.278, d / 2 - 0.12, 0.5), (0.25, 0.06, 0.96))
    bx("ScalePan", "Metal", (0.05, d / 2 - 0.15, 1.12), (0.34, 0.3, 0.04))
    bx("OnScale", "Burlap", (0.05, d / 2 - 0.15, 1.26), (0.26, 0.22, 0.24), bevel=0.03)
    bx("Ledger", "RedPaint", (1.25, d / 2 - 0.12, 1.085), (0.36, 0.26, 0.05))
    # roof: corrugated sheets falling to the back
    tilt = math.atan2(0.35, d)
    for k in range(10):
        bx("Sheet", "Rust" if k in (2, 7) else "Metal", (-w / 2 - 0.1 + k * (w + 0.2) / 9, 0, h - 0.11 + (k % 2) * 0.025), ((w + 0.2) / 9 + 0.03, d + 0.75, 0.045), rot=(tilt, 0, 0), bevel=0.006)
    bx("Fascia", "WoodDark", (0, d / 2 + 0.03, h - 0.1), (w + 0.2, 0.09, 0.14))
    # hanging board with a painted parcel (no lettering, reads as "parcels here")
    for s in (-1, 1):
        cyl("Hanger", "Dark", (s * 0.42, d / 2 + 0.09, h - 0.22), 0.012, 0.2, seg=4)
    bx("Board", "Cream", (0, d / 2 + 0.09, h - 0.55), (1.15, 0.07, 0.5), bevel=0.02)
    bx("IconBox", "Orange", (0, d / 2 + 0.135, h - 0.55), (0.42, 0.02, 0.34), bevel=0)
    bx("IconTapeV", "WoodDark", (0, d / 2 + 0.148, h - 0.55), (0.07, 0.01, 0.34), bevel=0)
    bx("IconTapeH", "WoodDark", (0, d / 2 + 0.148, h - 0.49), (0.42, 0.01, 0.055), bevel=0)
    cyl("Lamp", "Lamp", (-w / 2 + 0.22, d / 2 + 0.06, 1.85), 0.075, 0.18, seg=8)
    cyl("LampCap", "Dark", (-w / 2 + 0.22, d / 2 + 0.06, 1.96), 0.1, 0.035, seg=8)
    return fin("dp")


def laundry():
    w = 4.2
    for s in (-1, 1):
        cyl("Pole", "WoodDark", (s * w / 2, 0, 1.0), 0.065, 2.0, seg=6)
        for k in (-1, 1):
            beam("Fork", "WoodDark", (s * w / 2, 0, 1.9), (s * w / 2 + k * 0.13, 0, 2.14), 0.05)
    sag = lambda x: 2.02 - 0.22 * (1 - (2 * x / w) ** 2)
    xs = [-w / 2 + w * k / 8 for k in range(9)]
    for a, b in zip(xs, xs[1:]):
        beam("Line", "Rope", (a, 0, sag(a)), (b, 0, sag(b)), 0.022)
    for x, cw, ch, role, kind in ((-1.55, 0.55, 0.75, "RedPaint", "shirt"), (-0.75, 0.66, 0.95, "White", "sheet"), (0.05, 0.42, 0.85, "Teal", "trousers"),
                                  (0.75, 0.55, 0.6, "Orange", "shirt"), (1.5, 0.5, 0.9, "Cream", "sheet")):
        z = sag(x) - 0.01
        if kind == "trousers":
            bx("Waist", role, (x, 0, z - 0.12), (cw, 0.04, 0.24))
            for s in (-1, 1):
                bx("Leg", role, (x + s * 0.12, 0, z - 0.52), (0.17, 0.035, 0.6))
        else:
            bx("Cloth", role, (x, 0, z - ch / 2), (cw, 0.04, ch), rot=(R(7 if x > 0 else -6), 0, 0))
            if kind == "shirt":
                for s in (-1, 1):
                    bx("Sleeve", role, (x + s * (cw / 2 + 0.06), 0, z - 0.2), (0.15, 0.035, 0.38), rot=(0, R(-s * 35), 0))
        for s in (-1, 1):
            bx("Peg", "Wood", (x + s * cw * 0.3, 0, z + 0.02), (0.035, 0.07, 0.09), bevel=0)
    return fin("ld")


def stall():
    for sx in (-1, 1):
        for sy, h in ((1, 2.0), (-1, 2.35)):
            cyl("Post", "WoodDark", (sx * 1.15, sy * 0.65, h / 2), 0.05, h, seg=6)
    for k in range(6):
        bx("Awning", "RedPaint" if k % 2 else "Cream", (-1.05 + k * 0.42, 0, 2.17), (0.43, 1.65, 0.045), rot=(R(-14), 0, 0), bevel=0.008)
        bx("Valance", "RedPaint" if k % 2 else "Cream", (-1.05 + k * 0.42, 0.81, 1.87), (0.36, 0.035, 0.2))
    bx("Counter", "Wood", (0, 0.25, 0.85), (2.3, 0.8, 0.07))
    bx("Skirt", "Burlap", (0, 0.62, 0.55), (2.25, 0.04, 0.55))
    rnd = random.Random(9)
    for k, role in enumerate(("Orange", "Leaf", "Flower", "RedPaint")):
        x = -0.83 + k * 0.555
        bx("Tray", "WoodDark", (x, 0.3, 0.93), (0.48, 0.6, 0.1))
        for i in range(11):
            r = 0.075 if i < 8 else 0.07
            px = x + (i % 2 - 0.5) * 0.2 if i < 8 else x + (i - 9) * 0.1
            py = 0.3 + ((i // 2) - 1.5) * 0.13 if i < 8 else 0.3
            ball("Fruit", role, (px, py, 1.02 if i < 8 else 1.11), r, seed=rnd.randrange(99), detail=1, noise=0.06)
    for i in range(7):
        ball("Banana", "Flower", (-1.15 + 0.03 * (i % 3), 0.66, 1.75 - i * 0.07), (0.06, 0.06, 0.13), seed=i, detail=1)
    return fin("st")


def net_rack():
    for s in (-1, 1):
        for k in (-1, 1):
            beam("Leg", "WoodDark", (s * 1.5, k * 0.4, 0), (s * 1.5, -k * 0.06, 1.95), 0.07)
    cyl("Pole", "Wood", (0, 0, 1.86), 0.045, 3.3, axis='X', seg=6)
    n = 14
    pt = lambda i, j: (-1.3 + 2.6 * i / n, 0.05 + 0.33 * (j / 6) + 0.05 * math.sin(i * 1.3 + j), 1.86 - 1.45 * (j / 6) - 0.14 * math.sin(math.pi * i / n) * (j / 6))
    for i in range(n + 1):
        for j in range(6):
            beam("Net", "Rope", pt(i, j), pt(i, j + 1), 0.014)
    for j in range(1, 7):
        for i in range(n):
            beam("Net", "Rope", pt(i, j), pt(i + 1, j), 0.014)
    for i in range(0, n + 1, 2):
        ball("Float", "Orange", pt(i, 6), 0.055, detail=1)
    return fin("nr")


def smoke_rack():
    for s in (-1, 1):
        for k in (-1, 1):
            cyl("Leg", "WoodDark", (s * 0.85, k * 0.4, 0.55), 0.045, 1.1, seg=6)
    for z in (0.75, 1.08):
        for k in (-1, 1):
            cyl("Rail", "Wood", (0, k * 0.4, z), 0.035, 1.9, axis='X', seg=6)
    for i in range(9):
        x = -0.76 + i * 0.19
        cyl("Stick", "Wood", (x, 0, 1.11), 0.018, 0.86, axis='Y', seg=5)
        ball("Fish", "Rust" if i % 3 else "Fish", (x, -0.12 + 0.12 * (i % 3), 1.14), (0.065, 0.22, 0.04), seed=i, detail=1)
    for k in range(5):
        a = k * 1.256
        beam("Ember", "Dark", (math.cos(a) * 0.3, math.sin(a) * 0.3, 0.05), (0, 0, 0.14), 0.09)
    ball("Glow", "Orange", (0, 0, 0.09), (0.16, 0.16, 0.07), detail=1)
    return fin("sr")


def sawdust():
    for i, (x, y, rx, h) in enumerate(((0, 0, 0.95, 0.55), (0.75, 0.3, 0.55, 0.3), (-0.6, -0.35, 0.5, 0.26))):
        import bpy
        seen = set(bpy.data.objects)
        B.lathe("Heap", "Rope", [(rx, 0.0), (rx * 0.82, h * 0.28), (rx * 0.45, h * 0.72), (0.06, h)], 11, cap_bottom=False, cap_top=True)
        new = [o for o in bpy.data.objects if o not in seen]
        for o in new: o.location = (x, y, 0)
    rnd = random.Random(3)
    for i in range(14):
        bx("Offcut", rnd.choice(("Wood", "WoodDark")), (rnd.uniform(-1.3, 1.3), rnd.uniform(-1.0, 1.0), 0.04), (rnd.uniform(0.2, 0.55), 0.11, 0.07), rot=(0, 0, rnd.uniform(0, 3.1)), bevel=0.0)
    return fin("sd")


def timber_cart():
    for s in (-1, 1):
        cyl("Wheel", "WoodDark", (s * 0.75, 0, 0.45), 0.45, 0.12, axis='X', seg=14, bevel=0.02)
        cyl("Hub", "Metal", (s * 0.83, 0, 0.45), 0.09, 0.08, axis='X', seg=8)
        bx("Frame", "Wood", (s * 0.52, 0, 0.62), (0.12, 2.3, 0.12))
        beam("Shaft", "Wood", (s * 0.4, 1.1, 0.62), (s * 0.3, 2.1, 0.12), 0.08)
        for k in (-1, 1):
            bx("Stake", "WoodDark", (s * 0.62, k * 0.8, 0.95), (0.08, 0.1, 0.65))
    cyl("Axle", "Metal", (0, 0, 0.45), 0.05, 1.6, axis='X', seg=6)
    for x, z in ((-0.36, 0.86), (0.0, 0.86), (0.36, 0.86), (-0.18, 1.16), (0.18, 1.16)):
        cyl("Log", "Bark", (x, -0.1, z), 0.17, 2.5, axis='Y', seg=10, bevel=0.02)
        for e in (-1, 1):
            cyl("End", "WoodEnd", (x, -0.1 + e * 1.252, z), 0.14, 0.012, axis='Y', seg=10)
    return fin("tc")


def part(build, keep_moving):
    """Build the whole figure, ground it as one, then keep only the body or only the moving part, so both files share one origin."""
    def run():
        import bpy
        from mathutils import Vector
        MOVING.clear()
        build()
        bpy.context.view_layer.update()
        pts = [o.matrix_world @ v.co for o in bpy.data.objects if o.type == 'MESH' for v in o.data.vertices]
        off = Vector(((min(p.x for p in pts) + max(p.x for p in pts)) / 2, (min(p.y for p in pts) + max(p.y for p in pts)) / 2, min(p.z for p in pts)))
        for o in [o for o in bpy.data.objects if (o in MOVING) != keep_moving]:
            bpy.data.objects.remove(o)
        o = fin("part")
        o.location -= off
        bpy.context.view_layer.update()
        bpy.ops.object.transform_apply(location=True)
        return o
    return run


PARTS = {
    "Own_Prop_VillagerWave_01": part(villager_wave, False), "Own_Prop_VillagerWaveArm_01": part(villager_wave, True),
    "Own_Prop_VillagerWork_01": part(villager_work, False), "Own_Prop_VillagerWorkArms_01": part(villager_work, True),
}

BUILDERS = {
    "Own_Prop_VillagerSit_01": villager_sit, "Own_Prop_VillagerCarry_01": villager_carry,
    "Own_Prop_Chickens_01": chickens, "Own_Prop_Dog_01": dog, "Own_Prop_ParcelDepot_01": depot,
    "Own_Prop_Laundry_01": laundry, "Own_Prop_FruitStall_01": stall, "Own_Prop_NetRack_01": net_rack, "Own_Prop_SmokeRack_01": smoke_rack,
    "Own_Prop_Sawdust_01": sawdust, "Own_Prop_TimberCart_01": timber_cart,
}

if __name__ == "__main__":
    C.PALETTE.update(WoodEnd=(0.66, 0.52, 0.33))
    C.run_assets(BUILDERS, "Village")
    # the split figures: same export, but no per-file re-grounding
    ground, C.ground = C.ground, lambda o: None
    manifest = f"{C.root()}/Assets/_Project/Art/Own/Village/manifest.json"
    done = json.load(open(manifest))
    C.run_assets(PARTS, "Village")
    done.update(json.load(open(manifest)))
    json.dump(done, open(manifest, "w"), indent=1)
    C.ground = ground
