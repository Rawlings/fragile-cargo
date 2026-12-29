"""Own_Desert_* railway-halt + camp set pieces (lane CAMPS, 2026-12-15): derelict steam locomotive, open wagon, box wagon, signal post, laundry line, well, signal-fire brazier,
camel-less 'camel saddle pile', sand board stack. Rails/length along Blender Y (= Unity +Z). Origin = footprint centre on the ground.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_railway.py"""
import sys, os, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from mathutils import Vector
from props_desert import B, tube
from props_oasis import bx, pole, cloth, PAL  # registers oasis palette roles


def wheel(b, x, y, r, seg=10):
    rings = tube(b, [(x - 0.11, y, r), (x + 0.11, y, r)], [r, r], seg=seg, tip=False, up=(0, 1, 0))
    for ring in (rings[0], rings[-1][::-1]):
        try: b.faces.new(ring)
        except ValueError: pass


def loco():
    """Derelict locomotive: boiler, cab, funnel, cow-catcher, 6 wheels; rust + soot; one side panel missing."""
    b = B(); ru = b.get("RustMetal"); wd = b.get("WoodDark"); sd = b.get("StoneDark"); t = b.get("Teal")
    bx(sd, (0, 0, 0.75), (2.0, 7.6, 0.3))
    tube(ru, [(0, -1.2, 1.9), (0, 0.4, 1.9), (0, 2.8, 1.85)], [0.95, 0.95, 0.9], seg=10, tip=False)
    bx(t, (0, 2.9, 1.9), (1.9, 0.15, 1.9))                                   # smokebox door
    tube(sd, [(0, 2.4, 2.7), (0, 2.4, 3.9)], [0.35, 0.55], seg=8, tip=False)  # funnel
    tube(ru, [(0, 0.6, 2.8), (0, 0.6, 3.3)], [0.3, 0.2], seg=8)              # dome
    bx(wd, (0, -2.6, 2.4), (2.3, 2.6, 2.6)); bx(ru, (0, -2.6, 3.85), (2.6, 3.0, 0.2))   # cab + roof
    bx(sd, (-1.16, -2.6, 2.6), (0.05, 1.4, 1.1))                             # window blank
    bx(ru, (0, 3.9, 0.9), (1.5, 0.9, 0.8), taper=0.4, rx=0.0)                # cow catcher
    for y in (-2.4, -0.6, 1.6, 2.4):
        for x in (-0.95, 0.95): wheel(ru, x, y, 0.62 if y < 2 else 0.45)
    bx(ru, (-1.1, 0.2, 1.1), (0.12, 4.0, 0.2))
    return b.finish("loco")


def wagon_open():
    b = B(); wd = b.get("CanvasDark"); ru = b.get("RustMetal"); st = b.get("Stone")
    bx(ru, (0, 0, 0.7), (2.3, 6.4, 0.25))
    for s in (-1, 1): bx(wd, (s * 1.1, 0, 1.35), (0.14, 6.2, 1.1), ry=0.0)
    bx(wd, (0, 3.1, 1.35), (2.2, 0.14, 1.1)); bx(wd, (0.2, -3.1, 1.2), (2.2, 0.14, 0.9), rx=0.25)  # one end falling out
    for y in (-2.1, 2.1):
        for x in (-0.95, 0.95): wheel(ru, x, y, 0.45)
    for i in range(5): bx(st, (-0.4 + i * 0.2, -0.5 + i * 0.5, 1.5), (0.8, 0.7, 0.4), rot=i)  # spilled rock load
    return b.finish("wagon")


def wagon_box():
    b = B(); wd = b.get("Rug"); ru = b.get("RustMetal"); cr = b.get("Canvas")
    bx(ru, (0, 0, 0.7), (2.4, 6.6, 0.25))
    bx(wd, (0, 0, 2.05), (2.3, 6.2, 2.5)); bx(ru, (0, 0, 3.4), (2.5, 6.4, 0.2), ry=0.04)
    bx(cr, (1.17, 0.4, 1.9), (0.06, 1.6, 1.8))                               # open door gap (dark inside)
    for y in (-2.2, 2.2):
        for x in (-0.95, 0.95): wheel(ru, x, y, 0.45)
    return b.finish("wagonbox")


def signal():
    b = B(); ru = b.get("RustMetal"); wd = b.get("WoodDark"); st = b.get("Stripe")
    pole(wd, (0, 0, 0), (0, 0, 5.2), 0.12, seg=6)
    bx(ru, (0.45, 0, 4.8), (1.1, 0.12, 0.45), rot=0.0); bx(st, (0.85, 0, 4.8), (0.3, 0.14, 0.4))
    bx(ru, (0, 0, 0.3), (0.8, 0.8, 0.6), taper=0.6)
    return b.finish("signal")


def laundry():
    """Two posts + a washing line with 5 pieces of cloth (x = 5 m span)."""
    b = B(); wd = b.get("WoodDark"); cs = [b.get("Canvas"), b.get("Rug"), b.get("Teal"), b.get("Stripe"), b.get("CanvasDark")]
    for x in (-2.5, 2.5): pole(wd, (x, 0, 0), (x, 0, 2.4), 0.07, seg=5)
    pole(wd, (-2.5, 0, 2.3), (2.5, 0, 2.2), 0.015, seg=3)
    for i in range(5):
        x = -2 + i * 1.0
        cloth(cs[i], [(x - 0.35, 0, 2.2), (x + 0.35, 0, 2.2), (x + 0.4, 0.05, 1.3 + 0.1 * (i % 2)), (x - 0.4, 0.05, 1.3)], sag=0.05)
    return b.finish("laundry")


def well():
    b = B(); st = b.get("Stone"); wd = b.get("WoodDark"); ru = b.get("RustMetal")
    tube(st, [(0, 0, 0), (0, 0, 0.9)], [1.1, 1.0], seg=10, tip=False)
    for x in (-1.0, 1.0): pole(wd, (x, 0, 0), (x * 0.9, 0, 2.6), 0.08, seg=5)
    pole(wd, (-0.9, 0, 2.5), (0.9, 0, 2.5), 0.07, seg=5); bx(ru, (0, 0, 1.7), (0.4, 0.4, 0.5))
    return b.finish("well")


def brazier():
    """Signal-fire brazier on tripod legs with a fire-coloured heap."""
    b = B(); ru = b.get("RustMetal"); wd = b.get("WoodDark"); st = b.get("Stripe")
    for a in range(3):
        an = a * 2.094; pole(ru, (math.cos(an) * 0.6, math.sin(an) * 0.6, 0), (0, 0, 1.1), 0.05, seg=4)
    tube(ru, [(0, 0, 1.1), (0, 0, 1.4)], [0.35, 0.5], seg=8, tip=False)
    for i in range(4): bx(wd, (0.1 * i - 0.15, 0.05 * i, 1.5), (0.7, 0.12, 0.12), rot=i * 0.9)
    tube(st, [(0, 0, 1.45), (0, 0, 2.1)], [0.32, 0.02], seg=6, tip=False)
    return b.finish("brazier")


def sandboards():
    b = B(); wd = b.get("WoodDark"); cr = b.get("Canvas")
    for i in range(6): bx(wd if i % 2 else cr, (0.03 * (i % 3), 0.0, 0.07 + i * 0.1), (0.5, 2.0, 0.08), rot=0.05 * i)
    return b.finish("boards")


def saddles():
    b = B(); wd = b.get("WoodDark"); ru = b.get("Rug"); cr = b.get("CanvasDark")
    for i in range(3): bx(ru, (i * 0.9 - 0.9, 0, 0.18), (0.8, 1.1, 0.35), rot=i * 0.4)
    bx(cr, (0, 0.9, 0.2), (1.6, 0.7, 0.4)); bx(wd, (0.2, -1.0, 0.1), (1.6, 0.14, 0.14), rot=0.3)
    return b.finish("saddles")


A = {"Own_Desert_Locomotive_01": loco, "Own_Desert_WagonOpen_01": wagon_open, "Own_Desert_WagonBox_01": wagon_box, "Own_Desert_Signal_01": signal,
     "Own_Desert_Laundry_01": laundry, "Own_Desert_Well_01": well, "Own_Desert_Brazier_01": brazier, "Own_Desert_SandBoards_01": sandboards, "Own_Desert_Saddles_01": saddles}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Desert")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
