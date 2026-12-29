"""Log jam: a tangled pile of storm-washed trunks (ridged bark with real UVs, ringed cut ends, splinters, branch stubs), a root ball and moss. ~5.5 m wide, ~1.7 m high, visual only.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_logjam.py
Roles (all renamed VC_<role> by gorge_ao.vc_roles = FragileCargo/PropVC, baked AO/moss/mud vertex colour): LogBark (bark_brown_01), EndGrain (EndGrain_D.png planar caps), WoodDark, Moss. 4 variants _01.._04. Budget: mid tier. UVs are authored here (never smart-project)."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector, Euler
import common as C
from gorge_ao import tint_obj, ensure_col, bake_ao, vc_roles

TILE = 1.4   # metres of bark per texture tile
END_ROLE = "EndGrain"   # props_riverjam sets "EndGrain": a real end-grain texture (rings, checks, bark rim) planar-mapped on every cut face
END_UV_R = 1.22        # cap UV radius in trunk radii: texture bark line (0.87 of the disc) lands on the trunk surface


def mesh_obj(name, verts, faces, uvs, roles, slots, smooth=True):
    """faces = index tuples, uvs = per-face list of (u, v), slots = per-face index into roles."""
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces)
    for r in roles: me.materials.append(C.mat(r))
    layer = me.uv_layers.new(name="UVMap")
    for p, uv, s in zip(me.polygons, uvs, slots):
        p.material_index = s; p.use_smooth = smooth and s == 0   # bark smooth (round crown), cut faces flat
        for li, t in zip(p.loop_indices, uv): layer.data[li].uv = t
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    return o


def trunk(name, rnd, loc, r, L, yaw, tilt, seg=18, rings=6):
    rot = Euler((rnd.uniform(0, 3), tilt, yaw)).to_matrix(); loc = Vector(loc)
    V, F, U, S = [], [], [], []
    ph = rnd.uniform(0, 6.28); ph2 = rnd.uniform(0, 6.28)
    ridge = [1.0 + 0.045 * math.sin(2 * math.pi * i / seg * 3 + ph) + 0.03 * math.sin(2 * math.pi * i / seg * 7 + ph2) + (0.035 if i % 2 else -0.02) + rnd.uniform(-0.02, 0.02) for i in range(seg)]
    # broken / split ends: a fibre wedge on each end juts out along the trunk (the stump of a snap), the rest is ragged
    split = {}
    for k_end in (0, rings):
        if rnd.random() < 0.7:
            a0 = rnd.randrange(seg); w = rnd.choice((2, 3, 4)); ext = rnd.uniform(0.06, 0.17) * (0.6 + r)
            for q in range(w): split[(k_end, (a0 + q) % seg)] = ext * (1.0 - abs(q - (w - 1) / 2) / (w / 2 + 0.3))
    bend = rnd.uniform(-0.09, 0.09)
    LOC = []
    def add(p): LOC.append(Vector(p)); V.append(tuple(rot @ Vector(p) + loc)); return len(V) - 1
    ends = []
    for k in range(rings + 1):
        t = k / rings; x = (t - 0.5) * L; rr = r * (1.08 - 0.18 * t) * (1 + rnd.uniform(-0.05, 0.05))
        ring = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            # ragged broken ends: the end rings step in and out along the trunk
            dx = rnd.uniform(-0.09, 0.09) if k in (0, rings) else 0.0
            if (k, i) in split: dx += split[(k, i)] * (1 if k == rings else -1)
            elif k in (1, rings - 1) and (k - 1 if k == 1 else k + 1, i) in split: dx += split[(k - 1 if k == 1 else k + 1, i)] * 0.25 * (1 if k == rings - 1 else -1)
            ring.append(((x + dx), bend * math.sin(t * math.pi) + math.cos(a) * rr * ridge[i], math.sin(a) * rr * ridge[i]))
        ends.append(ring)
    ids = [[add(p) for p in ring] for ring in ends]
    around = max(1, round(2 * math.pi * r / TILE))
    for k in range(rings):
        for i in range(seg):
            j = (i + 1) % seg
            F.append((ids[k][i], ids[k][j], ids[k + 1][j], ids[k + 1][i]))
            u0, u1 = i / seg * around, (i + 1) / seg * around; v0, v1 = k / rings * L / TILE, (k + 1) / rings * L / TILE
            U.append([(u0, v0), (u1, v0), (u1, v1), (u0, v1)]); S.append(0)
    # cut ends: a dished, ragged cap (rim ring, inner ring, off-centre pith) with the planar EndGrain texture (rings, checks, bark rim)
    for end, sx in ((0, -1), (rings, 1)):
        cx = (0 if end == 0 else 1) * L - L / 2
        ring0 = ids[end]; rr_end = max(abs(LOC[v][1]) for v in ring0) * 0.98 + 0.001
        offy, offz = rnd.uniform(-0.04, 0.04) * rr_end, rnd.uniform(-0.04, 0.04) * rr_end
        inner = []
        for i in range(seg):
            p0 = LOC[ring0[i]]; f = 0.60 * rnd.uniform(0.9, 1.1)
            inner.append(add((p0[0] + sx * rnd.uniform(-0.03, 0.05) - sx * 0.02, (p0[1]) * f + offy * 0.5, p0[2] * f + offz * 0.5)))
        c = add((cx + sx * (rnd.uniform(0.03, 0.09)) , offy, offz))
        def cuv(vs): return [(0.5 + LOC[v][1] / (2 * rr_end * 1.15), 0.5 + LOC[v][2] / (2 * rr_end * 1.15)) for v in vs]
        for i in range(seg):
            j = (i + 1) % seg
            for face in ((ring0[i], ring0[j], inner[j], inner[i]), (inner[i], inner[j], c)):
                if sx < 0: face = face[::-1]
                F.append(face); U.append(cuv(face)); S.append(1)
    o = mesh_obj(name, V, F, U, ["LogBark", END_ROLE, "WoodDark"], S)
    # splinters at one broken end and two snapped branch stubs
    for n in range(4):
        a = rnd.uniform(0, 6.28); rr = r * rnd.uniform(0.35, 0.8)
        spike(f"{name}Splinter{n}", END_ROLE, rot, loc, (L / 2 - 0.02, math.cos(a) * rr, math.sin(a) * rr), (1, 0, 0), r * 0.16, rnd.uniform(0.1, 0.28))
    for n in range(2):
        a = rnd.uniform(0.3, 2.8); x = rnd.uniform(-0.35, 0.35) * L
        d = Vector((rnd.uniform(-0.6, 0.6), math.cos(a), math.sin(a))).normalized()
        spike(f"{name}Stub{n}", "LogBark", rot, loc, (x, math.cos(a) * r * 0.8, math.sin(a) * r * 0.8), d, r * 0.3, rnd.uniform(0.25, 0.5), blunt=0.55)
    return o


def spike(name, role, rot, loc, base, axis, r, length, seg=5, blunt=0.0):
    a = Vector(axis).normalized(); s = a.orthogonal().normalized(); t = a.cross(s); base = Vector(base)
    V = [base + (s * math.cos(2 * math.pi * i / seg) + t * math.sin(2 * math.pi * i / seg)) * r for i in range(seg)]
    V += [base + a * length + (s * math.cos(2 * math.pi * i / seg) + t * math.sin(2 * math.pi * i / seg)) * r * max(blunt, 0.06) for i in range(seg)]
    V = [tuple(rot @ p + loc) for p in V]
    F, U, S = [], [], []
    for i in range(seg):
        j = (i + 1) % seg; F.append((i, j, seg + j, seg + i)); U.append([(i / seg, 0), ((i + 1) / seg, 0), ((i + 1) / seg, length / TILE), (i / seg, length / TILE)]); S.append(0)
    F.append(tuple(range(seg, 2 * seg))); S.append(1)
    U.append([(0.1 * n, 0.1 * n) for n in range(seg)] if END_ROLE == "WoodEnd" else [(0.5 + 0.12 * math.cos(2 * math.pi * n / seg), 0.5 + 0.12 * math.sin(2 * math.pi * n / seg)) for n in range(seg)])
    return mesh_obj(name, V, F, U, [role, END_ROLE], S, smooth=False)


def box_uv(o):
    me = o.data; layer = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        n = p.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            u, v = [co[i] for i in range(3) if i != ax]
            layer.data[li].uv = (u / TILE, v / TILE)


def _noise(x, y, z):
    return 0.5 + 0.5 * math.sin(x * 2.3 + math.sin(y * 1.7 + z * 2.9) * 1.8) * math.cos(y * 3.1 - z * 1.3 + math.sin(x * 4.1) * 1.2)


def wear(co, n):
    """Vertex-colour weathering: mud on the low timber, moss patches on upward faces (damp, shaded), pale sun-bleached highlights on the high edges, per-log grey variation."""
    z = co.z; w = [1.0, 1.0, 1.0]
    if n.z > 0.30:
        m = _noise(co.x * 1.1, co.y * 1.1, 0.3) * (1.0 if z < 1.0 else 0.55) * (n.z - 0.2)
        if m > 0.22:
            t = min(1.0, (m - 0.22) * 3.5)
            w = [1.0 - t * 0.62, 1.0 - t * 0.0, 1.0 - t * 0.72]
    if z < 0.30:
        t = (0.30 - z) / 0.30 * 0.75
        w = [w[0] * (1 - t * 0.35), w[1] * (1 - t * 0.48), w[2] * (1 - t * 0.55)]
    if z > 0.9 and n.z > 0.5: w = [min(1.0, c * 1.12) for c in w]
    return tuple(w)


def logjam(seed=5, layers=None, mirror=False):
    rnd = random.Random(seed)
    layers = layers or [(0.00, 4, 0.30, 4.6), (0.50, 3, 0.26, 4.0), (0.95, 3, 0.22, 3.4), (1.32, 2, 0.20, 3.0)]
    n = 0
    for z, cnt, r, L in layers:
        for k in range(cnt):
            n += 1
            loc = ((k - (cnt - 1) / 2) * 0.3 + rnd.uniform(-0.25, 0.25), (k - (cnt - 1) / 2) * 0.62 + rnd.uniform(-0.15, 0.15), z + r + 0.02)
            o = trunk(f"Log{n}", rnd, loc, r * rnd.uniform(0.92, 1.1), L * rnd.uniform(0.8, 1.1), rnd.uniform(-0.55, 0.55) + (math.pi / 2 if z > 0.4 and k % 2 else 0), rnd.uniform(-0.12, 0.2))
            tint_obj(o, rnd.uniform(0.60, 0.92))
    rb = (-1.7 if not mirror else 1.7, 0.9, 0.7)
    box_uv(C.blob("RootBall", "LogBark", rb, (0.75, 0.7, 0.65), seed=seed % 7 + 3, noise=0.28))
    for k in range(9):   # torn roots fanning out of the ball
        d = Vector((rnd.uniform(-1, -0.2) * (-1 if mirror else 1), rnd.uniform(-0.5, 1), rnd.uniform(-0.4, 1))).normalized()
        spike(f"Root{k}", "LogBark", Euler((0, 0, 0)).to_matrix(), Vector((0, 0, 0)), Vector(rb) + d * 0.5, d, 0.1, rnd.uniform(0.4, 0.8))
    box_uv(C.blob("Moss", "Moss", (0.6, -0.4, 0.5), (0.8, 0.5, 0.18), seed=seed % 5 + 8, noise=0.2))
    vc_roles()
    ensure_col([o for o in bpy.data.objects if o.type == 'MESH'])
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]; bpy.ops.object.join()
    j = bpy.context.view_layer.objects.active
    bake_ao(j, nrays=12, far=0.9, floor=0.42, noise=0.07, seed=seed, wear=wear)
    return j


if __name__ == "__main__":
    C.PALETTE.update(EndGrain=(0.74, 0.70, 0.64))
    C.run_assets({
        "Own_Prop_LogJam_01": lambda: logjam(5),
        "Own_Prop_LogJam_02": lambda: logjam(11, [(0.00, 4, 0.28, 4.4), (0.48, 4, 0.24, 3.8), (0.92, 3, 0.24, 3.2), (1.30, 2, 0.18, 2.6)], True),
        "Own_Prop_LogJam_03": lambda: logjam(23, [(0.00, 3, 0.34, 4.8), (0.58, 3, 0.26, 4.2), (1.02, 3, 0.20, 3.6), (1.36, 2, 0.22, 2.8)]),
        "Own_Prop_LogJam_04": lambda: logjam(37, [(0.00, 5, 0.26, 4.5), (0.46, 3, 0.28, 3.9), (0.94, 3, 0.20, 3.3), (1.28, 2, 0.24, 3.0)], True),
    }, "Hazard")
