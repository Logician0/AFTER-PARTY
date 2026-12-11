"""Generates the clothed, rigged characters (D-135) with MPFB2 (MakeHuman for Blender) and its CC0 system assets.

Each character is a MakeHuman body shaped by macro settings, with a CC0 skin, eyes, eyebrows, hair, modelled
clothes and shoes fitted to the body (body hidden under clothes is masked away), rigged with MPFB's game engine
skeleton and exported as FBX for a Unity Humanoid import. A JSON manifest beside each FBX lists every mesh and the
CC0 textures it uses (tools/art/paint_humans.py turns those into zombie textures).

Runs in an isolated Blender profile (SourceArt/Tools/blender_mpfb) where MPFB2 and the asset pack are installed:
  tools/art/run_mpfb.sh tools/art/blender_humans.py -- <out dir> [ids...]
"""
import json
import os
import shutil
import sys

import bpy
from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.locationservice import LocationService

DATA = LocationService.get_user_data()
# Owner approved CC-BY community packs (underwear03, suits03: swimwear and dresses), unpacked in SourceArt (D-136).
CLOTHES_BUDGET = 9000  # triangles per garment
PACKS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "SourceArt", "Downloads", "makehuman")

M, F = 1.0, 0.0
# id: (gender, age 0..1 (0.5 = 25 yrs), muscle, weight, height, skin, hair, eyebrows, clothes)
CHARACTERS = {
    "business_m": (M, 0.62, 0.5, 0.55, 0.65, "middleage_caucasian_male", "short02", "eyebrow001", ["male_elegantsuit01", "shoes04"]),
    "business_m2": (M, 0.55, 0.45, 0.6, 0.5, "young_african_male", "short04", "eyebrow002", ["male_elegantsuit01", "shoes04"]),
    "business_f": (F, 0.52, 0.45, 0.45, 0.5, "young_caucasian_female", "bob02", "eyebrow010", ["female_elegantsuit01", "shoes04"]),
    "casual_m": (M, 0.5, 0.55, 0.5, 0.55, "young_caucasian_male", "short01", "eyebrow003", ["male_casualsuit01", "shoes02"]),
    "casual_m2": (M, 0.48, 0.5, 0.55, 0.5, "young_asian_male", "short03", "eyebrow004", ["male_casualsuit05", "shoes06"]),
    "casual_m3": (M, 0.5, 0.6, 0.45, 0.6, "young_african_male", "short04", "eyebrow005", ["male_casualsuit06", "shoes05"]),
    "casual_m4": (M, 0.6, 0.45, 0.65, 0.5, "middleage_asian_male", "short02", "eyebrow006", ["male_casualsuit03", "shoes01"]),
    "casual_f": (F, 0.48, 0.45, 0.45, 0.5, "young_asian_female", "long01", "eyebrow011", ["female_casualsuit01", "shoes06"]),
    "beach_f": (F, 0.45, 0.5, 0.4, 0.5, "young_caucasian_female2", "ponytail01", "eyebrow012", ["female_casualsuit02", "shoes05"]),
    "party_f": (F, 0.45, 0.5, 0.42, 0.52, "young_african_female", "braid01", "eyebrow010", ["female_sportsuit01", "shoes06"]),
    "party_m": (M, 0.46, 0.55, 0.45, 0.55, "young_caucasian_male2", "short01", "eyebrow003", ["male_casualsuit04", "shoes06"]),
    "guard_m": (M, 0.55, 0.75, 0.6, 0.65, "middleage_african_male", "short04", "eyebrow007", ["male_elegantsuit01", "shoes03"]),
    "worker_m": (M, 0.58, 0.65, 0.6, 0.55, "middleage_caucasian_male", "short03", "eyebrow008", ["male_worksuit01", "shoes03"]),
    # Swimwear and dresses from the CC-BY packs (D-136)
    "bikini_f": (F, 0.44, 0.5, 0.4, 0.52, "young_caucasian_female", "long01", "eyebrow011", ["elvs_all_tied_up_bikini"]),
    "bikini_f2": (F, 0.46, 0.5, 0.42, 0.5, "young_african_female", "ponytail01", "eyebrow012", ["elvs_bandeau_swimwear_top_1", "elvs_swimwear_micro_shorts"]),
    "swimsuit_f": (F, 0.48, 0.5, 0.45, 0.48, "young_asian_female", "braid01", "eyebrow010", ["mindfront_f_one-piece_swimsuit_01"]),
    "dress_red_f": (F, 0.47, 0.45, 0.42, 0.52, "young_caucasian_female2", "bob02", "eyebrow011", ["elvs_vintage_swimwear1_50s_strapless", "shoes04"]),
    "dress_tennis_f": (F, 0.45, 0.55, 0.4, 0.55, "young_caucasian_female", "ponytail01", "eyebrow012", ["punkduck_tennis_dress", "shoes02"]),
    "dress_hoodie_f": (F, 0.46, 0.45, 0.48, 0.5, "young_asian_female", "long01", "eyebrow010", ["elvs_sporty_tracksuit_hoodie_dress1", "shoes05"]),
    "romper_f": (F, 0.44, 0.5, 0.4, 0.5, "young_african_female", "bob02", "eyebrow011", ["punkduck_halterneck_romper", "shoes04"]),
}


def clothes_path(name):
    """A clothes item from the CC0 system assets, else from the approved CC-BY packs."""
    system = os.path.join(DATA, "clothes", name, name + ".mhclo")
    if os.path.exists(system):
        return system
    for pack in sorted(os.listdir(PACKS)):
        path = os.path.join(PACKS, pack, "clothes", name, name + ".mhclo")
        if os.path.exists(path):
            return path
    raise FileNotFoundError("clothes " + name)


def material_of(mhclo):
    """The MHMAT a clothes file names on its 'material' line (falls back to <name>.mhmat)."""
    folder = os.path.dirname(mhclo)
    for line in open(mhclo, encoding="utf-8", errors="ignore"):
        parts = line.split()
        if len(parts) >= 2 and parts[0] == "material":
            return os.path.join(folder, parts[1])
    return os.path.splitext(mhclo)[0] + ".mhmat"


def mhmat_textures(mhmat):
    """Diffuse and normal texture paths named in an MHMAT file."""
    folder, found = os.path.dirname(mhmat), {}
    for line in open(mhmat, encoding="utf-8", errors="ignore"):
        parts = line.split()
        if len(parts) >= 2 and parts[0] in ("diffuseTexture", "normalmapTexture"):
            found["diff" if parts[0] == "diffuseTexture" else "nor"] = os.path.join(folder, parts[1])
    return found


def build(cid, spec, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gender, age, muscle, weight, height, skin, hair, brows, clothes = spec
    macro = {"gender": gender, "age": age, "muscle": muscle, "weight": weight, "proportions": 0.6, "height": height,
             "cupsize": 0.5, "firmness": 0.6, "race": {"asian": 0.33, "caucasian": 0.33, "african": 0.33}}
    basemesh = HumanService.create_human(mask_helpers=True, detailed_helpers=False, extra_vertex_groups=True,
                                         feet_on_ground=False, scale=0.1, macro_detail_dict=macro)
    # Fit the rig to the centred body, then lift rig and body together onto the ground. (MPFB's feet_on_ground moves
    # only the mesh, leaving the bones 0.8 m low, which wrecks humanoid retargeting in Unity.)
    lowest = min(v.co.z for v in basemesh.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.vertices)
    HumanService.add_builtin_rig(basemesh, "game_engine")
    basemesh.parent.location.z = -lowest
    skin_mhmat = os.path.join(DATA, "skins", skin, skin + ".mhmat")
    HumanService.set_character_skin(skin_mhmat, basemesh, skin_type="MAKESKIN")
    meshes = {basemesh.name: {"kind": "Body", **mhmat_textures(skin_mhmat)}}

    def add(kind, path):
        before = set(bpy.data.objects)
        HumanService.add_mhclo_asset(path, basemesh, asset_type=kind, subdiv_levels=0, material_type="MAKESKIN")
        for obj in set(bpy.data.objects) - before:
            if obj.type == "MESH":
                mat = material_of(path)
                meshes[obj.name] = {"kind": kind, **(mhmat_textures(mat) if os.path.exists(mat) else {})}

    add("Eyes", os.path.join(DATA, "eyes", "low-poly", "low-poly.mhclo"))
    eye = os.path.join(DATA, "eyes", "materials", "brown.mhmat")
    for name, info in meshes.items():
        if info["kind"] == "Eyes":
            info.update(mhmat_textures(eye))
    add("Eyebrows", os.path.join(DATA, "eyebrows", brows, brows + ".mhclo"))
    add("Hair", os.path.join(DATA, "hair", hair, hair + ".mhclo"))
    for c in clothes:
        add("Clothes", clothes_path(c))

    # Drop subdivision so the game mesh is the base resolution; masks (body under clothes) are applied on export.
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            for mod in list(obj.modifiers):
                if mod.type == "SUBSURF":
                    obj.modifiers.remove(mod)

    # Bake each mesh for export: fold shape keys (body shape) into the mesh, then apply masks (helper geometry and
    # body hidden under clothes). Blender's FBX exporter skips modifiers on meshes that still have shape keys.
    for obj in [o for o in bpy.data.objects if o.type == "MESH"]:
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        if obj.data.shape_keys:
            bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
        for mod in list(obj.modifiers):
            if mod.type != "ARMATURE":
                bpy.ops.object.modifier_apply(modifier=mod.name)
        # Some community clothes are very dense (the tied bikini is 150k triangles): cap each garment's budget.
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        if meshes.get(obj.name, {}).get("kind") == "Clothes" and tris > CLOTHES_BUDGET:
            dec = obj.modifiers.new("Budget", "DECIMATE")
            dec.ratio = CLOTHES_BUDGET / tris
            bpy.ops.object.modifier_move_to_index(modifier=dec.name, index=0)
            bpy.ops.object.modifier_apply(modifier=dec.name)

    armature = basemesh.parent if basemesh.parent and basemesh.parent.type == "ARMATURE" else next(
        o for o in bpy.data.objects if o.type == "ARMATURE")
    armature.name = cid
    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.data.objects:
        if obj.type in ("ARMATURE", "MESH"):
            obj.select_set(True)
    bpy.context.view_layer.objects.active = armature
    os.makedirs(out, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, cid + ".fbx"), use_selection=True,
                             object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False, add_leaf_bones=False,
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             primary_bone_axis="Y", secondary_bone_axis="X",  # same as ZMB_Animations.fbx
                             bake_space_transform=False, armature_nodetype="NULL", bake_anim=False,
                             mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
    tris = 0
    deps = bpy.context.evaluated_depsgraph_get()
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            mesh = obj.evaluated_get(deps).to_mesh()
            tris += sum(len(p.vertices) - 2 for p in mesh.polygons)
    with open(os.path.join(out, cid + ".json"), "w") as f:
        json.dump({"meshes": meshes, "height": round(basemesh.dimensions.z, 3)}, f, indent=1)
    if os.environ.get("MPFB_PREVIEW"):
        preview(basemesh, os.path.join(out, cid + "_preview.png"))
    print(f"[humans] {cid}: {tris} tris, {basemesh.dimensions.z:.2f} m, meshes {list(meshes)}")


def preview(basemesh, path):
    """Quick EEVEE render for review (MPFB_PREVIEW=1)."""
    scene = bpy.context.scene
    h = basemesh.dimensions.z
    bpy.ops.object.camera_add(location=(0.9, -3.2, h * 0.62))
    cam = bpy.context.active_object
    cam.rotation_euler = (1.53, 0, 0.27)
    cam.data.lens = 50
    scene.camera = cam
    bpy.ops.object.light_add(type="AREA", location=(1.5, -2.5, 2.6))
    bpy.context.active_object.data.energy = 500
    bpy.context.active_object.data.size = 2.5
    bpy.context.active_object.rotation_euler = (0.8, 0, 0.5)
    scene.world = bpy.data.worlds.new("w")
    scene.world.color = (0.4, 0.4, 0.42)
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = 600, 900
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out, ids = args[0], args[1:] or list(CHARACTERS)
    for cid in ids:
        build(cid, CHARACTERS[cid], out)


main()
