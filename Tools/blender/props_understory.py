"""Understory variety (replaces the blob 'green pumpkin' bush): heliconia, palm sapling, spiky agave-like rosette, lanky cane shrub,
arching fern clump. Family 'Understory'. Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_understory.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "props_plants.py")).read().split("C.run_assets(")[0]
exec(compile(_src, "props_plants_helpers", "exec"))


def heliconia(seed, n):          # tall upright paddle leaves on stems, a few drooping
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(n):
            a = i * 2.4 + rnd.uniform(-.3, .3); d = rnd.uniform(0.03, 0.22); h = rnd.uniform(0.9, 1.6)
            blade(b, "Bark", (math.cos(a) * d, math.sin(a) * d, 0), a, 0.12, 0.05, h * 0.55, 0.035, 0.03, 2, 0.2)
            top = (math.cos(a) * (d + math.sin(0.12) * h * 0.55), math.sin(a) * (d + math.sin(0.12) * h * 0.55), h * 0.55)
            blade(b, "Leaf", top, a, 0.35, 0.9, h * 0.8, 0.34, 0.018, 4, 0.55)
        return b.finish("x")
    return f


def palm_sapling(seed, n):       # arching pinnate-ish fronds from one crown on a short trunk
    def f():
        rnd = random.Random(seed); b = B()
        blade(b, "Bark", (0, 0, 0), 0.0, 0.05, 0.1, 0.55, 0.09, 0.07, 2, 0.15)
        for i in range(n):
            a = i * 2.39996 + rnd.uniform(-.2, .2); up = 0.3 + 0.5 * (i / n)
            blade(b, "Leaf", (0.02 * math.cos(a), 0.02 * math.sin(a), 0.55), a, 1.35 - up * 0.7, 1.1, rnd.uniform(0.95, 1.4), 0.2, 0.015, 4, 0.78)
        return b.finish("x")
    return f


def rosette(seed, n):            # spiky agave/bromeliad star: stiff wide leaves
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(n):
            a = i * 2.39996 + rnd.uniform(-.1, .1); ring = i / n
            blade(b, "Leaf", (0, 0, 0.04), a, 0.25 + 0.9 * (1 - ring), 0.25 + 0.3 * ring, rnd.uniform(0.55, 0.85) * (0.7 + 0.5 * ring), 0.17, 0.02, 3, 0.85)
        return b.finish("x")
    return f


def cane_shrub(seed, n):         # lanky leaning canes with small leaf tufts: airy silhouette
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(n):
            a = i * 2.2 + rnd.uniform(-.4, .4); lean = rnd.uniform(0.2, 0.6); h = rnd.uniform(1.0, 1.6)
            blade(b, "Bark", (0.05 * math.cos(a), 0.05 * math.sin(a), 0), a, lean, 0.25, h, 0.045, 0.03, 3, 0.5)
            tip = Vector((math.cos(a), math.sin(a), 0)) * (h * 0.75 * math.sin(lean + 0.12)) + Vector((0, 0, h * 0.85))
            for k in range(5):
                ka = a + k * 1.26 + rnd.uniform(-.2, .2)
                blade(b, "Leaf", tip * rnd.uniform(0.7, 1.0), ka, 1.0, 0.6, rnd.uniform(0.3, 0.5), 0.16, 0.012, 2, 0.6)
        return b.finish("x")
    return f


def fern_arch(seed, n):          # big arching fronds with wide blades, bushier than Fern_Broad
    def f():
        rnd = random.Random(seed); b = B()
        for i in range(n):
            a = i * 2.39996 + rnd.uniform(-.2, .2)
            blade(b, "Leaf", (0, 0, 0.03), a, 0.5 + rnd.uniform(0, .3), 1.5, rnd.uniform(0.9, 1.35), 0.3, 0.015, 4, 0.75)
        return b.finish("x")
    return f


C.run_assets({
    "Own_Env_Heliconia_01": heliconia(31, 7),
    "Own_Env_Heliconia_02": heliconia(32, 5),
    "Own_Env_PalmSapling_01": palm_sapling(33, 9),
    "Own_Env_Rosette_01": rosette(34, 16),
    "Own_Env_CaneShrub_01": cane_shrub(35, 6),
    "Own_Env_FernArch_01": fern_arch(36, 10),
}, "Understory")
