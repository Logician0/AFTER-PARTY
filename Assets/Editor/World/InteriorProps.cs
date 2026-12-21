using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Poly Haven CC0 furniture, fixtures and props for building interiors (D-128). Each model was slimmed by
    /// tools/art/blender_slim_interiors.py into Assets/_Game/Art/World/Interior/&lt;id&gt;/ (FBX, maps, and a JSON
    /// manifest of its material slots and size). This turns one into a prefab: real size (or the fitted size
    /// below), front facing -z like the kit's furniture, URP Lit materials from its maps, a box collider for
    /// pieces standing on the floor and a LOD cull so small props vanish at a distance.
    /// </summary>
    public static class InteriorProps
    {
        const string k_Folder = "Assets/_Game/Art/World/Interior";
        const string k_Prefabs = k_Folder + "/Prefabs";

        /// <summary>How a prop is fitted and whether the player bumps into it.</summary>
        readonly struct Spec
        {
            public readonly float Height, Width; // fit to this height (or width along x) when > 0; native size otherwise
            public readonly bool Solid;
            public readonly bool Shape; // bumps into the model itself (walk into a gazebo, under a bus stop) instead of a box round it
            public Spec(float height = 0f, float width = 0f, bool solid = true, bool shape = false) { Height = height; Width = width; Solid = solid; Shape = shape; }
        }

        static readonly Dictionary<string, Spec> k_Specs = new Dictionary<string, Spec>
        {
            ["steel_frame_shelves_01"] = new Spec(height: 2f),
            ["round_wooden_table_01"] = new Spec(height: 0.76f),
            ["vintage_microwave"] = new Spec(width: 0.5f, solid: false),
            ["mounted_fluorescent_lights"] = new Spec(width: 1.2f, solid: false),
            ["modern_ceiling_lamp_01"] = new Spec(solid: false),
            ["ceiling_fan"] = new Spec(solid: false),
            ["Television_01"] = new Spec(solid: false),
            ["classic_laptop"] = new Spec(height: 0.3f, solid: false),
            ["CashRegister_01"] = new Spec(height: 0.35f, solid: false),
            ["industrial_microscope"] = new Spec(solid: false),
            ["medical_box"] = new Spec(solid: false),
            ["hanging_picture_frame_01"] = new Spec(solid: false),
            ["wall_clock"] = new Spec(solid: false),
            ["korean_fire_extinguisher_01"] = new Spec(solid: false),
            ["cardboard_box_01"] = new Spec(solid: true),
            // Modern wake-up room (D-132): small pieces stand on furniture and do not collide.
            ["desk_lamp_arm_01"] = new Spec(solid: false),
            ["ceramic_vase_01"] = new Spec(height: 0.34f, solid: false),
            ["ceramic_vase_03"] = new Spec(height: 0.4f, solid: false),
            ["brass_vase_02"] = new Spec(height: 0.3f, solid: false),
            ["wooden_bowl_01"] = new Spec(width: 0.34f, solid: false),
            ["standing_picture_frame_02"] = new Spec(height: 0.27f, solid: false),
            ["side_table_01"] = new Spec(height: 0.55f),
            // Crown Mansion (D-131): sizes for a grand room, small pieces stand on furniture and do not collide.
            ["bull_head"] = new Spec(height: 0.9f, solid: false),
            ["lion_head"] = new Spec(height: 0.85f, solid: false),
            ["horse_head"] = new Spec(height: 0.55f, solid: false),
            ["fancy_picture_frame_01"] = new Spec(width: 1.75f, solid: false),
            ["fancy_picture_frame_02"] = new Spec(width: 1.9f, solid: false),
            ["hanging_picture_frame_02"] = new Spec(width: 1.7f, solid: false),
            ["hanging_picture_frame_03"] = new Spec(height: 1.4f, solid: false),
            ["ornate_mirror_01"] = new Spec(height: 1.45f, solid: false),
            ["chinese_chandelier"] = new Spec(height: 0.9f, solid: false),
            ["lantern_chandelier_01"] = new Spec(height: 1.1f, solid: false),
            ["marble_bust_01"] = new Spec(height: 0.62f, solid: false),
            ["horse_statue_01"] = new Spec(height: 0.55f, solid: false),
            ["mantel_clock_01"] = new Spec(height: 0.28f, solid: false),
            ["antique_ceramic_vase_01"] = new Spec(height: 0.95f),
            ["brass_vase_01"] = new Spec(height: 0.55f, solid: false),
            ["ceramic_vase_02"] = new Spec(height: 0.35f, solid: false),
            ["book_encyclopedia_set_01"] = new Spec(width: 0.7f, solid: false),
            ["brass_candleholders"] = new Spec(width: 1.1f, solid: false),
            ["vintage_oil_lamp"] = new Spec(height: 0.62f, solid: false),
            ["carved_wooden_elephant"] = new Spec(height: 0.32f, solid: false),
            ["standing_picture_frame_01"] = new Spec(height: 0.3f, solid: false),
            ["potted_plant_04"] = new Spec(height: 0.45f, solid: false),
            ["side_table_tall_01"] = new Spec(height: 1.05f),
            // Mission items, garage and street pieces (D-153): hand sized ones do not collide.
            ["vintage_flashlight"] = new Spec(solid: false), ["vintage_radio_transceiver"] = new Spec(solid: false),
            ["service_pistol"] = new Spec(solid: false), ["metal_toolbox"] = new Spec(solid: false), ["security_camera_01"] = new Spec(solid: false),
            ["metal_jerrycan"] = new Spec(solid: false), ["plastic_jerrycan"] = new Spec(solid: false), ["oil_tin"] = new Spec(solid: false),
            ["adjustable_wrench"] = new Spec(solid: false), ["combination_wrench"] = new Spec(solid: false), ["ratchet_wrench"] = new Spec(solid: false),
            ["bolt_cutters_01"] = new Spec(solid: false), ["clipboard"] = new Spec(solid: false), ["binder_notebook"] = new Spec(solid: false),
            ["baseball_bat"] = new Spec(solid: false), ["crowbar_01"] = new Spec(solid: false), ["fish_knife"] = new Spec(height: 0.3f, solid: false),
            ["retro_multimeter"] = new Spec(solid: false), ["circuit_board"] = new Spec(solid: false), ["small_oil_can_01"] = new Spec(solid: false),
            ["tea_set_01"] = new Spec(solid: false), ["television_02"] = new Spec(solid: false), ["bench_vice_01"] = new Spec(solid: false),
            ["tire_pump"] = new Spec(solid: false), ["security_light"] = new Spec(solid: false), ["lifebuoy"] = new Spec(solid: false),
            ["water_manhole_cover"] = new Spec(solid: false), ["trashbag"] = new Spec(solid: false), ["dining_table"] = new Spec(height: 0.78f),
            ["metal_trash_can"] = new Spec(height: 0.85f),
            // Sketchfab models (CC BY, credited in CREDITS.md, D-158) one walks into, under or between.
            ["play_tower"] = new Spec(shape: true), ["play_swings"] = new Spec(shape: true), ["play_arch"] = new Spec(shape: true), ["play_slide"] = new Spec(shape: true),
            ["fountain_tiered"] = new Spec(shape: true), ["gazebo_round"] = new Spec(shape: true), ["gazebo_picnic"] = new Spec(shape: true), ["patio_set"] = new Spec(shape: true),
            ["patio_parasol"] = new Spec(solid: false), ["street_stall"] = new Spec(shape: true), ["food_cart"] = new Spec(shape: true), ["bus_stop"] = new Spec(shape: true),
            ["billboard_big"] = new Spec(shape: true), ["traffic_light"] = new Spec(shape: true), ["traffic_light_double"] = new Spec(shape: true), ["traffic_light_gantry"] = new Spec(shape: true),
            ["shipping_container"] = new Spec(shape: true), ["lifeguard_tower"] = new Spec(shape: true), ["watch_tower"] = new Spec(shape: true), ["radio_tower"] = new Spec(shape: true),
            ["yacht_large"] = new Spec(shape: true), ["yacht_small"] = new Spec(shape: true), ["rowing_boat"] = new Spec(shape: true),
            ["house_atelier"] = new Spec(shape: true), ["house_gabled"] = new Spec(shape: true), ["house_brooklyn"] = new Spec(shape: true),
            ["villa_white"] = new Spec(shape: true), ["villa_pool"] = new Spec(shape: true), ["tower_flats"] = new Spec(height: 30f, shape: true),
            // Parks, streets and fronts (D-158): statues at monument size, plants one can brush through.
            ["bronze_whale_statue"] = new Spec(height: 3.2f), ["bronze_shark_statue"] = new Spec(height: 1.9f), ["bronze_ray_statue"] = new Spec(height: 2.2f),
            ["bed_orange"] = new Spec(solid: false), ["bed_pink"] = new Spec(solid: false), ["bed_green"] = new Spec(solid: false), ["window_green"] = new Spec(solid: false),
            ["security_camera_02"] = new Spec(solid: false), ["industrial_wall_lamp"] = new Spec(solid: false), ["street_lamp_02"] = new Spec(solid: false),
            ["garden_hose_wall_mounted_01"] = new Spec(solid: false), ["garden_sprinkler_01"] = new Spec(solid: false), ["life_jacket"] = new Spec(solid: false),
            ["wicker_basket_01"] = new Spec(solid: false), ["football"] = new Spec(solid: false), ["airduct_fan"] = new Spec(solid: false),
            ["hatchet"] = new Spec(solid: false), ["wooden_axe_03"] = new Spec(solid: false), ["rusted_spade_01"] = new Spec(solid: false), ["wooden_lantern_01"] = new Spec(height: 0.36f, solid: false),
        };

        [System.Serializable] class Slot { public string name, diff, nor, alpha; public bool glass; }
        [System.Serializable] class Manifest { public Slot[] materials; public float[] size; }

        static readonly Dictionary<string, GameObject> s_Built = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Vector3> s_Sizes = new Dictionary<string, Vector3>();

        /// <summary>Forget prefabs built earlier in this editor session so the next use rebuilds them.</summary>
        public static void Reset()
        {
            s_Built.Clear();
            s_Sizes.Clear();
        }

        /// <summary>Fitted size (x across, y up, z deep) of a prop as placed with yaw 0.</summary>
        public static Vector3 Size(string id)
        {
            if (!s_Sizes.ContainsKey(id)) Prefab(id);
            return s_Sizes[id];
        }

        /// <summary>Whether the prop has a collider.</summary>
        public static bool Solid(string id) => !k_Specs.TryGetValue(id, out Spec s) || s.Solid;

        /// <summary>The prop's prefab, built (once per session) from its slimmed model.</summary>
        public static GameObject Prefab(string id)
        {
            if (s_Built.TryGetValue(id, out GameObject built)) return built;
            string folder = $"{k_Folder}/{id}";
            string json = $"{folder}/{id}.json";
            if (!File.Exists(json)) throw new FileNotFoundException("[InteriorProps] Missing " + json + " (run tools/art/blender_slim_interiors.py)");
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(json));
            Mesh mesh = ModelMesh($"{folder}/{id}.fbx");
            Spec spec = k_Specs.TryGetValue(id, out Spec found) ? found : new Spec(solid: true);

            Vector3 native = mesh.bounds.size;
            float scale = spec.Height > 0f ? spec.Height / native.y : spec.Width > 0f ? spec.Width / native.x : manifest.size[1] / Mathf.Max(native.y, 0.0001f);
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = SlotMaterial(folder, manifest.materials[Mathf.Min(i, manifest.materials.Length - 1)]);

            var root = new GameObject(id);
            var model = new GameObject("Model", typeof(MeshFilter), typeof(MeshRenderer));
            model.transform.SetParent(root.transform, false);
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // models face +z after import; pieces face -z
            model.transform.localScale = Vector3.one * scale;
            Vector3 c = mesh.bounds.center;
            model.transform.localPosition = new Vector3(c.x * scale, -mesh.bounds.min.y * scale, c.z * scale); // base centre on the origin (turned 180)
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = model.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.receiveGI = ReceiveGI.LightProbes;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            Vector3 size = native * scale;
            s_Sizes[id] = size;
            if (spec.Solid && spec.Shape) model.AddComponent<MeshCollider>().sharedMesh = mesh;
            else if (spec.Solid)
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, size.y * 0.5f, 0f);
                box.size = id == "street_lamp_01" ? new Vector3(0.35f, size.y, 0.35f) : size; // the post, not the arms of the lamp
            }
            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(size.magnitude > 1.5f ? 0.012f : 0.025f, new Renderer[] { renderer }) });
            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;
            if (BouncesLight(size, Triangles(mesh))) flags |= StaticEditorFlags.ContributeGI;
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);

            Directory.CreateDirectory(k_Prefabs);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{k_Prefabs}/{id}.prefab");
            Object.DestroyImmediate(root);
            s_Built[id] = prefab;
            return prefab;
        }

        /// <summary>
        /// Whether a piece takes part in the light bake (B-053). Every piece receives the baked light; only the large and
        /// simple ones change it enough to see, and the detailed rest would fill the memory.
        /// </summary>
        internal static bool BouncesLight(Vector3 size, long triangles) => Mathf.Max(size.x, size.y, size.z) >= 1.2f && triangles <= 6000;

        static long Triangles(Mesh mesh)
        {
            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) indices += mesh.GetIndexCount(i);
            return indices / 3;
        }

        /// <summary>The mesh of an FBX, imported without its materials.</summary>
        internal static Mesh ModelMesh(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("[InteriorProps] Missing " + path);
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.animationType != ModelImporterAnimationType.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().First();
        }

        static Material SlotMaterial(string folder, Slot slot)
        {
            string path = $"{folder}/M_{slot.name.Replace(' ', '_')}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            bool cutout = !string.IsNullOrEmpty(slot.alpha);
            string diffuse = cutout ? slot.alpha : slot.diff;
            material.SetTexture("_BaseMap", string.IsNullOrEmpty(diffuse) ? EditorTextures.White() : NatureAssets.Texture($"{folder}/{diffuse}", false, cutout, 1024));
            if (!string.IsNullOrEmpty(slot.nor))
            {
                material.SetTexture("_BumpMap", NatureAssets.Texture($"{folder}/{slot.nor}", true, false, 512));
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.SetTexture("_BumpMap", null);
                material.DisableKeyword("_NORMALMAP");
            }
            bool artGlass = slot.glass && slot.name.Contains("picture_frame"); // must not hide the painting
            material.SetColor("_BaseColor", artGlass ? new Color(1f, 1f, 1f, 0.05f) : slot.glass ? new Color(0.8f, 0.85f, 0.88f, 0.3f) : Color.white);
            material.SetFloat("_Smoothness", artGlass ? 0.6f : slot.glass ? 0.95f : 0.25f);
            material.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            material.SetFloat("_Cutoff", 0.45f);
            material.SetFloat("_Cull", cutout ? (float)CullMode.Off : (float)CullMode.Back);
            // A material may have been glass or cut out before its model was converted again: start from a solid one.
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", 1f);
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = -1;
            if (cutout)
            {
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (slot.glass)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
