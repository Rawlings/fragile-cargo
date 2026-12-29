"""LANDMARKS (pyramid wave, 2026-12-15): sculpted, high-detail rebuilds of the desert reveal anchors that clashed with the realistic terrain:
natural arch (RegionA), fins (8 unique eroded ridges), hoodoos (6 variants: 3 RegionA + 3 Desert), rock-cut railway tunnel portal (real dark bore, timber lining, rail, rubble), butte talus skirts.
Pipeline: closed blockout blobs -> voxel remesh (union) -> displacement along normals (fractal lumps, hard/soft strata ledges that overhang, wind flutes, crumble) -> decimate
-> box-projected UVs (3.5 m tile, same as the canyon kit so the sandstone grain material matches the terrain cliffs) -> RedRock/RedRockPale/RedRockDark strata roles.
Names/sizes of the replaced assets are kept. Ground line of every mesh sits at z = SINK (mesh below that is the buried foot); placement subtracts SINK.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_landmarks.py [-- arch portal fin hoodoo butte]"""
import sys, os, math, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, Euler, noise as mn

for k, v in dict(RedRock=(0.55, 0.27, 0.16), RedRockDark=(0.34, 0.16, 0.10), RedRockPale=(0.74, 0.49, 0.32), GateStone=(0.62, 0.50, 0.38), WoodDark=(0.25, 0.17, 0.11),
                 RustMetal=(0.40, 0.19, 0.08), Stone=(0.47, 0.38, 0.29), Cream=(0.81, 0.76, 0.58)).items(): C.PALETTE[k] = v
C.SMOOTH_TYPE = 'OFF'
ROLES = ["RedRock", "RedRockDark", "RedRockPale"]
SINK_Z = [0.0]
SINK = dict(arch=1.6, portal=1.2, fin=2.2, hoodoo=1.2, butte=3.0)


def _preview(out_png, res=300, target=(0, 0, 0.5), dist=4.0):
    """Two big workbench stills (3/4 front and side-on road view) side by side: far easier to critique than the 5-up sheet."""
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = True
    sc.render.resolution_x = 900; sc.render.resolution_y = 600; sc.render.image_settings.file_format = 'PNG'
    w = bpy.data.worlds.new("w"); w.color = (0.55, 0.62, 0.7); sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 38
    tgt = Vector(target); d = dist * 0.8; import tempfile; tmp = tempfile.mkdtemp(); files = []
    for n, (x, y, z) in {"a": (d * .7, -d * .7, d * .28), "b": (0.0, -d, d * .12)}.items():
        cam.location = tgt + Vector((x, y, z)); cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{tmp}/{n}.png"; bpy.ops.render.render(write_still=True); files.append(sc.render.filepath)
    imgs = [bpy.data.images.load(f) for f in files]; W, H = 900, 600; rows = []
    for r in range(H):
        row = []
        for im in imgs: row.extend(list(im.pixels[r * W * 4:(r + 1) * W * 4]))
        rows.append(row)
    sheet = bpy.data.images.new("sheet", W * 2, H); sheet.pixels = [v for r in rows for v in r]
    os.makedirs(os.path.dirname(out_png), exist_ok=True); sheet.filepath_raw = out_png; sheet.file_format = 'PNG'; sheet.save()


C.render_sheet = _preview


# ------------------------------------------------------------------ blockout helpers
def blob(center, radii, rot=(0, 0, 0), sub=3, seed=0, jit=0.0):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    rnd = random.Random(seed)
    for v in bm.verts:
        k = 1 + rnd.uniform(-jit, jit); v.co = Vector((v.co.x * radii[0] * k, v.co.y * radii[1] * k, v.co.z * radii[2] * k))
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Euler(rot).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return bm


def cube(center, size, rot=(0, 0, 0)):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts); bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Euler(rot).to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return bm


def merged_obj(name, bms):
    out = bmesh.new()
    for bm in bms:
        me = bpy.data.meshes.new("t"); bm.to_mesh(me); bm.free(); out.from_mesh(me); bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name); out.to_mesh(me); out.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o


def _active(o):
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True)


def remesh(o, voxel):
    _active(o); m = o.modifiers.new("rm", 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel; m.use_smooth_shade = True
    bpy.ops.object.modifier_apply(modifier=m.name)


def boolean(o, cutter, op='DIFFERENCE'):
    _active(o); m = o.modifiers.new("bl", 'BOOLEAN'); m.operation = op; m.object = cutter; m.solver = 'EXACT'
    bpy.ops.object.modifier_apply(modifier=m.name)


def decimate(o, target):
    n = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if n <= target: return
    _active(o); m = o.modifiers.new("dc", 'DECIMATE'); m.ratio = max(0.02, target / n)
    bpy.ops.object.modifier_apply(modifier=m.name)


def smoothstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


def erode_obj(o, seed, lump=0.9, strata=0.55, flute=0.35, crumble=0.07, period=1.7, flute_f=0.9, clamp=None, weight=None):
    """Displace vertices along their normals. strata: hard layers stand proud, soft layers are undercut (overhang ledges). flute: vertical wind grooves.
    weight(co)->0..1 can protect regions (bore clearance, ground line)."""
    off = Vector((seed * 13.7, seed * 7.3, seed * 3.1)); me = o.data
    bm = bmesh.new(); bm.from_mesh(me); bm.normal_update()
    new = []
    for v in bm.verts:
        p = v.co; n = v.normal
        wall = 1.0 - min(1.0, abs(n.z)) ** 2
        big = mn.fractal(p * 0.11 + off, 1.0, 2.0, 4); mid = mn.fractal(p * 0.42 + off, 1.0, 2.0, 2)
        s = p.z / period + 0.5 * mn.noise(Vector((p.x * 0.05, p.y * 0.05, p.z * 0.03)) + off) + 0.35 * mn.noise(p * 0.2 + off)
        k = math.floor(s); f = s - k
        hard = 0.45 + 0.9 * (abs(math.sin(k * 12.9898 + seed * 78.233)) % 1.0)
        prof = (0.5 + 0.5 * math.cos(2 * math.pi * (f - 0.15))) ** 3
        led = (prof - 0.28) * strata * hard
        fl = -((1.0 - abs(mn.noise(Vector((p.x * flute_f, p.y * flute_f, p.z * 0.07)) + off))) ** 4) * flute
        cr = mn.noise(p * 2.7 + off) * crumble + mn.noise(p * 6.5 + off) * crumble * 0.4
        d = lump * (big * 1.15 + mid * 0.35) + (led + fl) * wall + cr
        if weight is not None: d *= weight(p)
        new.append(n * d)
    for v, d in zip(bm.verts, new): v.co += d
    for _ in range(2): bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.3, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(me); bm.free(); me.update()


def finish_rock(o, seed, name, bands=True, role_fn=None):
    """UV box projection (3.5 m), strata roles by height, smooth shading."""
    me = o.data; bm = bmesh.new(); bm.from_mesh(me); bm.normal_update()
    uv = bm.loops.layers.uv.verify(); TILE = 3.5; off = Vector((seed * 13.7, seed * 7.3, seed * 3.1))
    for f in bm.faces:
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            c = l.vert.co; u, w = ((c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y))
            l[uv].uv = (u / TILE, w / TILE)
        c = f.calc_center_median()
        if role_fn: f.material_index = role_fn(c, f)
        else:
            kk = int(math.floor(c.z / 0.62 + 1.3 * mn.noise(Vector((c.x * 0.05, c.y * 0.05, c.z * 0.14)) + off)))
            f.material_index = [0, 0, 1, 0, 2, 0, 0, 1, 2, 0][kk % 10]
        f.smooth = True
    bm.to_mesh(me); bm.free(); me.materials.clear()
    return me


def rock_object(name, blobs, seed, voxel, target, ero, cut=None, post=None, extra_roles=()):
    o = merged_obj(name, blobs); remesh(o, voxel)
    for v in o.data.vertices: v.co.z = max(v.co.z, SINK_Z[0])
    if cut is not None: cut(o)
    erode_obj(o, seed, **ero)
    for v in o.data.vertices: v.co.z = max(v.co.z, 0.0)
    decimate(o, target)
    if post: post(o)
    me = finish_rock(o, seed, name)
    for r in ROLES + list(extra_roles): me.materials.append(C.mat(r))
    return o


# ------------------------------------------------------------------ ARCH
def arch_big():
    """26 m between pier centres, crown ~15 m, road along +Y. Two massive rock walls (fins) run along the road and the span grows out of them like a natural bridge (Delicate/Landscape arch
    meets Double O): thick slab section, thinner at the crown. Ground line z = SINK['arch']; the foot below is buried."""
    S = SINK['arch']; rnd = random.Random(61); bl = []
    half, rise = 12.6, 12.0
    n = 30
    for i in range(n + 1):
        t = math.pi * i / n; x = -half * math.cos(t); z = S + 3.0 + rise * max(0.0, math.sin(t)) ** 0.8
        th = 2.1 + 2.0 * math.cos(t) ** 2; wy = 4.6 + 3.2 * math.cos(t) ** 2 + rnd.uniform(-0.3, 0.3)
        bl.append(blob((x + rnd.uniform(-0.2, 0.2), rnd.uniform(-0.3, 0.3), z), (th * 1.1, wy, th * 1.15), sub=3, seed=i, jit=0.06, rot=(0, 0, rnd.uniform(-0.2, 0.2))))
    for sx in (-1, 1):   # shoulders: broad leaning rock walls along the road, flaring out at the foot and fusing into the span
        cx = sx * (half + 4.6)
        bl += [blob((cx, 0, S + 8.5), (5.6, 10.5, 9.5), seed=sx + 5, jit=0.08), blob((cx + sx * 2.8, -1.5, S + 6.0), (6.0, 11.5, 7.0), seed=sx + 9, jit=0.08),
               blob((cx - sx * 1.4, 0.5, S + 14.0), (4.2, 7.0, 5.0), seed=sx + 13, jit=0.08), blob((cx - sx * 0.5, 0, S + 3.2), (8.2, 12.5, 4.2), seed=sx + 19, jit=0.08),
               blob((cx + sx * 6.5, 2.0, S + 2.0), (7.0, 10.0, 3.0), seed=sx + 23, jit=0.1)]
        for j in range(9):   # talus blocks around the foot
            bl.append(blob((cx + sx * rnd.uniform(-3, 13), rnd.uniform(-15, 15), S + rnd.uniform(0.4, 1.3)), (rnd.uniform(1.2, 3.0),) * 3, seed=j + sx * 7, jit=0.2))
    def clearance(p):   # protect the road gap below the crown
        return 0.3 if abs(p.x) < 10.8 and p.z < S + 9.0 else 1.0
    def flatten(o):
        for v in o.data.vertices: v.co.z = max(v.co.z, 0.0)
    o = merged_obj("arch", bl); remesh(o, 0.4)
    erode_obj(o, 61, lump=1.0, strata=0.55, flute=0.55, crumble=0.09, period=1.9, weight=clearance)
    flatten(o); decimate(o, 28000)
    me = finish_rock(o, 61, "arch")
    for r in ROLES: me.materials.append(C.mat(r))
    return o


# ------------------------------------------------------------------ FINS
FIN_SPECS = [  # seed, length, thickness, height, lean, peaks
    (101, 46, 7.0, 21, 0.10, 3), (102, 38, 6.0, 15, -0.14, 2), (103, 50, 8.5, 25, 0.06, 4), (104, 32, 5.4, 12, 0.20, 2),
    (105, 44, 7.6, 18, -0.08, 3), (106, 40, 6.4, 22, 0.16, 3), (107, 36, 9.0, 14, -0.04, 2), (108, 48, 6.8, 19, -0.18, 4)]


def fin(spec):
    """Long irregular eroded ridge: runs along Y, free tip at -Y (toward the road), merges into the back wall at +Y. Height varies in saddles and peaks, leans, base flares into talus."""
    seed, L, T, H, lean, peaks = spec; T *= 1.3; H *= 0.8; S = SINK['fin']; rnd = random.Random(seed); bl = []
    ph = [rnd.uniform(0, 6.28) for _ in range(3)]
    N = int(L / 1.4)
    for i in range(N + 1):
        u = i / N; y = -L / 2 + u * L
        env = (0.35 + 0.65 * smoothstep(0.0, 0.5, u)) * (1.0 - 0.18 * smoothstep(0.85, 1.0, u))        # free tip is lower, ridge rises toward the wall
        wob = 0.8 + 0.2 * math.sin(u * math.pi * peaks + ph[0]) * math.cos(u * 5.1 + ph[1]) + 0.06 * math.sin(u * 17 + ph[2])
        h = max(H * 0.28, H * env * wob)
        for z0 in (0.12, 0.34, 0.56, 0.78, 0.97):
            w = T * (1.0 - 0.22 * z0) * rnd.uniform(0.9, 1.1)
            zc = S + h * z0
            bl.append(blob((lean * (zc - S) + rnd.uniform(-0.3, 0.3) + 0.6 * math.sin(u * 3.0 + ph[1]), y, zc), (w * 0.5, 2.1 * rnd.uniform(0.95, 1.15), h * 0.17 + 0.6), sub=2, seed=i * 7 + int(z0 * 10), jit=0.07,
                           rot=(0, rnd.uniform(-0.1, 0.1), rnd.uniform(-0.12, 0.12))))
    for i in range(int(L / 2.2)):   # talus apron + flared foot
        y = -L / 2 + (i + 0.5) * L / int(L / 2.2)
        for sx in (-1, 1):
            bl.append(blob((sx * T * 0.62 + rnd.uniform(-0.6, 0.6), y + rnd.uniform(-1, 1), S + 0.4), (T * 0.5, 3.0, 2.4 + rnd.random() * 1.2), sub=2, seed=i * 5 + sx, jit=0.1))
    return rock_object("fin", bl, seed, 0.34, 9000, dict(lump=0.8, strata=0.5, flute=0.7, crumble=0.025, period=1.7))


# ------------------------------------------------------------------ HOODOOS
HOODOO_SPECS = {  # name -> (seed, height (ground->top of cap), base radius, cap radius, lean, shoulders, extra spire)
    "Own_RegionA_Hoodoo_01": (11, 7.6, 2.4, 2.1, 0.0, 3, False), "Own_RegionA_Hoodoo_02": (12, 11.0, 2.6, 2.4, 0.4, 4, True), "Own_RegionA_Hoodoo_03": (13, 5.4, 2.3, 1.9, -0.3, 2, False),
    "Own_Desert_Hoodoo_01": (5, 8.0, 2.8, 2.2, 0.2, 3, False), "Own_Desert_Hoodoo_02": (9, 11.8, 3.0, 2.6, 0.35, 4, True), "Own_Desert_Hoodoo_03": (14, 5.6, 2.6, 2.1, -0.25, 2, False)}


def hoodoo(spec):
    seed, H, R, CR, lean, sh, spire = spec; S = SINK['hoodoo']; rnd = random.Random(seed); bl = []
    bl.append(blob((0, 0, S + 0.2), (R * 1.35, R * 1.25, 1.7), seed=seed, jit=0.1))            # talus skirt
    bl.append(blob((0.2, 0.1, S + 1.0), (R * 1.0, R * 0.95, 2.6), seed=seed + 1, jit=0.1))
    z = S + 1.6; cap_z = S + H - 1.3
    nseg = int((cap_z - z) / 0.42); ph = [rnd.uniform(0, 6.28) for _ in range(3)]
    for i in range(nseg):
        u = i / max(1, nseg - 1)
        r = max(R * 0.36, R * (0.80 - 0.36 * u ** 0.8) + 0.30 * math.sin(u * math.pi * sh + ph[0]) * (1 - 0.5 * u) + 0.12 * math.sin(u * 23.0 + ph[1]))
        ox = lean * u * u * 2.4 + 0.25 * math.sin(u * 6.0 + ph[2]); oy = 0.2 * math.cos(u * 5.0 + ph[0])
        bl.append(blob((ox, oy, z + 0.3), (r * 1.06, r * 0.94, 0.62), sub=2, seed=seed + i, jit=0.04))
        z += 0.42
    cx = lean * 2.4
    bl.append(blob((cx, 0, cap_z + 0.35), (CR, CR * 0.92, 0.75), seed=seed + 40, jit=0.1, rot=(0.05, 0.08, 0.0)))     # caprock mushroom (overhangs the neck)
    bl.append(blob((cx + 0.2, 0.1, cap_z + 1.0), (CR * 0.7, CR * 0.65, 0.55), seed=seed + 41, jit=0.12))
    if spire:
        bl.append(blob((R * 1.6, 0.6, S + 2.6), (R * 0.5, R * 0.5, 3.0), seed=seed + 50, jit=0.1))
        bl.append(blob((R * 1.6 + 0.1, 0.6, S + 5.0), (R * 0.62, R * 0.58, 0.45), seed=seed + 51, jit=0.1))
    return rock_object("hoodoo", bl, seed, 0.13, 6500, dict(lump=0.3, strata=0.28, flute=0.34, crumble=0.025, period=1.15, flute_f=1.4))


# ------------------------------------------------------------------ BUTTE CROWN
def butte_cap(seed, R, H):
    """Mesa crown: 4 stacked cliff tiers (each a little smaller and offset, so ledges step back) on a flaring talus skirt, flat top. Footprint radius ~R at the foot of the cliff band,
    top radius ~0.6R. Sits on a terrain plateau of radius ~0.5R and reads as one more stratum of the mesa. Mostly pale strata roles to match the tan terrain."""
    S = SINK['butte']; rnd = random.Random(seed); bl = []
    # BACKDROP: the old four stacked cones + flared skirt read as a mushroom disc / saucer. Now an irregular multi-lobe butte of smooth rockgen rocks with rounded shoulders, a flat top
    # at height H and a short talus apron of buried lumps (no flaring skirt, no concentric rings). The voxel remesh below fuses the lobes.
    from rockgen import rock
    bm = bmesh.new(); top = S + H
    lobes = [(0.0, 0.0, 0.62)] + [(math.cos(a) * 0.40 * R * rnd.uniform(0.8, 1.15), math.sin(a) * 0.40 * R * rnd.uniform(0.8, 1.15), rnd.uniform(0.36, 0.5))
                                  for a in [k / 6.0 * math.tau + rnd.uniform(-0.3, 0.3) for k in range(6)]]
    for k, (lx, ly, rf) in enumerate(lobes):
        rr = R * rf * 1.12; rz = H * rnd.uniform(0.62, 0.72)
        v0 = len(bm.verts); cz = top - 0.85 * rz
        rock(bm, seed * 7 + k, (lx, ly, cz), (rr * 0.8, rr * 0.8 * rnd.uniform(0.85, 1.0), rz), rot=rnd.uniform(0, 3), detail=4, flat_bot=-1.0, flat_top=0.85, roughness=0.6)
        bm.verts.ensure_lookup_table()
        for vi in range(v0, len(bm.verts)):   # superellipsoid squeeze: vertical cliff walls, rounded shoulder, wide flat top (an ellipsoid reads as a cow-pat)
            vv = bm.verts[vi]; zn = min(abs((vv.co.z - cz) / rz), 0.97); f = ((1.0 - zn ** 6) / (1.0 - zn ** 2)) ** 0.5
            vv.co.x = lx + (vv.co.x - lx) * f; vv.co.y = ly + (vv.co.y - ly) * f
    for k in range(9):    # talus apron: low buried lumps hugging the foot
        a = k / 9.0 * math.tau + rnd.uniform(-0.2, 0.2); rr = R * rnd.uniform(0.2, 0.3)
        rock(bm, seed * 11 + k, (math.cos(a) * R * 0.84, math.sin(a) * R * 0.84, S + H * 0.12), (rr * 1.3, rr, H * 0.3), rot=a, detail=3, flat_bot=-0.5, flat_top=0.8)
    bl.append(bm)

    def role_fn(c, f):
        kk = int(math.floor(c.z / 0.9 + 1.5 * mn.noise(Vector((c.x * 0.04, c.y * 0.04, c.z * 0.1)) + Vector((seed, seed * 0.3, 1.0)))))
        return [2, 2, 0, 2, 2, 1, 2, 0, 2, 2][kk % 10]
    o = merged_obj("butte", bl); remesh(o, max(0.45, R / 55))
    erode_obj(o, seed, lump=1.0, strata=0.9, flute=0.8, crumble=0.05, period=2.2, flute_f=0.45)
    for v in o.data.vertices: v.co.z = max(v.co.z, 0.0)
    decimate(o, 14000)
    me = finish_rock(o, seed, "butte", role_fn=role_fn)
    for r in ("RedRock", "RedRockDark", "DuneRock"): me.materials.append(C.mat(r))
    return o


# ------------------------------------------------------------------ PORTAL
def facade(sg, fz, prof, rnd, S, W, Hs, YFACE):
    """Masonry portal face at y = sg*YFACE (facing outward, away from the tunnel): panel with the bore cut, voussoir ring, coursed piers, buttresses, keystone, string course, cornice."""
    out = []
    panel = merged_obj("facade", [cube((0, sg * (YFACE - 0.1), (fz - 1.5) * 0.5), (2 * (W + 3.5), 1.8, fz + 1.5))]); panel.data.materials.append(C.mat("Cream"))
    cb = bmesh.new(); r0 = [cb.verts.new((x, -40, z)) for x, z in prof]; r1 = [cb.verts.new((x, 40, z)) for x, z in prof]; n = len(prof)
    for i in range(n):
        j = (i + 1) % n; cb.faces.new((r0[i], r0[j], r1[j], r1[i]))
    cb.faces.new(r0[::-1]); cb.faces.new(r1); bmesh.ops.recalc_face_normals(cb, faces=cb.faces[:])
    bore2 = merged_obj("cut2", [cb]); boolean(panel, bore2); bpy.data.objects.remove(bore2)
    out.append(panel)
    y0 = sg * (YFACE + 0.55); R = ("Cream", "Stone")
    for i in range(22):
        a = math.pi * i / 21; ca, sa = -math.cos(a), math.sin(a)
        cxm = ca * (W + 0.95); czm = S + Hs + sa * (3.9 + 0.95); phi = math.atan2(ca / (W + 0.95), sa / (3.9 + 0.95))
        out.append(C.box("v", R[i % 2], (cxm, y0 + rnd.uniform(-0.1, 0.08), czm), (1.5 + rnd.uniform(-0.1, 0.3), 0.9 + rnd.uniform(0, 0.3), 1.6 + rnd.uniform(-0.1, 0.3)), bevel=0.1, rot=(0, phi, 0)))
    for sx in (-1, 1):
        for k in range(5):
            out.append(C.box("c", R[(k + (sx > 0)) % 2], (sx * (W + 0.95), y0 + rnd.uniform(-0.1, 0.08), S + 0.6 + k * 1.2), (1.6 + rnd.uniform(0, 0.35), 0.9 + rnd.uniform(0, 0.2), 1.15), bevel=0.1, rot=(0, rnd.uniform(-0.03, 0.03), 0)))
        for k in range(3): out.append(C.box("q", R[k % 2], (sx * (W + 2.7), y0, S + 0.9 + k * 2.8), (1.8, 0.8, 2.6), bevel=0.1))
        out.append(C.box("buttress", "Stone", (sx * (W + 3.2), y0 + sg * 0.1, fz * 0.5), (1.0, 1.1, fz), bevel=0.12))
    out.append(C.box("key", "Stone", (0, y0 + sg * 0.2, S + Hs + 3.9 + 0.95), (1.7, 1.1, 1.9), bevel=0.14))
    out.append(C.box("string", "Stone", (0, y0 - sg * 0.2, S + Hs + 3.9 + 2.0), (2 * (W + 3.6), 1.0, 0.45), bevel=0.06))
    out.append(C.box("cornice", "Stone", (0, y0 + sg * 0.05, fz + 0.2), (2 * (W + 3.9), 1.6, 0.8), bevel=0.08))
    out.append(C.box("cornice2", "Cream", (0, y0 - sg * 0.4, fz - 0.7), (2 * (W + 3.6), 1.1, 0.55), bevel=0.06))
    return out


def portal():
    """Rock-cut railway tunnel portal: a steep strata-carved cutting mass (flat top), a recessed masonry facade (cornice, string courses, coursed piers, voussoir ring, keystone) with a 18.4 m wide
    bore ~20 m long (dark interior), timber bents + arch lagging inside, rail on the left wall, rubble. Road runs along +Y through x=0. Road line at z = SINK['portal']."""
    S = SINK['portal']; rnd = random.Random(8); W = 9.2; Hs = 5.6; Hc = Hs + 3.9; YFACE = 6.0; TOP = S + 16.0
    bl = [blob((0, 0.5, S + 8.0), (W + 8.5, 11.5, 10.5), seed=3, jit=0.06), blob((-W - 6.0, -1.0, S + 5.5), (7.5, 9.0, 7.5), seed=4, jit=0.08), blob((W + 6.0, -1.0, S + 5.5), (7.5, 9.0, 7.5), seed=5, jit=0.08),
          blob((0, 2.5, S + 11.0), (W + 5.0, 9.5, 7.0), seed=6, jit=0.06), blob((-W - 9.5, 1.5, S + 3.0), (6.0, 9.0, 4.0), seed=7, jit=0.1), blob((W + 9.5, 1.5, S + 3.0), (6.0, 9.0, 4.0), seed=8, jit=0.1)]

    def prism(pts, y0, y1):
        bm = bmesh.new(); r0 = [bm.verts.new((x, y0, z)) for x, z in pts]; r1 = [bm.verts.new((x, y1, z)) for x, z in pts]; n = len(pts)
        for i in range(n):
            j = (i + 1) % n; bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
        bm.faces.new(r0[::-1]); bm.faces.new(r1); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); return bm
    prof = [(-W, S - 1.5), (-W, S + Hs)] + [(-W * math.cos(math.pi * i / 22), S + Hs + 3.9 * math.sin(math.pi * i / 22)) for i in range(1, 22)] + [(W, S + Hs), (W, S - 1.5)]

    o = merged_obj("portal", bl); remesh(o, 0.45)
    for v in o.data.vertices: v.co.z = min(v.co.z, TOP)
    for sg in (-1, 1):   # a recessed masonry portal at BOTH ends of the tunnel
        cutter = merged_obj("niche", [cube((0, sg * (YFACE + 15), (S + Hc + 3.2) * 0.5 - 2.0), (2 * (W + 3.6), 30, S + Hc + 3.2 + 4.0))]); boolean(o, cutter); bpy.data.objects.remove(cutter)
    bore = merged_obj("cut", [prism(prof, -40, 40)]); boolean(o, bore); bpy.data.objects.remove(bore)

    def clearance(p):
        return 0.1 if (abs(p.x) < W + 3.8 and p.z < S + Hc + 3.4 and abs(p.y) > YFACE - 4.0) or (abs(p.x) < W + 1.2 and p.z < S + Hc + 1.2) else 1.0
    erode_obj(o, 8, lump=0.7, strata=1.0, flute=0.8, crumble=0.06, period=2.3, weight=clearance)
    for v in o.data.vertices: v.co.z = max(v.co.z, 0.0)
    decimate(o, 32000)
    
    def role_fn(c, f):
        inside = abs(c.x) < W + 0.9 and S - 0.5 < c.z < S + Hc + 0.9 and abs(c.y) < YFACE - 0.2
        if inside: return 4 if abs(c.y) < 2.6 else 1
        kk = int(math.floor(c.z / 0.62 + 1.3 * mn.noise(Vector((c.x * 0.05, c.y * 0.05, c.z * 0.14)) + Vector((8 * 13.7, 8 * 7.3, 8 * 3.1)))))
        return [0, 0, 1, 0, 2, 0, 0, 1, 2, 0][kk % 10]
    me = finish_rock(o, 8, "portal", role_fn=role_fn)
    for r in ROLES + ["GateStone", "WoodDark", "RustMetal"]: me.materials.append(C.mat(r))
    me.materials.append(C.mat("Dark", rough=1.0)); me.materials.append(C.mat("Cream")); me.materials.append(C.mat("Stone"))
    for pl in me.polygons:
        if pl.material_index == 4: pl.material_index = 6
    extras = []
    fz = S + Hc + 3.0
    for sg in (-1, 1):
        extras += facade(sg, fz, prof, rnd, S, W, Hs, YFACE)
    yf = -YFACE; ymx = YFACE
    for yb in [yf + 2.0 + 4.0 * k for k in range(int((ymx - yf - 1.5) / 4.0) + 1)]:
        for sx in (-1, 1):
            extras.append(C.box("post", "WoodDark", (sx * (W - 0.4), yb, S + Hs * 0.5), (0.5, 0.5, Hs), bevel=0.04, rot=(0, rnd.uniform(-0.02, 0.02), 0)))
            extras.append(C.box("foot", "GateStone", (sx * (W - 0.4), yb, S + 0.15), (0.9, 0.9, 0.5), bevel=0.05))
        for i in range(8):
            a0 = math.pi * i / 8; a1 = math.pi * (i + 1) / 8; am = (a0 + a1) * 0.5
            pos = (-math.cos(am) * (W - 0.45), yb, S + Hs + math.sin(am) * (3.9 - 0.45))
            ln = math.hypot(W * (math.cos(a0) - math.cos(a1)), 3.9 * (math.sin(a1) - math.sin(a0))) + 0.15
            tang = math.atan2(3.9 * math.cos(am), W * math.sin(am))
            extras.append(C.box("rib", "WoodDark", pos, (ln, 0.42, 0.34), bevel=0.04, rot=(0, -tang, 0)))
    for yb in [yf + 4.0 + 4.0 * k for k in range(int((ymx - yf - 3.0) / 4.0) + 1)]:
        for sx in (-1, 1): extras.append(C.box("lag", "WoodDark", (sx * (W - 0.15), yb, S + 2.8), (0.2, 4.0, 5.4), bevel=0.03))
    xr = -W + 1.9
    for sgn in (-1, 1): extras.append(C.box("rail", "RustMetal", (xr + sgn * 0.72, (yf + ymx) * 0.5, S + 0.2), (0.12, (ymx - yf) + 4.0, 0.16), bevel=0.02))
    for i in range(int(((ymx - yf) + 4.0) / 0.7)):
        extras.append(C.box("slp", "WoodDark", (xr + rnd.uniform(-0.04, 0.04), yf - 2.0 + i * 0.7, S + 0.08), (2.5, 0.24, 0.16), bevel=0.02, rot=(0, 0, rnd.uniform(-0.05, 0.05))))
    for i in range(18):
        sx = rnd.choice((-1, 1)); r = rnd.uniform(0.35, 0.9)
        extras.append(C.blob("rub", "GateStone", (sx * rnd.uniform(W - 2.5, W - 0.5), rnd.uniform(yf, ymx), S + r * 0.3), (r, r * rnd.uniform(0.8, 1.2), r * 0.7), seed=i, noise=0.25))
    for i in range(7):   # rubble spilling out of the mouth onto the road verge
        sx = rnd.choice((-1, 1)); r = rnd.uniform(0.5, 1.1)
        extras.append(C.blob("rub2", "RedRockDark", (sx * rnd.uniform(W - 3, W + 1.5), -YFACE - rnd.uniform(1.0, 5.0), S + r * 0.3), (r, r * 1.1, r * 0.7), seed=i + 40, noise=0.25)) if False else None
    return _merge_into(o, extras, ["GateStone", "WoodDark", "RustMetal"], me)


def _merge_into(o, extras, roles, me):
    """Join extras into o, mapping each extra's single material to o's slot of the same role (so the FBX has 7 roles)."""
    slot = {m.name: i for i, m in enumerate(me.materials)}
    for e in extras:
        if e is None: continue
        rn = e.data.materials[0].name if e.data.materials else "GateStone"
        _active(e)
        for md in list(e.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
        e.data.materials.clear()
        for r in me.materials: e.data.materials.append(r)
        for p in e.data.polygons: p.material_index = slot.get(rn, 0)
    bpy.ops.object.select_all(action='DESELECT')
    for e in [o] + [x for x in extras if x is not None]: e.select_set(True)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.join()
    j = bpy.context.view_layer.objects.active
    return j



# ------------------------------------------------------------------ REGION C: salt towers, Petra facade, crater gate, ruin wall
for k, v in dict(Salt=(0.93, 0.92, 0.88), SaltRose=(0.86, 0.55, 0.52), RockRose=(0.66, 0.38, 0.30), RockPale=(0.74, 0.55, 0.40), Shade=(0.06, 0.045, 0.04), Sandstone=(0.62, 0.45, 0.30), Strata=(0.48, 0.31, 0.21), Gold=(0.78, 0.58, 0.20)).items():
    C.PALETTE.setdefault(k, v)


def salt_tower(seed, H, R, lean):
    """Chunky wind-sculpted salt tower: flared crust foot sunk into the pan, undercut waist, fluted fat shaft with bulges, thick caprock; no pad. Roles Salt / SaltRose."""
    S = 1.1; rnd = random.Random(seed); bl = []
    for i in range(7):   # crust rim and rubble around the foot
        a = i / 7 * math.tau + rnd.uniform(-0.3, 0.3)
        bl.append(blob((math.cos(a) * R * 1.35, math.sin(a) * R * 1.35, S + 0.1), (R * rnd.uniform(0.45, 0.8), R * rnd.uniform(0.45, 0.8), 0.55), sub=2, seed=seed + i, jit=0.15))
    bl.append(blob((0, 0, S + 0.4), (R * 1.45, R * 1.45, 0.9), seed=seed, jit=0.06))
    z = S + 0.4; top = S + H - 1.0; ph = [rnd.uniform(0, 6.28) for _ in range(3)]
    n = int((top - z) / 0.4)
    for i in range(n):
        u = i / max(1, n - 1)
        r = R * (1.15 - 0.28 * u + 0.28 * math.sin(u * 9 + ph[0]) * (1 - u) + 0.1 * math.sin(u * 21 + ph[1])) * (0.62 + 0.38 * smoothstep(0.0, 0.22, u))   # undercut waist near the base
        bl.append(blob((lean * u * u * H * 0.3 + 0.25 * math.sin(u * 5 + ph[2]), 0.2 * math.cos(u * 4 + ph[0]), z + 0.25), (max(r, R * 0.4) * 1.05, max(r, R * 0.4) * 0.95, 0.6), sub=2, seed=seed + 50 + i, jit=0.04))
        z += 0.4
    cx = lean * H * 0.3
    bl.append(blob((cx, 0, top + 0.5), (R * 1.35, R * 1.25, 0.95), seed=seed + 90, jit=0.1)); bl.append(blob((cx + 0.2, 0.1, top + 1.3), (R * 0.9, R * 0.85, 0.7), seed=seed + 91, jit=0.12))
    o = merged_obj("salt", bl); remesh(o, 0.15)
    erode_obj(o, seed, lump=0.35, strata=0.25, flute=0.5, crumble=0.04, period=0.8, flute_f=1.8)
    for v in o.data.vertices: v.co.z = max(v.co.z, 0.0)
    decimate(o, 7000)

    def role_fn(c, f):
        return 1 if (c.z < S + 0.5 or (int(c.z / 0.55 + 4 * mn.noise(Vector((c.x * .3, c.y * .3, 1.0 + seed)))) % 9 == 0)) else 0
    me = finish_rock(o, seed, "salt", role_fn=role_fn)
    for r in ("Salt", "SaltRose"): me.materials.append(C.mat(r))
    return o


def petra_facade():
    """Rock-cut Petra facade, ~50 w x 36 h cliff (front toward -Y): strata cliff carved with a deep bay; inside, a 6-column portico with entablature, three doorways (dark, cut into the rock),
    an upper tholos with conical roof flanked by broken pediments. Architecture and cliff are ONE voxel-remeshed volume, then weathered, so columns/doorways read as carved rock."""
    S = 0.0; rnd = random.Random(5); y0 = -3.4
    cliff = [cube((0, 3.0, 17.0), (50, 18, 36))]
    for sx in (-1, 1):
        cliff.append(blob((sx * 22, -1.0, 10.0), (7.0, 8.0, 10.0), seed=sx + 3, jit=0.08)); cliff.append(blob((sx * 9, 4.0, 34.0), (11.0, 7.0, 4.0), seed=sx + 9, jit=0.08))
    cliff.append(cube((0, -9.0, 0.6), (40, 12, 1.2)))
    tr = random.Random(41)   # HOODOO: talus apron (fallen rubble mounds along the forecourt edge and both flanks) so the 50 m block grades into the ground instead of standing on it
    for i in range(9): cliff.append(blob((-20 + i * 5.0 + tr.uniform(-1, 1), -14.0 + tr.uniform(-1.0, 0.8), 0.3), (tr.uniform(3.6, 5.2), tr.uniform(2.4, 3.4), tr.uniform(1.0, 1.7)), seed=60 + i, jit=0.18))
    for sx in (-1, 1):
        for j in range(4): cliff.append(blob((sx * (25.5 + tr.uniform(-0.8, 0.8)), -2.0 + j * 5.0, 0.8), (tr.uniform(3.0, 4.0), tr.uniform(3.0, 4.2), tr.uniform(1.8, 2.8)), seed=80 + j + sx, jit=0.18))
    o = merged_obj("facade", cliff); remesh(o, 0.4)
    bay = merged_obj("bay", [cube((0, -10.0, 15.5), (25.0, 19.0, 31.0))]); boolean(o, bay); bpy.data.objects.remove(bay)   # deep bay: back wall at y ~ -0.5
    parts = [o]
    arch = []
    for i in range(6):
        x = -9.0 + i * 3.6
        arch += [cylinder_bm((x, y0, 6.8), 0.95, 11.0, 20), cube((x, y0, 12.6), (2.5, 2.5, 0.9)), cube((x, y0, 1.5), (2.4, 2.4, 0.7))]
    arch += [cube((0, y0, 13.7), (22.5, 2.6, 1.6)), cube((0, y0 - 0.1, 15.1), (22.8, 2.8, 1.3)), cube((0, y0 - 0.3, 16.2), (23.6, 3.4, 0.9)), cube((0, y0 - 0.4, 17.0), (24.0, 3.8, 0.7))]
    for i in range(5): arch.append(cube((0, y0 - 2.8 - i * 0.9, 0.35 + 0.35 * (4 - i)), (13.0 + 2 * i, 1.0, 0.7 + 0.7 * (4 - i))))
    for s in (-1, 1):
        arch.append(cube((s * 10.0, y0 + 0.3, 17.9), (7.0, 2.6, 1.0)))
        for j in range(3): arch.append(cylinder_bm((s * (8.0 + j * 2.5), y0 + 0.4, 20.4), 0.6, 4.4, 16))
        for j in range(4): arch.append(cube((s * (7.0 + j * 1.5), y0 + 0.2, 18.8 + j * (0.8 if s < 0 else 0.35)), (2.0, 2.4, 0.7 - 0.1 * j), rot=(0, -0.35 * s, 0)))
    arch.append(cylinder_bm((0, y0 + 0.3, 18.2), 5.0, 1.0, 32))
    for j in range(8):
        a = j / 8 * math.tau
        arch.append(cylinder_bm((math.cos(a) * 3.9, y0 + 0.3 + math.sin(a) * 2.2, 21.6), 0.5, 6.0, 14))
    arch.append(cylinder_bm((0, y0 + 0.3, 24.9), 4.6, 0.9, 32))
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=32, radius1=4.4, radius2=0.35, depth=5.0); bmesh.ops.translate(bm, vec=(0, y0 + 0.3, 27.8), verts=bm.verts); arch.append(bm)
    arch.append(cylinder_bm((0, y0 + 0.3, 31.0), 0.55, 1.4, 12))
    for i in range(16): arch.append(blob((rnd.uniform(-17, 17), rnd.uniform(-14, -8), 0.6), (rnd.uniform(0.8, 2.2),) * 3, seed=i, jit=0.25, sub=2))
    a = merged_obj("arch", arch); remesh(a, 0.2)
    # union: join rock + architecture and remesh again so everything is one weathered volume
    _active(o); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); a.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.join()
    remesh(o, 0.2)
    doors = [(0, 5.2, 4.2, 8.6), (-7.2, 4.0, 2.6, 6.0), (7.2, 4.0, 2.6, 6.0)]
    for dx, dz, dw, dh in doors:
        cutd = merged_obj("door", [cube((dx, 3.0, dz), (dw, 8.0, dh))]); boolean(o, cutd); bpy.data.objects.remove(cutd)
    def prot(p):   # architecture is carved sharp; the cliff face and talus weather heavily
        inarch = abs(p.x) < 13.5 and p.y > -9.0 and p.y < 0.2 and p.z < 33.0
        return 0.12 if inarch else 1.0
    erode_obj(o, 5, lump=0.9, strata=0.8, flute=0.9, crumble=0.05, period=1.9, weight=prot)
    for v in o.data.vertices: v.co.z = max(v.co.z, 0.0)
    decimate(o, 60000)

    def role_fn(c, f):
        inarch = abs(c.x) < 13.2 and -9.5 < c.y < 0.2 and c.z < 33.0
        indoor = c.y > -0.3 and c.y < 8.5 and any(abs(c.x - dx) < dw * 0.5 + 0.2 and dz - dh * 0.5 - 0.2 < c.z < dz + dh * 0.5 + 0.2 for dx, dz, dw, dh in doors)
        if indoor: return 3
        if inarch and (c.z < 33.0): return 4 if c.y > -0.9 else 5
        kk = int(math.floor(c.z / 0.7 + 1.3 * mn.noise(Vector((c.x * 0.05, c.y * 0.05, c.z * 0.12)) + Vector((70, 40, 20)))))
        return [0, 0, 1, 0, 2, 0, 0, 1, 2, 0][kk % 10]
    me = finish_rock(o, 5, "facade", role_fn=role_fn)
    for r in ROLES: me.materials.append(C.mat(r))
    me.materials.append(C.mat("Shade")); me.materials.append(C.mat("GateStone")); me.materials.append(C.mat("Sandstone"))
    return o


def cylinder_bm(c, r, depth, seg):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=depth); bmesh.ops.translate(bm, vec=c, verts=bm.verts); return bm


def ashlar(bms, cx, cy, z, w, h, d, rnd, rot=0.0):
    """One dressed stone: a cube with its corners rounded by pulling vertices toward a superellipsoid (kept as bmesh data, unioned later)."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0); bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=2, use_grid_fill=True)
    for v in bm.verts:
        px, py, pz = v.co.x * 2, v.co.y * 2, v.co.z * 2; k = (abs(px) ** 6 + abs(py) ** 6 + abs(pz) ** 6) ** (1 / 6) or 1.0
        v.co = Vector((px / k * 0.5 * (abs(px) ** 0 if False else 1) * 1.0, py / k * 0.5, pz / k * 0.5)) * 1.0
        v.co = Vector((v.co.x * w * 1.04 + rnd.uniform(-0.015, 0.015), v.co.y * d + rnd.uniform(-0.02, 0.02), v.co.z * h * 1.04))
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Euler((0, rot, 0)).to_matrix(), verts=bm.verts); bmesh.ops.translate(bm, vec=(cx, cy, z + h * 0.5), verts=bm.verts)
    bms.append(bm)


def crater_gate():
    """Delivery gate, 15.6 m wide: two battered ashlar pillars on a stepped plinth, a coursed lintel of voussoir-style blocks with a carved panel, crenellated cap. Joints are real grooves
    (blocks unioned with a recessed core), weathered by a crumble pass; chipped corners and a leaning broken merlon. Faces +Y (travel); span 11.6 m."""
    rnd = random.Random(12); bm = []; core = []
    for sg in (-1, 1):
        x = sg * 6.8
        core.append(cube((x, 0, 3.3), (1.7, 1.7, 6.6)))
        for k, (w, d, h) in enumerate([(3.4, 3.4, 0.45), (3.0, 3.0, 0.5)]):
            ashlar(bm, x, 0, 0.0 if k == 0 else 0.45, w, h, d, rnd)
        z = 0.95; row = 0
        while z < 6.5:
            h = rnd.choice((0.55, 0.62, 0.7)); w = 2.1 - 0.012 * z * 3; cols = 2 if row % 2 == 0 else 3
            for c in range(cols):
                bw = w / cols * (1.0 if cols == 2 else 1.0)
                ashlar(bm, x + (c - (cols - 1) / 2) * bw + (0.0), 0, z, bw - 0.1, h - 0.08, 2.0 - 0.01 * z * 5 + (0.15 if c == 1 else 0), rnd)
            z += h; row += 1
        ashlar(bm, x, 0, 6.5, 2.7, 0.45, 2.7, rnd)
    core.append(cube((0, 0, 6.35), (13.4, 1.5, 0.7)))
    n = 11
    for i in range(n):   # lintel: dressed blocks, central key
        x = -7.4 + 14.8 * (i + 0.5) / n
        ashlar(bm, x, 0, 5.9, 14.8 / n - 0.1, 1.2 if i not in (n // 2,) else 1.45, 2.0, rnd)
    ashlar(bm, 0, 0, 7.1, 16.8, 0.45, 2.3, rnd)
    for i in range(6):
        if i == 3: ashlar(bm, -6.5 + i * 2.6, 0.3, 7.55, 1.4, 0.9, 1.6, rnd, rot=0.25); continue
        ashlar(bm, -6.5 + i * 2.6, 0, 7.55, 1.5, 1.0 - 0.2 * (i % 2), 1.7, rnd)
    for i in range(7):   # VEGIN: the fallen rubble was seven smooth 0.4-0.8 m blobs (potatoes at ext_city_gate); now dressed blocks that fell: tilted, chipped by the crumble pass, kept out of the driving lane (|x| >= 4.4)
        sg = -1 if i % 2 == 0 else 1
        ashlar(bm, sg * rnd.uniform(4.4, 9.2), rnd.uniform(-3, 3), 0.0, rnd.uniform(1.0, 1.9), rnd.uniform(0.55, 1.0), rnd.uniform(0.9, 1.5), rnd, rot=rnd.uniform(-0.45, 0.45))
    o = merged_obj("gate", bm + core); remesh(o, 0.09)
    erode_obj(o, 12, lump=0.05, strata=0.0, flute=0.0, crumble=0.09)
    decimate(o, 26000)
    def role_fn(c, f): return [0, 1, 0, 0, 2, 0, 0][int((c.z * 1.7 + c.x * 0.3)) % 7] if c.z < 7 else 1
    me = finish_rock(o, 12, "gate", role_fn=role_fn)
    for r in ("GateStone", "Sandstone", "Strata"): me.materials.append(C.mat(r))
    return o


def ruin_wall():
    """Tall ruined sandstone house wall, 18 m long, up to 12 m high, 2.4 m thick: irregular coursed ashlar and rubble with recessed joints, two arched openings, jagged skyline, stub roof beams,
    buttress, fallen blocks. Weathered (crumble pass) so edges are not straight."""
    rnd = random.Random(21); bm = [cube((0, 0, 2.5), (18.0, 1.6, 5.0))]
    H = lambda x: 12.0 - 8.0 * max(0.0, abs(x) / 9.0) ** 1.7 + rnd.uniform(-1.2, 1.2) * (abs(x) / 9.0)
    wins = [(-4.2, 3.5, 6.5, 1.5), (3.8, 3.8, 7.2, 1.7)]
    core = []
    x = -9.0
    while x < 9.0:
        bw = min(rnd.uniform(1.0, 2.1), 9.0 - x); cx = x + bw / 2; zt = max(2.0, H(cx)); z = 0.0
        if zt > 5.0: core.append(cube((cx, 0, zt * 0.5), (bw - 0.05, 1.4, zt)))
        while z < zt:
            bh = rnd.choice((0.55, 0.7, 0.85, 1.0)); bh = min(bh, zt - z + 0.2)
            skip = any(abs(cx - wx) < ww * (1.0 if z + bh / 2 < wz1 - 1.3 else max(0.0, 1.0 - (z + bh / 2 - (wz1 - 1.3)) / 1.3) ** 0.5) and wz0 < z + bh / 2 < wz1 for wx, wz0, wz1, ww in wins)
            if not skip: ashlar(bm, cx, rnd.uniform(-0.12, 0.12), z, bw - 0.1, bh - 0.08, 2.3 + rnd.uniform(-0.2, 0.15), rnd, rot=rnd.uniform(-0.02, 0.02))
            z += bh
        x += bw
    for k in range(5):   # stub roof beams
        bmb = bmesh.new(); bmesh.ops.create_cube(bmb, size=1.0); bmesh.ops.scale(bmb, vec=(0.32, 2.2, 0.3), verts=bmb.verts); bmesh.ops.translate(bmb, vec=(-7.0 + k * 3.4, -1.9, 5.3 + 0.1 * (k % 2)), verts=bmb.verts); bm.append(bmb)
    ashlar(bm, -8.0, 1.8, 0.0, 2.0, 6.0, 2.4, rnd)
    for i in range(9): ashlar(bm, rnd.uniform(-9, 9), rnd.uniform(-3.5, -1.8), 0.0, rnd.uniform(0.9, 1.8), 0.9, rnd.uniform(0.8, 1.2), rnd, rot=rnd.uniform(0, 3))
    o = merged_obj("wall", bm + core); remesh(o, 0.11)
    erode_obj(o, 21, lump=0.12, strata=0.0, flute=0.0, crumble=0.12)
    decimate(o, 30000)
    def role_fn(c, f): return 2 if (c.z > 5.2 and c.y < -1.5 and c.y > -2.3 and abs(c.z - 5.4) < 0.25 and False) else [0, 0, 1, 0, 2, 0, 0][int(c.z * 2.1 + c.x * 0.7) % 7]
    me = finish_rock(o, 21, "wall", role_fn=role_fn)
    for r in ("Sandstone", "Strata", "GateStone"): me.materials.append(C.mat(r))
    return o


# ------------------------------------------------------------------ asset tables
def _fin_asset(i): return lambda: fin(FIN_SPECS[i])
FAM = {
    "arch": ("RegionA", {"Own_RegionA_Arch_01": arch_big}),
    "fin": ("RegionA", {f"Own_RegionA_Fin_{i + 1:02d}": _fin_asset(i) for i in range(len(FIN_SPECS))}),
    "hoodoo": ("RegionA", {n: (lambda s=s: hoodoo(s)) for n, s in HOODOO_SPECS.items() if n.startswith("Own_RegionA")}),
    "hoodooB": ("Desert", {n: (lambda s=s: hoodoo(s)) for n, s in HOODOO_SPECS.items() if n.startswith("Own_Desert")}),
    "portal": ("Desert", {"Own_Desert_RailPortal_01": portal}),
    "saltC": ("RegionC", {"Own_RegionC_SaltTower_01": lambda: salt_tower(1, 10.5, 2.6, 0.12), "Own_RegionC_SaltTower_02": lambda: salt_tower(2, 7.0, 2.1, -0.08), "Own_RegionC_SaltTower_03": lambda: salt_tower(3, 4.2, 1.7, 0.1)}),
    "facadeC": ("RegionC", {"Own_RegionC_Facade_01": petra_facade, "Own_RegionC_RuinWall_01": ruin_wall}),
    "gateC": ("Desert", {"Own_Desert_Gate_01": crater_gate}),
    "butte": ("Desert", {f"Own_Desert_ButteCap_0{i + 1}": (lambda i=i: butte_cap(300 + i, (28, 34, 24)[i], (14, 17, 11)[i])) for i in range(3)}),
}


def merge_manifest(fam, names):
    mp = f"{C.root()}/Assets/_Project/Art/Own/{fam}/manifest.json"
    return mp


if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for key, (fam, assets) in FAM.items():
        if only and key not in only: continue
        mp = f"{C.root()}/Assets/_Project/Art/Own/{fam}/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
        C.run_assets(assets, fam, sheet_dir=f"{C.root()}/Logs/blender/Landmarks")
        new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
