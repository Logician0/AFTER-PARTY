"""Exports the player animation set (D-163) from Quaternius' Universal Animation Library 1 and 2 (CC0), root motion
versions, as one FBX: the shared UE style skeleton (no mesh) with only the clips the player uses, each as its own take.
Root motion stays in the clips so Unity can measure each clip's ground speed; the game moves the character itself
(Animator.applyRootMotion is off), so motion is never applied twice.

Run: Blender -b --factory-startup -P tools/art/blender_player_anims.py -- <UAL1_RM.glb> <UAL2_RM.glb> <out.fbx>
"""
import sys

import bpy

ual1, ual2, out = sys.argv[sys.argv.index("--") + 1:][:3]
KEEP = {
    "Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Crouch_Idle_Loop", "Crouch_Fwd_Loop",
    "Jump_Start", "Jump_Loop", "Jump_Land", "Roll", "Interact", "PickUp_Table", "ClimbUp_1m", "Hit_Chest", "Death01",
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
missing = KEEP - set(names)
if missing:
    raise SystemExit(f"missing clips {sorted(missing)}")
for a in bpy.data.actions:
    a.use_fake_user = True
arm.animation_data_create()
arm.animation_data.action = bpy.data.actions[names[0]]
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE"}, apply_scale_options="FBX_SCALE_UNITS",
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5, axis_forward="-Z", axis_up="Y",
                         armature_nodetype="NULL", primary_bone_axis="Y", secondary_bone_axis="X")
print("exported", out)
