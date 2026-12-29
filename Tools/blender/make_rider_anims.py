"""Rider animation clips for the Quaternius Superhero rig (Humanoid in Unity). Headless:
  Blender -b -P Tools/blender/make_rider_anims.py -- [--export DIR] [--sheet DIR]
Poses are authored as rotations about ARMATURE axes (Z up, character faces -Y, left arm = +X) applied on top of the rest T-pose; each is converted
to bone-local space so children inherit the parent's carried frame. Each clip is its own action exported as Rider_<Name>.fbx (armature only; Unity
copies the avatar from Superhero_Male_FullBody). Loop clips repeat frame 0 as the last frame."""
import bpy, math, os, sys
from mathutils import Matrix, Vector

SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/_Project/Art/Characters/Quaternius/Superhero_Male_FullBody.fbx")
FPS = 30
ARM = None
R = math.radians


def rot(axis, deg):
    return Matrix.Rotation(R(deg), 3, axis.upper())


def compose(steps):  # steps applied first-to-last in armature axes
    m = Matrix.Identity(3)
    for ax, d in steps:
        m = rot(ax, d) @ m
    return m


def set_pose(pose):
    for pb in ARM.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    for name, steps in pose.items():
        if name == "move":
            pb = ARM.pose.bones["pelvis"]
            M = pb.bone.matrix_local.to_3x3()
            pb.location = M.inverted() @ Vector(steps)
            continue
        pb = ARM.pose.bones[name]
        M = pb.bone.matrix_local.to_3x3()
        pb.rotation_quaternion = (M.inverted() @ compose(steps) @ M).to_quaternion()


def key(frame):
    for pb in ARM.pose.bones:
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        if pb.name == "pelvis":
            pb.keyframe_insert("location", frame=frame)


def L(s):  # side -> sign
    return 1 if s == "l" else -1


def arm(side, fwd=0.0, drop=80.0, elbow=0.0, out=0.0):
    """Arm hanging/raised. fwd: yaw toward the front (0..90). drop: pitch below horizontal. elbow: inward flex. out: extra sideways raise."""
    s = L(side)
    up = [("z", -90 * s * fwd / 90.0), ("x", drop * fwd / 90.0), ("y", s * drop * (1 - fwd / 90.0) - s * out)]
    # forward-yawed arms drop with an X pitch; hanging arms drop with a Y roll
    return {"upperarm_" + side: up, "lowerarm_" + side: [("z", -s * elbow)]}


def pose_base(**kw):
    p = {}
    for side in "lr":
        p.update(arm(side, **kw.get(side, {})))
    return p


def leg(side, thigh=0.0, knee=0.0, foot=0.0, splay=0.0):
    s = L(side)
    return {"thigh_" + side: [("x", -thigh), ("y", s * splay)], "calf_" + side: [("x", knee)], "foot_" + side: [("x", foot)]}


def merge(*ds):
    o = {}
    for d in ds:
        o.update(d)
    return o


def walk_cycle(t, stride=28, knee=55, armswing=22, bob=0.03, lean=6, carry=False, pushing=False):
    a = 2 * math.pi * t
    s, c = math.sin(a), math.cos(a)
    p = {}
    p.update(leg("l", thigh=stride * s, knee=knee * max(0.0, c) + 6, foot=-10 * max(0, c)))
    p.update(leg("r", thigh=-stride * s, knee=knee * max(0.0, -c) + 6, foot=-10 * max(0, -c)))
    p["move"] = (0, 0, -bob * abs(s) - 0.02)
    p["spine_01"] = [("x", lean), ("z", 4 * s)]
    p["spine_03"] = [("z", -4 * s)]
    return p, s


def _core_vec(name):
    """Read a Vector3 constant from Core PickupTuning so the animation, the preview and the game share ONE value (Assets/_Project/Scripts/Core/Level/PackageRules.cs)."""
    import re
    src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/_Project/Scripts/Core/Level/PackageRules.cs")).read()
    m = re.search(name + r"\s*=\s*new Vector3\(\s*([-\d.]+)f?\s*,\s*([-\d.]+)f?\s*,\s*([-\d.]+)f?\s*\)", src)
    if m is None: raise RuntimeError("PickupTuning." + name + " not found / not in 'new Vector3(x, y, z)' form in PackageRules.cs")
    return [float(x) for x in m.groups()]


_bx, _by, _bz = _core_vec("BoxSize"); _cx, _cy, _cz = _core_vec("CarryOffset")   # game axes: x right, y up, z forward
BOX_SZ = Vector((_bx, _bz, _by))                      # armature axes: x, y(depth), z(height)
BOX_C = Vector((_cx, -_cz, _cy))                      # forward is -Y here
HOLD = Vector((BOX_SZ.x / 2 + 0.03, BOX_C.y + BOX_SZ.y / 2 - 0.05, BOX_C.z + 0.01))   # left wrist: on the SIDE of the box, 5 cm inside its near face (right = mirrored)
_CARRY = {}


CARRY_LEAN = {"spine_01": [("x", -4)], "spine_02": [("x", -3)]}   # leaning back against the load; carry_idle/carry_walk use the same


def _arm_pose(side, a, b, c, cl=0.0):
    s = L(side)
    return {"clavicle_" + side: [("z", -s * cl)], "upperarm_" + side: [("z", -s * a), ("x", b)], "lowerarm_" + side: [("z", -s * c)], **CARRY_LEAN}


def solve_carry():
    """Grid-search upperarm yaw/pitch + elbow so each hand lands on the hold point (both hands, mirrored)."""
    if _CARRY:
        return _CARRY
    for side in "lr":
        tgt = Vector((HOLD.x * L(side), HOLD.y, HOLD.z))
        best = (1e9, None)

        def err(a, b, c, cl):
            set_pose(_arm_pose(side, a, b, c, cl)); bpy.context.view_layer.update()
            hand = ARM.pose.bones["hand_" + side].head; elbow = ARM.pose.bones["lowerarm_" + side].head
            pen = 0.0
            for q in (elbow, (elbow + hand) * 0.5):  # elbow and mid-forearm must stay outside the box volume
                if abs(q.x) < BOX_SZ.x / 2 + 0.01 and abs(q.y - BOX_C.y) < BOX_SZ.y / 2 and abs(q.z - BOX_C.z) < BOX_SZ.z / 2: pen += 1.0
            return (hand - tgt).length + pen
        for a in range(0, 100, 10):
            for b in range(-20, 100, 10):
                for c in range(40, 150, 10):
                    for cl in (0, 10, 20):
                        e = err(a, b, c, cl)
                        if e < best[0]: best = (e, (a, b, c, cl))
        a0, b0, c0, cl0 = best[1]
        for a in range(a0 - 8, a0 + 9, 2):
            for b in range(b0 - 8, b0 + 9, 2):
                for c in range(max(40, c0 - 8), c0 + 9, 2):
                    for cl in range(max(0, cl0 - 6), cl0 + 7, 3):
                        e = err(a, b, c, cl)
                        if e < best[0]: best = (e, (a, b, c, cl))
        print("INSPECT carry", side, best)
        _CARRY[side] = best[1]
    return _CARRY


def carry_arms(sway=0.0, hug=1.0, low=0.0):
    """Both hands holding a crate-sized box at the belly (angles solved so the palms touch it)."""
    sol = solve_carry(); o = {}
    for side in "lr":
        a, b, c, cl = sol[side]
        o.update(_arm_pose(side, a, b + low, c * hug, cl))
    return o


def push_arms(h=0.0):
    o = {}
    for side in "lr":
        s = L(side)
        o["upperarm_" + side] = [("z", -s * 86), ("x", -26 + h)]   # arms forward and down: the torso leans, palms land at chest height
        o["lowerarm_" + side] = [("z", -s * 28)]                  # elbows bent, not locked
    return o


# ------------------------------------------------------------------ clips: name -> (frames, loop, fn(t))
def jump_up(t):
    e = min(1.0, t * 1.6)
    p = merge(leg("l", thigh=50 * e + 6, knee=80 * e), leg("r", thigh=62 * e, knee=95 * e), pose_base(l=dict(fwd=40 * e, drop=75 - 45 * e, elbow=15 + 55 * e), r=dict(fwd=25 * e, drop=75 - 35 * e, elbow=15 + 45 * e)))
    p["move"] = (0, 0, 0.05 * e - 0.1 * (1 - e))
    p["spine_01"] = [("x", 4 - 6 * e)]
    return p


def fall(t):
    a = 2 * math.pi * t
    p = merge(leg("l", thigh=26 + 6 * math.sin(a), knee=50, splay=4), leg("r", thigh=14 - 6 * math.sin(a), knee=40, splay=-4),
              pose_base(l=dict(fwd=0, drop=15 + 10 * math.sin(a), out=0, elbow=40), r=dict(fwd=0, drop=15 - 10 * math.sin(a), elbow=40)))
    p["upperarm_l"] = [("y", 4 + 16 * math.sin(a)), ("z", -18)]    # arms out for balance around shoulder height, windmilling a little (not overhead)
    p["upperarm_r"] = [("y", -4 + 16 * math.sin(a)), ("z", 18)]
    p["lowerarm_l"] = [("z", -35)]; p["lowerarm_r"] = [("z", 35)]
    p["spine_01"] = [("x", 6), ("z", 3 * math.sin(a))]
    p["Head"] = [("x", -8)]
    for side in "lr": p["hand_" + side] = [("x", 0)]
    return p


def land(t):
    d = (1.0 - t * t * (3 - 2 * t)) ** 0.9  # starts already crouched (blends in from Fall), rises to standing
    p = merge(leg("l", thigh=80 * d, knee=115 * d, foot=-10 * d, splay=6 * d), leg("r", thigh=76 * d, knee=110 * d, foot=-10 * d, splay=-6 * d),
              pose_base(l=dict(fwd=60 * d, drop=40 - 10 * d, elbow=30 * d), r=dict(fwd=60 * d, drop=40 - 10 * d, elbow=30 * d)))
    p["move"] = (0, 0, -0.34 * d)
    p["spine_01"] = [("x", 26 * d)]
    p["spine_03"] = [("x", 8 * d)]
    return p


def carry_idle(t):
    br = math.sin(2 * math.pi * t)
    p = merge(leg("l", thigh=2, knee=3), leg("r", thigh=2, knee=3), carry_arms(low=2 * br))
    p["move"] = (0, 0, 0.004 * br)
    p["spine_01"] = [("x", -4 + 0.8 * br)]
    p["spine_02"] = [("x", -3)]
    p["Head"] = [("x", 8)]
    return p


def stand_idle(t):
    """Calm standing: breathing, a slow weight shift, arms relaxed at the sides with a soft elbow bend. Replaces the Quaternius idle, whose hand-to-head fidget read as a tic."""
    br = math.sin(2 * math.pi * t)
    sh = math.sin(2 * math.pi * t)  # one slow weight shift per loop
    p = merge(leg("l", thigh=1 + 1.5 * sh, knee=3 + 1.0 * max(0, sh)), leg("r", thigh=1 - 1.5 * sh, knee=3 + 1.0 * max(0, -sh)),
              pose_base(l={"drop": 76 + 2 * br, "elbow": 9}, r={"drop": 76 - 2 * br, "elbow": 9}))
    p["move"] = (0, 0, 0.004 * br)
    p["spine_01"] = [("x", 1.0 + 0.6 * br), ("z", 1.2 * sh)]
    p["spine_03"] = [("x", 0.5 * br)]
    p["Head"] = [("x", 1.0)]
    return p


def carry_walk(t):
    p, s = walk_cycle(t, stride=22, knee=48, bob=0.025, lean=-5, carry=True)
    p.update(carry_arms(low=3 * abs(s)))
    p["spine_02"] = [("x", -4), ("z", 3 * s)]
    p["Head"] = [("x", 8)]
    return p


def push(t):
    a = 2 * math.pi * t
    s, c = math.sin(a), math.cos(a)
    p = {}
    p.update(leg("l", thigh=24 + 22 * s, knee=18 + 40 * max(0, c), foot=-6))
    p.update(leg("r", thigh=24 - 22 * s, knee=18 + 40 * max(0, -c), foot=-6))
    p.update(push_arms(h=2 * s))
    p["move"] = (0, -0.1, -0.1 - 0.02 * abs(s))
    p["spine_01"] = [("x", 38)]
    p["spine_02"] = [("x", 12)]
    p["Head"] = [("x", -36)]
    return p


def pickup(t):
    # 0..0.4 squat + reach down, 0.4..0.55 grab, 0.55..1 rise into carry pose
    def sm(x):
        x = max(0.0, min(1.0, x))
        return x * x * (3 - 2 * x)
    down = sm(t / 0.4) - sm((t - 0.55) / 0.45)
    carry = sm((t - 0.5) / 0.5)
    p = merge(leg("l", thigh=82 * down + 2, knee=122 * down + 3, splay=8 * down), leg("r", thigh=78 * down + 2, knee=118 * down + 3, splay=-8 * down))
    reach = pose_base(l=dict(fwd=70, drop=55 * down + 40 * (1 - down), elbow=10), r=dict(fwd=70, drop=55 * down + 40 * (1 - down), elbow=10))
    ca = carry_arms()
    for k, v in reach.items():
        p[k] = [(ax, d * (1 - carry)) for ax, d in v]
    for k, v in ca.items():
        p[k] = [(ax, d) for ax, d in v] if carry >= 0.999 else [(ax, d * carry) for ax, d in v] + p.get(k, [])
    p["move"] = (0, -0.18 * down, -0.4 * down)
    p["spine_01"] = [("x", 38 * down - 4 * carry)]
    p["spine_03"] = [("x", 10 * down)]
    p["Head"] = [("x", -10 * down + 8 * carry)]
    return p


def stumble(t):
    a = 2 * math.pi * t
    lean = 18 * math.sin(math.pi * t) * 1.0 - 8
    p = merge(leg("l", thigh=30 * math.sin(a) + 12, knee=30), leg("r", thigh=-20 * math.sin(a) + 8, knee=20 + 20 * math.sin(a) ** 2))
    p["upperarm_l"] = [("y", -40 + 30 * math.sin(a * 2)), ("z", -20), ("x", -10)]
    p["upperarm_r"] = [("y", 40 - 30 * math.sin(a * 2 + 1)), ("z", 20), ("x", -10)]
    p["lowerarm_l"] = [("z", 25)]
    p["lowerarm_r"] = [("z", -25)]
    p["spine_01"] = [("x", lean), ("z", 8 * math.sin(a))]
    p["move"] = (0, 0, -0.06)
    return p


CLIPS = {
    "JumpUp": (14, False, jump_up), "Fall": (24, True, fall), "Land": (14, False, land),
    "StandIdle": (120, True, stand_idle), "CarryIdle": (48, True, carry_idle), "CarryWalk": (32, True, carry_walk),
    "Push": (36, True, push), "Pickup": (40, False, pickup), "Stumble": (30, False, stumble),
}


def build():
    global ARM
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.abspath(SRC))
    ARM = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    bpy.context.scene.render.fps = FPS
    ARM.animation_data_create()
    actions = {}
    for name, (n, loop, fn) in CLIPS.items():
        act = bpy.data.actions.new("Rider_" + name)
        ARM.animation_data.action = act
        for f in range(n + 1 if loop else n):
            ph = f / n if loop else (f / (n - 1))
            set_pose(fn(ph % 1.0 if loop else ph))
            key(1 + f)
        if loop:  # last frame == first for a seamless loop
            set_pose(fn(0.0)); key(1 + n)
        act.use_fake_user = True
        actions[name] = act
    return actions


def render_sheet(outdir, actions):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'SINGLE'
    sc.display.shading.single_color = (0.75, 0.62, 0.45)
    sc.render.resolution_x, sc.render.resolution_y = 320, 420
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.18, 0.2, 0.22)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam)
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.5
    cam.location = (7, -0.3, 0.95); cam.rotation_euler = (math.pi / 2, 0, math.pi / 2)
    sc.camera = cam
    os.makedirs(outdir, exist_ok=True)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, HOLD.y, HOLD.z)); box = bpy.context.object; box.scale = (BOX_SZ.x, BOX_SZ.y, BOX_SZ.z); box.name = "HoldBox"; box.parent = ARM; box.location = tuple(BOX_C)
    box.hide_render = True
    for name, (n, loop, fn) in CLIPS.items():
        box.hide_render = not name.startswith("Carry")
        ARM.animation_data.action = actions[name]
        for i, ph in enumerate((0.0, 0.34, 0.67) if not loop else (0.0, 0.25, 0.5)):
            sc.frame_set(int(1 + ph * (n - 1)))
            sc.render.filepath = os.path.join(outdir, "%s_%d.png" % (name, i))
            bpy.ops.render.render(write_still=True)
            if name.startswith("Carry") or name == "Push":  # front view: side-on hides left/right clipping
                cam.location = (0.0, -7, 0.95); cam.rotation_euler = (math.pi / 2, 0, 0)
                sc.render.filepath = os.path.join(outdir, "%s_front_%d.png" % (name, i))
                bpy.ops.render.render(write_still=True)
                cam.location = (7, -0.3, 0.95); cam.rotation_euler = (math.pi / 2, 0, math.pi / 2)


def export(outdir, actions, only=None):
    os.makedirs(outdir, exist_ok=True)
    for name, act in actions.items():
        if only and name not in only: continue
        ARM.animation_data.action = act
        for o in bpy.data.objects:
            o.select_set(o == ARM)
        bpy.context.view_layer.objects.active = ARM
        n = CLIPS[name][0]
        bpy.context.scene.frame_start, bpy.context.scene.frame_end = 1, n + 1 if CLIPS[name][1] else n
        bpy.ops.export_scene.fbx(filepath=os.path.join(outdir, "Rider_%s.fbx" % name), use_selection=True, object_types={'ARMATURE'},
                                 bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0,
                                 add_leaf_bones=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL')


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    acts = build()
    if "--sheet" in argv:
        render_sheet(argv[argv.index("--sheet") + 1], acts)
    if "--export" in argv:
        export(argv[argv.index("--export") + 1], acts, argv[argv.index("--only") + 1].split(",") if "--only" in argv else None)
    print("INSPECT done", list(acts))
