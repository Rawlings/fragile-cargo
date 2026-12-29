"""Amazon bridges (owner order: no code-built art on what the player drives over). Run:
  ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_bridges.py [-- C1 C2 C3]
Builds Own_Bridge_<tag> (Own/Bridge/) from Tools/blender/bridge_specs.json (dumped by AmazonWaterBridges.DumpBridgeSpec: length, deck width, gap, bed depth, anchors), in the
bridge's local frame exactly like the old code-built BridgeArt mesh (Unity x across, y up from the deck, z along the road), so the deck / rail / apron colliders, the clearance
audit and NetworkedBuildPiece (which adopt the child named "BridgeArt") are untouched. Port + upgrade of Art/World/BridgeArt.cs: individual hand-nailed deck boards with gaps and
nail heads, 10-sided tapered bark logs with cut-end grain, rope lashings, bolted iron abutments, torn splintered stubs, suspension towers + sagging cables.
Slots: 0 Plank, 1 Log, 2 Iron, 3 Splinter, 4 Rope (the builder maps these onto the Bridge_* materials). Blender is Z-up: (x, y, z)_unity -> (x, z, y)_blender."""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import common as C
from mathutils import Vector, Quaternion, Euler

SLOTS = ["Plank", "Log", "Iron", "Splinter", "Rope"]
TILE = 1.1
PAL = dict(Plank=(0.55, 0.42, 0.28), Log=(0.36, 0.26, 0.17), Iron=(0.16, 0.14, 0.13), Splinter=(0.82, 0.68, 0.46), Rope=(0.62, 0.50, 0.32))


class Buf:
    def __init__(self): self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.new("UVMap")


def U(v): return Vector((v[0], v[2], v[1]))          # unity -> blender


def face(b, vs, uvs, smooth, slot):
    try: f = b.bm.faces.new(vs)
    except ValueError: return None
    f.smooth = smooth; f.material_index = slot
    for l, uv in zip(f.loops, uvs): l[b.uv].uv = uv
    return f


def box(bufs, slot, centre, size, rot=None, tile=TILE):
    """Unity-space oriented box; flat faces with metre UVs (grain along local z)."""
    b = bufs[slot]; q = rot or Quaternion()
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
    c = Vector(centre)
    def P(sx, sy, sz): return U(c + q @ Vector((sx * hx, sy * hy, sz * hz)))
    corners = {(sx, sy, sz): b.bm.verts.new(P(sx, sy, sz)) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)}
    V = lambda sx, sy, sz: corners[(sx, sy, sz)]
    # (verts in outward order for the unity frame; blender flip of y/z swaps handedness so reverse the order)
    quads = [((-1, 1, -1), (1, 1, -1), (1, 1, 1), (-1, 1, 1), "xz"),        # top
             ((-1, -1, 1), (1, -1, 1), (1, -1, -1), (-1, -1, -1), "xz"),    # bottom
             ((1, -1, -1), (1, -1, 1), (1, 1, 1), (1, 1, -1), "zy"),        # +x
             ((-1, -1, 1), (-1, -1, -1), (-1, 1, -1), (-1, 1, 1), "zy"),    # -x
             ((1, -1, 1), (-1, -1, 1), (-1, 1, 1), (1, 1, 1), "xy"),        # +z
             ((-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1), "xy")]    # -z
    for a, bb, cc, d, kind in quads:
        vs = [V(*a), V(*bb), V(*cc), V(*d)]
        def uvm(k):
            x, y, z = k[0] * hx, k[1] * hy, k[2] * hz
            return (x, z) if kind == "xz" else (z, y) if kind == "zy" else (x, y)
        uvs = [(uvm(k)[0] / tile, uvm(k)[1] / tile) for k in (a, bb, cc, d)]
        face(b, vs[::-1], uvs[::-1], False, slot)


def prism(bufs, slot, a, bpt, r, n, taper=0.9, rnd=None, end_slot=None, cap_a=True, cap_b=True, tile=1.3):
    """Tapered round member from a to bpt (unity space): n sides, a touch of radius jitter, bark UVs (u round, v metres along), cut-end caps."""
    a = Vector(a); bpt = Vector(bpt); d = bpt - a; ln = d.length
    if ln < 1e-4: return
    d /= ln
    helper = Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))
    u = d.cross(helper).normalized(); v = d.cross(u).normalized()
    b = bufs[slot]; rj = [1 + (rnd.uniform(-0.07, 0.07) if rnd else 0) for _ in range(n)]
    segs = max(1, int(ln / 1.6)) if ln > 2.0 else 1                      # a mid ring on long members so the bark can bend
    rings = []
    ph = rnd.uniform(0, 1) if rnd else 0
    for k in range(segs + 1):
        t = k / segs; rr = r * (1 - (1 - taper) * t) * (1.0 if k in (0, segs) else 1.0 + (rnd.uniform(-0.04, 0.04) if rnd else 0))
        off = (u * math.sin(t * 3 + ph) + v * math.cos(t * 2 + ph)) * (0.012 * ln ** 0.5 if rnd and ln > 1.5 else 0)
        rings.append([b.bm.verts.new(U(a + d * ln * t + off + (u * math.cos(i / n * math.tau) + v * math.sin(i / n * math.tau)) * rr * rj[i])) for i in range(n)])
    circ = math.tau * r
    for k in range(segs):
        for i in range(n):
            i2 = (i + 1) % n
            vs = [rings[k][i], rings[k + 1][i], rings[k + 1][i2], rings[k][i2]]
            uvs = [(i / n * circ / tile, ln * k / segs / tile), (i / n * circ / tile, ln * (k + 1) / segs / tile), ((i + 1) / n * circ / tile, ln * (k + 1) / segs / tile), ((i + 1) / n * circ / tile, ln * k / segs / tile)]
            face(b, vs[::-1], uvs[::-1], True, slot)
    es = slot if end_slot is None else end_slot
    for ring, flip, on in ((rings[0], False, cap_a), (rings[-1], True, cap_b)):
        if not on: continue
        eb = bufs[es]
        c = sum((Vector(vv.co) for vv in ring), Vector()) / n
        cv = [eb.bm.verts.new(vv.co) for vv in ring]
        uvs = [(0.5 + 0.5 * math.cos(i / n * math.tau), 0.5 + 0.5 * math.sin(i / n * math.tau)) for i in range(n)]
        face(eb, cv if flip else cv[::-1], uvs if flip else uvs[::-1], False, es)


def bolt(bufs, at, direction):
    d = Vector(direction)
    prism(bufs, 2, Vector(at) + d * 0.06, Vector(at) + d * 0.11, 0.11, 8, taper=1.0)
    prism(bufs, 2, Vector(at) + d * 0.11, Vector(at) + d * 0.19, 0.06, 6, taper=0.85)


def lash(bufs, p, d, r, length=0.14):
    """Rope lashing: a fat short band round a member at p running along d."""
    d = Vector(d).normalized()
    prism(bufs, 4, Vector(p) - d * length / 2, Vector(p) + d * length / 2, r + 0.022, 8, taper=1.0, tile=0.3)


def cable(bufs, rnd, frm, dirz, radius, drop):
    p = Vector(frm)
    for k in range(1, 5):
        u = k / 4
        q = Vector((frm[0] + rnd.uniform(-0.075, 0.075), frm[1] - drop * u * (0.6 + 0.4 * u), frm[2] + dirz * 0.9 * math.sin(u * 1.2)))
        prism(bufs, 4, p, q, radius, 5, taper=1.0, tile=0.25)
        p = q


def build(spec):
    rnd = random.Random(spec["seed"])
    bufs = [Buf() for _ in SLOTS]
    length, dw, top, gap, bed = spec["length"], spec["deckWidth"], spec["deckTop"], spec["gapHalf"], spec["bedDepth"]
    susp, railH = spec["suspension"], spec["railH"]
    hl, hw = length / 2, dw / 2; bedY = top - bed; broken = gap > 0
    pieces = [(-hl, -gap), (gap, hl)] if broken else [(-hl, hl)]
    R = rnd.random

    def rq(a=0, b=0, c=0): return Quaternion(Euler((math.radians(a), math.radians(b), math.radians(c)), 'XYZ'))

    for pi, (z0, z1) in enumerate(pieces):
        ln = z1 - z0; zc = (z0 + z1) / 2
        box(bufs, 1, (0, top - 0.1, zc), (dw, 0.14, ln))                       # dark under-slab: the gaps between boards read as shadow
        nb = int(round(ln / 0.31))
        for b in range(nb):                                                    # individual nailed boards, slightly mismatched
            z = z0 + (b + 0.5) * ln / nb; w = ln / nb - 0.035 - R() * 0.03
            hgt = 0.05 + R() * 0.012
            box(bufs, 0, ((R() - 0.5) * 0.08, top - 0.012 + hgt / 2 - 0.004, z), (dw - 0.06 - R() * 0.1, hgt, w), rq((R() - 0.5) * 1.5, (R() - 0.5) * 1.2, (R() - 0.5) * 1.4))
        for s in range(3):                                                     # three stringer logs under the deck
            x = (s - 1) * (hw - 0.45)
            a = z0 - (1.2 if z0 <= -hl + 0.01 else 0); b2 = z1 + (1.2 if z1 >= hl - 0.01 else 0)
            if broken and pi == 0: b2 += 0.15 + R() * 0.5
            if broken and pi == 1: a -= 0.15 + R() * 0.2 - (1.0 if s == 1 else 0)
            prism(bufs, 1, (x, top - 0.34, a), (x, top - 0.34, b2), 0.17, 10, rnd=rnd, end_slot=0)
        for side in (-1, 1):                                                   # deck-edge kerb log: a low rubbing rail, reads as a bridge
            prism(bufs, 1, (side * (hw - 0.04), top + 0.05, z0), (side * (hw - 0.04), top + 0.05, z1), 0.07, 7, rnd=rnd, end_slot=0)
        bents = 0 if susp else max(2, int(round(ln / 3.4)))
        for k in range(bents):
            z = z0 + 0.5 + (ln - 1.0) * (0.5 if bents == 1 else k / (bents - 1)); xo = hw - 0.55
            lean = (R() - 0.5) * 0.25; yTop = top - 0.62
            prism(bufs, 1, (-xo - lean, bedY, z), (-xo, yTop, z), 0.21, 9, taper=0.85, rnd=rnd, end_slot=0)
            prism(bufs, 1, (xo + lean, bedY, z), (xo, yTop, z), 0.21, 9, taper=0.85, rnd=rnd, end_slot=0)
            prism(bufs, 1, (-xo - 0.3, yTop - 0.1, z + 0.02), (xo + 0.3, yTop - 0.1, z + 0.02), 0.13, 8, rnd=rnd, end_slot=0)
            prism(bufs, 1, (-xo - lean * 2, yTop - 1.7, z + 0.12), (xo, yTop - 0.15, z + 0.12), 0.08, 7, rnd=rnd, end_slot=0)
            for sx in (-1, 1):
                lash(bufs, (sx * xo, yTop - 0.1, z), (0, 0, 1), 0.13)
                bolt(bufs, (sx * xo, yTop - 0.1, z - 0.2), (0, 0, -1))
        posts = 0 if susp else max(2, int(round(ln / 2.2)) + 1)
        for side in (-1, 1):
            x = side * (hw - 0.14); prev = None
            for p in range(posts):
                z = z0 + 0.18 + (ln - 0.36) * p / (posts - 1); lean = (R() - 0.5) * 0.18
                foot = Vector((x, top, z)); head = Vector((x + lean, top + railH - R() * 0.12, z))
                prism(bufs, 1, foot, head, 0.075 * math.sqrt(railH), 8, taper=0.85, rnd=rnd, end_slot=0)
                if prev is not None and not (broken and pi == 0 and p == posts - 1 and side > 0):
                    for rr in range(2):
                        h = 0.5 if rr == 0 else 0.93
                        a = Vector((prev.x, top + h * (prev.y - top), prev.z)); bb = Vector((head.x, top + h * (head.y - top) - 0.03, head.z))
                        mid = (a + bb) / 2 - Vector((0, 0.045, 0))              # rails sag between posts
                        prism(bufs, 1, a, mid, 0.04, 6, taper=1.0, rnd=rnd, end_slot=0); prism(bufs, 1, mid, bb, 0.04, 6, taper=1.0, rnd=rnd, end_slot=0)
                        lash(bufs, bb, (0, 0, 1), 0.075 * math.sqrt(railH) * 0.9)
                prev = head
    if broken: torn_edges(bufs, rnd, dw, hw, top, gap)
    if broken: abutments(bufs, hw, top, gap)
    if susp: suspension(bufs, rnd, hl, hw, top, gap, railH, spec)
    return bufs


def torn_edges(bufs, rnd, dw, hw, top, gap):
    R = rnd.random
    def rq(a, b, c): return Quaternion(Euler((math.radians(a), math.radians(b), math.radians(c)), 'XYZ'))
    for e in (-1, 1):
        edge = e * gap; x = -dw / 2
        while x < dw / 2 - 0.1:
            w = min(0.28 + R() * 0.3, dw / 2 - x); ln = 0.05 + R() * 0.1 if R() < 0.3 else 0.2 + R() * 0.5
            q = rq(-e * (3 + R() * 14), (R() - 0.5) * 8, (R() - 0.5) * 8)
            root = Vector((x + w / 2, top - 0.07, edge)); d = q @ Vector((0, 0, -e))
            box(bufs, 0, root + d * (ln / 2 - 0.05), (w - 0.04, 0.13, ln + 0.1), q)
            for sp in range(3):                                                  # splinters
                sl = 0.08 + R() * 0.26; sw = (w - 0.06) / 3
                at = root + d * ln + Vector(((sp - 1) * sw, (R() - 0.5) * 0.08, 0))
                qs = q @ rq((R() - 0.5) * 16, (R() - 0.5) * 14, 0)
                box(bufs, 3, at + qs @ Vector((0, 0, -e * sl * 0.2)), (sw * 0.7, 0.07, sl * 0.4), qs)
                box(bufs, 3, at + qs @ Vector((0, 0, -e * sl * 0.6)), (sw * 0.3, 0.04, sl * 0.5), qs)
            x += w
        for h in range(6):                                                       # boards hanging by one nail
            bx = -hw + 0.5 + (2 * hw - 1.0) * (h + R() * 0.7) / 6; ln = 0.6 + R() * R() * 2.2
            tilt = math.radians(8 + R() * 30)
            d = Vector(((R() - 0.5) * 0.5, -math.cos(tilt), -e * math.sin(tilt))).normalized()
            q = d.to_track_quat('Z', 'Y')
            pivot = Vector((bx, top - 0.2, edge))
            box(bufs, 0, pivot + d * (ln / 2), (0.2 + R() * 0.14, 0.05, ln), q)
            box(bufs, 3, pivot + d * (ln + 0.07), (0.07, 0.035, 0.16), q)
        for side in (-1, 1):
            cable(bufs, rnd, (side * (hw - 0.14), top + 0.55, e * (gap + 0.25)), -e * 0.5, 0.05, (6.5 if gap > 2 else 4.5) + R())


def abutments(bufs, hw, top, gap):
    xo = hw - 0.7
    for e in (-1, 1):
        z = e * (gap + 1.1); yLow = top - 6.4
        for sx in (-1, 1):
            prism(bufs, 1, (sx * (xo + 0.15), yLow, z), (sx * xo, top - 0.35, z), 0.2, 10, taper=0.9, end_slot=0)
            a = Vector((sx * xo, top - 3.6, z)); b = Vector((sx * (xo - 0.2), top - 0.75, z + e * 2.3))
            prism(bufs, 1, a, b, 0.1, 7, taper=1.0, end_slot=0)
            bolt(bufs, a, (sx, 0, 0)); bolt(bufs, b, (sx, 0, 0))
        p0 = Vector((-xo, top - 1.3, z)); p1 = Vector((xo, top - 4.6, z)); p2 = Vector((xo, top - 1.3, z)); p3 = Vector((-xo, top - 4.6, z))
        prism(bufs, 1, p0, p1, 0.09, 7, taper=1.0, end_slot=0); prism(bufs, 1, p2, p3, 0.09, 7, taper=1.0, end_slot=0)
        prism(bufs, 1, (-xo - 0.2, top - 4.7, z), (xo + 0.2, top - 4.7, z), 0.13, 8, end_slot=0)
        prism(bufs, 1, (-xo - 0.2, top - 1.15, z), (xo + 0.2, top - 1.15, z), 0.13, 8, end_slot=0)
        for q in (p0, p1, p2, p3): bolt(bufs, q, (0, 0, e))
        bolt(bufs, (0, top - 2.95, z), (0, 0, e))
        for sx in (-1, 1):
            bolt(bufs, (sx * xo, top - 1.15, z), (0, 0, e)); bolt(bufs, (sx * xo, top - 4.7, z), (0, 0, e))


def suspension(bufs, rnd, hl, hw, top, gap, railH, spec):
    R = rnd.random
    wrecked = gap > 0; snapZ = gap + 1.8
    towerZ = hl - 3.2; towerH = max(5.2, spec["minClear"] + 0.35 + 0.17 + 0.3); sag = 1.5; cx = hw - 0.12; anchorZ = hl + 5.0
    anc = spec.get("anchorY") or [top - 0.1] * 4
    def AY(side, end): return anc[(0 if end < 0 else 2) + (0 if side < 0 else 1)]
    for end in (-1, 1):
        tz = end * towerZ
        for side in (-1, 1):
            xo = side * (hw + 0.1)
            prism(bufs, 1, (xo + side * 0.25, top - 0.9, tz - 0.25), (xo, top + towerH, tz - 0.1), 0.24, 10, taper=0.8, rnd=rnd, end_slot=0)
            prism(bufs, 1, (xo + side * 0.25, top - 0.9, tz + 0.25), (xo, top + towerH, tz + 0.1), 0.24, 10, taper=0.8, rnd=rnd, end_slot=0)
            prism(bufs, 1, (xo, top + 1.4, tz - 0.3), (xo, top + 1.4, tz + 0.3), 0.1, 7, end_slot=0)
            for lz in (-0.2, 0.2): lash(bufs, (xo + side * 0.12, top + 1.4, tz + lz), (0, 1, 0), 0.24)
        prism(bufs, 1, (-hw - 0.45, top + towerH - 0.35, tz), (hw + 0.45, top + towerH - 0.35, tz), 0.17, 9, end_slot=0)
        prism(bufs, 1, (-hw - 0.2, top + towerH - 2.6, tz), (-hw + 1.4, top + towerH - 0.4, tz), 0.09, 7, end_slot=0)
        prism(bufs, 1, (hw + 0.2, top + towerH - 2.6, tz), (hw - 1.4, top + towerH - 0.4, tz), 0.09, 7, end_slot=0)
    for end in (-1, 1):
        for side in (-1, 1):
            ay = AY(side, end)
            prism(bufs, 1, (side * cx, ay + 0.15, end * anchorZ), (side * cx, ay - 0.8, end * anchorZ), 0.14, 8, end_slot=0)
            prism(bufs, 1, (side * cx - 0.5, ay - 0.1, end * anchorZ), (side * cx + 0.5, ay - 0.1, end * anchorZ), 0.16, 8, end_slot=0)
    for side in (-1, 1):
        x = side * cx; seg = 28; prev = None; snapped = False
        for i in range(seg + 1):
            u = i / seg; z = -anchorZ + 2 * anchorZ * u
            if abs(z) >= towerZ: y = (top + towerH) + (AY(side, 1 if z > 0 else -1) - (top + towerH)) * ((abs(z) - towerZ) / (anchorZ - towerZ))
            else: y = (top + towerH - sag - 2.4) + (sag + 2.4) * (abs(z) / towerZ) ** 2
            p = Vector(((side * (hw + 0.1)) + (x - side * (hw + 0.1)) * max(0.0, min(1.0, 1 - abs(z) / towerZ)), y, z))
            if wrecked and abs(z) < snapZ:
                if not snapped and prev is not None: snapped = True; cable(bufs, rnd, prev, -math.copysign(1, prev.z), 0.06, 3.6)
                continue
            if wrecked and snapped:
                snapped = False; prev = p; cable(bufs, rnd, p, -math.copysign(1, p.z), 0.06, 4.2); continue
            if i > 0 and prev is not None: prism(bufs, 4, prev, p, 0.06, 6, taper=1.0, tile=0.3)
            prev = p
        nh = int(towerZ * 2 / 1.8); prevTop = prevMid = None; hasPrev = False
        for i in range(nh + 1):
            z = -towerZ + 2 * towerZ * i / nh
            cy = (top + towerH - sag - 2.4) + ((top + towerH) - (top + towerH - sag - 2.4)) * (abs(z) / towerZ) ** 2
            lean = (R() - 0.5) * 0.06
            if wrecked and abs(z) < gap + 0.4: prevMid = prevTop = None; hasPrev = False; continue
            if wrecked and abs(z) < snapZ: prism(bufs, 4, (x + lean, top, z), (x, top + 1.4, z), 0.025, 4, taper=1.0, tile=0.25)
            else: prism(bufs, 4, (x + lean, top, z), (x, cy, z), 0.025, 4, taper=1.0, tile=0.25)
            if wrecked and hasPrev and math.copysign(1, prevMid.z) != math.copysign(1, z): hasPrev = False
            low = Vector((x, top + 0.48 * railH, z)); high = Vector((x, top + 0.95 * railH, z))
            if hasPrev:
                prism(bufs, 4, prevMid, low, 0.04, 5, taper=1.0, tile=0.25); prism(bufs, 4, prevTop, high, 0.04, 5, taper=1.0, tile=0.25)
            elif wrecked and i > 0:
                cable(bufs, rnd, low, -math.copysign(1, z), 0.04, 1.2); cable(bufs, rnd, high, -math.copysign(1, z), 0.04, 1.6)
            prevMid, prevTop, hasPrev = low, high, True
            prism(bufs, 1, (x, top, z), (x, top + railH, z), 0.07, 7, taper=0.85, rnd=rnd, end_slot=0)
    z = -towerZ
    while z <= towerZ + 0.01:
        if not wrecked or abs(z) > gap + 0.3: prism(bufs, 1, (-hw - 0.2, top - 0.5, z), (hw + 0.2, top - 0.5, z), 0.11, 8, end_slot=0)
        z += 3.0


def finish(bufs, name):
    me = bpy.data.meshes.new(name); bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    for b in bufs:
        tmp = bpy.data.meshes.new("t"); b.bm.to_mesh(tmp); b.bm.free()
        bm.from_mesh(tmp); bpy.data.meshes.remove(tmp)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me); bm.free()
    for s in SLOTS: me.materials.append(C.mat(s, PAL[s], rough=0.8))
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    return o


def main():
    specs = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "bridge_specs.json")))
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = f"{C.root()}/Assets/_Project/Art/Own/Bridge"; mp = f"{out}/manifest.json"
    man = json.load(open(mp)) if os.path.exists(mp) else {}
    for spec in specs:
        tag = spec["tag"]
        if only and tag not in only: continue
        C.reset(); name = f"Own_Bridge_{tag}"
        o = finish(build(spec), name)
        bpy.context.view_layer.update()
        r = C.report(o); man[name] = r
        C.export_fbx(f"{out}/{name}.fbx")
        d = max(r["size_m"]) * 0.7 + 4
        C.render_sheet(f"{C.root()}/Logs/blender/bridges/{name}.png", res=360, target=(0, 0, 0), dist=d)
        print("ASSET", json.dumps(r))
    json.dump(man, open(mp, "w"), indent=1)


if __name__ == "__main__":
    main()
