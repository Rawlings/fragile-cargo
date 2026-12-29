"""Ground cover (Own_Env_Fern_Broad/Reeds/Sedge/Shrub_Low/Pebbles): original geometry. Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_groundcover.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "props_plants.py")).read().split("C.run_assets(")[0]
exec(compile(_src, "props_plants_helpers", "exec"))   # B, blade, lump, C, math, random, bmesh, Vector


def fern_broad(seed, n, hmin, hmax, wid):
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(n):
            a = i * 2.4 + rnd.uniform(-.3, .3); h = rnd.uniform(hmin, hmax)
            blade(b, "Leaf", (math.cos(a) * 0.04, math.sin(a) * 0.04, 0.02), a, 0.55 + rnd.uniform(0, .25), 1.3 * rnd.uniform(.8, 1.2), h, wid * rnd.uniform(.85, 1.15), 0.015, 3, 0.7)
        return b.finish("x")
    return f


def reeds(seed, n):
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(n):
            a = i * 2.4 + rnd.uniform(-.4, .4); d = rnd.uniform(0, 0.16)
            blade(b, "Grass", (math.cos(a) * d, math.sin(a) * d, 0), a, 0.08 + rnd.uniform(0, .2), 0.5 * rnd.uniform(.6, 1.2), rnd.uniform(1.2, 1.9), 0.05, 0.014, 3, 0.92)
        return b.finish("x")
    return f


def shrub_low(seed):
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(4):
            a = i * 1.6 + rnd.uniform(0, .6); d = 0.25 if i else 0; r = rnd.uniform(0.3, 0.42)
            lump(b, "Leaf", (math.cos(a) * d, math.sin(a) * d, r * 0.8 + 0.05), (r * 1.25, r * 1.25, r * 0.85), seed * 10 + i, noise=0.14, seg=7, rings=4, floor=0.03)
        for i in range(8):
            a = i * 0.785 + rnd.uniform(0, .4)
            blade(b, "Leaf", (math.cos(a) * 0.25, math.sin(a) * 0.25, 0.25), a, 1.1, 0.7, rnd.uniform(0.3, 0.45), 0.2, 0.015, 2, 0.6)
        for i in range(2):
            a = i * 3.1 + seed
            blade(b, "Bark", (math.cos(a) * 0.05, math.sin(a) * 0.05, 0), a, 0.3, 0.2, 0.3, 0.05, 0.03, 1, 0.3)
        return b.finish("x")
    return f


def pebbles(seed):
    def f():
        rnd = random.Random(seed); b = B(); b.flat.add("Rock")
        for i in range(4):
            a = i * 1.7 + rnd.uniform(0, .5); d = rnd.uniform(0.06, 0.22) if i else 0; r = rnd.uniform(0.06, 0.13)
            lump(b, "Rock", (math.cos(a) * d, math.sin(a) * d, r * 0.5), (r * 1.2, r, r * 0.65), seed * 10 + i, noise=0.2, seg=6, rings=3, floor=0.0)
        return b.finish("x")
    return f


C.run_assets({
    "Own_Env_Fern_Broad_01": fern_broad(21, 9, 0.7, 1.05, 0.2),
    "Own_Env_Fern_Broad_02": fern_broad(22, 7, 0.9, 1.3, 0.26),
    "Own_Env_Reeds_01": reeds(23, 7),
    "Own_Env_Shrub_Low_01": shrub_low(24),
    "Own_Env_Pebbles_01": pebbles(25),
}, "GroundCover")
