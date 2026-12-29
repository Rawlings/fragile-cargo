"""Own_Desert_TractionBoards_01 (D-solo-2, 2026-12-18): one 4.8 m module of the PRE-LAID traction-board strip along the right edge of drift zone 0 (deep-sand hairpin climb).
Twelve weathered boards laid across the wheel path (3.6 m wide = both wheels of the bus), two cross battens underneath, a couple of boards slightly warped / out of line.
No collider (the boards are 0.1 m tall: the strip is traction, not an obstacle). Origin = footprint centre, z = lowest point.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_boards.py"""
import sys, os, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy
from props_challenges import T   # registers the PlankWood / WoodDark palette roles
from props_oasis import bx

WIDTH, LEN, N = 3.6, 4.8, 12


def boards():
    t = T(); rnd = random.Random(2026)
    pitch = LEN / N
    for b in (-1, 1):   # two battens under the boards, 0.9 m in from each end of the span
        bx(t.get("WoodDark"), (b * (WIDTH / 2 - 0.55), 0.0, 0.03), (0.14, LEN - 0.1, 0.06))
    for i in range(N):
        y = -LEN / 2 + (i + 0.5) * pitch + rnd.uniform(-0.03, 0.03)
        ln = WIDTH + rnd.uniform(-0.12, 0.1); x = rnd.uniform(-0.05, 0.05)
        role = "PlankWood" if rnd.random() < 0.75 else "WoodDark"
        bx(t.get(role), (x, y, 0.09 + rnd.uniform(-0.008, 0.012)), (ln, pitch - 0.05, 0.07), rot=rnd.uniform(-0.03, 0.03), rx=rnd.uniform(-0.012, 0.012))
    return t.finish("boards")


A = {"Own_Desert_TractionBoards_01": boards}

if __name__ == "__main__":
    mp = f"{C.root()}/Assets/_Project/Art/Own/Desert/manifest.json"; old = json.load(open(mp)) if os.path.exists(mp) else {}
    C.run_assets(A, "Desert", sheet_dir=f"{C.root()}/Logs/blender/Desert")
    new = json.load(open(mp)); old.update(new); json.dump(old, open(mp, "w"), indent=1)
