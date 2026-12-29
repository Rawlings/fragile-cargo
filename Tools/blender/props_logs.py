"""Own_Env_Log_01/02 rebuilt with dry bark (props_trees2 patches paint(): no moss ramp on Bark, which rendered as lime cylinders in game). Moss patches keep the Moss role. Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_logs.py"""
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import props_trees as T
import props_trees2   # noqa: F401  (side effect: T.paint = dry bark)
if __name__ == "__main__":
    out = f"{C.root()}/Assets/_Project/Art/Own/Trees"
    for name in ("Own_Env_Log_01", "Own_Env_Log_02"):
        C.reset(); o = T.BUILDERS[name](); o.name = name; C.ground(o); r = C.report(o)
        p = f"{out}/{name}.fbx"
        if os.path.exists(p): os.chmod(p, 0o644)
        C.export_fbx(p)
        C.render_sheet(f"{C.root()}/Logs/blender/Trees/{name}.png", res=360, target=(0, 0, r["size_m"][2] / 2), dist=max(r["size_m"]) * 1.7 + 0.5)
        print("ASSET", json.dumps(r))
