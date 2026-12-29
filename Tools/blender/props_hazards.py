"""Networked physics hazard props, rebuilt in Blender (owner order: no code-built art for what the player sees). Run:
  ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_hazards.py [-- Own_Prop_Log_Physics ...]
Own_Prop_Log_Physics  Obstacles/  rolling log, 0.84 m x 6.4 m (capsule collider r 0.42, h 6.4; thin ford log = xy scale). Origin = collider centre, long axis = Unity Z.
Own_Prop_Barrel_Phys  Barrels/    orange steel drum 0.56 m dia x 0.60 m high (box collider 0.6), origin = centre.
Own_Prop_Plank_Deck   Dock/       the placeable bridge deck slab 3.8 x 0.15 x 6.0 m (PlankConfig), boards + battens + iron straps, origin = centre.
Own_Canyon_Boulder_Phys Canyon/   rockfall boulder ~1.6 m (box collider 1.4), photoscan rock roles, origin = centre.
Visual only: colliders and masses are untouched (GameSceneBuilder only swaps the Graphics child)."""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
import props_barrels as PB
from gorge_ao import ensure_col, bake_ao, vc_roles
import rockreal
from mathutils import Vector

C.PALETTE.update(DrumPaint=(0.58, 0.25, 0.09), DrumRust=(0.30, 0.15, 0.07), WoodEnd=(0.66, 0.52, 0.33), LogBark=(0.78, 0.68, 0.58), Orange=(0.86, 0.36, 0.08), White=(0.86, 0.84, 0.78),
                 BoulderRed=(0.60, 0.33, 0.22), BoulderDark=(0.45, 0.24, 0.17), BoulderPale=(0.72, 0.50, 0.36))


def mesh_obj(name, bm, roles, uv_fn=None):
    """bm faces carry material_index into `roles`."""
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for r in roles: me.materials.append(C.mat(r))
    for p in me.polygons: p.use_smooth = True
    return o


# ------------------------------------------------------------------ log
def log():
    R, L = 0.42, 6.4
    seg, rows = 24, 36
    rnd = random.Random(5)
    ph = [rnd.uniform(0, 6.28) for _ in range(6)]
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")

    def radius(t, th, y):
        edge = min(t, 1 - t) * L
        chamfer = 1 - 0.06 * max(0.0, 1 - edge / 0.12) ** 1.5
        flare = 1 + 0.16 * max(0.0, 1 - t / 0.07) ** 2 + 0.03 * max(0.0, 1 - (1 - t) / 0.05) ** 2          # buttress swell at the root
        ridges = 1 + 0.030 * math.sin(9 * th + 2.1 * math.sin(y * 0.7 + ph[0]) + ph[1]) + 0.020 * math.sin(17 * th - y * 1.3 + ph[2]) + 0.018 * math.sin(4 * th + y * 0.9 + ph[3])
        lump = 1 + 0.03 * math.sin(y * 1.9 + ph[4]) + 0.02 * math.sin(y * 4.3 + th)
        return R * (1 - 0.05 * t) * flare * chamfer * ridges * lump

    def centre(t):
        b = math.sin(t * math.pi) * L * 0.5
        return Vector((0.022 * b, 0.0, 0.016 * b))

    grid = []
    for r in range(rows + 1):
        t = r / rows; y = -L / 2 + t * L; row = []
        for s in range(seg):
            th = s / seg * math.tau; rad = radius(t, th, y); c = centre(t)
            row.append(bm.verts.new((c.x + math.cos(th) * rad, y, c.z + math.sin(th) * rad)))
        grid.append(row)
    circ = 2 * math.pi * R
    for r in range(rows):
        for s in range(seg):
            s2 = (s + 1) % seg
            f = bm.faces.new((grid[r][s], grid[r + 1][s], grid[r + 1][s2], grid[r][s2])); f.material_index = 0
            y0 = -L / 2 + r / rows * L; y1 = -L / 2 + (r + 1) / rows * L
            u0 = s / seg * circ / 1.3; u1 = (s + 1) / seg * circ / 1.3
            for l, (u, v) in zip(f.loops, ((u0, y0 / 1.3), (u0, y1 / 1.3), (u1, y1 / 1.3), (u1, y0 / 1.3))): l[uvl].uv = (u, v)
    # cut ends: dished, ringed (concentric steps) + a few radial checks, WoodEnd
    for end in (0, 1):
        t = end; y = -L / 2 + t * L; sgn = -1 if end == 0 else 1; c = centre(t)
        nr = 7; rings = []
        for k in range(nr + 1):
            fr = 1 - k / nr * 0.97; ring = []
            for s in range(seg):
                th = s / seg * math.tau; rad = radius(t, th, y) * 0.93 * fr
                ring.append(bm.verts.new((c.x + math.cos(th) * rad, y - sgn * (0.02 * (1 - fr) ** 2 + (0.004 if k % 2 else 0.0)), c.z + math.sin(th) * rad)))
            rings.append(ring)
        # bark lip joining the side ring (grid row) to the cap rim
        edge_row = grid[0] if end == 0 else grid[rows]
        rim = rings[0]
        for s in range(seg):
            s2 = (s + 1) % seg
            q = (edge_row[s], edge_row[s2], rim[s2], rim[s]) if end == 0 else (edge_row[s2], edge_row[s], rim[s], rim[s2])
            f = bm.faces.new(q); f.material_index = 0
            for l in f.loops: l[uvl].uv = (0.0, 0.0)
        for k in range(nr):
            for s in range(seg):
                s2 = (s + 1) % seg
                q = (rings[k][s], rings[k][s2], rings[k + 1][s2], rings[k + 1][s]) if end == 1 else (rings[k][s2], rings[k][s], rings[k + 1][s], rings[k + 1][s2])
                f = bm.faces.new(q); f.material_index = 1
                for l in f.loops:
                    p = l.vert.co; l[uvl].uv = (0.5 + 0.5 * (p.x - c.x) / (R * 0.95) * sgn, 0.5 + 0.5 * (p.z - c.z) / (R * 0.95))
        tip = bm.verts.new((c.x, y - sgn * 0.024, c.z)); last = rings[-1]
        for s in range(seg):
            s2 = (s + 1) % seg
            f = bm.faces.new((last[s], last[s2], tip) if end == 1 else (last[s2], last[s], tip)); f.material_index = 1
            for l in f.loops: l[uvl].uv = (0.5, 0.5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    o = mesh_obj("Log", bm, ["LogBark", "WoodEnd"])
    # branch stubs (cut short): tapered cones angled up and toward the top end, cut ends pale
    for i, (t, ang, r0, ln) in enumerate(((0.17, 0.5, 0.075, 0.2), (0.33, 3.4, 0.05, 0.14), (0.52, 2.2, 0.06, 0.17), (0.74, 5.2, 0.045, 0.12), (0.9, 1.1, 0.035, 0.1))):
        y = -L / 2 + t * L; rad = radius(t, ang, y) * 0.98; c = centre(t)
        base = Vector((c.x + math.cos(ang) * rad, y, c.z + math.sin(ang) * rad))
        out = Vector((math.cos(ang), 0.55, math.sin(ang))).normalized()
        sb = bmesh.new(); suv = sb.loops.layers.uv.new("UVMap")
        bmesh.ops.create_cone(sb, cap_ends=True, cap_tris=False, segments=7, radius1=r0 * 1.35, radius2=r0, depth=ln)
        z_axis = Vector((0, 0, 1)); q = z_axis.rotation_difference(out)
        for v in sb.verts: v.co = q @ (v.co + Vector((0, 0, ln / 2 - 0.04))) + base
        for f in sb.faces:
            f.material_index = 1 if len(f.verts) > 4 else 0; f.smooth = True
            for l in f.loops: l[suv].uv = (l.vert.co.x * 2, l.vert.co.y * 2) if f.material_index == 0 else (0.5 + (l.vert.co.x - base.x) * 4, 0.5 + (l.vert.co.z - base.z) * 4)
        tmp = bpy.data.meshes.new("stub"); sb.to_mesh(tmp); sb.free()
        so = bpy.data.objects.new("Stub", tmp); bpy.context.collection.objects.link(so)
        tmp.materials.append(C.mat("LogBark")); tmp.materials.append(C.mat("WoodEnd"))
        for p in tmp.polygons: p.use_smooth = True
    # a few moss patches on the upper side, pressed into the bark
    for i, (t, ang) in enumerate(((0.25, 1.4), (0.58, 1.9), (0.82, 1.2))):
        y = -L / 2 + t * L; rad = radius(t, ang, y); c = centre(t)
        bmesh_m = bmesh.new(); bmesh.ops.create_icosphere(bmesh_m, subdivisions=2, radius=1.0)
        for v in bmesh_m.verts: v.co = Vector((v.co.x * 0.14, v.co.y * 0.32, v.co.z * 0.035))
        rot = Vector((0, 0, 1)).rotation_difference(Vector((math.cos(ang), 0, math.sin(ang))))
        for v in bmesh_m.verts: v.co = rot @ v.co + Vector((c.x + math.cos(ang) * (rad - 0.004), y, c.z + math.sin(ang) * (rad - 0.004)))
        mm = bpy.data.meshes.new("moss"); bmesh_m.to_mesh(mm); bmesh_m.free()
        mo = bpy.data.objects.new("Moss", mm); bpy.context.collection.objects.link(mo); mm.materials.append(C.mat("Moss"))
        for p in mm.polygons: p.use_smooth = True
    return join_uv_keep()


def join_uv_keep():
    """Join every mesh (keeps each object's own UVs: unlike C.join_all this does NOT re-unwrap)."""
    bpy.ops.object.select_all(action='DESELECT')
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in meshes:
        if not o.data.uv_layers:
            o.data.uv_layers.new(name="UVMap")
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join(); j = bpy.context.view_layer.objects.active
    return j


# ------------------------------------------------------------------ barrel
def barrel():
    """200 l steel oil drum, 0.56 x 0.60 m (the 0.6 m box collider): hard rolled chimes, two raised rolling hoops, embossed lid with ridge ring, bung + vent with a chain, a vertical
    lap-weld seam, a stencilled label plate, five dents, rust at the chimes and in streaks below the hoops / lid. Paint scuffs, grime and AO baked to vertex colour."""
    H, R, seg = 0.6, 0.28, 28
    Rb = R - 0.004
    def hoop(z): return [(Rb, z - 0.024), (R + 0.012, z - 0.017), (R + 0.012, z + 0.017), (Rb, z + 0.024)]
    prof = [(R - 0.03, 0.0), (R + 0.006, 0.004), (R + 0.009, 0.014), (R + 0.006, 0.03), (Rb, 0.038)]
    prof += hoop(0.19) + hoop(0.41)
    prof += [(Rb, H - 0.038), (R + 0.006, H - 0.03), (R + 0.009, H - 0.014), (R + 0.006, H - 0.004), (R - 0.03, H),
             (R - 0.036, H - 0.022), (R - 0.11, H - 0.022), (R - 0.118, H - 0.009), (R - 0.146, H - 0.009), (R - 0.154, H - 0.022), (0.0, H - 0.022)]
    # extra rings between hoops/chimes so the dents have vertices to move
    body = PB.lathe("Body", "DrumPaint", prof, seg, cap_bottom=True, cap_top=False)
    dents = [(0.7, 0.30, 0.055, 0.016), (2.3, 0.27, 0.05, 0.012), (4.0, 0.33, 0.06, 0.018), (5.3, 0.14, 0.04, 0.010), (3.1, 0.50, 0.04, 0.012)]   # angle, z, sigma, depth
    for v in body.data.vertices:
        r = math.hypot(v.co.x, v.co.y)
        if r < 0.2 or v.co.z < 0.045 or v.co.z > H - 0.045: continue
        a = math.atan2(v.co.y, v.co.x); d = 0.0
        for (da0, dz, sg, dp) in dents:
            da = math.atan2(math.sin(a - da0), math.cos(a - da0)); d += dp * math.exp(-((da * r) ** 2 + (v.co.z - dz) ** 2) / (2 * sg ** 2))
        if d > 0: k = (r - d) / r; v.co.x *= k; v.co.y *= k
    bmx = bmesh.new(); bmx.from_mesh(body.data); bmesh.ops.remove_doubles(bmx, verts=bmx.verts, dist=1e-5)   # lid centre: one vertex, not 32 degenerate ones (clean normals for the AO bake)
    bmesh.ops.dissolve_degenerate(bmx, edges=bmx.edges, dist=1e-5); bmx.to_mesh(body.data); bmx.free(); body.data.update()
    C.cylinder("Bung1", "Dark", (0.075, 0.045, H - 0.014), 0.034, 0.024, seg=12, bevel=0)
    C.cylinder("BungRing", "Metal", (0.075, 0.045, H - 0.004), 0.040, 0.008, seg=12, bevel=0)
    C.cylinder("Bung2", "Dark", (-0.07, -0.06, H - 0.016), 0.02, 0.02, seg=8, bevel=0)
    PB.lathe("RustBot", "DrumRust", [(R + 0.003, 0.0), (R + 0.011, 0.014), (R + 0.007, 0.034)], seg, radmod=lambda i: 1.0 if (i * 7 % 11) < 6 else 0.94, cap_bottom=False, cap_top=False)
    PB.lathe("RustTop", "DrumRust", [(R + 0.007, H - 0.034), (R + 0.011, H - 0.014), (R + 0.003, H)], seg, radmod=lambda i: 1.0 if (i * 5 % 7) < 3 else 0.94, cap_bottom=False, cap_top=False)
    # vertical lap-weld seam bead (stand-off 3 mm, 2 cm wide) between the hoops
    ang = 1.9
    for (z0, z1) in ((0.05, 0.17), (0.215, 0.385), (0.435, 0.55)):
        C.box("Seam", "DrumPaint", ((R + 0.001) * math.cos(ang), (R + 0.001) * math.sin(ang), (z0 + z1) / 2), (0.007, 0.02, z1 - z0), bevel=0.0, rot=(0, 0, ang))
    # stencilled label plate: thin raised rectangle with a darker 'hazard' band, facing the camera side
    la = -0.9
    C.box("Label", "White", ((R + 0.003) * math.cos(la), (R + 0.003) * math.sin(la), 0.30), (0.004, 0.17, 0.12), bevel=0.0, rot=(0, 0, la))
    C.box("LabelBand", "Orange", ((R + 0.0055) * math.cos(la), (R + 0.0055) * math.sin(la), 0.335), (0.004, 0.15, 0.03), bevel=0.0, rot=(0, 0, la))
    C.box("LabelBar", "Dark", ((R + 0.0055) * math.cos(la), (R + 0.0055) * math.sin(la), 0.285), (0.004, 0.11, 0.012), bevel=0.0, rot=(0, 0, la))
    # rust streaks running down from the hoops and the lid edge (thin ribbons hugging the wall)
    rnd = random.Random(14)
    for q in range(9):
        a = rnd.uniform(0, 6.28); z0 = rnd.choice((0.41 - 0.022, 0.19 - 0.022, H - 0.04)); ln = rnd.uniform(0.05, 0.13); wd = rnd.uniform(0.008, 0.02)
        bm = bmesh.new(); vs = []
        for (zz, ww) in ((z0, wd), (z0 - ln * 0.5, wd * 1.3), (z0 - ln, wd * 0.4)):
            for sgn in (-1, 1):
                aa = a + sgn * ww / R; rr = R + 0.0025 if zz > 0.06 else R
                vs.append(bm.verts.new((rr * math.cos(aa), rr * math.sin(aa), zz)))
        for i in range(2): bm.faces.new((vs[i * 2], vs[i * 2 + 1], vs[i * 2 + 3], vs[i * 2 + 2]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); C.new_obj(f"Streak{q}", bm, "DrumRust", smooth=False)
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        o.location.z -= H / 2
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.transform_apply(location=True)
    vc_roles()   # materials -> VC_<role>: FragileCargo/PropVC reads the baked vertex colour (stock URP Lit ignores it; the old near-black navy paint + AO never showed)
    ensure_col([o for o in bpy.data.objects if o.type == 'MESH'])
    j = C.join_all("b")
    def wear(co, n):
        """RGB tint baked to vertex colour: grime at the foot, rust bloom at both chimes and under the lid, chipped scuffs, vertical streaky fade, a belt of mud on one side."""
        z = co.z + H / 2; r = (1.0, 1.0, 1.0)
        h = (int(math.floor(co.x * 90)) * 73856093 ^ int(math.floor(co.y * 90)) * 19349663 ^ int(math.floor(z * 90)) * 83492791) & 255
        g = 0.90 + 0.10 * h / 255.0                                            # paint grain
        if n.z > -0.3 and abs(n.z) < 0.5 and h > 232: g *= 0.62                  # chipped scuffs (darker, bare steel + primer)
        a = math.atan2(co.y, co.x)
        streak = 0.5 + 0.5 * math.sin(a * 9.0 + 1.3 * math.sin(a * 3.0))         # vertical weathering bands
        g *= 0.88 + 0.12 * streak
        rim = max(0.0, 1.0 - min(z, H - z) / 0.07)                               # rust bloom at the chimes
        if rim > 0: r = (1.0, 1.0 - 0.38 * rim, 1.0 - 0.62 * rim); g *= 1.0 - 0.18 * rim
        foot = max(0.0, 1.0 - z / 0.16)                                           # mud / grime at the foot
        if foot > 0: r = (r[0] * (1 - 0.30 * foot), r[1] * (1 - 0.40 * foot), r[2] * (1 - 0.28 * foot)); g *= 1.0 - 0.18 * foot
        if math.cos(a - 2.6) > 0.55 and z < 0.34: g *= 0.80                      # the face that dragged on the ground
        return (r[0] * g, r[1] * g, r[2] * g)
    bake_ao(j, nrays=10, far=0.3, near=0.05, floor=0.5, noise=0.03, seed=9, wear=wear)
    return j


# ------------------------------------------------------------------ plank (deck slab)
def plank():
    W, T, L = 3.8, 0.15, 6.0
    rnd = random.Random(31)
    nb = 7; bw = W / nb
    for i in range(nb):
        x = -W / 2 + bw * (i + 0.5); dz = rnd.uniform(-0.004, 0.004); ln = L - rnd.uniform(0.0, 0.05)
        C.box(f"Board{i}", "Wood", (x, rnd.uniform(-0.02, 0.02), dz), (bw - 0.012, ln, T - 0.01), bevel=0.014, rot=(0, rnd.uniform(-0.002, 0.002), 0))
    for k, y in enumerate((-2.55, 0.0, 2.55)):   # battens under the boards (the slab rests on its anchors, so these hang below the collider by 5 cm)
        C.box(f"Batten{k}", "WoodDark", (0, y, -T / 2 - 0.02), (W - 0.12, 0.16, 0.05), bevel=0.008)
    for k, y in enumerate((-2.78, 2.78)):        # iron end straps with bolt heads
        C.box(f"Strap{k}", "Metal", (0, y, T / 2 + 0.003), (W - 0.08, 0.11, 0.012), bevel=0.003)
        for i in range(nb):
            x = -W / 2 + bw * (i + 0.5)
            C.cylinder(f"Bolt{k}_{i}", "Dark", (x, y, T / 2 + 0.013), 0.026, 0.014, seg=6, bevel=0)
    # a few darker plank-edge scorches / grain notches kept to geometry: two knots and a split
    for kx, ky in ((-0.9, 0.7), (1.2, -1.4)):
        C.cylinder("Knot", "WoodDark", (kx, ky, T / 2 - 0.002), 0.07, 0.012, seg=10, bevel=0)
    return C.join_all("p")


# ------------------------------------------------------------------ boulder
def boulder():
    bm = bmesh.new()
    rockreal.boulder(bm, 207, center=(0, 0, 0), radii=(0.82, 0.8, 0.77), rot=0.6, detail=4, flat_bot=-0.9, flat_top=0.9, role_idx=(1, 0, 2))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.normal_update()
    rockreal.uv_box(bm)
    return mesh_obj("Boulder", bm, ["BoulderRed", "BoulderDark", "BoulderPale"])


def run(builders, out_for, sheet_root):
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name, fn in builders.items():
        if only and name not in only: continue
        C.reset(); o = fn(); o.name = name
        bpy.context.view_layer.update()
        r = C.report(o)
        fam = out_for[name]; d = f"{C.root()}/Assets/_Project/Art/Own/{fam}"
        C.export_fbx(f"{d}/{name}.fbx")
        mp = f"{d}/manifest.json"
        man = json.load(open(mp)) if os.path.exists(mp) else {}
        man[name] = r; json.dump(man, open(mp, "w"), indent=1)
        dist = max(r["size_m"]) * 2.0 + 0.6
        C.render_sheet(f"{sheet_root}/{name}.png", target=(0, 0, 0), dist=dist)
        print("ASSET", json.dumps(r))


if __name__ == "__main__":
    run({"Own_Prop_Log_Physics": log, "Own_Prop_Barrel_Phys": barrel, "Own_Prop_Plank_Deck": plank, "Own_Canyon_Boulder_Phys": boulder},
        {"Own_Prop_Log_Physics": "Obstacles", "Own_Prop_Barrel_Phys": "Barrels", "Own_Prop_Plank_Deck": "Dock", "Own_Canyon_Boulder_Phys": "Canyon"},
        f"{C.root()}/Logs/blender/hazards")
