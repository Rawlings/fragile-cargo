"""VEG lane (2026-12-16): date palms with real curved pinnate fronds, ring-scarred tapering trunks, date bunches; two LODs.
Replaces the flat 6-segment "frond card" palms that lived in props_oasis.py. Same FBX names and material slot order as before
(PalmTrunk, PalmLeaf, [Date]) so the Unity role mapping and FragileCargo/WindFoliage (_Radial sway: weight = distance from the pivot at the
model origin, so the origin stays on the trunk base) keep working untouched. No vertex-colour or UV data is needed by the shader.

Each frond is a 3D spine (rachis ribbon) that rises then droops, carrying two rows of leaflets that V-fold upward, sweep toward the tip and
droop at the ends. Leaflets are double-sided with their own vertices (the runtime PalmLeaf material is back-face culled when the wind shader
is not swapped in).  LOD0: Palm_01 ~4.6k tris, Palm_02 ~3.4k, PalmCluster ~6.5k; LOD1 (suffix _LOD1) about a quarter of that.

Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_veg.py [-- Palm_01 ...]
Exports Assets/_Project/Art/Own/Desert/<name>[ _LOD1].fbx, merges manifest.json, writes contact sheets to Logs/blender/Desert/."""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
import props_oasis   # registers PalmLeaf / PalmTrunk / Date roles
from props_desert import B

Z = Vector((0, 0, 1))


class PB(B):
    """B without bmesh.recalc_face_normals on the leaf role (double-sided sheets would be flipped at random); leaf is flat shaded."""
    def finish(self, name):
        for role, bm in self.bm.items():
            bmesh.ops.triangulate(bm, faces=bm.faces[:])
            if role != "PalmLeaf": bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            C.new_obj(f"{name}_{role}", bm, role, smooth=role in ("PalmTrunk", "Date"))
        return C.join_all(name)


def tri2(bm, a, b, c):
    """Double-sided triangle with its own vertices per side."""
    v = [bm.verts.new(p) for p in (a, b, c)]; w = [bm.verts.new(p) for p in (a, c, b)]
    bm.faces.new(v); bm.faces.new(w)


def quad_ds(bm, a, b, c, d):
    tri2(bm, a, b, c); tri2(bm, a, c, d)


def trunk(bm, base, h, lean_v, bend, r0, r1, seed, seg, pitch):
    """Ringed trunk: base flare, taper, alternating groove/ridge scars with a staggered angular phase (diamond leaf-base scars), crown swelling."""
    rnd = random.Random(seed); n = max(6, int(round(h / pitch))); pts = []; rad = []
    for i in range(n + 1):
        t = i / n
        off = lean_v * (t * t * h) + Vector((bend * 0.5 * math.sin(t * 3.1), bend * 0.2 * t, 0))
        pts.append(base + Vector((off.x, off.y, h * t)))
        taper = r1 + (r0 - r1) * (1 - t) ** 1.3
        flare = 0.14 * math.exp(-t * h / 0.45)
        scar = 1.0 + (0.045 if i % 2 else -0.05) if i > 0 else 1.0
        crown = 1.0 + 0.30 * max(0.0, (t - 0.93) / 0.07) ** 1.5
        rad.append((taper + flare) * scar * crown * (1 + rnd.uniform(-0.012, 0.012)))
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, n)] - pts[max(i - 1, 0)]).normalized()
        ref = Vector((0, 1, 0)) if abs(d.x) > 0.9 else Vector((1, 0, 0))
        u = d.cross(ref).normalized(); v = d.cross(u).normalized(); ph = (i % 2) * math.pi / seg
        rings.append([bm.verts.new(p + (u * math.cos(s / seg * math.tau + ph) + v * math.sin(s / seg * math.tau + ph)) * rad[i] * (1 + rnd.uniform(-0.01, 0.01))) for s in range(seg)])
    for i in range(n):
        for s in range(seg):
            s2 = (s + 1) % seg
            try: bm.faces.new((rings[i][s], rings[i][s2], rings[i + 1][s2], rings[i + 1][s]))
            except ValueError: pass
    try: bm.faces.new(rings[0][::-1])
    except ValueError: pass
    top = bm.verts.new(pts[-1] + Vector((0, 0, rad[-1] * 0.5)))   # closed crown knob the frond bases emerge from
    for s in range(seg):
        try: bm.faces.new((rings[-1][s], rings[-1][(s + 1) % seg], top))
        except ValueError: pass
    return pts[-1] + Vector((0, 0, rad[-1] * 0.25)), pts


def frond(lb, base, az, L, e0, droop, pairs, lmax, lod, rnd):
    """One pinnate frond. e0 = launch elevation (rad), droop = how far the tangent sinks by the tip (rad)."""
    dh = Vector((math.cos(az), math.sin(az), 0)); side = Vector((-math.sin(az), math.cos(az), 0))
    segs = 9 if lod == 0 else 5; step = L / segs; p = base.copy(); spine = [(p.copy(), None)]
    for i in range(segs):
        s = (i + 0.5) / segs; ang = e0 - droop * s ** 1.7
        T = dh * math.cos(ang) + Z * math.sin(ang); p = p + T * step; spine.append((p.copy(), T))
    tang = [spine[min(i + 1, segs)][1] for i in range(segs + 1)]
    tang[segs] = spine[segs][1]
    def at(u):   # position + tangent at arclength fraction u
        f = u * segs; i = min(int(f), segs - 1); k = f - i
        a = spine[i][0]; b = spine[i + 1][0]; T = tang[i]
        return a * (1 - k) + b * k, T
    # rachis ribbon: wide at the base, thin at the tip, edge-on to the side vector so it reads from the side and from below
    for i in range(segs):
        w0 = 0.055 * (1 - i / segs) + 0.012; w1 = 0.055 * (1 - (i + 1) / segs) + 0.012
        a, b = spine[i][0], spine[i + 1][0]
        quad_ds(lb, a - side * w0, a + side * w0, b + side * w1, b - side * w1)
    u0 = 0.17; spacing = (1 - u0) / pairs
    for k in range(pairs):
        u = u0 + (k + 0.5) * spacing; pos, T = at(min(u, 0.995))
        N = T.cross(side).normalized(); N = N if N.z >= 0 else -N
        uu = k / max(1, pairs - 1)
        l = lmax * (0.50 + 0.50 * math.sin(math.pi * min(1.0, uu * 1.08 + 0.05))) * (1 - 0.55 * uu ** 3) * rnd.uniform(0.92, 1.08)
        wb = spacing * L * 0.50
        for sg in (-1, 1):
            va = 0.42 + 0.1 * rnd.random()                                  # V-fold: leaflets climb off the rachis plane
            o = side * sg * math.cos(va) + N * math.sin(va)
            d = (o * 0.66 + T * 0.34).normalized()
            m = pos + d * l * 0.5 + Z * l * 0.03
            tip = pos + d * l + Z * (-0.30 * l - 0.10 * l * uu)             # leaflet tips droop
            t0 = T * wb * 0.5
            if lod == 0:
                mw = 0.55; t1 = T * wb * 0.5 * mw
                tri2(lb, pos - t0, pos + t0, m + t1); tri2(lb, pos - t0, m + t1, m - t1); tri2(lb, m - t1, m + t1, tip)
            else:
                tri2(lb, pos - t0, pos + t0, tip)
    # terminal leaflets closing the tip
    tp, tT = at(0.995); N = tT.cross(side).normalized()
    N = N if N.z >= 0 else -N
    tri2(lb, tp - side * 0.04, tp + side * 0.04, tp + tT * lmax * 0.45 + Z * -0.05)


def crown(lb, c, n, seed, L, lmax, pairs, lod, inner_up=1.25):
    rnd = random.Random(seed)
    for i in range(n):
        f = i / max(1, n - 1)                       # 0 = youngest (upright) .. 1 = oldest (hangs)
        az = i * 2.39996 + rnd.uniform(-0.15, 0.15)
        e0 = math.radians(78 - 80 * f ** 0.85)      # 78 deg .. -2 deg
        droop = math.radians(35 + 60 * f) * rnd.uniform(0.9, 1.1)
        Lf = L * (0.62 + 0.38 * math.sin(min(1.0, f * 1.3 + 0.15) * math.pi * 0.5)) * rnd.uniform(0.93, 1.07)
        frond(lb, c + Vector((0, 0, 0.04 * (i % 4))), az, Lf, e0, droop, pairs, lmax * (0.8 + 0.2 * f), lod, rnd)


def bunch(db, c, az, rnd, n_dates):
    """Hanging date bunch: a curved stalk with elongated octahedron dates along it."""
    out = Vector((math.cos(az), math.sin(az), 0))
    a = c + out * 0.18 - Z * 0.05
    pts = [a, a + out * 0.22 - Z * 0.12, a + out * 0.30 - Z * 0.40, a + out * 0.26 - Z * 0.72]
    bmesh_tube(db, pts, 0.016)
    for k in range(n_dates):
        t = rnd.uniform(0.25, 1.0); j = int(t * 3); j = min(j, 2); f = t * 3 - j
        p = pts[j] * (1 - f) + pts[j + 1] * f + Vector((rnd.uniform(-0.07, 0.07), rnd.uniform(-0.07, 0.07), 0))
        r = 0.045; h = 0.085
        top = db.verts.new(p + Z * h); bot = db.verts.new(p - Z * h)
        ring = [db.verts.new(p + Vector((math.cos(q / 5 * math.tau) * r, math.sin(q / 5 * math.tau) * r, 0))) for q in range(5)]
        for q in range(5):
            db.faces.new((ring[q], ring[(q + 1) % 5], top)); db.faces.new((ring[(q + 1) % 5], ring[q], bot))


def bmesh_tube(bm, pts, r, seg=4):
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        ref = Z if abs(d.z) < 0.9 else Vector((1, 0, 0)); u = d.cross(ref).normalized(); v = d.cross(u).normalized()
        rings.append([bm.verts.new(p + (u * math.cos(s / seg * math.tau) + v * math.sin(s / seg * math.tau)) * r) for s in range(seg)])
    for i in range(len(rings) - 1):
        for s in range(seg):
            try: bm.faces.new((rings[i][s], rings[i][(s + 1) % seg], rings[i + 1][(s + 1) % seg], rings[i + 1][s]))
            except ValueError: pass


def build_palm(b, base, h, lean_az, lean, bend, seed, lod, nf, pairs, L, lmax, dates, trunk_r=(0.30, 0.17)):
    tb = b.get("PalmTrunk"); lb = b.get("PalmLeaf"); db = b.get("Date") if dates else None
    lv = Vector((math.cos(lean_az), math.sin(lean_az), 0)) * lean
    c, _ = trunk(tb, base, h, lv, bend, trunk_r[0], trunk_r[1], seed, 10 if lod == 0 else 6, 0.15 if lod == 0 else 0.45)
    crown(lb, c, nf, seed + 5, L, lmax, pairs, lod)
    if dates and lod == 0:
        rnd = random.Random(seed + 9)
        for k in range(3): bunch(db, c, k / 3 * math.tau + 0.5, rnd, 12)
    return c


def palm_a(lod):
    b = PB(); build_palm(b, Vector((0, 0, 0)), 7.0, 0.4, 0.10, 0.3, 3, lod, 14 if lod == 0 else 10, 18 if lod == 0 else 9, 3.9, 1.05, True)
    return b.finish("palm")


def palm_b(lod):
    b = PB(); build_palm(b, Vector((0, 0, 0)), 5.0, 2.8, 0.30, 0.5, 8, lod, 12 if lod == 0 else 9, 15 if lod == 0 else 7, 3.5, 0.95, False, (0.27, 0.16))
    return b.finish("palm")


def palm_cluster(lod):
    b = PB(); b.get("PalmTrunk"); b.get("PalmLeaf")
    for (ox, oy, h, lean, ang, seed) in [(0, 0, 7.4, 0.12, 0.3, 1), (1.2, 0.5, 5.2, 0.2, 2.2, 2), (-0.9, 0.9, 6.2, 0.22, 4.0, 4)]:
        build_palm(b, Vector((ox, oy, 0)), h, ang, lean, 0.1, seed, lod, 9 if lod == 0 else 7, 12 if lod == 0 else 6, 3.4, 0.9, False, (0.27, 0.16))
    return b.finish("palmcluster")


def zground(o):
    """Lower the model onto z=0 only: the origin must stay on the trunk axis (the wind shader's radial weight is measured from it)."""
    bpy.context.view_layer.update(); lo = min((o.matrix_world @ v.co).z for v in o.data.vertices)
    o.location.z -= lo; bpy.context.view_layer.update(); bpy.ops.object.transform_apply(location=True)


A = {"Own_Desert_Palm_01": palm_a, "Own_Desert_Palm_02": palm_b, "Own_Desert_PalmCluster_01": palm_cluster}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    out_dir = f"{C.root()}/Assets/_Project/Art/Own/Desert"; mp = f"{out_dir}/manifest.json"; man = json.load(open(mp)) if os.path.exists(mp) else {}
    sheets = f"{C.root()}/Logs/blender/Desert"
    for name, fn in A.items():
        if only and not any(o in name for o in only): continue
        for lod in (0, 1):
            full = name + ("_LOD1" if lod else "")
            C.reset(); o = fn(lod); o.name = full; zground(o); r = C.report(o); man[full] = r
            C.export_fbx(f"{out_dir}/{full}.fbx")
            C.render_sheet(f"{sheets}/{full}.png", target=(0, 0, r["size_m"][2] / 2.2), dist=max(r["size_m"]) * 2.2 + 0.5)
            if lod == 0: C.render_sheet(f"{sheets}/{full}_crown.png", res=420, target=(0, 0, r["size_m"][2] * 0.78), dist=8.5)
            print("ASSET", json.dumps(r))
    json.dump(man, open(mp, "w"), indent=1)
