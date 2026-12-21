"""Makes the crawling zombie's clips (idle, crawl, attack, flinch, death) on the shared UE style skeleton of Quaternius'
Universal Animation Library (CC0), because the library has no crawl. Every pose is solved from where the hands, elbows
and head should be, so a hand that holds the ground moves back exactly as fast as the body goes forward.

Run: Blender -b --factory-startup -P tools/art/blender_crawler_anims.py -- <UAL1.glb> <out.fbx> [<picture folder>]
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
source, out = args[:2]
pictures = args[2] if len(args) > 2 else None

FPS = 30
SPEED = 0.8      # metres a second the crawl covers (ZombiePopulation uses the same)
STRIDE = 40      # frames of one crawl cycle, both arms
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
FORWARD = -Y     # the body faces -Y in Blender

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = FPS
bpy.ops.import_scene.gltf(filepath=source)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)
arm.animation_data_clear()
for pb in arm.pose.bones:
    pb.matrix_basis.identity()
    pb.rotation_mode = "QUATERNION"
bpy.context.view_layer.update()

world = arm.matrix_world.copy()
REST = {pb.name: (world @ pb.matrix).copy() for pb in arm.pose.bones}
ORDER = [pb.name for pb in arm.pose.bones]  # parents first
CHILD = {"upperarm": "lowerarm", "lowerarm": "hand", "thigh": "calf", "calf": "foot"}


def rest_dir(bone, to):
    return (REST[to].translation - REST[bone].translation).normalized()


def frame(direction, hinge):
    """Axes of a limb part: along it, its hinge, and the third."""
    d = direction.normalized()
    h = (hinge - d * hinge.dot(d)).normalized()
    return Matrix((d, h, d.cross(h))).transposed()


def palm(fingers, back):
    """Axes of a hand: along the fingers and out of its back."""
    return frame(fingers, back)


def set_rotation(bone, rotation):
    """Turns a bone to a world rotation, keeping its place on the parent."""
    pb = arm.pose.bones[bone]
    at = (world @ pb.matrix).translation
    scale = REST[bone].to_scale()
    pb.matrix = world.inverted() @ Matrix.LocRotScale(at, rotation, scale)
    bpy.context.view_layer.update()


def turn(bone, matrix):
    set_rotation(bone, matrix @ REST[bone].to_3x3().normalized())


def place(bone):
    return (world @ arm.pose.bones[bone].matrix).translation


def limb(upper, lower, end, target, pole, hinge_rest):
    """Two bone solve: the end reaches the target, the middle joint points to the pole."""
    a = (REST[lower].translation - REST[upper].translation).length
    b = (REST[end].translation - REST[lower].translation).length
    root = place(upper)
    to = target - root
    length = min(to.length, (a + b) * 0.995)
    to.normalize()
    side = (pole - to * pole.dot(to)).normalized()
    along = (a * a - b * b + length * length) / (2 * length)
    middle = root + to * along + side * math.sqrt(max(0.0, a * a - along * along))
    tip = root + to * length
    d1, d2 = (middle - root).normalized(), (tip - middle).normalized()
    hinge = d1.cross(d2)
    if hinge.length < 1e-4:
        hinge = d1.cross(-side)
    for bone, nxt, d in ((upper, lower, d1), (lower, end, d2)):
        turn(bone, frame(d, hinge) @ frame(rest_dir(bone, nxt), hinge_rest).transposed())


def rx(deg):
    return Matrix.Rotation(math.radians(deg), 3, "X")


def ry(deg):
    return Matrix.Rotation(math.radians(deg), 3, "Y")


def rz(deg):
    return Matrix.Rotation(math.radians(deg), 3, "Z")


def pose(p):
    """One pose. Angles in degrees: 90 pitch lies flat, less lifts the front. Hands are relative to the rest shoulders' line."""
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()
    pelvis = arm.pose.bones["pelvis"]
    sway = rz(p["yaw"]) @ ry(p["roll"])
    m = Matrix.LocRotScale(Vector((p["x"], p["y"], p["height"])), sway @ rx(p["pitch"][0]) @ REST["pelvis"].to_3x3().normalized(), REST["pelvis"].to_scale())
    pelvis.matrix = world.inverted() @ m
    bpy.context.view_layer.update()
    # The back bends up towards the neck and turns against the hips.
    for i, bone in enumerate(("spine_01", "spine_02", "spine_03")):
        turn(bone, rz(p["yaw"] * (1 - 0.8 * (i + 1))) @ ry(p["roll"] * (1 - 0.6 * (i + 1))) @ rx(p["pitch"][i + 1]))
    turn("neck_01", rz(p["look"] * 0.4) @ rx(p["pitch"][4]))
    turn("Head", rz(p["look"]) @ ry(p["tilt"]) @ rx(p["pitch"][5]))
    for s, sign in (("l", 1), ("r", -1)):
        hand = p["hand_" + s]
        clavicle = "clavicle_" + s
        reach = p["reach_" + s]
        turn(clavicle, rz(-sign * reach * 22) @ rx(p["pitch"][3]))
        limb("upperarm_" + s, "lowerarm_" + s, "hand_" + s, hand, Vector((sign * 1.0, 0.25, p["elbow_" + s])), Vector((0, 0, -sign)))
        # Palm on the ground, fingers forward and a little inward; the wrist bends when the hand is off the ground.
        fingers = (FORWARD + X * (-sign * 0.25) + Z * p["wrist_" + s]).normalized()
        turn("hand_" + s, palm(fingers, Z) @ palm(rest_dir("hand_" + s, "middle_01_" + s), Z).transposed())
        knee, foot = p["knee_" + s], p["foot_" + s]
        limb("thigh_" + s, "calf_" + s, "foot_" + s, foot, knee, X)
        # Feet lie on their instep, toes behind.
        turn("foot_" + s, rz(-sign * 12) @ rx(165) @ Matrix.Identity(3))
    curl = p["curl"]
    for pb in arm.pose.bones:
        for finger in ("index", "middle", "ring", "pinky"):
            if pb.name.startswith(finger):
                pb.rotation_quaternion = Matrix.Rotation(math.radians(curl), 3, "X").to_quaternion()
    bpy.context.view_layer.update()


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


GROUND_HAND = 0.045


def base():
    return dict(x=0.0, y=0.62, height=0.135, yaw=0.0, roll=0.0, look=0.0, tilt=0.0,
                pitch=[88, 80, 70, 62, 48, 14],  # pelvis, three spine bones, neck, head: lying hips, lifted chest, face ahead
                hand_l=Vector((0.24, -0.42, GROUND_HAND)), hand_r=Vector((-0.24, -0.30, GROUND_HAND)),
                reach_l=0.0, reach_r=0.0, elbow_l=0.15, elbow_r=0.15, wrist_l=0.0, wrist_r=0.0,
                knee_l=Vector((0.5, 0, 0.3)), knee_r=Vector((-0.3, 0, 0.3)),
                foot_l=Vector((0.16, 1.40, 0.09)), foot_r=Vector((-0.13, 1.43, 0.09)), curl=14)


def crawl(t):
    """t 0..1 over a cycle. Each hand holds the ground for 60 percent of it, the other reaches."""
    p = base()
    hold = 0.6
    travel = SPEED * STRIDE / FPS * hold
    for s, sign, phase in (("l", 1, 0.0), ("r", -1, 0.5)):
        u = (t + phase) % 1.0
        front = -0.56
        if u < hold:
            y, z, x, reach = front + travel * (u / hold), GROUND_HAND, 0.23, 1 - 2 * u / hold
        else:
            v = (u - hold) / (1 - hold)
            y = front + travel * (1 - smooth(v))
            z = GROUND_HAND + 0.13 * math.sin(v * math.pi)
            x = 0.23 + 0.07 * math.sin(v * math.pi)
            reach = -1 + 2 * smooth(v)
            p["wrist_" + s] = -0.5 * math.sin(v * math.pi)
        p["hand_" + s] = Vector((sign * x, y, z))
        p["reach_" + s] = reach
    a = t * 2 * math.pi
    p["yaw"] = 7 * math.cos(a - 0.6)
    p["roll"] = 6 * math.cos(a - 0.3)
    p["x"] = 0.025 * math.cos(a - 0.6)
    p["y"] += 0.018 * math.cos(2 * a)
    lift = 4 * math.sin(2 * a + 0.8)
    p["pitch"] = [88, 80 + lift * 0.3, 70 + lift * 0.6, 62 + lift, 48 + lift, 14 + lift * 0.4]
    p["look"] = -5 * math.cos(a)
    p["tilt"] = 7 * math.sin(a)
    # The left leg pushes with a drawn up knee, the right one is dead weight.
    push = smooth(0.5 - 0.5 * math.cos(a + 2.4))
    p["foot_l"] = Vector((0.22 + 0.10 * push, 1.42 - 0.30 * push, 0.09))
    p["knee_l"] = Vector((1.0, 0, 0.12))
    p["foot_r"] = Vector((-0.14 + 0.03 * math.sin(a), 1.43, 0.09))
    return p


def idle(t):
    p = base()
    a = t * 2 * math.pi
    breath = math.sin(a * 2)
    p["pitch"] = [88, 81 + breath * 0.6, 72 + breath * 1.2, 64 + breath * 1.6, 50 + breath, 16 + 3 * math.sin(a)]
    p["look"] = 16 * math.sin(a)
    p["tilt"] = 9 * math.sin(a + 1.1)
    p["hand_l"] = Vector((0.25, -0.40, GROUND_HAND))
    p["hand_r"] = Vector((-0.26, -0.24, GROUND_HAND))
    return p


def attack(t):
    """Rears up on the left arm, swipes with the right one (lands at 55 percent) and sinks back."""
    p = idle(0)
    up = smooth(t / 0.4) * (1 - smooth((t - 0.7) / 0.3))
    raised = smooth(t / 0.38) * (1 - smooth((t - 0.42) / 0.16))
    struck = smooth((t - 0.42) / 0.14) * (1 - smooth((t - 0.72) / 0.28))
    p["pitch"] = [88 - 3 * up, 81 - 8 * up, 72 - 16 * up, 64 - 22 * up, 50 - 24 * up, 16 - 8 * up + 10 * struck]
    p["look"] = -14 * raised + 8 * struck
    p["roll"] = 8 * raised - 5 * struck
    start = p["hand_r"]
    high = Vector((-0.42, -0.40, 0.72))
    low = Vector((-0.02, -0.86, 0.34))
    p["hand_r"] = start.lerp(high, raised).lerp(low, struck)
    p["elbow_r"] = 0.15 + 0.5 * raised
    p["reach_r"] = 0.9 * struck
    p["wrist_r"] = 0.9 * raised - 0.4 * struck
    p["curl"] = 14 + 22 * max(raised, struck)
    return p


def flinch(t):
    """A hit knocks the chest down and the head aside; it catches itself at once."""
    p = idle(0)
    knock = smooth(t / 0.22) * (1 - smooth((t - 0.3) / 0.7))
    p["pitch"] = [88, 81 + 4 * knock, 72 + 9 * knock, 64 + 14 * knock, 50 + 22 * knock, 16 + 34 * knock]
    p["look"] = 22 * knock
    p["tilt"] = p["tilt"] - 14 * knock
    p["roll"] = -7 * knock
    p["curl"] = 14 + 20 * knock
    return p


def death(t):
    """The arms give way: the chest drops, the head turns aside and everything lies still."""
    p = idle(0)
    fall = smooth(t / 0.45)
    settle = math.sin(min(1.0, max(0.0, (t - 0.42) / 0.25)) * math.pi) * 1.5
    flat = [90, 90, 90, 89 - settle, 88, 84]
    p["pitch"] = [a + (b - a) * fall for a, b in zip(p["pitch"], flat)]
    p["height"] = 0.135 - 0.005 * fall
    p["look"] = p["look"] + (34 - p["look"]) * smooth((t - 0.1) / 0.45)
    p["tilt"] = p["tilt"] * (1 - fall)
    p["hand_l"] = p["hand_l"].lerp(Vector((0.34, -0.52, 0.03)), fall)
    p["hand_r"] = p["hand_r"].lerp(Vector((-0.46, 0.02, 0.03)), fall)
    p["elbow_l"] = p["elbow_r"] = 0.15 - 0.1 * fall
    p["curl"] = 14 + 10 * fall
    return p


CLIPS = {"Crawl_Idle_Loop": (idle, 100), "Crawl_Fwd_Loop": (crawl, STRIDE), "Crawl_Attack": (attack, 42), "Crawl_Hit": (flinch, 18), "Crawl_Death": (death, 45)}
arm.animation_data_create()
for name, (make, length) in CLIPS.items():
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    arm.animation_data.action = action
    last = {}
    for f in range(0, length + 1):
        pose(make(f / length))
        for pb in arm.pose.bones:
            q = pb.rotation_quaternion
            if pb.name in last and q.dot(last[pb.name]) < 0:
                pb.rotation_quaternion = -q
            last[pb.name] = pb.rotation_quaternion.copy()
            pb.keyframe_insert("rotation_quaternion", frame=f)
            if pb.name == "pelvis":
                pb.keyframe_insert("location", frame=f)
    print("CLIP", name, length, "frames")

if pictures:
    os.makedirs(pictures, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.show_shadows = True
    scene.display.shading.color_type = "SINGLE"
    scene.display.shading.single_color = (0.62, 0.66, 0.6)
    scene.render.resolution_x, scene.render.resolution_y = 520, 340
    bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, 0))
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.lens = 38
    scene.collection.objects.link(camera)
    scene.camera = camera
    for view, at in (("side", Vector((3.0, -0.6, 0.9))), ("front", Vector((1.3, -2.7, 1.0))), ("close", Vector((0.9, -1.5, 0.35)))):
        camera.location = at
        camera.rotation_euler = (Vector((0, -0.25 if view == "close" else 0.3, 0.12 if view == "close" else 0.2)) - at).to_track_quat("-Z", "Y").to_euler()
        for name, (_, length) in CLIPS.items():
            arm.animation_data.action = bpy.data.actions[name]
            if getattr(bpy.data.actions[name], "slots", None):
                arm.animation_data.action_slot = bpy.data.actions[name].slots[0]
            for i in range(4):
                scene.frame_set(int(length * i / (4 if name.endswith("Loop") else 3)))
                scene.render.filepath = os.path.join(pictures, f"{name}_{view}_{i}.png")
                bpy.ops.render.render(write_still=True)

bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm


def export(path, animated):
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE"}, apply_scale_options="FBX_SCALE_UNITS",
                             add_leaf_bones=False, bake_anim=animated, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.2, axis_forward="-Z", axis_up="Y",
                             armature_nodetype="NULL", primary_bone_axis="Y", secondary_bone_axis="X")
    print("exported", path)


export(out, True)
# Unity takes the first frame of a file without a mesh as its neutral pose, here a crawl, and then retargets everything
# wrongly. So the skeleton in its rest pose goes into a file of its own, and Unity reads the clips with that one's avatar.
arm.animation_data_clear()
for pb in arm.pose.bones:
    pb.matrix_basis.identity()
bpy.context.view_layer.update()
export(os.path.splitext(out)[0] + "_Rest.fbx", False)
