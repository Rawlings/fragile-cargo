"""D-raft-7 sweep oar station: a forked timber thole post with a long steering oar resting in it (grip inboard at -X, blade outboard and down at +X).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_sweepoar.py
Origin = foot of the post on the deck top. Roles: Wood WoodDark Rope Orange. Visual only; loaded from Resources at runtime."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import common as C
from mathutils import Vector

PIVOT = Vector((0, 0, 1.08))


def bar(name, role, a, b, radius, seg=10):
    a, b = Vector(a), Vector(b); d = b - a
    o = C.cylinder(name, role, (0, 0, 0), radius, d.length, seg=seg, bevel=0.008)
    o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); o.location = (a + b) / 2
    return o


def oar():
    C.cylinder("Foot", "WoodDark", (0, 0, 0.07), 0.2, 0.14, seg=10, bevel=0.015)
    C.cylinder("Post", "WoodDark", (0, 0, 0.52), 0.11, 0.9, seg=10, bevel=0.012)
    C.cylinder("Collar", "Rope", (0, 0, 0.9), 0.135, 0.12, seg=10, bevel=0.01)
    for s in (-1, 1): bar("Tine", "WoodDark", (0, s * 0.05, 0.95), (0, s * 0.11, 1.24), 0.04)
    along = Vector((3.1, 0, -1.55)).normalized()
    grip = PIVOT - along * 0.95; neck = PIVOT + along * 2.7
    bar("Shaft", "Wood", grip, neck, 0.062)
    bar("Grip", "Rope", grip, grip + along * 0.34, 0.078)
    bar("Lash", "Rope", PIVOT - along * 0.14, PIVOT + along * 0.14, 0.084)
    pitch = -along.to_track_quat('X', 'Z').to_euler().y
    mid = neck + along * 0.5
    C.box("Blade", "Wood", mid, (1.15, 0.07, 0.4), bevel=0.025, rot=(0, -pitch, 0))
    C.box("Stripe", "Orange", mid + along * 0.3, (0.22, 0.085, 0.41), bevel=0.012, rot=(0, -pitch, 0))
    return C.join_all("Own_SweepOar")


if __name__ == "__main__":
    C.reset(); o = oar()
    bpy.context.view_layer.update(); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    print("ASSET", C.report(o))
    C.export_fbx(f"{C.root()}/Assets/_Project/Resources/Raft/Own_SweepOar.fbx")
    C.render_sheet(f"{C.root()}/Logs/blender/Raft/Own_SweepOar.png", res=320, target=(1.2, 0, 0.5), dist=6)
