"""Exports the zombie animation set (D-130, head lift D-136) from Quaternius' Universal Animation Library 1 and 2 (CC0) as one FBX:
the shared UE style skeleton (no mesh) with only the clips the zombies use, each as its own take.

Run: Blender -b --factory-startup -P tools/art/blender_zombie_anims.py -- <UAL1.glb> <UAL2.glb> <out.fbx>
"""
import math
import sys

import bpy
from mathutils import Matrix, Vector

ual1, ual2, out = sys.argv[sys.argv.index("--") + 1:][:3]
KEEP = {
    "Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Hit_Chest", "Hit_Head", "Death01", "Dance_Loop", "Punch_Jab",
    "Zombie_Idle_Loop", "Zombie_Walk_Fwd_Loop", "Zombie_Scratch", "Hit_Knockback", "LayToIdle", "Crouch_Idle_Loop",
}

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=ual1)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
first = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=ual2)
for o in list(bpy.data.objects):
    if o not in first or o.type != "ARMATURE":
        bpy.data.objects.remove(o)
for a in list(bpy.data.actions):
    base = a.name.split(".")[0]
    if base not in KEEP or a.name != base and base in [x.name for x in bpy.data.actions]:
        bpy.data.actions.remove(a)
names = sorted(a.name for a in bpy.data.actions)
print("ACTIONS", names)
for a in bpy.data.actions:
    a.use_fake_user = True
# The Quaternius zombie clips hang the head 45 to 60 degrees forward (a normal walk is about 15), so zombies stared at
# the ground. Lift neck and head about the body's side axis so the head sits about 25 degrees forward: still hunched,
# but looking ahead (D-136). Constant per clip, so the clip's own head bob is kept.
HEAD_TARGET = 25.0
LIFT = ("Zombie_Idle_Loop", "Zombie_Walk_Fwd_Loop", "Zombie_Scratch")


def head_tilt(arm):
    """Forward lean of the head bone in world space (the glTF armature object is itself rotated)."""
    head = arm.pose.bones["Head"]
    y = ((arm.matrix_world @ head.matrix).to_3x3() @ Vector((0, 1, 0))).normalized()
    forward = (arm.matrix_world.to_3x3() @ Vector((0, -1, 0)))
    forward.z = 0
    return math.degrees(math.atan2(y.dot(forward.normalized()), y.z))


def rotate_about(pb, axis, degrees):
    pivot = pb.matrix.translation.copy()
    r = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(degrees), 4, axis) @ Matrix.Translation(-pivot)
    pb.matrix = r @ pb.matrix
    bpy.context.view_layer.update()


arm.animation_data_create()
for name in LIFT:
    act = bpy.data.actions[name]
    arm.animation_data.action = act
    if getattr(act, "slots", None):  # Blender 4.4+: an action from the second library needs its slot bound here
        arm.animation_data.action_slot = act.slots[0]
    frames = range(int(act.frame_range[0]), int(act.frame_range[1]) + 1)
    tilts = []
    for f in frames:
        bpy.context.scene.frame_set(f)
        tilts.append(head_tilt(arm))
    lift = max(0.0, sum(tilts) / len(tilts) - HEAD_TARGET)
    # The body's side axis (world X, body faces -Y) in armature space; rotating about -X tips the head back up.
    side = (arm.matrix_world.inverted().to_3x3() @ Vector((1, 0, 0))).normalized()
    for f in frames:
        bpy.context.scene.frame_set(f)
        for bone, share in (("neck_01", 0.4), ("Head", 0.6)):
            pb = arm.pose.bones[bone]
            rotate_about(pb, -side, lift * share)
            pb.keyframe_insert("rotation_quaternion" if pb.rotation_mode == "QUATERNION" else "rotation_euler", frame=f)
    bpy.context.scene.frame_set(frames[len(frames) // 2])
    print(f"LIFT {name}: head {sum(tilts) / len(tilts):.0f} -> {head_tilt(arm):.0f} degrees (lift {lift:.0f})")

arm.animation_data.action = bpy.data.actions[names[0]]
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE"}, apply_scale_options="FBX_SCALE_UNITS",
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5, axis_forward="-Z", axis_up="Y",
                         armature_nodetype="NULL", primary_bone_axis="Y", secondary_bone_axis="X")
print("exported", out)
