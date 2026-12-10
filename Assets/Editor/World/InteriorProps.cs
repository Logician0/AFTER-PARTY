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
            public Spec(float height = 0f, float width = 0f, bool solid = true) { Height = height; Width = width; Solid = solid; }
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
            if (spec.Solid)
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, size.y * 0.5f, 0f);
                box.size = size;
            }
            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(size.magnitude > 1.5f ? 0.012f : 0.025f, new Renderer[] { renderer }) });
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);

            Directory.CreateDirectory(k_Prefabs);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{k_Prefabs}/{id}.prefab");
            Object.DestroyImmediate(root);
            s_Built[id] = prefab;
            return prefab;
        }

        static Mesh ModelMesh(string path)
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
            material.SetColor("_BaseColor", slot.glass ? new Color(0.8f, 0.85f, 0.88f, 0.3f) : Color.white);
            material.SetFloat("_Smoothness", slot.glass ? 0.95f : 0.25f);
            material.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            material.SetFloat("_Cutoff", 0.45f);
            material.SetFloat("_Cull", cutout ? (float)CullMode.Off : (float)CullMode.Back);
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
