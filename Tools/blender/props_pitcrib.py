"""Timber / earth cribbing for the Amazon culvert + ford pits (replaces the flat stock-Lit slab visuals of Ramp / Deck / Cheek / PitWall / ClimbOut in AmazonChallenges.Team.cs;
the box colliders stay, only the drawn boxes are hidden) and the muted pit hazard markers (Own_Prop_PitBand / Own_Prop_PitPost, replacing the glossy yellow/black chevron strip).
Models are built in the SAME frame as the physics slab: pivot = top-surface centre of the block (z = 0 is the drive/walk surface), X across, Y along, Z up, skirt below to z = -2.5.
Own_Prop_CribDeck_01..03   11.2 x 3.0   plank deck + crib face on the +Y end (the deck that ends at a pit)      Own_Prop_CribDeckPlain_01..02   same, no face
Own_Prop_CribCheek_01..02   4.8 x 3.0    earth-topped block, log / plank crib on both long sides (shoulder beside a deck)
Own_Prop_CribWall_01..03    4.8 x 7.9    the same block, long (the wall beside the pit)
Own_Prop_CribRamp_01..02    11.2 x 8.2   plank ramp, cleats, log crib kerb on both sides        Own_Prop_CribClimb_01..02   11.2 x 4.4   the short climb-out ramp (no side walls)
Styles: 0 = round-log crib with rope straps, 1 = vertical stakes + horizontal boards, 2 = rock footing + log courses. PropVC vertex colour: AO, mud splash at the base, moss on damp logs.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_pitcrib.py [-- Own_Prop_CribWall_01 ...]"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector
import common as C
import props_obstacles as PO
import gorge_ao
from gorge_ao import tint_obj, ensure_col, bake_ao, box_uv_missing, vc_roles

gorge_ao.VC_ROLES |= {"Rock", "PaintOchre", "EarthFill"}
C.PALETTE.update(PaintOchre=(0.44, 0.28, 0.11), EarthFill=(0.30, 0.25, 0.12), WoodGrey=(0.50, 0.45, 0.38), MudCake=(0.36, 0.20, 0.12), MossCover=(0.30, 0.38, 0.16), WoodEnd=(0.66, 0.52, 0.33))
MODE = ''
W, D, R, TH = 11.2, 2.5, 0.23, 0.09     # deck width, skirt depth, crib log radius, plank thickness


def noise(x, y, z, f=1.0):
    x, y, z = x * f, y * f, z * f
    return 0.5 + 0.5 * math.sin(x * 2.3 + math.sin(y * 1.7 + z * 2.9) * 1.8) * math.cos(y * 3.1 - z * 1.3 + math.sin(x * 4.1) * 1.2)


def made(fn):
    before = set(bpy.data.objects); fn()
    return [o for o in bpy.data.objects if o not in before]


def rlog(c, length, r, axis, seed, tone):
    for o in made(lambda: PO.log("CribLog", c, length, r, axis, seg=7, seed=seed)):
        tint_obj(o, tone)
        for i, m in enumerate(o.data.materials):
            if m is not None and m.name == "Bark": o.data.materials[i] = C.mat("LogBark")


def strip(role, c, size, tone=0.8, rot=(0, 0, 0)):
    tint_obj(C.box("Strip", role, c, size, bevel=0.0, rot=rot), tone)


def crib_face(axis, off, a0, a1, side, rnd, style, z_top=-0.03, depth=D, bottom_visible=1.9):
    """A retaining wall face. axis 'Y': wall runs along Y at X = off, outward side = +-1 (X). axis 'X': runs along X at Y = off, outward = +-1 (Y). Outer surface at `off`."""
    d = 0.44; c_off = off - side * R
    def P(t, zc, o=0.0):      # position along the wall t, height zc, extra outward offset o
        return (c_off + side * o, t, zc) if axis == 'Y' else (t, c_off + side * o, zc)
    zs = []; zc = z_top - R
    while zc - R >= -depth + 0.02: zs.append(zc); zc -= d
    for k, zc in enumerate(zs):
        if style == 2 and zc < -1.15: continue            # rock footing instead of the low courses
        if style == 1 and k > 0:                          # horizontal boards between stakes (top course stays a log rail)
            board_h = 0.23; zb = z_top - 2 * R - (k - 1) * d * 0.55
            if zb - board_h < -depth: continue
            continue
        pos = a0 - (rnd.uniform(0.0, 1.3) if k % 2 else 0.0)
        while pos < a1 - 0.05:
            ln = rnd.uniform(2.2, 3.6) if pos > a0 + 0.01 else (rnd.uniform(1.0, 2.4) if k % 2 else rnd.uniform(2.3, 3.4))
            s0, s1 = max(pos, a0), min(pos + ln, a1); pos += ln
            if s1 - s0 < 0.25: continue
            rr = R * rnd.uniform(0.93, 1.1)
            c = P((s0 + s1) / 2, zc + rnd.uniform(-0.015, 0.015), rnd.uniform(-0.02, 0.03))
            rlog(c, s1 - s0 - 0.03, rr, axis, rnd.randrange(10 ** 6), rnd.uniform(0.62, 1.0))
    if style == 1:       # boards below the rail course, in front of the inner side of the stakes
        zb = z_top - 2 * R - 0.02; k = 0
        while zb - 0.2 > -depth:
            pos = a0 - (rnd.uniform(0.0, 1.0) if k % 2 else 0.0)
            while pos < a1 - 0.05:
                ln = rnd.uniform(1.4, 2.8); s0, s1 = max(pos, a0), min(pos + ln, a1); pos += ln
                if s1 - s0 < 0.2: continue
                role = rnd.choice(("Wood", "Wood", "WoodDark", "WoodGrey")); size = (s1 - s0 - 0.02, 0.07, 0.2) if axis == 'Y' else (s1 - s0 - 0.02, 0.07, 0.2)
                ctr = P((s0 + s1) / 2, zb - 0.1, -0.035)
                if axis == 'Y': ctr = (ctr[0], ctr[1], ctr[2]); sz = (0.07, s1 - s0 - 0.02, 0.2)
                else: sz = (s1 - s0 - 0.02, 0.07, 0.2)
                strip(role, ctr, sz, rnd.uniform(0.62, 1.05))
            zb -= 0.215; k += 1
    if style == 2:       # fieldstone footing: big rounded rocks at the foot
        t = a0 + 0.4
        while t < a1 - 0.2:
            rx = rnd.uniform(0.34, 0.5); o = C.blob("Foot", "Rock", P(t, -depth + 0.5 + rnd.uniform(0, 0.35), 0.03), (0.34, rx, 0.36) if axis == 'Y' else (rx, 0.34, 0.36), seed=rnd.randrange(999), detail=1, noise=0.18)
            tint_obj(o, rnd.uniform(0.55, 0.9)); t += rnd.uniform(0.8, 1.1)
    # stakes (style 1) or rope straps (0, 2): every ~1.6 m, from the top down to the visible foot
    t = a0 + rnd.uniform(0.5, 1.0); depth_v = min(depth - 0.2, bottom_visible + 0.4)
    while t < a1 - 0.3:
        if style == 1:
            sz = (0.15, 0.15, depth_v + 0.1) if axis == 'Y' else (0.15, 0.15, depth_v + 0.1)
            c = P(t, z_top - depth_v / 2 + 0.05, 0.085); strip("WoodDark", c, sz, rnd.uniform(0.55, 0.85))
            for q in range(2):
                strip("Rope", P(t, z_top - 0.3 - q * 0.22, 0.087), (0.17, 0.17, 0.05), rnd.uniform(0.7, 0.95))
        else:
            sz = (0.03, 0.06, depth_v) if axis == 'Y' else (0.06, 0.03, depth_v)
            strip("Rope", P(t, z_top - depth_v / 2 + 0.02, 0.012), sz, rnd.uniform(0.7, 0.95))
            for zc in zs[::2]:
                if zc > -depth_v: strip("Rope", P(t, zc, 0.012), (0.07, 0.09, 0.09) if axis == 'Y' else (0.09, 0.07, 0.09), rnd.uniform(0.6, 0.85))
        t += rnd.uniform(1.4, 1.9)


def planks(x0, x1, y0, y1, rnd, thick=TH, lane=0.28, z_top=0.0):
    """Deck boards running along Y in lanes of ~`lane` metres; seams staggered; weathered tint family per board; dark under-layer so gaps are not see-through."""
    strip("WoodDark", ((x0 + x1) / 2, (y0 + y1) / 2, z_top - thick - 0.03), (x1 - x0, y1 - y0, 0.06), 0.3)
    n = max(1, int(round((x1 - x0) / lane))); w = (x1 - x0) / n
    for i in range(n):
        pos = y0
        while pos < y1 - 0.05:
            ln = rnd.choice((1.2, 1.6, 2.1, 2.7, 3.4)) if pos > y0 else rnd.choice((0.9, 1.5, 2.2, 3.0))
            s0, s1 = pos, min(pos + ln, y1); pos += ln
            if s1 - s0 < 0.15: continue
            role = rnd.choice(("WoodGrey", "WoodGrey", "WoodGrey", "WoodDark", "Wood"))
            v = rnd.uniform(0.6, 0.8); kind = rnd.random()
            tc = (v * 0.86, v * 0.93, v * 0.96) if kind < 0.6 else (v * 0.8, v * 0.88, v * 0.78)    # desaturated: the photo tiles are orange, the jungle is not
            strip(role, (x0 + (i + 0.5) * w + rnd.uniform(-0.006, 0.006), (s0 + s1) / 2, z_top - thick / 2 + rnd.uniform(-0.01, 0.0)), (w - 0.016, s1 - s0 - 0.02, thick), tc)


def earth_top(x0, x1, y0, y1, rnd, seed):
    """Rammed-earth fill between the crib faces: low bumps (never above the collider plane), mud + moss patches, a few stones."""
    nx = max(2, int(round((x1 - x0) / 0.22))); ny = max(2, int(round((y1 - y0) / 0.25)))
    bm = bmesh.new(); g = [[bm.verts.new((x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny, -0.03 - 0.035 * noise(i * 0.9 + seed, j * 0.8, 0, 1.3))) for j in range(ny + 1)] for i in range(nx + 1)]
    for i in range(nx):
        for j in range(ny):
            f = bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
            cx, cy = (x0 + (x1 - x0) * (i + 0.5) / nx), (y0 + (y1 - y0) * (j + 0.5) / ny)
            f.material_index = 0
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("Earth"); bm.to_mesh(me); bm.free()
    me.materials.append(C.mat("EarthFill"))
    o = bpy.data.objects.new("Earth", me); bpy.context.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = False
    tint_obj(o, 0.9)
    for q in range(int((x1 - x0) * (y1 - y0) / 4.5) + 1):
        s = C.blob("Stone", "Rock", (rnd.uniform(x0 + 0.3, x1 - 0.3), rnd.uniform(y0 + 0.3, y1 - 0.3), -0.04), (rnd.uniform(0.1, 0.22), rnd.uniform(0.1, 0.2), rnd.uniform(0.07, 0.13)), seed=rnd.randrange(999), detail=1, noise=0.2)
        tint_obj(s, rnd.uniform(0.6, 0.95))


def cleats(x0, x1, y0, y1, pitch, rnd):
    y = y0 + 0.5
    while y < y1 - 0.3:
        strip("WoodDark", ((x0 + x1) / 2, y, 0.02), (x1 - x0 - 0.2 - rnd.uniform(0, 0.4), 0.08, 0.04), rnd.uniform(0.45, 0.65)); y += pitch + rnd.uniform(-0.12, 0.12)


def wear(co, n):
    r = [1.0, 1.0, 1.0]; m = 1.0
    if co.z < -0.7:       # mud splash climbing the foot
        t = min(1.0, (-0.7 - co.z) / 1.2); r = [1 - 0.28 * t, 1 - 0.46 * t, 1 - 0.58 * t]; m *= 1 - 0.14 * t
    p = noise(co.x * 0.9, co.y * 0.8, co.z * 1.6, 1.3)
    if co.z < -0.25 and p > 0.56 and abs(n.z) < 0.92:      # moss and damp patches on the vertical faces
        t = min(1.0, (p - 0.56) * 4 * min(1.0, (-co.z - 0.25) / 0.7)); r = [r[0] * (1 - 0.36 * t), r[1] * (1 - 0.02 * t), r[2] * (1 - 0.52 * t)]; m *= 1 - 0.12 * t
    if MODE == 'block' and n.z > 0.9 and co.z > -0.12 and abs(co.x) < 2.0:   # earth fill: smooth brown <-> moss-green drift
        g = noise(co.x * 1.1 + 3, co.y * 0.9, 0.4, 1.0); g = max(0.0, min(1.0, (g - 0.35) * 2.2)); r = [1 - 0.38 * g, 1 + 0.0 * g, 1 - 0.55 * g]; m *= 0.85 + 0.2 * noise(co.x * 4, co.y * 4, 1, 1.0)
    elif n.z > 0.5:         # sun-bleached, dusty up-facing wood
        m *= 0.9 + 0.1 * noise(co.x * 3, co.y * 3, 0, 1.0)
    patch = math.sin(co.x * 0.7 + co.y * 0.31) * math.sin(co.y * 0.53 - co.x * 0.4)
    m *= 1.07 if patch > 0.5 else 0.86 if patch < -0.5 else 1.0
    return (min(1.0, r[0] * m), min(1.0, r[1] * m), min(1.0, r[2] * m))


def finish(seed):
    vc_roles(); ensure_col([o for o in bpy.data.objects if o.type == 'MESH']); box_uv_missing(scale=2.6, grain_x=False)
    C.KEEP_UVS = True
    try: j = C.join_all("m")
    finally: C.KEEP_UVS = False
    bake_ao(j, nrays=7, far=0.9, floor=0.45, noise=0.05, seed=seed, wear=wear)
    return j


def deck(L, style, face, seed):
    rnd = random.Random(seed)
    planks(-W / 2, W / 2, -L / 2, L / 2, rnd)
    if face: crib_face('X', L / 2, -W / 2, W / 2, +1, rnd, style, z_top=-TH)
    else: strip("WoodDark", (0, 0, -TH - 0.4), (W, L, 0.5), 0.3)
    # a few cross battens nailed over the boards so the long lanes do not read as one repeating sheet
    for y in (-L / 2 + 0.7, L / 2 - 0.9):
        if rnd.random() < 0.8: strip("WoodDark", (0, y, 0.012), (W - 0.1, 0.09, 0.03), rnd.uniform(0.55, 0.8))
    return finish(seed)


def block(L, style, seed, w=4.8):
    global MODE
    MODE = 'block'
    rnd = random.Random(seed); ew = w - 2 * R * 2
    earth_top(-ew / 2, ew / 2, -L / 2, L / 2, rnd, seed)
    for sx in (-1, 1): crib_face('Y', sx * w / 2, -L / 2, L / 2, sx, rnd, style, z_top=-0.03)
    j = finish(seed); MODE = ''
    return j


def ramp(L, style, seed, walls=True):
    rnd = random.Random(seed)
    planks(-W / 2, W / 2, -L / 2, L / 2, rnd)
    cleats(-W / 2, W / 2, -L / 2, L / 2, 1.7 if L > 6 else 1.6, rnd)
    if walls:
        for sx in (-1, 1): crib_face('Y', sx * W / 2, -L / 2, L / 2, sx, rnd, style, z_top=-TH)
    else: strip("WoodDark", (0, 0, -TH - 0.4), (W, L, 0.5), 0.3)
    return finish(seed)


# ------------------------------------------------------------------ muted pit hazard markers
def band():
    """1.4 x 1.2 x 0.07 weathered board strip (5 boards across X): ochre-painted boards alternate with raw grey ones; paint chipped to bare wood at the edges, mud, no black, no gloss."""
    rnd = random.Random(11); Lx, Ly, T = 1.4, 1.2, 0.07; n = 5; bw = Ly / n
    for i in range(n):
        role = "PaintOchre" if i in (1, 3) else "WoodGrey"
        strip(role, (0, -Ly / 2 + (i + 0.5) * bw, T / 2), (Lx - 0.012, bw - 0.016, T), 0.82 if role == "WoodGrey" else 0.95)
    def wr(co, n):
        r = [1.0, 1.0, 1.0]; m = 1.0
        d = noise(co.x, co.y, 0.2, 3.1)
        if d > 0.6: t = min(1.0, (d - 0.6) * 4); r = [1 - 0.3 * t, 1 - 0.42 * t, 1 - 0.55 * t]
        edge = max(abs(co.x) / 0.7, abs(co.y) / 0.6); ch = noise(co.x * 4, co.y * 4, 1.1, 2.2)
        if (edge > 0.92 and ch > 0.42) or ch > 0.8: m *= 0.8; r = [r[0] * 1.05, r[1] * 0.98, r[2] * 0.88]
        if noise(co.x * 0.7, co.y * 5.0, 0.4, 1.0) > 0.7: m *= 0.8
        return (r[0] * m, r[1] * m, r[2] * m)
    vc_roles(); ensure_col([o for o in bpy.data.objects if o.type == 'MESH']); box_uv_missing(scale=2.6, grain_x=False); C.KEEP_UVS = True
    try: j = C.join_all("m")
    finally: C.KEEP_UVS = False
    bake_ao(j, nrays=8, far=0.5, floor=0.62, noise=0.09, seed=4, wear=wr)
    return j


def post():
    """Squared weathered timber post 0.2 x 0.2 x 2.6 m: paint-dipped muted-ochre top (chipped through to grey wood), two rope turns, an iron strap, mud at the foot, a little lean."""
    rnd = random.Random(5); H = 2.6; w = 0.1
    o = C.box("Post", "WoodGrey", (0, 0, H / 2), (0.2, 0.2, H), bevel=0.02); tint_obj(o, 0.85)
    cap = C.box("Dip", "PaintOchre", (0, 0, H - 0.26), (0.212, 0.212, 0.5), bevel=0.018); tint_obj(cap, 0.95)
    for z in (1.55, 1.08): tint_obj(C.box("Rope", "Rope", (0, 0, z), (0.235, 0.235, 0.07), bevel=0.012), 0.85)
    tint_obj(C.box("Strap", "Rust", (0, 0.105, 0.9), (0.12, 0.02, 0.32), bevel=0.0), 0.9)
    def wr(co, n):
        r = [1.0, 1.0, 1.0]; m = 1.0
        if co.z < 0.6: t = (0.6 - co.z) / 0.6 * 0.85; r = [1 - t * 0.35, 1 - t * 0.5, 1 - t * 0.62]; m *= 1 - 0.1 * t
        if co.z > H - 0.55 and noise(co.x * 6, co.y * 6, co.z * 4, 1.7) > 0.7: r = [r[0] * 0.8, r[1] * 0.88, r[2] * 0.9]    # chips: bare wood showing
        m *= 0.88 + 0.12 * noise(co.x, co.y, co.z, 5.0)
        return (r[0] * m, r[1] * m, r[2] * m)
    vc_roles(); ensure_col([x for x in bpy.data.objects if x.type == 'MESH']); box_uv_missing(scale=2.6, grain_x=False); C.KEEP_UVS = True
    try: j = C.join_all("m")
    finally: C.KEEP_UVS = False
    bake_ao(j, nrays=8, far=0.4, floor=0.6, noise=0.08, seed=2, wear=wr)
    return j


def builders():
    b = {}
    for i in range(3): b[f"Own_Prop_CribDeck_0{i + 1}"] = (lambda i=i: deck(3.0, i, True, 10 + i))
    for i in range(2): b[f"Own_Prop_CribDeckPlain_0{i + 1}"] = (lambda i=i: deck(3.0, 0, False, 20 + i))
    for i in range(2): b[f"Own_Prop_CribCheek_0{i + 1}"] = (lambda i=i: block(3.0, (0, 2)[i], 30 + i))
    for i in range(3): b[f"Own_Prop_CribWall_0{i + 1}"] = (lambda i=i: block(7.9, i, 40 + i))
    for i in range(2): b[f"Own_Prop_CribRamp_0{i + 1}"] = (lambda i=i: ramp(8.2, (0, 1)[i], 50 + i))
    for i in range(2): b[f"Own_Prop_CribClimb_0{i + 1}"] = (lambda i=i: ramp(4.4, (1, 0)[i], 60 + i, walls=False))
    b["Own_Prop_PitBand"] = band; b["Own_Prop_PitPost"] = post
    return b


if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else None
    out_dir = f"{C.root()}/Assets/_Project/Art/Own/Pit"; sheet_dir = f"{C.root()}/Logs/blender/Pit"; manifest = {}
    for name, fn in builders().items():
        if only and name not in only: continue
        C.reset(); o = fn(); o.name = name; bpy.context.view_layer.update()
        r = C.report(o); manifest[name] = r
        C.export_fbx(f"{out_dir}/{name}.fbx")
        C.render_sheet(f"{sheet_dir}/{name}.png", target=(0, 0, -0.8), dist=max(r["size_m"][:2]) * 1.5 + 2.5)
        print("ASSET", json.dumps(r))
    if not only: json.dump(manifest, open(f"{out_dir}/manifest.json", "w"), indent=1)
