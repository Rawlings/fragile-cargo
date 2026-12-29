"""Harbour delivery pad: a timber landing with a stone kerb, worn painted edge line, stacked crates, rope coils and mooring bollards. No flags, poles or text.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_pad.py
Origin: deck surface level, centre. Outer edge of the kerb is the 10 m delivery footprint (AmazonLayout.DeliveryPadSize). Back (shed side) is +Y.
Everything a wheel can reach inside the footprint stays under 7 cm; crates and bollards stand outside it on the back corners. Visual only, no collider."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
from props_raft import tube
from props_landing import crate

rnd = random.Random(7)
H = 5.0            # half footprint
KERB = 0.42        # stone kerb width
IN = H - KERB


def planks():
    """Boards along X, each run broken into two or three lengths, nail heads at the butt joints; a dark bed shows through the seams."""
    C.box("Bed", "Dark", (0, 0, -0.015), (2 * IN, 2 * IN, 0.02), bevel=0)
    n = 22
    w = 2 * IN / n
    for i in range(n):
        y = -IN + w * (i + 0.5)
        cuts = sorted(rnd.uniform(-IN + 1.2, IN - 1.2) for _ in range(rnd.choice((1, 1, 2))))
        xs = [-IN] + cuts + [IN]
        for a, b in zip(xs, xs[1:]):
            if b - a < 0.3: continue
            role = rnd.choice(("Wood", "Wood", "DeadWood", "DeadWood", "WoodDark"))
            top = 0.018 + rnd.uniform(-0.004, 0.006)
            C.box("Board", role, ((a + b) / 2, y, top / 2 - 0.005), (b - a - 0.025, w - 0.028, top + 0.01), bevel=0.006)
            for x in (a + 0.12, b - 0.12):
                for dy in (-0.1, 0.1):
                    C.cylinder("Nail", "Dark", (x, y + dy, top + 0.002), 0.022, 0.006, seg=6, bevel=0)


def kerb():
    """Dressed stone blocks of uneven length and tone around the edge."""
    for side in range(4):
        a = -H
        end = H - KERB
        while a < end - 0.05:
            length = min(rnd.uniform(0.6, 1.25), end - a)
            if end - a - length < 0.35: length = end - a
            top = 0.045 + rnd.uniform(-0.006, 0.012)
            mid, off = a + length / 2, H - KERB / 2
            pos = [(mid, -off), (off, mid), (-mid, off), (-off, -mid)][side]
            size = (length - 0.035, KERB - 0.03) if side % 2 == 0 else (KERB - 0.03, length - 0.035)
            C.box("Kerb", "Rock", (pos[0], pos[1], (top - 0.03) / 2), (size[0], size[1], top + 0.03), bevel=0.018)
            if rnd.random() < 0.16:
                C.box("KerbMoss", "Moss", (pos[0] + rnd.uniform(-0.1, 0.1), pos[1] + rnd.uniform(-0.05, 0.05), top + 0.001), (0.22, 0.16, 0.004), bevel=0, rot=(0, 0, rnd.uniform(0, 3)))
            a += length


def paint():
    """A hand-painted line inside the kerb, flaked away in patches: short slivers per board with gaps and ragged widths, plus heavier corner brackets."""
    def stroke(x0, y0, x1, y1, width, keep):
        length = math.hypot(x1 - x0, y1 - y0)
        ux, uy = (x1 - x0) / length, (y1 - y0) / length
        d = 0.0
        while d < length:
            seg = min(rnd.uniform(0.3, 1.1), length - d)
            if rnd.random() < keep:
                # two or three thin slivers instead of one slab, so the wood grain shows through
                for k in range(3):
                    if rnd.random() < 0.18: continue
                    off = (k - 1) * width / 3 + rnd.uniform(-0.008, 0.008)
                    ln = seg * rnd.uniform(0.7, 1.0)
                    cx = x0 + ux * (d + seg / 2) - uy * off
                    cy = y0 + uy * (d + seg / 2) + ux * off
                    C.box("Paint", "Cream", (cx, cy, 0.027), (ln if ux else width / 3.3, ln if uy else width / 3.3, 0.004), bevel=0)
            d += seg + 0.005
    q = IN - 0.3
    for s in (-1, 1):
        stroke(-q, s * q, q, s * q, 0.2, 0.86)
        stroke(s * q, -q, s * q, q, 0.2, 0.86)
    b = q - 0.34
    for sx in (-1, 1):
        for sy in (-1, 1):
            stroke(sx * b, sy * b, sx * (b - 1.0), sy * b, 0.22, 0.95)
            stroke(sx * b, sy * b, sx * b, sy * (b - 1.0), 0.22, 0.95)


def coil(x, y, turns=4, r=0.42):
    pts = []
    n = turns * 14
    for i in range(n + 1):
        t = i / n
        a = t * turns * math.tau
        rr = r * (1.0 - 0.45 * t)
        pts.append((x + math.cos(a) * rr, y + math.sin(a) * rr, 0.055 + 0.035 * t))
    pts.append((x + r + 0.45, y - 0.25, 0.05))
    tube("Coil", "Rope", pts, 0.042, seg=5)


def bollard(x, y):
    C.cylinder("Bollard", "WoodDark", (x, y, 0.3), 0.17, 0.62, seg=10, bevel=0.015)
    C.cylinder("Cap", "Metal", (x, y, 0.63), 0.19, 0.07, seg=10, bevel=0.01)
    for z in (0.3, 0.37, 0.44):
        tube("Wrap", "Rope", [(x + math.cos(k / 12 * math.tau) * 0.195, y + math.sin(k / 12 * math.tau) * 0.195, z) for k in range(13)], 0.033, seg=4)


def pad():
    planks(); kerb(); paint()
    # back corners, outside the footprint: the delivered-goods stacks
    for sx in (-1, 1):
        crate(sx * 5.62, 3.9, 0.0, 0.84, sx * 0.14)
        crate(sx * 5.68, 3.02, 0.0, 0.68, -sx * 0.22, "DeadWood")
        crate(sx * 5.64, 3.72, 0.84, 0.6, -sx * 0.3, "DeadWood")
        coil(sx * 5.72, 1.6)
        for y in (-4.2, -0.6):
            bollard(sx * 5.55, y)
        # a slack mooring line lying between the bollards
        tube("Line", "Rope", [(sx * 5.55, -4.0, 0.3), (sx * 5.72, -3.4, 0.05), (sx * 5.45, -2.4, 0.045), (sx * 5.68, -1.4, 0.045), (sx * 5.55, -0.8, 0.3)], 0.036, seg=5)
    coil(-4.0, 5.5, 3, 0.34)
    o = C.join_all("pad")
    # a flat pad seen from above: 20k tris was waste (tri budget). Planar dissolve of the bevelled planks, then a mild collapse; materials/UVs survive, silhouette kept
    import bpy
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    m = o.modifiers.new("dp", 'DECIMATE'); m.decimate_type = 'DISSOLVE'; m.angle_limit = math.radians(4.0); bpy.ops.object.modifier_apply(modifier=m.name)
    m = o.modifiers.new("dc", 'DECIMATE'); m.decimate_type = 'COLLAPSE'; m.ratio = 0.4; m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier=m.name)
    return o


if __name__ == "__main__":
    C.ground = lambda o: None   # keep the authored origin (deck surface, pad centre)
    C.run_assets({"Own_Prop_DeliveryPad": pad}, "Pad")
