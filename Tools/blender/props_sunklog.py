"""Shore logs (Own_Env_SunkLog_01/02, Art/Own/Riverbank): replaces the 7-sided plain tube with lime moss lumps (read as a smooth orange sausage with a green decal) by a real weathered trunk:
ridged bark with authored UVs, ragged cut/broken ends with the end-grain texture (EndGrain role), snapped branch stubs, splinters and a torn root flare at the butt. No moss geometry.
Origin = ground contact, axis along X (the vegetation builder yaws it along the shore); roles LogBark, EndGrain, WoodDark.
Run: ~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_sunklog.py ; then sh-free LODs: Blender -b -P Tools/blender/lod_chain.py -- Riverbank/Own_Env_SunkLog_01 Riverbank/Own_Env_SunkLog_02"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector, Euler
import common as C
import props_logjam as L

L.END_ROLE = "EndGrain"; C.PALETTE.update(EndGrain=(0.5, 0.4, 0.3))


def sunklog(seed, length, r):
    def build():
        rnd = random.Random(seed)
        L.trunk("Log", rnd, (0.0, 0.0, r * 0.92), r, length, 0.0, 0.02, seg=12, rings=8)
        for k in range(5):   # torn root flare at the butt (-X)
            d = Vector((-rnd.uniform(0.5, 1.0), rnd.uniform(-0.9, 0.9), rnd.uniform(-0.45, 0.2))).normalized()
            L.spike(f"Root{k}", "LogBark", Euler((0, 0, 0)).to_matrix(), Vector((0, 0, 0)), Vector((-length * 0.5 + 0.1, 0, r * 0.92)) + d * r * 0.5, d, r * rnd.uniform(0.22, 0.34), rnd.uniform(0.35, 0.7), seg=6, blunt=0.3)
        objs = [o for o in bpy.data.objects if o.type == 'MESH']
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
        return bpy.context.view_layer.objects.active
    return build


if __name__ == "__main__":
    out = f"{C.root()}/Assets/_Project/Art/Own/Riverbank"; man = {}
    for name, seed, length, r in (("Own_Env_SunkLog_01", 47, 3.6, 0.30), ("Own_Env_SunkLog_02", 48, 2.6, 0.22)):
        C.reset(); o = sunklog(seed, length, r)(); o.name = name
        bpy.context.view_layer.update(); rep = C.report(o); man[name] = rep
        p = f"{out}/{name}.fbx"
        if os.path.exists(p): os.chmod(p, 0o644)
        C.export_fbx(p)
        C.render_sheet(f"{C.root()}/Logs/blender/Riverbank/{name}.png", res=360, target=(0, 0, 0.4), dist=5.0)
        print("ASSET", json.dumps(rep))
    old = json.load(open(f"{out}/manifest.json")) if os.path.exists(f"{out}/manifest.json") else {}; old.update(man); json.dump(old, open(f"{out}/manifest.json", "w"), indent=1)
