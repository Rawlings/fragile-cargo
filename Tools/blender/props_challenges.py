"""Own_Desert_* on-route challenge art (lane CHALLENGEART, 2026-12-15): plank / sheet-metal kicker ramps, rusted wreck hulks (truck, bus shell, wagon), a block-built stone oasis gate
and chunky pad rocks. Textured roles (HullRust/HullTeal/HullSand/SheetMetal/PlankWood/GateStone/DuneRock) carry box-projected UVs (1 UV = TEXM metres) and are mapped to CC0 Poly Haven
textures by OwnAssets.RoleMaterial. Everything is static and solid: the Unity side adds MeshColliders from these same meshes (collider == mesh).
Origin = footprint centre, z = lowest point (ground() in common). Ramps: climb along +Y; the bottom SKIRT metres are buried so a slope never opens a gap.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_challenges.py [-- Kicker Wreck Gate PadRock]"""
import sys, os, math, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from props_desert import tube
from props_oasis import bx, PAL  # registers the oasis palette roles
from props_railway import wheel
from props_rocks import lump

TEX = {"HullRust": 1.6, "HullTeal": 1.6, "HullSand": 1.6, "SheetMetal": 1.6, "PlankWood": 1.4, "GateStone": 2.2, "DuneRock": 2.0}
for k, v in dict(HullRust=(0.55, 0.30, 0.18), HullTeal=(0.35, 0.50, 0.46), HullSand=(0.70, 0.60, 0.44), SheetMetal=(0.55, 0.55, 0.57), PlankWood=(0.55, 0.42, 0.30),
                 GateStone=(0.72, 0.58, 0.42), DuneRock=(0.66, 0.50, 0.36), Hiero=(0.30, 0.20, 0.13), Stripe=(0.80, 0.38, 0.12), RustMetal=(0.40, 0.19, 0.08),
                 WoodDark=(0.25, 0.17, 0.11), Dark=(0.05, 0.05, 0.055), Teal=(0.16, 0.38, 0.34)).items():
    C.PALETTE[k] = v


def box_uv(bm, scale):
    """Box projection: each face takes the two axes perpendicular to its dominant normal axis (world metres / scale)."""
    uv = bm.loops.layers.uv.verify(); bm.normal_update()
    for f in bm.faces:
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i])); a, b = [i for i in range(3) if i != ax]
        for lp in f.loops: lp[uv].uv = (lp.vert.co[a] / scale, lp.vert.co[b] / scale)


class T:
    """One bmesh per role (flat-shaded), box-UV'd for textured roles, joined WITHOUT smart-project so the UVs survive."""
    def __init__(self): self.bm = {}; self.norecalc = set(); self.smooth = set()   # VEG: cloth roles keep their authored winding / smooth shading
    def get(self, role):
        if role not in self.bm: self.bm[role] = bmesh.new()
        return self.bm[role]
    def finish(self, name):
        for role, bm in self.bm.items():
            bmesh.ops.triangulate(bm, faces=bm.faces[:])
            if role not in self.norecalc: bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            box_uv(bm, TEX.get(role, 2.0)); C.new_obj(f"{name}_{role}", bm, role, smooth=role in self.smooth)
        bpy.ops.object.select_all(action='DESELECT')
        meshes = [o for o in bpy.data.objects if o.type == 'MESH']; bpy.context.view_layer.objects.active = meshes[0]
        for o in meshes: o.select_set(True)
        bpy.ops.object.join(); j = bpy.context.view_layer.objects.active; j.name = name
        return j


def prism(bm, poly, x0, x1):
    """Extrude a (y, z) polygon between x0 and x1."""
    a = [bm.verts.new((x0, y, z)) for y, z in poly]; b = [bm.verts.new((x1, y, z)) for y, z in poly]; n = len(poly)
    for f in (a[::-1], b):
        try: bm.faces.new(f)
        except ValueError: pass
    for i in range(n):
        try: bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
        except ValueError: pass


SKIRT = 1.0


def ramp(kind, w, L, h, e=1.0):
    """Kicker: deck rises from the toe (y=0) to height h at y=L; solid sides + back wall, SKIRT buried below the toe."""
    t = T(); S = SKIRT; plank = kind == "plank"
    deck = "PlankWood" if plank else "SheetMetal"; side = "PlankWood" if plank else "HullRust"; kerb = "WoodDark" if plank else "RustMetal"
    # profile z(y) = h (y/L)^e: e>1 starts flat (no bumper kink at the toe) and ends steepest, so the lip throws the car up (e=1 is a straight wedge)
    N = 10; ys = [L * i / N for i in range(N + 1)]
    prof = lambda y: h * (y / L) ** e
    top = [(y, S + 0.02 + prof(y) * (1 - 0.02 / max(h, 0.1))) for y in ys]
    prism(t.get(deck), top + [(L, S + h - 0.2)] + [(y, S + prof(y) - 0.2) for y in ys[-2::-1] if y > 0] + [(0, S)], -w / 2, w / 2)
    for sx in (-1, 1):
        x0, x1 = (sx * w / 2 - 0.2, sx * w / 2) if sx > 0 else (sx * w / 2, sx * w / 2 + 0.2)
        prism(t.get(side), [(0, 0), (0, S)] + [(y, S + prof(y) - 0.2) for y in ys[1:]] + [(L, 0)], x0, x1)
        xa, xb = min(sx * w / 2 - 0.24 * sx, sx * w / 2 + 0.04 * sx), max(sx * w / 2 - 0.24 * sx, sx * w / 2 + 0.04 * sx)
        prism(t.get(kerb), [(y, S + 0.05 + prof(y)) for y in ys] + [(y, S + 0.14 + prof(y)) for y in ys[::-1]], xa, xb)
    prism(t.get(side), [(L - 0.25, 0), (L - 0.25, S + h - 0.2), (L, S + h - 0.2), (L, 0)], -w / 2, w / 2)
    ang = math.atan2(h - 0.05, L)
    n = max(3, int(L / 1.1))
    for i in range(1, n + 1):
        y = L * i / (n + 1)
        if plank: bx(t.get("WoodDark"), (0, y, S + 0.05 + prof(y) + 0.035), (w - 0.5, 0.16, 0.05), rx=math.atan2(prof(y + 0.1) - prof(y), 0.1))
        else:
            bx(t.get("RustMetal"), (0, y, S + 0.05 + prof(y) + 0.03), (w - 0.5, 0.10, 0.04), rx=math.atan2(prof(y + 0.1) - prof(y), 0.1))
    for i in range(3):   # faded hazard stripes + a few bolt heads on the outer faces
        y = L * (0.2 + 0.28 * i)
        for sx in (-1, 1):
            zc = S + (h - 0.2) * y / L * 0.5 + 0.1
            bx(t.get("Stripe"), (sx * (w / 2 + 0.005), y, zc), (0.04, 0.5, max(0.3, (S + h * y / L) * 0.5)))
    if plank:  # visible trestle legs beyond the toe-end sides: a short sleeper under each side
        for sx in (-1, 1): bx(t.get("WoodDark"), (sx * (w / 2 - 0.1), L * 0.5, S * 0.55), (0.35, 0.35, 0.2), rot=0.0)
    return t.finish("ramp")


def bank(t, w, L, S, prof, rnd, side, role="DuneRock"):
    """GROUND3: lumpy earth/rock bank flanking the deck: a lofted 4-point profile per slice, outer face falling from the deck edge to buried ground, noise-displaced; closed ends."""
    ys = [L * i / 24 for i in range(25)]; bm = t.get(role); rings = []
    ph = rnd.uniform(0, 6.28); ph2 = rnd.uniform(0, 6.28)
    for y in ys:
        n1 = math.sin(y * 0.9 + ph) * 0.18 + math.sin(y * 2.3 + ph2) * 0.08; n2 = math.sin(y * 1.3 + ph2) * 0.22
        e = prof(y); x0 = w / 2
        pts = [(x0 - 0.05, S + e - 0.04), (x0 + 0.35 + n1 * 0.4, S + e * 0.78 + 0.10), (x0 + 0.85 + n1, S + e * 0.40 + 0.18 + n2 * 0.1), (x0 + 1.5 + n1 + n2 * 0.3, S + 0.02 + 0.10 * e), (x0 + 1.9 + n1, S - 0.35)]
        rings.append([bm.verts.new((side * x, y, z)) for x, z in pts])
    for i in range(len(rings) - 1):
        for j in range(len(rings[0]) - 1):
            a, b, c, d = rings[i][j], rings[i + 1][j], rings[i + 1][j + 1], rings[i][j + 1]
            try: bm.faces.new((a, b, c, d) if side > 0 else (a, d, c, b))
            except ValueError: pass
    for r in (rings[0], rings[-1]):
        try: bm.faces.new(r if (r is rings[-1]) == (side > 0) else r[::-1])
        except ValueError: pass
    # tumbled rocks along the foot of the bank
    for i in range(int(L / 1.8)):
        y = rnd.uniform(0.5, L - 0.5); e = prof(y); r = rnd.uniform(0.3, 0.55)
        lump(t.get("DuneRock"), seed=rnd.randint(1, 999), center=tuple(c / 1.28 for c in (side * (w / 2 + 1.5 + rnd.uniform(-0.2, 0.5)), y, S + 0.05 + r * 0.45 + 0.12 * e)), radii=(r * 0.7, r * 0.8, r * 0.5), noise=0.2, facet=0.05, detail=1, flat_bot=-0.5)


def ramp_earth(kind, w, L, h, e=1.0, ease=None):
    """GROUND3: textured earth-and-timber kicker. Same top surface as ramp() (collider/profile contract), but: individually laid planks of mixed tone, bevelled edge beams, buried-post trestle
    braces on the flanks, lumpy earth/rock banks with tumbled stones, a strapped steel lip and a hazard-striped back."""
    t = T(); S = SKIRT; rnd = random.Random(int(w * 100 + L * 10 + h * 7))
    N = 14; ys = [L * i / N for i in range(N + 1)]
    prof = lambda y: h * (y / L) ** e
    if ease:   # CREST: cubic Hermite with toe slope m0 and LIP slope m1 (in units of the mean slope h/L): same total rise, but the last metres flatten (14 deg -> ~7 deg at the lip) so a squatted car's rear skid slides over the crest instead of hitting it
        m0, m1 = ease
        def prof(y, h=h, L=L, m0=m0, m1=m1):
            u = min(max(y / L, 0.0), 1.0)
            return h * ((u**3 - 2*u**2 + u) * m0 + (-2*u**3 + 3*u**2) + (u**3 - u**2) * m1)
    slope = lambda y: math.atan2(prof(min(y + 0.1, L)) - prof(max(y - 0.1, 0)), min(y + 0.1, L) - max(y - 0.1, 0))
    top = [(y, S + 0.02 + prof(y) * (1 - 0.02 / max(h, 0.1))) for y in ys]
    # structural wedge below the planking (hidden mostly: earth fill colour so gaps between boards read as dark earth, not sky)
    prism(t.get("DuneRock"), top + [(L, S + h - 0.2)] + [(y, S + prof(y) - 0.2) for y in ys[-2::-1] if y > 0] + [(0, S)], -w / 2, w / 2)
    # planks: ~0.32 m boards laid across the width, tiny gaps, alternating tones, slight height/skew jitter
    y = 0.0; k = 0
    while y < L - 0.05:
        bw = rnd.choice([0.26, 0.30, 0.34, 0.38]); yc = min(y + bw / 2, L - 0.02); role = rnd.choice(["PlankWood", "PlankWood", "PlankWood", "WoodDark"])
        z = S + 0.05 + prof(yc) + 0.035 + rnd.uniform(-0.006, 0.012)
        bx(t.get(role), (0, yc, z), (w - 0.06, bw - 0.03, 0.07), rx=slope(yc), rot=rnd.uniform(-0.004, 0.004))
        if k % 5 == 2:   # a patched, darker board with nail heads
            for sx in (-1, 1): bx(t.get("RustMetal"), (sx * (w / 2 - 0.35), yc, z + 0.045), (0.07, 0.07, 0.03), rx=slope(yc))
        y += bw; k += 1
    # side beams (bevelled by a lower inner step) + post/brace trestle on the flanks
    for sx in (-1, 1):
        for (xo, wd, zo, hh, role) in ((sx * (w / 2 + 0.02), 0.34, 0.16, 0.26, "WoodDark"), (sx * (w / 2 - 0.12), 0.14, 0.28, 0.08, "PlankWood")):
            top_pts = [(yy, S + 0.05 + prof(yy) + zo) for yy in ys]
            prism(t.get(role), [(yy, z - hh * 0.5) for yy, z in top_pts] + [(yy, z + hh * 0.5) for yy, z in top_pts[::-1]], xo - wd / 2, xo + wd / 2)
        n = max(3, int(L / 2.6))
        for i in range(n + 1):
            yy = L * (0.04 + 0.92 * i / n); z = S + 0.05 + prof(yy)
            bx(t.get("WoodDark"), (sx * (w / 2 + 0.55), yy, (z + 0.05) * 0.5 + 0.1), (0.24, 0.24, z + 0.1))                        # post
            if i < n:
                y2 = L * (0.04 + 0.92 * (i + 1) / n); z2 = S + 0.05 + prof(y2); ang = math.atan2(z2 - z, y2 - yy)
                bx(t.get("PlankWood"), (sx * (w / 2 + 0.72), (yy + y2) / 2, (z + z2) / 2 * 0.7 + 0.3), (0.12, math.hypot(y2 - yy, z2 - z) * 0.9, 0.2), rx=ang * 1.0)   # diagonal brace
    bank(t, w, L, S, prof, rnd, 1); bank(t, w, L, S, prof, rnd, -1)
    # strapped steel lip + hazard stripe, back wall in earth with stone courses
    bx(t.get("RustMetal"), (0, L - 0.12, S + h + 0.03), (w - 0.1, 0.22, 0.07), rx=slope(L))
    for i in range(6): bx(t.get("Stripe"), (-w / 2 + 0.6 + i * (w - 1.2) / 5, L - 0.3, S + h + 0.07), (0.2, 0.3, 0.02), rx=slope(L), rot=0.6)
    prism(t.get("DuneRock"), [(L - 0.35, 0), (L - 0.35, S + h - 0.2), (L, S + h - 0.2), (L, 0)], -w / 2 - 1.2, w / 2 + 1.2)
    return t.finish("ramp")


def wreck_wheel(t, x, y, r, flat=0.0):
    wheel(t.get("Dark"), x, y, r - flat)
    wheel(t.get("RustMetal"), x * 0.985, y, r * 0.55)


def truck():
    t = T(); hr = "HullRust"; z0 = 0.55
    for x in (-0.85, 0.85):
        bx(t.get("RustMetal"), (x, 0, z0 + 0.45), (0.18, 8.4, 0.3))                      # chassis rails
    for y in (-3.0, -1.6, 2.4):
        for x in (-1.0, 1.0): wreck_wheel(t, x, y, 0.62, 0.07 if y == 2.4 else 0.0)
    bx(t.get("RustMetal"), (0, 2.4, 0.9), (2.2, 0.15, 0.15))                              # axle
    bx(t.get(hr), (0, 3.6, 1.5), (2.0, 1.3, 0.85))                                        # engine bay shell
    bx(t.get("Dark"), (0, 3.6, 1.9), (1.2, 0.9, 0.5))                                     # exposed engine, hood gone
    bx(t.get(hr), (-1.05, 3.6, 1.55), (0.1, 1.2, 0.5), rx=0.3)                            # bent fender
    bx(t.get(hr), (0, 1.8, 1.3), (2.2, 1.9, 0.12))                                        # cab floor
    for x in (-1.08, 1.08):
        bx(t.get(hr), (x, 1.8, 1.65), (0.1, 1.9, 0.75))                                   # door skins (lower)
        for y in (0.9, 2.7): bx(t.get(hr), (x, y, 2.35), (0.12, 0.12, 1.1))               # window pillars
    bx(t.get(hr), (0, 0.85, 2.0), (2.2, 0.12, 1.5))                                       # back of cab
    bx(t.get("Dark"), (0, 1.1, 1.65), (1.6, 0.55, 0.5))                                   # seat
    bx(t.get(hr), (0, 1.8, 2.95), (2.3, 2.1, 0.1), ry=0.05, rx=0.04)                       # roof, dented
    bx(t.get(hr), (0, 2.85, 2.2), (2.1, 0.1, 0.1), rx=0.0)                                # windscreen top frame
    bx(t.get(hr), (0.55, 2.85, 2.4), (0.1, 0.1, 1.0), rot=0.0)                            # windscreen post
    for i in range(6):                                                                    # flatbed deck planks, one missing
        if i == 3: continue
        bx(t.get("PlankWood"), (-0.8 + i * 0.35 * 1.0 - 0.0, -2.5, 1.18), (0.34, 3.2, 0.08), rot=0.0)
    for s in (-1, 1):
        for k in range(2):
            if s > 0 and k == 1 and True: bx(t.get("PlankWood"), (s * 1.3, -4.2, 0.12), (0.1, 3.0, 0.22), rot=0.35)   # fallen side board
            else: bx(t.get("PlankWood"), (s * 1.06, -2.5 - k * 0.2, 1.4 + k * 0.26), (0.06, 3.6, 0.22))
    bx(t.get("PlankWood"), (0, -4.15, 1.45), (2.2, 0.07, 0.5), rx=-0.25)                  # tailgate hanging open
    bx(t.get("Stripe"), (0, -4.18, 1.5), (0.7, 0.02, 0.25), rx=-0.25)
    bx(t.get("RustMetal"), (0, 4.45, 0.95), (2.1, 0.2, 0.22))                             # bumper
    return t.finish("truck")


def bus():
    t = T(); hs = "HullSand"; ht = "HullTeal"; L = 8.6; W = 2.5
    bx(t.get("RustMetal"), (0, 0, 0.75), (W, L, 0.2))                                     # floor
    for s in (-1, 1):
        x = s * (W / 2 - 0.05)
        bx(t.get(ht), (x, 0, 1.15), (0.1, L, 0.7))                                        # lower skin
        bx(t.get(hs), (x, 0, 1.6), (0.1, L, 0.2))                                         # cream stripe
        bx(t.get(ht), (x, 0, 2.7), (0.1, L, 0.35))                                        # window header
        for i in range(9):
            y = -L / 2 + 0.2 + i * (L - 0.4) / 8
            bx(t.get(ht), (x, y, 2.15), (0.12, 0.2, 1.0))                                 # pillars between windows
        bx(t.get("Stripe"), (s * (W / 2 + 0.005), 0, 1.15), (0.02, L * 0.8, 0.12))        # faded livery band
    bx(t.get(ht), (0, L / 2 - 0.05, 1.45), (W, 0.1, 1.4))                                 # rear skin
    bx(t.get(ht), (0, -L / 2 + 0.05, 1.15), (W, 0.1, 0.7))                                # front lower
    for x in (-1.0, 1.0): bx(t.get(ht), (x, -L / 2 + 0.05, 2.2), (0.15, 0.1, 1.0))        # windscreen posts
    bx(t.get(ht), (0, -L / 2 + 0.05, 2.75), (W, 0.1, 0.3))
    bx(t.get(hs), (-0.65, 0, 3.0), (1.1, L, 0.1), ry=-0.04)                               # roof, left half
    bx(t.get(hs), (0.75, 0, 3.0), (1.1, L, 0.1), ry=0.0)
    bx(t.get(hs), (0.05, 1.0, 2.85), (0.9, 3.0, 0.1), ry=0.25)                            # caved-in section
    for i in range(5):
        for s in (-1, 1): bx(t.get("RustMetal"), (s * 0.7, -2.6 + i * 1.3, 1.1), (0.7, 0.5, 0.6))   # seat bases (backs rusted away)
    for y in (-2.9, 2.1, 3.1):
        for x in (-1.2, 1.2): wreck_wheel(t, x, y, 0.55, 0.06)
    bx(t.get("Dark"), (0, -L / 2 + 0.6, 1.5), (1.4, 0.4, 0.4))                            # dash
    bx(t.get("RustMetal"), (0, -L / 2 - 0.08, 0.7), (W, 0.2, 0.25))                       # bumper
    return t.finish("bus")


def wagon():
    t = T(); pw = "PlankWood"; rnd = random.Random(7)
    bx(t.get("RustMetal"), (0, 0, 0.78), (2.0, 5.4, 0.18))
    for i in range(7):
        if i == 4: continue
        bx(t.get(pw), (-0.9 + i * 0.3, 0.0, 0.92), (0.28, 5.2, 0.07))
    for s in (-1, 1):
        for k in range(4):
            if s < 0 and k == 3: bx(t.get(pw), (s * 1.5, -1.0, 0.12), (0.06, 2.4, 0.2), rot=0.4); continue
            for seg in range(2):
                if (s > 0 and k == 2 and seg == 1): continue
                bx(t.get(pw), (s * 1.0, -1.35 + seg * 2.7, 1.1 + k * 0.28), (0.06, 2.6, 0.24), ry=rnd.uniform(-0.03, 0.03))
    for y in (-2.5, 2.5): bx(t.get(pw), (0, y, 1.55), (2.1, 0.07, 0.95))                  # end boards
    bx(t.get(pw), (0.3, 2.62, 1.2), (1.5, 0.07, 0.6), rx=0.5)                             # one falling off
    bx(t.get("WoodDark"), (0, 3.9, 0.75), (0.12, 2.8, 0.12), rx=-0.12)                    # drawbar
    for y, flat in ((-1.7, 0.0), (1.7, 0.0)):
        for x in (-1.05, 1.05):
            if x < 0 and y > 0: continue                                                   # a wheel has come off
            wheel(t.get("RustMetal"), x, y, 0.5); wheel(t.get("WoodDark"), x * 0.98, y, 0.42)
    bx(t.get("WoodDark"), (-1.6, 1.7, 0.1), (0.2, 0.95, 0.95), rot=0.0)                    # lost wheel lying flat
    bx(t.get("RustMetal"), (-1.6, 1.7, 0.22), (0.22, 1.0, 1.0), rot=0.4)
    for i in range(3): bx(t.get(pw), (0.1 + i * 0.1, -0.5 + i * 0.4, 1.0), (0.5, 0.5, 0.3), rot=i)   # spilled load
    return t.finish("wagon")


def gate():
    """Block-built sandstone gate: coursed pillars on a stepped plinth, five-block lintel, notched cap, carved glyph bands. Clear span 11.6 m (as Gate_01)."""
    t = T(); g = "GateStone"; rnd = random.Random(11)
    for sgn in (-1, 1):
        x = sgn * 6.8
        bx(t.get("GateStone"), (x, 0, 0.35), (3.1, 3.1, 0.7)); bx(t.get(g), (x, 0, 0.95), (2.7, 2.7, 0.5))
        z = 1.2; i = 0
        while z < 6.0:
            hgt = 0.72 if i % 3 else 0.9; wob = rnd.uniform(-0.04, 0.04); tp = 1.0
            bx(t.get(g), (x + wob, wob, z + hgt / 2), (2.1 - 0.02 * i, 2.1 - 0.02 * i, hgt), rot=rnd.uniform(-0.025, 0.025)); z += hgt; i += 1
            if i == 4:   # carved glyph band
                for face in (-1, 1):
                    bx(t.get("Hiero"), (x, face * 1.03, z - 0.35), (1.7, 0.05, 0.5))
                    for k in range(5): bx(t.get(g), (x - 0.7 + k * 0.35, face * 1.06, z - 0.35), (0.14, 0.05, 0.36))
        bx(t.get(g), (x, 0, z + 0.2), (2.6, 2.6, 0.4)); bx(t.get("Teal"), (x, 1.07, 3.2), (1.5, 0.04, 0.4)); bx(t.get("Teal"), (x, -1.07, 3.2), (1.5, 0.04, 0.4))
    zl = 6.4
    for k in range(5):
        bx(t.get(g), (-6.6 + k * 3.3, 0, zl + 0.5), (3.32, 1.8, 1.0), rot=rnd.uniform(-0.01, 0.01))
    bx(t.get(g), (0, 0, zl + 1.2), (16.8, 2.1, 0.45))
    for face in (-1, 1):
        bx(t.get("Hiero"), (0, face * 0.93, zl + 0.5), (11.0, 0.05, 0.55))
        for k in range(24): bx(t.get(g), (-5.5 + k * 0.48, face * 0.96, zl + 0.5), (0.2, 0.05, 0.38))
    for k in range(5): bx(t.get(g), (-6.4 + k * 3.2, 0, zl + 1.75), (1.6, 1.5, 0.65), taper=0.8)
    return t.finish("gate")


def padrock(seed, radii, flat=None):
    def f():
        t = T(); bm = t.get("DuneRock"); lump(bm, seed=seed, center=(0, 0, radii[2] * 0.7), radii=radii, noise=0.2, facet=0.05, detail=2, flat_bot=-0.45, flat_top=flat)
        return t.finish("rock")
    return f


A = {"Own_Desert_Kicker_Plank_A": lambda: ramp_earth("plank", 7.5, 14.0, 2.4, 1.5), "Own_Desert_Kicker_Plank_C": lambda: ramp_earth("plank", 7.5, 14.0, 2.4, ease=(0.35, 0.70)), "Own_Desert_Kicker_Plank_B": lambda: ramp_earth("plank", 4.5, 9.0, 1.8),
     "Own_Desert_Kicker_Metal_A": lambda: ramp_earth("earth", 7.0, 13.0, 3.4), "Own_Desert_Kicker_Metal_B": lambda: ramp("metal", 5.0, 6.0, 1.4),
     "Own_Desert_Wreck_Truck_01": truck, "Own_Desert_Wreck_Bus_01": bus, "Own_Desert_Wreck_Wagon_01": wagon, "Own_Desert_Gate_02": gate,
     "Own_Desert_PadRock_01": padrock(31, (0.55, 0.45, 0.4)), "Own_Desert_PadRock_02": padrock(32, (0.7, 0.4, 0.35), 0.6), "Own_Desert_PadRock_03": padrock(33, (0.45, 0.5, 0.5))}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Desert")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
