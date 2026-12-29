"""Own_Desert_Slap_* kit, second pass (lane FORCE, 2026-12-15): ashlar-coursed, bevelled sandstone replaces the stretched-box look of props_slapstick.py for the pieces the owner sees up close:
Causeway (ravine pier with a deep foundation skirt), Winch_02 (crank tower), CrankWheel_02, Chute_02 (stone-walled millstone chute), Millstone_02 (carved faceted stone), GatePylon_01 and Portcullis_01 (the gates that
close the road at the rampart sites). Every block is a chamfered, slightly irregular cuboid (bmesh bevel + vertex jitter), UV'd by box projection at world scale (Docs/ART_STANDARDS: real UVs, bevels, no stretched
textures). Origin = footprint centre, lowest point z = 0. Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_slapstick2.py [-- Causeway Winch]"""
import sys, os, math, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, Matrix
import props_slapstick   # palette + TEX roles (HeroRock, Hiero, ...)
from props_challenges import T
from props_desert import tube, lathe


def blk(bm, c, s, bev=0.05, jit=0.012, rng=None, taper=1.0, rx=0.0, rz=0.0):
    """Chamfered, slightly irregular cuboid centred at c with size s (x, y, z); rx/rz rotate about X / Z; taper scales the top face."""
    rng = rng or random.Random(1)
    verts = bmesh.ops.create_cube(bm, size=1.0)["verts"]
    m = Matrix.Rotation(rz, 4, 'Z') @ Matrix.Rotation(rx, 4, 'X')
    for v in verts:
        p = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
        if taper != 1.0 and v.co.z > 0: p.x *= taper; p.y *= taper
        p += Vector((rng.uniform(-jit, jit), rng.uniform(-jit, jit), rng.uniform(-jit, jit)))
        v.co = m @ p + Vector(c)
    b = min(bev, 0.4 * min(s))
    if b > 0.004:
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=b, segments=1, affect='EDGES')


def ashlar_ring(bm, w, l, z0, z1, courses, thick, rng, role_cycle=None, t=None, inset=0.0):
    """Courses of running-bond blocks around the rectangle w (x) by l (y), from z0 to z1."""
    h = (z1 - z0) / courses
    for ci in range(courses):
        z = z0 + (ci + 0.5) * h
        for side in (-1, 1):
            # +-x faces: blocks along y
            y = -l / 2 + (0.0 if ci % 2 == 0 else 0.9)
            while y < l / 2 - 0.05:
                ln = min(rng.uniform(1.5, 2.6), l / 2 - y)
                if ln > 0.3: blk(bm, (side * (w / 2 - thick / 2 - inset), y + ln / 2, z), (thick, ln - 0.03, h - 0.03), 0.05, 0.012, rng)
                y += ln
            x = -w / 2 + thick + (0.0 if ci % 2 else 0.9)
            while x < w / 2 - thick - 0.05:
                ln = min(rng.uniform(1.5, 2.6), w / 2 - thick - x)
                if ln > 0.3: blk(bm, (x + ln / 2, side * (l / 2 - thick / 2 - inset), z), (ln - 0.03, thick, h - 0.03), 0.05, 0.012, rng)
                x += ln


def causeway():
    t = T(); rng = random.Random(7); W, L, skirt, top = 6.4, 7.0, 7.0, 2.4; H = skirt + top
    rock, dark = t.get("HeroRock"), t.get("HeroRockDark")
    blk(dark, (0, 0, H / 2 - 0.1), (W - 0.8, L - 0.8, H - 0.2), 0.05, 0.0, rng)                      # solid core
    ashlar_ring(rock, W, L, 0.0, H - 0.35, 7, 0.75, rng)                                               # ashlar facing, foundation to deck
    for sx in (-1, 1):                                                                                    # glyph band on the first visible course, both long sides
        blk(t.get("Hiero"), (sx * (W / 2 + 0.005), 0, skirt + 1.15), (0.04, L - 1.0, 0.22), 0.0, 0.0, rng)
    for sy in (-1, 1): blk(t.get("Hiero"), (0, sy * (L / 2 + 0.005), skirt + 1.15), (W - 1.0, 0.04, 0.22), 0.0, 0.0, rng)
    blk(rock, (0, 0, H - 0.17), (W, L, 0.34), 0.08, 0.0, rng)                                            # deck slab, chamfered edge
    for sx in (-1, 1): blk(rock, (sx * (W / 2 - 0.2), 0, H + 0.03), (0.34, L - 0.1, 0.24), 0.06, 0.006, rng)   # parapet kerb
    for i in range(-2, 3): blk(t.get("StoneDark"), (0, i * 1.3, H + 0.005), (W - 1.2, 0.05, 0.012), 0.0, 0.0, rng)   # paving joints
    return t.finish("causeway")


def winch():
    t = T(); rng = random.Random(11); rock = t.get("HeroRock")
    for i in range(6):                                                                                    # battered ashlar tower, six courses
        w = 1.7 - i * 0.045
        blk(rock, (0.0, 0.0, 0.265 + i * 0.53), (w, w, 0.5), 0.06, 0.01, rng, rz=rng.uniform(-0.02, 0.02))
    for z in (1.05, 2.35): blk(t.get("RustMetal"), (0, 0, z), (1.78 - z * 0.05, 1.78 - z * 0.05, 0.1), 0.02, 0.0, rng)   # iron bands
    blk(t.get("HeroRockDark"), (0, -1.7, 0.5), (1.4, 1.8, 1.0), 0.07, 0.01, rng)                          # rear ballast block (keeps the footprint centred)
    blk(t.get("HeroRock"), (0, 0, 3.27), (1.9, 1.9, 0.14), 0.04, 0.0, rng)                                # cap slab
    blk(t.get("WoodDark"), (0, 0.9, 3.0), (0.4, 3.6, 0.35), 0.04, 0.008, rng)                             # gantry beam
    blk(t.get("WoodDark"), (0, 1.9, 2.35), (0.25, 0.25, 1.2), 0.03, 0.006, rng, rx=0.6)                    # strut
    tube(t.get("Rope"), [(0, 0.0, 3.2), (0.0, 1.0, 3.2)], [0.3, 0.3], seg=12, tip=False, up=(0, 0, 1))
    tube(t.get("RustMetal"), [(0.7, 0, 1.3), (1.15, 0, 1.3)], [0.1, 0.1], seg=10, tip=False, up=(0, 0, 1))   # axle stub for the wheel
    blk(t.get("RustMetal"), (0.8, 0, 1.3), (0.2, 0.5, 0.5), 0.03, 0.0, rng)
    blk(t.get("RustMetal"), (-0.8, 0.0, 2.2), (0.12, 0.3, 0.3), 0.02, 0.0, rng)
    for sy in (-1, 1): blk(t.get("Hiero"), (0.86, sy * 0.3, 2.65), (0.04, 0.3, 0.3), 0.0, 0.0, rng)       # carved glyph panel under the gantry
    return t.finish("winch")


def crank_wheel():
    t = T(); r = 0.8; rng = random.Random(3)
    tube(t.get("RustMetal"), [(-0.2, 0, r), (0.2, 0, r)], [0.17, 0.17], seg=12, tip=False, up=(0, 0, 1))
    for i in range(4):
        a = i * math.pi / 2
        blk(t.get("WoodDark"), (0, math.sin(a) * r * 0.5, r + math.cos(a) * r * 0.5), (0.16, 0.14 if i % 2 == 0 else r * 0.96, r * 0.96 if i % 2 == 0 else 0.14), 0.025, 0.004, rng)
    for k in range(16):
        a0 = k / 16 * math.tau
        blk(t.get("WoodDark"), (0, math.sin(a0) * r, r + math.cos(a0) * r), (0.2, 0.34, 0.12), 0.025, 0.004, rng, rx=-a0)
    blk(t.get("Stripe"), (0.3, 0, 2 * r - 0.1), (0.35, 0.16, 0.16), 0.03, 0.0, rng)
    blk(t.get("RustMetal"), (-0.3, 0, r), (0.3, 0.2, 0.2), 0.03, 0.0, rng)
    return t.finish("crank")


def chute():
    t = T(); rng = random.Random(5); w, L = 3.2, 16.0; rock = t.get("HeroRock")
    n = 8
    for i in range(n):                                                                                    # flagstone floor, top at z=0.2
        blk(t.get("HeroRockDark"), (rng.uniform(-0.01, 0.01), -L / 2 + (i + 0.5) * L / n, 0.1), (w - 0.02, L / n - 0.04, 0.2), 0.03, 0.006, rng)
    for sx in (-1, 1):                                                                                    # stone kerb walls to z=0.9, two ashlar courses + cap
        for course in range(2):
            y = -L / 2 + (0.0 if course == 0 else 0.7)
            while y < L / 2 - 0.1:
                ln = min(rng.uniform(1.1, 1.8), L / 2 - y)
                if ln > 0.4: blk(rock, (sx * (w / 2 - 0.175), y + ln / 2, 0.2 + 0.25 + course * 0.28 - 0.0), (0.35, ln - 0.03, 0.27), 0.04, 0.008, rng)
                y += ln
        blk(t.get("HeroRockDark"), (sx * (w / 2 - 0.175), 0, 0.84), (0.42, L, 0.1), 0.03, 0.0, rng)     # continuous coping, top 0.89
    blk(t.get("HeroRockDark"), (0, L / 2 - 0.6, 0.55), (w - 0.7, 1.2, 0.7), 0.06, 0.008, rng)         # release-end stop block
    blk(t.get("Hiero"), (0, L / 2 - 1.205, 0.6), (w - 1.0, 0.02, 0.3), 0.0, 0.0, rng)
    for sx in (-1, 1):
        for i in range(5): blk(t.get("Hiero"), (sx * (w / 2 - 0.175 + 0.19), -6.5 + i * 3.2, 0.62), (0.03, 1.2, 0.2), 0.0, 0.0, rng)
    return t.finish("chute")


def millstone():
    t = T(); r = 1.15; rng = random.Random(9); rock = t.get("HeroRock")
    bm = rock; geo = bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=18, radius=r)["verts"]
    for v in geo:
        zn = v.co.z / r; k = 1.0 + rng.uniform(-0.01, 0.01)
        for zc, wd, dp in ((0.0, 0.16, 0.075), (0.55, 0.09, 0.05), (-0.55, 0.09, 0.05), (0.84, 0.06, 0.035), (-0.84, 0.06, 0.035)):
            if abs(zn - zc) < wd: k -= dp * math.cos((zn - zc) / wd * math.pi / 2) ** 2                    # carved grooves (smooth V)
        v.co *= k
    for v in list(bm.verts): v.co.z += r
    for k_ in range(16):                                                                                  # glyph blocks set into the equator groove
        a_ = k_ / 16 * math.tau
        blk(t.get("Hiero"), (math.cos(a_) * r * 0.93, math.sin(a_) * r * 0.93, r), (0.14, 0.22, 0.2), 0.0, 0.0, rng, rz=a_)
    for zc in (0.55, -0.55):
        lathe(t.get("StoneDark"), [(r + zc * r - 0.03, math.sqrt(1 - zc * zc) * r * 0.955), (r + zc * r + 0.03, math.sqrt(1 - zc * zc) * r * 0.955)], 28, cap_top=False, cap_bot=False)
    return t.finish("millstone")


def pylon():
    t = T(); rng = random.Random(21); rock = t.get("HeroRock"); W = 2.4; skirt = 1.2; courses = 11; ch = 0.62
    for i in range(courses):
        w = W - i * 0.045
        for sx in (-1, 1):
            blk(rock, (sx * w * 0.25, 0, 0.0 + (i + 0.5) * ch), (w * 0.5 - 0.02, w - 0.02, ch - 0.03), 0.05, 0.012, rng, rz=rng.uniform(-0.01, 0.01))
    top = courses * ch
    blk(t.get("HeroRockDark"), (0, 0, top + 0.12), (W * 0.98, W * 0.98, 0.24), 0.05, 0.0, rng)             # cornice
    blk(rock, (0, 0, top + 0.34), (W * 0.8, W * 0.8, 0.2), 0.05, 0.0, rng)
    for sy in (-1, 1): blk(t.get("Hiero"), (0, sy * (W / 2 - 0.2), 0.62 * 6 + 0.1), (W * 0.6, 0.04, 0.28), 0.0, 0.0, rng)
    for sx in (-1, 1): blk(t.get("Hiero"), (sx * (W / 2 - 0.2), 0, 0.62 * 6 + 0.1), (0.04, W * 0.6, 0.28), 0.0, 0.0, rng)
    for z in (top - 0.55, top - 0.95):
        blk(t.get("Stripe"), (0, 0, z), (W - 0.45, W - 0.45, 0.07), 0.01, 0.0, rng)                          # orange painted bands
    blk(t.get("RustMetal"), (0, 0, 2.0), (W - 0.2, W - 0.2, 0.08), 0.01, 0.0, rng)
    return t.finish("pylon")


def portcullis():
    """One 3.75 m module: eleven spiked bars between two timber rails, hung from an iron top bar. Four of them close a 15 m road."""
    t = T(); rng = random.Random(4); Wm = 3.75; H = 5.2
    for i in range(10):
        x = -Wm / 2 + 0.2 + i * (Wm - 0.4) / 9
        blk(t.get("RustMetal"), (x, 0, H / 2), (0.14, 0.14, H), 0.015, 0.003, rng)
        blk(t.get("RustMetal"), (x, 0, 0.0 + 0.06), (0.08, 0.08, 0.2), 0.0, 0.0, rng, taper=0.15) if False else None
        tip = t.get("RustMetal"); vs = [tip.verts.new(Vector((x + dx * 0.07, dy * 0.07, 0.0))) for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; ap = tip.verts.new(Vector((x, 0, -0.35)))
        for a_, b_ in zip(range(4), (1, 2, 3, 0)):
            try: tip.faces.new((vs[a_], vs[b_], ap))
            except ValueError: pass
    for z in (1.0, 2.9, 4.7): blk(t.get("WoodDark"), (0, 0.06, z), (Wm, 0.2, 0.28), 0.04, 0.004, rng)
    blk(t.get("RustMetal"), (0, -0.08, H - 0.05), (Wm, 0.16, 0.22), 0.025, 0.0, rng)
    return t.finish("portcullis")


A = {"Own_Desert_Slap_Causeway_01": causeway, "Own_Desert_Slap_Winch_02": winch, "Own_Desert_Slap_CrankWheel_02": crank_wheel, "Own_Desert_Slap_Chute_02": chute,
     "Own_Desert_Slap_Millstone_02": millstone, "Own_Desert_Slap_GatePylon_01": pylon, "Own_Desert_Slap_Portcullis_01": portcullis}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Slapstick2")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
