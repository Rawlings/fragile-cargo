"""Own_Desert_Mesa_01 / _02 (same FBX names as the old stacked-lathe versions): eroded butte + long mesa ridge (lane CANYONWALL, 2026-12-15).
A superellipse-plan tower built at ~8k tris, displaced with plan noise, vertical fluting, 3-4 soft ledges, crumble, smooth vertex normals, box-projected UVs at 5 m per texture tile (world-scale,
no stretching). Colour comes from the DT_ sandstone texture; strata are only the three close RedRock tints, assigned by noise-warped thin bands.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_rockmesa.py"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from mathutils import noise as mn

for k, v in dict(RedRock=(0.55, 0.27, 0.16), RedRockDark=(0.34, 0.16, 0.10), RedRockPale=(0.74, 0.49, 0.32)).items(): C.PALETTE[k] = v
C.SMOOTH_TYPE = 'OFF'
ROLES = ["RedRock", "RedRockDark", "RedRockPale"]


def ss(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


def n3(p, s): return mn.noise(Vector((p[0] + s * 17.3, p[1] + s * 5.1, p[2] + s * 9.7)))


def tower(name, rx, ry, H, seed, ledges, plan_p=3.0, lean=(0, 0), ns=96, nz=46, top_dome=0.25):
    rnd = random.Random(seed); bm = bmesh.new(); rings = []
    zs = [-0.8 + (H + 0.8) * (j / nz) ** 0.9 for j in range(nz + 1)]
    led = [(rnd.uniform(0.28, 0.9) * H, rnd.uniform(0.12, 0.3) * rx * 0.2 + 0.05 * rx, rnd.uniform(0.5, 1.4)) for _ in range(ledges)]
    for j, z in enumerate(zs):
        flare = 1.0 + 0.30 * (1 - ss(-0.5, 3.2, z)) ** 1.5
        rec = sum(a * ss(z0 - w, z0 + w, z) for z0, a, w in led) * -1.0   # each ledge steps the cliff IN as it rises
        topr = 1.0 - 0.16 * ss(H - 0.9, H, z)
        row = []
        for s in range(ns):
            a = s / ns * math.tau; ca, sa = math.cos(a), math.sin(a)
            x = math.copysign(abs(ca) ** (2 / plan_p), ca) * rx; y = math.copysign(abs(sa) ** (2 / plan_p), sa) * ry
            pn = 1 + 0.13 * n3((ca * 1.4, sa * 1.4, z * 0.22), seed) + 0.05 * n3((ca * 3.1, sa * 3.1, z * 0.5), seed + 1)
            ridge = 1 - abs(n3((a * 2.2 * (rx / 3), 0.0, z * 0.07), seed + 2))
            flute = 0.05 * (ridge ** 3) * ss(1.0, 3.0, z)
            m = (flare * topr * pn + rec / rx * 0.8) * (1 - flute)
            t = max(0.0, z / H)
            row.append(bm.verts.new((x * m + lean[0] * t * t, y * m + lean[1] * t * t, z)))
        rings.append(row)
    for j in range(nz):
        for s in range(ns):
            s2 = (s + 1) % ns
            try: bm.faces.new((rings[j][s], rings[j][s2], rings[j + 1][s2], rings[j + 1][s]))
            except ValueError: pass
    top = rings[-1]; cen = Vector((sum(v.co.x for v in top) / ns, sum(v.co.y for v in top) / ns, H + top_dome))
    cv = bm.verts.new(cen)
    for s in range(ns):
        try: bm.faces.new((top[s], top[(s + 1) % ns], cv))
        except ValueError: pass
    bm.normal_update()
    off = Vector((seed * 3.3, seed * 1.9, seed * 0.7))
    new = {}
    for v in bm.verts:
        p = v.co; n = v.normal
        d = 0.16 * n3(p * 0.45, seed + 5) + 0.07 * n3(p * 1.3, seed + 6) + 0.025 * n3(p * 3.7, seed + 7)
        new[v.index] = n * d * (1 if p.z > -0.3 else 0.3)
    for v in bm.verts: v.co += new[v.index]
    for _ in range(2): bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.3, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.normal_update()
    uv = bm.loops.layers.uv.new("UVMap"); T = 5.0
    for f in bm.faces:
        nr = f.normal; ax = max(range(3), key=lambda i: abs(nr[i])); c0 = f.calc_center_median()
        k = int(math.floor(c0.z / 0.9 + 1.6 * n3((c0.x * 0.12, c0.y * 0.12, c0.z * 0.2), seed + 9)))
        f.material_index = [0, 0, 0, 2, 0, 0, 1, 0, 0, 2][k % 10]; f.smooth = True
        for l in f.loops:
            c = l.vert.co; l[uv].uv = (((c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y)))
            l[uv].uv = (l[uv].uv[0] / T, l[uv].uv[1] / T)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for r in ROLES: me.materials.append(C.mat(r))
    for p in me.polygons: p.use_smooth = True
    return o


def mesa_01(): return tower("mesa", 5.6, 4.2, 9.0, 7, 3, plan_p=3.4, lean=(0.5, 0.2))
def mesa_02(): return tower("mesa2", 7.0, 3.0, 5.0, 21, 2, plan_p=2.6, lean=(0.0, 0.0), ns=110, nz=34)


if __name__ == "__main__":
    out = f"{C.root()}/Assets/_Project/Art/Own/Desert"
    for name, fn in {"Own_Desert_Mesa_01": mesa_01, "Own_Desert_Mesa_02": mesa_02}.items():
        C.reset(); o = fn(); o.name = name; C.ground(o); r = C.report(o)
        C.export_fbx(f"{out}/{name}.fbx"); print("ASSET", json.dumps(r))
