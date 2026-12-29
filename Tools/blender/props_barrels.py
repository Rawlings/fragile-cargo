"""Six original barrels (3 steel drums, 3 wooden). Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_barrels.py
Lathe-built (revolved profiles), no external geometry. Roles: Metal, Rust, Wood, WoodDark, Dark."""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
from mathutils import Vector


def lathe(name, role, prof, seg, radmod=None, cap_bottom=True, cap_top=True, dent=None):
    """Revolve [(r,z)...] around Z. radmod(i)->radius scale per segment column (stave seams). dent=(angle,z,sigma,depth)."""
    bm = bmesh.new(); rings = []
    for (r, z) in prof:
        ring = []
        for i in range(seg):
            a = 2 * math.pi * i / seg; k = radmod(i) if radmod else 1.0; rr = r * k
            if dent:
                da = math.atan2(math.sin(a - dent[0]), math.cos(a - dent[0]))
                rr -= dent[3] * math.exp(-((da * r) ** 2 + (z - dent[1]) ** 2) / (2 * dent[2] ** 2))
            ring.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), z)))
        rings.append(ring)
    for j in range(len(rings) - 1):
        for i in range(seg):
            bm.faces.new((rings[j][i], rings[j][(i + 1) % seg], rings[j + 1][(i + 1) % seg], rings[j + 1][i]))
    if cap_bottom: bm.faces.new(rings[0][::-1])   # n-gon cap, triangulated on export
    if cap_top: bm.faces.new(rings[-1])
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return C.new_obj(name, bm, role)


def drum(H, R, ribs, rim_role="Metal", body_role="Metal", dent=None, open_top=False, seg=20, bottom_role="Rust"):
    b = 0.012  # rolled rim bulge
    bot = [(0.0, 0.0), (R - 0.03, 0.0), (R + b, 0.012), (R - 0.004, 0.04)]
    prof = list(bot)
    for zc in ribs:
        prof += [(R - 0.004, zc - 0.045), (R + 0.014, zc), (R - 0.004, zc + 0.045)]
    prof += [(R - 0.004, H - 0.04), (R + b, H - 0.012), (R - 0.03, H)]
    body = prof[1:] if True else prof
    # bottom disc + body (disc is first point r=0 -> cap handled by n-gon)
    if open_top:
        prof = prof[1:]  # start at the bottom edge ring; cap below
        prof += [(R - 0.045, H - 0.006), (R - 0.045, H - 0.12), (R - 0.03, H - 0.125), (0.0, H - 0.125)]
        o = lathe("Drum", body_role, prof[:-1], seg, cap_bottom=True, cap_top=False)
        # floor of the open drum sits inside
        bm = bmesh.new(); vs = [bm.verts.new(((R - 0.03) * math.cos(2 * math.pi * i / seg), (R - 0.03) * math.sin(2 * math.pi * i / seg), H - 0.125)) for i in range(seg)]
        bm.faces.new(vs); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        floor = C.new_obj("Floor", bm, "Dark")
    else:
        prof = prof[1:]
        o = lathe("Drum", body_role, prof, seg, cap_bottom=True, cap_top=True, dent=dent or (2.4, H * 0.62, 0.09, 0.03))
        # bung and cap on the lid
        C.cylinder("Bung", "Dark", (0.12, 0.06, H + 0.012), 0.04, 0.035, seg=8, bevel=0)
        C.cylinder("BungCap", "Metal", (0.12, 0.06, H + 0.032), 0.028, 0.02, seg=8, bevel=0)
        C.cylinder("Bung2", "Dark", (-0.1, -0.1, H + 0.008), 0.02, 0.02, seg=6, bevel=0)
        for k in range(6):   # clamp-ring bolts around the lid edge
            a = k * 1.0472 + 0.3
            C.cylinder("Bolt", "Rust" if k % 3 == 0 else "Dark", ((R - 0.045) * math.cos(a), (R - 0.045) * math.sin(a), H + 0.014), 0.016, 0.02, seg=5, bevel=0)
    # rust band on the bottom rim, slightly proud
    lathe("RustBand", bottom_role, [(R + b + 0.002, 0.014), (R + 0.002, 0.05)], seg, cap_bottom=False, cap_top=False)
    return o


def finish(name):
    j = C.join_all(name)
    return j


def metal_01():
    drum(0.88, 0.278, [0.30, 0.58]); return finish("m1")

def metal_02():
    drum(0.88, 0.278, [0.44], body_role="Rust", rim_role="Rust", dent=(0.8, 0.5, 0.13, 0.055), bottom_role="Metal"); return finish("m2")

def metal_03():
    drum(0.50, 0.278, [0.25], open_top=True, bottom_role="Rust"); return finish("m3")


def stave_barrel(H, Rmax, Rend, hoops_z, seg=20, hoop_w=0.025):
    # bulged profile: radius as a function of height (parabola), 8 rings
    def rad(z):
        t = (z / H) * 2 - 1
        return Rend + (Rmax - Rend) * (1 - t * t)
    zs = [0.0, 0.03, 0.12, H * 0.3, H * 0.5, H * 0.7, H - 0.12, H - 0.03, H]
    prof = [(0.0, 0.0)] + [(rad(z) * (0.97 if z in (0.0, H) else 1.0), z) for z in zs]
    seam = lambda i: 0.925 if i % 2 == 0 else 1.0
    body = lathe("Staves", "Wood", prof[1:], seg, radmod=seam, cap_bottom=False, cap_top=False)
    # recessed heads
    for z, nm in ((0.035, "HeadBottom"), (H - 0.035, "HeadTop")):
        r = rad(z) - 0.035
        bm = bmesh.new(); vs = [bm.verts.new((r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), z)) for i in range(seg)]
        bm.faces.new(vs if z > H / 2 else vs[::-1]); C.new_obj(nm, bm, "WoodDark")
    for k, hz in enumerate(hoops_z):
        r = rad(hz) * 0.99
        lathe(f"Hoop{k}", "Metal", [(r + 0.0, hz - hoop_w), (r + 0.016, hz), (r + 0.0, hz + hoop_w)], seg, cap_bottom=False, cap_top=False)
    return finish("w")

def wood_01():
    return stave_barrel(0.88, 0.33, 0.27, [0.1, 0.28, 0.6, 0.78])

def wood_02():
    return stave_barrel(1.1, 0.32, 0.26, [0.09, 0.33, 0.77, 1.01])

def wood_03():
    return stave_barrel(0.5, 0.25, 0.2, [0.07, 0.43], hoop_w=0.02)


if __name__ == "__main__":
    C.run_assets({
        "Own_Prop_Barrel_Metal_01": metal_01, "Own_Prop_Barrel_Metal_02": metal_02, "Own_Prop_Barrel_Metal_03": metal_03,
        "Own_Prop_Barrel_Wood_01": wood_01, "Own_Prop_Barrel_Wood_02": wood_02, "Own_Prop_Barrel_Wood_03": wood_03,
    }, "Barrels")
