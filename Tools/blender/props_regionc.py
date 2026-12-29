"""Own_RegionC_* set (lane REGION-C, 2026-12-15): rock-cut Petra facade, wind-sculpted salt towers, tall ruined walls, descending stairs, terrace wall, toppled colossus head + hand, ruined lighthouse tower.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_regionc.py   Exports Assets/_Project/Art/Own/RegionC/*.fbx (sheets: Logs/blender/RegionC/).
Everything front-facing looks toward -Y (like the Colossus); origins are re-centred on the ground by common.ground. Rock is displaced noise (no faceting), rock masses are subdivided."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector, Euler, noise

for role, rgb in dict(Salt=(0.93, 0.92, 0.88), SaltRose=(0.86, 0.55, 0.52), RockRose=(0.66, 0.38, 0.30), RockPale=(0.74, 0.55, 0.40), Shade=(0.10, 0.07, 0.06),
                      Sandstone=(0.62, 0.45, 0.30), Strata=(0.48, 0.31, 0.21), Gold=(0.78, 0.58, 0.20)).items():
    C.PALETTE[role] = rgb


def fbm(p, seed, oct=4):
    s, a, f = 0.0, 1.0, 1.0
    for i in range(oct):
        s += a * noise.noise(Vector((p.x * f + seed * 7.1, p.y * f - seed * 3.3, p.z * f + seed * 1.7)))
        a *= 0.5; f *= 2.1
    return s


def rockmass(name, role, center, size, cuts, amp, seed, freq=0.18, front_flat=0.0, ridge=0.0, taper=0.0):
    """Subdivided box displaced by fbm; verts on the -Y face stay flatter (front_flat 0..1) so a facade can be set into it; ridge adds vertical fluting."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=list(bm.edges), cuts=cuts, use_grid_fill=True)
    for v in bm.verts:
        zn = v.co.z + 0.5
        kt = 1.0 - taper * zn ** 1.6
        v.co = Vector((v.co.x * size[0] * kt, v.co.y * size[1] * kt, v.co.z * size[2]))
        p = v.co * freq
        d = fbm(p, seed) * amp + (abs(noise.noise(Vector((v.co.x * 0.9, 0, seed)))) * ridge * (v.co.z / size[2] + 0.5) if ridge else 0)
        n = Vector((v.co.x / size[0], v.co.y / size[1], v.co.z / size[2])); n.normalize()
        k = 1.0 - front_flat * max(0.0, -v.co.y / (size[1] * 0.5)) ** 3 if front_flat else 1.0
        v.co += n * d * k
    bmesh.ops.translate(bm, vec=center, verts=bm.verts); bm.normal_update()
    return C.new_obj(name, bm, role, smooth=True)


def facade():
    """Rock-cut temple facade (Petra 'Treasury' idea), ~34 w x 36 h x 16 d: cliff block, two-storey front with 6 columns, entablature, centred tholos with conical roof flanked by broken pediments, dark doorway + niches, big stepped plinth and a forecourt."""
    rnd = random.Random(5)
    rockmass("cliff", "RockRose", (0, 3.0, 17.0), (50, 18, 36), 28, 2.6, 3, freq=0.1, front_flat=0.97, ridge=2.2, taper=0.33)
    rockmass("cliffTop", "RockPale", (-2, 4.0, 33.5), (30, 12, 6), 16, 1.8, 8, freq=0.2, front_flat=0.5)
    # forecourt + steps
    rockmass("court", "RockPale", (0, -9.0, 0.5), (38, 12, 1.4), 12, 0.25, 11)
    for i in range(5):
        C.box(f"step{i}", "Sandstone", (0, -5.2 - i * 0.9 + 4.0, 0.8 + (4 - i) * 0.0 + 0.0), (13.0 + 2 * i, 0.9, 0.5 + 0.5 * (5 - i)), bevel=0.06)
    y0 = -4.6
    # lower order: 6 columns, entablature
    for i in range(6):
        x = -9.0 + i * 3.6
        C.cylinder(f"col{i}", "Sandstone", (x, y0, 6.8), 0.95, 11.0, seg=18, bevel=0.05)
        C.box(f"cap{i}", "Sandstone", (x, y0, 12.6), (2.5, 2.5, 0.9), bevel=0.08)
        C.box(f"base{i}", "Sandstone", (x, y0, 1.5), (2.4, 2.4, 0.7), bevel=0.08)
    C.box("arch1", "Sandstone", (0, y0, 13.7), (22.5, 2.6, 1.6), bevel=0.1)
    C.box("frieze", "Strata", (0, y0 - 0.1, 15.1), (22.8, 2.8, 1.3), bevel=0.08)
    C.box("cornice", "Sandstone", (0, y0 - 0.3, 16.2), (23.6, 3.4, 0.9), bevel=0.1)
    # portico back wall + dark doors (recessed shade boxes)
    C.box("backwall", "Sandstone", (0, y0 + 2.4, 8.0), (22, 1.2, 14), bevel=0.05)
    C.box("door", "Shade", (0, y0 + 1.7, 5.2), (4.2, 0.5, 8.6), bevel=0.0)
    C.box("doorFrame", "Strata", (0, y0 + 1.9, 5.5), (5.6, 0.4, 9.4), bevel=0.06)
    for sx in (-7.2, 7.2):
        C.box(f"door{sx}", "Shade", (sx, y0 + 1.7, 4.0), (2.6, 0.5, 6.0), bevel=0.0)
        C.box(f"doorF{sx}", "Strata", (sx, y0 + 1.9, 4.2), (3.5, 0.4, 6.8), bevel=0.06)
    # upper storey: broken pediments left/right + central tholos
    for s in (-1, 1):
        for j in range(4):
            C.box(f"pedi{s}{j}", "Sandstone", (s * (6.8 + j * 1.5), y0 - 0.1, 17.6 + j * 0.8 - (0.9 * j if s == 1 else 0) ), (2.0, 2.6, 0.7), bevel=0.06, rot=(0, -0.35 * s, 0))
        C.box(f"pedBase{s}", "Strata", (s * 10.0, y0, 17.6), (7.0, 2.6, 1.2), bevel=0.08)
        for j in range(3):
            C.cylinder(f"ucol{s}{j}", "Sandstone", (s * (8.0 + j * 2.5), y0 + 0.2, 20.1), 0.6, 4.2, seg=14, bevel=0.04)
    C.cylinder("tholosBase", "Strata", (0, y0 + 0.2, 17.8), 5.0, 1.0, seg=28, bevel=0.1)
    for j in range(8):
        a = j / 8 * math.tau
        C.cylinder(f"tcol{j}", "Sandstone", (math.cos(a) * 3.9, y0 + 0.2 + math.sin(a) * 2.2, 21.3), 0.5, 6.0, seg=12, bevel=0.03)
    C.cylinder("tholosRing", "Sandstone", (0, y0 + 0.2, 24.5), 4.6, 0.9, seg=28, bevel=0.08)
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=28, radius1=4.4, radius2=0.35, depth=5.0)
    bmesh.ops.translate(bm, vec=(0, y0 + 0.2, 27.4), verts=bm.verts); C.new_obj("tholosRoof", bm, "RockPale")
    C.cylinder("urn", "Gold", (0, y0 + 0.2, 30.3), 0.55, 1.4, seg=12, bevel=0.05)
    C.box("tholosDoor", "Shade", (0, y0 + 0.2 - 2.0, 21.0), (1.6, 0.4, 3.4), bevel=0.0)
    # rubble at the foot
    for i in range(14):
        C.blob(f"rub{i}", "RockPale", (rnd.uniform(-17, 17), rnd.uniform(-14, -8), 0.6), (rnd.uniform(0.8, 2.2),) * 3, seed=i, noise=0.25)
    return C.join_all("facade")


def salt_tower(seed, height, lean, bulge):
    """Wind-sculpted salt pillar: fluted, undercut at the base (wind-blasted), crusted mushroom cap, rose-tinted base."""
    rnd = random.Random(seed)
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=36, radius1=1, radius2=1, depth=1.0)
    for _ in range(3):
        bmesh.ops.subdivide_edges(bm, edges=list(bm.edges), cuts=2)
    R = height * 0.24
    for v in bm.verts:
        t = v.co.z + 0.5
        ang = math.atan2(v.co.y, v.co.x)
        prof = 0.55 + 0.45 * math.sin(min(t, 1.0) * math.pi * 0.9 + 0.3) ** 0.7 + bulge * math.exp(-((t - 0.78) / 0.12) ** 2) - 0.34 * math.exp(-(t / 0.08) ** 2)
        flute = 1.0 + 0.10 * math.sin(ang * 7 + t * 3.0 + seed) + 0.07 * math.sin(ang * 13 - t * 6)
        r = R * prof * flute * (1.0 + 0.18 * noise.noise(Vector((v.co.x * 1.4, v.co.y * 1.4, t * 6 + seed))))
        x, y = v.co.x, v.co.y
        n = math.hypot(x, y) or 1.0
        v.co.x = x / n * r + lean * t * t * height * 0.35
        v.co.y = y / n * r
        v.co.z = t * height
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = C.new_obj("tower", bm, "Salt", smooth=True)
    C.blob("baseRose", "SaltRose", (0, 0, 0.2), (R * 1.25, R * 1.25, 0.55), seed=seed, noise=0.18)
    for i in range(5):
        a = rnd.uniform(0, math.tau)
        C.blob(f"chunk{i}", "Salt", (math.cos(a) * R * 1.6, math.sin(a) * R * 1.6, 0.25), (rnd.uniform(0.35, 0.9),) * 3, seed=i + seed, noise=0.3)
    return C.join_all("salt")


def ruin_wall():
    """Tall ruined sandstone wall, 18 m long, up to 12 m high, 2.4 m thick: ashlar courses of varied blocks, two arched window openings, a gate stub, jagged skyline, buttress, fallen blocks."""
    rnd = random.Random(21)
    H = lambda x: 12.0 - 8.0 * max(0.0, abs(x) / 9.0) ** 1.7 + rnd.uniform(-1.2, 1.2) * (abs(x) / 9.0)
    wins = [(-4.2, 3.5, 6.5, 1.5), (3.8, 3.8, 7.2, 1.7)]
    x = -9.0
    while x < 9.0:
        bw = rnd.uniform(1.0, 1.9); bw = min(bw, 9.0 - x); cx = x + bw / 2
        zt = max(2.0, H(cx)); z = 0.0
        while z < zt:
            bh = rnd.choice((0.9, 1.0, 1.1)); bh = min(bh, zt - z + 0.2)
            skip = any(abs(cx - wx) < ww * (1.0 if z + bh / 2 < wz1 - 1.3 else max(0.0, 1.0 - (z + bh / 2 - (wz1 - 1.3)) / 1.3) ** 0.5) and wz0 < z + bh / 2 < wz1 for wx, wz0, wz1, ww in wins)
            if not skip:
                C.box("blk", "Sandstone" if rnd.random() < 0.8 else "Strata", (cx, rnd.uniform(-0.06, 0.06), z + bh / 2), (bw - 0.06, 2.4 + rnd.uniform(-0.2, 0.1), bh - 0.05), bevel=0.07, rot=(0, 0, rnd.uniform(-0.01, 0.01)))
            z += bh
        x += bw
    C.box("buttress", "Strata", (-8.0, 1.8, 3.0), (2.0, 2.4, 6.0), bevel=0.1, rot=(0, 0, 0.0))
    for i in range(9):
        C.box(f"fall{i}", "Sandstone", (rnd.uniform(-9, 9), rnd.uniform(-3.5, -1.8), 0.5), (rnd.uniform(0.9, 1.8), rnd.uniform(0.8, 1.2), 0.9), bevel=0.08, rot=(0, 0, rnd.uniform(0, 3)))
    return C.join_all("wall")


def stairs_down():
    """Wide stair flight 10 m wide, 16 steps, 0.45 m rise, 0.9 m tread (top at z=7.2, bottom at ground), flanked by tapering walls, with worn/broken steps and drifted sand at the foot."""
    rnd = random.Random(8)
    n = 16
    for i in range(n):
        top = 0.45 * (n - i)
        C.box(f"s{i}", "Sandstone", (0, -0.9 * i, top / 2), (10.0 - rnd.uniform(0, 0.4), 0.92, top), bevel=0.06, rot=(0, 0, rnd.uniform(-0.02, 0.02)))
    for s in (-1, 1):
        for i in range(0, n, 2):
            hh = 0.45 * (n - i) + 1.8 - 0.1 * i
            C.box(f"w{s}{i}", "Strata", (s * 5.6, -0.9 * i - 0.5, hh / 2), (1.2, 2.0, hh), bevel=0.08)
        C.box(f"cap{s}", "Sandstone", (s * 5.6, -0.9 * 2, 9.5), (1.6, 2.0, 0.5), bevel=0.06)
    C.blob("drift", "Sandstone", (0, -0.9 * n - 0.6, 0.3), (6.5, 2.4, 0.7), seed=2, noise=0.1)
    return C.join_all("stairs")


def terrace_wall():
    """Dry-stone terrace retaining wall, 20 m long x 3.4 m high, batter-faced, rounded stones, uneven top."""
    rnd = random.Random(33)
    z = 0.0; row = 0
    while z < 3.2:
        x = -10.0
        while x < 10.0:
            bw = rnd.uniform(0.7, 1.5); bh = rnd.uniform(0.5, 0.7)
            inset = 0.12 * z
            C.blob("st", "Strata" if rnd.random() < 0.3 else "Sandstone", (x + bw / 2, inset + rnd.uniform(-0.05, 0.05), z + bh / 2), (bw / 2 * 1.05, 0.9, bh / 2 * 1.1), seed=rnd.randint(0, 999), detail=1, noise=0.12)
            x += bw
        z += 0.55; row += 1
    return C.join_all("terrace")


def colossus_head():
    """Toppled colossal head, ~9 m tall lying on its side: face, nemes headdress, broken nose, blank eyes, and a crack."""
    rnd = random.Random(2)
    C.blob("skull", "Sandstone", (0, 0, 4.5), (3.6, 4.2, 4.4), seed=1, detail=3, noise=0.04)
    C.box("nemesL", "Strata", (-3.4, 0.4, 4.2), (1.8, 3.4, 6.6), bevel=0.5)
    C.box("nemesR", "Strata", (3.4, 0.4, 4.2), (1.8, 3.4, 6.6), bevel=0.5)
    C.box("brow", "Sandstone", (0, -3.3, 6.0), (5.6, 1.2, 1.0), bevel=0.35)
    C.blob("nose", "Sandstone", (0, -4.0, 4.4), (0.9, 1.0, 1.8), seed=3, noise=0.1)
    C.blob("lip", "Sandstone", (0, -3.9, 2.6), (1.7, 0.9, 0.55), seed=4, noise=0.08)
    C.blob("chin", "Sandstone", (0, -3.3, 1.2), (1.5, 1.0, 0.9), seed=5, noise=0.08)
    for s in (-1, 1): C.blob(f"eye{s}", "Shade", (s * 1.5, -3.5, 5.3), (0.7, 0.3, 0.35), seed=s + 7, noise=0.05)
    for i in range(10): C.blob(f"bit{i}", "Sandstone", (rnd.uniform(-7, 7), rnd.uniform(-8, -5), 0.5), (rnd.uniform(0.5, 1.3),) * 3, seed=i, noise=0.3)
    o = C.join_all("head"); o.rotation_euler = (0, 0.5, 0.3); bpy.context.view_layer.objects.active = o; bpy.ops.object.transform_apply(rotation=True); return o


def tower():
    """Ruined lighthouse-like tower, 30 m: tapered round shaft with bands, outside spiral stair ledge, gallery with broken rail, dark window slots, shattered lantern room."""
    rnd = random.Random(17)
    segs = 8
    for i in range(segs):
        r1 = 4.6 - i * 0.32; r2 = r1 - 0.32
        bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=False, segments=30, radius1=r1, radius2=r2, depth=3.6)
        bmesh.ops.translate(bm, vec=(0, 0, 1.8 + i * 3.6), verts=bm.verts)
        for v in bm.verts: v.co.x += rnd.uniform(-0.04, 0.04); v.co.y += rnd.uniform(-0.04, 0.04)
        C.new_obj(f"shaft{i}", bm, "Sandstone" if i % 2 == 0 else "Cream")
        C.cylinder(f"band{i}", "Strata", (0, 0, 3.6 * (i + 1)), r2 + 0.15, 0.45, seg=30, bevel=0.05)
    for i in range(10):
        a = i * 0.9 + 0.4; z = 4.0 + i * 2.5
        C.box(f"win{i}", "Shade", (math.cos(a) * 4.2, math.sin(a) * 4.2, z), (0.9, 0.7, 1.6), bevel=0.0, rot=(0, 0, a))
    z = 3.6 * segs
    C.cylinder("gallery", "Strata", (0, 0, z + 0.2), 4.1, 0.6, seg=30, bevel=0.06)
    for i in range(18):
        a = i / 18 * math.tau
        if rnd.random() < 0.7: C.box(f"rail{i}", "Sandstone", (math.cos(a) * 3.9, math.sin(a) * 3.9, z + 1.0), (0.25, 0.25, 1.2 * rnd.uniform(0.4, 1.0)), bevel=0.02)
    for i in range(7):
        a = i / 7 * math.tau + 0.2; h = rnd.uniform(0.6, 3.2)
        C.box(f"lant{i}", "Sandstone", (math.cos(a) * 2.2, math.sin(a) * 2.2, z + 0.5 + h / 2 + 0.4), (0.5, 1.3, h), bevel=0.04, rot=(0, 0, a))
    C.box("base", "Strata", (0, 0, 0.5), (11.5, 11.5, 1.0), bevel=0.2)
    for i in range(10): C.blob(f"rub{i}", "Sandstone", (rnd.uniform(-8, 8), rnd.uniform(-8, 8), 0.4), (rnd.uniform(0.5, 1.5),) * 3, seed=i, noise=0.3)
    return C.join_all("tower")


def rock_spire():
    """Eroded red rock spire / hoodoo cluster: stretched displaced blobs, banded rose/pale, capped mushroom top."""
    C.blob("a", "RockRose", (0, 0, 6.5), (3.0, 3.2, 7.2), seed=2, detail=4, noise=0.16)
    C.blob("a2", "RockPale", (0.2, 0, 12.5), (2.4, 2.5, 3.6), seed=7, detail=4, noise=0.2)
    C.blob("cap", "RockPale", (0.3, 0.1, 15.3), (3.5, 3.3, 1.5), seed=12, detail=4, noise=0.15)
    C.blob("b", "RockRose", (4.4, 1.6, 3.6), (2.3, 2.2, 4.0), seed=5, detail=4, noise=0.2)
    C.blob("c", "RockPale", (-3.6, -1.8, 2.6), (2.1, 2.1, 3.0), seed=9, detail=3, noise=0.22)
    C.blob("skirt", "RockRose", (0, 0, 0.8), (6.5, 6.5, 1.6), seed=13, detail=3, noise=0.2)
    return C.join_all("spire")


A = {
    "Own_RegionC_Facade_01": facade,
    "Own_RegionC_SaltTower_01": lambda: salt_tower(1, 10.0, 0.15, 0.34),
    "Own_RegionC_SaltTower_02": lambda: salt_tower(2, 6.5, -0.10, 0.2),
    "Own_RegionC_SaltTower_03": lambda: salt_tower(3, 4.0, 0.2, 0.45),
    "Own_RegionC_RuinWall_01": ruin_wall,
    "Own_RegionC_Stairs_01": stairs_down,
    "Own_RegionC_TerraceWall_01": terrace_wall,
    "Own_RegionC_Head_01": colossus_head,
    "Own_RegionC_Tower_01": tower,
    "Own_RegionC_Spire_01": rock_spire,
}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    C.run_assets({k: v for k, v in A.items() if not only or any(o in k for o in only)}, "RegionC")
