"""Rainforest tall trees (family 'Trees', Own_Env_Rf*): buttress giants with branching limbs + layered leaf-dome crowns, cecropia umbrella tree, tall palms.
Crowns are wide and symmetric about the trunk so Unity's bounds-centering keeps the trunk on the origin. Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_rainforest.py"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import props_trees as T
import props_trees2  # patches T.paint: dry bark, no moss ramp (the moss base read as lime pillars in game)
import bpy
from mathutils import Vector
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "props_plants.py")).read().split("C.run_assets(")[0]
exec(compile(_src, "props_plants_helpers", "exec"))   # B, blade


def fins(rnd, r, n, h, spread):
    """Plank buttresses: tall flat fins rising up the trunk, sweeping out and diving into the ground."""
    for i in range(n):
        a = i * 2 * math.pi / n + rnd.uniform(-.25, .25); ln = r * spread * rnd.uniform(.8, 1.2); ca, sa = math.cos(a), math.sin(a); hh = h * rnd.uniform(.7, 1.1)
        pts = [(ca * r * .55, sa * r * .55, hh), (ca * (r * .55 + ln * .25), sa * (r * .55 + ln * .25), hh * .35), (ca * ln * .7, sa * ln * .7, hh * .08), (ca * ln, sa * ln, -.1)]
        T.tube(f"Fin{i}", "Bark", pts, [r * .30, r * .34, r * .22, r * .08], seg=4, ridge=.06, rnd=rnd)


def crown(rnd, centre, rad, thick, n, droop=1.0):
    """Layered dome clusters filling a flat-bottomed lens: outer ones droop and tilt outward, inner ones ride higher."""
    cx, cy, cz = centre
    for k in range(n):
        a = k * 2.39996 + rnd.uniform(-.3, .3); t = (k + .5) / n; rr = rad * math.sqrt(t) * .92
        z = cz + thick * (.5 - t * .75) * rnd.uniform(.6, 1.0) + (thick * .35 if k < 3 else 0)
        sz = rad * rnd.uniform(.26, .36) * (1.0 if t > .3 else 1.15)
        out = Vector((math.cos(a) * rr, math.sin(a) * rr, 0)); up = out.normalized() * .4 + Vector((0, 0, 1))
        T.dome(f"Leaf{k}", "Leaf", (cx + out.x, cy + out.y, z), sz, sz * rnd.uniform(.5, .62), rnd, up=up, n=6, droop=droop)


def giant(seed, H, tr, nfin, crown_r, crown_t, limbs, vines=6):
    def build():
        rnd = random.Random(seed); top = H * .74
        zs = [0, .05, .14, .3, .5, .75, 1.0]; pts = []; rad = []
        bow = tr * .5 * (1 if seed % 2 else -1)
        for t in zs:
            pts.append((bow * math.sin(t * math.pi), bow * .4 * math.sin(t * 2.4), top * t))
            rad.append(tr * (1 + .9 * math.exp(-t * 12)) * (1 - .38 * t))
        T.tube("Trunk", "Bark", pts, rad, seg=8, ridge=.1, knots=[(3, 2, .25), (4, 6, .22)], rnd=rnd, cap_top=True)
        fins(rnd, tr, nfin, H * .2, 3.4)
        fork = Vector(pts[-1]); cz = H * .9
        # main limbs radiate and rise to crown sub-lobes; each carries 1-2 twigs
        for i in range(limbs):
            a = i * 2 * math.pi / limbs + rnd.uniform(-.3, .3); d = crown_r * rnd.uniform(.38, .6)
            end = Vector((math.cos(a) * d, math.sin(a) * d, cz - crown_t * .25))
            mid = fork + (end - fork) * .5 + Vector((0, 0, -.5)) + Vector((math.cos(a), math.sin(a), 0)) * .3
            T.tube(f"Limb{i}", "Bark", [fork - Vector((0, 0, .15)), mid, end], [tr * .5, tr * .36, tr * .17], seg=5, ridge=.08, rnd=rnd)
            for j in range(2):
                a2 = a + (j * 2 - 1) * .5; e2 = end + Vector((math.cos(a2), math.sin(a2), .4)) * crown_r * .22
                T.tube(f"Twig{i}_{j}", "Bark", [end, e2], [tr * .17, tr * .09], seg=4, ridge=.05, rnd=rnd)
        crown(rnd, (0, 0, cz), crown_r, crown_t, int(crown_r * 5))
        for k in range(vines):
            a = k * 2.4 + seed; rr = crown_r * rnd.uniform(.5, .8)
            T.ribbon(f"Vine{k}", "Moss", (math.cos(a) * rr, math.sin(a) * rr, cz - crown_t * .4), rnd.uniform(3, 6), .14, rnd, segs=4)
        for k in range(3):
            t = rnd.uniform(.3, .8); p = Vector(pts[int(t * 6)]) + Vector((rad[int(t * 6)], 0, 0)) * (1 if k % 2 else -1)
            T.tuft(f"Tuft{k}", p, rnd)
        T.paint(H)
        return C.join_all("tree")
    return build


def umbrella(seed, H, tr, arms):
    """Cecropia/umbrella tree: slender ringed trunk, candelabra of upturned branches, each ending in a flat palmate leaf umbrella."""
    def build():
        rnd = random.Random(seed); top = H * .72; pts = []; rad = []
        for t in [0, .06, .2, .4, .6, .8, 1.0]:
            pts.append((.5 * math.sin(t * 3 + seed) * t, .3 * math.cos(t * 2.2) * t, top * t)); rad.append(tr * (1 + .7 * math.exp(-t * 10)) * (1 - .45 * t))
        T.tube("Trunk", "Bark", pts, rad, seg=7, ridge=.18, knots=[(2, 1, .3), (3, 4, .3), (4, 2, .3), (5, 5, .3)], rnd=rnd, cap_top=True)
        for i in range(5):
            a = i * 1.26 + seed
            T.tube(f"Prop{i}", "Bark", [(math.cos(a) * tr * 1.0, math.sin(a) * tr * 1.0, tr * 2.4), (math.cos(a) * tr * 2.2, math.sin(a) * tr * 2.2, tr * .8), (math.cos(a) * tr * 3.0, math.sin(a) * tr * 3.0, -.1)], [tr * .2, tr * .22, tr * .08], seg=4, ridge=.05, rnd=rnd)
        fork = Vector(pts[-1])
        for i in range(arms):
            a = i * 2 * math.pi / arms + rnd.uniform(-.25, .25); d = rnd.uniform(2.8, 4.6); hz = H * rnd.uniform(.9, 1.0)
            end = Vector((math.cos(a) * d, math.sin(a) * d, hz)); mid = fork + (end - fork) * .45 + Vector((math.cos(a), math.sin(a), 0)) * .6
            T.tube(f"Arm{i}", "Bark", [fork, mid, end], [tr * .55, tr * .38, tr * .2], seg=5, ridge=.08, rnd=rnd)
            r = rnd.uniform(1.9, 2.6)
            for k in range(3):   # umbrella: one wide flat dome ringed by lobes
                b2 = a + k * 2.1; off = 0 if k == 0 else r * .55
                T.dome(f"Umb{i}_{k}", "Leaf", (end.x + math.cos(b2) * off, end.y + math.sin(b2) * off, hz + .15 - (.1 if k else 0)), r * (1 if k == 0 else .62), r * .22, rnd, up=(0, 0, 1), n=7, droop=.9)
        T.paint(H)
        return C.join_all("umbrella")
    return build


def palm(seed, H, tr, nfr, bend):
    def build():
        rnd = random.Random(seed); pts = []; rad = []
        for t in [0, .1, .25, .45, .65, .85, 1.0]:
            pts.append((bend * t * t, 0.3 * math.sin(t * 2.5 + seed) * t, H * t)); rad.append(tr * (1.35 if t < .1 else 1.0) * (1 - .18 * t))
        T.tube("Trunk", "Bark", pts, rad, seg=7, ridge=.12, knots=[(i, i % 7, .2) for i in range(1, 6)], rnd=rnd, cap_top=True)
        b = B(); top = pts[-1]
        for i in range(nfr):
            a = i * 2.39996 + rnd.uniform(-.2, .2); up = i / nfr
            blade(b, "Leaf", (top[0], top[1], top[2] - .1), a, .35 + .9 * (1 - up) * rnd.uniform(.7, 1.1), 1.5, rnd.uniform(3.4, 4.4), .95, .04, 5, .6)
        b.finish("fronds")
        return C.join_all("palm")
    return build


BUILDERS = {
    "Own_Env_RfGiant_01": giant(71, 26.0, .85, 6, 9.0, 4.0, 5),
    "Own_Env_RfGiant_02": giant(72, 22.0, .7, 5, 8.0, 3.6, 4),
    "Own_Env_RfGiant_03": giant(73, 30.0, 1.0, 7, 10.5, 4.4, 6),
    "Own_Env_RfUmbrella_01": umbrella(81, 13.0, .22, 6),
    "Own_Env_RfPalm_01": palm(91, 13.0, .22, 15, 1.2),
    "Own_Env_RfPalm_02": palm(92, 9.5, .18, 13, -.8),
}

if __name__ == "__main__":
    out = f"{C.root()}/Assets/_Project/Art/Own/Trees"; sh = f"{C.root()}/Logs/blender/Trees"; man = {}
    for name, fn in BUILDERS.items():
        C.reset(); o = fn(); o.name = name; C.ground(o); r = C.report(o); man[name] = r
        p = f"{out}/{name}.fbx"
        if os.path.exists(p): os.chmod(p, 0o644)
        C.export_fbx(p)
        C.render_sheet(f"{sh}/{name}.png", res=360, target=(0, 0, r["size_m"][2] / 2), dist=max(r["size_m"]) * 1.7 + 0.5)
        print("ASSET", json.dumps(r))
    old = json.load(open(f"{out}/manifest.json")); old.update(man); json.dump(old, open(f"{out}/manifest.json", "w"), indent=1)
