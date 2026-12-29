"""Solid-crown canopy trees, vine trees and dense bushes (replace the sparse leaf-card scatter trees). Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_trees2.py
Every crown is built from closed overlapping leaf domes (no floating cards); trunk -> forked limbs -> crown lobes are one connected mesh."""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import props_trees as T
import bpy
from mathutils import Vector

_paint = T.paint
def _paint_dry(height):
    """Same as props_trees.paint but no moss ramp on bark (it read as lime/orange cones in game) and a gentler hue spread."""
    _paint(height)
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        att = o.data.color_attributes.get("Col")
        role = o.data.materials[0].name if o.data.materials else ""
        for d in att.data:
            r, g, b, a = d.color
            d.color = (r, .5 if role == "Bark" else .35 + .3 * (g - .25), 0 if role == "Bark" else b, 1)
T.paint = _paint_dry


def bush(seed, r, h, n):
    def build():
        rnd = random.Random(seed)
        for i in range(n):
            a = i * 2.399 + rnd.uniform(-.3, .3); t = (i + .5) / n
            rr = r * (.15 + .75 * math.sqrt(t)) * (1 if i else 0); z = h * (.55 * (1 - t * .6)) * rnd.uniform(.7, 1.1) + (h * .25 if i == 0 else 0)
            sz = r * rnd.uniform(.5, .72)
            T.dome(f"Leaf{i}", "Leaf", (math.cos(a) * rr, math.sin(a) * rr, z), sz, sz * rnd.uniform(.5, .65), rnd, up=(math.cos(a) * .4, math.sin(a) * .4, 1), n=6, droop=.8)
        for i in range(3):
            a = i * 2.1 + seed; T.limb(f"Stem{i}", "Bark", (0, 0, 0), (math.cos(a) * r * .3, math.sin(a) * r * .3, h * .45), .035, .02, seg=4)
        T.paint(h)
        return C.join_all("bush")
    return build


# blob tuple: (dx, dy, z, radius_xy, radius_z, detail)
B = {
    # canopy trees: tall straight trunk, forked limbs into 4-6 wide dense lobes, 36-44 overlapping domes
    "Own_Env_Canopy_01": T.broadleaf(41, 15.0, .3, (.6, .3), [(0, 0, 11.6, 3.6, 2.4, 2), (2.8, 1.1, 10.0, 2.6, 1.8, 2), (-2.6, -1.2, 10.2, 2.5, 1.8, 2), (.4, -2.4, 9.6, 2.2, 1.6, 1), (-.8, 2.4, 12.6, 2.2, 1.6, 1)], n_clusters=40, nv=4, vine_len=.8),
    "Own_Env_Canopy_02": T.broadleaf(42, 19.0, .36, (-1.1, .5), [(0, 0, 14.8, 4.2, 2.8, 2), (3.4, .4, 12.8, 3.0, 2.0, 2), (-3.2, 1.6, 13.0, 3.0, 2.0, 2), (.8, 3.2, 12.4, 2.6, 1.8, 1), (-.6, -2.8, 15.6, 2.6, 1.8, 1)], n_clusters=44, nv=5, vine_len=.9),
    "Own_Env_Canopy_03": T.broadleaf(43, 12.0, .28, (.3, -.7), [(0, 0, 8.6, 4.2, 2.0, 2), (3.1, -.5, 7.6, 2.8, 1.6, 2), (-3.0, .8, 7.8, 2.8, 1.6, 1), (.3, 2.9, 7.4, 2.4, 1.4, 1)], n_clusters=38, nv=3, vine_len=.7),
    # vine trees: slim trunk, compact dense crown high up PLUS a lower side lobe so there is leaf mass down the trunk, many thick lianas
    "Own_Env_VineTree_01": T.broadleaf(51, 18.0, .2, (.5, .2), [(0, 0, 14.4, 2.9, 2.2, 2), (1.7, .8, 11.2, 1.9, 1.4, 1), (-1.6, -.9, 9.4, 1.6, 1.2, 1), (.2, -1.4, 16.4, 1.6, 1.2, 1)], n_clusters=30, nv=10, vine_len=1.5, vine_w=.2),
    "Own_Env_VineTree_02": T.broadleaf(52, 13.0, .17, (-.4, .5), [(0, 0, 10.4, 2.5, 1.9, 2), (-1.5, .7, 7.8, 1.7, 1.2, 1), (1.4, -.8, 8.2, 1.6, 1.2, 1)], n_clusters=26, nv=8, vine_len=1.4, vine_w=.18),
    "Own_Env_BushDense_01": bush(61, 1.2, 1.2, 12),
    "Own_Env_BushDense_02": bush(62, 1.6, 1.0, 14),
    "Own_Env_BushDense_03": bush(63, .9, 1.5, 10),
}

if __name__ == "__main__":
    out = f"{C.root()}/Assets/_Project/Art/Own/Trees"; sh = f"{C.root()}/Logs/blender/Trees"; man = {}
    for name, fn in B.items():
        C.reset(); o = fn(); o.name = name; C.ground(o); r = C.report(o); man[name] = r
        C.export_fbx(f"{out}/{name}.fbx")
        C.render_sheet(f"{sh}/{name}.png", res=360, target=(0, 0, r["size_m"][2] / 2), dist=max(r["size_m"]) * 1.7 + 0.5)
        print("ASSET", json.dumps(r))
    old = json.load(open(f"{out}/manifest.json")); old.update(man); json.dump(old, open(f"{out}/manifest.json", "w"), indent=1)
