"""HOODOO kit (lane HOODOO, 2026-12-16): the salt-flat hoodoos, the DuneSea rock island, the oasis rock spires and the ruined lighthouse tower, rebuilt with the ROCKREAL rules.
Why: the old pieces were lathe rings with a material per ring (faceted flat-shaded mush, zig-zag bands) or 7k-tri blobs, and all-white Salt plaster.
Method: every shaft is ONE continuous surface (rows x segments, wrapped seam, closed top and buried foot) whose radius is a keyed profile (undercut neck, flared cap, talus foot)
times 3 noise levels (large form, sedimentary ledges with a wobbling bedding plane, vertical flutes + honeycomb pits + grit); built at ~20-40k tris, collapsed to the budget,
then coloured ONLY by straight horizontal bisect cuts (base / body / cap) with world-scale box UVs (tile m per photo repeat), smooth vertex normals.
Same FBX names and slot order as the pieces they replace (roles resolve by NAME in OwnAssets / DesertRegionCBuild.RoleFor).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/hoodoo.py [-- SaltTower Island Spire Tower Facade]   (sheets: Logs/blender/Hoodoo/)"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, noise as mn
import rockreal as R
import ruinkit as RK   # roles, finish(), cut_bands(); sets SMOOTH_TYPE 'OFF'

C.PALETTE.update(SaltRock=(0.92, 0.78, 0.66), SaltRockRose=(0.84, 0.52, 0.46), SaltRockCap=(0.90, 0.82, 0.70))
C.SMOOTH_TYPE = 'OFF'


def prof(keys, z):
    """Hermite interpolation of the radius profile keys = [(z, r)] (monotone in z)."""
    if z <= keys[0][0]: return keys[0][1]
    if z >= keys[-1][0]: return keys[-1][1]
    i = next(i for i in range(len(keys) - 1) if keys[i + 1][0] >= z)
    (z0, r0), (z1, r1) = keys[i], keys[i + 1]; dz = z1 - z0; t = (z - z0) / dz

    def slope(j):
        a, b = max(j - 1, 0), min(j + 1, len(keys) - 1)
        return (keys[b][1] - keys[a][1]) / max(keys[b][0] - keys[a][0], 1e-6)
    m0, m1 = slope(i) * dz, slope(i + 1) * dz
    t2, t3 = t * t, t * t * t
    return (2 * t3 - 3 * t2 + 1) * r0 + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * r1 + (t3 - t2) * m1


def collapse(bm, tris):
    """Decimate (collapse) a bmesh to ~tris triangles, keep the surface continuous. Returns a new bmesh."""
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    n = len(bm.faces)
    if n <= tris: return bm
    me = bpy.data.meshes.new("d"); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("d", me); bpy.context.collection.objects.link(o)
    md = o.modifiers.new("d", 'DECIMATE'); md.ratio = max(0.02, tris / n)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=md.name)
    out = bmesh.new(); out.from_mesh(o.data); bpy.data.objects.remove(o); bpy.data.meshes.remove(me)
    return out


def shaft(seed, keys, cx=0.0, cy=0.0, ex=1.0, ey=1.0, rot=0.0, lean=(0.0, 0.0), nz=110, ns=96, zb=-0.6, layer=1.6, big=0.10, ledge=0.05, flute=0.04, ribs=2.2, pit=0.03,
          grit=0.010, jag=0.0, dome=0.16, cuts=None, tris=3000, helix=None, windows=(), bedding=0.9, dz_top=0.0):
    """One hoodoo / tower shaft. keys = [(z, r)] bottom (buried, zb) to top; cuts = (z_base_top, z_cap_bottom) for the straight colour bands (slot 1 = below the first, slot 2 = above the second).
    Frequencies are in units of the shaft's own mean radius, so the same numbers work for a 2 m salt stub and a 12 m island."""
    rnd = random.Random(seed); off = Vector((rnd.uniform(0, 90), rnd.uniform(0, 90), rnd.uniform(0, 90)))
    ztop = keys[-1][0]; sc = sum(r for _, r in keys) / len(keys); H = ztop - zb
    cs, sn = math.cos(rot), math.sin(rot)

    def point(a, z, amp=1.0):
        r0 = prof(keys, z)
        px, py = math.cos(a) * r0 * ex, math.sin(a) * r0 * ey
        u = Vector((px + cx * 0.0, py, z)) / sc + off
        k = 1.0 + amp * big * 2.0 * mn.fractal(u * 0.8, 1.0, 2.0, 3)                                      # level 1: large lumpy form
        t = z / layer + bedding * mn.noise(Vector((px, py, 0.0)) / sc * 0.9 + off)                        # level 2: bedding planes wobble, hard bands proud, soft recessed
        k += amp * ledge * (R.ledge(t) - 0.5)
        rid = 1.0 - abs(mn.noise(Vector((math.cos(a) * ribs, math.sin(a) * ribs, z / sc * 0.22)) + off))   # level 3: vertical flutes
        k += amp * flute * (rid - 0.55)
        vd = mn.voronoi(u * 3.2, distance_metric='DISTANCE')[0][0] if hasattr(mn, 'voronoi') else 0.5      # honeycomb pits
        k -= amp * pit * max(0.0, 0.45 - vd) * 2.2
        k += amp * grit * mn.noise(u * 9.0)
        r = r0 * k
        for (wz, wa, ww, wh, depth) in windows:                                                            # carved window slots
            da = (a - wa + math.pi) % math.tau - math.pi
            dx, dzz = da * r0 / max(ww, 1e-3), (z - wz) / wh
            if abs(dx) < 1.0 and abs(dzz) < 1.0: r -= depth * min(1.0, (1 - abs(dx)) * 6) * min(1.0, (1 - abs(dzz)) * 6)
        if helix:                                                                                          # outside spiral stair ledge
            pitch, hamp = helix; ph = (a / math.tau - z / pitch) % 1.0
            r += hamp * math.exp(-((ph - 0.5) / 0.05) ** 2)
        x, y = math.cos(a) * r * ex, math.sin(a) * r * ey
        tt = max(0.0, (z - zb) / H) ** 2
        x, y = x + lean[0] * tt, y + lean[1] * tt
        return Vector((x * cs - y * sn + cx, x * sn + y * cs + cy, z))

    bm = bmesh.new(); rows = []
    for i in range(nz + 1):
        z = zb + (ztop - zb) * i / nz
        rows.append([bm.verts.new(point(s / ns * math.tau, z)) for s in range(ns)])
    rtop = prof(keys, ztop)
    if jag > 0:
        for s, v in enumerate(rows[-1]):
            a = s / ns * math.tau; u = Vector((math.cos(a), math.sin(a), 0.0)) * 1.3 + off
            v.co.z += jag * (mn.fractal(u, 1.0, 2.0, 3) + 0.5 * mn.noise(u * 2.6) - 0.15)
        for i in (nz - 1, nz - 2):   # ease the break down the wall
            for s, v in enumerate(rows[i]): v.co.z += (rows[-1][s].co.z - ztop) * (0.45 if i == nz - 1 else 0.2)
    last = rows[-1]
    for u in range(1, 5):   # rounded cap
        f = u / 4.0; ang = f * math.pi / 2
        ring = []
        for s in range(ns):
            a = s / ns * math.tau; v0 = last[s].co
            lx, ly = v0.x - cx, v0.y - cy
            sh = math.cos(ang) if jag == 0 else 1.0 - f * 0.92
            hz = (dome * rtop * math.sin(ang) if jag == 0 else (rtop * 0.02) * f) + 0.0
            ring.append(bm.verts.new(Vector((cx + lx * sh, cy + ly * sh, v0.z + hz + (0.0 if jag == 0 else 0.0)))))
        rows.append(ring)
    ctr_top = sum((v.co for v in rows[-1]), Vector()) / ns; ctr_top.x, ctr_top.y = cx + lean[0], cy + lean[1]
    ctr_top = sum((v.co for v in rows[-1]), Vector()) / ns
    for i in range(len(rows) - 1):
        for s in range(ns):
            s2 = (s + 1) % ns
            bm.faces.new([rows[i][s], rows[i][s2], rows[i + 1][s2], rows[i + 1][s]])
    try: bm.faces.new(rows[-1][::-1])
    except ValueError: pass
    try: bm.faces.new(rows[0])
    except ValueError: pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm = collapse(bm, tris)
    zs = [v.co.z for v in bm.verts]
    lo = min(zs)
    if cuts: RK.cut_bands(bm, [(lo - 1, cuts[0], 1), (cuts[1], max(zs) + 1, 2)], 0)
    else:
        for f in bm.faces: f.material_index = 0
    return bm


def merge(dst, src):
    m = {v: dst.verts.new(v.co) for v in src.verts}
    for f in src.faces:
        try: nf = dst.faces.new([m[v] for v in f.verts]); nf.material_index = f.material_index
        except ValueError: pass
    src.free()


def lumps(dst, seed, centers, tris_detail=2, role=1):
    for i, (c, rad, rot) in enumerate(centers):
        RK.chunk(dst, seed * 31 + i, c, rad, rot=rot, detail=tris_detail, role=role)


def smooth_obj(bm, name, roles, tile):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    o = RK.finish(bm, name, roles, tile=tile)
    return o


# ------------------------------------------------------------------ salt-flat hoodoos
SALT_STYLES = {   # variant -> (profile fractions of h (z, r), lean, ex, ey, jag, cap cut fraction)
    1: ([(-0.06, 1.25), (0.0, 1.15), (0.08, 0.78), (0.22, 0.50), (0.34, 0.56), (0.40, 0.88), (0.46, 0.92), (0.50, 0.62), (0.60, 0.44), (0.70, 0.52), (0.74, 0.82), (0.84, 1.00), (0.93, 0.92), (0.975, 0.70)], 0.28, 0.85, 1.12, 0.0, 0.72),
    2: ([(-0.06, 1.30), (0.0, 1.20), (0.10, 0.82), (0.28, 0.62), (0.52, 0.55), (0.74, 0.58), (0.90, 0.50), (0.985, 0.40)], -0.22, 1.0, 0.9, 0.55, 2.0),
    3: ([(-0.06, 1.35), (0.0, 1.22), (0.12, 0.88), (0.40, 0.74), (0.58, 0.62), (0.68, 0.90), (0.82, 1.22), (0.93, 1.20), (0.975, 0.92)], 0.55, 1.28, 0.78, 0.25, 0.64)}


def salt_tower(seed, h, lean, bulge, tris=2300, style=1):
    keysf, ln, ex, ey, jag, capc = SALT_STYLES[style]
    R0 = 0.27 * h
    keys = [(f * h, r * R0) for f, r in keysf]
    bm = shaft(seed, keys, lean=(ln * h * 0.35, ln * h * 0.12), layer=max(0.5, h * 0.11), big=0.15, ledge=0.15, flute=0.10, ribs=2.6, pit=0.05, nz=96, ns=80, zb=-0.5, cuts=(0.13 * h, capc * h), tris=tris, ey=ey, ex=ex, jag=jag * h * 0.1, rot=seed)
    return smooth_obj(bm, "salt", ["SaltRock", "SaltRockRose", "SaltRockCap"], 2.6)


# ------------------------------------------------------------------ DuneSea rock island
def island(seed=7):
    master = bmesh.new()
    main = [(-0.6, 13.5), (0.4, 13.0), (1.5, 12.2), (4.0, 10.4), (6.2, 8.3), (8.0, 7.0), (9.6, 7.5), (11.0, 9.3), (12.4, 10.7), (14.2, 11.0), (15.4, 10.4), (16.0, 9.2)]
    merge(master, shaft(seed, main, ey=0.8, layer=1.9, big=0.09, ledge=0.06, flute=0.045, pit=0.03, nz=120, ns=110, zb=-0.6, cuts=(2.6, 13.6), tris=3300))
    ped = [(-0.6, 8.0), (0.4, 7.6), (2.0, 6.9), (4.6, 5.1), (6.6, 4.0), (8.4, 4.4), (9.8, 6.2), (11.0, 6.5), (11.8, 5.6)]
    merge(master, shaft(seed + 3, ped, cx=-15, cy=-6, ey=0.82, layer=1.5, nz=80, ns=80, cuts=(2.0, 9.4), tris=1500))
    sp = [(-0.6, 5.6), (0.4, 5.1), (3.0, 4.3), (7.0, 3.0), (10.5, 2.6), (13.0, 3.3), (14.4, 3.8), (15.2, 3.4)]
    merge(master, shaft(seed + 5, sp, cx=13, cy=7, ey=0.9, layer=1.5, ribs=2.8, flute=0.06, nz=80, ns=64, cuts=(2.2, 12.8), tris=1000, jag=0.9))
    fin = [(-0.8, 13.0), (0.3, 12.4), (1.8, 10.2), (3.6, 8.0), (5.6, 5.6), (6.6, 3.4)]
    merge(master, shaft(seed + 9, fin, cx=16.5, cy=-5, ex=0.36, ey=1.0, rot=0.12, layer=1.3, big=0.10, ledge=0.08, flute=0.07, ribs=3.0, nz=70, ns=96, zb=-0.8, cuts=(1.6, 5.6), tris=760, dome=0.10, jag=0.5))
    rnd = random.Random(seed); cs = []
    for i in range(7):   # talus: a few block-sized rocks half sunk round the foot
        a = rnd.uniform(0, math.tau); r = rnd.uniform(13.5, 19.0)
        cs.append(((math.cos(a) * r, math.sin(a) * r * 0.8 - 1.0, rnd.uniform(0.2, 0.7)), (rnd.uniform(1.4, 2.8), rnd.uniform(1.3, 2.6), rnd.uniform(0.9, 1.6)), rnd.uniform(0, 3)))
    lumps(master, seed, cs, tris_detail=2, role=1)
    # the half-buried toppled drum (the island was a building once)
    drum = shaft(seed + 11, [(-0.4, 1.6), (0.0, 1.9), (2.2, 1.9), (2.6, 1.7)], nz=20, ns=28, zb=-0.4, layer=0.8, big=0.03, ledge=0.03, flute=0.02, pit=0.0, tris=260, dome=0.02)
    rot = math.radians(78); c, s = math.cos(rot), math.sin(rot)
    for v in drum.verts: x, y, z = v.co; v.co = Vector((x * c + z * s - 3.0, y - 17.0, -x * s + z * c + 1.0))
    merge(master, drum)
    return smooth_obj(master, "island", ["BoulderRed", "BoulderDark", "BoulderPale"], 3.4)


# ------------------------------------------------------------------ oasis rock spire cluster (red rock stack)
def spire(seed=2):
    """OASISHOODOO: the oasis rock spire. Was a column on a flat dome 'skirt' plate (r 6.6, the disc the director saw) with a lumpy side stack. Now: a rough irregular foot that starts buried and
    widens only modestly at the ground line, two proud hard shoulders, an undercut neck, a thick overhanging caprock with a broken rim, a slimmer second spire and a smaller third, and half-buried fallen blocks.
    Ground line ~1.0 m above the lowest point (placement sinks the foot)."""
    master = bmesh.new()
    main = [(-0.6, 3.0), (0.4, 4.0), (1.2, 4.3), (2.4, 3.4), (3.6, 2.9), (4.8, 3.5), (6.0, 3.3), (7.2, 2.5), (8.6, 2.45), (10.0, 2.7), (11.6, 2.5), (12.4, 2.55),   # body, proud ledges at 4.8 and 10
            (12.9, 3.7), (13.6, 4.6), (14.4, 4.7), (15.0, 4.0), (15.4, 2.9)]                                                                                         # caprock overhang
    merge(master, shaft(seed, main, ey=0.9, rot=0.4, lean=(0.9, 0.4), layer=1.1, big=0.13, ledge=0.10, flute=0.07, ribs=2.6, pit=0.045, nz=130, ns=88, zb=-0.6, cuts=(2.0, 12.6), tris=4200, jag=0.5, dome=0.12))
    b = [(-0.6, 1.6), (0.4, 2.2), (1.4, 2.1), (3.5, 1.5), (5.4, 1.6), (7.0, 1.2), (7.8, 1.9), (8.6, 2.0), (9.2, 1.2)]
    merge(master, shaft(seed + 5, b, cx=6.0, cy=2.0, ey=0.85, layer=0.9, nz=70, ns=56, cuts=(1.6, 7.6), tris=1100, lean=(-0.4, 0.2)))
    c = [(-0.6, 1.4), (0.3, 1.9), (1.4, 1.5), (3.0, 1.2), (4.2, 1.7), (4.9, 1.2)]
    merge(master, shaft(seed + 9, c, cx=-4.6, cy=-2.2, layer=0.8, nz=50, ns=48, cuts=(1.3, 3.8), tris=650, jag=0.3))
    rr = random.Random(seed); cs = []
    for i in range(11):   # half-buried fallen blocks round the foot: the stack grades into the ground (no plate)
        a = i / 11 * math.tau + rr.uniform(-0.25, 0.25); r = rr.uniform(4.3, 7.2)
        cs.append(((math.cos(a) * r, math.sin(a) * r * 0.85, rr.uniform(0.05, 0.5)), (rr.uniform(0.9, 2.0), rr.uniform(0.8, 1.7), rr.uniform(0.6, 1.2)), rr.uniform(0, 3)))
    lumps(master, seed, cs, tris_detail=2, role=1)
    return smooth_obj(master, "spire", ["BoulderRed", "BoulderDark", "BoulderPale"], 3.4)


# ------------------------------------------------------------------ ruined lighthouse tower
def tower(seed=17):
    rnd = random.Random(seed)
    keys = [(-0.8, 6.6), (0.0, 6.2), (1.0, 5.0), (2.4, 4.75), (28.8, 2.35), (29.3, 3.25), (30.6, 3.2), (31.6, 2.1)]
    wins = [(4.0 + i * 2.5, i * 0.9 + 0.4, 0.8, 0.85, 0.7) for i in range(10)]
    bm = shaft(seed, keys, layer=1.8, big=0.025, ledge=0.035, flute=0.012, ribs=3.0, pit=0.02, grit=0.006, nz=150, ns=96, zb=-0.8, jag=2.6, cuts=(2.6, 28.0), tris=5200, helix=(14.0, 0.28), windows=wins, bedding=0.35, dz_top=0.0)
    cs = [((rnd.uniform(-9, 9), rnd.uniform(-9, 9), 0.3), (rnd.uniform(0.7, 1.9), rnd.uniform(0.7, 1.9), rnd.uniform(0.5, 1.1)), rnd.uniform(0, 3)) for i in range(10)]
    cs = [c for c in cs if math.hypot(c[0][0], c[0][1]) > 6.0]
    lumps(bm, seed, cs, tris_detail=2, role=1)
    return smooth_obj(bm, "tower", ["BoulderPale", "BoulderDark", "BoulderRed"], 3.4)


# ------------------------------------------------------------------ facade skirt (added to the existing facade geometry in props_regionc.py)
def facade_skirt(box=None):
    """Talus apron for the 50 m cliff block: low displaced mounds along the forecourt edge and the flanks so the block never reads as a box set on the ground. Returns an object (RockPale)."""
    bm = bmesh.new(); rnd = random.Random(41)
    spots = []
    for i in range(11):
        x = -23 + i * 4.6 + rnd.uniform(-0.8, 0.8); spots.append((x, -12.0 + rnd.uniform(-1.2, 1.0), rnd.uniform(3.4, 5.0), rnd.uniform(2.6, 3.6), rnd.uniform(0.9, 1.5)))
    for sgn in (-1, 1):
        for j in range(5):
            spots.append((sgn * (24.0 + rnd.uniform(-1.0, 1.0)), -4.0 + j * 4.0 + rnd.uniform(-1, 1), rnd.uniform(3.2, 4.4), rnd.uniform(3.4, 5.0), rnd.uniform(1.4, 2.4)))
    for i, (x, y, rx, ry, rz) in enumerate(spots):
        tmp = bmesh.new(); bmesh.ops.create_icosphere(tmp, subdivisions=4, radius=1.0)
        R.displace_rock(tmp, 700 + i, (rx, ry, rz), flat_bot=-0.35, flat_top=0.7, rough=0.9, blocky=1.4, ledge_amp=0.05, layers=2.0)
        m = {v: bm.verts.new(v.co + Vector((x, y, 0.3))) for v in tmp.verts}
        for f in tmp.faces:
            try: bm.faces.new([m[v] for v in f.verts])
            except ValueError: pass
        tmp.free()
    bm = collapse(bm, 3600)
    if box:   # never widen the facade's bounding box: its placement was tuned on the old, centred one
        for v in bm.verts: v.co.x = max(box[0], min(box[1], v.co.x)); v.co.y = max(box[2], min(box[3], v.co.y))
    for f in bm.faces: f.material_index = 0
    o = RK.finish(bm, "skirt", ["RockPale"], tile=3.4)
    return o


A = {"Own_RegionC_SaltTower_01": ("RegionC", lambda: salt_tower(1, 10.0, 0.15, 0.34, style=1)),
     "Own_RegionC_SaltTower_02": ("RegionC", lambda: salt_tower(2, 6.5, -0.10, 0.20, style=2)),
     "Own_RegionC_SaltTower_03": ("RegionC", lambda: salt_tower(3, 4.0, 0.20, 0.45, tris=1800, style=3)),
     "Own_DuneSea_RockIsland_01": ("Desert", island),
     "Own_RegionC_Spire_01": ("RegionC", spire),
     "Own_RegionC_Tower_01": ("RegionC", tower)}

if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name, (fam, fn) in A.items():
        if only and not any(o in name for o in only): continue
        mp = f"{C.root()}/Assets/_Project/Art/Own/{fam}/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
        C.reset(); o = fn(); o.name = name; C.ground(o); r = C.report(o)
        C.export_fbx(f"{os.environ.get('HOODOO_OUT') or C.root() + '/Assets/_Project/Art/Own'}/{fam}/{name}.fbx")   # contact sheets: Tools/blender/hoodoo_sheet.py
        print("ASSET", json.dumps(r))
        if not os.environ.get("HOODOO_OUT"): old[name] = r; json.dump(old, open(mp, "w"), indent=1)
