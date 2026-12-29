"""Understorey shrubs (Own_Env_BushDense_01..03): replaces the dark rounded 'cabbage' leaf-dome bushes with real shrubs: many arching woody stems with
scanned anthurium leaf CARDS (Foliage role) along them, fuller and taller than the ground-cover bushes. Roles: Foliage, Bark. Run:
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/props_shrubs.py [-- Name ...]"""
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import props_ground2 as G
import bpy

SP = {
    "Own_Env_BushDense_01": G.bush(61, 16, 1.5, 0.75, 0.38, 0.6, nodes=(6, 9), wmul=1.3, leaf_pitch=(5, 60)),
    "Own_Env_BushDense_02": G.bush(62, 13, 1.9, 0.6, 0.4, 0.65, nodes=(7, 10), wmul=1.25, leaf_pitch=(10, 65)),
    "Own_Env_BushDense_03": G.bush(63, 18, 1.1, 0.95, 0.32, 0.52, nodes=(5, 8), wmul=1.35, leaf_pitch=(0, 45)),
}
if __name__ == "__main__":
    names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(SP)
    prev = f"{C.root()}/Logs/blender/Shrubs"
    for name in names:
        C.reset(); G.make_textures()
        o = SP[name](); o.name = name; C.ground(o); r = C.report(o)
        p = f"{C.root()}/Assets/_Project/Art/Own/Trees/{name}.fbx"
        if os.path.exists(p): os.chmod(p, 0o644)
        bpy.ops.object.select_all(action='SELECT')
        bpy.ops.export_scene.fbx(filepath=p, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                                 bake_space_transform=True, object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE', colors_type='LINEAR')
        os.makedirs(prev, exist_ok=True); G.preview(name, r["size_m"], prev)
        print("ASSET", json.dumps(r))
