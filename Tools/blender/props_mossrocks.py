"""Own_Env_MossRock_01..06: partially buried, stratified, mossy boulders/outcrops built from stacked flat-cut lumps (Rock + Moss roles).
Reuses props_rocks.lump/finish. Run: Blender -b -P Tools/blender/props_mossrocks.py"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import props_rocks as R
import bmesh


def strata(seed, layers, base=(1.1, .9), shrink=.82, thick=.34, wob=.18, nlay_noise=.12, buried=.35, lean=0.0, moss_t=.55):
    """Stacked flat-cut layers (visible bedding planes): each layer a flat-topped, flat-bottomed lump slightly offset/rotated and narrower than the one below."""
    def f():
        rnd = random.Random(seed); bm = bmesh.new(); z = 0.0; rx, ry = base
        for i in range(layers):
            th = thick * rnd.uniform(.8, 1.25)
            ox, oy = rnd.uniform(-wob, wob) * rx + lean * i * rx * .15, rnd.uniform(-wob, wob) * ry
            R.lump(bm, seed=seed * 10 + i, center=(ox, oy, z + th * .5), radii=(rx, ry, th * .62), rot=rnd.uniform(0, 3.14), noise=nlay_noise,
                   flat_top=.55 + rnd.uniform(0, .1), flat_bot=-.6, facet=.03, detail=2)
            z += th * .62; rx *= shrink * rnd.uniform(.95, 1.04); ry *= shrink * rnd.uniform(.95, 1.04)
        # a rounded cap lump so the top reads weathered, not stacked plates
        R.lump(bm, seed=seed * 10 + 9, center=(rnd.uniform(-.1, .1), rnd.uniform(-.1, .1), z + .05), radii=(rx * .9, ry * .9, thick * .55), noise=.2, flat_bot=-.3, detail=2)
        return R.finish(bm, moss_t, .72)
    return f


def cluster(seed):
    """Three boulders of different size leaning together, moss in the crevices and on top."""
    def f():
        bm = bmesh.new()
        R.lump(bm, seed=seed, center=(0, 0, .55), radii=(.95, .8, .75), noise=.2, flat_bot=-.5, facet=.04)
        R.lump(bm, seed=seed + 1, center=(.6, .25, .3), radii=(.62, .55, .5), rot=.7, noise=.22, flat_bot=-.5, detail=2)
        R.lump(bm, seed=seed + 2, center=(-.45, .5, .28), radii=(.5, .45, .42), rot=1.4, noise=.22, flat_bot=-.5, detail=2)
        R.lump(bm, seed=seed + 3, center=(.15, -.5, .2), radii=(.45, .4, .3), rot=2.1, noise=.2, flat_bot=-.5, detail=2)
        return R.finish(bm, .45, .62)
    return f


def banded(seed):
    """One chunky boulder with horizontal strata grooves cut around it (bands of alternating radius)."""
    def f():
        bm = bmesh.new()
        R.lump(bm, seed=seed, center=(0, 0, .8), radii=(.85, .75, .9), noise=.16, flat_top=.6, flat_bot=-.55, facet=.03, detail=3)
        for v in bm.verts:
            band = math.sin(v.co.z * 7.5) ; k = 1 - .07 * (band > .35) + .03 * (band < -.5)
            v.co.x *= k; v.co.y *= k
        return R.finish(bm, .5, .7)
    return f


B = {
    "Own_Env_MossRock_01": strata(101, 4, base=(1.0, .85), shrink=.93, thick=.55, wob=.08),
    "Own_Env_MossRock_02": strata(102, 3, base=(1.7, 1.0), shrink=.9, thick=.4, wob=.1),
    "Own_Env_MossRock_03": strata(103, 5, base=(.85, .7), shrink=.94, thick=.55, lean=.6, wob=.08),
    "Own_Env_MossRock_04": cluster(104),
    "Own_Env_MossRock_05": banded(105),
    "Own_Env_MossRock_06": strata(106, 4, base=(1.4, 1.1), shrink=.86, thick=.7, wob=.12, moss_t=.4),
}

if __name__ == "__main__":
    import json
    out = f"{C.root()}/Assets/_Project/Art/Own/Rocks"; man = {}
    for name, fn in B.items():
        C.reset(); o = fn(); o.name = name; C.ground(o); r = C.report(o); man[name] = r
        p = f"{out}/{name}.fbx"
        if os.path.exists(p): os.chmod(p, 0o644)
        C.export_fbx(p)
        C.render_sheet(f"{C.root()}/Logs/blender/Rocks/{name}.png", res=360, target=(0, 0, r["size_m"][2] / 2), dist=max(r["size_m"]) * 2.2 + 0.5)
        print("ASSET", json.dumps(r))
    old = json.load(open(f"{out}/manifest.json")); old.update(man); json.dump(old, open(f"{out}/manifest.json", "w"), indent=1)
