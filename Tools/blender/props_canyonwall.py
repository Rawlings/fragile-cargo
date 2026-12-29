"""Own_CanyonWall_*: continuous red-rock canyon wall segments + talus (lane CANYONWALL, 2026-12-15).
Each wall is a displaced HEIGHTFIELD over the face plane (x along the wall, z up): y(x,z) is the depth of the face, so overhangs, undercut alcoves and caves fall out of the maths
(a ceiling is just y falling as z rises). Every segment shares one strata profile S(z) (long horizontal bands of different colours, hard caprock over soft undercut layers), so strata
run unbroken across segment joints; the per-variant features (vertical fluting channels, alcoves, caves, wind-polished panels, a waterfall stain, a roof overhang for the slot) fade to
zero in the last 5 m of each end so segments snap end to end.  Length 48 m, depth 18 m (back buried in the terrain wall). Seeded, ~8k tris.
Origin (Unity): at the nominal face, on the ground (x = segment middle); the model runs from z = -5 (buried) up to its height; the FRONT FACE looks toward -Y (Blender) = -Z (Unity), the back is +Z.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_canyonwall.py"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from mathutils import noise as mnoise

for k, v in dict(RedRock=(0.55, 0.27, 0.16), RedRockDark=(0.34, 0.16, 0.10), RedRockPale=(0.74, 0.49, 0.32), RedRockCream=(0.80, 0.62, 0.44),
                 RedRockMaroon=(0.36, 0.14, 0.11), RedRockVarnish=(0.12, 0.09, 0.08), RedRockCave=(0.03, 0.02, 0.02), BoulderRed=(0.60, 0.33, 0.22), BoulderDark=(0.45, 0.24, 0.17), BoulderPale=(0.72, 0.50, 0.36)).items(): C.PALETTE[k] = v
ROCK_ROLES = ["BoulderRed", "BoulderDark", "BoulderPale"]
C.SMOOTH_TYPE = 'OFF'
ROLES = ["RedRock", "RedRockDark", "RedRockPale", "RedRockCream", "RedRockMaroon", "RedRockVarnish", "RedRockCave"]
L, D, ZB = 48.0, 18.0, -5.0
NX, DZ = 96, 0.6


def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


def n3(x, y, z, s): return mnoise.noise(Vector((x + s * 17.3, y + s * 5.1, z + s * 9.7)))


# ---- the shared strata profile: bands of thickness 1.6-5 m, each with a recess (soft = recessed, hard = proud) and a colour role. Same for every segment (seed fixed). ----
_r = random.Random(4242); BANDS = []; _z = -8.0
while _z < 110.0:
    th = _r.choice([1.6, 2.2, 2.8, 3.4, 4.2, 5.0]) * _r.uniform(0.85, 1.15)
    hard = _r.random() < 0.42
    role = _r.choices([0, 1, 2, 3, 4, 5], weights=[30, 14, 16, 16, 14, 6])[0]
    BANDS.append((_z, th, (0.0 if hard else _r.uniform(0.8, 1.7)) + _r.uniform(-0.2, 0.2), role)); _z += th   # ROCKREAL: recess was 1.4-2.8: the proud hard bands read as floating slabs


def strata(z):
    s = 0.0; prev = BANDS[0][2]; role = BANDS[0][3]
    for (z0, th, rec, rl) in BANDS:
        if z0 > z + 2: break
        w = ss(z0 - 1.0, z0 + 1.0, z)   # ROCKREAL: 1.1 -> 2.0 m transition: near-vertical ledge faces made the box-UV axis flip face by face (stair-step texture seams)
        s += (rec - prev) * w; prev = rec
        if z >= z0: role = rl
    return s, role


def build(name, H, seed, flute=1.0, polish=0.0, alcoves=(), caves=(), stain=None, roof=0.0, cap=2.4):
    """H = rim height above the ground. alcoves/caves = (x0, z0, rx, rz_up, rz_dn, depth). stain = (x0, width): waterfall streak. roof = extra cantilever of the upper third toward the road."""
    ncol = NX + 1
    # vertical rows: DZ spacing in the lower 80%, finer near the strata ledges is unnecessary at 0.8 m with 1.1 m transitions
    nz = int((H - ZB) / DZ); rows = []
    for j in range(nz + 1): rows.append(ZB + (H - ZB) * j / nz)
    # ROCKREAL: the 3 m-wavelength rim wobble used to stretch every row (z scaled by ht), so colour-band edges zig-zagged between columns (stair-steps). Rows now follow only the slow term;
    # the fast wobble is applied to the top few metres alone (rim_hi), where it reads as a ragged rim.
    rim = lambda x: H + ss(0, 8, L / 2 - abs(x)) * (2.2 * n3(x * 0.09, 0, 0, seed))
    rim_hi = lambda x: ss(0, 8, L / 2 - abs(x)) * 1.2 * n3(x * 0.3, 0, 0, seed + 3)
    bm = bmesh.new(); grid = []
    for j, z0 in enumerate(rows):
        row = []
        for i in range(ncol):
            x = -L / 2 + L * i / NX
            e = ss(0.0, 5.0, L / 2 - abs(x))
            ht = rim(x); z = z0 + (ht - H) * ss(H - 8.0, H, z0)       # ROCKREAL: rows keep their TRUE height (strata line up across segment joints: the old (ht-ZB)/(H-ZB) stretch shifted every band per segment = stair-step seams); only the top 8 m follows the rim wobble
            s, role = strata(z0)   # ROCKREAL: strata + colour follow the NOMINAL row height, so colour bands are straight rows (no stair-step edges where columns stretch differently)
            y = s
            hard = 1.0 if s < 0.6 else 0.45               # soft (recessed) bands flute and crumble more
            # vertical fluting: grooves (from the top, deeper and wider up the face), wind-carved
            r = abs(n3(x * 0.16, z * 0.028, 0, seed)); r2 = abs(n3(x * 0.37, z * 0.05, 0, seed + 5))
            f = (1 - ss(0.0, 0.46, r)) * 1.5 + (1 - ss(0.0, 0.34, r2)) * 0.5   # ROCKREAL: wider, shallower flutes (the 0.22-wide creases were 1-column slits: hair-thin vertical lines)
            y += e * flute * 1.7 * f * (0.25 + 0.75 * ss(0, H, z)) * (1.3 - 0.6 * hard)
            y += e * (2.6 * n3(x * 0.06, z * 0.016, 0, seed + 9) + 1.0 * n3(x * 0.12, z * 0.04, 0, seed + 11) + 0.45 * n3(x * 0.33, z * 0.2, 0, seed + 13) + 0.16 * n3(x * 0.9, z * 0.6, 0, seed + 15))
            if polish < 1.0: y += e * (1 - polish) * (0.28 * n3(x * 0.55, z * 0.5, 0, seed + 2) + 0.12 * n3(x * 1.6, z * 1.3, 0, seed + 4))
            # cantilever caprock: the top `cap` metres project over the road (the layer below is undercut by the soft band)
            y -= e * cap * ss(ht - 6.5, ht - 5.0, z) * (1.0 + 0.4 * n3(x * 0.1, 0, 0, seed + 1))
            if roof: y -= e * roof * ss(H * 0.45, H * 0.85, z)
            cave_amt = 0.0
            for (ax0, az0, rx, rzu, rzd, dep) in list(alcoves) + list(caves):
                dz = z - az0; ry = rzu if dz > 0 else rzd
                rho = math.hypot((x - ax0) / rx, dz / ry)
                if rho < 1.0:
                    k = 1 - ss(0.0, 1.0, rho) ** 0.7
                    y += e * dep * k
                    if (ax0, az0, rx, rzu, rzd, dep) in list(caves) and k > 0.35: cave_amt = max(cave_amt, k)
            # waterfall stain: a dark varnish streak from the rim to the foot, slightly grooved, fanning out at the bottom
            stain_on = 0.0
            if stain:
                sx, sw = stain; cx = sx + 1.8 * n3(0, z * 0.05, 0, seed + 21); w = sw * (0.45 + 0.55 * (1 - ss(0, 0.8 * H, z))) * 0.5 * (0.8 + 0.4 * ss(0.2 * H, ht, z))
                stain_on = 1 - ss(w * 0.7, w * 1.25, abs(x - cx)) if z > 1.0 else 1 - ss(w * 0.7, w * 2.2, abs(x - cx))
                y += e * 1.3 * stain_on
            z += rim_hi(x) * ss(H - 7.0, H, z)
            row.append((x, y, z, role, cave_amt, stain_on, ht))
        grid.append(row)
    verts = [[bm.verts.new((p[0], p[1], p[2])) for p in row] for row in grid]
    # STRATA: colour is no longer a per-face material (0.5 x 0.6 m stair-steps). Every face uses slot 0; the FragileCargo/CanyonWall shader colours by WORLD Y.
    # Vertex colour: r = cavity (recess vs the local average of the face: crevices / alcove roots / ledge undersides darken), g = waterfall varnish streak, b = cave.
    vcol = {}
    NJ = len(grid)
    for j in range(NJ):
        for i in range(ncol):
            acc = 0.0; cnt = 0
            for jj in range(max(0, j - 4), min(NJ, j + 5)):
                for ii in range(max(0, i - 6), min(ncol, i + 7)): acc += grid[jj][ii][1]; cnt += 1
            rec = grid[j][i][1] - acc / cnt
            cav = ss(0.12, 0.9, rec) * 0.8 + 0.2 * ss(0.0, 1.4, rec)
            vcol[verts[j][i]] = (1.0 - min(1.0, cav), min(1.0, grid[j][i][5] * (1.0 if grid[j][i][2] > 2 else 0.3)), min(1.0, max(0.0, (grid[j][i][4] - 0.2) / 0.5)))
    def add(a, b, c, d, role):
        try:
            f = bm.faces.new((a, b, c, d)); f.material_index = 0; f.smooth = True
        except ValueError: pass
    for j in range(nz):
        for i in range(NX):
            p = grid[j][i]; q = grid[j + 1][i + 1]
            role = p[3] if j > 0 else 4
            if (p[4] + q[4]) * 0.5 > 0.5: role = 6
            elif (p[5] + q[5]) * 0.5 > 0.55 and q[2] > 2: role = 5
            add(verts[j][i], verts[j][i + 1], verts[j + 1][i + 1], verts[j + 1][i], role)
    # the top: a lip rolling back over the terrain and buried (so the rim never shows a gap).
    # SALTSURF: the buried sheet used to hang only 10-11 m behind the face; where alcoves/flutes/roof recess the face deeper than that (wall E, up to ~13 m) the sheet poked THROUGH the face as a 48 m tall pale vertical sliver (the 'hairlines': one long thin role-2 triangle). It now hangs 16-24 m back, behind any recess.
    top = verts[-1]; prev = top
    for k, (dy, dz) in enumerate([(2.0, 0.1), (6.0, 0.0), (16.0, -0.6), (24.0, -(H - ZB) * 0.85)]):
        row = [bm.verts.new((grid[-1][i][0], grid[-1][i][1] + dy, grid[-1][i][2] + dz)) for i in range(ncol)]
        for i in range(NX): add(prev[i], prev[i + 1], row[i + 1], row[i], 2)
        prev = row
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.normal_update()
    me = bpy.data.meshes.new(name); uv = bm.loops.layers.uv.new("UVMap"); TILE = 5.0
    col = bm.loops.layers.color.new("Col")
    for f in bm.faces:
        for l in f.loops:
            r, g, b = vcol.get(l.vert, (1.0, 0.0, 0.0)); l[col] = (r, g, b, 1.0)
    for f in bm.faces:
        nrm = f.normal; ax = 1 if abs(nrm[1]) > 0.3 else max(range(3), key=lambda a: abs(nrm[a]))   # ROCKREAL: every face that looks toward the road uses ONE planar (x, z) projection: no per-face axis flips along band edges
        for l in f.loops:
            c = l.vert.co; u, v = ((c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y)); l[uv].uv = (u / TILE, v / TILE)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for r in ROLES: me.materials.append(C.mat(r))
    for p in me.polygons: p.use_smooth = True
    return o


def wall_a(): return build("a", 46.0, 11, flute=1.0, alcoves=[(-9, 14, 5.5, 4.0, 6.0, 4.5)], caves=[(13, 3.5, 3.6, 2.2, 3.0, 5.5)])
def wall_b(): return build("b", 58.0, 23, flute=1.3, alcoves=[(6, 22, 7, 5, 8, 6.0), (-14, 9, 3.5, 2.5, 3.5, 3.5)], cap=3.4)
def wall_c(): return build("c", 36.0, 37, flute=0.5, polish=0.8, alcoves=[(0, 8, 9.0, 3.0, 4.0, 2.5)])
def wall_d(): return build("d", 66.0, 53, flute=1.15, stain=(-4.0, 8.0), alcoves=[(-4, 11, 6.5, 6, 11, 7.0)], caves=[(14, 2.8, 3.2, 2.0, 2.8, 6.0)], cap=3.0)
def wall_e(): return build("e", 52.0, 71, flute=0.9, roof=7.5, alcoves=[(10, 18, 6, 4, 6, 4.0)], cap=2.0)   # slot overhang: the upper wall leans over the road


A = {"Own_CanyonWall_A": wall_a, "Own_CanyonWall_B": wall_b, "Own_CanyonWall_C": wall_c, "Own_CanyonWall_D": wall_d, "Own_CanyonWall_E": wall_e}


# ---- talus: fans of fallen blocks that bury the wall foot (a heightfield cone with embedded angular rocks) ----
def scree(seed, w, d, h, rocks):
    rnd = random.Random(seed); bm = bmesh.new(); nx, ny = 24, 12; verts = {}
    def hgt(x, y):   # fan: peak at the back centre (y = d), sloping to the front (y = 0) and out to the sides
        u = abs(x) / (w * 0.5); v = y / d
        base = h * max(0.0, 1 - u ** 1.6) * (v ** 0.8) * (1 - 0.3 * u)
        return base + 0.35 * n3(x * 0.5, y * 0.5, 0, seed) * min(1.0, base + 0.3)
    for j in range(ny + 1):
        for i in range(nx + 1):
            x = -w / 2 + w * i / nx; y = d * j / ny
            verts[(i, j)] = bm.verts.new((x, y, hgt(x, y) - 0.3))
    for j in range(ny):
        for i in range(nx):
            f = bm.faces.new((verts[(i, j)], verts[(i + 1, j)], verts[(i + 1, j + 1)], verts[(i, j + 1)])); f.material_index = 2; f.smooth = True   # one dusty material: no noise patches
    import rockreal
    for k in range(rocks):
        x = rnd.uniform(-w * 0.42, w * 0.42); y = rnd.uniform(0.15 * d, d * 0.95); r = rnd.uniform(0.35, 1.3) * (1.0 + 0.5 * (y / d))
        fs = rockreal.boulder(bm, seed * 31 + k, center=(x, y, hgt(x, y) + r * 0.1), radii=(r * 1.2, r * rnd.uniform(0.8, 1.05), r * rnd.uniform(0.6, 0.85)), rot=rnd.uniform(0, 3), detail=3 if r > 1.05 else 2, flat_bot=-0.5, bands=False)
        mi = [0, 0, 1, 0, 2][rnd.randrange(5)]   # one material per rock
        for f in fs: f.material_index = mi
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.normal_update()
    for f in bm.faces:
        f.smooth = True
    me = bpy.data.meshes.new("scree"); uv = bm.loops.layers.uv.new("UVMap")
    rockreal.uv_box(bm, tile=3.4)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("scree", me); bpy.context.collection.objects.link(o)
    for r in ROCK_ROLES: me.materials.append(C.mat(r))
    return o


def scree_a(): return scree(5, 14, 9, 4.6, 26)
def scree_b(): return scree(9, 20, 11, 6.0, 40)
def scree_c(): return scree(13, 10, 7, 3.2, 16)


S = {"Own_CanyonScree_A": scree_a, "Own_CanyonScree_B": scree_b, "Own_CanyonScree_C": scree_c}

if __name__ == "__main__":
    out = f"{C.root()}/Assets/_Project/Art/Own/Canyon"; man = {}
    for name, fn in {**A, **S}.items():
        C.reset(); o = fn(); o.name = name; bpy.context.view_layer.update()
        r = C.report(o); man[name] = r
        C.export_fbx(f"{out}/{name}.fbx")
        print("ASSET", json.dumps(r))
        if name.startswith("Own_CanyonWall") and "--sheets" in sys.argv:
            C.render_sheet(f"{C.root()}/Logs/blender/CanyonWall/{name}.png", res=420, target=(0, 8, 22), dist=100)
    json.dump(man, open(f"{out}/manifest_wall.json", "w"), indent=1)
