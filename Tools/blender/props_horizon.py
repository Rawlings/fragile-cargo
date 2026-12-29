"""HORIZON2: the desert's far backdrop as REAL geometry. Three concentric camera-following walls (nominal radius 1000 / 915 / 830 m, scaled at runtime to 0.94 x far clip) whose
top edge is a smooth periodic ridge profile (sum of integer-frequency sines: no aliasing, no sawtooth) shaped into stepped buttes, a few conical peaks and low foothills.
Walls run from y = -350 up to the ridge so no gap is ever seen below the skyline. One mesh, one material; colour/haze are done in Atmosphere.shader (_FcRing).
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_horizon.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh

SEG = 960                      # 0.375 deg
LAYERS = [(1000.0, 210.0, 11), (915.0, 140.0, 23), (830.0, 85.0, 37)]   # radius, max height (m, nominal), seed
FOOT = -350.0


def fbm(theta, rnd_terms):
    return sum(a * math.sin(k * theta + ph) for a, k, ph in rnd_terms)


def terms(seed, ks):
    r = random.Random(seed)
    t = [(1.0 / (1.0 + 0.55 * i), k, r.uniform(0, math.tau)) for i, k in enumerate(ks)]
    norm = sum(a for a, _, _ in t)
    return [(a / norm, k, p) for a, k, p in t]


def ss(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def profile(theta, hmax, tm, tp, tr):
    s = 0.5 + 0.5 * fbm(theta, tm)          # broad massif field 0..1
    p = 0.5 + 0.5 * fbm(theta, tp)          # summit field
    mesa = ss(0.64, 0.70, s)                # rare, narrow steep-sided buttes
    peak = (max(0.0, p - 0.36) / 0.64) ** 1.4   # rounded-conical summits
    tilt = 0.07 * fbm(theta, tr)            # nothing is dead level; smooth (<= 71 cycles/rev = 13 samples per cycle)
    h = 0.10 + 0.30 * s * s + 0.38 * mesa + 0.50 * peak * (1.0 - 0.6 * mesa) + tilt
    return max(0.05, h) * hmax


def build():
    bm = bmesh.new()
    for R, hmax, seed in LAYERS:
        tm = terms(seed, [2, 3, 5, 8, 13, 21, 34, 55]); tp = terms(seed + 100, [3, 4, 6, 9, 14, 22]); tr = terms(seed + 200, [9, 16, 27, 45, 71])
        bot, top = [], []
        for i in range(SEG):
            th = i / SEG * math.tau
            x, y = math.cos(th) * R, math.sin(th) * R
            bot.append(bm.verts.new((x, y, FOOT))); top.append(bm.verts.new((x, y, profile(th, hmax, tm, tp, tr))))
        for i in range(SEG):
            j = (i + 1) % SEG
            bm.faces.new((bot[i], bot[j], top[j], top[i]))
    return C.new_obj("HorizonRing", bm, "Rock", smooth=False)


if __name__ == "__main__":
    C.reset(); o = build(); C.bpy.context.view_layer.update()
    print("ASSET", C.report(o))
    C.export_fbx(f"{C.root()}/Assets/_Project/Art/Own/Desert/Own_Desert_HorizonRing.fbx")
