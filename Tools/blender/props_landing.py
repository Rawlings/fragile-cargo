"""River-ride landing (dress6): a roofed landing shed (raised plank deck, stout posts, thatch roof, plank back wall, stacked crates, barrels, sacks, hanging lanterns)
with a timber hoist jib as a tall silhouette, plus a lantern post for the pad corners. No signs, flags or text.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_landing.py
Origin: ground, centre. Open front faces -Y (Blender), back wall at +Y. Roles: Wood WoodDark DeadWood Bark WoodEnd Rope Metal Rust Olive RedPaint Burlap Scrub Lamp Dark."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
from props_raft import tube, lashing
from mathutils import Vector

rnd = random.Random(21)
WX, WY = 13.6, 6.2          # deck footprint
HX, HY = WX / 2, WY / 2
EAVE, RIDGE = 3.4, 4.9


def crate(x, y, z, s, yaw=0.0, role="Wood"):
    c = math.cos(yaw); sn = math.sin(yaw)
    C.box("Crate", role, (x, y, z + s / 2), (s, s, s), bevel=0, rot=(0, 0, yaw))
    for dx in (-1, 1):
        for dy in (-1, 1):
            ox = dx * (s / 2); oy = dy * (s / 2)
            C.box("CPost", "WoodDark", (x + ox * c - oy * sn, y + ox * sn + oy * c, z + s / 2), (0.07, 0.07, s + 0.02), bevel=0, rot=(0, 0, yaw))
    for dz in (0.22, 0.78):   # cross slats on the faces
        C.box("Slat", "WoodDark", (x - sn * (s / 2 + 0.005) * 0, y, z + s * dz), (s + 0.03, s + 0.03, 0.07), bevel=0, rot=(0, 0, yaw))


def barrel(x, y, role, z=0.3, r=0.31, h=0.92):
    C.cylinder("Barrel", role, (x, y, z + h / 2), r, h, seg=10, bevel=0)
    for dz in (0.22, 0.7): C.cylinder("Hoop", "Metal", (x, y, z + dz), r + 0.012, 0.05, seg=10, bevel=0)


def lantern(x, y, z_top, drop=0.8):
    tube("Chain", "Metal", [(x, y, z_top), (x, y, z_top - drop)], 0.012, seg=4, smooth=False)
    zc = z_top - drop
    C.cylinder("LCap", "Metal", (x, y, zc), 0.12, 0.05, seg=8, bevel=0)
    C.cylinder("LGlass", "Lamp", (x, y, zc - 0.16), 0.09, 0.27, seg=8, bevel=0)
    C.cylinder("LBase", "Metal", (x, y, zc - 0.32), 0.115, 0.04, seg=8, bevel=0)
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4
        C.box("LBar", "Metal", (x + math.cos(ang) * 0.09, y + math.sin(ang) * 0.09, zc - 0.16), (0.018, 0.018, 0.3), bevel=0)


def shed():
    # ---- raised plank deck on stringers, with a front step
    C.box("Stringer", "WoodDark", (0, 0, 0.1), (WX, WY - 0.2, 0.2), bevel=0)
    nb = int(WX / 0.34)
    for i in range(nb):
        x = -HX + 0.17 + i * (WX / nb)
        C.box("Board", ["DeadWood", "Wood", "DeadWood", "WoodDark"][(i * 7 + i // 3) % 4], (x, rnd.uniform(-0.03, 0.03), 0.23 + rnd.uniform(0, 0.012)), (WX / nb - 0.03, WY, 0.07), bevel=0)
    C.box("Step", "Wood", (0, -HY - 0.28, 0.1), (WX * 0.96, 0.55, 0.2), bevel=0)
    # ---- posts (4 front, 4 back), tie beams, trusses
    xs = [-HX + 0.5, -2.2, 2.2, HX - 0.5]
    for yy, zt in ((-HY + 0.45, EAVE), (HY - 0.45, EAVE)):
        for x in xs:
            tube("Post", "WoodDark", [(x, yy, 0.0), (x + 0.015, yy, zt * 0.5), (x, yy, zt)], [0.2, 0.18, 0.17], seg=7, wobble=0.06, seed=int(x * 10 + yy))
            C.box("Foot", "Rock", (x, yy, 0.05), (0.5, 0.5, 0.1), bevel=0)
        C.box("PlateBeam", "WoodDark", (0, yy, zt + 0.1), (WX + 0.6, 0.26, 0.26), bevel=0)
    # truss at each x post pair: tie beam across Y, king post, braces
    for x in (-HX + 0.5, -2.2, 2.2, HX - 0.5):
        C.box("Tie", "Wood", (x, 0, EAVE + 0.1), (0.2, WY - 0.6, 0.2), bevel=0)
        C.box("King", "Wood", (x, 0, EAVE + 0.7), (0.16, 0.16, 1.4), bevel=0)
        for s in (-1, 1):
            C.box("Brace", "Wood", (x, s * 0.95, EAVE + 0.6), (0.12, 0.12, 1.4), bevel=0, rot=(s * 0.55, 0, 0))
    # ---- roof: rafters + stepped thatch layers each side, ridge log
    a = math.atan2(RIDGE - EAVE, HY - 0.45)
    ca, sa = math.cos(a), math.sin(a)
    for s in (-1, 1):
        for x in [-HX + 0.4 + i * 2.2 for i in range(7)]:
            C.box("Rafter", "WoodDark", (x, s * (HY * 0.5 + 0.1), (RIDGE + EAVE) / 2 + 0.17), (0.14, 4.2, 0.14), bevel=0, rot=(-s * a, 0, 0))
        for r in range(3):
            sdist = 0.9 + r * 1.55
            ctr = Vector((0, s * sdist * ca, RIDGE + 0.12 - sdist * sa)) + Vector((0, s * sa, ca)) * (0.13 + 0.05 * (2 - r))
            n = 8; wseg = (WX + 1.6) / n
            for k in range(n):   # bundled palm-thatch: slats of alternating weathering, rows lapped
                role = ["Scrub", "DeadWood", "Scrub"][r] if k % 5 else "DeadWood"
                C.box("Thatch", role, (-(WX + 1.6) / 2 + wseg * (k + 0.5), ctr.y, ctr.z + rnd.uniform(-0.015, 0.03)), (wseg - 0.04, 1.75, 0.2), bevel=0, rot=(-s * a, 0, 0))
    tube("Ridge", "DeadWood", [(-HX - 0.9, 0, RIDGE + 0.33), (0, 0, RIDGE + 0.38), (HX + 0.9, 0, RIDGE + 0.33)], 0.2, seg=7, wobble=0.05, seed=3)
    # ---- back wall: vertical planks up to the plate beam, gaps and a few missing/short boards
    nw = int(WX / 0.4)
    for i in range(nw):
        x = -HX + 0.2 + i * (WX / nw)
        h = EAVE - 0.3 - (rnd.uniform(0.3, 0.9) if i % 11 == 5 else 0)
        C.box("WallPlank", ["Wood", "DeadWood", "WoodDark", "Wood"][(i * 5) % 4], (x, HY - 0.45, 0.3 + h / 2), (WX / nw - 0.035, 0.07, h), bevel=0)
    for z in (1.0, 2.2): C.box("WallBatten", "WoodDark", (0, HY - 0.5, z), (WX, 0.05, 0.14), bevel=0)
    # ---- cargo: crate stacks against the back wall, barrels, sacks
    by = HY - 1.05
    crate(-5.5, by, 0.3, 1.0, 0.05); crate(-5.45, by, 1.3, 0.9, -0.12, "DeadWood"); crate(-4.4, by, 0.3, 0.85, -0.08, "DeadWood"); crate(-5.0, by - 0.9, 0.3, 0.8, 0.2)
    crate(3.6, by, 0.3, 1.0, 0.0, "DeadWood"); crate(4.7, by, 0.3, 1.0, 0.1); crate(4.15, by, 1.3, 0.9, 0.2); crate(5.7, by - 0.1, 0.3, 0.9, -0.1)
    barrel(-1.6, by, "Rust"); barrel(-0.85, by + 0.1, "Olive"); barrel(-1.25, by - 0.7, "RedPaint"); barrel(1.1, by, "Rust")
    for k in range(5):
        C.blob("Sack", "Burlap", (0.2 + k * 0.45 - (k // 3) * 0.2, by - 0.1 - (k // 3) * 0.6, 0.5 + (k // 3) * 0.3), (0.26, 0.2, 0.2), seed=k, detail=1, noise=0.1)
    # ---- hanging lanterns under the front plate beam and one deep inside
    lantern(-4.4, -HY + 0.45, EAVE - 0.05, 0.55); lantern(4.4, -HY + 0.45, EAVE - 0.05, 0.55); lantern(0, 0.4, EAVE + 0.0, 0.8)
    # ---- timber hoist beside the shed (the tall silhouette): mast, splayed legs, jib, rope, hook and a slung crate
    hx = HX + 1.9; hy = 0.4
    tube("Mast", "Bark", [(hx, hy, 0.0), (hx, hy, 3.5), (hx, hy, 6.9)], [0.3, 0.24, 0.18], seg=8, wobble=0.04, seed=41)
    for ang in (0.0, 2.1, 4.2):
        tube("Leg", "WoodDark", [(hx, hy, 2.2), (hx + math.cos(ang) * 1.5, hy + math.sin(ang) * 1.5, 0.0)], 0.1, seg=5, wobble=0.04, seed=int(ang * 5))
        C.box("Stone", "Rock", (hx + math.cos(ang) * 1.5, hy + math.sin(ang) * 1.5, 0.08), (0.55, 0.55, 0.16), bevel=0)
    tube("Jib", "Wood", [(hx, hy, 6.55), (hx - 2.0, hy, 6.5), (hx - 4.2, hy, 6.35)], [0.13, 0.11, 0.09], seg=6, wobble=0.04, seed=44)
    tube("JibBrace", "WoodDark", [(hx, hy, 4.9), (hx - 1.9, hy, 6.1)], 0.08, seg=5)
    C.cylinder("Pulley", "Metal", (hx - 4.15, hy, 6.22), 0.16, 0.1, axis='Y', seg=8, bevel=0)
    tube("Rope", "Rope", [(hx - 4.15, hy, 6.1), (hx - 4.15, hy, 4.0), (hx - 4.15, hy, 2.9)], 0.028, seg=4, smooth=False)
    tube("Hook", "Metal", [(hx - 4.15, hy, 2.9), (hx - 4.15, hy + 0.1, 2.75), (hx - 4.15, hy, 2.6)], 0.03, seg=4, smooth=False)
    crate(hx - 4.15, hy, 1.6, 0.8, 0.4, "Wood")
    for s in (-1, 1): tube("Sling", "Rope", [(hx - 4.15, hy, 2.6), (hx - 4.15 + s * 0.45, hy + s * 0.2, 2.2), (hx - 4.15 + s * 0.42, hy + s * 0.3, 1.7)], 0.02, seg=4, smooth=False)
    lashing((hx, hy, 1.3), (0, 0, 1), 0.31, 0.03)
    lashing((hx, hy, 1.1), (0, 0, 1), 0.32, 0.03)
    return C.join_all("shed")


def lamp_post():
    """Stout lantern post for the pad corners: 2.6 m post on a stone footing, a short arm and a hanging lantern."""
    tube("Post", "WoodDark", [(0, 0, 0), (0.01, 0, 1.3), (0, 0, 2.6)], [0.14, 0.12, 0.1], seg=7, wobble=0.06, seed=5)
    C.box("Footing", "Rock", (0, 0, 0.1), (0.7, 0.7, 0.2), bevel=0)
    tube("Arm", "WoodDark", [(0, 0, 2.55), (0.3, 0, 2.6), (0.6, 0, 2.5)], 0.05, seg=5)
    C.box("Brace", "WoodDark", (0.25, 0, 2.2), (0.06, 0.06, 0.6), bevel=0, rot=(0, 0.9, 0))
    lantern(0.6, 0, 2.5, 0.35)
    lashing((0, 0, 2.3), (0, 0, 1), 0.12, 0.022, seg=7)
    return C.join_all("lamp")


if __name__ == "__main__":
    C.ground = lambda o: None   # keep the authored origin (ground, shed centre)
    C.run_assets({"Own_Prop_LandingShed": shed, "Own_Prop_LandingLamp": lamp_post}, "Landing")
