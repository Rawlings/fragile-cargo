"""Own_Desert_Slap_* SLAP3 device art (lane SLAPART, 2026-12-16): see-saw plank (weathered, pegged, strapped planks on cross battens), dressed stone pier + iron pivot saddle, bark swing log with cut
ends and lashings, hemp rope (3 m twisted piece, stacked in Unity), gate beam, ravine lip sill. Visual only (colliders stay boxes in code). Origin = footprint centre, lowest point z = 0 (common.ground).
Length along Blender +Y (= Unity +Z) except the log / beam / sill, which run along X. Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_slapart.py [-- Plank Log]"""
import sys, os, math, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
import props_slapstick2 as S2
from props_slapstick2 import blk
from props_challenges import T, TEX

TEX.update(Bark=1.6, Rope=0.6)


def plank():
    """18 x 5.6 m, 0.5 m thick deck: nine 0.6 m boards run the length with gaps, three heavy cross battens below, side rails, iron straps + nail heads, painted pivot stripe."""
    t = T(); rng = random.Random(31); L, W = 18.0, 5.6
    nb = 9; bw = (W - 0.5) / nb
    for i in range(nb):
        x = -W / 2 + 0.25 + (i + 0.5) * bw
        y = -L / 2; seg = 0
        while y < L / 2 - 0.05:                     # boards butt-jointed in staggered lengths
            ln = min(rng.uniform(3.2, 6.0) if y > -L / 2 + 0.01 else rng.uniform(1.8, 4.5) * (1 if i % 2 else 0.7) + 0.4, L / 2 - y)
            if L / 2 - (y + ln) < 0.9: ln = L / 2 - y
            role = "PlankWood" if rng.random() < 0.7 else "WoodDark"
            th = rng.uniform(0.2, 0.26)
            blk(t.get(role), (x + rng.uniform(-0.01, 0.01), y + ln / 2, 0.26 - th / 2 + 0.0), (bw - 0.035, ln - 0.03, th), 0.022, 0.006, rng, rx=rng.uniform(-0.004, 0.004))
            for ny in (y + 0.3, y + ln - 0.3):       # nail heads
                for nx in (-0.18, 0.18): blk(t.get("RustMetal"), (x + nx, ny, 0.265), (0.045, 0.045, 0.02), 0.0, 0.0, rng)
            y += ln
    sub = t.get("WoodDark")
    for yb in (-L / 2 + 0.6, 0.0, L / 2 - 0.6):     # cross battens under the boards
        blk(sub, (0, yb, 0.0 + 0.12), (W - 0.7, 0.55, 0.24), 0.03, 0.006, rng)
    for sx in (-1, 1):                              # long stringers + side rails (curbs)
        blk(sub, (sx * (W / 2 - 0.55), 0, 0.12), (0.4, L - 0.2, 0.24), 0.03, 0.006, rng)
        blk(t.get("PlankWood"), (sx * (W / 2 - 0.15), 0, 0.5), (0.3, L, 0.5), 0.04, 0.008, rng)
        for k in range(-4, 5):                      # rail pegs
            blk(t.get("RustMetal"), (sx * (W / 2 - 0.15), k * 2.1 + 0.4, 0.755), (0.09, 0.09, 0.03), 0.01, 0.0, rng)
    for yb in (-L / 2 + 0.6, L / 2 - 0.6):
        blk(t.get("RustMetal"), (0, yb, 0.275), (W - 1.0, 0.1, 0.03), 0.01, 0.0, rng)   # iron strap across the boards at each end
    blk(t.get("Stripe"), (0, 0.0, 0.272), (W - 1.0, 0.45, 0.012), 0.0, 0.0, rng)       # painted pivot stripe
    blk(sub, (0, 0, -0.1), (W - 1.0, 1.1, 0.2), 0.04, 0.0, rng)                          # saddle block the axle bears on
    for yb in (-L / 2 + 0.05, L / 2 - 0.05):        # end caps: shod with iron so the tips read as hit points
        blk(t.get("RustMetal"), (0, yb, 0.15), (W - 0.2, 0.08, 0.3), 0.015, 0.0, rng)
    return t.finish("plank")


def pier():
    """Dressed sandstone pier 3.4 x 2.2, 4 m tall, ashlar courses with a batter, deep base course and fallen rubble at the foot. Scale Y in Unity to the pit depth."""
    t = T(); rng = random.Random(41); W, D, H = 3.4, 2.2, 4.0; rock = t.get("HeroRock"); dark = t.get("HeroRockDark")
    blk(dark, (0, 0, H / 2), (W - 0.6, D - 0.6, H), 0.04, 0.0, rng)
    courses = 8; ch = H / courses
    for ci in range(courses):
        w = W - ci * 0.03; d = D - ci * 0.03; z = (ci + 0.5) * ch
        for sy in (-1, 1):
            x = -w / 2 + (0.0 if ci % 2 == 0 else 0.7)
            while x < w / 2 - 0.05:
                ln = min(rng.uniform(1.0, 1.9), w / 2 - x)
                if ln > 0.25: blk(rock if rng.random() < 0.75 else dark, (x + ln / 2, sy * (d / 2 - 0.25), z), (ln - 0.03, 0.5, ch - 0.03), 0.05, 0.012, rng)
                x += ln
        for sx in (-1, 1):
            blk(rock if ci % 2 else dark, (sx * (w / 2 - 0.25), 0, z), (0.5, d - 1.0, ch - 0.03), 0.05, 0.012, rng)
    for sx in (-1, 1): blk(t.get("Hiero"), (sx * (W / 2 - 0.02), 0, H * 0.68), (0.04, D - 0.9, 0.22), 0.0, 0.0, rng)
    for sy in (-1, 1): blk(t.get("Hiero"), (0, sy * (D / 2 - 0.02), H * 0.68), (W - 0.9, 0.04, 0.22), 0.0, 0.0, rng)
    for i in range(7):                              # fallen rubble blocks
        a = rng.uniform(0, math.tau); r = rng.uniform(1.9, 2.5)
        blk(rock, (math.cos(a) * r * 1.0, math.sin(a) * r * 0.75, 0.22), (rng.uniform(0.5, 0.9), rng.uniform(0.4, 0.7), rng.uniform(0.35, 0.5)), 0.06, 0.02, rng, rz=rng.uniform(0, 3))
    return t.finish("seepier")


def pivot():
    """Pier cap slab with an iron axle on two stone bearing blocks and rusted retaining straps. z = 0 is the underside of the cap."""
    t = T(); rng = random.Random(51); rock = t.get("HeroRock")
    blk(t.get("HeroRockDark"), (0, 0, 0.14), (4.2, 3.0, 0.28), 0.06, 0.006, rng)
    blk(rock, (0, 0, 0.3), (3.6, 2.5, 0.08), 0.03, 0.0, rng)
    for sx in (-1, 1):
        blk(rock, (sx * 1.35, 0, 0.62), (0.7, 0.9, 0.55), 0.06, 0.01, rng)                     # bearing block
        blk(t.get("RustMetal"), (sx * 1.35, 0, 0.93), (0.78, 0.98, 0.12), 0.02, 0.0, rng)      # iron collar
    S2.tube(t.get("RustMetal"), [(-1.3, 0, 0.66), (1.3, 0, 0.66)], [0.2, 0.2], seg=14, tip=False, up=(0, 0, 1))
    for sx in (-1, 1): blk(t.get("RustMetal"), (sx * 1.33, 0, 0.66), (0.1, 0.55, 0.55), 0.02, 0.0, rng)   # axle end plates
    return t.finish("pivot")


def log():
    """Bark swing log: 14.4 m, r ~0.8, knotty ridged bark, flat cut ends with growth rings + cracks, hemp lashings at the rope points, iron eye bolts, snapped branch stubs. Axis along X."""
    t = T(); rng = random.Random(61); Lg = 14.4; r0 = 0.8
    N, M = 56, 20
    bm = t.get("Bark")
    rings = []
    ph = [rng.uniform(0, 6.28) for _ in range(4)]
    for i in range(N + 1):
        x = -Lg / 2 + 0.05 + (Lg - 0.1) * i / N; u = i / N
        taper = 1.0 - 0.06 * u + 0.03 * math.sin(u * 9)
        row = []
        for j in range(M):
            a = j / M * math.tau
            ridge = 0.035 * math.sin(a * 7 + ph[0] + x * 0.5) + 0.02 * math.sin(a * 13 + ph[1] - x * 1.1) + 0.025 * math.sin(x * 1.7 + ph[2] + a * 2)
            rr = r0 * taper + ridge + rng.uniform(-0.01, 0.01)
            if i in (0, N): rr -= 0.06                  # chamfer the cut ends
            row.append(bm.verts.new((x, math.cos(a) * rr, math.sin(a) * rr)))
        rings.append(row)
    for i in range(N):
        for j in range(M):
            try: bm.faces.new((rings[i][j], rings[i][(j + 1) % M], rings[i + 1][(j + 1) % M], rings[i + 1][j]))
            except ValueError: pass
    cutx = [-Lg / 2 + 0.05, Lg / 2 - 0.05]
    for e, x in enumerate(cutx):                        # end discs: pale wood, with dark growth rings and radial cracks proud by a few mm
        sgn = -1 if e == 0 else 1
        face = [bm.verts.new((x, v.co.y * 0.0, 0)) for v in ()]
        c = t.get("PlankWood"); ring_r = [r0 - 0.06 - 0.003, 0.0]
        outer = [c.verts.new((x, math.cos(j / M * math.tau) * (r0 - 0.06), math.sin(j / M * math.tau) * (r0 - 0.06))) for j in range(M)]
        ctr = c.verts.new((x + sgn * 0.01, 0, 0))
        for j in range(M):
            try: c.faces.new((outer[j], outer[(j + 1) % M], ctr) if sgn > 0 else (outer[(j + 1) % M], outer[j], ctr))
            except ValueError: pass
        d = t.get("WoodDark")
        for rr in (0.18, 0.34, 0.5, 0.64):
            S2.lathe if False else None
            pts = [(x + sgn * 0.012, math.cos(j / 24 * math.tau) * rr, math.sin(j / 24 * math.tau) * rr) for j in range(24)]
            for j in range(24):
                a_, b_ = pts[j], pts[(j + 1) % 24]
                blk(d, ((a_[0]), (a_[1] + b_[1]) / 2, (a_[2] + b_[2]) / 2), (0.01, 0.045, 0.045), 0.0, 0.0, rng, rx=0.0)
        for k in range(4):
            ang = rng.uniform(0, math.tau)
            blk(d, (x + sgn * 0.014, math.cos(ang) * 0.36, math.sin(ang) * 0.36), (0.012, 0.6, 0.035), 0.0, 0.0, rng, rx=ang)
    rope_t = t.get("Rope"); rust = t.get("RustMetal"); wd = t.get("WoodDark")
    for lx in (-5.6, 5.6):                              # hemp lashing wraps + iron eye bolt on top
        for k in range(7):
            S2.lathe(rope_t, [(lx - 0.3 + k * 0.1, 0.0)], 1, cap_top=False, cap_bot=False) if False else None
            for j in range(16):
                a = j / 16 * math.tau
                blk(rope_t, (lx - 0.3 + k * 0.1, math.cos(a) * (r0 + 0.005), math.sin(a) * (r0 + 0.005)), (0.085, 0.2, 0.05), 0.0, 0.0, rng, rx=a + math.pi / 2)
        blk(rust, (lx, 0, r0 + 0.1), (0.14, 0.14, 0.16), 0.02, 0.0, rng)
        eye = S2.tube(rust, [(lx - 0.1, 0, r0 + 0.3), (lx, 0, r0 + 0.42), (lx + 0.1, 0, r0 + 0.3)], [0.03, 0.03, 0.03], seg=5, tip=False, up=(0, 1, 0))
    for k in range(5):                                  # snapped branch stubs
        x = rng.uniform(-6, 6); a = rng.uniform(0, math.tau)
        if min(abs(x - 5.6), abs(x + 5.6)) < 1.0: continue
        blk(wd, (x, math.cos(a) * (r0 + 0.04), math.sin(a) * (r0 + 0.04)), (0.2, 0.12, 0.12), 0.02, 0.01, rng, rx=a)
    return t.finish("log")


def rope():
    """3 m of three-strand hemp rope hanging along Z (twist pitch ~0.35 m), an eye splice at the top. Stack in Unity."""
    t = T(); L = 3.0; steps = 48; rr = 0.04; R = 0.035
    bm = t.get("Rope"); S2.tube
    for s in range(3):
        pts = []
        for i in range(steps + 1):
            z = L * i / steps; a = z / 0.35 * math.tau + s * math.tau / 3
            pts.append((math.cos(a) * rr, math.sin(a) * rr, z))
        S2.tube(bm, pts, [R] * (steps + 1), seg=5, tip=False, up=(1, 0, 0))
    return t.finish("rope")


def beam():
    """Gate beam 18.6 x 0.9 x 1.1: squared timbers (two stacked), pegged joints, iron strap plates + rope-bearing eye bolts at +-5.6, corbel brackets at each pylon."""
    t = T(); rng = random.Random(71); Lb = 18.6; wd = t.get("WoodDark"); pw = t.get("PlankWood"); rust = t.get("RustMetal")
    x = -Lb / 2
    while x < Lb / 2 - 0.05:
        ln = min(rng.uniform(3.0, 5.5), Lb / 2 - x)
        blk(wd if rng.random() < 0.6 else pw, (x + ln / 2, 0, 0.35), (ln - 0.04, 0.9, 0.7), 0.05, 0.01, rng)
        for sy in (-1, 1): blk(rust, (x + 0.35, sy * 0.46, 0.5), (0.1, 0.03, 0.1), 0.0, 0.0, rng)
        x += ln
    blk(wd, (0, 0, 0.82), (Lb - 1.0, 0.7, 0.24), 0.04, 0.008, rng)
    for lx in (-5.6, 5.6):
        blk(rust, (lx, 0, 0.0), (0.7, 1.0, 0.1), 0.02, 0.0, rng)
        S2.tube(rust, [(lx - 0.12, 0, -0.1), (lx - 0.12, 0, -0.32), (lx + 0.12, 0, -0.32), (lx + 0.12, 0, -0.1)], [0.035] * 4, seg=5, tip=False, up=(0, 1, 0))
    for sx in (-1, 1):
        for sy in (-1, 1):
            blk(wd, (sx * 8.4, sy * 0.3, 0.1), (1.2, 0.18, 0.18), 0.02, 0.0, rng, rx=0.0)
    return t.finish("beam")


def sill():
    """Dressed ravine-lip sill: 6.4 x 1.4 x 0.6 coursed slabs with a chamfered coping, sunk edge. For both lips of the see-saw ravine."""
    t = T(); rng = random.Random(81); rock = t.get("HeroRock"); dark = t.get("HeroRockDark")
    x = -3.2
    while x < 3.15:
        ln = min(rng.uniform(1.0, 1.7), 3.2 - x)
        if ln > 0.3: blk(rock if rng.random() < 0.7 else dark, (x + ln / 2, 0, 0.3), (ln - 0.03, 1.4, 0.6), 0.05, 0.012, rng, rz=rng.uniform(-0.01, 0.01))
        x += ln
    blk(dark, (0, -0.15, 0.62), (6.3, 0.7, 0.08), 0.03, 0.0, rng)
    return t.finish("sill")


def kicker_lip():
    """Broken plank lip for the riverbed kicker: nine 1 m planks over three joists, lip at y = 0 (planks overhang to +0.3), two planks snapped short with jagged ends, one missing, one hanging by a nail,
    orange-painted tips, joist ends poking out. Origin = bbox centre (planks 0.1 thick sit on 0.18 joists: sink 0.26 m into the earth in Unity)."""
    t = T(); rng = random.Random(91); pw = t.get("PlankWood"); wd = t.get("WoodDark"); rust = t.get("RustMetal"); st = t.get("Stripe")
    n = 9; w = 1.0; Lp = 1.9
    for yj in (-1.65, -0.85, -0.12):
        blk(wd, (0, yj, 0.09), (n * w + 0.3, 0.2, 0.18), 0.03, 0.006, rng)
    blk(wd, (n * w / 2 + 0.15, 0.0, 0.09), (0.3, 0.2, 0.18), 0.02, 0.01, rng)
    for i in range(n):
        x = -n * w / 2 + (i + 0.5) * w
        if i == 3: continue                                   # missing plank: joists show
        top = 0.18
        if i in (1, 6):                                       # snapped short with a jagged tip
            ln = rng.uniform(1.15, 1.5); y1 = -Lp + ln
            blk(pw, (x, (-Lp + y1) / 2, top + 0.05), (w - 0.05, ln, 0.1), 0.02, 0.008, rng)
            for k in range(3):
                blk(pw, (x - 0.3 + k * 0.3, y1 + 0.07 + 0.05 * rng.random(), top + 0.05), (0.2, 0.2, 0.09), 0.01, 0.01, rng, rz=rng.uniform(-0.6, 0.6), rx=rng.uniform(-0.15, 0.1))
        elif i == 7:                                          # hanging by one nail: drooped over the lip
            blk(pw, (x, -0.5, top + 0.05), (w - 0.05, 0.9, 0.1), 0.02, 0.006, rng)
            blk(pw, (x + 0.05, 0.55, top - 0.2), (w - 0.1, 1.25, 0.1), 0.02, 0.008, rng, rx=-0.55)
        else:
            ln = Lp + 0.3
            blk(pw if i % 3 else wd, (x, -Lp + ln / 2, top + 0.05), (w - 0.05, ln, 0.1), 0.02, 0.008, rng, rx=rng.uniform(-0.006, 0.006))
            blk(st, (x, 0.22, top + 0.103), (w - 0.1, 0.16, 0.008), 0.0, 0.0, rng)    # orange paint on the leading edge
        for yn in (-1.65, -0.85, -0.12):
            for dx in (-0.3, 0.3): blk(rust, (x + dx, yn, top + 0.105), (0.05, 0.05, 0.02), 0.0, 0.0, rng)
    return t.finish("kicker_lip")


A = {"Own_Desert_Slap_SeePlank_01": plank, "Own_Desert_Slap_SeePier_01": pier, "Own_Desert_Slap_SeePivot_01": pivot, "Own_Desert_Slap_SwingLog_01": log,
     "Own_Desert_Slap_SwingRope_01": rope, "Own_Desert_Slap_SwingBeam_01": beam, "Own_Desert_RiverKickerLip_01": kicker_lip}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Slapart")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
