"""Trailer, fragile crate and package set (replaces the code-built TrailerBodyArt / PackageArt.BuildCrate / PackageArt.BuildPackage meshes).
Run:  Blender -b --python Tools/blender/props_trailer_cargo.py [-- --only trailer|crate|package]
Writes Assets/_Project/Art/Own/Vehicles/Trailer/Own_Vehicle_Trailer.fbx, Own/Cargo/Own_Prop_FragileCrate.fbx, Own/Cargo/Own_Prop_Package.fbx (+ contact sheets in Logs/blender/trailer_cargo).
Everything is authored in UNITY space (x right, y up, z forward, metres) and swapped to Blender (x, z, y) while merging, so the numbers match the C# art they replace.
Trailer: art-root space of TrailerBodyArt (ground y = 0, deck top 0.9, headboard z +1.8, tail z -2.7, coupling z +2.65), origin NOT moved; wheels are dressed by CarBodyArt.DressChildren, not here.
Materials are named by ROLE; Unity maps them to the existing textured art materials (see OwnCargoModels.cs)."""
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C

ROOT = C.root()


class Kit:
    def __init__(self):
        C.reset()
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.roles = []

    def mi(self, role):
        if role not in self.roles: self.roles.append(role)
        return self.roles.index(role)

    # ---- merging a temp bmesh (Unity coords) into the master (Blender coords) -------------------------------------
    def _merge(self, tmp, role, uvs=None, box_uv=True, smooth=True):
        mi = self.mi(role); m = {}
        for v in tmp.verts:
            m[v] = self.bm.verts.new((v.co.x, v.co.z, v.co.y))
        tmp.normal_update()
        for f in tmp.faces:
            vs = [m[v] for v in f.verts][::-1]   # the (x,z,y) swap is a reflection: reverse the winding
            try: nf = self.bm.faces.new(vs)
            except ValueError: continue
            nf.material_index = mi; nf.smooth = smooth
            n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
            for loop, lv in zip(nf.loops, list(f.verts)[::-1]):
                if uvs is not None: loop[self.uv].uv = uvs[lv]
                else:
                    c = lv.co
                    loop[self.uv].uv = ((c.z, c.y), (c.x, c.z), (c.x, c.y))[ax]
        tmp.free()

    @staticmethod
    def _bevel(tmp, w):
        if w > 0:
            bmesh.ops.bevel(tmp, geom=list(tmp.edges), offset=w, offset_type='OFFSET', segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)

    @staticmethod
    def _xform(verts, bm, rot, center):
        if rot != (0, 0, 0):
            r = Matrix.Rotation(math.radians(rot[2]), 3, 'Z') @ Matrix.Rotation(math.radians(rot[0]), 3, 'X') @ Matrix.Rotation(math.radians(rot[1]), 3, 'Y')
            bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=r, verts=verts)
        bmesh.ops.translate(bm, vec=center, verts=verts)

    # ---- primitives (Unity coords) --------------------------------------------------------------------------------
    def box(self, role, c, s, bev=0.008, rot=(0, 0, 0)):
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1.0)
        bmesh.ops.scale(t, vec=s, verts=t.verts); self._xform(t.verts, t, rot, c)
        self._bevel(t, min(bev, min(s) * 0.45)); self._merge(t, role)

    def cyl(self, role, c, r, depth, axis='y', seg=12, rot=(0, 0, 0), r2=None):
        t = bmesh.new(); bmesh.ops.create_cone(t, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=depth)
        # cone axis is Z in bmesh: bring it to the requested Unity axis
        rr = {'x': (0, math.pi / 2, 0), 'y': (-math.pi / 2, 0, 0), 'z': (0, 0, 0)}[axis]
        bmesh.ops.rotate(t, cent=(0, 0, 0), matrix=Matrix.Rotation(rr[0], 3, 'X') @ Matrix.Rotation(rr[1], 3, 'Y'), verts=t.verts)
        self._xform(t.verts, t, rot, c); self._merge(t, role)

    def blob(self, role, c, radii, seed=0, detail=1, noise=0.15):
        rnd = random.Random(seed); t = bmesh.new(); bmesh.ops.create_icosphere(t, subdivisions=detail, radius=1.0)
        for v in t.verts:
            k = 1 + rnd.uniform(-noise, noise); v.co = Vector((v.co.x * radii[0] * k, v.co.y * radii[1] * k, v.co.z * radii[2] * k)) + Vector(c)
        self._merge(t, role)

    def sweep(self, role, path, profile, closed=False, caps=True, ref=(1, 0, 0), scale=None):
        """Extrude `profile` (list of (a,b) offsets) along the Unity-space polyline `path`; `ref` orients the profile's a axis. scale = per-point multiplier."""
        t = bmesh.new(); P = [Vector(p) for p in path]; n = len(P); rings = []
        for i in range(n):
            if closed: T = (P[(i + 1) % n] - P[i - 1])
            else: T = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
            T.normalize(); R = Vector(ref)
            S = R - T * R.dot(T)
            if S.length < 1e-4: S = Vector((0, 1, 0)) - T * T.y
            S.normalize(); N = T.cross(S); k = 1.0 if scale is None else scale[i]
            rings.append([t.verts.new(P[i] + S * (a * k) + N * (b * k)) for a, b in profile])
        m = len(profile); last = n if closed else n - 1
        for i in range(last):
            A, B = rings[i], rings[(i + 1) % n]
            for j in range(m):
                try: t.faces.new((A[j], A[(j + 1) % m], B[(j + 1) % m], B[j]))
                except ValueError: pass
        if caps and not closed:
            for ring, rev in ((rings[0], True), (rings[-1], False)):
                try: t.faces.new(ring[::-1] if rev else ring)
                except ValueError: pass
        bmesh.ops.recalc_face_normals(t, faces=t.faces)
        self._merge(t, role)

    def tube(self, role, r, path, seg=8, closed=False, scale=None):
        prof = [(math.cos(a * 2 * math.pi / seg) * r, math.sin(a * 2 * math.pi / seg) * r) for a in range(seg)]
        self.sweep(role, path, prof, closed=closed, caps=True, ref=(0, 1, 0) if abs(Vector(path[1]) .y - Vector(path[0]).y) < 1e-3 else (1, 0, 0), scale=scale)

    def lathe(self, role, c, profile, seg=14, axis='y', rot=(0, 0, 0)):
        """Revolve [(radius, along-axis)] about the axis through c."""
        t = bmesh.new(); rings = []
        for rad, h in profile:
            rings.append([t.verts.new((math.cos(a * 2 * math.pi / seg) * rad, h, math.sin(a * 2 * math.pi / seg) * rad)) for a in range(seg)])
        for i in range(len(rings) - 1):
            for j in range(seg):
                a, b = rings[i], rings[i + 1]
                try: t.faces.new((a[j], b[j], b[(j + 1) % seg], a[(j + 1) % seg]))
                except ValueError: pass
        for ring in (rings[0], rings[-1]):
            try: t.faces.new(ring)
            except ValueError: pass
        bmesh.ops.recalc_face_normals(t, faces=t.faces)
        rr = {'y': (0, 0), 'x': (0, -math.pi / 2), 'z': (math.pi / 2, 0)}[axis]
        bmesh.ops.rotate(t, cent=(0, 0, 0), matrix=Matrix.Rotation(rr[1], 3, 'Z') @ Matrix.Rotation(rr[0], 3, 'X'), verts=t.verts)
        self._xform(t.verts, t, rot, c); self._merge(t, role)

    def quad(self, role, c, normal, up, w, h):
        """Label quad facing `normal`, upright along `up`, UV 0..1."""
        n = Vector(normal).normalized(); u = Vector(up).normalized()
        right = n.cross(u).normalized()            # Unity (left-handed) viewer's right looking against n; same number as C# Cross(up, -n)
        hr, hu = right * w / 2, u * h / 2; c = Vector(c)
        t = bmesh.new(); vs = [t.verts.new(c - hr - hu), t.verts.new(c - hr + hu), t.verts.new(c + hr + hu), t.verts.new(c + hr - hu)]
        t.faces.new(vs); t.faces.ensure_lookup_table(); t.normal_update()
        if t.faces[0].normal.dot(n) < 0: bmesh.ops.reverse_faces(t, faces=t.faces)
        uvs = {vs[0]: (0, 0), vs[1]: (0, 1), vs[2]: (1, 1), vs[3]: (1, 0)}
        self._merge(t, role, uvs=uvs)

    # ---- finish ---------------------------------------------------------------------------------------------------
    def finish(self, name, sharp_deg=38):
        bm = self.bm
        bm.normal_update()
        lim = math.radians(sharp_deg)
        for e in bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0) > lim: e.smooth = False
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
        for role in self.roles: me.materials.append(C.mat(role, PAL.get(role), 0.6, 0.0))
        for p in me.polygons: p.use_smooth = True
        return o


PAL = dict(Paint=(0.12, 0.30, 0.27), Planks=(0.45, 0.32, 0.20), Boards=(0.40, 0.28, 0.18), Steel=(0.30, 0.31, 0.33), Dark=(0.035, 0.035, 0.04), Rubber=(0.07, 0.07, 0.075),
           Chrome=(0.86, 0.88, 0.92), Canvas=(0.58, 0.50, 0.34), Mud=(0.30, 0.24, 0.19), TailLamp=(0.9, 0.05, 0.04), Amber=(1.0, 0.55, 0.05), Rust=(0.40, 0.19, 0.08),
           Jerry=(0.34, 0.40, 0.20), Plate=(0.85, 0.82, 0.70), Ply=(0.85, 0.83, 0.78), Batten=(0.80, 0.09, 0.06), Cap=(0.85, 0.10, 0.07), Strap=(0.86, 0.50, 0.22),
           LabelFragile=(0.85, 0.08, 0.06), LabelUp=(0.12, 0.12, 0.14), Rope=(0.62, 0.50, 0.32), LabelPkg=(0.96, 0.92, 0.78), Band=(0.96, 0.92, 0.78), Post=(0.2, 0.12, 0.05),
           Tag=(0.8, 0.7, 0.45))


def hash01(a, b, c):
    h = (a * 374761393 + b * 668265263 + c * 2246822519) & 0xffffffff
    h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff
    return ((h ^ (h >> 16)) & 0xffff) / 65535.0


def rrect_path(cx, cy, z, hw, hh, rad, n=3):
    pts = []
    for (qx, qy, a0) in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            pts.append((cx + qx * (hw - rad) + math.cos(a) * rad, cy + qy * (hh - rad) + math.sin(a) * rad, z))
    pts.append(pts[0]); return pts


# ===================================================================================================================
def build_trailer():
    k = Kit()
    K = 1.25; r = 0.35 / K; track = 0.8 / K; axle = 1.0 / K     # physics wheel radius / half track / axle offset in art metres
    SideH = 0.55; deckTop = 0.9; hx = 1.3; hz = 1.8; tailZ = 2.7; L = hz + tailZ; zc = (hz - tailZ) * 0.5
    S = (-1, 1)
    # --- deck: dark underlay + 13 planks with nails
    k.box('Dark', (0, deckTop - 0.06, zc), (hx * 2 - 0.02, 0.03, L - 0.02), 0.002)
    nP = 13; pw = hx * 2 / nP
    cross_z = [-tailZ + 0.1 + i * (L - 0.2) / 6 for i in range(7)]
    for i in range(nP):
        h = hash01(i, 4, 311); ln = L - (0.012 if i % 3 == 1 else 0) - h * 0.01
        px = -hx + pw * (i + 0.5)
        k.box('Planks', (px, deckTop - 0.035 + (h - 0.5) * 0.004, zc), (pw - 0.012, 0.07, ln), 0.009)
        for cz in cross_z:                                    # nail heads at every cross member
            for dx in (-0.06, 0.06): k.cyl('Steel', (px + dx + (h - 0.5) * 0.02, deckTop + 0.0015, cz + (hash01(i, int(cz * 10), 7) - 0.5) * 0.02), 0.0095, 0.006, 'y', 6)
    # worn mid-deck scuff boards (darker, shallow)
    for sx in S:
        k.box('Rust', (sx * (hx - 0.02), deckTop - 0.128, zc), (0.052, 0.014, L * 0.55), 0.005)
        for az in (axle, -axle): k.box('Rust', (sx * track, r + 0.408, az + 0.19), (0.30, 0.012, 0.02), 0.004)
    # --- chassis: I-beam main beams, C-channel edges, cross members, axles, leaf springs
    for sx in S:
        bx = sx * 0.65
        k.box('Steel', (bx, deckTop - 0.115, zc), (0.012, 0.10, L - 0.06), 0.002)                                  # web
        for dy in (-0.056, 0.056): k.box('Steel', (bx, deckTop - 0.115 + dy, zc), (0.09, 0.014, L - 0.06), 0.004)   # flanges
        ex = sx * (hx - 0.02)
        k.box('Steel', (ex, deckTop - 0.09, zc), (0.012, 0.07, L), 0.002)                                           # channel web
        for dy in (-0.035, 0.035): k.box('Steel', (ex - sx * 0.019, deckTop - 0.09 + dy, zc), (0.05, 0.012, L), 0.004)
    for cz in cross_z: k.box('Steel', (0, deckTop - 0.115, cz), (hx * 2 - 0.1, 0.06, 0.07), 0.01)
    for az in (axle, -axle):
        k.tube('Steel', 0.04, [(-track, r, az), (track, r, az)], 8)
        for sx in S:
            lx = sx * (track - 0.2)
            for i, (ln, dy) in enumerate(((1.05, 0.0), (0.85, 0.022), (0.62, 0.044), (0.40, 0.066))):    # leaf spring pack riding over the axle
                k.box('Steel', (lx, r + 0.06 + dy, az), (0.07, 0.016, ln), 0.004, rot=(0, 0, 0))
            k.box('Steel', (lx, r + 0.17, az), (0.09, 0.04, 0.22), 0.01)                                           # axle seat clamp
            for dz in (-0.07, 0.07): k.cyl('Steel', (lx - 0.045, r + 0.11, az + dz), 0.009, 0.11, 'y', 6); k.cyl('Steel', (lx + 0.045, r + 0.11, az + dz), 0.009, 0.11, 'y', 6)   # U-bolts
            k.box('Steel', (lx, r + 0.40 - 0.2, az - 0.62), (0.05, 0.05, 0.06), 0.01)                                # spring hanger
    # --- mudguards: swept arc + flat top + rolled front/rear lip
    for sx in S:
        for az in (axle, -axle):
            R = r + 0.05
            path = [(sx * track, r + math.cos(math.radians(a)) * R, az + math.sin(math.radians(a)) * R) for a in range(-100, 101, 12)]
            prof = [(-0.14, 0), (0.14, 0), (0.14, 0.032), (-0.14, 0.032)]
            k.sweep('Paint', path, prof, ref=(1, 0, 0), caps=True)
            k.box('Paint', (sx * track, r + 0.42, az), (0.30, 0.035, 0.34), 0.012)
            for dz in (-1, 1):                                                                                     # rolled edge
                a = math.radians(100 * dz); p = (sx * track, r + math.cos(a) * R, az + math.sin(a) * R)
                k.cyl('Paint', p, 0.02, 0.30, 'x', 8)
    # --- side rails: stakes, pockets, bolts, 4 boards, cap rail, rings
    for i in range(7):
        z = -tailZ + 0.05 + i * (L - 0.1) / 6
        for sx in S:
            k.box('Paint', (sx * (hx + 0.015), deckTop + SideH * 0.5, z), (0.05, SideH, 0.06), 0.012)
            k.box('Steel', (sx * (hx + 0.03), deckTop - 0.02, z), (0.05, 0.11, 0.08), 0.01)                          # stake pocket
            for b in range(2): k.cyl('Steel', (sx * (hx + 0.047), deckTop + 0.09 + 0.22 * b, z), 0.011, 0.014, 'x', 6)
    for sx in S:
        for bd in range(4):
            k.box('Boards', (sx * (hx + 0.05), deckTop + 0.065 + bd * 0.13, zc), (0.03, 0.12, L - 0.1), 0.008)
        k.box('Steel', (sx * (hx + 0.03), deckTop + SideH - 0.015, zc), (0.07, 0.03, L - 0.04), 0.008)
        for rz in (-2.4, -1.2, 0.0, 1.2):
            ring = [(sx * (hx + 0.105), deckTop - 0.065 + math.cos(a * math.pi / 8) * 0.035, rz + math.sin(a * math.pi / 8) * 0.035) for a in range(16)]
            k.tube('Chrome', 0.008, ring, 5, closed=True)
            k.box('Steel', (sx * (hx + 0.07), deckTop - 0.03, rz), (0.07, 0.03, 0.04), 0.008)
    # --- headboard + braces, tail board with hinges, latches, chains
    for i in range(4): k.box('Boards', (0, deckTop + 0.08 + i * 0.125, hz - 0.04), (hx * 2 + 0.06, 0.11, 0.04), 0.008)
    for sx in S:
        k.box('Paint', (sx * (hx - 0.02), deckTop + 0.30, hz - 0.06), (0.06, 0.62, 0.07), 0.012)
        k.box('Steel', (sx * (hx - 0.16), deckTop + 0.20, hz - 0.095), (0.04, 0.34, 0.03), 0.006, rot=(0, 0, sx * 40))   # diagonal brace
    k.box('Steel', (0, deckTop + 0.60, hz - 0.06), (hx * 2, 0.04, 0.05), 0.01)
    for bd in range(4): k.box('Boards', (0, deckTop + 0.065 + bd * 0.13, -tailZ - 0.03), (hx * 2 + 0.06, 0.12, 0.03), 0.008)
    k.box('Steel', (0, deckTop + SideH - 0.015, -tailZ - 0.03), (hx * 2 + 0.08, 0.03, 0.05), 0.008)
    for sx in S:
        k.box('Steel', (sx * 0.45, deckTop + 0.15, -tailZ - 0.05), (0.05, 0.04, 0.05), 0.01)                          # latches
        k.cyl('Steel', (sx * (hx - 0.12), deckTop + 0.07, -tailZ - 0.055), 0.022, 0.07, 'x', 8)                         # hinge knuckles
        k.cyl('Steel', (sx * (hx - 0.12), deckTop + 0.43, -tailZ - 0.055), 0.022, 0.07, 'x', 8)
        k.box('Steel', (sx * (hx - 0.2), deckTop + 0.07, -tailZ - 0.05), (0.18, 0.04, 0.012), 0.004)
        k.box('Steel', (sx * (hx - 0.2), deckTop + 0.43, -tailZ - 0.05), (0.18, 0.04, 0.012), 0.004)
        # tail lamps
        k.box('Dark', (sx * 0.90, deckTop - 0.03, -tailZ - 0.08), (0.20, 0.15, 0.05), 0.02)
        k.box('TailLamp', (sx * 0.90, deckTop - 0.03, -tailZ - 0.105), (0.16, 0.11, 0.03), 0.02)
        k.tube('Chrome', 0.007, rrect_path(sx * 0.90, deckTop - 0.03, -tailZ - 0.125, 0.095, 0.07, 0.03), 5)
        k.box('Amber', (sx * (hx + 0.07), deckTop - 0.02, -tailZ + 0.2), (0.03, 0.05, 0.10), 0.01)
        k.cyl('TailLamp', (sx * 0.70, deckTop - 0.03, -tailZ - 0.1), 0.022, 0.014, 'z', 10)                             # round reflectors
        # tail-board chains
        pts = [(sx * (hx - 0.02), deckTop + 0.35, -tailZ - 0.05), (sx * (hx - 0.01), deckTop + 0.22, -tailZ - 0.15), (sx * (hx - 0.03), deckTop + 0.10, -tailZ - 0.07)]
        for j in range(5):
            f = j / 4; y = deckTop + 0.40 - f * 0.28
            k.tube('Steel', 0.006, [(sx * (hx - 0.03), y + 0.012, -tailZ - 0.07 - 0.04 * math.sin(f * 3)), (sx * (hx - 0.03) + sx * 0.012, y, -tailZ - 0.07 - 0.04 * math.sin(f * 3)), (sx * (hx - 0.03), y - 0.012, -tailZ - 0.07 - 0.04 * math.sin(f * 3))], 4)
    k.box('Dark', (0, deckTop - 0.065, -tailZ - 0.06), (0.36, 0.12, 0.01), 0.002)
    k.box('Plate', (0, deckTop - 0.065, -tailZ - 0.07), (0.30, 0.095, 0.008), 0.004)                                    # number plate
    for i in range(5): k.box('Dark', (-0.1 + i * 0.05, deckTop - 0.065, -tailZ - 0.078), (0.02, 0.05, 0.004), 0.001)
    # --- tarp roll with straps + buckles
    k.lathe('Canvas', (-0.75, deckTop + 0.17, hz - 0.30), [(0, 0), (0.15, 0), (0.16, 0.03), (0.162, 0.2), (0.16, 0.8), (0.162, 1.3), (0.16, 1.47), (0.15, 1.5), (0, 1.5)], 16, axis='x', rot=(0, 0, 0))
    for bx in (-0.5, 0.5):
        ring = [(bx, deckTop + 0.17 + math.cos(a * math.pi / 6) * 0.178, hz - 0.30 + math.sin(a * math.pi / 6) * 0.178) for a in range(12)]
        k.tube('Rubber', 0.014, ring, 5, closed=True)
        k.box('Steel', (bx, deckTop + 0.17 + 0.18, hz - 0.30), (0.05, 0.015, 0.05), 0.004)                                # buckle
    for j in range(7):                                                                                                    # roll spiral lines (end face)
        a = j * 0.9
        k.box('Canvas', (-0.75 - 0.002, deckTop + 0.17 + math.cos(a) * (0.04 + j * 0.016), hz - 0.30 + math.sin(a) * (0.04 + j * 0.016)), (0.01, 0.012, 0.012), 0.002)
    # --- A-frame drawbar, coupler, safety chains, jerrycan, jack
    hitchZ = hz + 0.85; drawY = deckTop - 0.24
    for sx in S:
        k.tube('Steel', 0.036, [(sx * 0.65, drawY, hz - 0.1), (sx * 0.06, drawY, hitchZ - 0.15)], 8)
    k.box('Steel', (0, drawY, hz + 0.2), (1.2, 0.05, 0.05), 0.01)
    k.box('Steel', (0, drawY, hitchZ - 0.08), (0.16, 0.10, 0.20), 0.03)
    k.box('Steel', (0, drawY + 0.065, hitchZ - 0.08), (0.12, 0.03, 0.10), 0.008)                                         # coupler cap
    k.box('Steel', (0.075, drawY + 0.07, hitchZ - 0.02), (0.09, 0.012, 0.012), 0.003, rot=(0, 18, 0))                    # latch lever
    k.lathe('Chrome', (0, drawY + 0.05, hitchZ - 0.02), [(0, 0), (0.04, 0), (0.04, 0.04), (0.02, 0.05), (0, 0.05)], 10)
    k.box('Jerry', (0.0, deckTop - 0.02, hz + 0.30), (0.34, 0.36, 0.14), 0.035)
    k.box('Jerry', (0.0, deckTop + 0.17, hz + 0.30), (0.17, 0.03, 0.12), 0.01)                                           # carry-handle bar
    k.cyl('Dark', (0.10, deckTop + 0.17, hz + 0.30), 0.032, 0.03, 'y', 10)                                               # spout cap
    for dy in (-0.08, 0.02): k.box('Jerry', (0, deckTop - 0.02 + dy, hz + 0.37), (0.345, 0.012, 0.012), 0.003)         # ribs
    for sx in S:
        pts = [(sx * 0.05, drawY - 0.01, hz + 0.45), (sx * 0.12, drawY - 0.10, hz + 0.58), (sx * 0.03, drawY - 0.05, hitchZ - 0.12)]
        for j in range(8):
            f = j / 7; z0 = hz + 0.45 + f * 0.30; y0 = drawY - 0.01 - 0.08 * math.sin(f * math.pi) - f * 0.04
            k.tube('Steel', 0.007, [(sx * (0.05 + 0.06 * math.sin(f * math.pi)) + (0.012 if j % 2 else 0), y0, z0 - 0.02), (sx * (0.05 + 0.06 * math.sin(f * math.pi)) - (0.012 if j % 2 else 0), y0, z0 + 0.02)], 4) if False else \
                k.tube('Steel', 0.0065, [(sx * (0.05 + 0.06 * math.sin(f * math.pi)), y0 + (0.012 if j % 2 else 0), z0 - 0.02), (sx * (0.05 + 0.06 * math.sin(f * math.pi)), y0 - (0.012 if j % 2 else 0), z0 + 0.02)], 4)
        k.box('Steel', (sx * 0.05, drawY - 0.01, hz + 0.45), (0.03, 0.03, 0.02), 0.005)
    k.tube('Steel', 0.025, [(0.35, drawY + 0.02, hz + 0.28), (0.35, drawY - 0.40, hz + 0.28)], 8)
    k.box('Steel', (0.35, drawY - 0.20, hz + 0.28), (0.06, 0.18, 0.06), 0.01)                                            # jack housing
    k.cyl('Steel', (0.39, drawY - 0.05, hz + 0.28), 0.012, 0.16, 'x', 6)                                                 # crank
    k.cyl('Dark', (0.47, drawY - 0.05, hz + 0.28), 0.018, 0.06, 'x', 8)                                                  # crank grip
    k.box('Rubber', (0.35, drawY - 0.405, hz + 0.28), (0.16, 0.03, 0.16), 0.01)                                          # foot pad
    # --- mud splatter (kept from the code art)
    for sx in S:
        k.box('Mud', (sx * (hx + 0.005), deckTop - 0.13, zc), (0.012, 0.12, L - 0.3), 0.005)
        for i in range(18):
            h1, h2, h3 = hash01(i, sx, 201), hash01(i, sx, 202), hash01(i, sx, 203)
            rr = 0.02 + 0.06 * h3 * h3
            k.blob('Mud', (sx * (track + 0.145), r + 0.15 + 0.35 * h2, (axle if h1 > 0.5 else -axle) + (h3 - 0.5) * 0.8), (0.012, rr, rr * (0.7 + h1)), i, 1, 0.2)
            k.blob('Mud', (0, deckTop - 0.065, -tailZ - 0.075), (0.05 + 0.1 * h3, rr, 0.012), i + 50, 1, 0.2)
    return k.finish("Own_Vehicle_Trailer")


# ===================================================================================================================
def build_crate():
    """The fragile crate (default 1.5 x 0.95 x 0.66 m, centred on the origin). Slatted ply sides, red corner battens, canvas ratchet straps, FRAGILE stencils."""
    k = Kit(); sx_, sy_, sz_ = 1.5, 0.95, 0.66; hx, hy, hz = sx_ / 2, sy_ / 2, sz_ / 2
    k.box('Dark', (0, 0, 0), (sx_ * 0.96, sy_ * 0.96, sz_ * 0.96), 0.01)                                              # dark core (shows in slat gaps)
    # slatted walls: horizontal slats on the 4 sides, lid planks
    n = 7; sh = (sy_ - 0.12) / n
    for i in range(n):
        y = -hy + 0.06 + sh * (i + 0.5); jit = (hash01(i, 1, 9) - 0.5) * 0.004
        for sgn in (-1, 1):
            k.box('Ply', (0, y, sgn * (hz - 0.012 + jit)), (sx_ - 0.1, sh - 0.012, 0.026), 0.007)
            k.box('Ply', (sgn * (hx - 0.012 + jit), y, 0), (0.026, sh - 0.012, sz_ - 0.1), 0.007)
    nl = 6; lw = (sz_ - 0.1) / nl
    for i in range(nl): k.box('Ply', (0, hy - 0.02, -hz + 0.05 + lw * (i + 0.5)), (sx_ - 0.1, 0.03, lw - 0.012), 0.007)
    k.box('Ply', (0, -hy + 0.02, 0), (sx_ - 0.1, 0.03, sz_ - 0.1), 0.007)
    # red frame: corner posts, top/bottom rails, diagonal braces, steel corner brackets
    for sx in (-1, 1):
        for sz in (-1, 1):
            k.box('Batten', (sx * (hx - 0.035), 0, sz * (hz - 0.035)), (0.07, sy_, 0.07), 0.012)
            for sy in (-1, 1):
                k.box('Cap', (sx * (hx - 0.03), sy * (hy - 0.02), sz * (hz - 0.03)), (0.10, 0.05, 0.10), 0.012)
                k.cyl('Steel', (sx * (hx - 0.03), sy * (hy + 0.0045), sz * (hz - 0.03)), 0.014, 0.01, 'y', 8)           # bolt head
    for sy in (-1, 1):
        for sz in (-1, 1): k.box('Batten', (0, sy * (hy - 0.025), sz * (hz - 0.02)), (sx_, 0.05, 0.05), 0.01)
        for sx in (-1, 1): k.box('Batten', (sx * (hx - 0.02), sy * (hy - 0.025), 0), (0.05, 0.05, sz_), 0.01)
    mid = [0.0, 0.0]
    dl = math.hypot(sy_ - 0.1, sz_ - 0.14); da = math.degrees(math.atan2(sy_ - 0.1, sz_ - 0.14))
    k.box('Batten', (hx + 0.003, 0, 0), (0.028, 0.045, dl), 0.008, rot=(-da, 0, 0))
    k.box('Batten', (-hx - 0.003, 0, 0), (0.028, 0.045, dl), 0.008, rot=(da, 0, 0))
    # nail rows along the slats
    for i in range(n):
        y = -hy + 0.06 + sh * (i + 0.5)
        for sgn in (-1, 1):
            for dx in (-0.55, -0.2, 0.2, 0.55): k.cyl('Steel', (dx, y, sgn * (hz + 0.003)), 0.0075, 0.007, 'z', 6)
    # canvas ratchet straps: lid + down all four sides, with buckle & tail
    for z in (-0.18, 0.18):
        k.box('Strap', (0, hy + 0.012, z), (sx_ + 0.03, 0.014, 0.075), 0.004)
        for sx in (-1, 1):
            k.box('Strap', (sx * (hx + 0.012), 0, z), (0.014, sy_ + 0.03, 0.075), 0.004)
            k.box('Steel', (sx * (hx + 0.026), -0.04, z), (0.03, 0.10, 0.085), 0.008)                                   # ratchet body
            k.box('Steel', (sx * (hx + 0.045), -0.01, z), (0.014, 0.075, 0.02), 0.004, rot=(0, 0, sx * 14))              # ratchet lever
            for dy in (-0.02, 0.0, 0.02): k.cyl('Steel', (sx * (hx + 0.043), -0.04 + dy, z), 0.006, 0.09, 'z', 6)       # rachet teeth/rollers
            k.box('Strap', (sx * (hx + 0.02), -0.19, z + 0.035), (0.012, 0.15, 0.06), 0.004, rot=(0, 0, 0))             # loose tail
            k.box('Steel', (sx * (hx + 0.02), -hy + 0.04, z), (0.026, 0.05, 0.08), 0.008)                              # hook ring plate
    for sx in (-0.55, 0.55):
        k.box('Strap', (sx, 0, hz + 0.012), (0.075, sy_ + 0.03, 0.014), 0.004)
        k.box('Strap', (sx, 0, -hz - 0.012), (0.075, sy_ + 0.03, 0.014), 0.004)
        k.box('Strap', (sx, hy + 0.012, 0), (0.075, 0.014, sz_ + 0.03), 0.004)
        k.box('Steel', (sx, hy + 0.026, 0.2), (0.085, 0.03, 0.09), 0.008)
    # rope handles on the short ends
    for sx in (-1, 1):
        path = [(sx * (hx + 0.002), -0.05 + 0.1 * math.sin(a * math.pi / 8) * 0 + math.cos(a * math.pi / 7) * 0.07 * (1 if True else 1), math.sin(a * math.pi / 7) * 0.14 * -1) for a in range(8)]
        path = [(sx * (hx + 0.012 + 0.03 * math.sin(a * math.pi / 7)), 0.12, (a / 7 - 0.5) * 0.30 + 0.0) for a in range(8)]
        k.tube('Rope', 0.011, path, 6)
        for z in (-0.15, 0.15): k.cyl('Steel', (sx * (hx + 0.008), 0.12, z), 0.016, 0.014, 'x', 8)
    # stencils: FRAGILE x5, THIS UP, shipping tag
    k.quad('LabelFragile', (0, 0.04, -hz - 0.016), (0, 0, -1), (0, 1, 0), 0.78, 0.39)
    k.quad('LabelFragile', (0, 0.04, hz + 0.016), (0, 0, 1), (0, 1, 0), 0.78, 0.39)
    k.quad('LabelFragile', (hx + 0.016, 0.04, 0), (1, 0, 0), (0, 1, 0), 0.50, 0.25)
    k.quad('LabelFragile', (-hx - 0.016, 0.04, 0), (-1, 0, 0), (0, 1, 0), 0.50, 0.25)
    k.quad('LabelUp', (0, -0.22, -hz - 0.016), (0, 0, -1), (0, 1, 0), 0.22, 0.08)
    k.quad('LabelUp', (0.4, -0.22, hz + 0.016), (0, 0, 1), (0, 1, 0), 0.22, 0.08)
    k.quad('LabelPkg', (0, hy + 0.0165, 0), (0, 1, 0), (0, 0, -1), 0.98, 0.50)   # cream backing plate: the red label on the red lid vanished from the chase camera
    k.quad('LabelFragile', (0, hy + 0.019, 0), (0, 1, 0), (0, 0, -1), 0.74, 0.37)   # reads upright from the chase camera (behind the trailer)
    k.box('Tag', (0.62, -0.05, -hz - 0.02), (0.07, 0.10, 0.004), 0.002)
    k.tube('Rope', 0.003, [(0.62, 0.0, -hz - 0.02), (0.60, 0.04, -hz - 0.04), (0.55, 0.12, -hz - 0.025)], 4)
    return k.finish("Own_Prop_FragileCrate")


def build_package():
    """Hand-over package box 0.58 x 0.45 x 0.58 m centred on the origin. 'Paint'/'Post' are tinted per camp at runtime. Label faces -Z."""
    k = Kit(); sx_, sy_, sz_ = 0.58, 0.45, 0.58; hx, hy, hz = sx_ / 2, sy_ / 2, sz_ / 2
    k.box('Post', (0, 0, 0), (sx_ * 0.97, sy_ * 0.97, sz_ * 0.97), 0.012)
    n = 3; sh = (sy_ - 0.08) / n
    for i in range(n):
        y = -hy + 0.04 + sh * (i + 0.5)
        for sgn in (-1, 1):
            k.box('Paint', (0, y, sgn * (hz - 0.006)), (sx_ - 0.08, sh - 0.008, 0.018), 0.005)
            k.box('Paint', (sgn * (hx - 0.006), y, 0), (0.018, sh - 0.008, sz_ - 0.08), 0.005)
    for i in range(3): k.box('Paint', (-hz + 0.0 + 0, hy - 0.012, 0), (0.0001, 0.0001, 0.0001), 0.0) if False else None
    for i in range(4): k.box('Paint', (-hx + 0.04 + (sx_ - 0.08) / 4 * (i + 0.5), hy - 0.012, 0), ((sx_ - 0.08) / 4 - 0.008, 0.02, sz_ - 0.08), 0.005)
    for sx in (-1, 1):
        for sz in (-1, 1): k.box('Post', (sx * (hx - 0.03), 0, sz * (hz - 0.03)), (0.07, sy_ + 0.01, 0.07), 0.012)
    for sy in (-1, 1): k.box('Post', (0, sy * (hy - 0.016), 0), (sx_ + 0.01, 0.04, sz_ + 0.01), 0.01)
    for sx in (-1, 1):
        for sz in (-1, 1):
            for sy in (-1, 1): k.cyl('Steel', (sx * (hx - 0.03), sy * (hy + 0.0045), sz * (hz - 0.03)), 0.011, 0.008, 'y', 8)
    # cream bands round the middle + over the lid (both axes)
    k.box('Band', (0, 0, 0), (sx_ + 0.022, 0.11, sz_ + 0.022), 0.012)
    k.box('Band', (0, hy + 0.007, 0), (0.12, 0.016, sz_ + 0.022), 0.006)
    k.box('Band', (0, hy + 0.007, 0), (sx_ + 0.022, 0.016, 0.12), 0.006)
    # rope: two wraps with a knot and a carry loop on the lid
    for y in (-0.12, 0.12):
        ring = rrect_path(0, 0, 0, 1, 1, 0.1, 3)
        pts = []
        for a in range(0, 360, 20):
            ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
            # rounded square outline round the box at height y
            e = 0.06; px = hx + 0.014; pz = hz + 0.014
            pts.append((max(-px, min(px, ca * 99)) if False else (px * math.copysign(abs(ca) ** 0.25, ca)), y, pz * math.copysign(abs(sa) ** 0.25, sa)))
        k.tube('Rope', 0.009, pts, 6, closed=True)
    k.blob('Rope', (0.0, 0.12, -hz - 0.03), (0.03, 0.025, 0.02), 3, 1, 0.2)
    handle = [(-0.1, hy, 0.0), (-0.1, hy + 0.055, 0.0), (-0.03, hy + 0.085, 0.0), (0.03, hy + 0.085, 0.0), (0.1, hy + 0.055, 0.0), (0.1, hy, 0.0)]
    k.tube('Rope', 0.011, handle, 6)
    # label + stencil + tag
    k.quad('LabelPkg', (0, 0.0, -hz - 0.016), (0, 0, -1), (0, 1, 0), 0.30, 0.095)
    k.quad('LabelUp', (0, hy + 0.0225, -0.16), (0, 1, 0), (0, 0, 1), 0.20, 0.09)
    k.box('Tag', (0.19, -0.08, -hz - 0.016), (0.06, 0.08, 0.004), 0.002)
    return k.finish("Own_Prop_Package")


# ===================================================================================================================
def export(o, path, sheet, target, dist):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    C.SMOOTH_TYPE = 'EDGE'
    C.export_fbx(path)
    r = C.report(o); print("ASSET", r)
    C.render_sheet(sheet, res=420, target=target, dist=dist)


def main():
    only = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    want = lambda n: not only or n in only or '--only' not in only and n in only
    sel = [a for a in only if a in ('trailer', 'crate', 'package')] or ['trailer', 'crate', 'package']
    if 'trailer' in sel:
        o = build_trailer(); export(o, f"{ROOT}/Assets/_Project/Art/Own/Vehicles/Trailer/Own_Vehicle_Trailer.fbx", f"{ROOT}/Logs/blender/trailer_cargo/trailer.png", (0, -0.45, 1.0), 7.5)
    if 'crate' in sel:
        o = build_crate(); export(o, f"{ROOT}/Assets/_Project/Art/Own/Cargo/Own_Prop_FragileCrate.fbx", f"{ROOT}/Logs/blender/trailer_cargo/crate.png", (0, 0, 0), 2.8)
    if 'package' in sel:
        o = build_package(); export(o, f"{ROOT}/Assets/_Project/Art/Own/Cargo/Own_Prop_Package.fbx", f"{ROOT}/Logs/blender/trailer_cargo/package.png", (0, 0, 0), 1.3)


main()
