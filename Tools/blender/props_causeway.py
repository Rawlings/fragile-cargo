"""Lane BEAT3 (2026-12-16, D-beat3): the CRUMBLING CRATER-RIM CAUSEWAY set (DesertSlapstick.Causeway.cs), carved sandstone in the Avenue / rockreal / ruinkit manner.
 Own_Causeway_Slab_01     one causeway slab: 22.0 m along the route x 9.0 m across, paver courses with sunken joints and proud / sunk stones, three long heave cracks, worn kerbs on both long edges, chipped ends,
                          sand-filled low spots. Origin = slab CENTRE, deck top at y 0 (kerbs +0.13), 0.55 m thick below. The device rolls it about the route axis (centre pivot, at most 4 deg) and the builder rests it 0.04 m over the road.
                          SLAB_LEN / SLAB_WIDTH below MUST equal CausewayRules.Tune.Default.SlabLen / 2 x SlabHalf (a pure test reads manifest.json).
 Own_Causeway_Ballast_01  the counterweight plate: 3.0 m verge slab like the avenue plates (top 0.18 = the 3 x 0.18 x 3 m trigger collider, stone lip 0.26) with a carved kettlebell WEIGHT 0.13 m deep: stand here to hold the slab level.
 Own_Causeway_Gauge_01    a clinometer stele (2.0 m wide x 0.45 deep x 3.4 m, a carved arc scale on the approach face) and "Bob": a plumb weight whose origin is its HOOK (x 0, y -0.40, z 3.0): the device swings it about
                          the route axis (Unity Z) with the slab's sag, so riders read how far the slab has dropped. Blender (x, y, z) = Unity (x, z, y).
Slots: RedRock, RedRockDark, RedRockPale, Stripe, RustMetal. World-scale box UVs. Mid tier (<= 8k tris each).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_causeway.py   (ONLY=name, SHEETS=dir, RES=px)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import props_archgate as AG
import props_avenue as AV
import bpy, bmesh
from mathutils import Vector, Matrix, Euler

fr, ss = AG.fr, AG.ss
R3 = AG.R3
for k, v in dict(Stripe=(0.80, 0.38, 0.12), RustMetal=(0.40, 0.19, 0.08)).items(): C.PALETTE.setdefault(k, v)

SLAB_LEN, SLAB_WIDTH, THICK = 22.0, 9.0, 0.55     # == CausewayRules.Tune.Default.SlabLen, 2 x SlabHalf
KERB_TOP, DECK_TOP = 0.13, 0.04   # INTEG1: deck datum +0.04 (with the root at road+0.04 the skin top sits 0.08 over the road: no sand z-fight); the 0.18 clamp keeps the cap
COL_W, ROW_L = 3.0, 4.4


def _seg_d(p, a, b):
    pa = (p[0] - a[0], p[1] - a[1]); ba = (b[0] - a[0], b[1] - a[1]); t = max(0.0, min(1.0, (pa[0] * ba[0] + pa[1] * ba[1]) / (ba[0] ** 2 + ba[1] ** 2 + 1e-9)))
    return math.hypot(pa[0] - ba[0] * t, pa[1] - ba[1] * t)


def _stone_seeds(HX, HY):
    """Irregular flagstone seeds: staggered courses (3.0 m x 3.4 m) with jitter; (x, y, phase, gx, gy, pale, chipflag, row)."""
    rnd = random.Random(41); seeds = []
    for r in range(-1, 8):
        for c in range(-1, 4):
            x = -HX + (c + 0.5) * 3.0 + (0.8 if r % 2 else 0.0) + rnd.uniform(-0.55, 0.55); y = -HY + (r + 0.5) * 3.4 + rnd.uniform(-0.6, 0.6)
            seeds.append((x, y, rnd.uniform(-0.018, 0.022), rnd.uniform(-0.010, 0.010), rnd.uniform(-0.010, 0.010), 1 if r % 3 == 1 else 0, rnd.random() > 0.45, r))
    return seeds


def slab():
    """The causeway slab as ONE continuous displaced grid (ruinkit / rockreal manner, v2 CAUSEART): irregular flagstones (voronoi), deep sand-filled joints, wandering cracks, rounded
    + spalled stone edges, sunk corner chips, paler kerbstones with cross joints, ragged ends. Colour is per STONE and per straight-cut COURSE only (no per-face noise patches)."""
    bm = bmesh.new(); HX, HY = SLAB_WIDTH / 2, SLAB_LEN / 2; NX, NY = 40, 84; DX, DY = SLAB_WIDTH / NX, SLAB_LEN / NY
    seeds = _stone_seeds(HX, HY)
    cracks = []
    for x0 in (-2.4, 0.7, 3.0):
        cracks.append([(x0 + 0.9 * math.sin(i * 0.9 + x0), -HY + i * (SLAB_LEN / 8.0)) for i in range(9)])
    def near(x, y):
        ds = sorted(((s[0] - x) ** 2 + (s[1] - y) ** 2, k) for k, s in enumerate(seeds))[:3]; return ds
    g = [[None] * (NY + 1) for _ in range(NX + 1)]; meta = {}
    for i in range(NX + 1):
        for j in range(NY + 1):
            x = -HX + i * DX; y = -HY + j * DY; ax = abs(x)
            (d1, k1), (d2, k2), (d3, k3) = near(x, y); s1, s2, s3 = seeds[k1], seeds[k2], seeds[k3]
            de = (d2 - d1) / (2 * math.hypot(s1[0] - s2[0], s1[1] - s2[1]) + 1e-9); dc = (d3 - d1) / (2 * math.hypot(s1[0] - s3[0], s1[1] - s3[1]) + 1e-9)
            sandn = max(0.0, fr((x * 0.5, y * 0.5, 8.0), 5, 2) + 0.15)                                     # drifted sand: joints silt up in patches
            joint = (0.10 - 0.05 * min(1.0, sandn * 1.6)) * (1 - ss(0.06, 0.20, de))
            rim = 0.025 * (1 - ss(0.1, 0.5, de))                                                         # rounded stone edge
            spall = 0.035 * (1 - ss(0.15, 0.5, de)) * max(0.0, fr((x * 1.1, y * 1.1, s1[2] * 40), 5, 2) - 0.02) * 2.0   # edge spalling
            corner = 0.06 * (1 - ss(0.2, 0.7, max(de, dc))) * (1.0 if s1[6] else 0.0) * ss(-0.05, 0.1, fr((x * 0.8, y * 0.8, 3.0), 7, 2))   # sunk corner chips
            cd = min(_seg_d((x, y), cr[k], cr[k + 1]) for cr in cracks for k in range(8)); crack = 0.085 * (1 - ss(0.012, 0.05, cd)); heave = 0.02 * (ss(0.05, 0.16, cd) * (1 - ss(0.16, 0.4, cd)))
            kerb_m = ss(HX - 0.62, HX - 0.5, ax) * (1 - ss(HX - 0.12, HX - 0.02, ax))
            kerb = KERB_TOP * kerb_m - 0.08 * ss(HX - 0.1, HX, ax)
            kj = 0.045 * (1 - ss(0.015, 0.045, abs(ax - (HX - 0.62))))                                    # deck / kerb joint
            ky = (y + HY) / 1.9 + 0.35 * math.sin(ax * 1.7); kx = 0.06 * (1 - ss(0.02, 0.07, abs(ky - round(ky)) * 1.9)) * kerb_m            # kerbstone cross joints
            end = ss(HY - 0.9, HY - 0.05, abs(y)); chip = max(0.0, fr((x * 0.9, y * 0.9, 1.0), 7, 3) + 0.15)
            endd = 0.30 * end * (0.4 + 2.0 * chip) * (1 if abs(y) > HY - 0.9 else 0)                       # chipped, ragged ends
            wear = 0.010 * fr((x * 1.4, y * 1.4, 4.0), 9, 3)
            z = DECK_TOP + s1[2] + s1[3] * (x - s1[0]) + s1[4] * (y - s1[1]) + kerb - kj - kx - joint - rim - spall - corner - crack + heave - endd + wear
            g[i][j] = bm.verts.new((x, y, min(z, 0.18))); meta[(i, j)] = (joint, crack, kerb_m, kx + kj, s1[5], de, sandn, corner)
    for i in range(NX):
        for j in range(NY):
            fc = bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1])); m = [meta[(i + a, j + b)] for a in (0, 1) for b in (0, 1)]
            joint = sum(q[0] for q in m) / 4; crack = sum(q[1] for q in m) / 4; kerb = sum(q[2] for q in m) / 4; kjx = sum(q[3] for q in m) / 4
            yc = -HY + (j + 0.5) * DY; pale = 1 if ((yc + HY) % 11.0) < 3.2 else 0; ax = abs(-HX + (i + 0.5) * DX); sand = sum(q[6] for q in m) / 4; corner = sum(q[7] for q in m) / 4
            if crack > 0.05 or kjx > 0.03 or False: mi = 1                                                       # deep shadow: cracks, sunk chips (joints read by their depth + sand)
            elif joint > 0.03: mi = 2                                                                               # sand in the joints
            elif kerb > 0.6: mi = 2                                                                                 # straight-cut pale kerbstones
            else: mi = 2 if pale else 0                                                                             # a straight-cut course colour band (pale courses)
            fc.material_index = mi; fc.smooth = True
    ring = [(i, 0) for i in range(NX)] + [(NX, j) for j in range(NY)] + [(i, NY) for i in range(NX, 0, -1)] + [(0, j) for j in range(NY, 0, -1)]
    low = {}
    for (i, j) in ring:
        c = g[i][j].co; low[(i, j)] = bm.verts.new((c.x * 0.985, c.y * 0.992, -THICK))
    for k in range(len(ring)):
        a, b = ring[k], ring[(k + 1) % len(ring)]
        try: bm.faces.new((g[a[0]][a[1]], low[a], low[b], g[b[0]][b[1]])).material_index = 1
        except ValueError: pass
    try: bm.faces.new([low[q] for q in reversed(ring)]).material_index = 1
    except ValueError: pass
    return AG.finish("slab", bm, R3)


def two_feet(p):
    """Ballast glyph: a left and a right bare footprint side by side (the avenue foot, mirrored, toes out a little)."""
    best = 1e9
    for sx in (-1, 1):
        a = math.radians(-8.0 * sx); q = (p[0] - 0.52 * sx, p[1] + 0.08); u = q[0] * math.cos(a) - q[1] * math.sin(a); v = q[0] * math.sin(a) + q[1] * math.cos(a)
        best = min(best, _foot0((u * sx * 1.0 / 0.82, v / 0.82)) * 0.82)
    return best


def ballast():
    global _foot0
    _foot0 = AV.sdf_foot; AV.sdf_foot = two_feet   # the avenue plate builder looks the glyph up by name
    try: o = AV.plate('foot', 9)
    finally: AV.sdf_foot = _foot0
    return o


_foot0 = None


def _seg7(u, v, digit, h=0.30, w=0.17, t=0.034):
    """Seven-segment digit (0..9 subset) centred at (0,0); signed distance, < 0 = carved."""
    hx, hy = w / 2, h / 2; S = dict(a=((-hx, hy), (hx, hy)), b=((hx, hy), (hx, 0)), c=((hx, 0), (hx, -hy)), d=((-hx, -hy), (hx, -hy)), e=((-hx, 0), (-hx, -hy)), f=((-hx, hy), (-hx, 0)), g=((-hx, 0), (hx, 0)))
    on = dict(zip("0123456789", ("abcdef", "bc", "abdeg", "abcdg", "bcfg", "acdfg", "acdefg", "abc", "abcdefg", "abcdfg")))[str(digit)]
    return min(AV.sdf_capsule((u, v), S[s][0], S[s][1], t) for s in on)


def gauge():
    """Stele with an ENGRAVED clinometer panel (v2 CAUSEART) + a separate plumb Bob hung on a braided rope; the Bob's origin is the hook so the device can swing it."""
    bm = bmesh.new(); rnd = random.Random(6)
    AV.blk(bm, (0, 0, 0.17), (2.4, 0.9, 0.34), 1, role=1, rd=10.0, dims=(3, 2, 1), rough=0.02)                    # plinth
    AV.blk(bm, (0, 0, 1.92), (2.0, 0.45, 3.2), 2, role=0, rd=14.0, dims=(4, 2, 5), rough=0.018)                   # the stele
    AV.blk(bm, (0, 0, 3.62), (2.3, 0.7, 0.32), 3, rot=(0, 0, 0.02), role=2, rd=10.0, dims=(3, 2, 1), rough=0.02)  # cap
    AV.blk(bm, (0, -0.30, 3.43), (0.34, 0.34, 0.2), 4, role=4, rd=8.0, dims=(2, 2, 1), rough=0.004)               # iron hook block under the cap
    hook_z = 3.0; R = 1.7
    # engraved panel on the approach (-y) face: a displaced grid whose top is 0.06 proud of the stele face, carved 0.05 deep (floor stays in front of the face)
    PX, Z0, Z1, D = 0.96, 0.55, 3.25, 0.04; NXp, NZp = int(2 * PX / D), int((Z1 - Z0) / D); Yf = -0.225 - 0.06
    def carve(x, z):
        """-> (depth 0..0.05, role of the carved floor)."""
        dep = 0.0; role = 1; px, pz = x, z - hook_z; r = math.hypot(px, pz); th = math.atan2(px, -pz)          # angle from straight down, + toward +x
        for k in range(-5, 6):                                                                                   # arc scale: 6 deg per tick, major every 5th (k = -5, 0, 5)
            a = math.radians(k * 6.0); ln = 0.55 if k % 5 == 0 else 0.32; wt = 0.085 if k == 0 else 0.062 if k % 5 == 0 else 0.045
            d = abs(r * math.sin(th - a)) - wt if abs(th - a) < 0.5 else 9
            if d < 0 and R - ln <= r <= R: dep = max(dep, 0.05); role = 3
        if abs(r - R) < 0.035 and abs(th) < math.radians(33): dep = max(dep, 0.03); role = 3                                # the arc rail
        for k, dg, rr in ((-5, 3, R - 0.55 - 0.38), (0, 0, R + 0.34), (5, 3, R - 0.55 - 0.38)):                 # numerals: carved 7-segment digits above / below the major ticks
            a = math.radians(k * 6.0); cx = math.sin(a) * rr; cz = hook_z - math.cos(a) * rr
            if _seg7(x - cx, z - cz, dg, h=0.50, w=0.30, t=0.07) < 0: dep = max(dep, 0.05); role = 3
        for sx, kinds in ((-1, (0, 3, 1)), (1, (2, 6, 5))):                                                      # glyph columns
            for n, kd in enumerate(kinds):
                if AV.glyph_sdf(kd, (x - sx * 0.62) / 1.9, (z - (2.2 + 0.5 * n)) / 1.9, w=0.026) < 0 and 1.8 < z < 2.95: dep = max(dep, 0.045)
        if 0.60 <= z <= 0.76 and abs(x) < 0.84 and ((x + 0.84) % 0.17) < 0.09: dep = max(dep, 0.05); role = 3 if abs(x) < 0.05 else role   # the notch band
        if 0.60 <= z <= 0.76 and abs(x) < 0.84 and ((x + 0.84) % 0.17) >= 0.09: dep = max(dep, 0.015)
        ed = min(PX - abs(x), Z1 - z, z - Z0)
        if 0.05 < ed < 0.085: dep = max(dep, 0.03)                                                               # frame groove
        return dep, role
    gp = [[None] * (NZp + 1) for _ in range(NXp + 1)]; mt = {}
    for i in range(NXp + 1):
        for j in range(NZp + 1):
            x = -PX + i * D; z = Z0 + j * D; dep, role = carve(x, z); w = 0.004 * fr((x * 3, z * 3, 2.0), 9, 2)
            gp[i][j] = bm.verts.new((x, Yf + dep + w, z)); mt[(i, j)] = (dep, role)
    for i in range(NXp):
        for j in range(NZp):
            f = bm.faces.new((gp[i][j], gp[i][j + 1], gp[i + 1][j + 1], gp[i + 1][j])); q = [mt[(i + a, j + b)] for a in (0, 1) for b in (0, 1)]
            dp = sum(v[0] for v in q) / 4; f.material_index = (max(q, key=lambda v: v[0])[1] if dp > 0.02 else 2 if dp > 0.008 else 0); f.smooth = False
    ring = [(i, 0) for i in range(NXp)] + [(NXp, j) for j in range(NZp)] + [(i, NZp) for i in range(NXp, 0, -1)] + [(0, j) for j in range(NZp, 0, -1)]
    back = {q: bm.verts.new((gp[q[0]][q[1]].co.x, -0.20, gp[q[0]][q[1]].co.z)) for q in ring}
    for k in range(len(ring)):
        a, b = ring[k], ring[(k + 1) % len(ring)]
        try: bm.faces.new((gp[a[0]][a[1]], back[a], back[b], gp[b[0]][b[1]])).material_index = 0
        except ValueError: pass
    st = AV.named("Stele", AG.finish("stele", bm, ["RedRock", "RedRockDark", "RedRockPale", "Stripe", "RustMetal"], tile=3.0))
    for p in st.data.polygons: p.use_smooth = False
    bb = bmesh.new(); hook = Vector((0.0, -0.40, 3.0))
    # plumb bob: origin = hook; a braided rope (two twisted strands, Rope role = slot 5) down to a stone drop, mesh relative to the hook
    import props_gusts as GU
    L = R - 0.45; n = 36
    for ph in (0.0, math.pi):
        pts = [Vector((0.016 * math.cos(ph + t * 22.0), 0.016 * math.sin(ph + t * 22.0), -0.05 - t * (L - 0.05))) for t in [q / n for q in range(n + 1)]]
        GU.tube(bb, pts, 0.017, seg=5, role=5)
    GU.ring_loop(bb, Vector((0, 0, -0.04)), (0, 1, 0), 0.07, 0.022, role=4, seg=6)
    AV.blk(bb, (0, 0, -R + 0.1), (0.5, 0.5, 0.62), 77, role=0, rd=3.0, dims=(3, 3, 3), rough=0.03)
    AV.blk(bb, (0, 0, -R + 0.42), (0.34, 0.34, 0.12), 78, role=4, rd=8.0, dims=(2, 2, 1), rough=0.004)
    bob = AV.named("Bob", AG.finish("bob", bb, ["RedRock", "RedRockDark", "RedRockPale", "Stripe", "RustMetal", "Rope"], tile=3.0))
    for p in bob.data.polygons: p.use_smooth = False
    bob.location = hook
    return st, bob


ASSETS = ("Own_Causeway_Slab_01", "Own_Causeway_Ballast_01", "Own_Causeway_Gauge_01")


def named(name, o):
    return AV.named(name, o)


if __name__ == "__main__":
    only = os.environ.get("ONLY"); sheets = os.environ.get("SHEETS") or f"{C.root()}/Logs/evidence/BEAT3"; res = int(os.environ.get("RES", "300"))
    out = f"{C.root()}/Assets/_Project/Art/Own/Causeway"; mf = f"{out}/manifest.json"; manifest = json.load(open(mf)) if os.path.exists(mf) else {}

    def done(name, objs, tgt, dist):
        r = {"name": name, "tris": 0, "materials": {}, "parts": {}}
        mn_ = [1e9] * 3; mx_ = [-1e9] * 3
        for o in objs:
            q = C.report(o); r["tris"] += q["tris"]; r["materials"][o.name] = q["materials"]
            for v in o.data.vertices:
                w = o.matrix_world @ v.co
                for a in range(3): mn_[a] = min(mn_[a], w[a]); mx_[a] = max(mx_[a], w[a])
            r["parts"][o.name] = q["size_m"]
        r["bounds_min"] = [round(q, 3) for q in mn_]; r["bounds_max"] = [round(q, 3) for q in mx_]; r["size_m"] = [round(mx_[a] - mn_[a], 3) for a in range(3)]
        manifest[name] = r; os.makedirs(out, exist_ok=True); C.export_fbx(f"{out}/{name}.fbx"); C.render_sheet(f"{sheets}/{name}.png", res=res, target=tgt, dist=dist); print("ASSET", json.dumps(r))

    if not only or only in "Own_Causeway_Slab_01":
        C.reset(); s = named("Slab", slab()); done("Own_Causeway_Slab_01", [s], (0, 0, 0), 30.0)
    if not only or only in "Own_Causeway_Ballast_01":
        C.reset(); p = named("Ballast", ballast()); done("Own_Causeway_Ballast_01", [p], (0, 0, 0.1), 6.0)
    if not only or only in "Own_Causeway_Gauge_01":
        C.reset(); st, bob = gauge(); done("Own_Causeway_Gauge_01", [st, bob], (0, 0, 1.8), 8.5)
    manifest["_constants"] = dict(slab_len=SLAB_LEN, slab_width=SLAB_WIDTH, thick=THICK, kerb_top=KERB_TOP, deck_top=DECK_TOP, plate=3.0, plate_deck_top=0.18, hook=[0.0, -0.40, 3.0], bob_drop=1.7)
    os.makedirs(out, exist_ok=True); json.dump(manifest, open(mf, "w"), indent=1)
