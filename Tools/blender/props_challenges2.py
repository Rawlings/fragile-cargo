"""Own_Desert_* challenge dressing, round 2 (lane PROVE2, 2026-12-15): in-world anchors (a driven stake with a rope coil, replacing the orange/dark hazard posts), a coursed stone abutment for the
chasm / ledge lips, a crumbling timber ledge deck edge and a piled rockfall flank. Same conventions as props_challenges.py (box-UV roles, origin = footprint centre, ground() lowest z=0).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_challenges2.py [-- Stake Abutment LedgeDeck RockPile]"""
import sys, os, math, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
from props_challenges import T, TEX, prism
from props_oasis import bx
from props_rocks import lump
from props_desert import tube



def stake():
    """A 2 m timber stake driven in at a lean with a rope coil tied round it and a trailing rope end to a small anchor stone (reads as 'tie a plank here', no paint)."""
    t = T(); rnd = random.Random(5)
    lean = 0.12
    bx(t.get("WoodDark"), (0, 0, 0.95), (0.2, 0.2, 1.9), ry=lean)
    bx(t.get("WoodDark"), (0.015, 0, 1.92), (0.15, 0.15, 0.14), ry=lean)          # chiselled cap
    for i in range(5):                                                             # rope coil: stacked turns
        bx(t.get("Rope"), (0.0 + 0.012 * i, 0, 0.95 + 0.07 * i), (0.27, 0.27, 0.05), ry=lean, rot=i * 0.5)
    bx(t.get("Rope"), (0.35, 0.0, 0.48), (0.7, 0.05, 0.05), rot=0.0, ry=0.45)     # rope end running to the stone
    bx(t.get("Rope"), (0.85, 0.05, 0.16), (0.7, 0.05, 0.05), rot=0.1, ry=0.1)
    lump(t.get("DuneRock"), seed=7, center=(1.25, 0.1, 0.22), radii=(0.35, 0.3, 0.24), noise=0.2, facet=0.05, detail=2, flat_bot=-0.45)
    for k in range(4):                                                             # packed stones at the foot
        a = k * 1.57 + 0.3
        lump(t.get("DuneRock"), seed=20 + k, center=(math.cos(a) * 0.3, math.sin(a) * 0.3, 0.1), radii=(0.14, 0.12, 0.1), noise=0.2, facet=0.05, detail=1, flat_bot=-0.45)
    return t.finish("stake")


def abutment():
    """Coursed sandstone abutment 7 m wide, 2.4 m tall, 3 m deep: stepped courses of uneven blocks, a capstone row and a chipped corner (the bridge/lip end that planks rest on)."""
    t = T(); rnd = random.Random(9); g = "GateStone"
    z = 0.0
    for course in range(6):
        h = 0.40 + rnd.uniform(-0.04, 0.05); x = -3.5; setback = 0.0 if course < 4 else 0.12 * (course - 3)
        while x < 3.5 - 0.3:
            w = rnd.uniform(0.9, 1.5); w = min(w, 3.5 - x)
            bx(t.get(g), (x + w / 2, setback * 0.5, z + h / 2), (w - 0.03, 3.0 - 2 * setback, h - 0.02), rot=rnd.uniform(-0.012, 0.012))
            x += w
        z += h
    bx(t.get(g), (0, 0, z + 0.1), (7.2, 3.1, 0.2))                                  # capstone slab
    bx(t.get("Hiero"), (0, 1.52, 1.0), (5.5, 0.04, 0.2))                            # one carved band on the road face
    for k in range(14): bx(t.get(g), (-2.9 + k * 0.45, 1.545, 1.0), (0.16, 0.04, 0.16))
    lump(t.get("DuneRock"), seed=3, center=(3.6, 0.9, 0.35), radii=(0.7, 0.6, 0.35), noise=0.25, facet=0.06, detail=2, flat_bot=-0.45)   # a fallen chunk
    return t.finish("abutment")


def ledgedeck():
    """The crumbling timber ledge: a 6 x 3.6 m weathered plank deck, boards of uneven length with missing ones, splintered ends hanging over the drop, two sagging bearers."""
    t = T(); rnd = random.Random(13)
    for sx in (-1.3, 1.3): bx(t.get("WoodDark"), (sx, 0.0, 0.1), (0.3, 6.4, 0.22), rot=0.0)
    y = -2.9
    while y < 2.9:
        w = rnd.uniform(0.28, 0.4)
        if rnd.random() < 0.14: y += w + 0.05; continue                              # a missing board
        ln = 3.5 - (rnd.uniform(0.2, 0.9) if rnd.random() < 0.3 else 0.0)
        off = rnd.uniform(-0.2, 0.2) if ln < 3.5 else (3.5 - ln) * 0.5 * rnd.choice((-1, 1))
        bx(t.get("PlankWood"), (off, y + w / 2, 0.26), (ln, w - 0.03, 0.1), rot=0.0, ry=rnd.uniform(-0.02, 0.02))
        if rnd.random() < 0.3: bx(t.get("WoodDark"), (off + ln / 2, y + w / 2, 0.2), (0.22, w - 0.05, 0.06), rot=rnd.uniform(-0.3, 0.3))   # splintered end
        y += w
    return t.finish("ledgedeck")


def rockpile():
    """Talus pile for the rockfall flanks: a heap of ~20 faceted rocks, 11 m wide, 3.2 m tall, hand-stacked into a wedge (the plug itself stays loose physics boulders)."""
    t = T(); rnd = random.Random(21); bm = t.get("DuneRock")
    for i in range(24):
        u = rnd.uniform(-1, 1); v = rnd.uniform(0, 1)
        cx = u * 5.0 * (1 - 0.5 * v); cy = rnd.uniform(-1.8, 1.8) * (1 - 0.6 * v); cz = 0.35 + (1 - abs(u)) * 2.0 * (1 - 0.4 * v) * v + rnd.uniform(0, 0.4)
        r = rnd.uniform(0.6, 1.3) * (1.15 - 0.3 * v)
        lump(bm, seed=40 + i, center=(cx, cy, cz), radii=(r, r * rnd.uniform(0.7, 1.0), r * rnd.uniform(0.6, 0.9)), noise=0.22, facet=0.06, detail=2, flat_bot=-0.45)
    return t.finish("rockpile")


A = {"Own_Desert_Stake_Anchor_01": stake, "Own_Desert_Abutment_01": abutment, "Own_Desert_LedgeDeck_01": ledgedeck, "Own_Desert_RockPile_01": rockpile}

if __name__ == "__main__":
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    sel = {k: v for k, v in A.items() if not only or any(o in k for o in only)}
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(sel, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Desert")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
