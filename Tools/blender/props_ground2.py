"""Ground-cover rebuild (Own_Env_Fern_Broad/FernArch/Bush_Large/Bush_Part_02/Heliconia/CaneShrub/Rosette/Grass*): real leaf CARDS cut from scanned
CC0 Poly Haven atlases (fern_02 fronds, anthurium leaves) on visible tapered stems, plus a procedural alpha-cut grass-blade texture.
Roles: Frond, Foliage, GrassCard, Bark. Vertex colours r=AO g=0.5 b=0. Textures -> Assets/_Project/Art/Own/GroundCover/Tex_Gc*.png. Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_ground2.py [-- Name ...]"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
import numpy as np
from mathutils import Vector

OUT = f"{C.root()}/Assets/_Project/Art/Own/GroundCover"
RAW = f"{C.root()}/Assets/_RawDownloads/polyhaven"
TEX = {"Frond": f"{OUT}/Tex_GcFern.png", "Foliage": f"{OUT}/Tex_GcLeaf.png", "GrassCard": f"{OUT}/Tex_GcGrass.png"}

# (base px, tip px, half-width px) in the 1024 atlases, y from the TOP
FERN = [((170, 965), (180, 115), 80), ((392, 775), (378, 30), 75), ((618, 510), (620, 30), 62), ((815, 915), (795, 115), 68), ((585, 985), (585, 525), 62)]
LEAF = [((40, 85), (460, 170), 95), ((497, 168), (1005, 160), 130), ((622, 295), (1003, 365), 80), ((232, 352), (655, 440), 90),
        ((700, 563), (22, 650), 120), ((925, 970), (865, 432), 90), ((50, 912), (730, 900), 130)]


def _rgba(path_d, path_a):
    d = bpy.data.images.load(path_d); a = bpy.data.images.load(path_a); w, h = d.size
    D = np.array(d.pixels[:], dtype=np.float32).reshape(h, w, 4); A = np.array(a.pixels[:], dtype=np.float32).reshape(h, w, 4)
    D[..., 3] = (A[..., 0] > 0.5).astype(np.float32)
    return D


def _save(arr, path):
    h, w, _ = arr.shape; im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'STRAIGHT'
    im.pixels = arr.ravel().tolist(); im.filepath_raw = path; im.file_format = 'PNG'; im.save()


def make_textures():
    os.makedirs(OUT, exist_ok=True)
    if not os.path.exists(TEX["Frond"]): _save(_rgba(f"{RAW}/fern_02/textures/fern_02_diff_1k.jpg", f"{RAW}/fern_02/textures/fern_02_alpha_1k.png"), TEX["Frond"])
    if not os.path.exists(TEX["Foliage"]): _save(_rgba(f"{RAW}/anthurium_botany_01/textures/anthurium_botany_01_diff_1k.jpg", f"{RAW}/anthurium_botany_01/textures/anthurium_botany_01_alpha_1k.png"), TEX["Foliage"])
    if not os.path.exists(TEX["GrassCard"]): _save(grass_texture(), TEX["GrassCard"])


def grass_texture(N=512, nblades=26, seed=5):
    """Tuft of curved tapering blades with a pale midrib, dark base -> bright tip, hard alpha (cut-out)."""
    rnd = random.Random(seed); img = np.zeros((N, N, 4), np.float32); img[..., :3] = (0.2, 0.3, 0.1)
    order = sorted(range(nblades), key=lambda i: rnd.random())
    for i in order:
        x0 = N * (0.5 + rnd.uniform(-0.2, 0.2)); ang = rnd.uniform(-0.55, 0.55) + (x0 - N / 2) / N * 0.9; ln = N * rnd.uniform(0.45, 0.97); w0 = rnd.uniform(5, 10)
        curl = rnd.uniform(-0.9, 0.9) * (0.3 + abs(ang)); hue = rnd.uniform(0, 1)
        base = np.array([0.20 + .12 * hue, 0.33 + .15 * hue, 0.07 + .05 * hue]); tipc = np.array([0.50 + .15 * hue, 0.62 + .12 * hue, 0.20])
        x, y, th = x0, N - 4.0, ang
        steps = 90
        for s in range(steps):
            t = s / (steps - 1); th = ang + curl * t * t; x += math.sin(th) * ln / steps; y -= math.cos(th) * ln / steps
            w = w0 * (1 - t) ** 0.6 + 0.6
            xi0, xi1, yi0, yi1 = int(x - w - 1), int(x + w + 2), int(y - w - 1), int(y + w + 2)
            for yy in range(max(yi0, 0), min(yi1, N)):
                for xx in range(max(xi0, 0), min(xi1, N)):
                    dd = math.hypot(xx - x, yy - y)
                    if dd <= w:
                        c = base * (1 - t) + tipc * t
                        if dd < w * 0.18: c = c * 0.75 + np.array([0.45, 0.55, 0.25]) * 0.25      # pale midrib
                        else: c = c * (0.85 + 0.15 * (1 - dd / w))
                        img[N - 1 - yy, xx, :3] = c; img[N - 1 - yy, xx, 3] = 1.0
    return img


def material(role):
    m = bpy.data.materials.new(role); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    if role in TEX and os.path.exists(TEX[role]):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(TEX[role]); t.image.colorspace_settings.name = 'Non-Color'
        nt.links.new(t.outputs["Color"], b.inputs["Base Color"]); nt.links.new(t.outputs["Alpha"], b.inputs["Alpha"])
    m.diffuse_color = {"Frond": (.2, .32, .1, 1), "Foliage": (.12, .25, .1, 1), "GrassCard": (.35, .45, .15, 1), "Bark": (.3, .22, .15, 1)}.get(role, (.3, .3, .3, 1))
    if role == "Bark": b.inputs["Base Color"].default_value = m.diffuse_color
    return m


class Mesher:
    def __init__(s): s.bm = {}; s.uv = {}; s.col = {}
    def _b(s, role):
        if role not in s.bm:
            bm = bmesh.new(); s.bm[role] = bm; s.uv[role] = bm.loops.layers.uv.new("UV"); s.col[role] = bm.loops.layers.color.new("Col")
        return s.bm[role]

    def card(s, role, crop, origin, d0, L, Wmul=1.0, bend=0.8, fold=0.25, rows=4, ao0=0.55, roll=0.0, twist=0.0, sway=0.0):
        """Leaf/frond card from an atlas crop: starts at `origin` heading `d0`, curves down by `bend` rad over its length L (metres, base->tip)."""
        bm = s._b(role); uvl = s.uv[role]; col = s.col[role]
        (bx, by), (tx, ty), hw = crop; ax = Vector((tx - bx, ty - by)); Lpx = ax.length; ax /= Lpx; pp = Vector((-ax.y, ax.x))
        mpp = L / Lpx; W = hw * mpp * Wmul; up = Vector((0, 0, 1)); d = Vector(d0).normalized()
        side0 = d.cross(up)
        if side0.length < 1e-3: side0 = Vector((1, 0, 0))
        side0.normalize()
        if roll: side0 = side0 @ __import__("mathutils").Matrix.Rotation(roll, 3, d)
        pos = Vector(origin); rowsv = []
        for r in range(rows + 1):
            sdist = r / rows
            if r > 0:   # advance, rotating the heading toward -z (droop) around the side axis
                th = bend * (r - 0.5) / rows; dd = (d * math.cos(th * 0.0 + 0) )  # placeholder
            rowsv.append((pos.copy(), d.copy()))
            # integrate
            h = d.copy(); axis_side = h.cross(up); axis_side = axis_side.normalized() if axis_side.length > 1e-3 else side0
            from mathutils import Matrix
            rot = Matrix.Rotation(-(bend / rows) * (1 if True else 0), 3, axis_side)
            pos = pos + h * (L / rows); d = (rot @ h).normalized()
        grid = []
        for r, (p, dr) in enumerate(rowsv):
            sd = dr.cross(up); sd = sd.normalized() if sd.length > 1e-3 else side0
            if twist: sd = sd @ __import__("mathutils").Matrix.Rotation(twist * r / rows, 3, dr)
            nrm = sd.cross(dr).normalized()
            row = []
            for t in (-1, 0, 1):
                co = p + sd * (t * W * (1 - 0.0)) + nrm * (fold * W * abs(t))
                v = bm.verts.new(co); row.append(v)
            grid.append(row)
        for r in range(rows):
            s_a, s_b = r / rows, (r + 1) / rows
            for i in range(2):
                fv = (grid[r][i], grid[r][i + 1], grid[r + 1][i + 1], grid[r + 1][i])
                try: f = bm.faces.new(fv)
                except ValueError: continue
                f.smooth = True
                for lp, (ci, rr) in zip(f.loops, ((i, r), (i + 1, r), (i + 1, r + 1), (i, r + 1))):
                    t = ci - 1; sx = rr / rows
                    px = Vector((bx, by)) + ax * (sx * Lpx) + pp * (t * hw)
                    lp[uvl].uv = (px.x / 1024.0, 1.0 - px.y / 1024.0)
                    lp[col] = (min(1.0, ao0 + (1 - ao0) * min(1.0, sx * 1.6)), 0.5, 0.0, 1.0)

    def tube(s, pts, r0, r1, seg=5, ao=0.7):
        bm = s._b("Bark"); uvl = s.uv["Bark"]; col = s.col["Bark"]; rings = []
        n = len(pts)
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized(); ref = Vector((0, 0, 1)) if abs(t.z) < .9 else Vector((1, 0, 0))
            u = ref.cross(t).normalized(); w = t.cross(u); r = r0 + (r1 - r0) * i / (n - 1)
            rings.append([bm.verts.new(p + (u * math.cos(k / seg * 6.2832) + w * math.sin(k / seg * 6.2832)) * r) for k in range(seg)])
        for i in range(n - 1):
            for k in range(seg):
                k2 = (k + 1) % seg; f = bm.faces.new((rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k])); f.smooth = True
                for lp in f.loops: lp[uvl].uv = (0.5, 0.5); lp[col] = (ao + 0.3 * i / n, 0.5, 0.0, 1.0)
        c = bm.verts.new(pts[-1]); 
        for k in range(seg):
            f = bm.faces.new((rings[-1][(k + 1) % seg], rings[-1][k], c))
            for lp in f.loops: lp[uvl].uv = (0.5, 0.5); lp[col] = (1, .5, 0, 1)

    def finish(s, name):
        objs = []
        for role, bm in s.bm.items():
            if len(bm.faces) == 0: continue
            me = bpy.data.meshes.new(role + "_m"); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free()
            o = bpy.data.objects.new(role, me); bpy.context.collection.objects.link(o); o.data.materials.append(material(role)); objs.append(o)
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join(); j = bpy.context.view_layer.objects.active; j.name = name
        return j


def az(a, pitch):   # direction from azimuth + pitch above horizon
    return Vector((math.cos(a) * math.cos(pitch), math.sin(a) * math.cos(pitch), math.sin(pitch)))


# ---------------------------------------------------------------- species
def fern(seed, n, Lmin, Lmax, young=2, wmul=1.8):
    def f():
        rnd = random.Random(seed); m = Mesher()
        for i in range(n):
            a = i * 2.39996 + rnd.uniform(-.25, .25); ring = i / n   # inner fronds more upright
            pitch = math.radians(78 - 38 * ring + rnd.uniform(-8, 8)); L = rnd.uniform(Lmin, Lmax) * (1.0 - 0.25 * (1 - ring))
            d = rnd.randrange(len(FERN)); m.card("Frond", FERN[d], (math.cos(a) * 0.03, math.sin(a) * 0.03, 0.02), az(a, pitch), L, wmul * rnd.uniform(.9, 1.15), bend=rnd.uniform(0.7, 1.25), fold=0.22, rows=6, twist=rnd.uniform(-.25, .25))
        for i in range(young):   # stiff young fronds in the middle
            a = rnd.uniform(0, 6.28); m.card("Frond", FERN[2], (0, 0, 0.02), az(a, math.radians(80)), Lmin * 0.7, 1.0, bend=0.45, fold=0.2, rows=5)
        return m.finish("x")
    return f


def bush(seed, nstem, hgt, spread, lmin, lmax, nodes=(4, 6), wmul=1.0, leaf_pitch=(10, 55), cane=False):
    def f():
        rnd = random.Random(seed); m = Mesher()
        for s in range(nstem):
            a = s * 2.39996 + rnd.uniform(-.3, .3); lean = math.radians(rnd.uniform(12, 38)) * (spread / 0.5); h = hgt * rnd.uniform(0.6, 1.0)
            dirh = Vector((math.cos(a), math.sin(a), 0)); base = dirh * rnd.uniform(0.0, 0.12) * spread
            pts = []
            for i in range(7):
                t = i / 6; off = dirh * (math.sin(lean) * h * t * t * 1.1)   # arching outward
                pts.append(base + off + Vector((0, 0, h * t * math.cos(lean * 0.6))))
            m.tube(pts, 0.016 * hgt / 0.8 + 0.006, 0.004, seg=5)
            nn = rnd.randint(*nodes)
            for k in range(nn):
                t = 0.35 + 0.65 * (k + 1) / nn; idx = min(6, int(t * 6)); p = pts[idx].lerp(pts[min(6, idx + 1)], t * 6 - idx)
                for sgn in (1, -1) if k < nn - 1 else (1,):
                    aa = a + sgn * rnd.uniform(0.6, 1.5) + (rnd.uniform(-.3, .3) if k == nn - 1 else 0)
                    L = rnd.uniform(lmin, lmax) * (0.7 + 0.5 * t)
                    m.card("Foliage", LEAF[rnd.randrange(len(LEAF))], p, az(aa, math.radians(rnd.uniform(*leaf_pitch))), L, wmul * rnd.uniform(.9, 1.2), bend=rnd.uniform(0.5, 1.1), fold=0.28, rows=3, roll=rnd.uniform(-.3, .3), ao0=0.5 + 0.2 * t)
        return m.finish("x")
    return f


def heliconia(seed, n):
    def f():
        rnd = random.Random(seed); m = Mesher()
        for i in range(n):
            a = i * 2.39996 + rnd.uniform(-.3, .3); h = rnd.uniform(0.8, 1.4); d = rnd.uniform(0.02, 0.2); base = Vector((math.cos(a) * d, math.sin(a) * d, 0))
            lean = math.radians(rnd.uniform(8, 22)); dirh = Vector((math.cos(a), math.sin(a), 0))
            pts = [base + dirh * (math.sin(lean) * h * (j / 4) ** 2) + Vector((0, 0, h * j / 4)) for j in range(5)]
            m.tube(pts, 0.014, 0.006, seg=5)
            m.card("Foliage", LEAF[4 if i % 2 else 1], pts[-1], az(a + rnd.uniform(-.3, .3), math.radians(rnd.uniform(35, 62))), rnd.uniform(0.7, 1.05), 1.2, bend=rnd.uniform(0.6, 1.0), fold=0.32, rows=5, roll=rnd.uniform(-.2, .2))
        return m.finish("x")
    return f


def rosette(seed, n):
    def f():
        rnd = random.Random(seed); m = Mesher()
        for i in range(n):
            a = i * 2.39996 + rnd.uniform(-.1, .1); ring = i / n
            m.card("Foliage", LEAF[5] if i % 3 else LEAF[4], (0, 0, 0.03), az(a, math.radians(80 - 55 * ring)), rnd.uniform(0.5, 0.78) * (0.65 + 0.5 * ring), 0.8, bend=0.6 + 0.6 * ring, fold=0.35, rows=4)
        return m.finish("x")
    return f


def grass(seed, ncards, H, Wd, lean=0.25, bend=0.35, rows=3):
    def f():
        rnd = random.Random(seed); m = Mesher(); full = ((0, 511), (256, 0), 0)
        for i in range(ncards):
            a = i * math.pi / ncards * 1.0 + rnd.uniform(-.25, .25); h = H * rnd.uniform(.75, 1.1)
            # a card is a vertical strip: build as a leaf card whose heading is nearly vertical; side axis follows azimuth
            ox, oy = rnd.uniform(-.05, .05), rnd.uniform(-.05, .05); bm = m._b("GrassCard"); uvl = m.uv["GrassCard"]; col = m.col["GrassCard"]
            sd = Vector((math.cos(a), math.sin(a), 0)); fwd = Vector((-math.sin(a), math.cos(a), 0)); w = Wd * rnd.uniform(.85, 1.15) * 0.5; ln = lean * rnd.uniform(-1, 1); bd = bend * rnd.uniform(.4, 1)
            vs = []
            for r in range(rows + 1):
                t = r / rows; zc = h * t; off = fwd * (ln * h * t * t + bd * h * t * t * 0.5); base = Vector((ox, oy, 0))
                vs.append([bm.verts.new(base + off + Vector((0, 0, zc)) + sd * (w * x * (1 - 0.12 * t))) for x in (-1, 0, 1)])
            for r in range(rows):
                for ci in range(2):
                    f_ = bm.faces.new((vs[r][ci], vs[r][ci + 1], vs[r + 1][ci + 1], vs[r + 1][ci])); f_.smooth = True
                    for lp, (c2, rr) in zip(f_.loops, ((ci, r), (ci + 1, r), (ci + 1, r + 1), (ci, r + 1))):
                        lp[uvl].uv = (c2 / 2.0, rr / rows * 0.98); lp[col] = (0.5 + 0.5 * rr / rows, 0.5, 0.0, 1.0)
        return m.finish("x")
    return f


SPECIES = {
    "Own_Env_Fern_Broad_01": fern(21, 15, 0.6, 0.9, young=3),
    "Own_Env_Fern_Broad_02": fern(22, 12, 0.75, 1.1, young=3, wmul=2.1),
    "Own_Env_FernArch_01": fern(36, 16, 0.9, 1.3, young=4, wmul=2.0),
    "Own_Env_Bush_Large_01": bush(1, 9, 1.3, 0.4, 0.42, 0.68, nodes=(5, 7), wmul=1.25),
    "Own_Env_Bush_Large_02": bush(2, 8, 1.6, 0.35, 0.4, 0.62, nodes=(5, 7), wmul=1.25),
    "Own_Env_Bush_Part_02": bush(4, 7, 0.75, 0.45, 0.3, 0.5, nodes=(4, 6), wmul=1.2),
    "Own_Env_CaneShrub_01": bush(35, 6, 1.4, 0.8, 0.26, 0.42, nodes=(6, 8), wmul=1.0, leaf_pitch=(0, 35)),
    "Own_Env_Heliconia_01": heliconia(31, 7),
    "Own_Env_Heliconia_02": heliconia(32, 5),
    "Own_Env_Rosette_01": rosette(34, 14),
    "Own_Env_Grass_01": grass(7, 5, 0.42, 0.5),
    "Own_Env_Grass_02": grass(8, 5, 0.38, 0.55, lean=0.45, bend=0.55),
    "Own_Env_Grass_Tall_01": grass(9, 6, 1.2, 0.8, lean=0.3, bend=0.6, rows=4),
    "Own_Env_Grass_Tall_02": grass(10, 6, 1.35, 0.8, lean=0.35, bend=0.8, rows=4),
}


def preview(name, size, out):
    sc = bpy.context.scene
    try: sc.render.engine = 'BLENDER_EEVEE'
    except Exception: sc.render.engine = 'BLENDER_EEVEE_NEXT'
    sc.render.resolution_x = 560; sc.render.resolution_y = 560
    for m in bpy.data.materials:
        try: m.surface_render_method = 'DITHERED'
        except Exception: pass
    w = bpy.data.worlds.new("w2"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .7, .9, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1.2; sc.world = w
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sun.data.energy = 4; sun.rotation_euler = (math.radians(50), 0, math.radians(30)); bpy.context.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 40
    H = size[2]; d = max(size) * 1.6 + .4
    for tag, pos, tgt in (("a", (d * .75, -d * .75, H * .7), (0, 0, H * .45)), ("b", (d * 1.0, 0, H * .15), (0, 0, H * .45)), ("c", (0.01, 0.01, d * 1.3), (0, 0, 0))):
        cam.location = pos; cam.rotation_euler = (Vector(tgt) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{out}/{name}_{tag}.png"; bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(SPECIES)
    man = {}; prev = f"{C.root()}/Logs/blender/Gc2"
    for name in names:
        C.reset(); make_textures()
        o = SPECIES[name](); o.name = name; C.ground(o); r = C.report(o); man[name] = r
        fam = "Plants" if any(k in name for k in ("Bush_", "Grass")) else "Understory" if any(k in name for k in ("Heliconia", "CaneShrub", "Rosette", "FernArch")) else "GroundCover"
        p = f"{C.root()}/Assets/_Project/Art/Own/{fam}/{name}.fbx"   # same family folder as the model it replaces (OwnAssets resolves by file name; duplicates would be ambiguous)
        if os.path.exists(p): os.chmod(p, 0o644)
        os.makedirs(OUT, exist_ok=True); bpy.ops.object.select_all(action='SELECT')
        bpy.ops.export_scene.fbx(filepath=p, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                                 bake_space_transform=True, object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE', colors_type='LINEAR')
        os.makedirs(prev, exist_ok=True); preview(name, r["size_m"], prev)
        print("ASSET", json.dumps(r))
