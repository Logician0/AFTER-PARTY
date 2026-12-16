#!/usr/bin/env python3
"""Download the CC0 art sources for the island (DECISIONS D-123) into SourceArt/Downloads (not in git).

Poly Haven (https://polyhaven.com, CC0): terrain textures at 2k (diffuse, OpenGL normal) and models as
glTF at 1k with their maps. ambientCG (https://ambientcg.com, CC0): grass atlases. Files are checked by MD5
where the source gives one and skipped when already present. Prints license rows for docs/ASSET_LICENSES.md.
Usage: python3 tools/fetch_assets.py [--licenses [--buildings | --interiors | --skies | --mansion | --hotel | --props]]
"""
import hashlib
import json
import os
import sys
import urllib.request
import zipfile

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "SourceArt", "Downloads")
AGENT = {"User-Agent": "game-dev-asset-fetch"}

TEXTURES = [
    "coast_sand_01", "damp_beach_sand", "leafy_grass", "forest_leaves_04", "brown_mud_leaves_01",
    "aerial_rocks_02", "cliff_side", "mossy_rock", "red_laterite_soil_stones", "asphalt_02", "palm_tree_bark",
]
# Building surfaces (location buildings, D-126), 1k is plenty for walls seen at street level.
BUILDING_TEXTURES = [
    "white_stucco", "painted_plaster_wall", "red_plaster_weathered", "concrete_wall_008", "corrugated_iron_02",
    "rusty_corrugated_iron", "clay_roof_tiles", "grey_roof_tiles", "distressed_painted_planks", "brown_planks_05",
    "rusty_metal_02",
]
MODELS = [
    "fern_02", "calathea_orbifolia_01", "anthurium_botany_01", "shrub_03", "shrub_04", "pachira_aquatica_01",
    "rock_07", "rock_09", "stone_01", "boulder_01", "rock_face_01", "rock_face_02",
]
AMBIENTCG = ["Foliage001"]
# Snow mountain (D-154): ground at 2k, a photographed mountain face, fir saplings (rendered into boughs), dead wood, a stove.
SNOW_TEXTURES = ["snow_02", "snow_03", "rock_face_03"]
SNOW_MODELS = ["fir_tree_01", "fir_sapling_medium", "mountainside", "namaqualand_cliff_02", "dead_tree_trunk", "tree_stump_01",
               "barrel_stove", "hatchet", "wooden_axe_03", "rusted_spade_01", "wooden_lantern_01", "vintage_day_bed", "stone_fire_pit"]
# City land (D-155): meadow ground at 2k, wild flowers and weeds.
LAND_TEXTURES = ["forrest_ground_01", "grass_path_3"]
LAND_MODELS = ["dandelion_01", "weed_plant_02", "shrub_sorrel_01", "periwinkle_plant", "flower_gazania", "nettle_plant"]
# Interiors (D-128): furniture, fixtures and props as glTF at 1k, and floor finishes at 1k.
INTERIOR_MODELS = [
    "Sofa_01", "sofa_02", "ArmChair_01", "CoffeeTable_01", "wooden_table_02", "WoodenChair_01", "drawer_cabinet",
    "painted_wooden_cabinet", "painted_wooden_nightstand", "Television_01", "potted_plant_01", "potted_plant_02",
    "wooden_bookshelf_worn", "metal_office_desk", "SchoolChair_01", "modern_arm_chair_01", "classic_laptop",
    "steel_frame_shelves_01", "CashRegister_01", "cardboard_box_01", "plastic_crate_01", "worn_metal_rack",
    "wooden_crate_01", "Barrel_01", "metal_tool_chest", "old_tyre", "bar_chair_round_01", "round_wooden_table_01",
    "plastic_monobloc_chair_01", "wheelchair_01", "medical_box", "metal_trash_can", "industrial_microscope",
    "mounted_fluorescent_lights", "modern_ceiling_lamp_01", "ceiling_fan", "korean_fire_extinguisher_01",
    "hanging_picture_frame_01", "wall_clock", "vintage_microwave",
]
# Crown Mansion (D-131): antique furniture, mounted heads, paintings, chandeliers and finishes for the elite rooms.
# Modern hotel style wake-up room (D-132): contemporary furniture and finishes.
HOTEL_MODELS = [
    "mid_century_lounge_chair", "modern_wooden_cabinet", "Ottoman_01",
    "side_table_01", "desk_lamp_arm_01", "ceramic_vase_01", "ceramic_vase_03", "brass_vase_02",
    "wooden_bowl_01", "standing_picture_frame_02", "hanging_picture_frame_01",
]
BED_TEXTURES = ["rough_linen", "waffle_pique_cotton", "knitted_fleece"]  # soft bed fabrics (D-134), 1k
HOTEL_TEXTURES = ["laminate_floor_02", "american_walnut_veneer"]

MANSION_MODELS = [
    "bull_head", "horse_head", "lion_head", "fancy_picture_frame_01", "fancy_picture_frame_02", "hanging_picture_frame_02",
    "hanging_picture_frame_03", "ornate_mirror_01", "chinese_chandelier", "lantern_chandelier_01", "marble_bust_01",
    "horse_statue_01", "vintage_grandfather_clock_01", "mantel_clock_01", "GothicCabinet_01", "chinese_cabinet",
    "chinese_sofa", "chinese_armchair", "chinese_console_table", "chinese_tea_table", "gothic_coffee_table",
    "antique_ceramic_vase_01", "brass_vase_01", "ceramic_vase_02", "book_encyclopedia_set_01",
    "brass_candleholders", "vintage_oil_lamp", "side_table_tall_01", "Rockingchair_01", "treasure_chest",
    "carved_wooden_elephant", "standing_picture_frame_01", "potted_plant_04", "vintage_cabinet_01", "sofa_03",
]
MANSION_TEXTURES = ["herringbone_parquet", "marble_tiles", "dark_paneled_wood", "quatrefoil_jacquard_fabric", "velour_velvet"]
# Real models in place of boxes (D-153): mission items, the garage and service wing, and street furniture.
PROP_MODELS = [
    "vintage_flashlight", "vintage_radio_transceiver", "service_pistol", "portable_generator", "metal_toolbox", "power_box_01",
    "utility_box_01", "covered_car", "security_camera_01", "metal_jerrycan", "oil_tin", "tool_cart", "adjustable_wrench",
    "combination_wrench", "ratchet_wrench", "bolt_cutters_01", "clipboard", "rollershutter_door", "dining_table", "dining_chair_02",
    "television_02", "electric_stove", "tea_set_01", "baseball_bat", "crowbar_01", "steel_frame_shelves_02", "hand_truck",
    "retro_multimeter", "circuit_board", "tire_pump", "propane_tank", "small_oil_can_01",
    "street_lamp_01", "fire_hydrant", "painted_wooden_bench", "wooden_picnic_table", "outdoor_table_chair_set_01",
    "concrete_road_barrier", "planter_box_01", "planter_box_02", "exterior_aircon_unit", "trashbag", "security_light",
    "lifebuoy", "water_manhole_cover", "plastic_jerrycan", "bench_vice_01", "binder_notebook", "fish_knife",
]
# Ready made models in place of box shapes outdoors and on facades (D-158).
OUTDOOR_MODELS = [
    "modular_street_seating", "modular_urban_apartments_facade", "modular_factory_facade", "modular_fire_escape",
    "modular_airduct_rectangular_01", "modular_airduct_circular_01", "modular_metal_gutter", "modular_electricity_poles",
    "modular_wooden_pier", "gothic_statue", "bronze_whale_statue", "bronze_shark_statue", "bronze_ray_statue",
    "concrete_cat_statue", "cannon_01", "planter_box_03", "planter_pot_clay", "street_lamp_02", "flood_lights",
    "rollershutter_window_01", "rollershutter_window_02", "rollershutter_window_03", "standing_chalkboard_01",
    "korean_public_payphone_01", "CoffeeCart_01", "utility_box_02", "garden_hose_wall_mounted_01", "garden_sprinkler_01",
    "wooden_barrels_01", "wine_barrel_01", "gallinera_chair", "gallinera_table", "ocean_buoy", "lateral_sea_marker",
    "life_jacket", "dutch_ship_medium", "large_iron_gate", "security_camera_02", "industrial_wall_lamp",
    "concrete_road_barrier_02", "wicker_basket_01", "football", "WetFloorSign_01", "shrub_01", "shrub_02",
    "flower_heliophila", "flower_ursinia", "flower_stinkkruid", "jacaranda_tree", "metal_stool_01", "ladder_sectioned_01",
]
# Outdoor sky (D-129): a cloudy daylight HDRI used as skybox, ambient light and reflections.
SKIES = ["kloofendal_48d_partly_cloudy_puresky"]
INTERIOR_TEXTURES = ["laminate_floor_02", "floor_tiles_06", "wood_floor_worn", "worn_concrete_floor", "old_linoleum_flooring_01", "white_plaster_02"]


def get(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=AGENT), timeout=120) as response:
        return response.read()


def fetch(url, path, md5=None):
    if os.path.exists(path) and (md5 is None or hashlib.md5(open(path, "rb").read()).hexdigest() == md5):
        return
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = get(url)
    if md5 and hashlib.md5(data).hexdigest() != md5:
        raise SystemExit(f"MD5 mismatch for {url}")
    with open(path + ".part", "wb") as f:
        f.write(data)
    os.replace(path + ".part", path)
    print("  got", os.path.relpath(path, ROOT), len(data) // 1024, "KB")


def polyhaven_texture(asset, resolution="2k"):
    files = json.loads(get(f"https://api.polyhaven.com/files/{asset}"))
    for kind in ("Diffuse", "nor_gl"):
        entry = files[kind][resolution]["jpg"]
        fetch(entry["url"], os.path.join(ROOT, "polyhaven", asset, os.path.basename(entry["url"])), entry.get("md5"))


def polyhaven_model(asset):
    files = json.loads(get(f"https://api.polyhaven.com/files/{asset}"))
    gltf = files["gltf"]["1k"]["gltf"]
    folder = os.path.join(ROOT, "polyhaven", asset)
    fetch(gltf["url"], os.path.join(folder, os.path.basename(gltf["url"])), gltf.get("md5"))
    for rel, entry in gltf.get("include", {}).items():
        fetch(entry["url"], os.path.join(folder, rel), entry.get("md5"))
    for key in [k for k in files if k == "Alpha" or k.endswith("_alpha")]:  # leaf cut-out masks, apart from the JPG colour maps
        entry = files[key]["1k"]["png"]
        fetch(entry["url"], os.path.join(folder, "textures", os.path.basename(entry["url"])), entry.get("md5"))


def polyhaven_hdri(asset, resolution="4k"):
    entry = json.loads(get(f"https://api.polyhaven.com/files/{asset}"))["hdri"][resolution]["hdr"]
    fetch(entry["url"], os.path.join(ROOT, "polyhaven", asset, os.path.basename(entry["url"])), entry.get("md5"))


def ambientcg(asset):
    folder = os.path.join(ROOT, "ambientcg", asset)
    archive = os.path.join(folder, f"{asset}_2K-PNG.zip")
    fetch(f"https://ambientcg.com/get?file={asset}_2K-PNG.zip", archive)
    with zipfile.ZipFile(archive) as z:
        for name in z.namelist():
            if name.lower().endswith(".png") and not os.path.exists(os.path.join(folder, os.path.basename(name))):
                with open(os.path.join(folder, os.path.basename(name)), "wb") as f:
                    f.write(z.read(name))


def license_rows(date="2026-12-16" if "--outdoor" in sys.argv else "2026-12-12" if any(a in sys.argv for a in ("--props", "--snow", "--land")) else "2026-12-11"):
    if "--interiors" in sys.argv:
        chosen = INTERIOR_TEXTURES + INTERIOR_MODELS
    elif "--land" in sys.argv:
        chosen = LAND_TEXTURES + LAND_MODELS
    elif "--outdoor" in sys.argv:
        chosen = OUTDOOR_MODELS
    elif "--snow" in sys.argv:
        chosen = SNOW_TEXTURES + SNOW_MODELS
    elif "--mansion" in sys.argv:
        chosen = MANSION_TEXTURES + MANSION_MODELS
    elif "--hotel" in sys.argv:
        chosen = HOTEL_TEXTURES + HOTEL_MODELS + BED_TEXTURES
    elif "--props" in sys.argv:
        chosen = PROP_MODELS
    elif "--skies" in sys.argv:
        chosen = SKIES
    else:
        chosen = BUILDING_TEXTURES if "--buildings" in sys.argv else TEXTURES + MODELS
    for asset in chosen:
        info = json.loads(get(f"https://api.polyhaven.com/info/{asset}"))
        authors = ", ".join(info.get("authors", {}).keys())
        use = ("location buildings" if asset in BUILDING_TEXTURES else
               "building interiors" if asset in INTERIOR_TEXTURES + INTERIOR_MODELS else
               "island sky and ambient light" if asset in SKIES else
               "mission items, garage and street furniture" if asset in PROP_MODELS else
               "city land: ground, flowers and weeds" if asset in LAND_TEXTURES + LAND_MODELS else
               "parks, streets and facades" if asset in OUTDOOR_MODELS else
               "snow mountain" if asset in SNOW_TEXTURES + SNOW_MODELS else
               "modern wake-up bedroom" if asset in HOTEL_TEXTURES + HOTEL_MODELS + BED_TEXTURES else "island terrain and props")
        print(f"| {info.get('name', asset)} (`{asset}`) | https://polyhaven.com/a/{asset} | {authors} | CC0 | none required | {date} | {use} |")
    for asset in ([] if any(a in sys.argv for a in ("--buildings", "--interiors", "--snow", "--land", "--skies", "--mansion", "--hotel", "--props", "--outdoor")) else AMBIENTCG):
        print(f"| {asset} | https://ambientcg.com/view?id={asset} | Lennart Demes (ambientCG) | CC0 | none required | {date} | terrain grass |")


if __name__ == "__main__":
    if "--licenses" in sys.argv:
        license_rows()
        sys.exit(0)
    if "--outdoor" in sys.argv:
        for a in OUTDOOR_MODELS:
            print("outdoor model", a); polyhaven_model(a)
        sys.exit(0)
    if "--land" in sys.argv:
        for a in LAND_TEXTURES:
            print("land texture", a); polyhaven_texture(a)
        for a in LAND_MODELS:
            print("land model", a); polyhaven_model(a)
        sys.exit(0)
    for a in TEXTURES:
        print("texture", a); polyhaven_texture(a)
    for a in MODELS:
        print("model", a); polyhaven_model(a)
    for a in AMBIENTCG:
        print("ambientcg", a); ambientcg(a)
    for a in BUILDING_TEXTURES:
        print("building texture", a); polyhaven_texture(a, "1k")
    for a in INTERIOR_TEXTURES:
        print("interior texture", a); polyhaven_texture(a, "1k")
    for a in INTERIOR_MODELS:
        print("interior model", a); polyhaven_model(a)
    for a in SKIES:
        print("sky", a); polyhaven_hdri(a)
    for a in MANSION_TEXTURES:
        print("mansion texture", a); polyhaven_texture(a, "2k")
    for a in MANSION_MODELS:
        print("mansion model", a); polyhaven_model(a)
    for a in HOTEL_TEXTURES:
        print("hotel texture", a); polyhaven_texture(a, "2k")
    for a in HOTEL_MODELS:
        print("hotel model", a); polyhaven_model(a)
    for a in BED_TEXTURES:
        print("bed texture", a); polyhaven_texture(a, "1k")
    for a in PROP_MODELS:
        print("prop model", a); polyhaven_model(a)
    for a in SNOW_TEXTURES:
        print("snow texture", a); polyhaven_texture(a)
    for a in SNOW_MODELS:
        print("snow model", a); polyhaven_model(a)
    print("done:", os.path.abspath(ROOT))
