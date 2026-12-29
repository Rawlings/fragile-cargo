"""Inventory item icons: every ItemId modelled from bevelled primitives and rendered (Cycles, orthographic 3/4 view, warm key + cool rim) to a
transparent 256 px PNG with a dark outline and soft drop shadow, so the slot grid reads at 720p. Output: Assets/_Project/Art/UI/Resources/UI/Items/<ItemId number>.png
plus Logs/item_icons_sheet.png.   Blender --background --python Tools/blender/item_icons.py [-- id id ...]"""
import bpy, bmesh, math, os, sys, random
import numpy as np
from mathutils import Vector, Matrix, Euler

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../.."))
OUT = os.path.join(ROOT, "Assets/_Project/Art/UI/Resources/UI/Items")
SIZE = 256
R = random.Random(7)
MATS = {}

def mat(rgb, rough=0.6, metal=0.0, emit=0.0):
    k = (rgb, rough, metal, emit)
    if k not in MATS:
        m = bpy.data.materials.new("m%d" % len(MATS)); m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        lin = tuple((c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4) for c in rgb)
        b.inputs["Base Color"].default_value = (*lin, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
        if emit: b.inputs["Emission Color"].default_value = (*lin, 1); b.inputs["Emission Strength"].default_value = emit
        MATS[k] = m
    return MATS[k]

WOOD = (0.80, 0.57, 0.31); WOOD2 = (0.70, 0.47, 0.25); END = (0.90, 0.73, 0.47); BARK = (0.40, 0.27, 0.17)
STEEL = (0.72, 0.75, 0.80); DARK = (0.22, 0.23, 0.26); RUBBER = (0.17, 0.17, 0.19); RUST = (0.66, 0.34, 0.16)
ROPE = (0.89, 0.74, 0.45); VINE = (0.38, 0.62, 0.24); RED = (0.84, 0.19, 0.13); GREEN = (0.35, 0.49, 0.25); BLUE = (0.18, 0.50, 0.72)
CARD = (0.80, 0.60, 0.36); TAPE = (0.93, 0.82, 0.55); CREAM = (0.93, 0.89, 0.78); YELLOW = (1.0, 0.82, 0.12); BRASS = (0.85, 0.65, 0.22); WHITE = (0.93, 0.93, 0.90)

def finish(o, m, bevel=0.0, smooth=True):
    o.data.materials.clear(); o.data.materials.append(m)
    if bevel:
        md = o.modifiers.new("b", "BEVEL"); md.width = bevel; md.segments = 3; md.limit_method = "ANGLE"
    if smooth:
        for p in o.data.polygons: p.use_smooth = True
        try:
            with bpy.context.temp_override(active_object=o, selected_editable_objects=[o], object=o, selected_objects=[o]): bpy.ops.object.shade_auto_smooth(angle=math.radians(40))
        except Exception: pass
    return o

def obj(name, bm):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o

def box(c, s, rgb, rot=(0, 0, 0), bevel=0.02, rough=0.65, metal=0.0, emit=0.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0); bmesh.ops.scale(bm, vec=s, verts=bm.verts)
    o = obj("box", bm); o.location = c; o.rotation_euler = [math.radians(a) for a in rot]
    return finish(o, mat(rgb, rough, metal, emit), min(bevel, min(s) * 0.45))

def cyl(c, r, h, rgb, rot=(0, 0, 0), r2=None, seg=32, bevel=0.012, rough=0.6, metal=0.0, emit=0.0):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
    o = obj("cyl", bm); o.location = c; o.rotation_euler = [math.radians(a) for a in rot]
    return finish(o, mat(rgb, rough, metal, emit), bevel)

def sphere(c, r, rgb, scale=(1, 1, 1), rough=0.6, metal=0.0, emit=0.0):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=16, radius=r); bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    o = obj("sph", bm); o.location = c; return finish(o, mat(rgb, rough, metal, emit))

def tube(pts, r, rgb, rough=0.7, metal=0.0, radii=None, closed=False):
    cu = bpy.data.curves.new("t", "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = r; cu.bevel_resolution = 5; cu.use_fill_caps = True
    sp = cu.splines.new("POLY"); sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        sp.points[i].co = (*p, 1)
        if radii: sp.points[i].radius = radii[i]
    sp.use_cyclic_u = closed
    o = bpy.data.objects.new("t", cu); bpy.context.collection.objects.link(o); cu.materials.append(mat(rgb, rough, metal)); return o

def ring(c, R_, r, rgb, axis="z", n=48, rough=0.6, metal=0.0, sx=1.0):
    pts = []
    for i in range(n):
        a = i * math.tau / n; u, v = math.cos(a) * R_ * sx, math.sin(a) * R_
        p = (u, v, 0) if axis == "z" else ((u, 0, v) if axis == "y" else (0, u, v))
        pts.append((c[0] + p[0], c[1] + p[1], c[2] + p[2]))
    return tube(pts, r, rgb, rough, metal, closed=True)

# ------------------------------------------------------------------ items (Z up, camera looks from -Y, slightly right and above)
def plank(x, y, z, length, yaw, rgb=WOOD, w=0.26, t=0.09):
    m = Matrix.Rotation(math.radians(yaw), 3, "Z"); c = Vector((x, y, z))
    box(c, (length, w, t), rgb, (0, 0, yaw), 0.018)
    for s in (-1, 1):
        e = c + m @ Vector((s * (length / 2 + 0.004), 0, 0))
        box(e, (0.012, w * 0.82, t * 0.7), END, (0, 0, yaw), 0.004)
        for k in (-0.28, 0.28):
            cyl(c + m @ Vector((s * (length / 2 - 0.09), k * w, t / 2)), 0.017, 0.012, DARK, metal=0.8)
    for k in (-0.22, 0.2):
        box(c + m @ Vector((R.uniform(-0.2, 0.2), k * w, t / 2 + 0.001)), (length * 0.5, 0.008, 0.002), WOOD2, (0, 0, yaw), 0)

def Plank():
    plank(0, 0, 0, 1.35, 28); plank(0.04, -0.02, 0.1, 1.35, 22, (0.86, 0.62, 0.35)); plank(-0.03, 0.02, 0.2, 1.35, 33)
def LongPlank():
    plank(0, -0.16, 0, 1.9, 36, (0.88, 0.68, 0.40), 0.24); plank(0.02, 0.14, 0.02, 1.9, 36, (0.78, 0.55, 0.31), 0.24)
def log1(c, L, r, yaw=25):
    m = Matrix.Rotation(math.radians(yaw), 3, "Z"); c = Vector(c); d = m @ Vector((1, 0, 0))
    cyl(c, r, L, BARK, (0, 90, yaw), seg=14, bevel=0.03, rough=0.9)
    for s in (-1, 1):
        e = c + d * s * L / 2
        cyl(e, r * 0.86, 0.012, END, (0, 90, yaw), seg=14, bevel=0.002)
        for k in (0.56, 0.28):
            pts = [e + d * s * 0.009 + m @ Vector((0, math.cos(i * math.tau / 24) * r * k, math.sin(i * math.tau / 24) * r * k)) for i in range(24)]
            tube([tuple(p) for p in pts], 0.007, WOOD2, closed=True)
def Log(): log1((0, -0.2, 0.2), 1.1, 0.2); log1((0.02, 0.22, 0.2), 1.1, 0.2); log1((0.0, 0.01, 0.54), 1.1, 0.19)
def coil(rgb, rad, turns, tr, leaves=False):
    pts = []
    n = turns * 40
    for i in range(n + 1):
        t = i / n; a = t * turns * math.tau; rr = rad * (1 + 0.05 * math.sin(a * 0.31 * 7))
        pts.append((math.cos(a) * rr, math.sin(a) * rr, t * turns * tr * 1.5))
    end = pts[-1]
    pts += [(end[0] + 0.06, end[1] - 0.12, end[2] - 0.04), (end[0] + 0.02, end[1] - 0.34, 0.02), (end[0] + 0.2, end[1] - 0.46, 0.0)]
    tube(pts, tr, rgb, 0.85)
    if leaves:
        for i in range(9):
            a = i * 0.71; p = (math.cos(a) * (rad + 0.07), math.sin(a) * (rad + 0.07), 0.05 + (i % 4) * 0.06)
            sphere(p, 0.07, (0.45, 0.72, 0.22), (1, 0.55, 0.25))
def Rope():
    coil(ROPE, 0.42, 5, 0.052)
    for a in (0.5, 2.6):
        ring((math.cos(a) * 0.42, math.sin(a) * 0.42, 0.2), 0.0, 0.0, DARK) if False else None
def VineRope(): coil(VINE, 0.42, 4, 0.048, True)
def Cable():
    coil((0.16, 0.17, 0.2), 0.4, 4, 0.045)
    end = (0.6, -0.55, 0.02); cyl(end, 0.085, 0.16, BRASS, (90, 0, 65), metal=0.9, rough=0.35)
def ScrapMetal():
    sheets = [((0, 0, 0.02), (0.95, 0.7, 0.05), STEEL, (0, 0, 12)), ((0.1, -0.05, 0.12), (0.7, 0.5, 0.045), RUST, (8, -10, -30)),
              ((-0.18, 0.08, 0.22), (0.55, 0.38, 0.045), (0.45, 0.48, 0.54), (-14, 12, 40)), ((0.2, 0.1, 0.33), (0.45, 0.3, 0.04), STEEL, (22, -18, -8))]
    for c, s, col, rot in sheets:
        box(c, s, col, rot, 0.01, 0.4, 0.75)
    for i in range(6): tube([(-0.45 + i * 0.09, -0.36, 0.34), (-0.4 + i * 0.09, 0.02, 0.45)], 0.03, (0.62, 0.66, 0.72), 0.35, 0.85)
    ring((0.28, -0.22, 0.44), 0.11, 0.045, RUST, "z", rough=0.5, metal=0.6)
def bolt(p, rot, scale=1.0):
    m = Euler([math.radians(a) for a in rot]).to_matrix(); p = Vector(p)
    cyl(p, 0.045 * scale, 0.42 * scale, STEEL, rot, metal=0.9, rough=0.3)
    cyl(p + m @ Vector((0, 0, 0.22 * scale)), 0.105 * scale, 0.1 * scale, (0.82, 0.84, 0.88), rot, seg=6, metal=0.9, rough=0.3)
    for k in range(5): cyl(p + m @ Vector((0, 0, (-0.18 + k * 0.045) * scale)), 0.057 * scale, 0.016 * scale, (0.55, 0.58, 0.64), rot, metal=0.9)
def NailsAndBolts():
    bolt((-0.2, 0.05, 0.1), (90, 0, 40), 1.25); bolt((0.18, 0.1, 0.14), (80, 0, -35), 1.15); bolt((0.02, -0.02, 0.36), (25, -20, 0), 1.1)
    for i in range(6):
        p = Vector((R.uniform(-0.4, 0.45), R.uniform(-0.36, -0.18), 0.02)); d = Vector((math.cos(i * 1.3), math.sin(i * 1.3), 0)) * 0.17
        tube([tuple(p - d), tuple(p + d)], 0.018, BRASS, 0.35, 0.9); sphere(p + d, 0.038, BRASS, (1, 1, 0.6), 0.35, 0.9)
    ring((0.38, -0.12, 0.05), 0.085, 0.035, BRASS, rough=0.3, metal=0.9)
def tyre(c, Rr, r, axis="y"):
    ring(c, Rr, r, RUBBER, axis, rough=0.75)
    for i in range(28):
        a = i * math.tau / 28
        d = (math.cos(a), 0, math.sin(a)) if axis == "y" else (math.cos(a), math.sin(a), 0)
        p = tuple(c[k] + d[k] * (Rr + r * 0.93) for k in range(3))
        box(p, (0.055, r * 1.3, 0.05) if axis == "y" else (0.055, 0.05, r * 1.3), (0.09, 0.09, 0.1), (0, -math.degrees(a), 0) if axis == "y" else (0, 0, math.degrees(a)), 0.012)
    for k in (-1, 1):
        o = (0, k * r * 0.9, 0) if axis == "y" else (0, 0, k * r * 0.9)
        ring(tuple(c[i] + o[i] for i in range(3)), Rr + 0.01, 0.012, (0.34, 0.34, 0.37), axis)
def Tyre(): tyre((0, 0, 0), 0.42, 0.17)
def Wheel():
    tyre((0, 0, 0), 0.45, 0.13)
    cyl((0, 0, 0), 0.34, 0.14, STEEL, (90, 0, 0), metal=0.85, rough=0.3); cyl((0, -0.075, 0), 0.27, 0.03, (0.45, 0.48, 0.54), (90, 0, 0), metal=0.8)
    for i in range(5):
        a = i * math.tau / 5 + 0.3
        box((math.cos(a) * 0.15, -0.1, math.sin(a) * 0.15), (0.24, 0.05, 0.09), STEEL, (0, -math.degrees(a), 0), 0.02, 0.3, 0.85)
    cyl((0, -0.13, 0), 0.085, 0.07, RED, (90, 0, 0))
def Barrel():
    prof = [(0, 0.34), (0.2, 0.41), (0.5, 0.45), (0.8, 0.41), (1.0, 0.34)]
    for i in range(len(prof) - 1):
        (z0, r0), (z1, r1) = prof[i], prof[i + 1]
        cyl((0, 0, (z0 + z1) / 2 * 1.05), r0, (z1 - z0) * 1.05, (0.72, 0.42, 0.20), r2=r1, seg=18, bevel=0.002)
    for z, rr in ((0.07, 0.375), (0.28, 0.43), (0.77, 0.43), (0.98, 0.375)): ring((0, 0, z * 1.05), rr, 0.026, DARK, metal=0.8, rough=0.4)
    cyl((0, 0, 1.05), 0.31, 0.03, END, seg=18)
    for x in (-0.12, 0.08): box((x, 0, 1.068), (0.012, 0.55, 0.004), WOOD2)
    cyl((0.14, -0.1, 1.08), 0.05, 0.03, DARK)
def cloth(rgb, stripe):
    for i, z in enumerate((0.08, 0.24, 0.38)):
        s = 1 - i * 0.1
        box((i * 0.02, 0, z), (1.0 * s, 0.72 * s, 0.14), rgb, (0, 0, i * 4), 0.065, 0.8)
    box((-0.2, 0, 0.24), (0.075, 0.74, 0.46), stripe, (0, 0, 0), 0.03); box((0.24, 0, 0.24), (0.075, 0.74, 0.46), stripe, (0, 0, 0), 0.03)
    for x, y in ((-0.34, -0.22), (0.38, -0.22), (0.38, 0.2)): ring((x, y, 0.455), 0.035, 0.014, BRASS, metal=0.9, rough=0.35)
def Tarp(): cloth(BLUE, ROPE)
def Canvas():
    cyl((0, 0, 0.26), 0.27, 1.05, (0.89, 0.81, 0.62), (0, 90, 20), bevel=0.05, rough=0.85)
    m = Matrix.Rotation(math.radians(20), 3, "Z")
    for s in (-1, 1):
        e = m @ Vector((s * 0.53, 0, 0.26))
        for k in (0.2, 0.12, 0.05):
            tube([tuple(e + m @ Vector((s * 0.008, math.cos(i * math.tau / 24) * k, math.sin(i * math.tau / 24) * k + 0.26 - 0.26))) for i in range(24)], 0.011, (0.6, 0.52, 0.36), closed=True)
        cyl(m @ Vector((s * 0.26, 0, 0.26)), 0.285, 0.07, BARK, (0, 90, 20))
def Sandbag():
    for c, s, rot in (((0, 0, 0.2), (1.1, 0.7, 0.36), 8), ((0.06, -0.02, 0.5), (0.95, 0.62, 0.32), -12)):
        o = box(c, s, (0.76, 0.65, 0.43), (0, 0, rot), 0.16, 0.9)
        m = Matrix.Rotation(math.radians(rot), 3, "Z")
        for k in range(9): box(Vector(c) + m @ Vector((-0.3 + k * 0.075, -s[1] / 2 - 0.002, 0.02)), (0.014, 0.012, 0.1), BARK, (0, 30, rot), 0.003)
        cyl(Vector(c) + m @ Vector((s[0] / 2 + 0.01, 0, 0)), 0.09, 0.09, (0.62, 0.5, 0.3), (0, 90, rot), r2=0.14)
def jerry(rgb):
    box((0, 0, 0.45), (0.72, 0.34, 0.9), rgb, (0, 0, 0), 0.09, 0.38, 0.2)
    for s in (-1, 1):
        for ang in (48, -48):
            box((0, -0.19, 0.42), (0.68, 0.03, 0.075), tuple(min(1, c * 1.2 + 0.08) for c in rgb), (0, ang, 0), 0.012, 0.45)
    box((0.08, 0, 1.0), (0.42, 0.14, 0.07), rgb, bevel=0.03, rough=0.4)
    for x in (-0.1, 0.08, 0.26): box((x, 0, 0.93), (0.06, 0.14, 0.14), rgb, rough=0.4)
    cyl((-0.25, 0, 0.98), 0.085, 0.16, DARK, (0, -18, 0), metal=0.6); cyl((-0.275, 0, 1.07), 0.1, 0.06, YELLOW, (0, -18, 0))
def GasCan(): jerry(RED)
def Jerrycan(): jerry(GREEN)
def Pipe():
    for c in ((0, -0.15, 0.13), (0, 0.15, 0.13), (0, 0, 0.39)):
        m = Matrix.Rotation(math.radians(32), 3, "Z"); p = m @ Vector(c)
        cyl(p, 0.135, 1.35, (0.56, 0.62, 0.70), (0, 90, 32), metal=0.85, rough=0.32)
        for s in (-1, 1):
            cyl(p + m @ Vector((s * 0.67, 0, 0)), 0.155, 0.09, STEEL, (0, 90, 32), metal=0.9, rough=0.3)
            cyl(p + m @ Vector((s * 0.718, 0, 0)), 0.095, 0.008, (0.08, 0.08, 0.1), (0, 90, 32), rough=1)
def Bamboo():
    m = Matrix.Rotation(math.radians(38), 3, "Z")
    for c in ((0, -0.13, 0.11), (0.03, 0.13, 0.11), (-0.02, 0, 0.32)):
        p = m @ Vector(c)
        cyl(p, 0.11, 1.55, (0.72, 0.76, 0.30), (0, 90, 38), rough=0.45)
        for k in (-0.52, -0.12, 0.3, 0.66): cyl(p + m @ Vector((k, 0, 0)), 0.125, 0.04, (0.48, 0.55, 0.18), (0, 90, 38))
        for s in (-1, 1): cyl(p + m @ Vector((s * 0.778, 0, 0)), 0.075, 0.006, END, (0, 90, 38))
    p = m @ Vector((-0.05, 0, 0.22)); cyl(p, 0.28, 0.1, BARK, (0, 90, 38), seg=12)
def crate_(s=0.9):
    h = s / 2
    box((0, 0, h), (s * 0.92, s * 0.92, s * 0.92), WOOD2)
    for x in (-1, 1):
        for y in (-1, 1): box((x * (h - 0.05), y * (h - 0.05), h), (0.11, 0.11, s), WOOD)
    for z in (0.055, s - 0.055):
        for k in (-1, 1):
            box((0, k * (h - 0.04), z), (s, 0.09, 0.11), WOOD); box((k * (h - 0.04), 0, z), (0.09, s, 0.11), WOOD)
    box((0, -h + 0.015, h), (s * 1.02, 0.04, 0.1), END, (0, 45, 0)); box((h - 0.015, 0, h), (0.04, s * 1.02, 0.1), END, (45, 0, 0))
    for y in (-0.22, 0.0, 0.22): box((0, y, s - 0.015), (s * 0.82, 0.2, 0.04), END)
def Crate(): crate_()
def Package():
    box((0, 0, 0.34), (0.95, 0.72, 0.66), CARD, bevel=0.035, rough=0.85)
    box((0, 0, 0.675), (0.97, 0.15, 0.012), TAPE); box((0, -0.362, 0.55), (0.97 if False else 0.15, 0.012, 0.25), TAPE)
    box((0, 0, 0.672), (0.012, 0.73, 0.004), WOOD2)
    box((-0.26, -0.366, 0.3), (0.3, 0.008, 0.2), WHITE)
    for k in range(3): box((-0.26, -0.373, 0.36 - k * 0.055), (0.22 - k * 0.04, 0.004, 0.018), DARK, bevel=0)
    for x in (0.2, 0.34):
        box((x, -0.366, 0.27), (0.035, 0.006, 0.16), RED, bevel=0); cyl((x, -0.366, 0.38), 0.05, 0.006, RED, (90, 0, 0), r2=0.05, seg=3)
def ToolKit():
    box((0, 0, 0.25), (1.05, 0.5, 0.45), RED, bevel=0.06, rough=0.35, metal=0.2)
    box((0, 0, 0.5), (1.09, 0.54, 0.1), (0.66, 0.12, 0.09), bevel=0.04, rough=0.35)
    tube([(-0.28, 0, 0.54), (-0.25, 0, 0.76), (0.25, 0, 0.76), (0.28, 0, 0.54)], 0.05, DARK, 0.4, 0.6)
    for x in (-0.3, 0.3): box((x, -0.28, 0.45), (0.12, 0.05, 0.17), STEEL, rough=0.3, metal=0.9)
def WinchHook():
    pts = [(0.0, 0, 1.0), (0.0, 0, 0.55)]
    for i in range(1, 17):
        a = math.radians(0 - i * 16.0); pts.append((-0.3 + math.cos(a) * 0.3, 0, 0.55 + math.sin(a) * 0.36))
    tube(pts, 0.105, YELLOW, 0.3, 0.6, radii=[1] * 12 + [0.9, 0.75, 0.6, 0.45, 0.3, 0.12])
    ring((0, 0, 1.17), 0.16, 0.065, STEEL, "y", metal=0.9, rough=0.3); cyl((0, 0, 0.93), 0.15, 0.15, DARK, metal=0.8)
def WoodenWedge():
    for dx, dy, yaw in ((-0.2, 0.18, 15), (0.18, -0.2, -22)):
        bm = bmesh.new()
        v = [bm.verts.new(p) for p in ((-0.45, -0.22, 0), (0.45, -0.22, 0), (0.45, -0.22, 0.42), (-0.45, 0.22, 0), (0.45, 0.22, 0), (0.45, 0.22, 0.42))]
        for f in ((0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)): bm.faces.new([v[i] for i in f])
        o = obj("wedge", bm); o.location = (dx, dy, 0); o.rotation_euler = (0, 0, math.radians(yaw)); finish(o, mat(WOOD, 0.7), 0.03)
def Spring():
    pts = [(math.cos(t / 30 * math.tau) * 0.28, math.sin(t / 30 * math.tau) * 0.28, 0.08 + t / 180 * 0.95) for t in range(181)]
    tube(pts, 0.052, (0.42, 0.60, 0.86), 0.25, 0.85)
    for z in (0.04, 1.07): cyl((0, 0, z), 0.36, 0.08, DARK, metal=0.8, rough=0.35)
def PlanksBundle():
    for i, z in enumerate((0, 0.11, 0.22)):
        for y in (-0.29, 0, 0.29):
            m = Matrix.Rotation(math.radians(26), 3, "Z"); p = m @ Vector((R.uniform(-0.04, 0.04), y, z))
            plank(p.x, p.y, p.z, 1.45, 26, WOOD if (i + int(y * 10)) % 2 else WOOD2, 0.27, 0.1)
    m = Matrix.Rotation(math.radians(26), 3, "Z")
    for x in (-0.42, 0.42): box(m @ Vector((x, 0, 0.11)), (0.09, 0.9, 0.36), ROPE, (0, 0, 26), 0.03)
def BridgeKit():
    for i in range(6): box((-0.62 + i * 0.25, 0, 0.14), (0.2, 0.7, 0.08), WOOD if i % 2 else WOOD2)
    for y in (-0.28, 0.28): tube([(-0.78, y, 0.2), (0.78, y, 0.2)], 0.035, ROPE)
    for x in (-0.76, 0.76):
        for y in (-0.33, 0.33): cyl((x, y, 0.36), 0.055, 0.58, BARK)
    for y in (-0.33, 0.33):
        tube([(-0.76, y, 0.62), (-0.38, y, 0.45), (0, y, 0.4), (0.38, y, 0.45), (0.76, y, 0.62)], 0.033, ROPE)
def Hammer():
    tube([(-0.55, 0, 0.0), (0.3, 0, 0.62)], 0.075, WOOD)
    tube([(-0.6, 0, -0.035), (-0.25, 0, 0.215)], 0.095, RED, 0.5)
    box((0.34, 0, 0.66), (0.24, 0.24, 0.62), (0.52, 0.55, 0.62), (0, -54, 0), 0.05, 0.3, 0.9)
    box((0.55, 0, 0.815), (0.27, 0.27, 0.09), STEEL, (0, 36, 0) if False else (0, -54 + 90, 0), 0.02, 0.25, 0.9)
def Pulley():
    ring((0, -0.11, 0.45), 0.34, 0.05, RED, "y"); cyl((0, 0, 0.45), 0.34, 0.12, STEEL, (90, 0, 0), metal=0.85, rough=0.3); ring((0, 0.11, 0.45), 0.34, 0.05, RED, "y")
    for y in (-0.15, 0.15): box((0, y, 0.68), (0.2, 0.05, 0.62), RED, bevel=0.025, rough=0.4)
    cyl((0, 0, 0.45), 0.08, 0.42, DARK, (90, 0, 0), metal=0.8); ring((0, 0, 1.12), 0.14, 0.055, STEEL, "y", metal=0.9, rough=0.3)
    tube([(-0.34, 0, 0.0), (-0.335, 0, 0.45), (-0.24, 0, 0.69), (0, 0, 0.79), (0.24, 0, 0.69), (0.335, 0, 0.45), (0.34, 0, 0.0)], 0.04, ROPE)
def Chain():
    pts = []
    for i in range(9):
        a = math.radians(200 + i * 35); c = (math.cos(a) * 0.45, math.sin(a) * 0.45, 0.06 + i * 0.02)
        t = a + math.pi / 2; flat = i % 2 == 0
        loop = []
        for k in range(24):
            b = k * math.tau / 24; u = math.cos(b) * 0.18; v = math.sin(b) * 0.105
            loop.append((c[0] + math.cos(t) * u - math.sin(t) * (v if flat else 0), c[1] + math.sin(t) * u + math.cos(t) * (v if flat else 0), c[2] + (0 if flat else v)))
        tube(loop, 0.042, (0.66, 0.70, 0.76), 0.3, 0.9, closed=True)
def Battery():
    box((0, 0, 0.32), (0.95, 0.52, 0.6), (0.16, 0.17, 0.2), bevel=0.05, rough=0.45)
    box((0, 0, 0.64), (0.99, 0.56, 0.08), (0.24, 0.26, 0.3), bevel=0.025)
    box((0, -0.265, 0.32), (0.96, 0.012, 0.25), YELLOW)
    for x, col in ((-0.3, RED), (0.3, BLUE)):
        cyl((x, 0, 0.73), 0.085, 0.13, STEEL, metal=0.9, rough=0.3); cyl((x, 0, 0.69), 0.13, 0.04, col)
    box((0.16, -0.275, 0.32), (0.16, 0.008, 0.04), DARK, bevel=0); box((-0.18, -0.275, 0.32), (0.16, 0.008, 0.04), DARK, bevel=0); box((-0.18, -0.276, 0.32), (0.04, 0.008, 0.16), DARK, bevel=0)
def FirstAid():
    box((0, 0, 0.36), (1.0, 0.4, 0.72), WHITE, bevel=0.09, rough=0.35)
    box((0, -0.208, 0.36), (0.4, 0.02, 0.135), RED, bevel=0.006); box((0, -0.208, 0.36), (0.135, 0.022, 0.4), RED, bevel=0.006)
    tube([(-0.2, 0, 0.7), (-0.18, 0, 0.88), (0.18, 0, 0.88), (0.2, 0, 0.7)], 0.05, RED, 0.4)
    for x in (-0.36, 0.36): box((x, -0.2, 0.66), (0.1, 0.05, 0.1), STEEL, metal=0.9, rough=0.3)
def Banana():
    for k, (dy, lift) in enumerate(((-0.2, 0.0), (0.0, 0.06), (0.2, 0.0))):
        pts = []
        for i in range(13):
            t = i / 12; a = math.radians(208 + t * 124)
            pts.append((math.cos(a) * 0.75, dy * math.sin(t * math.pi * 0.62 + 0.25), 0.82 + math.sin(a) * 0.75 + lift))
        tube(pts, 0.12, YELLOW if k != 1 else (1.0, 0.88, 0.22), 0.45, radii=[0.35, 0.62, 0.85, 0.97, 1, 1, 1, 1, 0.97, 0.88, 0.72, 0.52, 0.38])
        sphere(pts[0], 0.05, BARK)
    cyl((0.66, 0.0, 0.5), 0.07, 0.18, (0.45, 0.42, 0.12), (0, 35, 0))
def Lantern():
    cyl((0, 0, 0.09), 0.34, 0.18, RED, r2=0.28, metal=0.4, rough=0.35)
    sphere((0, 0, 0.48), 0.2, (1.0, 0.72, 0.22), (1, 1, 1.45), emit=2.2)
    for i in range(4):
        a = i * math.tau / 4 + 0.6; tube([(math.cos(a) * 0.26, math.sin(a) * 0.26, 0.16), (math.cos(a) * 0.26, math.sin(a) * 0.26, 0.8)], 0.022, DARK, 0.4, 0.8)
    for z in (0.34, 0.62): ring((0, 0, z), 0.265, 0.016, DARK, metal=0.8)
    cyl((0, 0, 0.86), 0.32, 0.12, RED, r2=0.15, metal=0.4, rough=0.35); cyl((0, 0, 0.97), 0.1, 0.1, RED, metal=0.4)
    tube([(-0.29, 0, 0.86), (-0.27, 0, 1.12), (0, 0, 1.26), (0.27, 0, 1.12), (0.29, 0, 0.86)], 0.025, STEEL, 0.3, 0.9)

ITEMS = [Plank, LongPlank, Log, Rope, ScrapMetal, NailsAndBolts, Tyre, Barrel, Tarp, Sandbag, GasCan, Wheel, Cable, Pipe, Bamboo, VineRope, Canvas, Crate, ToolKit,
         WinchHook, WoodenWedge, Spring, PlanksBundle, BridgeKit, Package, Hammer, Jerrycan, Pulley, Chain, Battery, FirstAid, Banana, Lantern]  # index + 1 == ItemId
ELEV = {"Tyre": 16, "Wheel": 14, "Rope": 46, "VineRope": 46, "Cable": 46, "Chain": 55, "Plank": 44, "LongPlank": 46, "Hammer": 14, "WinchHook": 12, "Pulley": 14}
ROLL = {"Plank": -26, "LongPlank": -30, "Log": -16, "Pipe": -24, "Bamboo": -24, "Canvas": -18}
YAW = {"Tyre": 30, "Wheel": 26, "Hammer": 8, "WinchHook": 14, "Pulley": 24, "Banana": 6, "Crate": 32, "Package": 26, "Pipe": -22, "Bamboo": -18, "Log": -26, "Canvas": -24, "Plank": -8, "LongPlank": -6, "PlanksBundle": -16}

def BuildRamp():
    box((0, 0, 0.42), (1.7, 0.8, 0.1), WOOD, rot=(0, -24, 0))
    for x in (-0.5, -0.1, 0.3): box((x, 0, 0.47 + x * 0.445), (0.07, 0.82, 0.05), WOOD2, rot=(0, -24, 0))
    for y in (-0.3, 0.3): box((0.55, y, 0.3), (0.14, 0.12, 0.6), BARK)
def BuildZipline():
    for x, h in ((-0.75, 1.15), (0.75, 0.65)): cyl((x, 0, h / 2), 0.07, h, BARK)
    tube([(-0.75, 0, 1.12), (0.75, 0, 0.62)], 0.028, ROPE)
    ring((0.0, 0, 0.82), 0.1, 0.035, STEEL, metal=0.9)
    tube([(0, 0, 0.74), (0, 0, 0.45)], 0.025, ROPE); box((0, 0, 0.4), (0.36, 0.12, 0.1), RED)
def BuildTowLine():
    tube([(-0.55, 0, 0.35), (-0.2, 0, 0.18), (0.2, 0, 0.18), (0.55, 0, 0.35)], 0.07, ROPE)
    for x in (-0.72, 0.72): ring((x, 0, 0.42), 0.2, 0.06, STEEL, metal=0.9)

def scene_setup():
    s = bpy.context.scene
    s.render.engine = "CYCLES"; s.cycles.samples = 40; s.cycles.use_denoising = True
    try:
        pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = "METAL"; pr.get_devices()
        for d in pr.devices: d.use = True
        s.cycles.device = "GPU"
    except Exception as e: print("cpu render", e)
    s.render.film_transparent = True; s.render.resolution_x = s.render.resolution_y = SIZE * 2
    s.view_settings.view_transform = "Standard"
    s.render.image_settings.file_format = "PNG"; s.render.image_settings.color_mode = "RGBA"
    w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]; bg.inputs["Color"].default_value = (0.55, 0.62, 0.75, 1); bg.inputs["Strength"].default_value = 0.65

def sun(direction, color, energy):
    l = bpy.data.lights.new("s", "SUN"); l.color = color; l.energy = energy; l.angle = math.radians(20)
    o = bpy.data.objects.new("s", l); bpy.context.collection.objects.link(o)
    o.rotation_euler = Vector(direction).to_track_quat("-Z", "Y").to_euler()

def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)

def render(fn, path):
    clear(); fn()
    el, yaw = math.radians(ELEV.get(fn.__name__, 30)), math.radians(YAW.get(fn.__name__, 22))
    fwd = Vector((-math.sin(yaw) * math.cos(el), math.cos(yaw) * math.cos(el), -math.sin(el)))
    rot = fwd.to_track_quat("-Z", "Y") @ Matrix.Rotation(math.radians(ROLL.get(fn.__name__, 0)), 3, "Z").to_quaternion(); right = rot @ Vector((1, 0, 0)); up = rot @ Vector((0, 1, 0))
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); pts = []
    for o in bpy.context.scene.objects:
        if o.type not in ("MESH", "CURVE"): continue
        e = o.evaluated_get(dg); me = e.to_mesh()
        pts += [e.matrix_world @ v.co for v in me.vertices]; e.to_mesh_clear()
    rs = [p.dot(right) for p in pts]; us = [p.dot(up) for p in pts]; fs = [p.dot(fwd) for p in pts]
    mid = right * (min(rs) + max(rs)) / 2 + up * (min(us) + max(us)) / 2 + fwd * (min(fs) + max(fs)) / 2
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = max(max(rs) - min(rs), max(us) - min(us)) / 0.87
    co = bpy.data.objects.new("c", cam); bpy.context.collection.objects.link(co); co.location = mid - fwd * 20; co.rotation_euler = rot.to_euler()
    bpy.context.scene.camera = co
    sun((0.55, 0.6, -0.65), (1.0, 0.93, 0.82), 3.3); sun((-0.8, 0.45, -0.2), (0.72, 0.82, 1.0), 1.0); sun((-0.3, -0.75, -0.55), (1.0, 0.96, 0.9), 1.8)
    bpy.context.scene.render.filepath = path; bpy.ops.render.render(write_still=True)

def load(path):
    im = bpy.data.images.load(path); w, h = im.size
    a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)

def save(a, path):
    h, w = a.shape[:2]; im = bpy.data.images.new("o", w, h, alpha=True); im.pixels.foreach_set(a.astype(np.float32).ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)

def over(top, bottom):
    ta, ba = top[..., 3:], bottom[..., 3:]; oa = ta + ba * (1 - ta)
    rgb = (top[..., :3] * ta + bottom[..., :3] * ba * (1 - ta)) / np.maximum(oa, 1e-5)
    return np.concatenate([rgb, oa], axis=2)

def dilate(alpha, r):
    out = alpha.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx * dx + dy * dy <= r * r + 1: out = np.maximum(out, np.roll(np.roll(alpha, dy, 0), dx, 1))
    return out

def style(a):
    """supersample down to SIZE, dark outline, soft drop shadow (rows run bottom-up in Blender pixel buffers)."""
    p = a.copy(); p[..., :3] *= p[..., 3:]
    p = (p[0::2, 0::2] + p[1::2, 0::2] + p[0::2, 1::2] + p[1::2, 1::2]) / 4
    p[..., :3] /= np.maximum(p[..., 3:], 1e-5)
    al = p[..., 3]
    line = np.zeros_like(p); line[..., :3] = (0.07, 0.045, 0.03); line[..., 3] = np.clip(dilate(al, 3), 0, 1) * 0.95
    sh = np.roll(np.roll(dilate(al, 3), -8, 0), 3, 1)
    for _ in range(10): sh = (sh + np.roll(sh, 1, 0) + np.roll(sh, -1, 0) + np.roll(sh, 1, 1) + np.roll(sh, -1, 1)) / 5
    shadow = np.zeros_like(p); shadow[..., 3] = sh * 0.5
    return over(p, over(line, shadow))

def main():
    if "build" in sys.argv:  # build pieces that would otherwise share a material's picture
        os.makedirs(OUT, exist_ok=True); scene_setup()
        for fn in (BuildRamp, BuildZipline, BuildTowLine):
            path = os.path.join(OUT, fn.__name__.replace("Build", "Build_") + ".png"); render(fn, path); save(style(load(path)), path)
        return
    only = [int(x) for x in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    os.makedirs(OUT, exist_ok=True); scene_setup()
    for i, fn in enumerate(ITEMS):
        if only and i + 1 not in only: continue
        path = os.path.join(OUT, "%d.png" % (i + 1)); render(fn, path); save(style(load(path)), path)
    cols = 8; rows = (len(ITEMS) + cols - 1) // cols
    sheet = np.zeros((rows * SIZE, cols * SIZE, 4), np.float32); sheet[...] = (0.16, 0.19, 0.23, 1)
    for i in range(len(ITEMS)):
        f = os.path.join(OUT, "%d.png" % (i + 1))
        if not os.path.exists(f): continue
        y, x = (rows - 1 - i // cols) * SIZE, (i % cols) * SIZE
        sheet[y:y + SIZE, x:x + SIZE] = over(load(f), sheet[y:y + SIZE, x:x + SIZE])
    os.makedirs(os.path.join(ROOT, "Logs"), exist_ok=True); save(sheet, os.path.join(ROOT, "Logs/item_icons_sheet.png"))

main()
