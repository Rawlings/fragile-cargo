"""Own_Desert_Slap_* multiplayer slapstick kit art (lane SLAPSTICK, 2026-12-15): bounce tarp, plank flinger board + fulcrum, winch tower + crank wheel, drawbridge deck, ruined piers + ramp,
stunt kicker, millstone, pressure plate, chute. Origin = footprint centre, lowest point z=0 (common.ground). Length along Blender +Y (= Unity +Z), width X.
SKIRT (Ramp/Kicker): the mesh bottom lies SKIRT=1.0 m below the toe's top surface, so after ground() the toe top is at z=1.0 (bury 1.0 m).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_slapstick.py [-- Tarp Kicker]"""
import sys, os, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from props_desert import tube, lathe
from props_oasis import bx
from props_challenges import T, prism, SKIRT, TEX
TEX.update(HeroRock=2.4, HeroRockDark=2.4)   # carved-sandstone grain roles (OwnAssets maps them to DesertHeroTextures)
C.PALETTE.update(HeroRock=(0.80, 0.66, 0.50), HeroRockDark=(0.68, 0.54, 0.40))

for k, v in dict(Rope=(0.62, 0.5, 0.32), Gold=(0.85, 0.65, 0.2)).items(): C.PALETTE[k] = v
S = SKIRT


def courses(t, x0, x1, y0, y1, zs, role="StoneDark", face="x"):
    """Thin dark mortar lines on a block side (face='x': both +-x sides; 'y': both +-y sides)."""
    for z in zs:
        if face == "x":
            for sx in (-1, 1): bx(t.get(role), (sx * (x1 + 0.01), (y0 + y1) / 2, z), (0.04, y1 - y0, 0.06))
        else:
            for sy in (-1, 1): bx(t.get(role), ((x0 + x1) / 2, sy * (y1 + 0.01), z), (x1 - x0, 0.04, 0.06))


def tarp():
    """VEG: a real cloth. 4.2 x 4.2 m sheet whose centre (<= 1.8 m from the middle) is the 0.40 m standing surface the 5 x 0.4 x 5 collider matches (ripple <= 0.012 m);
    beyond that the rim rises on a catenary toward the four corner posts, with fold creases radiating from the corners, a hem roll, grommet rope
    ties to the posts and stakes pulled out along the diagonals, and the sandbag rim below the edge."""
    import random
    t = T(); t.norecalc.add("Canvas"); t.smooth.add("Canvas"); rnd = random.Random(5); cv = t.get("Canvas"); h = 0.40; H = 2.1; n = 18; g = []; ph = 0.7
    for i in range(n + 1):
        row = []
        for j in range(n + 1):
            x = -H + 2 * H * i / n; y = -H + 2 * H * j / n; m = max(abs(x), abs(y)) / H; cf = abs(x) * abs(y) / (H * H)
            rim = max(0.0, (math.hypot(x, y) / (H * 1.2) - 0.55) / 0.45)                     # 0 inside ~1.6 m, 1 at the corners
            z = h + 0.015 * math.sin(x * 2.1 + y * 1.3 + ph) * (1 - rim) - 0.0
            z += 0.20 * rim ** 2 + 0.34 * cf ** 3 + 0.03 * math.sin(6 * math.atan2(y, x) + ph) * rim ** 1.5
            e = max(0.0, m - 0.93) / 0.07; z -= 0.05 * e * (1 - cf)                          # free edges hang between the corners
            row.append(Vector((x, y, z)))
        g.append(row)
    fr = [[cv.verts.new(x) for x in row] for row in g]; bk = [[cv.verts.new(x) for x in row] for row in g]
    for i in range(n):
        for j in range(n):
            cv.faces.new((fr[i][j], fr[i + 1][j], fr[i + 1][j + 1], fr[i][j + 1])); cv.faces.new((bk[i][j + 1], bk[i + 1][j + 1], bk[i + 1][j], bk[i][j]))
    rp = t.get("Rope"); hem = t.get("CanvasDark")
    for side in range(4):                                                                       # hem roll + rope along each free edge
        pts = [g[k][0] if side == 0 else g[k][n] if side == 1 else g[0][k] if side == 2 else g[n][k] for k in range(n + 1)]
        tube(hem, [p + Vector((0, 0, 0.012)) for p in pts], [0.026] * len(pts), seg=4, tip=False)
    for sx in (-1, 1):
        for sy in (-1, 1):
            c = g[n if sx > 0 else 0][n if sy > 0 else 0]; post = Vector((sx * 2.3, sy * 2.3, 0.86))
            bx(t.get("HeroRockDark"), (sx * 2.3, sy * 2.3, 0.45), (0.4, 0.4, 0.9), taper=0.85); bx(t.get("Stripe"), (sx * 2.3, sy * 2.3, 0.88), (0.44, 0.44, 0.06))
            tube(rp, [c, (c + post) * 0.5 - Vector((0, 0, 0.04)), post], [0.022] * 3, seg=4, tip=False)                    # grommet tie to the post
            stake = Vector((sx * 2.8, sy * 2.8, 0.04)); tube(rp, [post, (post + stake) * 0.5 - Vector((0, 0, 0.1)), stake], [0.02] * 3, seg=4, tip=False)   # guy to a stake
            bx(t.get("WoodDark"), (stake.x, stake.y, 0.12), (0.06, 0.06, 0.26), rx=0.35 * sy, ry=-0.35 * sx)
    for k in range(10):                                                                           # sandbag rim below the sheet edge
        for sy in (-1, 1):
            bx(t.get("CanvasDark"), (-2.0 + k * 0.44, sy * 2.46, 0.14), (0.4, 0.22, 0.26), rot=0.05 * (k % 3 - 1))
            bx(t.get("CanvasDark"), (sy * 2.46, -2.0 + k * 0.44, 0.14), (0.22, 0.4, 0.26), rot=0.05 * (k % 3 - 1))
    return t.finish("tarp")


def flinger_board():
    t = T()
    bx(t.get("PlankWood"), (0, 0, 0.14), (1.5, 9.0, 0.28))
    for y in (-3.0, 0.0, 3.0): bx(t.get("WoodDark"), (0, y, 0.16), (1.56, 0.12, 0.3))   # cross battens
    bx(t.get("HeroRockDark"), (0, -3.5, 0.39), (1.5, 1.8, 0.22))                      # stomp pad
    for i in range(3): bx(t.get("Stripe"), (0, -2.95 - i * 0.5 + 0.35, 0.505), (1.2, 0.2, 0.02), rot=0.0)
    for sx in (-1, 1): bx(t.get("WoodDark"), (sx * 0.69, 3.65, 0.455), (0.12, 1.4, 0.35))
    bx(t.get("WoodDark"), (0, 4.38, 0.5), (1.5, 0.14, 0.45))
    bx(t.get("Rug"), (0, 3.6, 0.3), (1.2, 1.1, 0.04))
    return t.finish("board")


def fulcrum():
    t = T()
    bx(t.get("HeroRockDark"), (0, 0, 0.45), (2.4, 1.8, 0.9), taper=0.92)
    for x in (-0.8, 0.0, 0.8): bx(t.get("StoneDark"), (x, 0, 0.9), (0.08, 1.7, 0.04))
    for z in (0.3, 0.6):
        for sy in (-1, 1): bx(t.get("StoneDark"), (0, sy * 0.91, z), (2.3, 0.04, 0.05))
    bx(t.get("RustMetal"), (0, 0, 0.93), (2.3, 0.2, 0.08))                         # iron pivot bar
    return t.finish("fulcrum")


def winch():
    t = T()
    bx(t.get("HeroRock"), (0, 0, 1.6), (1.6, 1.6, 3.2), taper=0.88)
    courses(t, -0.8, 0.8, -0.8, 0.8, [0.6, 1.2, 1.8, 2.4, 3.0], face="y")
    bx(t.get("HeroRockDark"), (0, -1.7, 0.5), (1.4, 1.8, 1.0))                        # rear ballast block (also centres the footprint)
    bx(t.get("WoodDark"), (0, 0.9, 3.0), (0.4, 3.6, 0.35))                         # gantry beam: -0.9..2.7
    bx(t.get("WoodDark"), (0, 1.9, 2.35), (0.25, 0.25, 1.2), rx=0.6)               # strut
    tube(t.get("Rope"), [(0, 0.0, 3.2), (0.0, 1.0, 3.2)], [0.3, 0.3], seg=8, tip=False, up=(0, 0, 1))
    tube(t.get("RustMetal"), [(0.7, 0, 1.3), (1.15, 0, 1.3)], [0.1, 0.1], seg=8, tip=False, up=(0, 0, 1))
    bx(t.get("RustMetal"), (0.8, 0, 1.3), (0.2, 0.5, 0.5))
    bx(t.get("RustMetal"), (-0.8, 0.0, 2.2), (0.12, 0.3, 0.3))
    return t.finish("winch")


def crank_wheel():
    t = T(); r = 0.8
    tube(t.get("RustMetal"), [(-0.18, 0, r), (0.18, 0, r)], [0.17, 0.17], seg=10, tip=False, up=(0, 0, 1))
    for i in range(4):
        a = i * math.pi / 2
        bx(t.get("WoodDark"), (0, math.sin(a) * r * 0.5, r + math.cos(a) * r * 0.5), (0.16, 0.14 if i % 2 == 0 else r * 0.96, r * 0.96 if i % 2 == 0 else 0.14))
    for k in range(16):                                                            # rim: 16 short segments
        a0 = k / 16 * math.tau
        bx(t.get("WoodDark"), (0, math.sin(a0) * r, r + math.cos(a0) * r), (0.2, 0.34, 0.12), rx=-a0)
    bx(t.get("Stripe"), (0.3, 0, 2 * r - 0.1), (0.35, 0.16, 0.16))                 # handle peg on the top spoke
    bx(t.get("RustMetal"), (-0.3, 0, r), (0.3, 0.2, 0.2))                           # counter hub (keeps the origin centred)
    return t.finish("crank")


def deck():
    t = T()
    for i in range(22):
        y = -4.78 + i * 0.4355
        bx(t.get("PlankWood" if i % 2 else "WoodDark"), (0, y, 0.15), (4.3, 0.41, 0.3))
    bx(t.get("WoodDark"), (0, 0, 0.3), (4.6, 0.01, 0.01))
    for sx in (-1, 1):
        bx(t.get("WoodDark"), (sx * 2.2, 0, 0.26), (0.2, 10.0, 0.18))              # kerbs top z=0.35
        bx(t.get("WoodDark"), (sx * 2.2, 0, 0.17), (0.22, 10.0, 0.34))
        bx(t.get("RustMetal"), (sx * 1.7, 4.55, 0.42), (0.3, 0.5, 0.2)); bx(t.get("RustMetal"), (sx * 1.7, 4.8, 0.58), (0.12, 0.12, 0.2))
    bx(t.get("Stripe"), (0, 4.8, 0.355), (4.0, 0.4, 0.02))
    for y in (-3.0, 0.0, 3.0): bx(t.get("RustMetal"), (0, y, 0.2), (4.62, 0.12, 0.34))
    bx(t.get("RustMetal"), (0, -4.9, 0.17), (4.4, 0.18, 0.3))                       # hinge bar
    return t.finish("deck")


def pier():
    t = T()
    bx(t.get("HeroRockDark"), (0, 0, 1.2), (6.4, 7.0, 2.4))
    courses(t, -3.2, 3.2, -3.5, 3.5, [0.5, 1.0, 1.5], face="x"); courses(t, -3.2, 3.2, -3.5, 3.5, [0.5, 1.0, 1.5], face="y")
    for sx in (-1, 1):
        bx(t.get("Hiero"), (sx * 3.21, 0, 1.95), (0.05, 6.2, 0.22))
        bx(t.get("HeroRock"), (sx * 3.2, 0, 2.3), (0.12, 7.0, 0.18))
    for sy in (-1, 1): bx(t.get("Hiero"), (0, sy * 3.51, 1.95), (6.2, 0.05, 0.22))
    for sx in (-1, 1): bx(t.get("StoneDark"), (sx * 1.2, 0, 2.401), (0.06, 6.8, 0.01))  # paving joint lines
    return t.finish("pier")


def ramp():
    t = T(); w = 5.6; L = 6.5; h = 2.4
    prism(t.get("HeroRockDark"), [(-L, 0), (L, 0), (L, S + h), (-L, S)], -w / 2, w / 2)
    ang = math.atan2(h, 2 * L)
    for sx in (-1, 1):
        bx(t.get("HeroRock"), (sx * (w / 2 - 0.15), 0, S + h / 2 + 0.15), (0.3, 13.2, 0.22), rx=ang)
        courses(t, 0, 0, 0, 0, [], "StoneDark")
    for i in range(1, 9):
        y = -L + i * 13.0 / 9; z = S + h * (y + L) / (2 * L)
        bx(t.get("StoneDark"), (0, y, z + 0.005), (w - 0.4, 0.07, 0.03), rx=ang)
    return t.finish("ramp")


def kicker():
    t = T(); w = 6.4; L = 10.0; h = 1.5; N = 12
    prof = [(-L / 2, 0.0), ]
    top = [(-L / 2 + L * i / N, S + h * (i / N) ** 1.9) for i in range(N + 1)]
    prism(t.get("HeroRock"), [(-L / 2, 0.0), (L / 2, 0.0)] + top[::-1], -w / 2, w / 2)
    for sx in (-1, 1):
        for i in range(N):
            (y0, z0), (y1, z1) = top[i], top[i + 1]
            bx(t.get("Stripe" if i % 2 == 0 else "StoneDark"), (sx * (w / 2 - 0.1), (y0 + y1) / 2, (z0 + z1) / 2 + 0.03), (0.2, math.hypot(y1 - y0, z1 - z0) + 0.01, 0.07), rx=math.atan2(z1 - z0, y1 - y0))
    for i in range(1, N, 2):
        (y0, z0), (y1, z1) = top[i], top[i + 1]
        bx(t.get("PlankWood"), (0, (y0 + y1) / 2, (z0 + z1) / 2 + 0.03), (w - 0.5, math.hypot(y1 - y0, z1 - z0) * 0.92, 0.05), rx=math.atan2(z1 - z0, y1 - y0))
    bx(t.get("WoodDark"), (0, L / 2 - 0.12, S + h - 0.05), (w, 0.28, 0.3), rx=math.radians(16))   # lip beam
    return t.finish("kicker")


def millstone():
    t = T(); r = 1.15; seg = 16
    rings = []; n = 12
    for i in range(n + 1):
        a = -math.pi / 2 + math.pi * i / n; rr = math.cos(a) * r
        if abs(a) < 0.12: rr *= 0.93                                               # equator groove
        elif abs(a - 0.45) < 0.1 or abs(a + 0.45) < 0.1: rr *= 0.96
        rings.append((r + math.sin(a) * r, max(rr, 0.001)))
    lathe(t.get("HeroRock"), rings, seg, cap_top=False, cap_bot=False)
    for k in range(12):                                                            # flush carved Hiero glyph blocks around the equator band
        a_ = k / 12 * math.tau
        bx(t.get("Hiero"), (math.cos(a_) * r * 0.955, math.sin(a_) * r * 0.955, r + 0.25), (0.05, 0.22, 0.2), rot=a_ + math.pi / 2)
    return t.finish("millstone")


def plate():
    t = T()
    bx(t.get("HeroRockDark"), (0, 0, 0.07), (3.0, 3.0, 0.14), taper=0.97)
    bx(t.get("HeroRock"), (0, 0, 0.16), (2.7, 2.7, 0.04))
    tube(t.get("Gold"), [(0, 0, 0.17), (0, 0, 0.25)], [0.7, 0.62], seg=16, tip=False)
    for k in range(8):
        a = k / 8 * math.tau; bx(t.get("Gold"), (math.cos(a) * 0.95, math.sin(a) * 0.95, 0.2), (0.4, 0.1, 0.07), rot=a + math.pi / 2)
    for sx in (-1, 1):
        for sy in (-1, 1): bx(t.get("Stripe"), (sx * 1.3, sy * 1.3, 0.2), (0.28, 0.28, 0.1), taper=0.7)
    return t.finish("plate")


def chute():
    t = T(); w = 3.2; L = 16.0
    bx(t.get("HeroRockDark"), (0, 0, 0.1), (w, L, 0.2))
    for sx in (-1, 1):
        bx(t.get("HeroRock"), (sx * (w / 2 - 0.175), 0, 0.55), (0.35, L, 0.7))
        for i in range(8): bx(t.get("StoneDark"), (sx * (w / 2 - 0.175), -7 + i * 2.0, 0.905), (0.37, 0.06, 0.02))
    for y in (-3.0, 3.0, 7.0): bx(t.get("StoneDark"), (0, y, 0.205), (w - 0.7, 0.06, 0.02))
    bx(t.get("HeroRockDark"), (0, -L / 2 + 0.6, 0.55), (w - 0.7, 1.2, 0.7))            # release-end stop block
    bx(t.get("Hiero"), (0, -L / 2 + 1.205, 0.6), (w - 1.0, 0.02, 0.3))
    return t.finish("chute")


def jumpdeck():
    """BIGJUMP2 (2026-12-18): the Big Jump take-off as a straight timber-on-steel deck ramp (collider = one tilted box, top plane == the planks), 9.5 m long, 5 m wide, rising H0 = 1.5 m (9 deg).
    The first 4.5 m sit on a stone abutment block that runs 5 m down (to the pit floor); the last 5 m cantilever over the pit on two rusted girders braced back to the abutment face.
    Origin = footprint centre, lowest point z = 0 (abutment bottom). Toe top is at z = SK (5.0), lip top at SK + H0; the builder pitches the whole model by the (small) difference to the measured terrain."""
    t = T(); L = 9.5; H0 = 1.5; SKB = 5.0; a0 = math.atan2(H0, L); ca = math.cos(a0)
    pl = lambda y: SKB + H0 * (y + L / 2) / L
    prism(t.get("HeroRock"), [(-L / 2, 0.0), (-0.25, 0.0), (-0.25, pl(-0.25) - 0.14), (-L / 2, pl(-L / 2) - 0.14)], -3.0, 3.0)
    for z in [0.5 + 0.8 * i for i in range(6)]: bx(t.get("StoneDark"), (0, -0.23, z), (6.02, 0.04, 0.07))
    for sx in (-1, 1): bx(t.get("HeroRockDark"), (sx * 3.0, -2.3, pl(-2.3) - 0.14 + 0.1), (0.3, 4.2, 0.2), rx=a0)   # flank capstones
    N = 19; dy = L / N
    for i in range(N):
        yc = -L / 2 + (i + 0.5) * dy
        role = "Stripe" if i == N - 1 else "Dark" if i == N - 2 else "WoodDark" if i % 6 == 3 else "PlankWood"
        bx(t.get(role), (0, yc, pl(yc) - 0.06 * ca), (4.9, dy * 0.93 / ca, 0.12), rx=a0)
    bx(t.get("WoodDark"), (0, L / 2 - 0.02, pl(L / 2) - 0.1), (5.0, 0.04, 0.2), rx=a0)
    for sx in (-1, 1):
        y0, y1 = -0.2, L / 2 - 0.15; ym = (y0 + y1) / 2
        bx(t.get("RustMetal"), (sx * 1.7, ym, pl(ym) - 0.14 - 0.3), (0.36, (y1 - y0) / ca, 0.6), rx=a0)             # main girder
        bx(t.get("RustMetal"), (sx * 1.7, ym, pl(ym) - 0.14 - 0.02), (0.6, (y1 - y0) / ca, 0.05), rx=a0)           # top flange
        bx(t.get("RustMetal"), (sx * 1.7, ym, pl(ym) - 0.14 - 0.58), (0.6, (y1 - y0) / ca, 0.05), rx=a0)           # bottom flange
        ya, za = 3.9, pl(3.9) - 0.14 - 0.6; yb, zb = -0.2, pl(-0.25) - 0.14 - 3.2                                   # diagonal brace down to the abutment face
        bx(t.get("RustMetal"), (sx * 1.7, (ya + yb) / 2, (za + zb) / 2), (0.28, math.hypot(ya - yb, za - zb), 0.3), rx=math.atan2(za - zb, ya - yb) - math.pi / 2 + math.pi / 2)
    for y in (0.6, 2.0, 3.4, 4.5):
        bx(t.get("WoodDark"), (0, y, pl(y) - 0.14 - 0.3), (3.1, 0.3, 0.22), rx=a0)
    for sx in (-1, 1):                                                                                             # low guard rail outside the collider width, ending in a snapped stub
        for y in (-4.0, -2.2, -0.4, 1.4):
            bx(t.get("RustMetal"), (sx * 2.75, y, pl(y) + 0.3), (0.1, 0.1, 0.6))
        yr0, yr1 = -4.1, 2.2; ym = (yr0 + yr1) / 2
        bx(t.get("RustMetal"), (sx * 2.75, ym, pl(ym) + 0.58), (0.08, (yr1 - yr0) / ca, 0.08), rx=a0)
    return t.finish("jumpdeck")


A = {"Own_Desert_Slap_JumpDeck_01": jumpdeck, "Own_Desert_Slap_Tarp_01": tarp, "Own_Desert_Slap_FlingerBoard_01": flinger_board, "Own_Desert_Slap_FlingerFulcrum_01": fulcrum, "Own_Desert_Slap_Winch_01": winch,
     "Own_Desert_Slap_CrankWheel_01": crank_wheel, "Own_Desert_Slap_Deck_01": deck, "Own_Desert_Slap_Pier_01": pier, "Own_Desert_Slap_Ramp_01": ramp,
     "Own_Desert_Slap_Kicker_01": kicker, "Own_Desert_Slap_Millstone_01": millstone, "Own_Desert_Slap_Plate_01": plate, "Own_Desert_Slap_Chute_01": chute}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Slapstick")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
